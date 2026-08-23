using System.Collections.Concurrent;
using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public class InMemorySessionRepository : ISessionRepository
	{
		private readonly ConcurrentDictionary<Guid, Session> _sessions = new();
		private readonly IRestaurantRepository _restaurantRepository;

		private const string JoinCodeChars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

		public InMemorySessionRepository(IRestaurantRepository restaurantRepository)
		{
			_restaurantRepository = restaurantRepository;
		}

		public Session CreateSession(string name, TimeSpan duration, string creatorPhone)
		{
			var session = new Session
			{
				Name = name,
				JoinCode = GenerateUniqueJoinCode(),
				ExpiresAt = DateTime.UtcNow.Add(duration),
				CreatorPhone = creatorPhone
			};

			_sessions[session.Id] = session;
			return session;
		}

		public Session? GetSessionByJoinCode(string joinCode)
		{
			var session = _sessions.Values
				.FirstOrDefault(s => string.Equals(s.JoinCode, joinCode, StringComparison.OrdinalIgnoreCase));

			if (session is not null)
			{
				EnsureFinalized(session);
			}

			return session;
		}

		public Session? GetSessionById(Guid sessionId)
		{
			if (!_sessions.TryGetValue(sessionId, out var session))
			{
				return null;
			}

			EnsureFinalized(session);
			return session;
		}

		public bool TryRegisterVoter(Guid sessionId, string voterPhone, List<Guid> restaurantIds)
		{
			if (!_sessions.TryGetValue(sessionId, out var session))
			{
				return false;
			}

			return session.VoterPhones.TryAdd(voterPhone, restaurantIds);
		}

		public bool TryRemoveVoter(Guid sessionId, string voterPhone)
		{
			if (!_sessions.TryGetValue(sessionId, out var session))
			{
				return false;
			}

			return session.VoterPhones.TryRemove(voterPhone, out _);
		}

		public bool TryManualClose(Guid sessionId, string creatorPhone)
		{
			if (!_sessions.TryGetValue(sessionId, out var session))
			{
				return false;
			}

			if (session.CreatorPhone != creatorPhone)
			{
				return false;
			}

			if (!session.IsClosed)
			{
				FinalizeSession(session);
			}

			return true;
		}

		public IEnumerable<Session> GetHistory()
		{
			foreach (var session in _sessions.Values)
			{
				EnsureFinalized(session);
			}

			return _sessions.Values
				.Where(s => s.IsClosed)
				.OrderByDescending(s => s.CreatedAt)
				.ToList();
		}

		public IEnumerable<Session> GetSessionsByUser(string userPhone)
		{
			foreach (var session in _sessions.Values)
			{
				EnsureFinalized(session);
			}

			return _sessions.Values
				.Where(s => s.CreatorPhone == userPhone || s.CoHostPhones.ContainsKey(userPhone))
				.OrderByDescending(s => s.CreatedAt)
				.ToList();
		}
		private void EnsureFinalized(Session session)
		{
			if (!session.IsClosed && DateTime.UtcNow > session.ExpiresAt)
			{
				FinalizeSession(session);
			}
		}

		private void FinalizeSession(Session session)
		{
			var restaurants = _restaurantRepository.GetAllRestaurentsForSession(session.Id).ToList();

			if (restaurants.Count > 0)
			{
				var sorted = restaurants
					.OrderByDescending(r => r.TotalPoints)
					.ThenByDescending(r => r.FirstChoiceCount)
					.ThenBy(r => Guid.NewGuid())
					.ToList();
				session.WinningRestaurantId = sorted[0].Id;
			}

			session.IsClosed = true;
		}

		private string GenerateUniqueJoinCode()
		{
			string code;
			do
			{
				code = GenerateJoinCode();
			} while (_sessions.Values.Any(s => s.JoinCode == code));

			return code;
		}

		private static string GenerateJoinCode()
		{
			var chars = new char[6];
			for (int i = 0; i < chars.Length; i++)
			{
				chars[i] = JoinCodeChars[Random.Shared.Next(JoinCodeChars.Length)];
			}
			return new string(chars);
		}

		public bool ExistsByName(string name, string creatorPhone)
		{
			return _sessions.Values.Any(s => 
				string.Equals(s.CreatorPhone, creatorPhone) && 
				string.Equals(s.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		public void UpdateSession(Session session)
		{
			_sessions[session.Id] = session;
		}

		public bool DeleteSession(Guid sessionId, string creatorPhone)
		{
			if (!_sessions.TryGetValue(sessionId, out var session))
			{
				return false;
			}

			if (session.CreatorPhone != creatorPhone)
			{
				return false;
			}

			return _sessions.TryRemove(sessionId, out _);
		}

		public IEnumerable<Session> GetAllSessions()
		{
			foreach (var session in _sessions.Values)
			{
				EnsureFinalized(session);
			}

			return _sessions.Values;
		}

		public Session? GetLatestActiveSessionForTeam(string teamCode)
		{
			var teamSessions = _sessions.Values
				.Where(s => string.Equals(s.ParentTeamCode, teamCode, StringComparison.OrdinalIgnoreCase))
				.ToList();

			
			foreach (var session in teamSessions)
			{
				EnsureFinalized(session);
			}

			
			return teamSessions
				.Where(s => !s.IsClosed)
				.OrderByDescending(s => s.CreatedAt)
				.FirstOrDefault();
		}

		public Session? GetLastClosedSessionForTeam(string teamCode)
		{
			return _sessions.Values
				.Where(s => string.Equals(s.ParentTeamCode, teamCode, StringComparison.OrdinalIgnoreCase)
							&& s.IsClosed
							&& s.WinningRestaurantId.HasValue)
				.OrderByDescending(s => s.CreatedAt)
				.FirstOrDefault();
		}
	}
}
