using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Taproom.Tests.Contract;

public class MessageHistoryControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public MessageHistoryControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task GetMessageHistory_WithValidChannel_ReturnsOk()
    {
        // Arrange
        var channelId = "general";

        // Act
        var response = await _client.GetAsync($"/api/messages/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var historyResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(historyResponse.TryGetProperty("messages", out var messages));
        Assert.Equal(JsonValueKind.Array, messages.ValueKind);
        Assert.True(historyResponse.TryGetProperty("hasMore", out var hasMore));
        Assert.Equal(JsonValueKind.False, hasMore.ValueKind);
    }

    [Fact]
    public async Task GetMessageHistory_WithPagination_ReturnsCorrectFormat()
    {
        // Arrange
        var channelId = "general";
        var cursor = "1672531200000-0";
        var limit = 25;

        // Act
        var response = await _client.GetAsync($"/api/messages/{channelId}?cursor={cursor}&limit={limit}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var historyResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(historyResponse.TryGetProperty("messages", out var messages));
        Assert.True(historyResponse.TryGetProperty("hasMore", out _));

        // If hasMore is true, nextCursor should exist
        if (historyResponse.TryGetProperty("hasMore", out var hasMoreProp) && hasMoreProp.GetBoolean())
        {
            Assert.True(historyResponse.TryGetProperty("nextCursor", out _));
        }
    }

    [Fact]
    public async Task GetMessageHistory_WithInvalidLimit_ReturnsBadRequest()
    {
        // Arrange
        var channelId = "general";
        var limit = 101; // Over maximum limit

        // Act
        var response = await _client.GetAsync($"/api/messages/{channelId}?limit={limit}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMessageHistory_WithNonexistentChannel_ReturnsNotFound()
    {
        // Arrange
        var channelId = "nonexistent-channel";

        // Act
        var response = await _client.GetAsync($"/api/messages/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(errorResponse.TryGetProperty("error", out _));
        Assert.True(errorResponse.TryGetProperty("code", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("@invalid-channel")]
    public async Task GetMessageHistory_WithInvalidChannelId_ReturnsBadRequest(string invalidChannelId)
    {
        // Act
        var response = await _client.GetAsync($"/api/messages/{invalidChannelId}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}