using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Taproom.Tests.Contract;

public class ChannelsControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ChannelsControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task GetChannels_ReturnsOk()
    {
        // Act
        var response = await _client.GetAsync("/api/channels");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var channelListResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(channelListResponse.TryGetProperty("channels", out var channels));
        Assert.Equal(JsonValueKind.Array, channels.ValueKind);

        // Each channel should have required properties
        foreach (var channel in channels.EnumerateArray())
        {
            Assert.True(channel.TryGetProperty("id", out _));
            Assert.True(channel.TryGetProperty("name", out _));
            Assert.True(channel.TryGetProperty("userCount", out _));
            Assert.True(channel.TryGetProperty("lastActivityAt", out _));
            Assert.True(channel.TryGetProperty("isActive", out _));
        }
    }

    [Fact]
    public async Task PostChannelJoin_WithValidChannelName_ReturnsCreatedOrOk()
    {
        // Arrange
        var request = new
        {
            channelName = "test-channel"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/channels/join", httpContent);

        // Assert
        Assert.True(response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Created);

        var responseContent = await response.Content.ReadAsStringAsync();
        var joinResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(joinResponse.TryGetProperty("channel", out var channel));
        Assert.True(channel.TryGetProperty("id", out var channelId));
        Assert.Equal("test-channel", channelId.GetString());
        Assert.True(joinResponse.TryGetProperty("recentMessages", out var recentMessages));
        Assert.Equal(JsonValueKind.Array, recentMessages.ValueKind);
        Assert.True(joinResponse.TryGetProperty("userCount", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public async Task PostChannelJoin_WithEmptyChannelName_ReturnsBadRequest(string channelName)
    {
        // Arrange
        var request = new
        {
            channelName = channelName
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/channels/join", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(errorResponse.TryGetProperty("error", out _));
        Assert.True(errorResponse.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task PostChannelJoin_WithTooLongChannelName_ReturnsBadRequest()
    {
        // Arrange
        var longChannelName = new string('a', 51); // Over 50 character limit
        var request = new
        {
            channelName = longChannelName
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/channels/join", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("channel@invalid")]
    [InlineData("channel#invalid")]
    [InlineData("channel$invalid")]
    public async Task PostChannelJoin_WithInvalidChannelNamePattern_ReturnsBadRequest(string invalidChannelName)
    {
        // Arrange
        var request = new
        {
            channelName = invalidChannelName
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/channels/join", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteChannelLeave_WithValidChannel_ReturnsNoContent()
    {
        // Arrange
        var channelId = "general";

        // Act
        var response = await _client.DeleteAsync($"/api/channels/{channelId}/leave");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteChannelLeave_WithNonexistentChannel_ReturnsNotFound()
    {
        // Arrange
        var channelId = "nonexistent-channel";

        // Act
        var response = await _client.DeleteAsync($"/api/channels/{channelId}/leave");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(errorResponse.TryGetProperty("error", out _));
        Assert.True(errorResponse.TryGetProperty("code", out _));
    }
}