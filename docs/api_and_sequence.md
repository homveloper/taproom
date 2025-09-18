# taproom MVP - 기능별 시퀀스 다이어그램 및 API 명세

이 문서는 `taproom` 프로젝트 MVP의 핵심 기능 4가지에 대한 기술적 흐름(시퀀스 다이어그램)과 API 인터페이스를 정의합니다.

**핵심 원칙**: 내부적으로는 데이터만 처리하는 `서비스`와 UI를 그리는 `뷰 렌더러`의 역할을 분리하고, 외부 API는 클라이언트(HTMX)의 편의성을 위해 완성된 HTML을 제공하는 방식을 따릅니다.

---

## 1. 채팅 메시지 전송

사용자가 채널에 새로운 메시지를 게시하는 순수 데이터 API 기능입니다.

### 시퀀스 다이어그램 (Sequence Diagram)

```mermaid
sequenceDiagram
    participant Client as 클라이언트
    participant Controller as 컨트롤러
    participant MessageService as 메시지 서비스
    participant Redis_Stream as Redis Stream

    Client->>Controller: POST /api/messages (JSON)
    activate Controller

    Controller->>MessageService: createMessage(data)
    activate MessageService

    MessageService->>Redis_Stream: XADD (메시지 데이터 추가)
    Redis_Stream-->>MessageService: OK
    MessageService-->>Controller: 생성된 메시지 객체 반환
    deactivate MessageService

    Controller-->>Client: 200 OK
    deactivate Controller
```

### API 명세 (API Specification)

- **Endpoint**: `POST /api/messages`
- **Role**: 순수 데이터(JSON) API
- **Description**: 현재 채널에 메시지를 전송합니다.
- **Request Body**: `{"channelId": "general", "content": "안녕하세요!"}`
- **Success Response**: `200 OK`

---

## 2. 채팅 메시지 수신 (실시간)

다른 사용자가 보낸 메시지를 SSE를 통해 실시간으로 수신하는 기능입니다.

### 시퀀스 다이어그램 (Sequence Diagram)

```mermaid
sequenceDiagram
    participant Redis_Stream as Redis Stream
    participant SubscriptionService as 구독 서비스
    participant SSE_Controller as SSE 컨트롤러
    participant Client as 클라이언트

    Note over Redis_Stream, Client: 다른 사용자가 메시지 전송 (XADD)

    activate SubscriptionService
    Note over SubscriptionService: XREAD로 Stream을 Blocking 대기
    Redis_Stream->>SubscriptionService: 새 메시지 데이터 전달
    SubscriptionService->>SSE_Controller: 새 메시지 객체 전달
    deactivate SubscriptionService

    activate SSE_Controller
    SSE_Controller->>Client: SSE Push (JSON-RPC 2.0)
    deactivate SSE_Controller

    activate Client
    Note over Client: HTMX가 수신한 이벤트로 UI 업데이트
    deactivate Client
```

### API 명세 (API Specification)

- **Endpoint**: `GET /api/stream/channel/{channelId}`
- **Role**: 실시간 이벤트 스트림 API
- **Description**: 특정 채널의 실시간 메시지 스트림에 연결합니다. (SSE)
- **Response**: `Content-Type: text/event-stream` (자세한 데이터 포맷은 `plan.md` 참조)

---

## 3. 채팅 내역 조회

이전 대화 내역을 서버로부터 가져오는 순수 데이터 API 기능입니다.

### 시퀀스 다이어그램 (Sequence Diagram)

```mermaid
sequenceDiagram
    participant Client as 클라이언트
    participant Controller as 컨트롤러
    participant HistoryService as 내역 서비스
    participant Redis_Stream as Redis Stream

    Note over Client: 채널 입장 또는 스크롤
    Client->>Controller: GET /api/messages/{channelId}?cursor=...
    activate Controller

    Controller->>HistoryService: getMessages(channelId, cursor)
    activate HistoryService

    HistoryService->>Redis_Stream: XREVRANGE (커서 기반 조회)
    Redis_Stream-->>HistoryService: 이전 메시지 데이터 목록
    HistoryService-->>Controller: 메시지 객체 배열 반환
    deactivate HistoryService

    Controller-->>Client: 200 OK (JSON 배열)
    deactivate Controller
```

### API 명세 (API Specification)

- **Endpoint**: `GET /api/messages/{channelId}`
- **Role**: 순수 데이터(JSON) API
- **Description**: 특정 채널의 이전 대화 내역을 조회합니다.
- **Query Parameters**: `cursor` (optional), `limit` (optional, default: 50)
- **Success Response**: `200 OK` with JSON Body `[ { "id": "..." }, ... ]`

---

## 4. 채널 생성 및 이동

사용자가 채널을 이동할 때, 서버에서 렌더링된 HTML 조각을 받아 UI를 갱신하는 기능입니다.

### 시퀀스 다이어그램 (Sequence Diagram)

```mermaid
sequenceDiagram
    participant Client as 클라이언트
    participant Controller as 컨트롤러
    participant ChannelService as 채널 서비스
    participant ViewRenderer as 뷰 렌더러
    participant Redis as Redis

    Client->>Controller: POST /channels/join/view (channelName)
    activate Controller

    Controller->>ChannelService: joinChannel(channelName)
    activate ChannelService
    Note over ChannelService, Redis: 채널 생성/참여, 내역 조회 등 비즈니스 로직 처리
    ChannelService->>Redis: 데이터 읽기/쓰기
    Redis-->>ChannelService: 순수 데이터 객체 (채널 정보, 메시지 목록)
    ChannelService-->>Controller: 데이터 객체 반환
    deactivate ChannelService

    Controller->>ViewRenderer: HTML 렌더링 요청 (데이터 전달)
    activate ViewRenderer
    ViewRenderer-->>Controller: 렌더링된 HTML 조각
    deactivate ViewRenderer

    Controller-->>Client: 200 OK (HTML 조각)
    deactivate Controller

    activate Client
    Note over Client: HTMX가 수신한 HTML로 화면 일부 교체
    deactivate Client
```

### API 명세 (API Specification)

- **Endpoint**: `POST /channels/join/view`
- **Role**: UI(HTML) 렌더링 API
- **Description**: 특정 이름의 채널에 참여하고, 해당 채널의 뷰를 HTML로 받아옵니다. 채널이 없으면 새로 생성됩니다.
- **Request Body**: `{"channelName": "new-channel"}`
- **Success Response**:
  - **Code**: `200 OK`
  - **Body**: `Content-Type: text/html` 의 HTML 문자열