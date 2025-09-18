# Data Model: Taproom Chat System

**Feature**: Taproom - 실시간 채널 기반 채팅 서비스
**Date**: 2025-09-17
**Phase**: 1 - Data Model Design

## Entity Definitions

### 1. Message Entity

**Purpose**: Represents a chat message within a channel

```csharp
public class Message
{
    public string Id { get; set; }              // Redis Stream ID (e.g., "1672531200000-0")
    public string ChannelId { get; set; }       // Channel identifier
    public string UserId { get; set; }          // Session-based user identifier
    public string Nickname { get; set; }        // Display name of sender
    public string Content { get; set; }         // Message text content
    public MessageType Type { get; set; }       // User or System message
    public DateTime Timestamp { get; set; }     // When message was created
}

public enum MessageType
{
    User,    // Regular user message
    System   // System notification (join/leave)
}
```

**Validation Rules**:
- Content: 1-500 characters, no empty messages
- Nickname: 1-50 characters, no special characters except spaces
- Type: Must be valid enum value
- ChannelId: Must reference existing channel

**Storage Strategy**:
- Stored in Redis Streams with key pattern: `channel:{channelId}:messages`
- Stream ID used as Message.Id for ordering
- Message data stored as Redis hash fields

### 2. Channel Entity

**Purpose**: Represents a chat channel/room

```csharp
public class Channel
{
    public string Id { get; set; }              // Unique channel identifier
    public string Name { get; set; }            // Display name (user-provided)
    public string Description { get; set; }     // Optional channel description
    public DateTime CreatedAt { get; set; }     // Channel creation timestamp
    public DateTime LastActivityAt { get; set; } // Most recent message timestamp
    public HashSet<string> ActiveUsers { get; set; } // Currently connected user IDs
}
```

**Validation Rules**:
- Name: 1-50 characters, alphanumeric and spaces only
- Description: 0-200 characters if provided
- ActiveUsers: Set of valid user session IDs

**Storage Strategy**:
- Channel metadata: Redis hash `channel:{channelId}:info`
- Active users: Redis set `channel:{channelId}:users`
- Channel list: Redis set `channels:all`

### 3. UserSession Entity

**Purpose**: Represents a user's session and connection state

```csharp
public class UserSession
{
    public string Id { get; set; }              // Session identifier (GUID)
    public string Nickname { get; set; }        // User's display name
    public string CurrentChannelId { get; set; } // Currently active channel
    public DateTime ConnectedAt { get; set; }   // Session start time
    public DateTime LastSeenAt { get; set; }    // Last activity timestamp
    public string LastSeenStreamId { get; set; } // Last message ID seen in current channel
    public string ConnectionId { get; set; }    // SSE connection identifier
}
```

**Validation Rules**:
- Nickname: 1-50 characters, no special characters except spaces
- CurrentChannelId: Must reference existing channel
- LastSeenStreamId: Must be valid Redis Stream ID format

**Storage Strategy**:
- Session data: Redis hash `session:{sessionId}`
- Session to nickname mapping: Redis hash `sessions:nicknames`
- Active sessions: Redis set `sessions:active`

### 4. RateLimitInfo Entity

**Purpose**: Tracks rate limiting data per user

```csharp
public class RateLimitInfo
{
    public string UserId { get; set; }          // User session ID
    public int TokenCount { get; set; }         // Available tokens
    public DateTime LastRefill { get; set; }    // Last token refill time
    public List<DateTime> RecentMessages { get; set; } // Recent message timestamps
    public Dictionary<string, int> DuplicateCount { get; set; } // Content → count mapping
}
```

**Storage Strategy**:
- Rate limit data: Redis hash `ratelimit:{userId}`
- TTL: 24 hours for cleanup

## Entity Relationships

### 1. Channel ↔ Messages (1:N)
- One channel contains many messages
- Messages are ordered by Redis Stream ID (timestamp)
- Channel deletion removes all associated messages

### 2. Channel ↔ UserSessions (N:M)
- Multiple users can be in multiple channels
- Current relationship tracked in UserSession.CurrentChannelId
- Historical participation tracked in message history

### 3. UserSession ↔ Messages (1:N)
- One user session can send many messages
- Message.UserId links to UserSession.Id
- Message.Nickname denormalized for display performance

### 4. UserSession ↔ RateLimitInfo (1:1)
- One-to-one relationship for rate limiting
- RateLimitInfo created on first message send
- Cleaned up on session expiry

## Data Access Patterns

### 1. Message Operations

**Send Message**:
```
1. Validate user session and channel
2. Check rate limits
3. XADD to channel:{channelId}:messages
4. Update channel last activity
5. Notify SSE subscribers
```

**Load Message History**:
```
1. XREVRANGE channel:{channelId}:messages
2. Parse stream entries to Message objects
3. Apply pagination with cursor
4. Return ordered by timestamp (newest first)
```

### 2. Channel Operations

**Join Channel**:
```
1. Create channel if not exists
2. Add user to channel:{channelId}:users
3. Update user's CurrentChannelId
4. Send system message about join
5. Return channel info + recent messages
```

**List Channels**:
```
1. SMEMBERS channels:all
2. HMGET for each channel's info
3. Return sorted by LastActivityAt
```

### 3. Session Operations

**Create Session**:
```
1. Generate unique session ID
2. HSET session:{sessionId}
3. SADD sessions:active
4. Set session cookie
```

**Restore Session**:
```
1. Validate session cookie
2. HGET session:{sessionId}
3. Update LastSeenAt
4. Return session data
```

## Performance Optimizations

### 1. Redis Key Design
- Use consistent key patterns for efficient scanning
- Implement key expiration for automatic cleanup
- Use appropriate Redis data types for each use case

### 2. Message Loading
- Implement cursor-based pagination
- Limit message batch sizes (50 messages per load)
- Cache frequently accessed channel metadata

### 3. Real-time Updates
- Use Redis keyspace notifications for channel updates
- Maintain SSE connection pools efficiently
- Implement heartbeat for connection health

## Data Consistency

### 1. Eventual Consistency
- Message ordering guaranteed within single channel
- Cross-channel operations may have slight delays
- User presence updates are eventually consistent

### 2. Conflict Resolution
- Last-write-wins for user session updates
- Message IDs are monotonic (Redis Stream guarantees)
- Rate limiting uses atomic increment operations

### 3. Data Integrity
- Validation at API boundary
- Redis transactions for multi-key operations
- Graceful handling of Redis connection failures

## Migration Strategy

### 1. Schema Evolution
- Additive changes to Redis structures
- Maintain backward compatibility during transitions
- Use versioning in Redis keys if breaking changes needed

### 2. Data Archival
- Implement TTL-based message cleanup (30 days)
- Export important data before expiration
- Compress old message streams if needed

This data model supports all functional requirements while maintaining simplicity and performance for the MVP scope.