using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories;

public interface IMessageRepository
{
    Task<ErrorOr<string>> AddMessageAsync(Message message);
    Task<ErrorOr<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)>> GetMessageHistoryAsync(
        string channelId, string? cursor = null, int limit = 50);
    Task<ErrorOr<Message?>> GetMessageByIdAsync(string channelId, string messageId);
    Task<ErrorOr<IEnumerable<Message>>> GetMessagesAfterAsync(string channelId, string streamId);
}