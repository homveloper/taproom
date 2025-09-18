# 🏗️ taproom - 기술 구현 계획서

## 1. 시스템 아키텍처 개요

### 1.1 3-Tier 아키텍처 구조
```
┌────────────────────────────────────────────────────────┐
│  Presentation Layer (API Server, Razor Pages + HTMX)   │
├────────────────────────────────────────────────────────┤
│           Business Logic Layer (Services)              │
├────────────────────────────────────────────────────────┤
│            Data Access Layer (Repository)              │
└────────────────────────────────────────────────────────┘
```

### 1.2 핵심 설계 원칙
- **관심사의 분리 (SoC)**: 애플리케이션 로직과 프레젠테이션 로직을 명확히 분리합니다. 서비스 계층은 순수한 데이터를 다루고, 컨트롤러는 이 데이터를 받아 HTML 렌더링을 오케스트레이션합니다.
- **단일 책임 원칙(SRP)**: 각 클래스는 하나의 책임만 가짐
- **의존성 역전 원칙(DIP)**: 추상화에 의존, Redis 구현체 교체 가능
- **개방-폐쇄 원칙(OCP)**: 확장에는 열려있고 수정에는 닫혀있음
- **도메인 주도 설계(DDD)**: 채팅 도메인 중심 모델링

## 2. 기술 스택 (Technology Stack)

### 2.1 서버 (Server-Side)
- **.NET / ASP.NET Core**: 주력 프레임워크. API 서버 및 비즈니스 로직 구현.
- **Redis**: 주력 데이터 저장소. Stream을 활용한 메시지 저장 및 실시간 전파, Set/Hash를 이용한 상태 관리.
- **REST API**: 순수 데이터(JSON)를 제공하는 API 설계 원칙.
- **SSE (Server-Sent Events)**: 서버에서 클라이언트로의 단방향 실시간 통신 채널.
- **Serilog**: 구조화된 로깅 라이브러리.

### 2.2 클라이언트 (Client-Side)
- **C# Razor**: 서버 사이드에서 동적 HTML을 생성하는 템플릿 엔진.
- **HTML**: 웹 페이지의 기본 구조.
- **HTMX**: JavaScript 없이 AJAX, SSE 등 모던 브라우저 기능에 접근하여 상호작용을 구현하는 핵심 라이브러리.
- **Alpine.js**: 최소한의 클라이언트 사이드 상태 관리 및 UI 상호작용을 위한 경량 JavaScript 프레임워크.
- **Tailwind CSS**: Utility-First 원칙에 기반한 CSS 프레임워크로, 빠르고 일관된 UI 개발을 지원.

## 3. 도메인 모델 설계

### 3.1 핵심 엔티티

#### Message (메시지)
```
Message
├── Id: string (Stream-generated ID, e.g., "1672531200000-0")
├── ChannelId: string
├── UserId: string
├── Content: string
└── Type: MessageType (User, System)
```

#### Channel (채널)
```
Channel
├── Id: string
├── Name: string
├── Description: string
├── CreatedAt: DateTime
├── ActiveUsers: Set<UserId>
└── LastActivityAt: DateTime
```

#### User (사용자 세션)
```
UserSession
├── Id: string (Session ID)
├── Nickname: string
├── CurrentChannelId: string
├── ConnectedAt: DateTime
└── LastSeenStreamId: string (for current channel)
```

## 4. 기능별 구현 전략 (Redis Stream 기반)

### 4.1 채팅 전송 기능

#### 아키텍처 플로우
```
[Client] → [API Server] → [MessageService] → [MessageRepository]
                                                   ↓
                                     [Redis Stream - XADD]
```

#### 핵심 컴포넌트

**MessageController (Presentation)**
- `POST /api/messages` 엔드포인트 제공.
- HTTP 요청을 받아 `MessageService`를 호출하고, 그 결과에 따라 성공/실패 응답을 반환.

**MessageService (Business Logic)**
- 순수한 메시지 생성 비즈니스 로직을 담당.
- 기본 검증(길이 등) 후 `MessageRepository`를 통해 메시지를 저장하고, 생성된 메시지 데이터 객체를 반환.

**MessageRepository (Data Access)**
- `XADD` 명령어로 Redis Stream에 메시지 데이터 추가.

### 4.2 채팅 수신 기능

#### 아키텍처 플로우
```
[Redis Stream] → [SSE Service] → [SSE Controller] → [Client]
(XREAD)
```

#### 핵심 컴포넌트

**SSEController (Presentation)**
- `GET /api/stream/channel/{channelId}` 엔드포인트 제공.
- `ChannelSubscriptionService`로부터 받은 메시지 데이터를 JSON-RPC 2.0 형식으로 포맷하여 클라이언트 SSE 스트림에 푸시.

**ChannelSubscriptionService (Business Logic)**
- `XREAD` 명령어를 사용하여 채널별 Redis Stream을 Blocking 방식으로 읽는 순수 비즈니스 로직 담당.
- 새로운 메시지 데이터가 감지되면 가공 없이 그대로 컨트롤러/상위 서비스에 전달.

**SSEConnectionManager (Infrastructure)**
- 활성 SSE 연결 관리 및 Heartbeat 전송.

### 4.3 채팅 내역 보존 기능

#### 아키텍처 플로우
```
[Client] → [API Server] → [HistoryService] → [MessageRepository]
                                                   ↓
                               [Redis Stream - XREVRANGE]
```

#### 핵심 컴포넌트

**MessageHistoryController (Presentation)**
- `GET /api/messages/{channelId}` 엔드포인트 제공.
- `MessageHistoryService`를 호출하여 순수 데이터(메시지 목록)를 받은 뒤, 이를 JSON으로 직렬화하여 응답.

**MessageHistoryService (Business Logic)**
- 커서 기반 페이징 로직을 처리.
- `MessageRepository`를 통해 Stream에서 순수한 메시지 데이터 객체 배열을 조회하여 반환.

**MessageRepository (Data Access)**
- `XREVRANGE` 명령어를 사용하여 특정 채널의 Stream에서 메시지를 시간 역순으로 조회.

### 4.4 채널 생성 및 이동

#### 아키텍처 플로우
```
[Client] → [ChannelController] → [ChannelService] → [Repositories] → [Redis]
                  ↓                  ↑
              [View Renderer] ← [Data]
                  ↓
              [HTML Response]
```

#### 핵심 컴포넌트

**ChannelController (Presentation)**
- `POST /channels/join/view` 와 같은 UI 렌더링 엔드포인트 제공.
- `ChannelService`를 호출하여 필요한 데이터(채널 정보, 메시지 목록)를 받음.
- 받은 데이터를 View Renderer(e.g., Razor)에 전달하여 HTML 조각을 생성하고 클라이언트에 반환.

**ChannelService (Business Logic)**
- 채널 생성/참여에 대한 순수 비즈니스 로직을 담당.
- `ChannelRepository`, `MessageRepository` 등을 통해 데이터를 처리하고, 순수한 데이터 객체(채널 정보, 메시지 목록)를 반환.
- **채널 생성**: 존재하지 않는 채널명으로 요청 시, 새로운 빈 Stream을 생성하고 채널 정보를 등록.

## 5. 분산 시스템 지원 전략

### 5.1 서버 간 동기화
- **메시지 동기화 및 상태 공유**: 모든 상태(메시지, 사용자, 채널 정보)는 **Redis Stream 및 기타 Redis 자료구조**를 Single Source of Truth로 사용하여 동기화됩니다. Pub/Sub을 사용할 필요가 없습니다.

### 5.2 장애 처리
- **서버 장애**: 클라이언트 자동 재연결 (다른 서버로)
- **Redis 장애**: 로컬 캐시 활용 (읽기 전용 모드)
- **네트워크 파티션**: Eventually Consistent 보장

### 5.3 확장성
- **수평 확장**: 서버 인스턴스 추가만으로 확장
- **채널 샤딩**: 채널 ID 해시 기반 분산 (향후)

## 6. 인터페이스 설계

### 6.1 REST API
```
POST   /api/messages        - 메시지 전송
GET    /api/messages/{channelId}?cursor={streamId}&limit=50  - 히스토리 조회
GET    /api/channels        - 채널 목록
POST   /api/channels/join   - 채널 생성 또는 입장 (body: { "channelName": "..." })
DELETE /api/channels/{channelId}/leave - 채널 퇴장
```

### 6.2 SSE Endpoints
```
GET /api/stream/channel/{channelId}?lastEventId={streamId} - 채널 메시지 스트림
```

#### SSE 데이터 포맷: JSON-RPC 2.0 Notification

서버는 SSE 스트림을 통해 클라이언트에 이벤트를 전송할 때, 아래의 JSON-RPC 2.0 Notification 형식을 따릅니다. SSE `event` 필드는 `rpc`로 고정되며, `data` 필드에 아래 형식의 JSON 문자열이 포함됩니다.

**단일 이벤트:**
```json
{
    "jsonrpc": "2.0",
    "method": "<이벤트 종류>",
    "params": { ... }
}
```

**배치(Batch) 이벤트:**
```json
[
    { "jsonrpc": "2.0", "method": "...", "params": { ... } },
    { "jsonrpc": "2.0", "method": "...", "params": { ... } }
]
```

**주요 `method` 종류:**
- `newMessage`: 새로운 메시지가 도착했을 때.
  - `params`: `{ "id": "...", "channelId": "...", "userId": "...", "nickname": "...", "content": "..." }`
- `userJoined`: 새로운 사용자가 채널에 입장했을 때.
  - `params`: `{ "channelId": "...", "userId": "...", "nickname": "..." }`
- `userLeft`: 사용자가 채널에서 퇴장했을 때.
  - `params`: `{ "channelId": "...", "userId": "..." }`

### 6.3 HTMX Integration
```
hx-post="/api/messages"           - 메시지 전송
hx-get="/api/channels/{id}/view"  - 채널 뷰 로드
hx-sse="connect:/api/stream/channel/{id} from:lastEventId" - 실시간 메시지 수신
hx-get="/api/messages/{channelId}?cursor={streamId}" hx-trigger="load, scroll" - 히스토리 로드
```

## 7. 보안 및 검증

### 7.1 입력 검증
- 서버는 모든 API 요청에 대해 기본적인 입력값 검증(null, 길이 제한 등)과 XSS 방지를 위한 새니타이제이션을 수행합니다.

### 7.2 Rate Limiting
- **Token Bucket Algorithm**: Redis로 구현
- **Per-User Limiting**: 사용자별 독립적 제한
- **Graceful Degradation**: 한계 도달 시 안내 메시지

## 8. 모니터링 및 로깅

### 8.1 메트릭 수집
- 메시지 처리량 (msg/sec)
- 채널별 활성 사용자 수
- SSE 연결 수
- Redis 메모리 사용량

### 8.2 로깅 전략
- **Structured Logging**: Serilog 활용
- **Correlation ID**: 요청 추적
- **Log Levels**: Error, Warning, Information, Debug