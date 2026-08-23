using System.Xml.Linq;
using LunchVoting.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace LunchVoting.Controllers
{
	[Route("[controller]/[action]")]
	public class SessionsController : Controller
	{
		private readonly ISessionRepository _sessionRepository;
		private readonly IRestaurantRepository _restaurantRepository;
		private readonly IUserRepository _userRepository;
		private readonly ITeamScheduleRepository _teamScheduleRepository;

		public SessionsController(
			ISessionRepository sessionRepository,
			IRestaurantRepository restaurantRepository,
			IUserRepository userRepository,
			ITeamScheduleRepository teamScheduleRepository)
		{
			_sessionRepository = sessionRepository;
			_restaurantRepository = restaurantRepository;
			_userRepository = userRepository;
			_teamScheduleRepository = teamScheduleRepository;
		}

		[HttpPost]
		public IActionResult CreateSession(string name, int durationMinutes = 60)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to create a session.");
			}

			if (string.IsNullOrWhiteSpace(name))
			{
				return BadRequest("Session name cannot be empty or pure whitespace.");
			}

			if (name.Length > 32)
			{
				return BadRequest("Session name cannot exceed 32 characters.");
			}

			if (_sessionRepository.ExistsByName(name, userPhone))
			{
				return BadRequest($"A session named '{name}' already exists.");
			}

			if (!ModelState.IsValid || durationMinutes <= 0)
			{
				return BadRequest("Duration must be a strictly positive integer.");
			}

			var session = _sessionRepository.CreateSession(name, TimeSpan.FromMinutes(durationMinutes), userPhone);

			return Json(new
			{
				sessionId = session.Id,
				joinCode = session.JoinCode,
				expiresAt = session.ExpiresAt,
				name = session.Name
			});
		}

		[HttpPost]
		public IActionResult JoinSession(string joinCode)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized("You must be logged in to join a session.");
			if (string.IsNullOrWhiteSpace(joinCode)) return BadRequest("A join code is required.");

			joinCode = joinCode.Trim();

			
			var session = _sessionRepository.GetSessionByJoinCode(joinCode);

			
			if (session is null)
			{
				var teamSchedule = _teamScheduleRepository.GetByTeamCode(joinCode);

				if (teamSchedule != null)
				{
					
					session = _sessionRepository.GetLatestActiveSessionForTeam(joinCode);

					
					
					if (session is null)
					{
						var nextStart = CalculateNextOccurrence(teamSchedule.DaysToRun, teamSchedule.StartTime, teamSchedule.DurationMinutes, teamSchedule.StartDate, teamSchedule.EndDate);
						
						
						var lastSession = _sessionRepository.GetLastClosedSessionForTeam(joinCode);
						string? lastWinnerName = null;

						if (lastSession != null && lastSession.WinningRestaurantId.HasValue)
						{
							var winner = _restaurantRepository
								.GetAllRestaurentsForSession(lastSession.Id)
								.FirstOrDefault(r => r.Id == lastSession.WinningRestaurantId.Value);

							if (winner != null)
							{
								lastWinnerName = winner.Name;
							}
						}

						return Json(new
						{
							isWaitingRoom = true,
							teamName = teamSchedule.Name,
							nextStartTime = nextStart.HasValue ? nextStart.Value.ToString("yyyy-MM-ddTHH:mm:ss") : null,
							lastWinner = lastWinnerName, 
							isScheduleClosed = !nextStart.HasValue 
						});
					}

				}
			}

			
			if (session is null)
			{
				return NotFound("No session or team found for that code.");
			}

			
			var isCreator = session.CreatorPhone == userPhone;
			return Json(new
			{
				sessionId = session.Id,
				name = session.Name,
				joinCode = session.JoinCode,
				expiresAt = session.ExpiresAt,
				isClosed = session.IsClosed,
				winningRestaurantId = session.WinningRestaurantId,
				isCreator,
				isCoHost = session.CoHostPhones.ContainsKey(userPhone),
				coHosts = (isCreator || session.CoHostPhones.ContainsKey(userPhone)) ? session.CoHostPhones.Keys.ToList() : new List<string>(),
				pendingCoHosts = isCreator ? session.PendingCoHostInvites.Keys.ToList() : new List<string>(),
				hasVoted = session.VoterPhones.ContainsKey(userPhone)
			});
		}

		
		private DateTime? CalculateNextOccurrence(List<DayOfWeek> daysToRun, TimeSpan startTime, int durationMinutes, DateTime startDate, DateTime? endDate)
		{
			if (!daysToRun.Any()) return null;

			var now = DateTime.UtcNow.AddHours(6); 

			
			var searchStartDate = now.Date > startDate.Date ? now.Date : startDate.Date;

			
			for (int i = 0; i <= 7; i++)
			{
				var checkDate = searchStartDate.AddDays(i);

				
				if (endDate.HasValue && checkDate.Date > endDate.Value.Date) return null;

				if (daysToRun.Contains(checkDate.DayOfWeek))
				{
					var candidateTime = checkDate.Add(startTime);
					var candidateEndTime = candidateTime.AddMinutes(durationMinutes);

					if (candidateEndTime > now)
					{
						return candidateTime;
					}
				}
			}
			return null;
		}

		[HttpPost]
		public IActionResult CloseSession(Guid sessionId)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to close a session.");
			}

			var success = _sessionRepository.TryManualClose(sessionId, userPhone);

			if (!success)
			{
				return Forbid();
			}

			var session = _sessionRepository.GetSessionById(sessionId);

			if (session.CreatorPhone != userPhone && !session.CoHostPhones.ContainsKey(userPhone))
			{
				return Forbid();
			}

			if (!session.IsClosed)
			{
				session.ExpiresAt = DateTime.Now;
			}

			return Json(new
			{
				sessionId = session!.Id,
				isClosed = session.IsClosed,
				winningRestaurantId = session.WinningRestaurantId
			});
		}

		[HttpPost]
		public IActionResult GetStatus(Guid sessionId)
		{
			var session = _sessionRepository.GetSessionById(sessionId);

			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			return Json(new
			{
				isClosed = session.IsClosed,
				expiresAt = session.ExpiresAt,
				winningRestaurantId = session.WinningRestaurantId
			});
		}

		[HttpPost]
		public IActionResult GetHistory()
		{
			var closedSessions = _sessionRepository.GetHistory();

			var result = closedSessions.Select(session => new
			{
				sessionId = session.Id,
				createdAt = session.CreatedAt,
				winningRestaurantId = session.WinningRestaurantId,
				restaurants = _restaurantRepository
					.GetAllRestaurentsForSession(session.Id)
					.Select(r => new { r.Id, r.Name })
			});

			return Json(result);
		}

		[HttpGet]
		public IActionResult GetMySessions()
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to view your sessions.");
			}

			var sessions = _sessionRepository.GetSessionsByUser(userPhone);

			var result = sessions.Select(session => new
			{
				sessionId = session.Id,
				joinCode = session.JoinCode,
				name = session.Name,
				createdAt = session.CreatedAt,
				isClosed = session.IsClosed
			});

			return Json(result);
		}

		[HttpPost]
		public IActionResult EditSession(Guid sessionId, string newName, string timeAction, int minutes)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to edit a session.");
			}

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			if (string.IsNullOrWhiteSpace(newName))
			{
				return BadRequest("Session name cannot be empty or pure whitespace.");
			}

			newName = System.Text.RegularExpressions.Regex.Replace(newName, @"\s+", " ").Trim();

			if (newName.Length > 32)
			{
				return BadRequest("Session name cannot exceed 32 characters.");
			}

			if (!string.Equals(session.Name, newName, StringComparison.OrdinalIgnoreCase))
			{
				if (_sessionRepository.ExistsByName(newName, userPhone))
				{
					return BadRequest($"A session named '{newName}' already exists.");
				}
			}

			if (session.CreatorPhone != userPhone && !session.CoHostPhones.ContainsKey(userPhone))
			{
				return Forbid();
			}

			if (session.IsClosed)
			{
				return BadRequest("The session is already closed and cannot be edited.");
			}

			if (string.Equals(timeAction, "remove", StringComparison.OrdinalIgnoreCase))
			{
				var newExpiry = session.ExpiresAt.AddMinutes(-minutes);
				if (newExpiry < DateTime.Now)
				{
					return BadRequest("Removing this much time would expire the session immediately. No changes made.");
				}
				session.ExpiresAt = newExpiry;
			}
			else if (string.Equals(timeAction, "add", StringComparison.OrdinalIgnoreCase))
			{
				session.ExpiresAt = session.ExpiresAt.AddMinutes(minutes);
			}

			session.Name = newName;
			_sessionRepository.UpdateSession(session);

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult DeleteSession(Guid sessionId)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to delete a session.");
			}

			var success = _sessionRepository.DeleteSession(sessionId, userPhone);
			if (!success)
			{
				return BadRequest("Failed to delete the session or you are not authorized.");
			}

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult InviteCoHost(Guid sessionId, string coHostPhone)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null) return NotFound("Session not found.");

			if (session.CreatorPhone != userPhone) return Forbid();
			if (session.IsClosed) return BadRequest("Cannot invite co-hosts to a closed session.");

			coHostPhone = coHostPhone?.Trim() ?? "";
			if (coHostPhone.Length != 11 || !coHostPhone.All(char.IsDigit))
			{
				return BadRequest("Invalid phone number format.");
			}

			if (coHostPhone == userPhone) return BadRequest("You cannot invite yourself as a co-host.");

			if (!_userRepository.UserExists(coHostPhone))
			{
				return BadRequest("This phone number is not registered in the system.");
			}

			session.PendingCoHostInvites.TryAdd(coHostPhone, 1);
			return Json(new { success = true });
		}

		[HttpGet]
		public IActionResult GetMyInvites()
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to view invitations.");
			}

			var invites = _sessionRepository.GetAllSessions()
				.Where(s => s.PendingCoHostInvites.ContainsKey(userPhone))
				.Select(s => new { sessionId = s.Id, sessionName = s.Name });

			return Json(invites);
		}

		[HttpPost]
		public IActionResult AcceptInvite(Guid sessionId)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null) return NotFound("Session not found.");

			if (session.PendingCoHostInvites.TryRemove(userPhone, out _))
			{
				session.CoHostPhones.TryAdd(userPhone, 1);
			}

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult RejectInvite(Guid sessionId)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null) return NotFound("Session not found.");

			session.PendingCoHostInvites.TryRemove(userPhone, out _);
			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult RemoveCoHost(Guid sessionId, string coHostPhone)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null) return NotFound("Session not found.");

			if (session.CreatorPhone != userPhone) return Forbid();

			session.CoHostPhones.TryRemove(coHostPhone ?? "", out _);
			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult CreateTeamSchedule(string name, [FromForm] List<int> days, string startTime, int durationMinutes, string startDate, string endDate)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();
			if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name cannot be empty.");
			if (days == null || !days.Any()) return BadRequest("You must select at least one day.");
			if (!TimeSpan.TryParse(startTime, out var parsedStartTime)) return BadRequest("Invalid start time.");

			if (!DateTime.TryParse(startDate, out var parsedStartDate)) parsedStartDate = DateTime.UtcNow.AddHours(6).Date;

			DateTime? parsedEndDate = null;
			if (DateTime.TryParse(endDate, out var tempEndDate)) parsedEndDate = tempEndDate.Date;

			var daysOfWeek = days.Select(d => (DayOfWeek)d).ToList();

			var schedule = _teamScheduleRepository.Create(name.Trim(), userPhone, daysOfWeek, parsedStartTime, durationMinutes, parsedStartDate, parsedEndDate);

			return Json(new { teamCode = schedule.TeamCode, name = schedule.Name });
		}

		[HttpGet]
		public IActionResult GetMyTeamSchedules()
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var schedules = _teamScheduleRepository.GetByUser(userPhone).Select(s => {
				string status = "Closed";
				var activeSession = _sessionRepository.GetLatestActiveSessionForTeam(s.TeamCode);
				if (activeSession != null) 
				{
					status = "Open";
				} 
				else 
				{
					var nextOccurrence = CalculateNextOccurrence(s.DaysToRun, s.StartTime, s.DurationMinutes, s.StartDate, s.EndDate);
					if (nextOccurrence.HasValue) 
					{
						status = "Upcoming";
					}
				}

				return new
				{
					id = s.Id,
					name = s.Name,
					teamCode = s.TeamCode,
					days = s.DaysToRun.Select(d => (int)d).ToList(),
					startTime = s.StartTime.ToString(@"hh\:mm"),
					duration = s.DurationMinutes,
					status = status,
					startDate = s.StartDate.ToString("yyyy-MM-dd"),
					endDate = s.EndDate.HasValue ? s.EndDate.Value.ToString("yyyy-MM-dd") : ""
				};
			});

			return Json(schedules);
		}

		[HttpPost]
		public IActionResult UpdateTeamSchedule(Guid id, string name, [FromForm] List<int> days, string startTime, int durationMinutes, string startDate, string endDate)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();
			
			var schedules = _teamScheduleRepository.GetByUser(userPhone);
			var schedule = schedules.FirstOrDefault(s => s.Id == id);
			if (schedule == null) return NotFound("Schedule not found or unauthorized.");

			if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name cannot be empty.");
			if (days == null || !days.Any()) return BadRequest("You must select at least one day.");
			if (!TimeSpan.TryParse(startTime, out var parsedStartTime)) return BadRequest("Invalid start time.");

			if (!DateTime.TryParse(startDate, out var parsedStartDate)) parsedStartDate = DateTime.UtcNow.AddHours(6).Date;

			DateTime? parsedEndDate = null;
			if (DateTime.TryParse(endDate, out var tempEndDate)) parsedEndDate = tempEndDate.Date;

			var daysOfWeek = days.Select(d => (DayOfWeek)d).ToList();

			schedule.Name = name.Trim();
			schedule.DaysToRun = daysOfWeek;
			schedule.StartTime = parsedStartTime;
			schedule.DurationMinutes = durationMinutes;
			schedule.StartDate = parsedStartDate;
			schedule.EndDate = parsedEndDate;

			_teamScheduleRepository.Update(schedule);

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult DeleteTeamSchedule(Guid id)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone)) return Unauthorized();

			var success = _teamScheduleRepository.Delete(id, userPhone);
			if (!success) return BadRequest("Could not delete the schedule.");

			return Json(new { success = true });
		}
	}	
}
