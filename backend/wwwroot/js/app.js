// Taproom Chat Application - Alpine.js Client State Management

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
        hasMoreHistory: true,
        isLoadingHistory: false,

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
        showLoginPrompt: false,

        // Initialization
        async init() {
            console.log('Taproom Chat initializing...');

            // Check if user has a valid session
            if (!this.nickname || !this.sessionId) {
                console.log('No valid session found');
                this.showNotificationMessage(
                    '로그인이 필요합니다. Setup 페이지에서 닉네임을 설정해주세요.',
                    'warning'
                );
                // Show a login button instead of forced redirect
                this.showLoginPrompt = true;
                return;
            }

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
                const messageData = JSON.parse(event.data);
                this.handleNewMessage(messageData);
                this.lastEventId = event.lastEventId || messageData.id;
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

                // Only consider authentication error after multiple failed attempts
                // Don't immediately assume it's an auth error on first connection attempt
                if (this.reconnectAttempts > 2 && this.eventSource.readyState === EventSource.CLOSED) {
                    console.log('Multiple SSE connection failures, checking authentication');
                    this.handleUnauthorized();
                    return;
                }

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
            if (!this.canSendMessage) return;

            this.sendingMessage = true;

            // Process shortcuts before sending
            const processedContent = this.processShortcuts(this.messageInput.trim());
            const messageText = processedContent;
            this.messageInput = '';


            // log contents and channel
            console.log('Sending message to channel', this.currentChannel, ':', messageText);

            try {
                const response = await fetch('/api/messages', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'X-Session-Id': this.sessionId
                    },
                    body: JSON.stringify({
                        ChannelId: this.currentChannel,
                        Content: messageText
                    })
                });

                if (!response.ok) {
                    if (response.status === 401) {
                        this.handleUnauthorized();
                        return;
                    }
                    const error = await response.json();
                    console.error('Error response from sendMessage:', error);
                    throw new Error(error.message || '메시지 전송에 실패했습니다.');
                }

                // Clear input and reset textarea height
                this.clearInput();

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
                // body is ChannelName Must be required
                body: JSON.stringify({ channelName: channelId })
            });

            if (!response.ok) {
                if (response.status === 401) {
                    this.handleUnauthorized();
                    return;
                } else if (response.status === 400) {
                    // Bad request - likely invalid session or missing data
                    console.log('Bad request for channel join, redirecting to Setup');
                    this.handleUnauthorized(); // Same handling as 401
                    return;
                }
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

        // Handle authentication errors gracefully
        handleUnauthorized() {
            console.log('Session expired or invalid, showing reconnection options...');

            // Mark as disconnected but don't redirect immediately
            this.isConnected = false;
            this.isConnecting = false;

            // Close SSE connection
            if (this.eventSource) {
                this.eventSource.close();
            }

            // Show user-friendly error message with options
            this.showNotificationMessage(
                '연결이 끊어졌습니다. 새로고침하거나 다시 로그인해주세요.',
                'error'
            );

            // Optional: Start background reconnection attempts after a delay
            setTimeout(() => {
                if (!this.isConnected) {
                    this.attemptBackgroundReconnection();
                }
            }, 30000); // 30초 후 백그라운드 재연결 시도
        },

        // Background reconnection without forcing user action
        async attemptBackgroundReconnection() {
            console.log('Attempting background reconnection...');

            // Try to validate current session first
            try {
                const response = await fetch('/api/channels/join', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'X-Session-Id': this.sessionId
                    },
                    body: JSON.stringify({ channelId: this.currentChannel })
                });

                if (response.ok) {
                    // Session is still valid, try reconnecting
                    this.connectSSE();
                    this.showNotificationMessage('연결이 복구되었습니다!', 'success');
                }
            } catch (error) {
                console.log('Background reconnection failed, session may be invalid');
                // Don't spam the user, just log the failure
            }
        },

        // Computed Properties
        get canSendMessage() {
            return this.messageInput &&
                   this.messageInput.trim().length > 0 &&
                   this.messageInput.length <= 500 &&
                   this.isConnected &&
                   !this.sendingMessage;
        },

        // Message Input Methods
        handleInput() {
            // Auto-resize textarea
            this.$nextTick(() => {
                const textarea = document.querySelector('textarea[name="messageInput"]');
                if (textarea) {
                    textarea.style.height = 'auto';
                    textarea.style.height = Math.min(textarea.scrollHeight, 200) + 'px';
                }
            });

            // Show typing indicator (future feature)
            this.showTyping();
        },

        clearInput() {
            this.messageInput = '';
            this.$nextTick(() => {
                const textarea = document.querySelector('textarea[name="messageInput"]');
                if (textarea) {
                    textarea.style.height = 'auto';
                    textarea.focus();
                }
            });
        },

        processShortcuts(content) {
            const shortcuts = {
                '/shrug': '¯\\_(ツ)_/¯',
                '/tableflip': '(╯°□°）╯︵ ┻━┻',
                '/unflip': '┬─┬ ノ( ゜-゜ノ)'
            };

            let processed = content;
            Object.entries(shortcuts).forEach(([shortcut, replacement]) => {
                processed = processed.replace(new RegExp(shortcut, 'g'), replacement);
            });

            return processed;
        },

        insertShortcut(shortcut) {
            const shortcuts = {
                '/shrug': '¯\\_(ツ)_/¯',
                '/tableflip': '(╯°□°）╯︵ ┻━┻',
                '/unflip': '┬─┬ ノ( ゜-゜ノ)'
            };

            this.messageInput = shortcuts[shortcut] || shortcut;
            this.$nextTick(() => {
                const textarea = document.querySelector('textarea[name="messageInput"]');
                if (textarea) {
                    textarea.focus();
                    this.handleInput();
                }
            });
        },

        showTyping() {
            // Future feature: show typing indicators to other users
        },

        focusInput() {
            this.$nextTick(() => {
                const textarea = document.querySelector('textarea[name="messageInput"]');
                if (textarea) {
                    textarea.focus();
                }
            });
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