# Architecture Overview

## System Architecture

Taproom follows a layered architecture pattern with explicit error handling using the ErrorOr pattern. The system is designed for high-performance real-time messaging with Redis as the primary data store.

```
┌─────────────────┐    ┌─────────────────┐    ┌─────────────────┐
│   HTTP Client   │    │   SSE Client    │    │   HTMX Client   │
└─────────────────┘    └─────────────────┘    └─────────────────┘
         │                       │                       │
         └───────────────────────┼───────────────────────┘
                                 │
                    ┌─────────────────┐
                    │  ASP.NET Core   │
                    │   Web Server    │
                    └─────────────────┘
                                 │
                    ┌─────────────────┐
                    │  Middleware     │
                    │  Pipeline       │
                    └─────────────────┘
                                 │
                    ┌─────────────────┐
                    │  API Controllers│
                    └─────────────────┘
                                 │
                    ┌─────────────────┐
                    │  Service Layer  │
                    └─────────────────┘
                                 │
                    ┌─────────────────┐
                    │ Repository Layer│
                    └─────────────────┘
                                 │
                    ┌─────────────────┐
                    │     Redis       │
                    └─────────────────┘
```

## Core Components

### 1. Controller Layer
- **AuthController**: Session management and authentication
- **MessagesController**: Message sending and retrieval
- **ChannelsController**: Channel operations (join/leave/list)
- **StreamController**: Server-Sent Events for real-time updates

### 2. Service Layer
- **MessageService**: Business logic for messaging
- **ChannelService**: Channel management and user presence
- **UserSessionService**: Session lifecycle management
- **ChannelSubscriptionService**: Real-time event streaming

### 3. Repository Layer
- **IMessageRepository / RedisMessageRepository**: Message persistence
- **IChannelRepository / RedisChannelRepository**: Channel data management
- **IUserSessionRepository / RedisUserSessionRepository**: Session storage
- **IRateLimitRepository / RedisRateLimitRepository**: Rate limiting data

### 4. Middleware
- **SessionValidationMiddleware**: Authentication and session validation
- **ErrorHandlingMiddleware**: Global error handling and response formatting

## Data Flow

### Message Sending Flow
```
[Client] → [MessagesController] → [MessageService] → [MessageRepository] → [Redis XADD]
```

### Real-time Message Flow
```
[Redis XREAD] → [ChannelSubscriptionService] → [StreamController] → [SSE Client]
```

### Channel Management Flow
```
[Client] → [ChannelsController] → [ChannelService] → [ChannelRepository] → [Redis Sets/Hashes]
```

## Redis Data Structure

### Key Patterns
```
channel:{channelId}:messages     # Stream for message history
channel:{channelId}:users        # Set of active user IDs
channel:{channelId}:info         # Hash with channel metadata
session:{sessionId}              # Hash with user session data
sessions:active                  # Set of active session IDs
ratelimit:{userId}               # Hash for rate limiting data
```

### Redis Commands Used

#### Messages (Redis Streams)
- `XADD`: Add new messages to channel stream
- `XREAD`: Real-time message reading for SSE
- `XREVRANGE`: Paginated message history retrieval
- `EXPIRE`: Set 30-day TTL on message streams

#### User Presence (Redis Sets)
- `SADD`: Add user to channel
- `SREM`: Remove user from channel
- `SMEMBERS`: Get all users in channel
- `SCARD`: Get user count for channel

#### Sessions (Redis Hashes)
- `HSET`: Store session data
- `HGET`/`HMGET`: Retrieve session information
- `HDEL`: Remove session data
- `EXPIRE`: Set 7-day TTL on sessions

#### Rate Limiting (Redis Hashes)
- `HSET`: Store rate limit timestamps
- `HGET`: Check rate limit status
- `HDEL`: Clean expired rate limit data

### Message TTL Strategy
- **Messages**: 30 days automatic expiration
- **Sessions**: 7 days of inactivity
- **Rate Limit Data**: Expires after rate limit window
- **Channel Info**: Persistent (no TTL)

## Performance Characteristics

### Latency Requirements
- **Message Delivery**: < 500ms from send to SSE delivery
- **Channel Switching**: < 1s for join/leave operations
- **Redis Operations**: < 100ms for individual operations
- **SSE Connection**: < 500ms connection establishment

### Throughput Capacity
- **Concurrent Users**: 100 total across all channels
- **Users per Channel**: 50 maximum
- **Message Rate**: 5 messages per 10 seconds per user
- **Connection Duration**: Sessions expire after 7 days

### Scalability Considerations
- **Horizontal Scaling**: Multiple app instances can share Redis
- **Redis Clustering**: For high availability and larger data sets
- **Load Balancing**: Sticky sessions required for SSE connections
- **CDN Integration**: For static assets if serving web UI

## Error Handling Architecture

### ErrorOr Pattern
Taproom uses the ErrorOr pattern for explicit error handling instead of exceptions:

```csharp
// Repository layer returns ErrorOr<T>
public async Task<ErrorOr<Message>> AddMessageAsync(Message message)
{
    try
    {
        // Redis operation
        return message;
    }
    catch (Exception ex)
    {
        return Error.Failure("Database operation failed");
    }
}

// Service layer handles ErrorOr
public async Task<ErrorOr<Message>> SendMessageAsync(string channelId, string content, string userId)
{
    var validateResult = ValidateMessage(content);
    if (validateResult.IsError) return validateResult.Errors;

    var addResult = await _messageRepository.AddMessageAsync(message);
    return addResult;
}

// Controller layer uses Match pattern
public async Task<IActionResult> SendMessage([FromBody] SendMessageRequest request)
{
    var result = await _messageService.SendMessageAsync(request.ChannelId, request.Content, userId);

    return result.Match(
        message => Created($"/api/messages/{message.Id}", message),
        errors => errors.First().Type switch
        {
            ErrorType.Validation => BadRequest(new { error = errors.First().Description }),
            ErrorType.Unauthorized => Unauthorized(new { error = errors.First().Description }),
            _ => StatusCode(500, new { error = "Internal server error" })
        }
    );
}
```

### Error Types
- **Error.Validation**: Input validation failures
- **Error.NotFound**: Resource not found
- **Error.Unauthorized**: Authentication/authorization failures
- **Error.Conflict**: Business rule violations (e.g., rate limits)
- **Error.Failure**: Infrastructure failures

## Security Architecture

### Authentication & Sessions
- **Session-based Authentication**: HTTP-only cookies
- **Session Storage**: Redis with 7-day expiration
- **CSRF Protection**: SameSite=Strict cookies
- **Session Validation**: Middleware validates all API requests

### Rate Limiting
- **Message Rate Limiting**: 5 messages per 10 seconds per user
- **Duplicate Prevention**: 3 identical messages within 60 seconds
- **Connection Limits**: 100 concurrent users, 50 per channel

### Input Validation
- **Message Content**: 1-500 characters, no HTML/script injection
- **Channel Names**: 1-50 characters, alphanumeric only
- **Nicknames**: 1-50 characters, alphanumeric and spaces

## Monitoring & Health Checks

### Health Check Endpoints
- **`/health`**: Basic application health
- **`/health/ready`**: Readiness probe (Redis connectivity)
- **`/health/live`**: Liveness probe (application status)

### Metrics Collection
- **Message Throughput**: Messages per second
- **Connection Count**: Active SSE connections
- **Redis Performance**: Operation latency and error rates
- **Memory Usage**: Application and Redis memory consumption

### Logging Strategy
- **Structured Logging**: JSON format with Serilog
- **Log Levels**: Information, Warning, Error, Debug
- **Correlation IDs**: Track requests across layers
- **Performance Logging**: Slow operations and bottlenecks

## Technology Stack Details

### Backend Framework
- **ASP.NET Core 8+**: Web framework and API hosting
- **C# 12**: Primary programming language
- **ErrorOr**: Explicit error handling library

### Data Storage
- **Redis 7+**: Primary data store
  - Streams for message history
  - Sets for user presence
  - Hashes for metadata and sessions
  - Built-in pub/sub for real-time events

### Communication Protocols
- **HTTP/HTTPS**: REST API endpoints
- **Server-Sent Events (SSE)**: Real-time updates
- **JSON-RPC 2.0**: SSE message format
- **HTTP-only Cookies**: Session management

### Development Tools
- **xUnit**: Unit and integration testing
- **Moq**: Mocking framework for tests
- **TestContainers**: Integration testing with Redis
- **BenchmarkDotNet**: Performance testing