# API Reference

## Base URL
- Development: `https://localhost:5001`
- All API endpoints are prefixed with `/api`

## Authentication

All API endpoints (except `/api/auth/session`) require a valid session cookie. Sessions are created via the auth endpoint and automatically managed via HTTP-only cookies.

### Session Cookie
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

### Rate Limit Testing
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