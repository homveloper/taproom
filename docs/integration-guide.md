# Integration Guide

## HTMX Integration

Taproom API is designed to work seamlessly with HTMX for building dynamic web applications without complex JavaScript frameworks.

### 1. Basic HTMX Setup

#### HTML Page Structure
```html
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>Taproom Chat</title>
    <script src="https://unpkg.com/htmx.org@1.9.6"></script>
    <script src="https://unpkg.com/htmx.org@1.9.6/dist/ext/sse.js"></script>
    <link href="https://cdn.jsdelivr.net/npm/tailwindcss@2.2.19/dist/tailwind.min.css" rel="stylesheet">
</head>
<body class="bg-gray-100">
    <div id="app" class="container mx-auto p-4">
        <!-- Chat interface will be loaded here -->
    </div>
</body>
</html>
```

### 2. Authentication with HTMX

#### Session Creation Form
```html
<!-- User login form -->
<div id="auth-form" hx-target="#chat-interface" hx-swap="outerHTML">
    <form hx-post="/api/auth/session"
          hx-trigger="submit"
          hx-target="#auth-form"
          hx-swap="outerHTML"
          class="bg-white p-6 rounded-lg shadow-md">
        <h2 class="text-2xl font-bold mb-4">Join Chat</h2>

        <div class="mb-4">
            <label for="nickname" class="block text-sm font-medium text-gray-700">
                Nickname
            </label>
            <input type="text"
                   id="nickname"
                   name="nickname"
                   required
                   maxlength="50"
                   pattern="[a-zA-Z0-9 ]+"
                   class="mt-1 block w-full rounded-md border-gray-300 shadow-sm">
        </div>

        <button type="submit"
                class="w-full bg-blue-500 text-white py-2 px-4 rounded-md hover:bg-blue-600">
            Join Chat
        </button>
    </form>
</div>
```

#### Success Response Template
```html
<!-- Server returns this after successful auth -->
<div id="chat-interface" hx-ext="sse" sse-connect="/api/stream/channel/general">
    <div class="flex h-screen bg-white rounded-lg shadow-md">
        <!-- Channel list sidebar -->
        <div class="w-1/4 bg-gray-50 p-4">
            <h3 class="font-bold mb-4">Channels</h3>
            <div id="channel-list"
                 hx-get="/api/channels"
                 hx-trigger="load"
                 hx-swap="innerHTML">
                <!-- Channels loaded here -->
            </div>
        </div>

        <!-- Chat area -->
        <div class="flex-1 flex flex-col">
            <!-- Messages area -->
            <div id="message-list"
                 class="flex-1 p-4 overflow-y-auto"
                 sse-swap="newMessage"
                 hx-swap="beforeend">
                <!-- Messages appear here -->
            </div>

            <!-- Message input -->
            <div class="p-4 border-t">
                <form hx-post="/api/messages"
                      hx-target="#message-list"
                      hx-swap="beforeend"
                      class="flex gap-2">
                    <input type="hidden" name="channelId" value="general">
                    <input type="text"
                           name="content"
                           placeholder="Type a message..."
                           maxlength="500"
                           required
                           class="flex-1 rounded-md border-gray-300">
                    <button type="submit"
                            class="bg-blue-500 text-white px-4 py-2 rounded-md">
                        Send
                    </button>
                </form>
            </div>
        </div>
    </div>
</div>
```

### 3. Real-time Messaging

#### SSE Message Templates
```html
<!-- Template for new messages (server returns this) -->
<div class="message mb-2 p-2 bg-gray-50 rounded" id="message-{id}">
    <div class="flex items-center gap-2 mb-1">
        <span class="font-medium text-blue-600">{nickname}</span>
        <span class="text-xs text-gray-500">{timestamp}</span>
    </div>
    <div class="text-gray-800">{content}</div>
</div>

<!-- Template for user join/leave events -->
<div class="system-message mb-2 p-2 bg-yellow-50 rounded text-sm text-gray-600">
    <span class="font-medium">{nickname}</span> {action} the channel
    <span class="text-xs">({timestamp})</span>
</div>
```

#### SSE Event Handling
```html
<script>
// Additional SSE event handling
document.addEventListener('DOMContentLoaded', function() {
    // Handle heartbeat events
    document.body.addEventListener('htmx:sseMessage', function(e) {
        if (e.detail.type === 'heartbeat') {
            console.log('Connection alive');
            // Update connection status indicator
            document.getElementById('connection-status').classList.add('text-green-500');
        }
    });

    // Handle user presence events
    document.body.addEventListener('htmx:sseMessage', function(e) {
        if (e.detail.type === 'userJoined' || e.detail.type === 'userLeft') {
            // Refresh channel user list
            htmx.trigger('#channel-list', 'refresh');
        }
    });

    // Handle connection errors
    document.body.addEventListener('htmx:sseError', function(e) {
        console.error('SSE connection error:', e.detail);
        document.getElementById('connection-status').classList.add('text-red-500');
    });
});
</script>
```

### 4. Channel Management

#### Channel List Component
```html
<div id="channel-list">
    <!-- Server renders this list -->
    <div class="space-y-2">
        <div class="channel-item p-2 rounded cursor-pointer hover:bg-gray-200"
             hx-post="/api/channels/join"
             hx-vals='{"channelName": "general"}'
             hx-target="#chat-area"
             hx-swap="outerHTML">
            <div class="flex justify-between items-center">
                <span class="font-medium"># general</span>
                <span class="text-xs bg-blue-100 text-blue-800 px-2 py-1 rounded">5</span>
            </div>
        </div>

        <div class="channel-item p-2 rounded cursor-pointer hover:bg-gray-200"
             hx-post="/api/channels/join"
             hx-vals='{"channelName": "random"}'
             hx-target="#chat-area"
             hx-swap="outerHTML">
            <div class="flex justify-between items-center">
                <span class="font-medium"># random</span>
                <span class="text-xs bg-gray-100 text-gray-800 px-2 py-1 rounded">2</span>
            </div>
        </div>
    </div>

    <!-- Create new channel form -->
    <div class="mt-4 pt-4 border-t">
        <form hx-post="/api/channels/join"
              hx-target="#channel-list"
              hx-swap="outerHTML"
              class="flex gap-2">
            <input type="text"
                   name="channelName"
                   placeholder="New channel..."
                   class="flex-1 text-sm rounded border-gray-300">
            <button type="submit" class="text-sm bg-green-500 text-white px-2 py-1 rounded">
                +
            </button>
        </form>
    </div>
</div>
```

#### Channel Switch Response
```html
<!-- Server returns this when joining a channel -->
<div id="chat-area"
     hx-ext="sse"
     sse-connect="/api/stream/channel/{channelId}"
     sse-close="previous">

    <div class="chat-header p-4 border-b bg-white">
        <div class="flex justify-between items-center">
            <h2 class="font-bold text-lg"># {channelName}</h2>
            <div class="flex items-center gap-2">
                <span class="text-sm text-gray-500">{userCount} users</span>
                <button hx-delete="/api/channels/{channelId}/leave"
                        hx-target="#chat-area"
                        hx-swap="outerHTML"
                        class="text-red-500 hover:text-red-700">
                    Leave
                </button>
            </div>
        </div>
    </div>

    <div id="message-list"
         class="messages-container flex-1 p-4 overflow-y-auto"
         sse-swap="newMessage"
         hx-swap="beforeend">
        <!-- Recent messages loaded here -->
        {#each recentMessages}
        <div class="message mb-2 p-2 bg-gray-50 rounded">
            <div class="flex items-center gap-2 mb-1">
                <span class="font-medium text-blue-600">{nickname}</span>
                <span class="text-xs text-gray-500">{timestamp}</span>
            </div>
            <div class="text-gray-800">{content}</div>
        </div>
        {/each}
    </div>

    <div class="message-input p-4 border-t">
        <form hx-post="/api/messages"
              hx-target="#message-list"
              hx-swap="beforeend"
              hx-on::after-request="this.reset()"
              class="flex gap-2">
            <input type="hidden" name="channelId" value="{channelId}">
            <input type="text"
                   name="content"
                   placeholder="Type a message..."
                   maxlength="500"
                   required
                   class="flex-1 rounded-md border-gray-300">
            <button type="submit"
                    class="bg-blue-500 text-white px-4 py-2 rounded-md hover:bg-blue-600">
                Send
            </button>
        </form>
    </div>
</div>
```

### 5. Error Handling

#### HTMX Error Responses
```html
<script>
document.body.addEventListener('htmx:responseError', function(e) {
    const response = JSON.parse(e.detail.xhr.response);

    // Show error notification
    const errorDiv = document.createElement('div');
    errorDiv.className = 'fixed top-4 right-4 bg-red-500 text-white p-4 rounded shadow-lg z-50';
    errorDiv.textContent = response.error || 'An error occurred';

    document.body.appendChild(errorDiv);

    // Auto-remove after 5 seconds
    setTimeout(() => errorDiv.remove(), 5000);

    // Handle specific error types
    if (response.code === 'RATE_LIMITED') {
        // Disable send button temporarily
        const sendButton = document.querySelector('button[type="submit"]');
        sendButton.disabled = true;
        sendButton.textContent = 'Rate limited...';

        setTimeout(() => {
            sendButton.disabled = false;
            sendButton.textContent = 'Send';
        }, (response.details?.retryAfter || 5) * 1000);
    }

    if (response.code === 'UNAUTHORIZED') {
        // Redirect to login
        window.location.reload();
    }
});
</script>
```

## JavaScript Integration

### 1. Vanilla JavaScript SSE Client

```javascript
class TaproomClient {
    constructor(options = {}) {
        this.baseUrl = options.baseUrl || '';
        this.currentChannel = null;
        this.eventSource = null;
        this.sessionId = null;

        this.onMessage = options.onMessage || (() => {});
        this.onUserJoined = options.onUserJoined || (() => {});
        this.onUserLeft = options.onUserLeft || (() => {});
        this.onError = options.onError || (() => {});
    }

    async createSession(nickname) {
        try {
            const response = await fetch(`${this.baseUrl}/api/auth/session`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({ nickname })
            });

            if (!response.ok) {
                throw new Error(`Authentication failed: ${response.status}`);
            }

            const session = await response.json();
            this.sessionId = session.sessionId;
            return session;
        } catch (error) {
            this.onError('AUTH_ERROR', error.message);
            throw error;
        }
    }

    async joinChannel(channelName) {
        try {
            const response = await fetch(`${this.baseUrl}/api/channels/join`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({ channelName })
            });

            if (!response.ok) {
                throw new Error(`Failed to join channel: ${response.status}`);
            }

            const result = await response.json();
            this.currentChannel = result.channel.id;

            // Close existing SSE connection
            if (this.eventSource) {
                this.eventSource.close();
            }

            // Start new SSE connection
            this.connectToChannel(this.currentChannel);

            return result;
        } catch (error) {
            this.onError('CHANNEL_ERROR', error.message);
            throw error;
        }
    }

    connectToChannel(channelId) {
        const sseUrl = `${this.baseUrl}/api/stream/channel/${channelId}`;
        this.eventSource = new EventSource(sseUrl, { withCredentials: true });

        this.eventSource.addEventListener('newMessage', (event) => {
            const data = JSON.parse(event.data);
            this.onMessage(data.params);
        });

        this.eventSource.addEventListener('userJoined', (event) => {
            const data = JSON.parse(event.data);
            this.onUserJoined(data.params);
        });

        this.eventSource.addEventListener('userLeft', (event) => {
            const data = JSON.parse(event.data);
            this.onUserLeft(data.params);
        });

        this.eventSource.addEventListener('heartbeat', (event) => {
            console.log('Heartbeat received');
        });

        this.eventSource.addEventListener('error', (event) => {
            console.error('SSE error:', event);
            this.onError('SSE_ERROR', 'Connection lost');
        });

        this.eventSource.onerror = (event) => {
            console.error('SSE connection error:', event);
            this.onError('SSE_ERROR', 'Failed to connect to real-time stream');
        };
    }

    async sendMessage(content) {
        if (!this.currentChannel) {
            throw new Error('No channel joined');
        }

        try {
            const response = await fetch(`${this.baseUrl}/api/messages`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({
                    channelId: this.currentChannel,
                    content: content
                })
            });

            if (!response.ok) {
                const error = await response.json();
                throw new Error(error.error || `Failed to send message: ${response.status}`);
            }

            return await response.json();
        } catch (error) {
            this.onError('SEND_ERROR', error.message);
            throw error;
        }
    }

    async getChannels() {
        try {
            const response = await fetch(`${this.baseUrl}/api/channels`, {
                credentials: 'include'
            });

            if (!response.ok) {
                throw new Error(`Failed to get channels: ${response.status}`);
            }

            return await response.json();
        } catch (error) {
            this.onError('CHANNELS_ERROR', error.message);
            throw error;
        }
    }

    async getMessageHistory(channelId, cursor = null, limit = 50) {
        try {
            const params = new URLSearchParams({ limit: limit.toString() });
            if (cursor) params.append('cursor', cursor);

            const response = await fetch(
                `${this.baseUrl}/api/messages/${channelId}?${params}`,
                { credentials: 'include' }
            );

            if (!response.ok) {
                throw new Error(`Failed to get message history: ${response.status}`);
            }

            return await response.json();
        } catch (error) {
            this.onError('HISTORY_ERROR', error.message);
            throw error;
        }
    }

    disconnect() {
        if (this.eventSource) {
            this.eventSource.close();
            this.eventSource = null;
        }
    }
}

// Usage example
const client = new TaproomClient({
    baseUrl: 'http://localhost:5000',
    onMessage: (message) => {
        console.log('New message:', message);
        // Update UI with new message
    },
    onUserJoined: (user) => {
        console.log('User joined:', user);
        // Update user list
    },
    onUserLeft: (user) => {
        console.log('User left:', user);
        // Update user list
    },
    onError: (type, message) => {
        console.error(`Error (${type}):`, message);
        // Show error notification
    }
});

// Initialize chat
async function initializeChat() {
    try {
        await client.createSession('MyNickname');
        await client.joinChannel('general');

        // Send a message
        await client.sendMessage('Hello, everyone!');

        // Get message history
        const history = await client.getMessageHistory('general');
        console.log('Message history:', history);

    } catch (error) {
        console.error('Failed to initialize chat:', error);
    }
}
```

### 2. React Integration

```jsx
import React, { useState, useEffect, useRef } from 'react';

const TaproomChat = () => {
    const [messages, setMessages] = useState([]);
    const [channels, setChannels] = useState([]);
    const [currentChannel, setCurrentChannel] = useState(null);
    const [nickname, setNickname] = useState('');
    const [sessionId, setSessionId] = useState(null);
    const [messageText, setMessageText] = useState('');
    const [error, setError] = useState(null);

    const eventSourceRef = useRef(null);
    const messagesEndRef = useRef(null);

    // Auto-scroll to bottom
    useEffect(() => {
        messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
    }, [messages]);

    // Create session
    const createSession = async (nickname) => {
        try {
            const response = await fetch('/api/auth/session', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({ nickname })
            });

            if (!response.ok) throw new Error('Authentication failed');

            const session = await response.json();
            setSessionId(session.sessionId);
            setNickname(session.nickname);

            // Load channels
            loadChannels();
        } catch (err) {
            setError(err.message);
        }
    };

    // Load channels
    const loadChannels = async () => {
        try {
            const response = await fetch('/api/channels', {
                credentials: 'include'
            });

            if (!response.ok) throw new Error('Failed to load channels');

            const data = await response.json();
            setChannels(data.channels);
        } catch (err) {
            setError(err.message);
        }
    };

    // Join channel
    const joinChannel = async (channelName) => {
        try {
            const response = await fetch('/api/channels/join', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({ channelName })
            });

            if (!response.ok) throw new Error('Failed to join channel');

            const result = await response.json();
            setCurrentChannel(result.channel);
            setMessages(result.recentMessages || []);

            // Close existing SSE connection
            if (eventSourceRef.current) {
                eventSourceRef.current.close();
            }

            // Start new SSE connection
            const eventSource = new EventSource(
                `/api/stream/channel/${result.channel.id}`,
                { withCredentials: true }
            );

            eventSource.addEventListener('newMessage', (event) => {
                const data = JSON.parse(event.data);
                setMessages(prev => [...prev, data.params]);
            });

            eventSource.addEventListener('userJoined', (event) => {
                const data = JSON.parse(event.data);
                // Add system message
                setMessages(prev => [...prev, {
                    id: `system-${Date.now()}`,
                    type: 'System',
                    content: `${data.params.nickname} joined the channel`,
                    timestamp: data.params.timestamp
                }]);
            });

            eventSource.addEventListener('userLeft', (event) => {
                const data = JSON.parse(event.data);
                // Add system message
                setMessages(prev => [...prev, {
                    id: `system-${Date.now()}`,
                    type: 'System',
                    content: `${data.params.nickname} left the channel`,
                    timestamp: data.params.timestamp
                }]);
            });

            eventSource.onerror = () => {
                setError('Connection lost');
            };

            eventSourceRef.current = eventSource;

        } catch (err) {
            setError(err.message);
        }
    };

    // Send message
    const sendMessage = async (e) => {
        e.preventDefault();

        if (!messageText.trim() || !currentChannel) return;

        try {
            const response = await fetch('/api/messages', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                credentials: 'include',
                body: JSON.stringify({
                    channelId: currentChannel.id,
                    content: messageText.trim()
                })
            });

            if (!response.ok) {
                const errorData = await response.json();
                throw new Error(errorData.error || 'Failed to send message');
            }

            setMessageText('');
        } catch (err) {
            setError(err.message);
        }
    };

    // Cleanup on unmount
    useEffect(() => {
        return () => {
            if (eventSourceRef.current) {
                eventSourceRef.current.close();
            }
        };
    }, []);

    // Login form
    if (!sessionId) {
        return (
            <div className="max-w-md mx-auto mt-8 p-6 bg-white rounded-lg shadow-md">
                <h2 className="text-2xl font-bold mb-4">Join Chat</h2>
                {error && (
                    <div className="mb-4 p-3 bg-red-100 border border-red-400 text-red-700 rounded">
                        {error}
                    </div>
                )}
                <form onSubmit={(e) => {
                    e.preventDefault();
                    createSession(nickname);
                }}>
                    <input
                        type="text"
                        value={nickname}
                        onChange={(e) => setNickname(e.target.value)}
                        placeholder="Enter your nickname"
                        className="w-full p-2 border rounded mb-4"
                        required
                    />
                    <button
                        type="submit"
                        className="w-full bg-blue-500 text-white p-2 rounded hover:bg-blue-600"
                    >
                        Join Chat
                    </button>
                </form>
            </div>
        );
    }

    // Chat interface
    return (
        <div className="flex h-screen bg-gray-100">
            {/* Channel sidebar */}
            <div className="w-1/4 bg-white border-r p-4">
                <h3 className="font-bold mb-4">Channels</h3>
                <div className="space-y-2">
                    {channels.map(channel => (
                        <div
                            key={channel.id}
                            onClick={() => joinChannel(channel.name)}
                            className={`p-2 rounded cursor-pointer hover:bg-gray-100 ${
                                currentChannel?.id === channel.id ? 'bg-blue-100' : ''
                            }`}
                        >
                            <div className="flex justify-between">
                                <span># {channel.name}</span>
                                <span className="text-xs bg-gray-200 px-2 py-1 rounded">
                                    {channel.userCount}
                                </span>
                            </div>
                        </div>
                    ))}
                </div>
            </div>

            {/* Chat area */}
            <div className="flex-1 flex flex-col">
                {/* Header */}
                {currentChannel && (
                    <div className="bg-white border-b p-4">
                        <h2 className="font-bold"># {currentChannel.name}</h2>
                    </div>
                )}

                {/* Messages */}
                <div className="flex-1 overflow-y-auto p-4 space-y-2">
                    {messages.map(message => (
                        <div key={message.id} className="bg-white p-3 rounded shadow-sm">
                            {message.type === 'System' ? (
                                <div className="text-gray-500 text-sm italic">
                                    {message.content}
                                </div>
                            ) : (
                                <>
                                    <div className="flex items-center gap-2 mb-1">
                                        <span className="font-medium text-blue-600">
                                            {message.nickname}
                                        </span>
                                        <span className="text-xs text-gray-500">
                                            {new Date(message.timestamp).toLocaleTimeString()}
                                        </span>
                                    </div>
                                    <div>{message.content}</div>
                                </>
                            )}
                        </div>
                    ))}
                    <div ref={messagesEndRef} />
                </div>

                {/* Message input */}
                {currentChannel && (
                    <div className="bg-white border-t p-4">
                        {error && (
                            <div className="mb-2 p-2 bg-red-100 border border-red-400 text-red-700 rounded text-sm">
                                {error}
                            </div>
                        )}
                        <form onSubmit={sendMessage} className="flex gap-2">
                            <input
                                type="text"
                                value={messageText}
                                onChange={(e) => setMessageText(e.target.value)}
                                placeholder="Type a message..."
                                className="flex-1 p-2 border rounded"
                                maxLength={500}
                                required
                            />
                            <button
                                type="submit"
                                className="bg-blue-500 text-white px-4 py-2 rounded hover:bg-blue-600"
                            >
                                Send
                            </button>
                        </form>
                    </div>
                )}
            </div>
        </div>
    );
};

export default TaproomChat;
```

## Testing Integration

### 1. Manual Testing Scenarios

#### Basic Message Flow Test
```bash
#!/bin/bash
# test-basic-flow.sh

BASE_URL="http://localhost:5000"
COOKIE_JAR="test-cookies.txt"

echo "Testing basic message flow..."

# 1. Create session
echo "1. Creating session..."
curl -s -X POST "$BASE_URL/api/auth/session" \
  -H "Content-Type: application/json" \
  -d '{"nickname": "testuser"}' \
  -c "$COOKIE_JAR" \
  | jq '.sessionId'

# 2. Join channel
echo "2. Joining channel..."
curl -s -X POST "$BASE_URL/api/channels/join" \
  -H "Content-Type: application/json" \
  -d '{"channelName": "test"}' \
  -b "$COOKIE_JAR" \
  | jq '.channel.name'

# 3. Send message
echo "3. Sending message..."
curl -s -X POST "$BASE_URL/api/messages" \
  -H "Content-Type: application/json" \
  -d '{"channelId": "test", "content": "Hello from script!"}' \
  -b "$COOKIE_JAR" \
  | jq '.id'

# 4. Get message history
echo "4. Getting message history..."
curl -s "$BASE_URL/api/messages/test" \
  -b "$COOKIE_JAR" \
  | jq '.messages | length'

echo "Basic flow test completed!"

# Cleanup
rm -f "$COOKIE_JAR"
```

#### Real-time Connection Test
```bash
#!/bin/bash
# test-realtime.sh

BASE_URL="http://localhost:5000"
COOKIE_JAR="test-cookies.txt"

# Create session first
curl -s -X POST "$BASE_URL/api/auth/session" \
  -H "Content-Type: application/json" \
  -d '{"nickname": "testuser"}' \
  -c "$COOKIE_JAR" > /dev/null

# Join channel
curl -s -X POST "$BASE_URL/api/channels/join" \
  -H "Content-Type: application/json" \
  -d '{"channelName": "test"}' \
  -b "$COOKIE_JAR" > /dev/null

echo "Starting SSE connection test..."
echo "Open another terminal and run:"
echo "curl -X POST $BASE_URL/api/messages -H 'Content-Type: application/json' -d '{\"channelId\": \"test\", \"content\": \"Test message\"}' -b $COOKIE_JAR"

# Start SSE connection
curl -N "$BASE_URL/api/stream/channel/test" \
  -H "Accept: text/event-stream" \
  -b "$COOKIE_JAR"

# Cleanup
rm -f "$COOKIE_JAR"
```

### 2. Automated Integration Testing

#### Playwright End-to-End Test
```javascript
// tests/e2e/chat.spec.js
const { test, expect } = require('@playwright/test');

test.describe('Taproom Chat Integration', () => {
    test.beforeEach(async ({ page }) => {
        await page.goto('http://localhost:3000');
    });

    test('should complete full chat flow', async ({ page }) => {
        // 1. Create session
        await page.fill('[name="nickname"]', 'TestUser');
        await page.click('button[type="submit"]');

        // 2. Wait for chat interface to load
        await expect(page.locator('#chat-interface')).toBeVisible();

        // 3. Verify channels list loads
        await expect(page.locator('#channel-list')).toContainText('general');

        // 4. Join a channel
        await page.click('[data-channel="general"]');
        await expect(page.locator('#message-list')).toBeVisible();

        // 5. Send a message
        await page.fill('[name="content"]', 'Hello from Playwright!');
        await page.click('button[type="submit"]');

        // 6. Verify message appears
        await expect(page.locator('#message-list')).toContainText('Hello from Playwright!');

        // 7. Test real-time updates (simulate another user)
        await page.evaluate(async () => {
            // Simulate receiving a message via SSE
            const messageEvent = new MessageEvent('message', {
                data: JSON.stringify({
                    jsonrpc: '2.0',
                    method: 'newMessage',
                    params: {
                        id: '12345-0',
                        channelId: 'general',
                        userId: 'other-user',
                        nickname: 'OtherUser',
                        content: 'Hello from other user!',
                        type: 'User',
                        timestamp: new Date().toISOString()
                    }
                })
            });

            // Trigger the event on the SSE connection
            const eventSource = window.sseConnections?.general;
            if (eventSource) {
                eventSource.dispatchEvent(messageEvent);
            }
        });

        // 8. Verify other user's message appears
        await expect(page.locator('#message-list')).toContainText('Hello from other user!');
    });

    test('should handle rate limiting gracefully', async ({ page }) => {
        // Setup session and join channel
        await page.fill('[name="nickname"]', 'SpamUser');
        await page.click('button[type="submit"]');
        await page.click('[data-channel="general"]');

        // Send messages rapidly to trigger rate limit
        for (let i = 0; i < 7; i++) {
            await page.fill('[name="content"]', `Spam message ${i + 1}`);
            await page.click('button[type="submit"]');
            await page.waitForTimeout(100);
        }

        // Verify rate limit error appears
        await expect(page.locator('.error-notification')).toContainText('Rate limit exceeded');

        // Verify send button is disabled
        await expect(page.locator('button[type="submit"]')).toBeDisabled();
    });

    test('should handle connection errors', async ({ page }) => {
        // Setup session and join channel
        await page.fill('[name="nickname"]', 'TestUser');
        await page.click('button[type="submit"]');
        await page.click('[data-channel="general"]');

        // Simulate network disconnection
        await page.route('**/api/stream/**', route => route.abort());

        // Verify error handling
        await expect(page.locator('.connection-status')).toHaveClass(/.*error.*/);
    });
});
```

#### Jest Integration Test
```javascript
// tests/integration/api.test.js
const axios = require('axios');

const BASE_URL = process.env.TEST_BASE_URL || 'http://localhost:5000';
const client = axios.create({
    baseURL: BASE_URL,
    withCredentials: true,
    timeout: 10000
});

describe('Taproom API Integration', () => {
    let sessionCookie;

    beforeAll(async () => {
        // Create test session
        const response = await client.post('/api/auth/session', {
            nickname: 'IntegrationTestUser'
        });

        expect(response.status).toBe(200);
        sessionCookie = response.headers['set-cookie'];

        // Set cookie for subsequent requests
        client.defaults.headers.Cookie = sessionCookie;
    });

    describe('Channel Operations', () => {
        test('should join and create channels', async () => {
            const response = await client.post('/api/channels/join', {
                channelName: 'integration-test'
            });

            expect(response.status).toBe(201);
            expect(response.data.channel.name).toBe('integration-test');
            expect(response.data.userCount).toBe(1);
        });

        test('should list available channels', async () => {
            const response = await client.get('/api/channels');

            expect(response.status).toBe(200);
            expect(Array.isArray(response.data.channels)).toBe(true);
            expect(response.data.channels.some(c => c.name === 'integration-test')).toBe(true);
        });
    });

    describe('Message Operations', () => {
        beforeEach(async () => {
            // Ensure we're in a channel
            await client.post('/api/channels/join', {
                channelName: 'integration-test'
            });
        });

        test('should send and retrieve messages', async () => {
            // Send message
            const sendResponse = await client.post('/api/messages', {
                channelId: 'integration-test',
                content: 'Integration test message'
            });

            expect(sendResponse.status).toBe(201);
            expect(sendResponse.data.content).toBe('Integration test message');

            // Retrieve messages
            const getResponse = await client.get('/api/messages/integration-test');

            expect(getResponse.status).toBe(200);
            expect(getResponse.data.messages).toContain(
                expect.objectContaining({
                    content: 'Integration test message'
                })
            );
        });

        test('should handle rate limiting', async () => {
            // Send messages rapidly
            const promises = [];
            for (let i = 0; i < 7; i++) {
                promises.push(client.post('/api/messages', {
                    channelId: 'integration-test',
                    content: `Rate limit test ${i}`
                }));
            }

            const results = await Promise.allSettled(promises);

            // First 5 should succeed, next 2 should fail with rate limit
            const successes = results.filter(r => r.status === 'fulfilled').length;
            const failures = results.filter(r => r.status === 'rejected').length;

            expect(successes).toBe(5);
            expect(failures).toBe(2);
        });
    });

    describe('Real-time Streaming', () => {
        test('should establish SSE connection', async () => {
            const EventSource = require('eventsource');

            const eventSource = new EventSource(
                `${BASE_URL}/api/stream/channel/integration-test`,
                { headers: { Cookie: sessionCookie } }
            );

            return new Promise((resolve, reject) => {
                const timeout = setTimeout(() => {
                    eventSource.close();
                    reject(new Error('SSE connection timeout'));
                }, 5000);

                eventSource.onopen = () => {
                    clearTimeout(timeout);
                    eventSource.close();
                    resolve();
                };

                eventSource.onerror = (error) => {
                    clearTimeout(timeout);
                    eventSource.close();
                    reject(error);
                };
            });
        });
    });
});
```

These integration guides provide comprehensive examples for building web applications with Taproom's real-time chat API using various technologies and testing approaches.