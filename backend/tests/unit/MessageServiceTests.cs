using ErrorOr;
using Moq;
using Xunit;
using Taproom.Models;
using Taproom.Services;
using Taproom.Repositories;

namespace Taproom.Tests.Unit;

public class MessageServiceTests
{
    private readonly Mock<IMessageRepository> _mockMessageRepository;
    private readonly Mock<IChannelRepository> _mockChannelRepository;
    private readonly Mock<IUserSessionRepository> _mockSessionRepository;
    private readonly Mock<IRateLimitRepository> _mockRateLimitRepository;
    private readonly MessageService _messageService;

    private const string ValidChannelId = "test-channel";
    private const string ValidUserId = "test-user";
    private const string ValidNickname = "TestUser";
    private const string ValidContent = "Test message content";
    private const string ValidMessageId = "test-message-id";

    public MessageServiceTests()
    {
        _mockMessageRepository = new Mock<IMessageRepository>();
        _mockChannelRepository = new Mock<IChannelRepository>();
        _mockSessionRepository = new Mock<IUserSessionRepository>();
        _mockRateLimitRepository = new Mock<IRateLimitRepository>();

        _messageService = new MessageService(
            _mockMessageRepository.Object,
            _mockChannelRepository.Object,
            _mockSessionRepository.Object,
            _mockRateLimitRepository.Object);
    }

    #region SendMessageAsync Tests

    [Fact]
    public async Task SendMessageAsync_WithValidInput_ReturnsMessage()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var expectedMessageId = "1234567890-0";

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .ReturnsAsync(expectedMessageId);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedMessageId, result.Value.Id);
        Assert.Equal(ValidChannelId, result.Value.ChannelId);
        Assert.Equal(ValidUserId, result.Value.UserId);
        Assert.Equal(ValidNickname, result.Value.Nickname);
        Assert.Equal(ValidContent, result.Value.Content);
        Assert.Equal(MessageType.User, result.Value.Type);
        Assert.True(result.Value.Timestamp <= DateTime.UtcNow);
        Assert.True(result.Value.Timestamp > DateTime.UtcNow.AddSeconds(-5)); // Within last 5 seconds

        // Verify all dependencies were called correctly
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidUserId), Times.Once);
        _mockChannelRepository.Verify(x => x.ChannelExistsAsync(ValidChannelId), Times.Once);
        _mockRateLimitRepository.Verify(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()), Times.Once);
        _mockRateLimitRepository.Verify(x => x.IncrementDuplicateCountAsync(ValidUserId, ValidContent), Times.Once);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Once);
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateLastSeenAsync(ValidUserId, It.IsAny<DateTime>(), expectedMessageId), Times.Once);
    }

    [Theory]
    [InlineData(null, ValidUserId, ValidNickname, ValidContent, "Channel ID is required")]
    [InlineData("", ValidUserId, ValidNickname, ValidContent, "Channel ID is required")]
    [InlineData("   ", ValidUserId, ValidNickname, ValidContent, "Channel ID is required")]
    [InlineData(ValidChannelId, null, ValidNickname, ValidContent, "User ID is required")]
    [InlineData(ValidChannelId, "", ValidNickname, ValidContent, "User ID is required")]
    [InlineData(ValidChannelId, "   ", ValidNickname, ValidContent, "User ID is required")]
    [InlineData(ValidChannelId, ValidUserId, null, ValidContent, "Nickname is required")]
    [InlineData(ValidChannelId, ValidUserId, "", ValidContent, "Nickname is required")]
    [InlineData(ValidChannelId, ValidUserId, "   ", ValidContent, "Nickname is required")]
    [InlineData(ValidChannelId, ValidUserId, ValidNickname, null, "Message content is required")]
    [InlineData(ValidChannelId, ValidUserId, ValidNickname, "", "Message content is required")]
    [InlineData(ValidChannelId, ValidUserId, ValidNickname, "   ", "Message content is required")]
    public async Task SendMessageAsync_WithInvalidInput_ReturnsValidationError(
        string? channelId, string? userId, string? nickname, string? content, string expectedMessage)
    {
        // Act
        var result = await _messageService.SendMessageAsync(channelId!, userId!, nickname!, content!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WithTooLongContent_ReturnsValidationError()
    {
        // Arrange
        var longContent = new string('a', 501); // 501 characters, exceeds 500 limit

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, longContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Message content too long", result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WithMaxLengthContent_DoesNotThrow()
    {
        // Arrange
        var maxLengthContent = new string('a', 500); // Exactly 500 characters
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, maxLengthContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .ReturnsAsync("test-id");

        // Act & Assert
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, maxLengthContent);

        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(maxLengthContent, result.Value.Content);
    }

    [Fact]
    public async Task SendMessageAsync_WithNonExistentSession_ReturnsUnauthorizedError()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Unauthorized, result.Errors[0].Type);
        Assert.Equal("User session not found", result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WithNonExistentChannel_ReturnsNotFoundError()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(false);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.Errors[0].Type);
        Assert.Contains("Channel not found", result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WhenRateLimited_ReturnsConflictError()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(true);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Conflict, result.Errors[0].Type);
        Assert.Equal("Rate limit exceeded", result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WithDuplicateMessage_ReturnsConflictError()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()))
            .ReturnsAsync(true);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Conflict, result.Errors[0].Type);
        Assert.Equal("Duplicate message detected", result.Errors[0].Description);
    }

    [Fact]
    public async Task SendMessageAsync_WhenTokenConsumptionFails_ReturnsConflictError()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(false);

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Conflict, result.Errors[0].Type);
        Assert.Equal("Rate limit exceeded", result.Errors[0].Description);
    }

    #endregion

    #region GetMessageHistoryAsync Tests

    [Fact]
    public async Task GetMessageHistoryAsync_WithValidInput_ReturnsMessageHistory()
    {
        // Arrange
        var expectedMessages = new List<Message>
        {
            new() { Id = "1", ChannelId = ValidChannelId, UserId = ValidUserId, Content = "Message 1" },
            new() { Id = "2", ChannelId = ValidChannelId, UserId = ValidUserId, Content = "Message 2" }
        };
        var expectedResult = (expectedMessages.AsEnumerable(), HasMore: false, NextCursor: (string?)null);

        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, It.IsAny<string>(), 50))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        var (messages, hasMore, nextCursor) = result.Value;
        Assert.Equal(expectedMessages, messages);
        Assert.False(hasMore);
        Assert.Null(nextCursor);

        _mockChannelRepository.Verify(x => x.ChannelExistsAsync(ValidChannelId), Times.Once);
        _mockMessageRepository.Verify(x => x.GetMessageHistoryAsync(ValidChannelId, It.IsAny<string>(), 50), Times.Once);
    }

    [Fact]
    public async Task GetMessageHistoryAsync_WithCursorAndLimit_PassesParametersCorrectly()
    {
        // Arrange
        const string cursor = "test-cursor";
        const int limit = 25;
        var expectedResult = (Enumerable.Empty<Message>(), HasMore: true, NextCursor: "next-cursor");

        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, cursor, limit))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId, cursor, limit);

        // Assert
        Assert.False(result.IsError);
        var (messages, hasMore, nextCursor) = result.Value;
        Assert.True(hasMore);
        Assert.Equal("next-cursor", nextCursor);

        _mockMessageRepository.Verify(x => x.GetMessageHistoryAsync(ValidChannelId, cursor, limit), Times.Once);
    }

    [Theory]
    [InlineData(null, "Channel ID is required")]
    [InlineData("", "Channel ID is required")]
    [InlineData("   ", "Channel ID is required")]
    public async Task GetMessageHistoryAsync_WithInvalidChannelId_ReturnsValidationError(
        string? channelId, string expectedMessage)
    {
        // Act
        var result = await _messageService.GetMessageHistoryAsync(channelId!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    [InlineData(101)]
    [InlineData(200)]
    public async Task GetMessageHistoryAsync_WithInvalidLimit_ReturnsValidationError(int limit)
    {
        // Act
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId, null, limit);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Limit must be between 1 and 100", result.Errors[0].Description);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public async Task GetMessageHistoryAsync_WithValidLimits_DoesNotThrow(int limit)
    {
        // Arrange
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, It.IsAny<string>(), limit))
            .ReturnsAsync((Enumerable.Empty<Message>(), false, null));

        // Act & Assert
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId, null, limit);
        Assert.False(result.IsError);
        Assert.NotNull(result.Value.Messages);
    }

    [Fact]
    public async Task GetMessageHistoryAsync_WithNonExistentChannel_ReturnsNotFoundError()
    {
        // Arrange
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(false);

        // Act
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.Errors[0].Type);
        Assert.Contains("Channel not found", result.Errors[0].Description);
    }

    #endregion

    #region GetMessageByIdAsync Tests

    [Fact]
    public async Task GetMessageByIdAsync_WithValidInput_ReturnsMessage()
    {
        // Arrange
        var expectedMessage = new Message
        {
            Id = ValidMessageId,
            ChannelId = ValidChannelId,
            UserId = ValidUserId,
            Content = ValidContent
        };

        _mockMessageRepository.Setup(x => x.GetMessageByIdAsync(ValidChannelId, ValidMessageId))
            .ReturnsAsync(expectedMessage);

        // Act
        var result = await _messageService.GetMessageByIdAsync(ValidChannelId, ValidMessageId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedMessage, result.Value);

        _mockMessageRepository.Verify(x => x.GetMessageByIdAsync(ValidChannelId, ValidMessageId), Times.Once);
    }

    [Fact]
    public async Task GetMessageByIdAsync_WithNonExistentMessage_ReturnsNull()
    {
        // Arrange
        _mockMessageRepository.Setup(x => x.GetMessageByIdAsync(ValidChannelId, ValidMessageId))
            .ReturnsAsync((Message?)null);

        // Act
        var result = await _messageService.GetMessageByIdAsync(ValidChannelId, ValidMessageId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);

        _mockMessageRepository.Verify(x => x.GetMessageByIdAsync(ValidChannelId, ValidMessageId), Times.Once);
    }

    [Theory]
    [InlineData(null, ValidMessageId, "Channel ID is required")]
    [InlineData("", ValidMessageId, "Channel ID is required")]
    [InlineData("   ", ValidMessageId, "Channel ID is required")]
    [InlineData(ValidChannelId, null, "Message ID is required")]
    [InlineData(ValidChannelId, "", "Message ID is required")]
    [InlineData(ValidChannelId, "   ", "Message ID is required")]
    public async Task GetMessageByIdAsync_WithInvalidInput_ReturnsValidationError(
        string? channelId, string? messageId, string expectedMessage)
    {
        // Act
        var result = await _messageService.GetMessageByIdAsync(channelId!, messageId!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    #endregion

    #region Integration Scenarios Tests

    [Fact]
    public async Task SendMessageAsync_CallsRepositoriesInCorrectOrder()
    {
        // Arrange
        var callOrder = new List<string>();
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .Callback(() => callOrder.Add("GetSession"))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .Callback(() => callOrder.Add("ChannelExists"))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .Callback(() => callOrder.Add("IsRateLimited"))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()))
            .Callback(() => callOrder.Add("IsDuplicate"))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .Callback(() => callOrder.Add("ConsumeToken"))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IncrementDuplicateCountAsync(ValidUserId, ValidContent))
            .Callback(() => callOrder.Add("IncrementDuplicate"));
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .Callback(() => callOrder.Add("AddMessage"))
            .ReturnsAsync("test-id");
        _mockChannelRepository.Setup(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()))
            .Callback(() => callOrder.Add("UpdateActivity"));
        _mockSessionRepository.Setup(x => x.UpdateLastSeenAsync(ValidUserId, It.IsAny<DateTime>(), It.IsAny<string>()))
            .Callback(() => callOrder.Add("UpdateLastSeen"));

        // Act
        await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert - Verify the correct order of operations
        var expectedOrder = new[]
        {
            "GetSession",
            "ChannelExists",
            "IsRateLimited",
            "IsDuplicate",
            "ConsumeToken",
            "IncrementDuplicate",
            "AddMessage",
            "UpdateActivity",
            "UpdateLastSeen"
        };

        Assert.Equal(expectedOrder, callOrder);
    }

    [Fact]
    public async Task SendMessageAsync_WhenRepositoryThrowsException_DoesNotCallSubsequentOperations()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, ValidContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act & Assert
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, ValidContent);

        // Assert
        Assert.True(result.IsError);

        // Verify that subsequent operations were not called
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
        _mockSessionRepository.Verify(x => x.UpdateLastSeenAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region Edge Cases and Boundary Tests

    [Fact]
    public async Task SendMessageAsync_WithSpecialCharacters_HandlesCorrectly()
    {
        // Arrange
        const string specialContent = "Hello! 🎉 Special chars: @#$%^&*()_+-={}[]|\\:;\"'<>?,./`~";
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, specialContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .ReturnsAsync("test-id");

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, specialContent);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(specialContent, result.Value.Content);
    }

    [Fact]
    public async Task SendMessageAsync_WithUnicodeContent_HandlesCorrectly()
    {
        // Arrange
        const string unicodeContent = "こんにちは 世界! 🌍 Здравствуй мир! العالم مرحبا";
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockRateLimitRepository.Setup(x => x.IsRateLimitedAsync(ValidUserId))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.IsDuplicateMessageAsync(ValidUserId, unicodeContent, It.IsAny<int>()))
            .ReturnsAsync(false);
        _mockRateLimitRepository.Setup(x => x.ConsumeTokenAsync(ValidUserId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .ReturnsAsync("test-id");

        // Act
        var result = await _messageService.SendMessageAsync(ValidChannelId, ValidUserId, ValidNickname, unicodeContent);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(unicodeContent, result.Value.Content);
    }

    [Fact]
    public async Task GetMessageHistoryAsync_WithEmptyResult_ReturnsEmptyCollection()
    {
        // Arrange
        var emptyResult = (Enumerable.Empty<Message>(), HasMore: false, NextCursor: (string?)null);

        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, It.IsAny<string>(), 50))
            .ReturnsAsync(emptyResult);

        // Act
        var result = await _messageService.GetMessageHistoryAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        var (messages, hasMore, nextCursor) = result.Value;
        Assert.NotNull(messages);
        Assert.Empty(messages);
        Assert.False(hasMore);
        Assert.Null(nextCursor);
    }

    #endregion
}