using System.Collections.Concurrent;

namespace LunchVoting.Models
{
	public class Session
	{
		public Guid Id { get; set; } = Guid.NewGuid();
		public string Name { get; set; } = "Team Lunch";
		public string JoinCode { get; set; } = string.Empty;
		public string CreatorPhone { get; set; } = string.Empty;
		public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
		public DateTime ExpiresAt { get; set; }
		public bool IsClosed { get; set; } = false;
		public Guid? WinningRestaurantId { get; set; }
		public string? ParentTeamCode { get; set; }
		public ConcurrentDictionary<string, List<Guid>> VoterPhones { get; set; } = new();
		public ConcurrentDictionary<string, byte> CoHostPhones { get; set; } = new();
		public ConcurrentDictionary<string, byte> PendingCoHostInvites { get; set; } = new();

	}
}
