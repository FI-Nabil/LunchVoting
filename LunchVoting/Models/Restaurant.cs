namespace LunchVoting.Models
{
	public class Restaurant
	{
		public Guid Id { get; set; } = Guid.NewGuid();
		public Guid SessionId { get; set; }
		public string Name { get; set; } = string.Empty;
		public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

		public int TotalPointsBacking;
		public int TotalPoints => TotalPointsBacking;

		public int FirstChoiceCountBacking;
		public int FirstChoiceCount => FirstChoiceCountBacking;
	}
}
