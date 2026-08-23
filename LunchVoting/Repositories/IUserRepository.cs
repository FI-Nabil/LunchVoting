namespace LunchVoting.Repositories
{
	public interface IUserRepository
	{
		void RegisterUser(string phoneNumber);
		bool UserExists(string phoneNumber);
	}
}
