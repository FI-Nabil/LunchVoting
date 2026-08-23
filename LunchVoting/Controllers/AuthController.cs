using LunchVoting.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LunchVoting.Controllers
{
	[Route("[controller]")]
	public class AuthController : Controller
	{
		public static readonly string ServerInstanceId = Guid.NewGuid().ToString();
		private readonly IUserRepository _userRepository;
		public AuthController(IUserRepository userRepository)
		{
			_userRepository = userRepository;
		}

		public static string? GetValidatedUserPhone(HttpContext context)
		{
			var cookie = context.Request.Cookies["UserPhone"];
			if (string.IsNullOrEmpty(cookie)) return null;

			var parts = cookie.Split('|');
			if (parts.Length == 2 && parts[1] == ServerInstanceId)
			{
				return parts[0];
			}
			context.Response.Cookies.Delete("UserPhone");
			return null;
		}

		[HttpPost("Login")]
		public IActionResult Login(string phoneNumber)
		{
			if (string.IsNullOrEmpty(phoneNumber)) return BadRequest("Phone number is required.");
			if (phoneNumber.Contains(" ")) return BadRequest("Spaces are not allowed in the phone number.");
			if (!System.Text.RegularExpressions.Regex.IsMatch(phoneNumber, "^[0-9]+$")) return BadRequest("Only digits (0-9) are allowed.");
			if (phoneNumber.Length != 11) return BadRequest("Phone number must be exactly 11 digits.");

			_userRepository.RegisterUser(phoneNumber);
			var cookieOptions = new CookieOptions
			{
				HttpOnly = true,
				Secure = true,
				SameSite = SameSiteMode.Strict,
				Expires = DateTimeOffset.UtcNow.AddDays(7)
			};

			var cookieValue = $"{phoneNumber}|{ServerInstanceId}";
			Response.Cookies.Append("UserPhone", cookieValue, cookieOptions);

			return Json(new { success = true });
		}

		[HttpGet("Status")]
		public IActionResult Status()
		{
			var phoneNumber = GetValidatedUserPhone(HttpContext);

			if (string.IsNullOrEmpty(phoneNumber))
			{
				return Unauthorized(new { success = false, message = "Not authenticated." });
			}

			return Json(new { success = true, phoneNumber });
		}

		[HttpPost("Logout")]
		public IActionResult Logout()
		{
			Response.Cookies.Delete("UserPhone");
			return Json(new { success = true });
		}
	}
}