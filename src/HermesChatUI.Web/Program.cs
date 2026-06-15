using HermesChatUI.Core.Interfaces;
using HermesChatUI.Infrastructure.Data;
using HermesChatUI.Infrastructure.Services;
using HermesChatUI.Web.Components;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database — InMemory; swap to SQL Server later with one line
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseInMemoryDatabase("HermesChatUI"));

// Repositories
builder.Services.AddScoped<IChatSessionRepository, ChatSessionRepository>();
builder.Services.AddScoped<IChatMessageRepository, ChatMessageRepository>();

// Hermes API client
builder.Services.AddHttpClient<IHermesApiClient, HermesApiClient>();

// Application services
builder.Services.AddScoped<IChatService, ChatService>();

// Blazor
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Seed database
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
