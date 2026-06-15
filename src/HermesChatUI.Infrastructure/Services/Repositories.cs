using HermesChatUI.Core.Interfaces;
using HermesChatUI.Core.Models;
using HermesChatUI.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HermesChatUI.Infrastructure.Services;

public class ChatSessionRepository : IChatSessionRepository
{
    private readonly AppDbContext _db;

    public ChatSessionRepository(AppDbContext db) => _db = db;

    public async Task<IEnumerable<ChatSession>> GetAllAsync() =>
        await _db.ChatSessions.OrderByDescending(s => s.UpdatedAt).ToListAsync();

    public async Task<ChatSession?> GetByIdAsync(Guid id) =>
        await _db.ChatSessions.FindAsync(id);

    public async Task<ChatSession?> GetByIdWithMessagesAsync(Guid id) =>
        await _db.ChatSessions
            .Include(s => s.Messages.OrderBy(m => m.Timestamp))
            .FirstOrDefaultAsync(s => s.Id == id);

    public async Task<ChatSession> AddAsync(ChatSession session)
    {
        _db.ChatSessions.Add(session);
        await _db.SaveChangesAsync();
        return session;
    }

    public async Task UpdateAsync(ChatSession session)
    {
        session.UpdatedAt = DateTime.UtcNow;
        _db.ChatSessions.Update(session);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var session = await _db.ChatSessions.FindAsync(id);
        if (session is not null)
        {
            _db.ChatSessions.Remove(session);
            await _db.SaveChangesAsync();
        }
    }
}

public class ChatMessageRepository : IChatMessageRepository
{
    private readonly AppDbContext _db;

    public ChatMessageRepository(AppDbContext db) => _db = db;

    public async Task<IEnumerable<ChatMessage>> GetBySessionIdAsync(Guid sessionId) =>
        await _db.ChatMessages.Where(m => m.SessionId == sessionId).OrderBy(m => m.Timestamp).ToListAsync();

    public async Task<ChatMessage> AddAsync(ChatMessage message)
    {
        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync();
        return message;
    }
}
