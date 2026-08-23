namespace LunchVoting.Models
{
	public class TeamSchedule
	{
		public Guid Id { get; set; } = Guid.NewGuid();
		public string Name { get; set; } = string.Empty;
		public string TeamCode { get; set; } = string.Empty;
		public string CreatorPhone { get; set; } = string.Empty;
		public List<DayOfWeek> DaysToRun { get; set; } = new();
		public TimeSpan StartTime { get; set; }
		public int DurationMinutes { get; set; }
		public DateTime? LastRunDate { get; set; }
		public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
		public DateTime StartDate { get; set; }
		public DateTime? EndDate { get; set; }
	}
}