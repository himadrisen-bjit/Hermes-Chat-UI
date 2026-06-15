using HermesChatUI.Core.Models;

namespace HermesChatUI.Core.Interfaces;

public interface IChatSessionRepository
{
    Task<IEnumerable<ChatSession>> GetAllAsync();
    Task<ChatSession?> GetByIdAsync(Guid id);
    Task<ChatSession?> GetByIdWithMessagesAsync(Guid id);
    Task<ChatSession> AddAsync(ChatSession session);
    Task UpdateAsync(ChatSession session);
    Task DeleteAsync(Guid id);
}

public interface IChatMessageRepository
{
    Task<IEnumerable<ChatMessage>> GetBySessionIdAsync(Guid sessionId);
    Task<ChatMessage> AddAsync(ChatMessage message);
}
