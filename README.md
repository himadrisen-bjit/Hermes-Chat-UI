# Hermes Chat UI

A production-quality Blazor Server web application that serves as a frontend for a locally running **Hermes Agent API Server**.

## Architecture

```
HermesChatUI/
├── src/
│   ├── HermesChatUI.Core/            # Domain models + interfaces (no dependencies)
│   │   ├── Models/                    # ChatSession, ChatMessage, LlmModel
│   │   └── Interfaces/               # IChatService, IHermesApiClient, IRepositories
│   │
│   ├── HermesChatUI.Infrastructure/  # Data access + external services
│   │   ├── Data/                     # AppDbContext (EF Core InMemory)
│   │   └── Services/                 # ChatService, HermesApiClient, Repositories
│   │
│   └── HermesChatUI.Web/            # Blazor Server UI
│       └── Components/
│           ├── Layout/               # MainLayout (sidebar + content)
│           └── Pages/                # Home, ChatPage, Error
│
└── HermesChatUI.sln
```

## Features

| Feature | Implementation |
|---------|---------------|
| Create new sessions | `POST /api/sessions` via sidebar "New Chat" button |
| Chat with Hermes | `POST /v1/chat/completions` (OpenAI-compatible) |
| In-memory database | EF Core `UseInMemoryDatabase` — swap to SQL Server with 1 line |
| Model switching | Dropdown in chat header, persisted per session |
| Token cost tracking | Per-message + per-session cost display |
| Session management | Sidebar with CRUD, auto-title from first message |

## Prerequisites

- .NET 8.0 SDK
- Hermes Agent running with API Server enabled (`gateway.api_server.enabled: true`)

## Quick Start

```bash
# 1. Ensure Hermes API Server is running
hermes gateway run

# 2. Run the Blazor app
cd D:\Projects\Hermes-Chat-UI
dotnet run --project src/HermesChatUI.Web

# 3. Open http://localhost:5082
```

## Configuration

Edit `src/HermesChatUI.Web/appsettings.json`:

```json
{
  "Hermes": {
    "ApiBaseUrl": "http://localhost:8080",
    "ApiToken": "hermes-api-token-2026"
  }
}
```

## Swap to SQL Server

In `Program.cs`, change one line:

```csharp
// Before (InMemory):
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseInMemoryDatabase("HermesChatUI"));

// After (SQL Server):
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer("Server=localhost;Database=HermesChatUI;..."));
```

Add NuGet: `dotnet add package Microsoft.EntityFrameworkCore.SqlServer`

## Hermes API Endpoints Used

| Endpoint | Purpose |
|----------|---------|
| `GET /health` | Health check |
| `GET /v1/models` | List available LLM models |
| `POST /v1/chat/completions` | Send messages (OpenAI-compatible) |
| `X-Hermes-Session-Id` header | Session continuity |

## Future: Real-Time

The architecture is designed for easy SignalR integration:
1. Add `Microsoft.AspNetCore.SignalR.Client` to Infrastructure
2. Inject `HubConnection` in ChatService
3. Subscribe to Hermes events for live streaming responses
