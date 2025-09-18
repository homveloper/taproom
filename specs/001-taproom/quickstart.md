# Quickstart Guide: Taproom Chat System

**Feature**: Taproom - 실시간 채널 기반 채팅 서비스
**Date**: 2025-09-17
**Purpose**: Validation scenarios for core user flows

## Prerequisites

- .NET 8+ SDK installed
- Redis server running (localhost:6379 or Docker)
- Modern web browser with SSE support

## Quick Setup

```bash
# Clone and navigate to project
cd taproom

# Start Redis (using Docker)
docker run -d -p 6379:6379 redis:latest

# Restore dependencies
dotnet restore

# Run the application
dotnet run
```

Expected output:
```
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: https://localhost:5001
      Application started. Press Ctrl+C to shut down.
```

## Core User Flow Validation

### Scenario 1: First-Time User Experience

**Steps**:
1. Navigate to `https://localhost:5001`
2. Enter nickname "TestUser1" when prompted
3. Click "Join Chat" button

**Expected Results**:
- ✅ Redirected to chat interface
- ✅ Automatically placed in #general channel
- ✅ See welcome message or existing chat history
- ✅ Chat input field is focused and ready

**Validation Commands**:
```bash
# Check Redis for user session
redis-cli HGETALL session:TestUser1

# Check user added to general channel
redis-cli SMEMBERS channel:general:users

# Verify default channel stream exists
redis-cli XINFO STREAM channel:general:messages
```

### Scenario 2: Send and Receive Messages

**Steps**:
1. In the chat input, type "Hello everyone!"
2. Press Enter or click Send button
3. Open a second browser tab/window
4. Join as "TestUser2" with same steps as Scenario 1
5. TestUser2 sends "Hi there!"

**Expected Results**:
- ✅ TestUser1's message appears immediately in chat
- ✅ TestUser2 sees TestUser1's message history upon joining
- ✅ TestUser1 receives TestUser2's message in real-time
- ✅ Messages show sender nickname and timestamp
- ✅ Own messages are visually distinct from others

**Validation Commands**:
```bash
# Check messages are stored in Redis Stream
redis-cli XRANGE channel:general:messages - +

# Verify message count
redis-cli XLEN channel:general:messages

# Check both users are in channel
redis-cli SMEMBERS channel:general:users
```

### Scenario 3: Channel Creation and Switching

**Steps**:
1. As TestUser1, click "Create/Join Channel" button
2. Enter "project-alpha" as channel name
3. Click "Join" button
4. Send message "This is the project alpha channel"
5. Click on "#general" in channel list to switch back

**Expected Results**:
- ✅ New channel "project-alpha" appears in channel list
- ✅ User is moved to project-alpha channel
- ✅ Channel shows empty history (newly created)
- ✅ Message sent successfully in new channel
- ✅ Switching back to #general shows original conversation
- ✅ Current channel is highlighted in channel list

**Validation Commands**:
```bash
# Check new channel exists
redis-cli SMEMBERS channels:all

# Verify project-alpha channel stream
redis-cli XRANGE channel:project-alpha:messages - +

# Check user moved between channels
redis-cli HGET session:TestUser1 CurrentChannelId
```

### Scenario 4: Message History and Pagination

**Steps**:
1. Send 55 messages in #general channel (can use script)
2. Refresh the browser page
3. Scroll up to the top of message list
4. Verify older messages load

**Expected Results**:
- ✅ Initial page load shows last 50 messages
- ✅ Scrolling up triggers loading of older messages
- ✅ Messages maintain correct chronological order
- ✅ Loading indicator appears during message fetch

**Test Script**:
```javascript
// Run in browser console to send multiple messages
for (let i = 1; i <= 55; i++) {
  setTimeout(() => {
    document.querySelector('#message-input').value = `Test message ${i}`;
    document.querySelector('#send-button').click();
  }, i * 100);
}
```

**Validation Commands**:
```bash
# Count total messages
redis-cli XLEN channel:general:messages

# Check message pagination works
curl -H "Cookie: TaproomSession=..." \
  "https://localhost:5001/api/messages/general?limit=10"
```

### Scenario 5: Rate Limiting

**Steps**:
1. Send 6 messages rapidly (within 10 seconds)
2. Observe system behavior

**Expected Results**:
- ✅ First 5 messages send successfully
- ✅ 6th message shows rate limit error
- ✅ Warning message displayed to user
- ✅ After 10 seconds, can send messages again

**Test Script**:
```javascript
// Send messages rapidly to trigger rate limit
for (let i = 1; i <= 7; i++) {
  setTimeout(() => {
    document.querySelector('#message-input').value = `Rapid message ${i}`;
    document.querySelector('#send-button').click();
  }, i * 100);
}
```

### Scenario 6: Session Persistence

**Steps**:
1. Join as "PersistentUser"
2. Send a message
3. Close browser completely
4. Reopen browser and navigate to the application

**Expected Results**:
- ✅ User is automatically logged in as "PersistentUser"
- ✅ User rejoins their last active channel
- ✅ Previous conversation history is visible
- ✅ No need to re-enter nickname

**Validation Commands**:
```bash
# Check session persists in Redis
redis-cli HGETALL session:PersistentUser

# Verify session is in active set
redis-cli SMEMBERS sessions:active
```

## Performance Validation

### Message Delivery Latency

**Test**:
```bash
# Use browser dev tools Network tab
# Send message and measure time to echo back
# Should be < 500ms
```

**Expected**: Message delivery under 500ms

### Channel Switching Speed

**Test**:
```bash
# Measure time from clicking channel to seeing messages
# Use Performance tab in browser dev tools
```

**Expected**: Channel switch under 1 second

### Concurrent Users

**Test**:
```bash
# Open 10 browser tabs
# Join same channel with different users
# Send messages simultaneously
```

**Expected**: All messages appear in all tabs

## Troubleshooting

### Redis Connection Issues
```bash
# Check Redis is running
redis-cli ping
# Should return: PONG

# Check Redis logs
docker logs <redis-container-id>
```

### Application Errors
```bash
# Check application logs
dotnet run --verbosity normal

# Check for common issues
curl -v https://localhost:5001/health
```

### SSE Connection Problems
```bash
# Test SSE endpoint directly
curl -H "Accept: text/event-stream" \
     -H "Cookie: TaproomSession=..." \
     "https://localhost:5001/api/stream/channel/general"
```

## Success Criteria

All scenarios must pass without errors:
- ✅ User registration and session management
- ✅ Real-time message sending and receiving
- ✅ Channel creation and navigation
- ✅ Message history with pagination
- ✅ Rate limiting enforcement
- ✅ Session persistence across browser restarts
- ✅ Performance targets met
- ✅ Concurrent user support

## Cleanup

```bash
# Clear all test data from Redis
redis-cli FLUSHDB

# Stop application
Ctrl+C

# Stop Redis container
docker stop <redis-container-id>
```

This quickstart validates all core user flows and ensures the system meets functional requirements before production deployment.