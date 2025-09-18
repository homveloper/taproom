using System.ComponentModel.DataAnnotations;

namespace Taproom.Models.DTOs;

// Request models
public record SendMessageRequest(
    [Required, StringLength(50, MinimumLength = 1)] string ChannelId,
    [Required, StringLength(500, MinimumLength = 1)] string Content
);

public record JoinChannelRequest(
    [Required, StringLength(50, MinimumLength = 1)] string ChannelName
);

public record SessionRequest(
    [Required, StringLength(50, MinimumLength = 1)] string Nickname
);

// Response models
public record MessageResponse(
    string Id,
    string ChannelId,
    string UserId,
    string Nickname,
    string Content,
    string Type,
    DateTime Timestamp
)
{
    public static MessageResponse FromMessage(Message message) => new(
        message.Id,
        message.ChannelId,
        message.UserId,
        message.Nickname,
        message.Content,
        message.Type.ToString(),
        message.Timestamp
    );
}

public record MessageHistoryResponse(
    IEnumerable<MessageResponse> Messages,
    bool HasMore,
    string? NextCursor
);

public record ChannelInfo(
    string Id,
    string Name,
    string? Description,
    int UserCount,
    DateTime LastActivityAt,
    bool IsActive
)
{
    public static ChannelInfo FromChannel(Channel channel, bool isActive = false) => new(
        channel.Id,
        channel.Name,
        channel.Description,
        channel.ActiveUsers.Count,
        channel.LastActivityAt,
        isActive
    );
}

public record ChannelJoinResponse(
    ChannelInfo Channel,
    IEnumerable<MessageResponse> RecentMessages,
    int UserCount
);

public record ChannelListResponse(
    IEnumerable<ChannelInfo> Channels
);

public record SessionResponse(
    string SessionId,
    string Nickname,
    string? CurrentChannelId
)
{
    public static SessionResponse FromSession(UserSession session) => new(
        session.Id,
        session.Nickname,
        session.CurrentChannelId
    );
}

public record ErrorResponse(
    string Error,
    string Code,
    object? Details = null
);