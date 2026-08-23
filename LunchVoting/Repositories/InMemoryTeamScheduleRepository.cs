using System.Collections.Concurrent;
using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public class InMemoryTeamScheduleRepository : ITeamScheduleRepository
	{
		private readonly ConcurrentDictionary<Guid, TeamSchedule> _schedules = new();
		private const string JoinCodeChars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

		public TeamSchedule Create(string name, string creatorPhone, List<DayOfWeek> days, TimeSpan startTime, int durationMinutes)
		{
			var schedule = new TeamSchedule
			{
				Name = name,
				CreatorPhone = creatorPhone,
				DaysToRun = days,
				StartTime = startTime,
				DurationMinutes = durationMinutes,
				TeamCode = GenerateUniqueTeamCode()
			};
			_schedules[schedule.Id] = schedule;
			return schedule;
		}

		public TeamSchedule? GetByTeamCode(string teamCode) =>
			_schedules.Values.FirstOrDefault(s => string.Equals(s.TeamCode, teamCode, StringComparison.OrdinalIgnoreCase));

		public IEnumerable<TeamSchedule> GetByUser(string creatorPhone) =>
			_schedules.Values.Where(s => s.CreatorPhone == creatorPhone).ToList();

		public IEnumerable<TeamSchedule> GetAll() => _schedules.Values.ToList();

		public bool Delete(Guid id, string creatorPhone)
		{
			if (_schedules.TryGetValue(id, out var schedule) && schedule.CreatorPhone == creatorPhone)
			{
				return _schedules.TryRemove(id, out _);
			}
			return false;
		}

		private string GenerateUniqueTeamCode()
		{
			string code;
			do
			{
				var chars = new char[6];
				for (int i = 0; i < chars.Length; i++) chars[i] = JoinCodeChars[Random.Shared.Next(JoinCodeChars.Length)];
				code = new string(chars);
			} while (_schedules.Values.Any(s => s.TeamCode == code));
			return code;
		}

		public TeamSchedule Create(string name, string creatorPhone, List<DayOfWeek> days, TimeSpan startTime, int durationMinutes, DateTime startDate, DateTime? endDate)
		{
			var schedule = new TeamSchedule
			{
				Name = name,
				CreatorPhone = creatorPhone,
				DaysToRun = days,
				StartTime = startTime,
				DurationMinutes = durationMinutes,
				StartDate = startDate, 
				EndDate = endDate,     
				TeamCode = GenerateUniqueTeamCode()
			};
			_schedules[schedule.Id] = schedule;
			return schedule;
		}

		public void Update(TeamSchedule schedule)
		{
			_schedules[schedule.Id] = schedule;
		}
	}
}