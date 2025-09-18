# Research: Taproom Implementation Technologies

**Feature**: Taproom - 실시간 채널 기반 채팅 서비스
**Date**: 2025-09-17
**Phase**: 0 - Technology Research and Validation

## Technology Decisions

### 1. Real-time Communication: Server-Sent Events (SSE)

**Decision**: Use SSE for server-to-client real-time messaging
**Rationale**:
- Simpler than WebSockets for one-way communication (server to client)
- Built-in browser reconnection handling
- HTTP-compatible (works through proxies/firewalls)
- Native HTMX integration with `hx-sse` attribute
- Lower overhead than WebSocket for this use case

**Alternatives considered**:
- WebSockets: More complex, bidirectional communication not needed
- Polling: Higher latency and server load
- SignalR: Additional abstraction layer not needed for MVP

### 2. Data Storage: Redis Streams

**Decision**: Redis Streams as primary message storage
**Rationale**:
- Purpose-built for message streaming use cases
- Automatic message ordering with timestamps
- Consumer groups for scaling (future)
- Built-in persistence and durability options
- XADD, XREAD, XREVRANGE commands map directly to our needs

**Alternatives considered**:
- PostgreSQL: Good for ACID but requires more complex streaming setup
- MongoDB: Good for document storage but lacks stream primitives
- In-memory only: Would lose message history on restart

### 3. Frontend Architecture: HTMX + Alpine.js

**Decision**: HTMX for dynamic interactions, Alpine.js for local state
**Rationale**:
- HTMX reduces JavaScript complexity while enabling modern UX
- Server-side rendering maintains SEO and reduces client complexity
- Alpine.js provides minimal reactive state for UI interactions
- Better aligned with .NET MVC/Razor paradigms

**Alternatives considered**:
- Full SPA (React/Vue): Over-engineered for MVP, requires separate API
- Vanilla JavaScript: Would require more custom code for common patterns
- Blazor: Adds complexity and payload size for web deployment

### 4. CSS Framework: Tailwind CSS

**Decision**: Tailwind CSS for styling
**Rationale**:
- Utility-first approach enables rapid prototyping
- No custom CSS compilation needed
- Consistent design tokens
- Good integration with Razor views

**Alternatives considered**:
- Bootstrap: Component-based approach less flexible
- Custom CSS: More development time for MVP
- CSS-in-JS: Not applicable for server-side rendering

### 5. Authentication Strategy: Session-based

**Decision**: Simple session-based authentication with cookies
**Rationale**:
- No complex user account system required for MVP
- ASP.NET Core built-in session management
- Automatic nickname persistence across browser sessions
- Easy to upgrade to JWT/OAuth later

**Alternatives considered**:
- JWT tokens: Over-engineered for simple nickname-only auth
- No persistence: Poor UX for returning users
- OAuth: Adds external dependencies and complexity

### 6. Rate Limiting Implementation

**Decision**: Redis-based Token Bucket algorithm
**Rationale**:
- Distributed rate limiting across multiple server instances
- Token bucket allows burst traffic while maintaining limits
- Redis atomic operations ensure consistency

**Alternatives considered**:
- In-memory rate limiting: Doesn't work across multiple servers
- Database-based: Higher latency for frequent operations
- Third-party service: Additional dependency for MVP

## Integration Patterns

### 1. Message Flow Architecture

**Pattern**: Producer-Consumer with Redis Streams
```
Message Send → API Controller → Message Service → Redis XADD
Message Receive ← SSE Controller ← Subscription Service ← Redis XREAD
```

### 2. Channel Management

**Pattern**: Lazy channel creation
- Channels created on first join attempt
- No explicit channel management UI needed for MVP
- Channel metadata stored in Redis hashes

### 3. Error Handling Strategy

**Pattern**: Graceful degradation
- Network errors: Client auto-reconnect
- Redis errors: Fallback to local cache (read-only mode)
- Rate limit errors: User-friendly messages with retry suggestions

## Performance Considerations

### 1. Redis Memory Management

**Strategy**: TTL-based message expiration
- Set 30-day TTL on message streams
- Monitor memory usage and implement stream trimming if needed
- Use Redis persistence (RDB + AOF) for durability

### 2. SSE Connection Management

**Strategy**: Connection pooling and heartbeat
- Regular heartbeat messages to detect disconnections
- Connection limit per user to prevent abuse
- Graceful connection cleanup on user departure

### 3. Frontend Optimization

**Strategy**: Progressive enhancement
- Server-side rendering for initial page load
- HTMX for dynamic updates only where needed
- Minimal JavaScript bundle size

## Security Considerations

### 1. Input Validation

**Strategy**: Server-side validation with sanitization
- HTML encoding for message content (XSS prevention)
- Message length limits enforced at API level
- Rate limiting to prevent spam

### 2. Session Security

**Strategy**: Standard ASP.NET Core security practices
- Secure cookie flags
- CSRF protection for form submissions
- Session timeout configuration

## Deployment Strategy

### 1. Development Environment

**Tools**:
- Docker Compose for Redis + application
- ASP.NET Core development server
- Hot reload for rapid iteration

### 2. Production Considerations

**Infrastructure**:
- Redis cluster for high availability (future)
- Load balancer for multiple app instances
- SSL/TLS termination at load balancer

## Next Steps for Phase 1

Based on this research, Phase 1 will focus on:
1. Define data models for Message, Channel, User entities
2. Create API contracts for REST endpoints
3. Design SSE message format (JSON-RPC 2.0)
4. Plan contract tests for all endpoints
5. Generate quickstart scenarios for key user flows

All technology choices are validated and no further research is needed.