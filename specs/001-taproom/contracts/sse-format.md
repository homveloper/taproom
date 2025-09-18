# SSE Message Format Specification

**Feature**: Taproom Real-time Messaging
**Protocol**: Server-Sent Events with JSON-RPC 2.0 Notifications
**Date**: 2025-09-17

## Protocol Overview

All real-time messages from server to client are delivered via Server-Sent Events (SSE) using the JSON-RPC 2.0 Notification format. The SSE `event` field is always set to `rpc`, and the `data` field contains the JSON-RPC payload.

## Message Structure

### Single Event Format
```
event: rpc
data: {"jsonrpc": "2.0", "method": "methodName", "params": {...}}
id: 1672531200000-0
```

### Batch Event Format
```
event: rpc
data: [{"jsonrpc": "2.0", "method": "method1", "params": {...}}, {"jsonrpc": "2.0", "method": "method2", "params": {...}}]
id: 1672531200000-0
```

## Method Types

### 1. newMessage

**Description**: A new message has been posted to the channel

**Parameters**:
```json
{
  "id": "1672531200000-0",
  "channelId": "general",
  "userId": "session-abc123",
  "nickname": "JohnDoe",
  "content": "Hello everyone!",
  "type": "User",
  "timestamp": "2023-01-01T12:00:00Z"
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "newMessage", "params": {"id": "1672531200000-0", "channelId": "general", "userId": "session-abc123", "nickname": "JohnDoe", "content": "Hello everyone!", "type": "User", "timestamp": "2023-01-01T12:00:00Z"}}
id: 1672531200000-0
```

### 2. userJoined

**Description**: A user has joined the channel

**Parameters**:
```json
{
  "channelId": "general",
  "userId": "session-def456",
  "nickname": "JaneSmith"
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "userJoined", "params": {"channelId": "general", "userId": "session-def456", "nickname": "JaneSmith"}}
id: system-join-1672531200001
```

### 3. userLeft

**Description**: A user has left the channel

**Parameters**:
```json
{
  "channelId": "general",
  "userId": "session-def456",
  "nickname": "JaneSmith"
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "userLeft", "params": {"channelId": "general", "userId": "session-def456", "nickname": "JaneSmith"}}
id: system-leave-1672531200002
```

### 4. heartbeat

**Description**: Keep-alive message to detect connection health

**Parameters**:
```json
{
  "timestamp": "2023-01-01T12:00:00Z"
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "heartbeat", "params": {"timestamp": "2023-01-01T12:00:00Z"}}
id: heartbeat-1672531200003
```

### 5. channelUpdate

**Description**: Channel metadata has been updated (user count, etc.)

**Parameters**:
```json
{
  "channelId": "general",
  "userCount": 5,
  "lastActivityAt": "2023-01-01T12:00:00Z"
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "channelUpdate", "params": {"channelId": "general", "userCount": 5, "lastActivityAt": "2023-01-01T12:00:00Z"}}
id: channel-update-1672531200004
```

### 6. rateLimitWarning

**Description**: User is approaching rate limit

**Parameters**:
```json
{
  "remainingTokens": 2,
  "resetTime": "2023-01-01T12:01:00Z",
  "message": "You are sending messages quickly. Please slow down."
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "rateLimitWarning", "params": {"remainingTokens": 2, "resetTime": "2023-01-01T12:01:00Z", "message": "You are sending messages quickly. Please slow down."}}
id: ratelimit-warning-1672531200005
```

### 7. error

**Description**: An error occurred processing a user action

**Parameters**:
```json
{
  "code": "MESSAGE_TOO_LONG",
  "message": "Message exceeds 500 character limit",
  "details": {
    "maxLength": 500,
    "actualLength": 750
  }
}
```

**Example**:
```
event: rpc
data: {"jsonrpc": "2.0", "method": "error", "params": {"code": "MESSAGE_TOO_LONG", "message": "Message exceeds 500 character limit", "details": {"maxLength": 500, "actualLength": 750}}}
id: error-1672531200006
```

## Event ID Format

### Message Events
- Format: `{redis-stream-id}` (e.g., "1672531200000-0")
- Source: Redis Stream automatic ID generation

### System Events
- Format: `{type}-{category}-{timestamp}` (e.g., "system-join-1672531200001")
- Types: system, heartbeat, channel-update, ratelimit-warning, error

## Client Implementation Notes

### HTMX Integration
```html
<div hx-sse="connect:/api/stream/channel/general">
  <div hx-sse="message,rpc" hx-sse-swap="message">
    <!-- Message will be processed by JavaScript handler -->
  </div>
</div>
```

### JavaScript Handler Example
```javascript
document.addEventListener('htmx:sseMessage', function(event) {
  if (event.detail.type === 'rpc') {
    const notification = JSON.parse(event.detail.data);

    switch (notification.method) {
      case 'newMessage':
        handleNewMessage(notification.params);
        break;
      case 'userJoined':
        handleUserJoined(notification.params);
        break;
      case 'userLeft':
        handleUserLeft(notification.params);
        break;
      case 'heartbeat':
        // Update connection status
        break;
      case 'error':
        showErrorMessage(notification.params);
        break;
    }
  }
});
```

### Reconnection Logic
- Client should use `Last-Event-ID` header for reconnection
- Server resumes stream from the provided event ID
- Missing messages during disconnection are replayed

## Error Handling

### Connection Errors
- Client implements exponential backoff for reconnection
- Maximum reconnection attempts: 10
- Connection timeout: 30 seconds

### Malformed Messages
- Server logs malformed messages but continues streaming
- Client ignores messages that don't parse as valid JSON-RPC

### Rate Limiting
- Server may throttle SSE connections per user
- Rate limit warnings sent before disconnection

This format ensures consistent, type-safe real-time communication while maintaining compatibility with HTMX and standard SSE implementations.