using System.Collections.Concurrent;

namespace LunchVoting.Repositories
{
	public class InMemoryUserRepository : IUserRepository
	{
		private readonly ConcurrentDictionary<string, byte> _registeredUsers = new();

		public void RegisterUser(string phoneNumber)
		{
			_registeredUsers.TryAdd(phoneNumber, 1);
		}

		public bool UserExists(string phoneNumber)
		{
			return _registeredUsers.ContainsKey(phoneNumber);
		}
	}
}