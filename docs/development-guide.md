# Development Guide

## Prerequisites

### Required Software
- **.NET 8+ SDK**: Download from [Microsoft .NET](https://dotnet.microsoft.com/download)
- **Redis Server**: Local installation or Docker
- **Git**: Version control
- **IDE**: Visual Studio, VS Code, or JetBrains Rider (recommended)

### Optional Tools
- **Docker**: For containerized Redis and deployment
- **Postman or Insomnia**: API testing
- **Redis CLI**: Redis debugging and inspection

## Environment Setup

### 1. Clone Repository
```bash
git clone <repository-url>
cd taproom
```

### 2. Start Redis Server

#### Option A: Docker (Recommended)
```bash
# Start Redis with persistence
docker run -d --name taproom-redis \
  -p 6379:6379 \
  -v taproom-redis-data:/data \
  redis:latest redis-server --appendonly yes

# Verify Redis is running
docker logs taproom-redis
```

#### Option B: Local Installation
```bash
# macOS (Homebrew)
brew install redis
brew services start redis

# Ubuntu/Debian
sudo apt-get install redis-server
sudo systemctl start redis-server

# Windows (WSL or native)
# Download from https://redis.io/download
```

### 3. Configure Application Settings

#### Development Configuration
Create or update `backend/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "Redis": "localhost:6379"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Taproom": "Debug"
    }
  },
  "AllowedHosts": "*",
  "RateLimiting": {
    "MessageRateLimit": 5,
    "MessageRateWindow": 10,
    "DuplicateMessageLimit": 3,
    "DuplicateMessageWindow": 60
  }
}
```

#### Environment Variables
Create `backend/.env.example` (copy to `.env` for local development):

```bash
# Redis Configuration
REDIS_CONNECTION_STRING=localhost:6379
REDIS_PASSWORD=
REDIS_DATABASE=0

# Application Settings
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://localhost:5000

# Session Configuration
SESSION_TIMEOUT_DAYS=7
SESSION_COOKIE_NAME=TaproomSession

# Rate Limiting
MESSAGE_RATE_LIMIT=5
MESSAGE_RATE_WINDOW_SECONDS=10
DUPLICATE_MESSAGE_LIMIT=3
DUPLICATE_MESSAGE_WINDOW_SECONDS=60

# Performance Settings
MAX_USERS_PER_CHANNEL=50
MAX_CONCURRENT_USERS=100
MESSAGE_TTL_DAYS=30
```

## Running the Application

### 1. Build and Run
```bash
cd backend
dotnet restore
dotnet build
dotnet run
```

### 2. Verify Health
```bash
# Check application health
curl http://localhost:5000/health

# Expected response:
# {"status":"healthy","timestamp":"2025-09-17T10:30:00.000Z"}
```

### 3. Test Basic Functionality
```bash
# Create session
curl -X POST http://localhost:5000/api/auth/session \
  -H "Content-Type: application/json" \
  -d '{"nickname": "developer"}' \
  -c cookies.txt

# Join channel
curl -X POST http://localhost:5000/api/channels/join \
  -H "Content-Type: application/json" \
  -d '{"channelName": "dev-test"}' \
  -b cookies.txt

# Send message
curl -X POST http://localhost:5000/api/messages \
  -H "Content-Type: application/json" \
  -d '{"channelId": "dev-test", "content": "Hello from development!"}' \
  -b cookies.txt
```

## Development Workflow

### 1. Project Structure
```
backend/
├── src/                        # Application source code
│   ├── api/                   # API controllers
│   ├── services/              # Business logic layer
│   ├── repositories/          # Data access layer
│   ├── models/                # Domain models and DTOs
│   ├── middleware/            # Custom middleware
│   └── health/                # Health check implementation
├── tests/                     # Test project (separate from main)
│   ├── unit/                  # Unit tests
│   ├── integration/           # Integration tests
│   ├── contract/              # API contract tests
│   └── performance/           # Performance tests
├── Program.cs                 # Application entry point
├── Taproom.csproj            # Main project file
└── appsettings.*.json        # Configuration files
```

### 2. Development Commands
```bash
# Build project
dotnet build

# Run with hot reload
dotnet watch run

# Run tests
dotnet test tests/

# Run specific test category
dotnet test tests/ --filter Category=Unit
dotnet test tests/ --filter Category=Integration
dotnet test tests/ --filter Category=Performance

# Build for production
dotnet build --configuration Release
```

### 3. Code Style and Conventions

#### C# Naming Conventions
- **Classes**: PascalCase (`MessageService`)
- **Methods**: PascalCase (`SendMessageAsync`)
- **Properties**: PascalCase (`ChannelId`)
- **Fields**: camelCase with underscore (`_messageRepository`)
- **Constants**: PascalCase (`MaxMessageLength`)

#### ErrorOr Pattern Usage
```csharp
// Repository method
public async Task<ErrorOr<Message>> AddMessageAsync(Message message)
{
    try
    {
        // Implementation
        return message;
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Failed to add message");
        return Error.Failure("Database operation failed");
    }
}

// Service method
public async Task<ErrorOr<Message>> SendMessageAsync(string channelId, string content, string userId)
{
    // Validation
    if (string.IsNullOrWhiteSpace(content))
        return Error.Validation("Message content cannot be empty");

    // Business logic
    var addResult = await _messageRepository.AddMessageAsync(message);
    if (addResult.IsError) return addResult.Errors;

    return addResult.Value;
}

// Controller method
public async Task<IActionResult> SendMessage([FromBody] SendMessageRequest request)
{
    var result = await _messageService.SendMessageAsync(request.ChannelId, request.Content, userId);

    return result.Match(
        message => Created($"/api/messages/{message.Id}", message),
        errors => HandleErrors(errors)
    );
}
```

### 4. Testing Strategy

#### Unit Tests
```bash
# Run all unit tests
dotnet test tests/ --filter Category=Unit

# Run specific test class
dotnet test tests/ --filter ClassName=MessageServiceTests

# Run with coverage
dotnet test tests/ --collect:"XPlat Code Coverage"
```

#### Integration Tests
Integration tests use TestContainers for Redis:

```csharp
[Fact]
public async Task SendMessage_ShouldPersistToRedis()
{
    // Arrange
    using var redis = new RedisContainer()
        .WithImage("redis:latest");

    await redis.StartAsync();

    var connectionString = redis.GetConnectionString();
    // Test implementation
}
```

#### Performance Tests
```bash
# Run performance tests
dotnet test tests/ --filter Category=Performance

# Run specific performance test
dotnet run --project tests/ --configuration Release -- --filter *MessageDeliveryPerformance*
```

### 5. Debugging

#### Redis Debugging
```bash
# Connect to Redis CLI
redis-cli

# Monitor all Redis commands
MONITOR

# Check specific keys
KEYS channel:*
XRANGE channel:general:messages - +
SMEMBERS channel:general:users
HGETALL session:12345-abcd
```

#### Application Debugging
```bash
# Enable detailed logging
export ASPNETCORE_ENVIRONMENT=Development
export Logging__LogLevel__Default=Debug

# Run with debugger attachment
dotnet run --configuration Debug
```

#### SSE Connection Debugging
```bash
# Test SSE connection
curl -N http://localhost:5000/api/stream/channel/general \
  -H "Accept: text/event-stream" \
  -b cookies.txt \
  -v

# Monitor with specific event types
curl -N http://localhost:5000/api/stream/channel/general \
  -H "Accept: text/event-stream" \
  -b cookies.txt | grep "event: newMessage"
```

## Common Development Tasks

### 1. Adding New API Endpoint

1. **Create model/DTO**:
```csharp
public record CreateChannelRequest(string Name, string? Description);
```

2. **Add repository method**:
```csharp
public async Task<ErrorOr<Channel>> CreateChannelAsync(Channel channel)
{
    // Implementation with ErrorOr pattern
}
```

3. **Add service method**:
```csharp
public async Task<ErrorOr<Channel>> CreateChannelAsync(string name, string? description)
{
    // Business logic and validation
}
```

4. **Add controller action**:
```csharp
[HttpPost("channels")]
public async Task<IActionResult> CreateChannel([FromBody] CreateChannelRequest request)
{
    // Controller implementation with ErrorOr handling
}
```

5. **Add tests**:
```csharp
[Fact]
public async Task CreateChannel_ValidRequest_ShouldReturnChannel()
{
    // Test implementation
}
```

### 2. Modifying Redis Data Structure

1. **Update repository interface**
2. **Implement in Redis repository**
3. **Update migration logic if needed**
4. **Add/update tests**
5. **Update documentation**

### 3. Adding New SSE Event Type

1. **Add event type enum/constant**
2. **Update `ChannelSubscriptionService`**
3. **Add event formatting logic**
4. **Update SSE documentation**
5. **Add integration tests**

## Troubleshooting

### Common Issues

#### Redis Connection Issues
```bash
# Check Redis status
docker ps | grep redis
redis-cli ping

# Check connection string
echo $REDIS_CONNECTION_STRING

# Restart Redis
docker restart taproom-redis
```

#### Build Errors
```bash
# Clean build artifacts
dotnet clean
rm -rf bin/ obj/

# Restore packages
dotnet restore

# Rebuild
dotnet build
```

#### Test Failures
```bash
# Run specific failing test
dotnet test tests/ --filter TestName

# Run with verbose output
dotnet test tests/ --verbosity normal

# Check test logs
cat tests/TestResults/*/coverage.*.xml
```

#### Performance Issues
```bash
# Profile application
dotnet run --configuration Release
curl http://localhost:5000/health

# Monitor Redis performance
redis-cli --latency-history -h localhost -p 6379

# Check memory usage
docker stats taproom-redis
```

### Debugging Tips

1. **Use structured logging**: Include correlation IDs and context
2. **Monitor Redis operations**: Use Redis MONITOR for debugging
3. **Test with multiple clients**: Verify concurrent behavior
4. **Check rate limiting**: Ensure rate limits don't affect development
5. **Validate SSE connections**: Use browser dev tools or curl

### Performance Optimization

1. **Redis Connection Pooling**: Ensure proper connection management
2. **Batch Operations**: Group Redis operations when possible
3. **Efficient Queries**: Use appropriate Redis data structures
4. **Memory Management**: Monitor garbage collection and object lifetime
5. **Async/Await**: Ensure proper async usage throughout the stack