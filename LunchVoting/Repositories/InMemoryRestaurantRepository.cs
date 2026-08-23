using System.Collections.Concurrent;
using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public class InMemoryRestaurantRepository : IRestaurantRepository
	{
		private readonly ConcurrentDictionary<Guid, Restaurant> _restaurants = new();

		public IEnumerable<Restaurant> GetAllRestaurentsForSession(Guid sessionId)
		{
			return _restaurants.Values
				.Where(r => r.SessionId == sessionId)
				.ToList();
		}

		public Restaurant AddRestaurent(Guid sessionId, string name)
		{
			var restaurant = new Restaurant
			{
				SessionId = sessionId,
				Name = name.Trim()
			};
			_restaurants[restaurant.Id] = restaurant;
			return restaurant;
		}

		public bool AddPoints(Guid sessionId, Guid restaurantId, int points, int firstChoiceCount)
		{
			if (!_restaurants.TryGetValue(restaurantId, out var restaurant))
			{
				return false;
			}

			if (restaurant.SessionId != sessionId)
			{
				return false;
			}

			Interlocked.Add(ref restaurant.TotalPointsBacking, points);
			if (firstChoiceCount > 0)
			{
				Interlocked.Add(ref restaurant.FirstChoiceCountBacking, firstChoiceCount);
			}
			return true;
		}

		public bool SubtractPoints(Guid sessionId, Guid restaurantId, int points, int firstChoiceCount)
		{
			if (!_restaurants.TryGetValue(restaurantId, out var restaurant))
			{
				return false;
			}

			if (restaurant.SessionId != sessionId)
			{
				return false;
			}

			Interlocked.Add(ref restaurant.TotalPointsBacking, -points);
			if (firstChoiceCount > 0)
			{
				Interlocked.Add(ref restaurant.FirstChoiceCountBacking, -firstChoiceCount);
			}
			return true;
		}

		public bool ExistsByName(Guid sessionId, string name)
		{
			return _restaurants.Values.Any(r =>
				r.SessionId == sessionId &&
				string.Equals(r.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
		}
	}
}