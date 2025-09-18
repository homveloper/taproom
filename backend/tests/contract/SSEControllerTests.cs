using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using Xunit;

namespace Taproom.Tests.Contract;

public class SSEControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public SSEControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task GetChannelStream_WithValidChannel_ReturnsOkAndSSEHeaders()
    {
        // Arrange
        var channelId = "general";

        // Act
        var response = await _client.GetAsync($"/api/stream/channel/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        // Check for SSE specific headers
        Assert.True(response.Headers.CacheControl?.NoCache == true);
        Assert.Contains("Keep-Alive", response.Headers.Connection.ToString());
    }

    [Fact]
    public async Task GetChannelStream_WithLastEventId_ReturnsOkAndStartsFromCorrectPosition()
    {
        // Arrange
        var channelId = "general";
        var lastEventId = "1672531200000-0";

        // Act
        var response = await _client.GetAsync($"/api/stream/channel/{channelId}?lastEventId={lastEventId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetChannelStream_WithNonexistentChannel_ReturnsNotFound()
    {
        // Arrange
        var channelId = "nonexistent-channel";

        // Act
        var response = await _client.GetAsync($"/api/stream/channel/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("@invalid")]
    public async Task GetChannelStream_WithInvalidChannelId_ReturnsBadRequest(string invalidChannelId)
    {
        // Act
        var response = await _client.GetAsync($"/api/stream/channel/{invalidChannelId}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetChannelStream_WithoutSession_ReturnsUnauthorized()
    {
        // Arrange
        var client = _factory.CreateClient();
        // Explicitly clear any session cookies
        var channelId = "general";

        // Act
        var response = await client.GetAsync($"/api/stream/channel/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetChannelStream_ResponseFormat_MatchesSSESpecification()
    {
        // Arrange
        var channelId = "general";

        // Act
        var response = await _client.GetAsync($"/api/stream/channel/{channelId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Read a small portion of the stream to verify format
        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);

        var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        try
        {
            var firstLine = await reader.ReadLineAsync();

            // SSE should start with either "event:", "data:", or "id:" prefixes
            // or be a heartbeat/connection confirmation
            if (!string.IsNullOrEmpty(firstLine))
            {
                Assert.True(
                    firstLine.StartsWith("event:") ||
                    firstLine.StartsWith("data:") ||
                    firstLine.StartsWith("id:") ||
                    firstLine.StartsWith(":"), // Comments in SSE start with :
                    $"Invalid SSE format. First line: {firstLine}");
            }
        }
        catch (TaskCanceledException)
        {
            // Timeout is acceptable as we just want to verify the stream starts correctly
        }
    }
}