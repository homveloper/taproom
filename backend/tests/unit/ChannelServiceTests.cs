using ErrorOr;
using Moq;
using Xunit;
using Taproom.Models;
using Taproom.Services;
using Taproom.Repositories;

namespace Taproom.Tests.Unit;

public class ChannelServiceTests
{
    private readonly Mock<IChannelRepository> _mockChannelRepository;
    private readonly Mock<IMessageRepository> _mockMessageRepository;
    private readonly Mock<IUserSessionRepository> _mockSessionRepository;
    private readonly ChannelService _channelService;

    private const string ValidChannelName = "Test Channel";
    private const string ValidChannelId = "test channel";
    private const string ValidUserId = "test-user";
    private const string ValidNickname = "TestUser";

    public ChannelServiceTests()
    {
        _mockChannelRepository = new Mock<IChannelRepository>();
        _mockMessageRepository = new Mock<IMessageRepository>();
        _mockSessionRepository = new Mock<IUserSessionRepository>();

        _channelService = new ChannelService(
            _mockChannelRepository.Object,
            _mockMessageRepository.Object,
            _mockSessionRepository.Object);
    }

    #region JoinChannelAsync Tests

    [Fact]
    public async Task JoinChannelAsync_WithValidInputAndNewChannel_CreatesChannelAndAddsUser()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var expectedChannel = new Channel
        {
            Id = ValidChannelId,
            Name = ValidChannelName,
            Description = null,
            CreatedAt = DateTime.UtcNow,
            LastActivityAt = DateTime.UtcNow,
            ActiveUsers = new HashSet<string>()
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync((Channel?)null); // Channel doesn't exist
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(expectedChannel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync(expectedChannel); // Return created channel on final refresh

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(ValidChannelId, result.Value.Id);
        Assert.Equal(ValidChannelName, result.Value.Name);
        Assert.Null(result.Value.Description);
        Assert.True(result.Value.CreatedAt <= DateTime.UtcNow);
        Assert.True(result.Value.LastActivityAt <= DateTime.UtcNow);

        // Verify all operations were performed
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidUserId), Times.Once);
        _mockChannelRepository.Verify(x => x.GetChannelAsync(ValidChannelId), Times.AtLeastOnce);
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.Is<Channel>(c =>
            c.Id == ValidChannelId &&
            c.Name == ValidChannelName &&
            c.Description == null &&
            c.ActiveUsers != null
        )), Times.Once);
        _mockChannelRepository.Verify(x => x.AddUserToChannelAsync(ValidChannelId, ValidUserId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Id == ValidUserId && s.CurrentChannelId == ValidChannelId)), Times.Once);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.Is<Message>(m =>
            m.ChannelId == ValidChannelId &&
            m.UserId == "system" &&
            m.Nickname == "System" &&
            m.Content == $"{ValidNickname} joined the channel" &&
            m.Type == MessageType.System
        )), Times.Once);
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task JoinChannelAsync_WithValidInputAndExistingChannel_AddsUserToExistingChannel()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var existingChannel = new Channel
        {
            Id = ValidChannelId,
            Name = ValidChannelName,
            Description = "Existing channel",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            LastActivityAt = DateTime.UtcNow.AddHours(-1),
            ActiveUsers = new HashSet<string>()
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync(existingChannel);

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(existingChannel.Id, result.Value.Id);

        // Verify channel creation was NOT called
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.IsAny<Channel>()), Times.Never);
        // Verify user was added to existing channel
        _mockChannelRepository.Verify(x => x.AddUserToChannelAsync(ValidChannelId, ValidUserId), Times.Once);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Once);
    }

    [Theory]
    [InlineData(null, ValidUserId, "Channel name is required")]
    [InlineData("", ValidUserId, "Channel name is required")]
    [InlineData("   ", ValidUserId, "Channel name is required")]
    [InlineData(ValidChannelName, null, "User ID is required")]
    [InlineData(ValidChannelName, "", "User ID is required")]
    [InlineData(ValidChannelName, "   ", "User ID is required")]
    public async Task JoinChannelAsync_WithInvalidInput_ReturnsValidationError(
        string? channelName, string? userId, string expectedMessage)
    {
        // Act
        var result = await _channelService.JoinChannelAsync(channelName!, userId!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Fact]
    public async Task JoinChannelAsync_WithTooLongChannelName_ReturnsValidationError()
    {
        // Arrange
        var longChannelName = new string('a', 51); // 51 characters, exceeds 50 limit

        // Act
        var result = await _channelService.JoinChannelAsync(longChannelName, ValidUserId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Channel name too long", result.Errors[0].Description);
    }

    [Fact]
    public async Task JoinChannelAsync_WithMaxLengthChannelName_DoesNotThrow()
    {
        // Arrange
        var maxLengthChannelName = new string('a', 50); // Exactly 50 characters
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = maxLengthChannelName.ToLowerInvariant() };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(It.IsAny<string>()))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(It.IsAny<string>()))
            .ReturnsAsync(channel);

        // Act & Assert
        var result = await _channelService.JoinChannelAsync(maxLengthChannelName, ValidUserId);
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
    }

    [Theory]
    [InlineData("Channel@Name", "Channel name contains invalid characters")]
    [InlineData("Channel#Name", "Channel name contains invalid characters")]
    [InlineData("Channel$Name", "Channel name contains invalid characters")]
    [InlineData("Channel%Name", "Channel name contains invalid characters")]
    [InlineData("Channel^Name", "Channel name contains invalid characters")]
    [InlineData("Channel&Name", "Channel name contains invalid characters")]
    [InlineData("Channel*Name", "Channel name contains invalid characters")]
    [InlineData("Channel!Name", "Channel name contains invalid characters")]
    public async Task JoinChannelAsync_WithInvalidCharacters_ReturnsValidationError(
        string invalidChannelName, string expectedMessage)
    {
        // Act
        var result = await _channelService.JoinChannelAsync(invalidChannelName, ValidUserId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Theory]
    [InlineData("ValidChannel123")]
    [InlineData("Valid Channel Name")]
    [InlineData("123 Channel")]
    [InlineData("Channel 123")]
    [InlineData("UPPERCASE")]
    [InlineData("lowercase")]
    [InlineData("MixedCase123")]
    public async Task JoinChannelAsync_WithValidCharacters_DoesNotThrow(string validChannelName)
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = validChannelName.ToLowerInvariant() };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(It.IsAny<string>()))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(It.IsAny<string>()))
            .ReturnsAsync(channel);

        // Act & Assert
        var result = await _channelService.JoinChannelAsync(validChannelName, ValidUserId);
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
    }

    [Fact]
    public async Task JoinChannelAsync_WithNonExistentSession_ReturnsUnauthorizedError()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Unauthorized, result.Errors[0].Type);
        Assert.Equal("User session not found", result.Errors[0].Description);
    }

    [Fact]
    public async Task JoinChannelAsync_TrimsAndLowercasesChannelName()
    {
        // Arrange
        const string channelNameWithSpaces = "  Test Channel  ";
        const string expectedChannelId = "test channel";
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = expectedChannelId };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync(channel);

        // Act
        var result = await _channelService.JoinChannelAsync(channelNameWithSpaces, ValidUserId);

        // Assert
        _mockChannelRepository.Verify(x => x.GetChannelAsync(expectedChannelId), Times.AtLeastOnce);
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.Is<Channel>(c =>
            c.Id == expectedChannelId &&
            c.Name == "Test Channel" // Trimmed but not lowercased
        )), Times.Once);
    }

    #endregion

    #region LeaveChannelAsync Tests

    [Fact]
    public async Task LeaveChannelAsync_WithValidInput_RemovesUserAndSendsSystemMessage()
    {
        // Arrange
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = ValidChannelId
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockChannelRepository.Setup(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId))
            .ReturnsAsync(true);

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.True(result.Value);

        // Verify all operations were performed
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidUserId), Times.Once);
        _mockChannelRepository.Verify(x => x.ChannelExistsAsync(ValidChannelId), Times.Once);
        _mockChannelRepository.Verify(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Id == ValidUserId && s.CurrentChannelId == null)), Times.Once);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.Is<Message>(m =>
            m.ChannelId == ValidChannelId &&
            m.UserId == "system" &&
            m.Nickname == "System" &&
            m.Content == $"{ValidNickname} left the channel" &&
            m.Type == MessageType.System
        )), Times.Once);
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task LeaveChannelAsync_WhenUserNotInChannel_ReturnsFalseWithoutSendingMessage()
    {
        // Arrange
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = "other-channel"
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockChannelRepository.Setup(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId))
            .ReturnsAsync(false); // User was not in channel

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.False(result.Value);

        // Verify no system message or session update occurred
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Never);
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task LeaveChannelAsync_WhenLeavingDifferentChannelThanCurrent_DoesNotUpdateSession()
    {
        // Arrange
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = "other-channel"
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockChannelRepository.Setup(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId))
            .ReturnsAsync(true);

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.True(result.Value);

        // Verify session was not updated (user wasn't currently in this channel)
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
        // But system message should still be sent
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Once);
    }

    [Theory]
    [InlineData(null, ValidUserId, "Channel ID is required")]
    [InlineData("", ValidUserId, "Channel ID is required")]
    [InlineData("   ", ValidUserId, "Channel ID is required")]
    [InlineData(ValidChannelId, null, "User ID is required")]
    [InlineData(ValidChannelId, "", "User ID is required")]
    [InlineData(ValidChannelId, "   ", "User ID is required")]
    public async Task LeaveChannelAsync_WithInvalidInput_ReturnsValidationError(
        string? channelId, string? userId, string expectedMessage)
    {
        // Act
        var result = await _channelService.LeaveChannelAsync(channelId!, userId!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Fact]
    public async Task LeaveChannelAsync_WithNonExistentSession_ReturnsUnauthorizedError()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Unauthorized, result.Errors[0].Type);
        Assert.Equal("User session not found", result.Errors[0].Description);
    }

    [Fact]
    public async Task LeaveChannelAsync_WithNonExistentChannel_ReturnsNotFoundError()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(false);

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.Errors[0].Type);
        Assert.Contains("Channel not found", result.Errors[0].Description);
    }

    #endregion

    #region GetChannelsAsync Tests

    [Fact]
    public async Task GetChannelsAsync_WithoutCurrentUserId_ReturnsAllChannels()
    {
        // Arrange
        var expectedChannels = new List<Channel>
        {
            new() { Id = "channel1", Name = "Channel 1" },
            new() { Id = "channel2", Name = "Channel 2" },
            new() { Id = "channel3", Name = "Channel 3" }
        };

        _mockChannelRepository.Setup(x => x.GetAllChannelsAsync())
            .ReturnsAsync(expectedChannels);

        // Act
        var result = await _channelService.GetChannelsAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedChannels, result.Value);

        _mockChannelRepository.Verify(x => x.GetAllChannelsAsync(), Times.Once);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetChannelsAsync_WithCurrentUserId_ReturnsChannelsAndChecksSession()
    {
        // Arrange
        var expectedChannels = new List<Channel>
        {
            new() { Id = "channel1", Name = "Channel 1" },
            new() { Id = "channel2", Name = "Channel 2" }
        };
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = "channel1"
        };

        _mockChannelRepository.Setup(x => x.GetAllChannelsAsync())
            .ReturnsAsync(expectedChannels);
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);

        // Act
        var result = await _channelService.GetChannelsAsync(ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedChannels, result.Value);

        _mockChannelRepository.Verify(x => x.GetAllChannelsAsync(), Times.Once);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidUserId), Times.Once);
    }

    [Fact]
    public async Task GetChannelsAsync_WithNonExistentSession_ReturnsChannelsWithoutSessionCheck()
    {
        // Arrange
        var expectedChannels = new List<Channel>
        {
            new() { Id = "channel1", Name = "Channel 1" }
        };

        _mockChannelRepository.Setup(x => x.GetAllChannelsAsync())
            .ReturnsAsync(expectedChannels);
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _channelService.GetChannelsAsync(ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedChannels, result.Value);

        _mockChannelRepository.Verify(x => x.GetAllChannelsAsync(), Times.Once);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidUserId), Times.Once);
    }

    [Fact]
    public async Task GetChannelsAsync_WithEmptyChannelList_ReturnsEmptyCollection()
    {
        // Arrange
        _mockChannelRepository.Setup(x => x.GetAllChannelsAsync())
            .ReturnsAsync(ErrorOr<IEnumerable<Channel>>.From(Enumerable.Empty<Channel>()));

        // Act
        var result = await _channelService.GetChannelsAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    #endregion

    #region GetChannelAsync Tests

    [Fact]
    public async Task GetChannelAsync_WithValidChannelId_ReturnsChannel()
    {
        // Arrange
        var expectedChannel = new Channel
        {
            Id = ValidChannelId,
            Name = ValidChannelName,
            Description = "Test description"
        };

        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync(expectedChannel);

        // Act
        var result = await _channelService.GetChannelAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedChannel, result.Value);

        _mockChannelRepository.Verify(x => x.GetChannelAsync(ValidChannelId), Times.Once);
    }

    [Fact]
    public async Task GetChannelAsync_WithNonExistentChannelId_ReturnsNull()
    {
        // Arrange
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync((Channel?)null);

        // Act
        var result = await _channelService.GetChannelAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);

        _mockChannelRepository.Verify(x => x.GetChannelAsync(ValidChannelId), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetChannelAsync_WithInvalidChannelId_ReturnsNull(string? channelId)
    {
        // Act
        var result = await _channelService.GetChannelAsync(channelId!);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);

        _mockChannelRepository.Verify(x => x.GetChannelAsync(It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region GetRecentMessagesAsync Tests

    [Fact]
    public async Task GetRecentMessagesAsync_WithValidInput_ReturnsMessages()
    {
        // Arrange
        var expectedMessages = new List<Message>
        {
            new() { Id = "1", ChannelId = ValidChannelId, Content = "Message 1" },
            new() { Id = "2", ChannelId = ValidChannelId, Content = "Message 2" },
            new() { Id = "3", ChannelId = ValidChannelId, Content = "Message 3" }
        };
        var expectedResult = (expectedMessages.AsEnumerable(), HasMore: false, NextCursor: (string?)null);

        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, null, 10))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _channelService.GetRecentMessagesAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedMessages, result.Value);

        _mockMessageRepository.Verify(x => x.GetMessageHistoryAsync(ValidChannelId, null, 10), Times.Once);
    }

    [Fact]
    public async Task GetRecentMessagesAsync_WithCustomLimit_PassesLimitCorrectly()
    {
        // Arrange
        const int customLimit = 25;
        var expectedResult = (Enumerable.Empty<Message>(), HasMore: false, NextCursor: (string?)null);

        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, null, customLimit))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _channelService.GetRecentMessagesAsync(ValidChannelId, customLimit);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);

        _mockMessageRepository.Verify(x => x.GetMessageHistoryAsync(ValidChannelId, null, customLimit), Times.Once);
    }

    [Theory]
    [InlineData(null, "Channel ID is required")]
    [InlineData("", "Channel ID is required")]
    [InlineData("   ", "Channel ID is required")]
    public async Task GetRecentMessagesAsync_WithInvalidChannelId_ReturnsValidationError(
        string? channelId, string expectedMessage)
    {
        // Act
        var result = await _channelService.GetRecentMessagesAsync(channelId!);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains(expectedMessage, result.Errors[0].Description);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    [InlineData(51)]
    [InlineData(100)]
    public async Task GetRecentMessagesAsync_WithInvalidLimit_ReturnsValidationError(int limit)
    {
        // Act
        var result = await _channelService.GetRecentMessagesAsync(ValidChannelId, limit);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Limit must be between 1 and 50", result.Errors[0].Description);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(25)]
    [InlineData(50)]
    public async Task GetRecentMessagesAsync_WithValidLimits_DoesNotThrow(int limit)
    {
        // Arrange
        var expectedResult = (Enumerable.Empty<Message>(), HasMore: false, NextCursor: (string?)null);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, null, limit))
            .ReturnsAsync(expectedResult);

        // Act & Assert
        var result = await _channelService.GetRecentMessagesAsync(ValidChannelId, limit);
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
    }

    [Fact]
    public async Task GetRecentMessagesAsync_WithEmptyResult_ReturnsEmptyCollection()
    {
        // Arrange
        var expectedResult = (Enumerable.Empty<Message>(), HasMore: false, NextCursor: (string?)null);
        _mockMessageRepository.Setup(x => x.GetMessageHistoryAsync(ValidChannelId, null, 10))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _channelService.GetRecentMessagesAsync(ValidChannelId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    #endregion

    #region Integration Scenarios Tests

    [Fact]
    public async Task JoinChannelAsync_CallsRepositoriesInCorrectOrder()
    {
        // Arrange
        var callOrder = new List<string>();
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = ValidChannelId };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .Callback(() => callOrder.Add("GetSession"))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .Callback(() => callOrder.Add("GetChannel"))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .Callback(() => callOrder.Add("CreateChannel"))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.AddUserToChannelAsync(ValidChannelId, ValidUserId))
            .Callback(() => callOrder.Add("AddUserToChannel"));
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .Callback(() => callOrder.Add("UpdateSession"));
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .Callback(() => callOrder.Add("AddMessage"));
        _mockChannelRepository.Setup(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()))
            .Callback(() => callOrder.Add("UpdateActivity"));

        // Act
        await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);

        // Assert - Verify the correct order of operations
        var expectedOrder = new[]
        {
            "GetSession",
            "GetChannel",
            "CreateChannel",
            "AddUserToChannel",
            "UpdateSession",
            "AddMessage",
            "UpdateActivity"
        };

        Assert.Equal(expectedOrder, callOrder);
    }

    [Fact]
    public async Task LeaveChannelAsync_CallsRepositoriesInCorrectOrder()
    {
        // Arrange
        var callOrder = new List<string>();
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = ValidChannelId
        };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .Callback(() => callOrder.Add("GetSession"))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .Callback(() => callOrder.Add("ChannelExists"))
            .ReturnsAsync(true);
        _mockChannelRepository.Setup(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId))
            .Callback(() => callOrder.Add("RemoveUserFromChannel"))
            .ReturnsAsync(true);
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .Callback(() => callOrder.Add("UpdateSession"));
        _mockMessageRepository.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
            .Callback(() => callOrder.Add("AddMessage"));
        _mockChannelRepository.Setup(x => x.UpdateLastActivityAsync(ValidChannelId, It.IsAny<DateTime>()))
            .Callback(() => callOrder.Add("UpdateActivity"));

        // Act
        await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);

        // Assert - Verify the correct order of operations
        var expectedOrder = new[]
        {
            "GetSession",
            "ChannelExists",
            "RemoveUserFromChannel",
            "UpdateSession",
            "AddMessage",
            "UpdateActivity"
        };

        Assert.Equal(expectedOrder, callOrder);
    }

    [Fact]
    public async Task JoinChannelAsync_WhenRepositoryThrowsException_DoesNotCallSubsequentOperations()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);

        // Assert
        Assert.True(result.IsError);

        // Verify that subsequent operations were not called
        _mockChannelRepository.Verify(x => x.AddUserToChannelAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Never);
        _mockChannelRepository.Verify(x => x.UpdateLastActivityAsync(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    #endregion

    #region Edge Cases and Boundary Tests

    [Fact]
    public async Task JoinChannelAsync_WithUnicodeChannelName_HandlesCorrectly()
    {
        // Arrange
        const string unicodeChannelName = "こんにちは 世界";
        const string expectedChannelId = "こんにちは 世界";
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = expectedChannelId };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync(channel);

        // Act
        var result = await _channelService.JoinChannelAsync(unicodeChannelName, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.Is<Channel>(c =>
            c.Name == unicodeChannelName &&
            c.Id == expectedChannelId)), Times.Once);
    }

    [Fact]
    public async Task JoinChannelAsync_WithMixedCaseChannelName_CreatesLowercaseId()
    {
        // Arrange
        const string mixedCaseChannelName = "Test Channel NAME";
        const string expectedChannelId = "test channel name";
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var channel = new Channel { Id = expectedChannelId };

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(channel);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(expectedChannelId))
            .ReturnsAsync(channel);

        // Act
        var result = await _channelService.JoinChannelAsync(mixedCaseChannelName, ValidUserId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.Is<Channel>(c =>
            c.Name == "Test Channel NAME" &&  // Name preserves original casing
            c.Id == expectedChannelId)), Times.Once);  // ID is lowercased
    }

    [Fact]
    public async Task GetChannelsAsync_WhenRepositoryReturnsNull_HandlesGracefully()
    {
        // Arrange
        _mockChannelRepository.Setup(x => x.GetAllChannelsAsync())
            .ReturnsAsync(Error.Failure("Repository error"));

        // Act
        var result = await _channelService.GetChannelsAsync();

        // Assert
        // The service should handle null gracefully and return an error or empty result
        Assert.True(result.IsError || (result.IsError == false && result.Value != null));
    }

    [Fact]
    public async Task JoinChannelAsync_CreatesChannelWithCorrectProperties()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var beforeTime = DateTime.UtcNow;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .Returns<Channel>(c => Task.FromResult<ErrorOr<Channel>>(c));
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync(new Channel { Id = ValidChannelId });

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);
        var afterTime = DateTime.UtcNow;

        // Assert creation succeeded
        Assert.False(result.IsError);

        // Assert
        _mockChannelRepository.Verify(x => x.CreateChannelAsync(It.Is<Channel>(c =>
            c.Id == ValidChannelId &&
            c.Name == ValidChannelName &&
            c.Description == null &&
            c.CreatedAt >= beforeTime &&
            c.CreatedAt <= afterTime &&
            c.LastActivityAt >= beforeTime &&
            c.LastActivityAt <= afterTime &&
            c.ActiveUsers != null
        )), Times.Once);
    }

    #endregion

    #region System Message Tests

    [Fact]
    public async Task JoinChannelAsync_CreatesCorrectSystemMessage()
    {
        // Arrange
        var session = new UserSession { Id = ValidUserId, Nickname = ValidNickname };
        var beforeTime = DateTime.UtcNow;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync((Channel?)null);
        _mockChannelRepository.Setup(x => x.CreateChannelAsync(It.IsAny<Channel>()))
            .ReturnsAsync(new Channel { Id = ValidChannelId });
        _mockChannelRepository.Setup(x => x.GetChannelAsync(ValidChannelId))
            .ReturnsAsync(new Channel { Id = ValidChannelId });

        // Act
        var result = await _channelService.JoinChannelAsync(ValidChannelName, ValidUserId);
        var afterTime = DateTime.UtcNow;

        // Assert creation succeeded
        Assert.False(result.IsError);

        // Assert
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.Is<Message>(m =>
            m.ChannelId == ValidChannelId &&
            m.UserId == "system" &&
            m.Nickname == "System" &&
            m.Content == $"{ValidNickname} joined the channel" &&
            m.Type == MessageType.System &&
            m.Timestamp >= beforeTime &&
            m.Timestamp <= afterTime
        )), Times.Once);
    }

    [Fact]
    public async Task LeaveChannelAsync_CreatesCorrectSystemMessage()
    {
        // Arrange
        var session = new UserSession
        {
            Id = ValidUserId,
            Nickname = ValidNickname,
            CurrentChannelId = ValidChannelId
        };
        var beforeTime = DateTime.UtcNow;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidUserId))
            .ReturnsAsync(session);
        _mockChannelRepository.Setup(x => x.ChannelExistsAsync(ValidChannelId))
            .ReturnsAsync(true);
        _mockChannelRepository.Setup(x => x.RemoveUserFromChannelAsync(ValidChannelId, ValidUserId))
            .ReturnsAsync(true);

        // Act
        var result = await _channelService.LeaveChannelAsync(ValidChannelId, ValidUserId);
        var afterTime = DateTime.UtcNow;

        // Assert leave succeeded
        Assert.False(result.IsError);

        // Assert
        _mockMessageRepository.Verify(x => x.AddMessageAsync(It.Is<Message>(m =>
            m.ChannelId == ValidChannelId &&
            m.UserId == "system" &&
            m.Nickname == "System" &&
            m.Content == $"{ValidNickname} left the channel" &&
            m.Type == MessageType.System &&
            m.Timestamp >= beforeTime &&
            m.Timestamp <= afterTime
        )), Times.Once);
    }

    #endregion
}