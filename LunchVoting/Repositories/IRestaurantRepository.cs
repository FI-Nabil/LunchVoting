using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public interface IRestaurantRepository
	{
		IEnumerable<Restaurant> GetAllRestaurentsForSession(Guid sessionId);
		Restaurant AddRestaurent(Guid sessionId, string name);
		bool AddPoints(Guid sessionId, Guid restaurantId, int points, int firstChoiceCount);
		bool SubtractPoints(Guid sessionId, Guid restaurantId, int points, int firstChoiceCount);
		bool ExistsByName(Guid sessionId, string name);
	}
}
