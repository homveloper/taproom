# CLAUDE.md - Taproom Development Guidelines

## 1. 핵심 설계 원칙

### 1.1 관심사의 분리 (Separation of Concerns)
- 애플리케이션 로직과 프레젠테이션 로직을 명확히 분리
- 서비스 계층은 순수한 데이터를 다루고, 컨트롤러는 이 데이터를 받아 HTML 렌더링을 오케스트레이션

### 1.2 SOLID 원칙
- **단일 책임 원칙(SRP)**: 각 클래스는 하나의 책임만 가짐
- **의존성 역전 원칙(DIP)**: 추상화에 의존, Redis 구현체 교체 가능
- **개방-폐쇄 원칙(OCP)**: 확장에는 열려있고 수정에는 닫혀있음

### 1.3 도메인 주도 설계(DDD)
- 채팅 도메인 중심 모델링

## 2. 기술 스택 (Technology Stack)

### 2.1 서버 (Server-Side)
- **C# / .NET 8+ / ASP.NET Core**: 주력 프레임워크. API 서버 및 비즈니스 로직 구현
- **Redis**: 주력 데이터 저장소. Stream을 활용한 메시지 저장 및 실시간 전파, Set/Hash를 이용한 상태 관리
- **REST API**: 순수 데이터(JSON)를 제공하는 API 설계 원칙
- **SSE (Server-Sent Events)**: 서버에서 클라이언트로의 단방향 실시간 통신 채널
- **Serilog**: 구조화된 로깅 라이브러리
- **xUnit**: .NET 표준 테스트 프레임워크

### 2.2 클라이언트 (Client-Side)
- **C# Razor**: 서버 사이드에서 동적 HTML을 생성하는 템플릿 엔진
- **HTML**: 웹 페이지의 기본 구조
- **HTMX**: JavaScript 없이 AJAX, SSE 등 모던 브라우저 기능에 접근하여 상호작용을 구현하는 핵심 라이브러리
- **Alpine.js**: 최소한의 클라이언트 사이드 상태 관리 및 UI 상호작용을 위한 경량 JavaScript 프레임워크
- **Tailwind CSS**: Utility-First 원칙에 기반한 CSS 프레임워크로, 빠르고 일관된 UI 개발을 지원

## 3. 프로젝트 구조 (Web Application)

```
backend/
├── src/
│   ├── models/          # 도메인 모델 (Message, Channel, UserSession)
│   ├── services/        # 비즈니스 로직 (MessageService, ChannelService)
│   ├── api/            # API 컨트롤러 및 엔드포인트
│   └── repositories/   # 데이터 접근 계층 (Redis 인터페이스)
└── tests/
    ├── contract/       # API 계약 테스트
    ├── integration/    # 통합 테스트
    └── unit/          # 단위 테스트

frontend/
├── src/
│   ├── components/     # Razor 컴포넌트
│   ├── pages/         # 페이지 뷰
│   └── wwwroot/       # 정적 파일 (CSS, JS)
```

## 4. 핵심 엔티티 및 데이터 플로우

### 4.1 Message Entity
- Redis Stream ID를 사용한 자동 정렬
- 500자 제한, 빈 메시지 방지
- 30일 TTL로 자동 만료

### 4.2 Real-time Communication Flow
```
[Client] → [MessageController] → [MessageService] → [Redis XADD]
[Client] ← [SSE Controller] ← [SubscriptionService] ← [Redis XREAD]
```

### 4.3 SSE Message Format
- JSON-RPC 2.0 Notification 형식
- Methods: newMessage, userJoined, userLeft, heartbeat, error
- Event ID: Redis Stream ID 또는 system-{type}-{timestamp}

## 5. 개발 가이드라인

### 5.1 코드 스타일
- C# 네이밍 컨벤션 준수
- 명확하고 의미 있는 변수/메서드명 사용
- 한 메서드당 하나의 책임만 수행
- async/await 패턴 적극 활용

### 5.2 아키텍처 패턴
- 계층형 아키텍처 (Layered Architecture)
- 서비스 패턴 (Service Pattern)
- 리포지토리 패턴 (Repository Pattern)
- CQRS for read/write separation where beneficial

### 5.3 테스트 가이드라인
- TDD: 테스트 먼저 작성, 실패 확인 후 구현
- 단위 테스트: xUnit + Moq for mocking
- 통합 테스트: TestContainers for Redis
- 계약 테스트: OpenAPI spec validation

### 5.4 성능 및 제약사항
- Message delivery < 500ms
- Channel switching < 1s
- Rate limiting: 5 msg/10s per user
- Duplicate prevention: 3 same msg/60s
- Support 50 users/channel, 100 total concurrent

## 6. Redis 사용 패턴

### 6.1 Key Naming Convention
```
channel:{channelId}:messages     # Stream for messages
channel:{channelId}:users        # Set of active users
channel:{channelId}:info         # Hash for metadata
session:{sessionId}              # Hash for user session
sessions:active                  # Set of active sessions
ratelimit:{userId}               # Hash for rate limiting
```

### 6.2 Commands Used
- XADD: Add messages to stream
- XREAD: Real-time message reading
- XREVRANGE: Paginated history
- SADD/SREM: User presence management
- HSET/HGET: Session and metadata

## 7. 최근 변경사항 (Recent Changes)

1. **2025-09-17**: Initial project setup with MVP specification
2. Technology stack confirmed: ASP.NET Core + Redis + HTMX
3. Web application structure chosen over single project
4. API contracts defined with OpenAPI specification
5. SSE real-time messaging with JSON-RPC 2.0 format

## Quick Commands

### Development
```bash
dotnet run                    # Start development server
dotnet test                  # Run all tests
docker run -d -p 6379:6379 redis:latest  # Start Redis
```

### Testing
```bash
redis-cli FLUSHDB            # Clear test data
curl -v https://localhost:5001/health  # Health check
```