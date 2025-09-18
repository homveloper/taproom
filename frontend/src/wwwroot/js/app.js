// Taproom Chat Application - Alpine.js Client State Management
import Alpine from 'alpinejs'

// Chat Application State
document.addEventListener('alpine:init', () => {
    Alpine.data('chatApp', () => ({
        // Core UI State
        sidebarOpen: false,
        currentChannel: 'general',
        nickname: localStorage.getItem('taproom-nickname') || '',
        sessionId: localStorage.getItem('taproom-session-id') || '',
        isConnected: false,
        isConnecting: false,

        // Message State
        messages: [],
        messageInput: '',
        isTyping: false,
        sendingMessage: false,
        lastEventId: null,

        // Channel State
        channels: [
            { id: 'general', name: 'general', active: true, unreadCount: 0 },
            { id: 'random', name: 'random', active: false, unreadCount: 0 }
        ],

        // SSE Connection State
        eventSource: null,
        reconnectAttempts: 0,
        maxReconnectAttempts: 5,
        reconnectDelay: 1000,

        // UI Helpers
        notificationMessage: '',
        notificationType: 'info', // info, success, warning, error
        showNotification: false,

        // Initialization
        async init() {
            console.log('Taproom Chat initializing...');

            // Set up nickname from storage
            if (this.nickname && this.sessionId) {
                await this.connectToChat();
            }

            // Set up keyboard shortcuts
            this.setupKeyboardShortcuts();

            // Set up visibility change handler
            document.addEventListener('visibilitychange', () => {
                if (!document.hidden && this.sessionId && !this.isConnected) {
                    this.connectToChat();
                }
            });
        },

        // Authentication Methods
        async setNickname(nickname) {
            if (!nickname || nickname.trim().length < 2) {
                this.showNotificationMessage('닉네임은 2글자 이상이어야 합니다.', 'error');
                return false;
            }

            if (nickname.trim().length > 20) {
                this.showNotificationMessage('닉네임은 20글자 이하여야 합니다.', 'error');
                return false;
            }

            try {
                const response = await fetch('/api/auth/session', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                    },
                    body: JSON.stringify({ nickname: nickname.trim() })
                });

                if (response.ok) {
                    const data = await response.json();
                    this.nickname = data.nickname;
                    this.sessionId = data.sessionId;

                    // Store in localStorage
                    localStorage.setItem('taproom-nickname', this.nickname);
                    localStorage.setItem('taproom-session-id', this.sessionId);

                    await this.connectToChat();
                    return true;
                } else {
                    const error = await response.json();
                    this.showNotificationMessage(error.message || '닉네임 설정에 실패했습니다.', 'error');
                    return false;
                }
            } catch (error) {
                console.error('Error setting nickname:', error);
                this.showNotificationMessage('네트워크 오류가 발생했습니다.', 'error');
                return false;
            }
        },

        // Connection Methods
        async connectToChat() {
            if (this.isConnecting || this.isConnected) return;

            this.isConnecting = true;

            try {
                // Join the current channel
                await this.joinChannel(this.currentChannel);

                // Start SSE connection
                await this.connectSSE();

                this.isConnected = true;
                this.reconnectAttempts = 0;
                this.showNotificationMessage('채팅에 연결되었습니다.', 'success');
            } catch (error) {
                console.error('Error connecting to chat:', error);
                this.showNotificationMessage('채팅 연결에 실패했습니다.', 'error');
            }

            this.isConnecting = false;
        },

        async connectSSE() {
            if (this.eventSource) {
                this.eventSource.close();
            }

            const url = `/api/stream/channel/${this.currentChannel}?sessionId=${this.sessionId}${this.lastEventId ? `&lastEventId=${this.lastEventId}` : ''}`;

            this.eventSource = new EventSource(url);

            this.eventSource.onopen = () => {
                console.log('SSE connection opened');
                this.isConnected = true;
                this.reconnectAttempts = 0;
            };

            this.eventSource.onmessage = (event) => {
                this.handleSSEMessage(event);
            };

            this.eventSource.addEventListener('newMessage', (event) => {
                this.handleNewMessage(JSON.parse(event.data));
                this.lastEventId = event.lastEventId;
            });

            this.eventSource.addEventListener('userJoined', (event) => {
                this.handleUserJoined(JSON.parse(event.data));
            });

            this.eventSource.addEventListener('userLeft', (event) => {
                this.handleUserLeft(JSON.parse(event.data));
            });

            this.eventSource.addEventListener('heartbeat', (event) => {
                // Keep connection alive
            });

            this.eventSource.addEventListener('error', (event) => {
                this.handleConnectionError(JSON.parse(event.data));
            });

            this.eventSource.onerror = (error) => {
                console.error('SSE error:', error);
                this.isConnected = false;
                this.attemptReconnect();
            };
        },

        async attemptReconnect() {
            if (this.reconnectAttempts >= this.maxReconnectAttempts) {
                this.showNotificationMessage('연결에 계속 실패합니다. 페이지를 새로고침해주세요.', 'error');
                return;
            }

            this.reconnectAttempts++;
            const delay = this.reconnectDelay * Math.pow(2, this.reconnectAttempts - 1);

            setTimeout(() => {
                if (!this.isConnected && this.sessionId) {
                    console.log(`Reconnection attempt ${this.reconnectAttempts}/${this.maxReconnectAttempts}`);
                    this.connectSSE();
                }
            }, delay);
        },

        // Message Methods
        async sendMessage() {
            if (!this.messageInput.trim() || this.sendingMessage) return;

            if (this.messageInput.length > 500) {
                this.showNotificationMessage('메시지는 500자 이하여야 합니다.', 'error');
                return;
            }

            this.sendingMessage = true;
            const messageText = this.messageInput.trim();
            this.messageInput = '';

            try {
                const response = await fetch('/api/messages', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'X-Session-Id': this.sessionId
                    },
                    body: JSON.stringify({
                        channelId: this.currentChannel,
                        content: messageText
                    })
                });

                if (!response.ok) {
                    const error = await response.json();
                    throw new Error(error.message || '메시지 전송에 실패했습니다.');
                }

                // Message will be received via SSE
            } catch (error) {
                console.error('Error sending message:', error);
                this.messageInput = messageText; // Restore message
                this.showNotificationMessage(error.message, 'error');
            }

            this.sendingMessage = false;
        },

        // Channel Methods
        async switchChannel(channelId) {
            if (channelId === this.currentChannel) return;

            try {
                // Leave current channel
                await fetch(`/api/channels/${this.currentChannel}/leave`, {
                    method: 'DELETE',
                    headers: {
                        'X-Session-Id': this.sessionId
                    }
                });

                // Join new channel
                await this.joinChannel(channelId);

                // Update UI state
                this.currentChannel = channelId;
                this.updateChannelActiveState();
                this.messages = []; // Clear messages
                this.lastEventId = null;

                // Reconnect SSE to new channel
                await this.connectSSE();

            } catch (error) {
                console.error('Error switching channel:', error);
                this.showNotificationMessage('채널 전환에 실패했습니다.', 'error');
            }
        },

        async joinChannel(channelId) {
            const response = await fetch('/api/channels/join', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Session-Id': this.sessionId
                },
                body: JSON.stringify({ channelId })
            });

            if (!response.ok) {
                const error = await response.json();
                throw new Error(error.message || '채널 참여에 실패했습니다.');
            }
        },

        updateChannelActiveState() {
            this.channels = this.channels.map(channel => ({
                ...channel,
                active: channel.id === this.currentChannel
            }));
        },

        // Event Handlers
        handleSSEMessage(event) {
            try {
                const data = JSON.parse(event.data);
                if (data.jsonrpc === '2.0') {
                    switch (data.method) {
                        case 'newMessage':
                            this.handleNewMessage(data.params);
                            break;
                        case 'userJoined':
                            this.handleUserJoined(data.params);
                            break;
                        case 'userLeft':
                            this.handleUserLeft(data.params);
                            break;
                        case 'error':
                            this.handleConnectionError(data.params);
                            break;
                    }
                }
            } catch (error) {
                console.error('Error parsing SSE message:', error);
            }
        },

        handleNewMessage(messageData) {
            this.messages.push({
                id: messageData.id,
                content: messageData.content,
                nickname: messageData.nickname,
                timestamp: new Date(messageData.timestamp),
                type: messageData.type || 'user'
            });

            // Auto-scroll to bottom
            this.$nextTick(() => {
                this.scrollToBottom();
            });
        },

        handleUserJoined(userData) {
            this.messages.push({
                id: `system-${Date.now()}`,
                content: `${userData.nickname}님이 입장했습니다.`,
                nickname: 'System',
                timestamp: new Date(),
                type: 'system'
            });
        },

        handleUserLeft(userData) {
            this.messages.push({
                id: `system-${Date.now()}`,
                content: `${userData.nickname}님이 퇴장했습니다.`,
                nickname: 'System',
                timestamp: new Date(),
                type: 'system'
            });
        },

        handleConnectionError(errorData) {
            this.showNotificationMessage(errorData.message || '연결 오류가 발생했습니다.', 'error');
        },

        // UI Helpers
        scrollToBottom() {
            const messagesContainer = document.getElementById('messages-container');
            if (messagesContainer) {
                messagesContainer.scrollTop = messagesContainer.scrollHeight;
            }
        },

        formatTime(timestamp) {
            if (!(timestamp instanceof Date)) {
                timestamp = new Date(timestamp);
            }
            return timestamp.toLocaleTimeString('ko-KR', {
                hour: '2-digit',
                minute: '2-digit'
            });
        },

        formatRelativeTime(timestamp) {
            if (!(timestamp instanceof Date)) {
                timestamp = new Date(timestamp);
            }
            const now = new Date();
            const diff = now - timestamp;
            const minutes = Math.floor(diff / 60000);
            const hours = Math.floor(minutes / 60);
            const days = Math.floor(hours / 24);

            if (minutes < 1) return '방금';
            if (minutes < 60) return `${minutes}분 전`;
            if (hours < 24) return `${hours}시간 전`;
            return `${days}일 전`;
        },

        generateAvatar(nickname) {
            // Simple avatar generation based on nickname
            const colors = [
                'from-red-500 to-pink-500',
                'from-blue-500 to-indigo-500',
                'from-green-500 to-teal-500',
                'from-yellow-500 to-orange-500',
                'from-purple-500 to-pink-500',
                'from-indigo-500 to-blue-500'
            ];
            const hash = nickname.split('').reduce((acc, char) => acc + char.charCodeAt(0), 0);
            return colors[hash % colors.length];
        },

        showNotificationMessage(message, type = 'info') {
            this.notificationMessage = message;
            this.notificationType = type;
            this.showNotification = true;

            setTimeout(() => {
                this.showNotification = false;
            }, 5000);
        },

        setupKeyboardShortcuts() {
            document.addEventListener('keydown', (e) => {
                // Ctrl/Cmd + Enter to send message
                if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
                    this.sendMessage();
                }

                // Escape to close sidebar on mobile
                if (e.key === 'Escape' && this.sidebarOpen) {
                    this.sidebarOpen = false;
                }
            });
        },

        // Cleanup
        destroy() {
            if (this.eventSource) {
                this.eventSource.close();
            }
        }
    }));
});

// Initialize Alpine
window.Alpine = Alpine;
Alpine.start();

// Export for use in modules
export default Alpine;