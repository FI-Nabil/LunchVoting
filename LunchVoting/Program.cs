using LunchVoting.Repositories;
using LunchVoting.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddSingleton<IRestaurantRepository, InMemoryRestaurantRepository>();
builder.Services.AddSingleton<ISessionRepository, InMemorySessionRepository>();
builder.Services.AddSingleton<IUserRepository, InMemoryUserRepository>();
builder.Services.AddSingleton<ITeamScheduleRepository, InMemoryTeamScheduleRepository>();
builder.Services.AddHostedService<SessionSchedulerService>();

var app = builder.Build();

app.UseHttpsRedirection();

app.UseDefaultFiles(new DefaultFilesOptions
{
	DefaultFileNames = new List<string> { "home.html" }
});
app.UseStaticFiles(); 

app.MapControllers();

app.Run();
