# Taproom - Real-time Chat API

A high-performance, Redis-backed real-time chat API built with ASP.NET Core. Taproom supports multiple chat channels, real-time messaging via Server-Sent Events (SSE), and comprehensive session management.

## Architecture Overview

- **Backend**: ASP.NET Core 8+ with C#
- **Database**: Redis (Streams for messages, Sets for user presence, Hashes for metadata)
- **Real-time Communication**: Server-Sent Events (SSE) with JSON-RPC 2.0 format
- **Authentication**: Session-based with HTTP-only cookies
- **Performance**: < 500ms message delivery, < 1s channel switching
- **Rate Limiting**: 5 messages per 10 seconds per user
- **Duplicate Prevention**: 3 identical messages within 60 seconds

## Quick Start

```bash
# Start Redis
docker run -d -p 6379:6379 redis:latest

# Clone and run the application
git clone <repository-url>
cd taproom/backend
dotnet run

# Health check
curl https://localhost:5001/health
```

## API Documentation

### Base URL
- Development: `https://localhost:5001`
- All API endpoints are prefixed with `/api`

### Authentication

All API endpoints (except `/api/auth/session`) require a valid session cookie. Sessions are created via the auth endpoint and automatically managed via HTTP-only cookies.

#### Session Cookie
- **Name**: `TaproomSession`
- **Type**: HTTP-only, Secure, SameSite=Strict
- **Expiration**: 7 days
- **Format**: UUID string

---

## API Endpoints

### 1. Authentication

#### POST /api/auth/session
Create or update a user session.

**Request Body:**
```json
{
  "nickname": "john_doe"
}
```

**Validation:**
- `nickname`: 1-50 characters, alphanumeric and spaces only

**Response (200 OK):**
```json
{
  "sessionId": "550e8400-e29b-41d4-a716-446655440000",
  "nickname": "john_doe",
  "currentChannelId": null
}
```

**Error Responses:**
```json
// 400 Bad Request - Invalid nickname
{
  "error": "Invalid nickname format",
  "code": "VALIDATION_ERROR",
  "details": {
    "field": "nickname",
    "message": "Must be 1-50 characters, alphanumeric and spaces only"
  }
}
```

**cURL Example:**
```bash
curl -X POST https://localhost:5001/api/auth/session \
  -H "Content-Type: application/json" \
  -d '{"nickname": "john_doe"}' \
  -c cookies.txt
```

---

### 2. Messages

#### POST /api/messages
Send a message to a channel.

**Authentication Required:** Yes

**Request Body:**
```json
{
  "channelId": "general",
  "content": "Hello everyone!"
}
```

**Validation:**
- `channelId`: 1-50 characters, required
- `content`: 1-500 characters, required

**Response (201 Created):**
```json
{
  "id": "1672531200000-0",
  "channelId": "general",
  "userId": "550e8400-e29b-41d4-a716-446655440000",
  "nickname": "john_doe",
  "content": "Hello everyone!",
  "type": "User",
  "timestamp": "2025-09-17T10:30:00.000Z"
}
```

**Error Responses:**
```json
// 400 Bad Request - Rate limited
{
  "error": "Rate limit exceeded",
  "code": "RATE_LIMITED"
}

// 400 Bad Request - Duplicate message
{
  "error": "Duplicate message detected",
  "code": "VALIDATION_ERROR"
}

// 401 Unauthorized - No session
{
  "error": "User session required",
  "code": "UNAUTHORIZED"
}
```

**cURL Example:**
```bash
curl -X POST https://localhost:5001/api/messages \
  -H "Content-Type: application/json" \
  -d '{"channelId": "general", "content": "Hello everyone!"}' \
  -b cookies.txt
```

#### GET /api/messages/{channelId}
Get message history for a channel with cursor-based pagination.

**Authentication Required:** No (but user session affects channel access)

**Path Parameters:**
- `channelId`: Channel identifier (required)

**Query Parameters:**
- `cursor`: Pagination cursor (optional, Redis Stream ID format)
- `limit`: Number of messages (1-100, default: 50)

**Response (200 OK):**
```json
{
  "messages": [
    {
      "id": "1672531200000-0",
      "channelId": "general",
      "userId": "550e8400-e29b-41d4-a716-446655440000",
      "nickname": "john_doe",
      "content": "Hello everyone!",
      "type": "User",
      "timestamp": "2025-09-17T10:30:00.000Z"
    }
  ],
  "hasMore": true,
  "nextCursor": "1672531100000-0"
}
```

**Error Responses:**
```json
// 404 Not Found - Channel doesn't exist
{
  "error": "Channel not found",
  "code": "NOT_FOUND"
}

// 400 Bad Request - Invalid parameters
{
  "error": "Limit must be between 1 and 100",
  "code": "VALIDATION_ERROR"
}
```

**cURL Example:**
```bash
# Get latest 20 messages
curl "https://localhost:5001/api/messages/general?limit=20" \
  -b cookies.txt

# Get messages before a specific cursor
curl "https://localhost:5001/api/messages/general?cursor=1672531200000-0&limit=10" \
  -b cookies.txt
```

---

### 3. Channels

#### GET /api/channels
List all available channels with activity information.

**Authentication Required:** No (but user session affects `isActive` flag)

**Response (200 OK):**
```json
{
  "channels": [
    {
      "id": "general",
      "name": "general",
      "description": null,
      "userCount": 5,
      "lastActivityAt": "2025-09-17T10:30:00.000Z",
      "isActive": false
    },
    {
      "id": "random",
      "name": "random",
      "description": "Random discussions",
      "userCount": 2,
      "lastActivityAt": "2025-09-17T10:25:00.000Z",
      "isActive": true
    }
  ]
}
```

**cURL Example:**
```bash
curl https://localhost:5001/api/channels \
  -b cookies.txt
```

#### POST /api/channels/join
Join or create a channel.

**Authentication Required:** Yes

**Request Body:**
```json
{
  "channelName": "general"
}
```

**Validation:**
- `channelName`: 1-50 characters, required

**Response (200 OK for existing channel, 201 Created for new channel):**
```json
{
  "channel": {
    "id": "general",
    "name": "general",
    "description": null,
    "userCount": 6,
    "lastActivityAt": "2025-09-17T10:30:00.000Z",
    "isActive": true
  },
  "recentMessages": [
    {
      "id": "1672531200000-0",
      "channelId": "general",
      "userId": "550e8400-e29b-41d4-a716-446655440000",
      "nickname": "john_doe",
      "content": "Hello everyone!",
      "type": "User",
      "timestamp": "2025-09-17T10:30:00.000Z"
    }
  ],
  "userCount": 6
}
```

**Error Responses:**
```json
// 401 Unauthorized - No session
{
  "error": "User session required",
  "code": "UNAUTHORIZED"
}

// 400 Bad Request - Invalid channel name
{
  "error": "Invalid channel name",
  "code": "VALIDATION_ERROR"
}
```

**cURL Example:**
```bash
curl -X POST https://localhost:5001/api/channels/join \
  -H "Content-Type: application/json" \
  -d '{"channelName": "general"}' \
  -b cookies.txt
```

#### DELETE /api/channels/{channelId}/leave
Leave a channel.

**Authentication Required:** Yes

**Path Parameters:**
- `channelId`: Channel identifier (required)

**Response (204 No Content):** Empty body on success

**Error Responses:**
```json
// 404 Not Found - Channel not found or user not in channel
{
  "error": "Channel not found or user not in channel",
  "code": "NOT_FOUND"
}

// 401 Unauthorized - No session
{
  "error": "User session required",
  "code": "UNAUTHORIZED"
}
```

**cURL Example:**
```bash
curl -X DELETE https://localhost:5001/api/channels/general/leave \
  -b cookies.txt
```

---

### 4. Real-time Streaming (SSE)

#### GET /api/stream/channel/{channelId}
Subscribe to real-time events for a channel via Server-Sent Events.

**Authentication Required:** Yes

**Path Parameters:**
- `channelId`: Channel identifier (required)

**Query Parameters:**
- `lastEventId`: Resume from specific event ID (optional)

**Response Headers:**
```
Content-Type: text/event-stream
Cache-Control: no-cache
Connection: keep-alive
Access-Control-Allow-Origin: *
```

**SSE Event Format (JSON-RPC 2.0):**
```
event: newMessage
id: 1672531200000-0
data: {"jsonrpc":"2.0","method":"newMessage","params":{"id":"1672531200000-0","channelId":"general","userId":"550e8400-e29b-41d4-a716-446655440000","nickname":"john_doe","content":"Hello everyone!","type":"User","timestamp":"2025-09-17T10:30:00.000Z"}}

event: heartbeat
id: system-heartbeat-1672531260000
data: {"jsonrpc":"2.0","method":"heartbeat","params":{"type":"ping","timestamp":"2025-09-17T10:31:00.000Z"}}

event: userJoined
id: system-userjoin-1672531270000
data: {"jsonrpc":"2.0","method":"userJoined","params":{"userId":"another-user-id","nickname":"jane_doe","channelId":"general","timestamp":"2025-09-17T10:31:10.000Z"}}

event: userLeft
id: system-userleft-1672531280000
data: {"jsonrpc":"2.0","method":"userLeft","params":{"userId":"another-user-id","nickname":"jane_doe","channelId":"general","timestamp":"2025-09-17T10:31:20.000Z"}}

event: error
id: system-error-1672531290000
data: {"jsonrpc":"2.0","method":"error","params":{"error":"Internal server error","message":"Connection timeout"}}
```

**Event Types:**
- `newMessage`: New message posted to channel
- `heartbeat`: Connection keepalive (every 30 seconds)
- `userJoined`: User joined the channel
- `userLeft`: User left the channel
- `error`: Error occurred in the stream

**Event ID Format:**
- Messages: Redis Stream ID format (`{timestamp}-{sequence}`)
- System events: `system-{type}-{timestamp}`

**Error Responses:**
```json
// 404 Not Found - Channel doesn't exist
{
  "error": "Channel not found",
  "code": "NOT_FOUND"
}

// 401 Unauthorized - No session
{
  "error": "User session required",
  "code": "UNAUTHORIZED"
}
```

**JavaScript Example:**
```javascript
const eventSource = new EventSource('/api/stream/channel/general');

eventSource.onmessage = function(event) {
    const data = JSON.parse(event.data);
    console.log('Received:', data.method, data.params);
};

eventSource.addEventListener('newMessage', function(event) {
    const message = JSON.parse(event.data).params;
    console.log('New message:', message.content);
});

eventSource.addEventListener('heartbeat', function(event) {
    console.log('Heartbeat received');
});

eventSource.onerror = function(event) {
    console.error('SSE connection error');
};
```

**cURL Example (will stream indefinitely):**
```bash
curl -N https://localhost:5001/api/stream/channel/general \
  -H "Accept: text/event-stream" \
  -b cookies.txt
```

---

## Rate Limiting

### Rules
- **Message Rate Limit**: 5 messages per 10 seconds per user
- **Duplicate Prevention**: Maximum 3 identical messages within 60 seconds
- **Connection Limit**: 100 total concurrent users across all channels
- **Channel Limit**: 50 users per channel

### Rate Limit Headers
Rate limit information is included in error responses:

```json
{
  "error": "Rate limit exceeded",
  "code": "RATE_LIMITED",
  "details": {
    "retryAfter": 5,
    "limit": 5,
    "window": 10
  }
}
```

### Rate Limit Bypass for Testing
During development, rate limits can be tested by sending messages rapidly:

```bash
# Send 7 messages rapidly (first 5 succeed, next 2 are rate limited)
for i in {1..7}; do
  curl -X POST https://localhost:5001/api/messages \
    -H "Content-Type: application/json" \
    -d "{\"channelId\": \"general\", \"content\": \"Test message $i\"}" \
    -b cookies.txt
done
```

---

## Error Handling

### Standard Error Response Format
All API errors follow a consistent format:

```json
{
  "error": "Human-readable error message",
  "code": "MACHINE_READABLE_CODE",
  "details": "Optional additional context or validation details"
}
```

### Common Error Codes
- `VALIDATION_ERROR`: Request validation failed
- `UNAUTHORIZED`: Authentication required or session invalid
- `RATE_LIMITED`: Rate limit exceeded
- `NOT_FOUND`: Resource not found
- `INTERNAL_ERROR`: Server error

### HTTP Status Codes
- `200 OK`: Successful GET request
- `201 Created`: Successful POST request creating new resource
- `204 No Content`: Successful DELETE request
- `400 Bad Request`: Client error (validation, rate limiting)
- `401 Unauthorized`: Authentication required
- `404 Not Found`: Resource not found
- `500 Internal Server Error`: Server error

---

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

### Monitoring
Health check endpoint for monitoring:

```bash
curl https://localhost:5001/health
```

Response:
```json
{
  "status": "healthy",
  "timestamp": "2025-09-17T10:30:00.000Z"
}
```

---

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

### Message TTL
- Messages automatically expire after 30 days
- Sessions expire after 7 days of inactivity
- Rate limit data expires after the rate limit window

---

## HTMX Integration

The API is designed to work seamlessly with HTMX for dynamic web applications:

```html
<!-- Send message form -->
<form hx-post="/api/messages"
      hx-target="#message-list"
      hx-swap="beforeend">
  <input type="hidden" name="channelId" value="general">
  <input type="text" name="content" placeholder="Type a message...">
  <button type="submit">Send</button>
</form>

<!-- Real-time message updates -->
<div id="message-list"
     hx-ext="sse"
     sse-connect="/api/stream/channel/general">
  <div sse-swap="newMessage" hx-swap="beforeend">
    <!-- Messages appear here -->
  </div>
</div>

<!-- Channel list -->
<div hx-get="/api/channels"
     hx-trigger="load"
     hx-target="#channel-list">
  <!-- Channels loaded here -->
</div>
```

---

## Testing

### Integration Tests
```bash
# Run all tests
dotnet test

# Run specific test category
dotnet test --filter Category=Integration
dotnet test --filter Category=Performance
dotnet test --filter Category=Contract
```

### Manual Testing Scenarios

#### 1. Basic Message Flow
```bash
# 1. Create session
curl -X POST https://localhost:5001/api/auth/session \
  -H "Content-Type: application/json" \
  -d '{"nickname": "testuser"}' \
  -c cookies.txt

# 2. Join channel
curl -X POST https://localhost:5001/api/channels/join \
  -H "Content-Type: application/json" \
  -d '{"channelName": "test"}' \
  -b cookies.txt

# 3. Send message
curl -X POST https://localhost:5001/api/messages \
  -H "Content-Type: application/json" \
  -d '{"channelId": "test", "content": "Hello!"}' \
  -b cookies.txt

# 4. Get message history
curl https://localhost:5001/api/messages/test \
  -b cookies.txt
```

#### 2. Real-time Updates
```bash
# Terminal 1: Start SSE connection
curl -N https://localhost:5001/api/stream/channel/test \
  -H "Accept: text/event-stream" \
  -b cookies.txt

# Terminal 2: Send messages (will appear in Terminal 1)
curl -X POST https://localhost:5001/api/messages \
  -H "Content-Type: application/json" \
  -d '{"channelId": "test", "content": "Real-time test!"}' \
  -b cookies.txt
```

#### 3. Rate Limiting Test
```bash
# Send messages rapidly to trigger rate limit
for i in {1..7}; do
  echo "Sending message $i"
  curl -X POST https://localhost:5001/api/messages \
    -H "Content-Type: application/json" \
    -d "{\"channelId\": \"test\", \"content\": \"Rate limit test $i\"}" \
    -b cookies.txt \
    -w "\nStatus: %{http_code}\n\n"
done
```

---

## Development Setup

### Prerequisites
- .NET 8+ SDK
- Redis server
- Git

### Environment Configuration
```bash
# appsettings.Development.json
{
  "ConnectionStrings": {
    "Redis": "localhost:6379"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```

### Docker Development
```bash
# Start Redis with persistence
docker run -d --name taproom-redis \
  -p 6379:6379 \
  -v taproom-redis-data:/data \
  redis:latest redis-server --appendonly yes

# Run application
dotnet run --environment Development
```

### Production Considerations
- Use Redis cluster for high availability
- Implement proper SSL/TLS termination
- Configure rate limiting based on actual capacity
- Set up monitoring and alerting
- Use CDN for static assets if serving web UI
- Implement proper backup strategy for Redis
- Configure log aggregation (e.g., ELK stack)

---

## API Changelog

### Version 1.0.0 (Current)
- Initial API implementation
- Basic messaging and channel management
- SSE real-time updates with JSON-RPC 2.0 format
- Session-based authentication
- Rate limiting and duplicate prevention
- Performance optimizations for Redis operations

---

## Support

For issues, questions, or contributions, please refer to the project repository or documentation.