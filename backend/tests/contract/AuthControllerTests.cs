using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Taproom.Tests.Contract;

public class AuthControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AuthControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task PostSession_WithValidNickname_ReturnsOk()
    {
        // Arrange
        var request = new
        {
            nickname = "JohnDoe"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var sessionResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(sessionResponse.TryGetProperty("sessionId", out var sessionId));
        Assert.False(string.IsNullOrEmpty(sessionId.GetString()));
        Assert.True(sessionResponse.TryGetProperty("nickname", out var nickname));
        Assert.Equal("JohnDoe", nickname.GetString());

        // currentChannelId can be null for new sessions
        Assert.True(sessionResponse.TryGetProperty("currentChannelId", out _));

        // Should set session cookie
        Assert.True(response.Headers.Any(h => h.Key == "Set-Cookie"));
        var cookieHeader = response.Headers.First(h => h.Key == "Set-Cookie").Value.First();
        Assert.Contains("TaproomSession", cookieHeader);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public async Task PostSession_WithEmptyNickname_ReturnsBadRequest(string nickname)
    {
        // Arrange
        var request = new
        {
            nickname = nickname
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(errorResponse.TryGetProperty("error", out _));
        Assert.True(errorResponse.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task PostSession_WithTooLongNickname_ReturnsBadRequest()
    {
        // Arrange
        var longNickname = new string('a', 51); // Over 50 character limit
        var request = new
        {
            nickname = longNickname
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("user@domain.com")]
    [InlineData("user#hashtag")]
    [InlineData("user$money")]
    [InlineData("user<script>")]
    public async Task PostSession_WithInvalidNicknamePattern_ReturnsBadRequest(string invalidNickname)
    {
        // Arrange
        var request = new
        {
            nickname = invalidNickname
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostSession_WithExistingSession_UpdatesSession()
    {
        // Arrange - First create a session
        var firstRequest = new
        {
            nickname = "FirstNickname"
        };
        var firstJson = JsonSerializer.Serialize(firstRequest);
        var firstHttpContent = new StringContent(firstJson, Encoding.UTF8, "application/json");

        var firstResponse = await _client.PostAsync("/api/auth/session", firstHttpContent);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        // Get the session cookie
        var cookieHeader = firstResponse.Headers.First(h => h.Key == "Set-Cookie").Value.First();
        _client.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        // Act - Update nickname with same session
        var secondRequest = new
        {
            nickname = "UpdatedNickname"
        };
        var secondJson = JsonSerializer.Serialize(secondRequest);
        var secondHttpContent = new StringContent(secondJson, Encoding.UTF8, "application/json");

        var secondResponse = await _client.PostAsync("/api/auth/session", secondHttpContent);

        // Assert
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var responseContent = await secondResponse.Content.ReadAsStringAsync();
        var sessionResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(sessionResponse.TryGetProperty("nickname", out var nickname));
        Assert.Equal("UpdatedNickname", nickname.GetString());
    }

    [Fact]
    public async Task PostSession_WithValidAlphanumericNickname_ReturnsOk()
    {
        // Arrange
        var request = new
        {
            nickname = "User123"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PostSession_WithSpacesInNickname_ReturnsOk()
    {
        // Arrange
        var request = new
        {
            nickname = "John Doe"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/auth/session", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}