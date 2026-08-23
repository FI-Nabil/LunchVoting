using LunchVoting.Repositories;

namespace LunchVoting.Services
{
	public class SessionSchedulerService : BackgroundService
	{
		private readonly IServiceProvider _serviceProvider;

		public SessionSchedulerService(IServiceProvider serviceProvider)
		{
			_serviceProvider = serviceProvider;
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while (!stoppingToken.IsCancellationRequested)
			{
				using (var scope = _serviceProvider.CreateScope())
				{
					var teamRepo = scope.ServiceProvider.GetRequiredService<ITeamScheduleRepository>();
					var sessionRepo = scope.ServiceProvider.GetRequiredService<ISessionRepository>();

					var now = DateTime.Now; 
					var schedules = teamRepo.GetAll();

					foreach (var schedule in schedules)
					{
						
						if (now.Date >= schedule.StartDate.Date &&
						   (!schedule.EndDate.HasValue || now.Date <= schedule.EndDate.Value.Date))
						{
							
							var dailyEndTime = schedule.StartTime.Add(TimeSpan.FromMinutes(schedule.DurationMinutes));

							
							if (schedule.DaysToRun.Contains(now.DayOfWeek) &&
								now.TimeOfDay >= schedule.StartTime &&
								now.TimeOfDay <= dailyEndTime &&
								(!schedule.LastRunDate.HasValue || schedule.LastRunDate.Value.Date != now.Date))
							{
								var session = sessionRepo.CreateSession(schedule.Name, TimeSpan.FromMinutes(schedule.DurationMinutes), schedule.CreatorPhone);

								
								var timeAlreadyPassed = now.TimeOfDay - schedule.StartTime;
								session.ExpiresAt = session.ExpiresAt.Subtract(timeAlreadyPassed);

								session.ParentTeamCode = schedule.TeamCode;
								schedule.LastRunDate = now.Date;
							}
						}
					}
				}
				await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
			}
		}
	}
}