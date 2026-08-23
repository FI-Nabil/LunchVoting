# 🍽️ LunchVoting

A lightweight internal tool that lets teams decide where to go for lunch — suggest restaurants, vote, and let the results speak for themselves. No more chaos in Slack threads.

## Overview

LunchVoting started as a simple "suggest and vote" tool and has grown into a full-featured session-based voting platform supporting multiple teams, ranked-choice voting, recurring sessions, and cross-session analytics.

- **Backend:** ASP.NET Core Web API
- **Frontend:** HTML/CSS with jQuery and Knockout.js
- **Storage:** In-memory (no database setup required — see [Limitations](#known-limitations--assumptions))

## Features

### Core voting (v1)
- Anyone can suggest a restaurant by name
- Anyone can vote for a restaurant
- Live-sorted list showing restaurants by vote count
- Supports multiple simultaneous users

### Sessions (Phase 2)
- **Sessions** scope restaurants and votes to a specific team/event — no cross-contamination between teams
- Shareable join code/link for each session
- **Custom or fixed-duration** session timers
- Only the session **creator** can close a session; sessions can also auto-close on schedule
- Dedicated **"My Sessions"** area for creators to manage what they've made
- **Tie handling:** winner is chosen randomly among tied restaurants when a session closes
- **Duplicate-vote prevention** without requiring accounts — each browser is treated as a distinct voter
- **Near-live results** via polling (results refresh automatically every ~4 seconds, no manual refresh needed)
- **Session history:** closed sessions remain viewable via their join code, showing final results

### Accounts & session management
- **Login/logout by phone number**
- Session creators can **edit session name and voting time** from the homepage
- Time edits support **adding or removing time** relative to the current session duration
- **Live countdown** showing time remaining on an active session
- General UI restructuring and polish

### Ranked choice, co-hosts & analytics
- **Ranked-choice voting:** voters rank their top 3 restaurant preferences instead of casting a single vote; rankings are weighted by choice order
- **Co-hosts:** session creators can add co-hosts who can manage all aspects of a session except adding further co-hosts
- **Trending Restaurants:** a leaderboard shown on the session page, built from all closed sessions — winners are ranked by frequency first, with 2nd/3rd-place finishes factored in as tiebreakers/secondary weight; the top 5 restaurants are displayed

### Recurring sessions
- Sessions can be configured to recur automatically (e.g., every weekday) instead of requiring manual creation each time

## Tech Stack

| Layer      | Technology                                  |
|------------|----------------------------------------------|
| Backend    | ASP.NET Core Web API (.NET 10)               |
| Frontend   | HTML, CSS, jQuery, Knockout.js               |
| Storage    | In-memory repositories                       |
| Auth       | Phone-number-based login (no third-party auth) |

## Project Structure

```
LunchVoting/
├── Controllers/
│   ├── AuthController.cs          # Phone number login/logout
│   ├── RestaurantsController.cs   # Restaurant suggestions & voting
│   └── SessionsController.cs      # Session creation, editing, closing, history
├── Models/
│   ├── Restaurant.cs
│   ├── Session.cs
│   └── TeamSchedule.cs            # Recurring session scheduling
├── Repositories/
│   ├── IRestaurantRepository.cs / InMemoryRestaurantRepository.cs
│   ├── ISessionRepository.cs / InMemorySessionRepository.cs
│   ├── ITeamScheduleRepository.cs / InMemoryTeamScheduleRepository.cs
│   └── IUserRepository.cs / InMemoryUserRepository.cs
├── Services/
│   └── SessionSchedulerService.cs # Handles recurring/auto-closing sessions
├── wwwroot/
│   ├── home.html / home.js        # Landing page — create/join/manage sessions
│   ├── session.html / app.js      # Voting page for an active/closed session
│   └── style.css
├── Program.cs
├── appsettings.json
└── LunchVoting.csproj
```

## Getting Started

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/download) (version 10.0 or later)
- A modern web browser

Check your .NET installation:
```bash
dotnet --version
```

### Installation

1. **Clone the repository**
   ```bash
   git clone https://github.com/FI-Nabil/LunchVoting.git
   cd LunchVoting
   ```

2. **Restore dependencies**
   ```bash
   cd LunchVoting
   dotnet restore
   ```

3. **Run the app**
   ```bash
   dotnet run
   ```

4. **Open the app**
   The console output will show the local URL (typically something like `http://localhost:5000` or `https://localhost:5001`). Open it in your browser to reach the homepage.

### Trying it out
1. Log in with a phone number.
2. Create a session (choose a fixed or custom voting duration, or set it to recur).
3. Share the session's join code/link with teammates.
4. Suggest restaurants and rank your top 3 preferences.
5. Watch the results update automatically as votes come in.
6. Close the session (as creator/co-host) or let it auto-close — check the winner and the full breakdown.
7. Revisit the session anytime via its join code to see historical results, and check the homepage for **Trending Restaurants** across past sessions.

## Known Limitations & Assumptions

- **No persistent database:** all data is stored in memory for v1+ and will be lost on server restart. Adding a persistent store (e.g., SQLite/EF Core) is a natural next step if this becomes a longer-term tool.
- **No formal authentication:** login is phone-number based with no verification (e.g., OTP) layer — sufficient for an internal trust-based team tool, not suitable as-is for anything public-facing.
- **Voter identity is browser-based** where accounts aren't involved (e.g., anonymous voting scenarios) — clearing cookies or switching browsers could in theory allow a duplicate vote.
- **Tie-breaking is random** by design, per the original requirement, rather than using a runoff or secondary criteria.

## Roadmap / Ideas for Future Phases

- Persistent storage (SQLite/EF Core) for durability across restarts
- Real-time updates via SignalR/WebSockets instead of polling
- Phone number verification (OTP) for login
- Admin/reporting view for cross-team analytics beyond "Trending Restaurants"
- Configurable tie-break strategies (e.g., runoff vote instead of random pick)
