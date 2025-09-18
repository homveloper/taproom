using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories;

public interface IChannelRepository
{
    Task<ErrorOr<Channel>> CreateChannelAsync(Channel channel);
    Task<ErrorOr<Channel?>> GetChannelAsync(string channelId);
    Task<ErrorOr<IEnumerable<Channel>>> GetAllChannelsAsync();
    Task<ErrorOr<Success>> UpdateChannelAsync(Channel channel);
    Task<ErrorOr<Success>> DeleteChannelAsync(string channelId);
    Task<ErrorOr<bool>> AddUserToChannelAsync(string channelId, string userId);
    Task<ErrorOr<bool>> RemoveUserFromChannelAsync(string channelId, string userId);
    Task<ErrorOr<bool>> ChannelExistsAsync(string channelId);
    Task<ErrorOr<Success>> UpdateLastActivityAsync(string channelId, DateTime lastActivityAt);
}