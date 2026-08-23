using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public interface ITeamScheduleRepository
	{
		TeamSchedule Create(string name, string creatorPhone, List<DayOfWeek> days, TimeSpan startTime, int durationMinutes);
		TeamSchedule? GetByTeamCode(string teamCode);
		IEnumerable<TeamSchedule> GetByUser(string creatorPhone);
		IEnumerable<TeamSchedule> GetAll();
		bool Delete(Guid id, string creatorPhone);
		
		TeamSchedule Create(string name, string creatorPhone, List<DayOfWeek> days, TimeSpan startTime, int durationMinutes, DateTime startDate, DateTime? endDate);
		void Update(TeamSchedule schedule);
	}
}