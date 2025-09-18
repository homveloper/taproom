# Tasks: Taproom - 실시간 채널 기반 채팅 서비스

**Input**: Design documents from `/specs/001-taproom/`
**Prerequisites**: plan.md (✓), research.md (✓), data-model.md (✓), contracts/ (✓), quickstart.md (✓)

## Execution Flow (main)
```
1. Load plan.md from feature directory ✓
   → Extract: C#/.NET 8+/ASP.NET Core, Redis, HTMX, Alpine.js, Tailwind
   → Structure: Web application (backend/frontend separation)
2. Load optional design documents: ✓
   → data-model.md: 4 entities (Message, Channel, UserSession, RateLimitInfo)
   → contracts/: 7 API endpoints + SSE format
   → quickstart.md: 6 test scenarios
3. Generate tasks by category ✓
4. Apply task rules: TDD, [P] for parallel, file-based dependencies ✓
5. Number tasks sequentially (T001, T002...) ✓
6. Generate dependency graph ✓
7. Create parallel execution examples ✓
8. Validate task completeness ✓
```

## Format: `[ID] [P?] Description`
- **[P]**: Can run in parallel (different files, no dependencies)
- Paths assume web application structure: `backend/src/`, `frontend/src/`

## Phase 3.1: Setup
- [x] T001 Create web project structure (backend/, frontend/, shared directories)
- [x] T002 Initialize ASP.NET Core project with Redis, Serilog, xUnit dependencies
- [x] T003 [P] Configure linting (.editorconfig, StyleCop rules)
- [x] T004 [P] Setup Redis Docker configuration and connection strings
- [x] T005 [P] Configure Tailwind CSS and HTMX in frontend project

## Phase 3.2: Tests First (TDD) ⚠️ MUST COMPLETE BEFORE 3.3
**CRITICAL: These tests MUST be written and MUST FAIL before ANY implementation**

### Contract Tests (API Endpoints)
- [x] T006 [P] Contract test POST /api/messages in backend/tests/contract/MessagesControllerTests.cs
- [x] T007 [P] Contract test GET /api/messages/{channelId} in backend/tests/contract/MessageHistoryControllerTests.cs
- [x] T008 [P] Contract test GET /api/channels in backend/tests/contract/ChannelsControllerTests.cs
- [x] T009 [P] Contract test POST /api/channels/join in backend/tests/contract/ChannelJoinControllerTests.cs
- [x] T010 [P] Contract test DELETE /api/channels/{channelId}/leave in backend/tests/contract/ChannelLeaveControllerTests.cs
- [x] T011 [P] Contract test GET /api/stream/channel/{channelId} in backend/tests/contract/SSEControllerTests.cs
- [x] T012 [P] Contract test POST /api/auth/session in backend/tests/contract/AuthControllerTests.cs

### Integration Tests (User Scenarios)
- [ ] T013 [P] Integration test first-time user experience in backend/tests/integration/FirstTimeUserTests.cs
- [ ] T014 [P] Integration test send and receive messages in backend/tests/integration/MessagingFlowTests.cs
- [ ] T015 [P] Integration test channel creation and switching in backend/tests/integration/ChannelManagementTests.cs
- [ ] T016 [P] Integration test message history and pagination in backend/tests/integration/MessageHistoryTests.cs
- [ ] T017 [P] Integration test rate limiting in backend/tests/integration/RateLimitingTests.cs
- [ ] T018 [P] Integration test session persistence in backend/tests/integration/SessionPersistenceTests.cs

## Phase 3.3: Core Implementation (ONLY after tests are failing)

### Data Models
- [x] T019 [P] Message entity model in backend/src/models/Message.cs
- [x] T020 [P] Channel entity model in backend/src/models/Channel.cs
- [x] T021 [P] UserSession entity model in backend/src/models/UserSession.cs
- [x] T022 [P] RateLimitInfo entity model in backend/src/models/RateLimitInfo.cs
- [x] T023 [P] MessageType enum in backend/src/models/MessageType.cs

### Repository Layer (Redis Integration)
- [x] T024 [P] IMessageRepository interface in backend/src/repositories/IMessageRepository.cs
- [x] T025 [P] IChannelRepository interface in backend/src/repositories/IChannelRepository.cs
- [x] T026 [P] IUserSessionRepository interface in backend/src/repositories/IUserSessionRepository.cs
- [x] T027 [P] IRateLimitRepository interface in backend/src/repositories/IRateLimitRepository.cs
- [x] T028 Redis MessageRepository implementation in backend/src/repositories/Redis/RedisMessageRepository.cs
- [x] T029 Redis ChannelRepository implementation in backend/src/repositories/Redis/RedisChannelRepository.cs
- [x] T030 Redis UserSessionRepository implementation in backend/src/repositories/Redis/RedisUserSessionRepository.cs
- [x] T031 Redis RateLimitRepository implementation in backend/src/repositories/Redis/RedisRateLimitRepository.cs

### Service Layer (Business Logic)
- [x] T032 MessageService for message operations in backend/src/services/MessageService.cs
- [x] T033 ChannelService for channel operations in backend/src/services/ChannelService.cs
- [x] T034 UserSessionService for session management in backend/src/services/UserSessionService.cs
- [x] T035 ChannelSubscriptionService for SSE streaming in backend/src/services/ChannelSubscriptionService.cs
- [x] T036 RateLimitService for rate limiting logic in backend/src/services/RateLimitService.cs

### API Controllers
- [x] T037 POST /api/messages endpoint in backend/src/api/MessagesController.cs
- [x] T038 GET /api/messages/{channelId} endpoint (same file as T037)
- [x] T039 GET /api/channels endpoint in backend/src/api/ChannelsController.cs
- [x] T040 POST /api/channels/join endpoint (same file as T039)
- [x] T041 DELETE /api/channels/{channelId}/leave endpoint (same file as T039)
- [x] T042 GET /api/stream/channel/{channelId} SSE endpoint in backend/src/api/StreamController.cs
- [x] T043 POST /api/auth/session endpoint in backend/src/api/AuthController.cs

## Phase 3.4: Frontend Implementation

### Razor Pages and Components
- [x] T044 [P] Main chat page layout in frontend/src/pages/Chat.cshtml
- [x] T045 [P] Channel list component in frontend/src/components/ChannelList.cshtml
- [x] T046 [P] Message list component in frontend/src/components/MessageList.cshtml
- [x] T047 [P] Message input component in frontend/src/components/MessageInput.cshtml
- [x] T048 [P] Nickname setup page in frontend/src/pages/Setup.cshtml

### HTMX Integration
- [x] T049 HTMX message sending integration in frontend/src/components/MessageInput.cshtml (extends T047)
- [x] T050 HTMX channel switching integration in frontend/src/components/ChannelList.cshtml (extends T045)
- [x] T051 HTMX SSE message receiving integration in frontend/src/components/MessageList.cshtml (extends T046)
- [x] T052 HTMX infinite scroll for message history (same file as T051)

### Styling and UI
- [x] T053 [P] Base Tailwind CSS configuration in frontend/src/wwwroot/css/app.css
- [x] T054 [P] Chat interface styling with Tailwind classes
- [x] T055 [P] Responsive mobile layout adjustments
- [x] T056 [P] Alpine.js local state management for UI interactions

## Phase 3.5: Integration & Middleware
- [x] T057 Redis connection configuration and dependency injection in backend/src/Program.cs
- [x] T058 Session middleware configuration (extends T057)
- [x] T059 CORS configuration for frontend-backend communication (extends T057)
- [x] T060 Serilog structured logging configuration (extends T057)
- [x] T061 Error handling middleware in backend/src/middleware/ErrorHandlingMiddleware.cs
- [~~] T062 Rate limiting middleware in backend/src/middleware/RateLimitingMiddleware.cs (후순위 - 나중에 구현)

## Phase 3.6: Polish & Validation
- [x] T063 [P] Unit tests for MessageService in backend/tests/unit/MessageServiceTests.cs
- [x] T064 [P] Unit tests for ChannelService in backend/tests/unit/ChannelServiceTests.cs
- [x] T065 [P] Unit tests for UserSessionService in backend/tests/unit/UserSessionServiceTests.cs
- [x] T066 [P] Unit tests for RateLimitService in backend/tests/unit/RateLimitServiceTests.cs
- [x] T067 [P] Performance tests for message delivery (<500ms) in backend/tests/performance/MessageDeliveryTests.cs
- [x] T068 [P] Performance tests for channel switching (<1s) in backend/tests/performance/ChannelSwitchingTests.cs
- [x] T069 [P] Load testing for concurrent users (50/channel, 100 total) in backend/tests/performance/ConcurrencyTests.cs
- [x] T070 Run quickstart validation scenarios as described in specs/001-taproom/quickstart.md
- [x] T071 [P] API documentation update in README.md
- [x] T072 [P] Deployment configuration (Docker, environment variables)

## Dependencies

### Critical Dependency Chain
1. **Setup (T001-T005)** → Everything else
2. **Tests (T006-T018)** → **All Implementation (T019-T062)**
3. **Models (T019-T023)** → **Repositories (T024-T031)** → **Services (T032-T036)** → **Controllers (T037-T043)**
4. **Repositories (T024-T031)** → **Integration (T057-T062)**
5. **Implementation (T019-T062)** → **Polish (T063-T072)**

### File-Level Dependencies
- T037 & T038 (same MessagesController.cs file - sequential)
- T039, T040, T041 (same ChannelsController.cs file - sequential)
- T045 & T050 (same ChannelList.cshtml file - sequential)
- T046, T051, T052 (same MessageList.cshtml file - sequential)
- T047 & T049 (same MessageInput.cshtml file - sequential)
- T057, T058, T059, T060 (same Program.cs file - sequential)

## Parallel Execution Examples

### Phase 3.2: All Contract Tests (T006-T012)
```bash
# Launch contract tests in parallel:
Task: "Contract test POST /api/messages in backend/tests/contract/MessagesControllerTests.cs"
Task: "Contract test GET /api/messages/{channelId} in backend/tests/contract/MessageHistoryControllerTests.cs"
Task: "Contract test GET /api/channels in backend/tests/contract/ChannelsControllerTests.cs"
Task: "Contract test POST /api/channels/join in backend/tests/contract/ChannelJoinControllerTests.cs"
Task: "Contract test DELETE /api/channels/{channelId}/leave in backend/tests/contract/ChannelLeaveControllerTests.cs"
Task: "Contract test GET /api/stream/channel/{channelId} in backend/tests/contract/SSEControllerTests.cs"
Task: "Contract test POST /api/auth/session in backend/tests/contract/AuthControllerTests.cs"
```

### Phase 3.2: All Integration Tests (T013-T018)
```bash
# Launch integration tests in parallel:
Task: "Integration test first-time user experience in backend/tests/integration/FirstTimeUserTests.cs"
Task: "Integration test send and receive messages in backend/tests/integration/MessagingFlowTests.cs"
Task: "Integration test channel creation and switching in backend/tests/integration/ChannelManagementTests.cs"
Task: "Integration test message history and pagination in backend/tests/integration/MessageHistoryTests.cs"
Task: "Integration test rate limiting in backend/tests/integration/RateLimitingTests.cs"
Task: "Integration test session persistence in backend/tests/integration/SessionPersistenceTests.cs"
```

### Phase 3.3: All Model Classes (T019-T023)
```bash
# Launch model creation in parallel:
Task: "Message entity model in backend/src/models/Message.cs"
Task: "Channel entity model in backend/src/models/Channel.cs"
Task: "UserSession entity model in backend/src/models/UserSession.cs"
Task: "RateLimitInfo entity model in backend/src/models/RateLimitInfo.cs"
Task: "MessageType enum in backend/src/models/MessageType.cs"
```

### Phase 3.4: Frontend Components (T044-T048)
```bash
# Launch frontend components in parallel:
Task: "Main chat page layout in frontend/src/pages/Chat.cshtml"
Task: "Channel list component in frontend/src/components/ChannelList.cshtml"
Task: "Message list component in frontend/src/components/MessageList.cshtml"
Task: "Message input component in frontend/src/components/MessageInput.cshtml"
Task: "Nickname setup page in frontend/src/pages/Setup.cshtml"
```

## Validation Checklist
*GATE: Checked and confirmed*

- [x] All contracts have corresponding tests (T006-T012 cover all 7 API endpoints)
- [x] All entities have model tasks (T019-T023 cover Message, Channel, UserSession, RateLimitInfo, MessageType)
- [x] All tests come before implementation (Phase 3.2 before 3.3)
- [x] Parallel tasks are truly independent (different files marked [P])
- [x] Each task specifies exact file path
- [x] No task modifies same file as another [P] task
- [x] All quickstart scenarios have integration tests (T013-T018)
- [x] Performance requirements addressed (T067-T069)
- [x] TDD approach enforced (tests must fail before implementation)

## Notes
- **[P] tasks** = different files, can run in parallel
- **Sequential tasks** = same file, must run in order
- Verify all tests fail before implementing (TDD)
- Use Redis TestContainers for integration tests
- Commit after each completed task
- Focus on MVP: avoid over-engineering during implementation