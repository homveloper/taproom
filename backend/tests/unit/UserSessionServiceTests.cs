using ErrorOr;
using Moq;
using Xunit;
using Taproom.Models;
using Taproom.Services;
using Taproom.Repositories;

namespace Taproom.Tests.Unit;

public class UserSessionServiceTests
{
    private readonly Mock<IUserSessionRepository> _mockSessionRepository;
    private readonly UserSessionService _userSessionService;

    private const string ValidSessionId = "test-session-id";
    private const string ValidNickname = "TestUser";
    private const string ValidConnectionId = "test-connection-id";

    public UserSessionServiceTests()
    {
        _mockSessionRepository = new Mock<IUserSessionRepository>();
        _userSessionService = new UserSessionService(_mockSessionRepository.Object);
    }

    #region CreateOrUpdateSessionAsync Tests

    [Fact]
    public async Task CreateOrUpdateSessionAsync_WithValidNicknameOnly_CreatesNewSession()
    {
        // Arrange
        var expectedSession = CreateValidUserSession();
        _mockSessionRepository.Setup(x => x.CreateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(expectedSession);

        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(ValidNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(ValidNickname, result.Value.Nickname);
        _mockSessionRepository.Verify(x => x.CreateSessionAsync(It.Is<UserSession>(s =>
            s.Nickname == ValidNickname &&
            !string.IsNullOrEmpty(s.Id) &&
            s.CurrentChannelId == null &&
            s.ConnectionId == null)), Times.Once);
    }

    [Fact]
    public async Task CreateOrUpdateSessionAsync_WithValidExistingSessionId_UpdatesExistingSession()
    {
        // Arrange
        var existingSession = CreateValidUserSession();
        existingSession.Nickname = "OldNickname";
        var originalLastSeen = DateTime.UtcNow.AddMinutes(-5);
        existingSession.LastSeenAt = originalLastSeen;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(existingSession);
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(new Success());

        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(ValidNickname, ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(ValidNickname, result.Value.Nickname);
        Assert.True(result.Value.LastSeenAt > originalLastSeen);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Nickname == ValidNickname)), Times.Once);
        _mockSessionRepository.Verify(x => x.CreateSessionAsync(It.IsAny<UserSession>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrUpdateSessionAsync_WithInvalidExistingSessionId_CreatesNewSession()
    {
        // Arrange
        var expectedSession = CreateValidUserSession();
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync((UserSession?)null);
        _mockSessionRepository.Setup(x => x.CreateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(expectedSession);

        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(ValidNickname, ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(ValidNickname, result.Value.Nickname);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.CreateSessionAsync(It.Is<UserSession>(s =>
            s.Nickname == ValidNickname)), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task CreateOrUpdateSessionAsync_WithInvalidNickname_ReturnsValidationError(string invalidNickname)
    {
        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(invalidNickname);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Invalid nickname format", result.Errors[0].Description);
    }

    [Theory]
    [InlineData("Test@User")]  // Special character
    [InlineData("Test#User")]  // Hash character
    [InlineData("Test$User")]  // Dollar sign
    [InlineData("Test%User")]  // Percent sign
    public async Task CreateOrUpdateSessionAsync_WithInvalidNicknameFormat_ReturnsValidationError(string invalidNickname)
    {
        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(invalidNickname);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Invalid nickname format", result.Errors[0].Description);
    }

    [Fact]
    public async Task CreateOrUpdateSessionAsync_WithTooLongNickname_ReturnsValidationError()
    {
        // Arrange
        var longNickname = new string('A', 51); // 51 characters, exceeds limit

        // Act
        var result = await _userSessionService.CreateOrUpdateSessionAsync(longNickname);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Invalid nickname format", result.Errors[0].Description);
    }

    #endregion

    #region GetSessionAsync Tests

    [Fact]
    public async Task GetSessionAsync_WithValidSessionId_ReturnsSession()
    {
        // Arrange
        var expectedSession = CreateValidUserSession();
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(expectedSession);

        // Act
        var result = await _userSessionService.GetSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(expectedSession.Id, result.Value.Id);
        Assert.Equal(expectedSession.Nickname, result.Value.Nickname);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
    }

    [Fact]
    public async Task GetSessionAsync_WithNonExistentSessionId_ReturnsNull()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _userSessionService.GetSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task GetSessionAsync_WithInvalidSessionId_ReturnsNull(string invalidSessionId)
    {
        // Act
        var result = await _userSessionService.GetSessionAsync(invalidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region ValidateSessionAsync Tests

    [Fact]
    public async Task ValidateSessionAsync_WithValidSessionId_ReturnsSessionAndUpdatesLastSeen()
    {
        // Arrange
        var session = CreateValidUserSession();
        var originalLastSeen = DateTime.UtcNow.AddMinutes(-5);
        session.LastSeenAt = originalLastSeen;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(session);
        _mockSessionRepository.Setup(x => x.UpdateLastSeenAsync(ValidSessionId, It.IsAny<DateTime>(), null))
            .ReturnsAsync(new Success());

        // Act
        var result = await _userSessionService.ValidateSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal(session.Id, result.Value.Id);
        Assert.Equal(session.Nickname, result.Value.Nickname);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateLastSeenAsync(ValidSessionId, It.IsAny<DateTime>(), null), Times.Once);
    }

    [Fact]
    public async Task ValidateSessionAsync_WithNonExistentSessionId_ReturnsNull()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _userSessionService.ValidateSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateLastSeenAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task ValidateSessionAsync_WithInvalidSessionId_ReturnsNull(string invalidSessionId)
    {
        // Act
        var result = await _userSessionService.ValidateSessionAsync(invalidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(result.Value);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(It.IsAny<string>()), Times.Never);
        _mockSessionRepository.Verify(x => x.UpdateLastSeenAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region UpdateSessionActivityAsync Tests

    [Fact]
    public async Task UpdateSessionActivityAsync_WithValidSessionIdOnly_UpdatesLastSeen()
    {
        // Arrange
        var session = CreateValidUserSession();
        var originalLastSeen = DateTime.UtcNow.AddMinutes(-5);
        session.LastSeenAt = originalLastSeen;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(session);
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(new Success());

        // Act
        var result = await _userSessionService.UpdateSessionActivityAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.True(session.LastSeenAt > originalLastSeen);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Id == ValidSessionId && s.LastSeenAt > originalLastSeen)), Times.Once);
    }

    [Fact]
    public async Task UpdateSessionActivityAsync_WithConnectionId_UpdatesLastSeenAndConnectionId()
    {
        // Arrange
        var session = CreateValidUserSession();
        var originalLastSeen = DateTime.UtcNow.AddMinutes(-5);
        session.LastSeenAt = originalLastSeen;
        session.ConnectionId = "old-connection-id";

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(session);
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(new Success());

        // Act
        var result = await _userSessionService.UpdateSessionActivityAsync(ValidSessionId, ValidConnectionId);

        // Assert
        Assert.False(result.IsError);
        Assert.True(session.LastSeenAt > originalLastSeen);
        Assert.Equal(ValidConnectionId, session.ConnectionId);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Id == ValidSessionId &&
            s.LastSeenAt > originalLastSeen &&
            s.ConnectionId == ValidConnectionId)), Times.Once);
    }

    [Fact]
    public async Task UpdateSessionActivityAsync_WithNonExistentSession_ReturnsNotFoundError()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _userSessionService.UpdateSessionActivityAsync(ValidSessionId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.Errors[0].Type);
        Assert.Contains("Session not found", result.Errors[0].Description);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task UpdateSessionActivityAsync_WithInvalidSessionId_ReturnsValidationError(string invalidSessionId)
    {
        // Act
        var result = await _userSessionService.UpdateSessionActivityAsync(invalidSessionId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
        Assert.Contains("Session ID is required", result.Errors[0].Description);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region DisconnectSessionAsync Tests

    [Fact]
    public async Task DisconnectSessionAsync_WithValidSessionId_ClearsConnectionIdAndUpdatesLastSeen()
    {
        // Arrange
        var session = CreateValidUserSession();
        var originalLastSeen = DateTime.UtcNow.AddMinutes(-5);
        session.LastSeenAt = originalLastSeen;
        session.ConnectionId = ValidConnectionId;

        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync(session);
        _mockSessionRepository.Setup(x => x.UpdateSessionAsync(It.IsAny<UserSession>()))
            .ReturnsAsync(new Success());

        // Act
        var result = await _userSessionService.DisconnectSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);
        Assert.Null(session.ConnectionId);
        Assert.True(session.LastSeenAt > originalLastSeen);
        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.Is<UserSession>(s =>
            s.Id == ValidSessionId &&
            s.ConnectionId == null &&
            s.LastSeenAt > originalLastSeen)), Times.Once);
    }

    [Fact]
    public async Task DisconnectSessionAsync_WithNonExistentSession_DoesNotThrow()
    {
        // Arrange
        _mockSessionRepository.Setup(x => x.GetSessionAsync(ValidSessionId))
            .ReturnsAsync((UserSession?)null);

        // Act
        var result = await _userSessionService.DisconnectSessionAsync(ValidSessionId);

        // Assert
        Assert.False(result.IsError);

        _mockSessionRepository.Verify(x => x.GetSessionAsync(ValidSessionId), Times.Once);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task DisconnectSessionAsync_WithInvalidSessionId_DoesNotThrow(string invalidSessionId)
    {
        // Act
        var result = await _userSessionService.DisconnectSessionAsync(invalidSessionId);

        // Assert
        Assert.False(result.IsError);

        _mockSessionRepository.Verify(x => x.GetSessionAsync(It.IsAny<string>()), Times.Never);
        _mockSessionRepository.Verify(x => x.UpdateSessionAsync(It.IsAny<UserSession>()), Times.Never);
    }

    #endregion

    #region IsValidNickname Tests

    [Theory]
    [InlineData("TestUser")]
    [InlineData("User123")]
    [InlineData("Test User")]  // Spaces are allowed
    [InlineData("a")]          // Minimum length
    [InlineData("A1")]         // Mixed case and numbers
    public async Task IsValidNickname_WithValidNicknames_ReturnsTrue(string validNickname)
    {
        // Act
        var result = await _userSessionService.IsValidNickname(validNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.True(result.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task IsValidNickname_WithNullOrWhitespace_ReturnsFalse(string invalidNickname)
    {
        // Act
        var result = await _userSessionService.IsValidNickname(invalidNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.False(result.Value);
    }

    [Fact]
    public async Task IsValidNickname_WithTooLongNickname_ReturnsFalse()
    {
        // Arrange
        var longNickname = new string('A', 51); // 51 characters, exceeds limit

        // Act
        var result = await _userSessionService.IsValidNickname(longNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.False(result.Value);
    }

    [Theory]
    [InlineData("Test@User")]   // @ symbol
    [InlineData("Test#User")]   // # symbol
    [InlineData("Test$User")]   // $ symbol
    [InlineData("Test%User")]   // % symbol
    [InlineData("Test&User")]   // & symbol
    [InlineData("Test*User")]   // * symbol
    [InlineData("Test+User")]   // + symbol
    [InlineData("Test=User")]   // = symbol
    [InlineData("Test!User")]   // ! symbol
    [InlineData("Test?User")]   // ? symbol
    [InlineData("Test.User")]   // . symbol
    [InlineData("Test,User")]   // , symbol
    [InlineData("Test;User")]   // ; symbol
    [InlineData("Test:User")]   // : symbol
    [InlineData("Test'User")]   // ' symbol
    [InlineData("Test\"User")]  // " symbol
    [InlineData("Test[User")]   // [ symbol
    [InlineData("Test]User")]   // ] symbol
    [InlineData("Test{User")]   // { symbol
    [InlineData("Test}User")]   // } symbol
    [InlineData("Test(User")]   // ( symbol
    [InlineData("Test)User")]   // ) symbol
    [InlineData("Test<User")]   // < symbol
    [InlineData("Test>User")]   // > symbol
    [InlineData("Test/User")]   // / symbol
    [InlineData("Test\\User")]  // \ symbol
    [InlineData("Test|User")]   // | symbol
    [InlineData("Test~User")]   // ~ symbol
    [InlineData("Test`User")]   // ` symbol
    [InlineData("Test^User")]   // ^ symbol
    [InlineData("Test-User")]   // - symbol
    [InlineData("Test_User")]   // _ symbol
    public async Task IsValidNickname_WithSpecialCharacters_ReturnsFalse(string nicknameWithSpecialChars)
    {
        // Act
        var result = await _userSessionService.IsValidNickname(nicknameWithSpecialChars);

        // Assert
        Assert.False(result.IsError);
        Assert.False(result.Value);
    }

    [Theory]
    [InlineData("TestUser123")]     // Alphanumeric
    [InlineData("Test User 123")]   // With spaces
    [InlineData("USER")]            // All caps
    [InlineData("user")]            // All lowercase
    [InlineData("123")]             // All numbers
    [InlineData("A B C 1 2 3")]     // Multiple spaces and mixed
    public async Task IsValidNickname_WithValidCharactersOnly_ReturnsTrue(string validNickname)
    {
        // Act
        var result = await _userSessionService.IsValidNickname(validNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.True(result.Value);
    }

    [Fact]
    public async Task IsValidNickname_WithMaxLengthNickname_ReturnsTrue()
    {
        // Arrange
        var maxLengthNickname = new string('A', 50); // 50 characters, at the limit

        // Act
        var result = await _userSessionService.IsValidNickname(maxLengthNickname);

        // Assert
        Assert.False(result.IsError);
        Assert.True(result.Value);
    }

    #endregion

    #region Helper Methods

    private static UserSession CreateValidUserSession()
    {
        return new UserSession
        {
            Id = ValidSessionId,
            Nickname = ValidNickname,
            CurrentChannelId = null,
            ConnectedAt = DateTime.UtcNow.AddMinutes(-10),
            LastSeenAt = DateTime.UtcNow.AddMinutes(-1),
            LastSeenStreamId = null,
            ConnectionId = null
        };
    }

    #endregion
}