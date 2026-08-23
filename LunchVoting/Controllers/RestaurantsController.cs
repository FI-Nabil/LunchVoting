using LunchVoting.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace LunchVoting.Controllers
{
	[Route("[controller]/[action]")]
	public class RestaurantsController : Controller
	{
		private readonly IRestaurantRepository _restaurantRepository;
		private readonly ISessionRepository _sessionRepository;

		public RestaurantsController(
			IRestaurantRepository restaurantRepository,
			ISessionRepository sessionRepository)
		{
			_restaurantRepository = restaurantRepository;
			_sessionRepository = sessionRepository;
		}

		[HttpPost]
		public IActionResult GetRestaurants(Guid sessionId)
		{
			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			var restaurants = _restaurantRepository.GetAllRestaurentsForSession(sessionId);
			var sorted = restaurants
				.OrderByDescending(r => r.TotalPoints)
				.ThenByDescending(r => r.FirstChoiceCount)
				.ThenBy(r => Guid.NewGuid())
				.ToList();
			var rankDict = sorted.Select((r, i) => new { r.Id, Rank = i + 1 })
				.ToDictionary(x => x.Id, x => x.Rank);
			var result = restaurants
				.OrderBy(r => r.CreatedAt)
				.Select(r => new { id = r.Id, name = r.Name, totalPoints = r.TotalPoints, rank = rankDict[r.Id] })
				.ToList();

			return Json(result);
		}

		[HttpPost]
		public IActionResult AddRestaurant(Guid sessionId, string name)
		{
			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			if (session.IsClosed)
			{
				return BadRequest("This session is closed.");
			}

			if (string.IsNullOrWhiteSpace(name))
			{
				return BadRequest("Restaurant name is required.");
			}

			name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", " ").Trim();

			if (name.Length > 32)
			{
				return BadRequest("Restaurant name cannot exceed 32 characters.");
			}

			if (_restaurantRepository.ExistsByName(sessionId, name))
			{
				return BadRequest($"'{name}' has already been suggested!");
			}

			var restaurant = _restaurantRepository.AddRestaurent(sessionId, name);
			return Json(restaurant);
		}

		[HttpPost]
		public IActionResult VoteRestaurant(Guid sessionId, [FromForm] List<Guid> rankedRestaurantIds)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to vote.");
			}

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			if (session.IsClosed)
			{
				return BadRequest("This session is closed.");
			}

			if (rankedRestaurantIds == null || rankedRestaurantIds.Count < 1 || rankedRestaurantIds.Count > 3)
			{
				return BadRequest("You must select between 1 and 3 restaurants.");
			}

			if (rankedRestaurantIds.Distinct().Count() != rankedRestaurantIds.Count)
			{
				return BadRequest("Duplicate restaurants are not allowed in ranked choices.");
			}

			var existingRestaurants = _restaurantRepository.GetAllRestaurentsForSession(sessionId).Select(r => r.Id).ToHashSet();
			if (!rankedRestaurantIds.All(id => existingRestaurants.Contains(id)))
			{
				return BadRequest("One or more selected restaurants are invalid for this session.");
			}

			if (session.VoterPhones.ContainsKey(userPhone))
			{
				return Conflict("You've already voted in this session.");
			}

			if (!_sessionRepository.TryRegisterVoter(sessionId, userPhone, rankedRestaurantIds))
			{
				return Conflict("You've already voted in this session.");
			}

			for (int i = 0; i < rankedRestaurantIds.Count; i++)
			{
				var rId = rankedRestaurantIds[i];
				int points = i == 0 ? 3 : (i == 1 ? 2 : 1);
				int firstChoiceCount = i == 0 ? 1 : 0;
				_restaurantRepository.AddPoints(sessionId, rId, points, firstChoiceCount);
			}

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult UndoVote(Guid sessionId)
		{
			var userPhone = AuthController.GetValidatedUserPhone(HttpContext);
			if (string.IsNullOrEmpty(userPhone))
			{
				return Unauthorized("You must be logged in to undo your vote.");
			}

			var session = _sessionRepository.GetSessionById(sessionId);
			if (session is null)
			{
				return NotFound("No session found with that id.");
			}

			if (session.IsClosed)
			{
				return BadRequest("This session is closed.");
			}

			if (!session.VoterPhones.TryGetValue(userPhone, out var votedIds))
			{
				return BadRequest("You have not voted in this session.");
			}

			for (int i = 0; i < votedIds.Count; i++)
			{
				var rId = votedIds[i];
				int points = i == 0 ? 3 : (i == 1 ? 2 : 1);
				int firstChoiceCount = i == 0 ? 1 : 0;
				_restaurantRepository.SubtractPoints(sessionId, rId, points, firstChoiceCount);
			}

			if (!_sessionRepository.TryRemoveVoter(sessionId, userPhone))
			{
				return BadRequest("Failed to undo vote.");
			}

			return Json(new { success = true });
		}

		[HttpPost]
		public IActionResult SimulateConcurrentVotes(Guid sessionId, Guid restaurantId, int totalVotes = 500)
		{
			var restaurant = _restaurantRepository
				.GetAllRestaurentsForSession(sessionId)
				.FirstOrDefault(r => r.Id == restaurantId);

			if (restaurant is null)
			{
				return NotFound($"No restaurant found with id {restaurantId} in this session.");
			}

			int startCount = restaurant.TotalPoints;

			var options = new ParallelOptions
			{
				MaxDegreeOfParallelism = 50
			};

			Parallel.For(0, totalVotes, options, i =>
			{
				_restaurantRepository.AddPoints(sessionId, restaurantId, 3, 1);
			});

			int endCount = restaurant.TotalPoints;

			return Json(new
			{
				RestaurantName = restaurant.Name,
				VotesBeforeTest = startCount,
				SimulatedVotesAdded = totalVotes,
				VotesAfterTest = endCount,
				IsThreadSafe = (endCount == startCount + totalVotes * 3)
			});
		}

		[HttpGet]
		public IActionResult GetTrendingRestaurants()
		{
			var closedSessions = _sessionRepository.GetHistory().ToList();

			var tier1 = new List<string>();
			var tier2 = new List<string>();
			var tier3 = new List<string>();

			foreach (var session in closedSessions)
			{
				var restaurants = _restaurantRepository.GetAllRestaurentsForSession(session.Id)
					.OrderByDescending(r => r.TotalPoints)
					.ThenByDescending(r => r.FirstChoiceCount)
					.ThenBy(r => r.CreatedAt)
					.ToList();

				if (restaurants.Count > 0) tier1.Add(restaurants[0].Name);
				if (restaurants.Count > 1) tier2.Add(restaurants[1].Name);
				if (restaurants.Count > 2) tier3.Add(restaurants[2].Name);
			}

			IEnumerable<string> OrderTierByFrequency(List<string> tier)
			{
				return tier
					.GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
					.OrderByDescending(group => group.Count())
					.Select(group => group.First());
			}

			var combinedTiers = OrderTierByFrequency(tier1)
				.Concat(OrderTierByFrequency(tier2))
				.Concat(OrderTierByFrequency(tier3));

			var uniqueTrending = new List<string>();
			var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			foreach (var name in combinedTiers)
			{
				if (seenNames.Add(name))
				{
					uniqueTrending.Add(name);
					if (uniqueTrending.Count == 5) break;
				}
			}

			return Json(uniqueTrending);
		}
	}
}