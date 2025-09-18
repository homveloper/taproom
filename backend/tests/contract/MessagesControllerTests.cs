using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Taproom.Tests.Contract;

public class MessagesControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public MessagesControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task PostMessage_WithValidRequest_ReturnsCreated()
    {
        // Arrange
        var request = new
        {
            channelId = "general",
            content = "Hello everyone!"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/messages", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var messageResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(messageResponse.TryGetProperty("id", out var id));
        Assert.True(messageResponse.TryGetProperty("channelId", out var channelId));
        Assert.Equal("general", channelId.GetString());
        Assert.True(messageResponse.TryGetProperty("content", out var content));
        Assert.Equal("Hello everyone!", content.GetString());
        Assert.True(messageResponse.TryGetProperty("type", out var type));
        Assert.Equal("User", type.GetString());
    }

    [Fact]
    public async Task PostMessage_WithEmptyContent_ReturnsBadRequest()
    {
        // Arrange
        var request = new
        {
            channelId = "general",
            content = ""
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/messages", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var responseContent = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        Assert.True(errorResponse.TryGetProperty("error", out _));
        Assert.True(errorResponse.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task PostMessage_WithTooLongContent_ReturnsBadRequest()
    {
        // Arrange
        var longContent = new string('a', 501); // Over 500 character limit
        var request = new
        {
            channelId = "general",
            content = longContent
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/messages", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostMessage_WithoutSession_ReturnsUnauthorized()
    {
        // Arrange
        var client = _factory.CreateClient();
        // Explicitly clear any session cookies

        var request = new
        {
            channelId = "general",
            content = "Hello!"
        };
        var json = JsonSerializer.Serialize(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await client.PostAsync("/api/messages", httpContent);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}