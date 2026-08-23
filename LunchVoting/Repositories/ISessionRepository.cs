using LunchVoting.Models;

namespace LunchVoting.Repositories
{
	public interface ISessionRepository
	{
		Session CreateSession(string name, TimeSpan duration, string creatorPhone);
		Session? GetSessionByJoinCode(string joinCode);
		Session? GetSessionById(Guid sessionId);
		bool TryRegisterVoter(Guid sessionId, string voterPhone, List<Guid> restaurantIds);
		bool TryRemoveVoter(Guid sessionId, string voterPhone);
		bool TryManualClose(Guid sessionId, string creatorPhone);
		IEnumerable<Session> GetHistory();
		IEnumerable<Session> GetSessionsByUser(string creatorPhone);
		bool ExistsByName(string name, string creatorPhone);
		void UpdateSession(Session session);
		bool DeleteSession(Guid sessionId, string creatorPhone);
		IEnumerable<Session> GetAllSessions();
		Session? GetLatestActiveSessionForTeam(string teamCode);
		Session? GetLastClosedSessionForTeam(string teamCode);

	}
}
