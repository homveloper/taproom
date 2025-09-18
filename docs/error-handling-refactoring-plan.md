# Error Handling Refactoring Plan

## 목표
C# 코드에서 과도한 Exception 핸들링을 Go 스타일의 명시적 에러 처리로 변경하여 실제 문제 발생 위치 파악을 용이하게 만들기

## 변경 원칙
- **Domain/Business Layer (Service)**: ErrorOr 패턴 사용
- **Infrastructure Layer (Repository)**: 내부에서 Exception 처리, 외부로는 ErrorOr 반환
- **API Layer (Controller)**: ErrorOr를 HTTP Response로 매핑
- **Middleware**: Exception 최종 안전망 제공

---

## Task 1: ErrorOr 라이브러리 설정

### 1.1 NuGet 패키지 설치
**파일**: `backend/Taproom.csproj`

```xml
<PackageReference Include="ErrorOr" Version="1.2.1" />
```

**설치 명령어**:
```bash
cd backend
dotnet add package ErrorOr
```

### 1.2 사용 예시
```csharp
using ErrorOr;

// 성공 케이스
public ErrorOr<User> GetUser(int id)
{
    var user = _repository.FindById(id);
    return user; // 암시적 변환
}

// 에러 케이스
public ErrorOr<User> CreateUser(string email)
{
    if (string.IsNullOrEmpty(email))
        return Error.Validation("Email is required");

    if (_userExists(email))
        return Error.Conflict("User already exists");

    return _repository.Create(email);
}

// 컨트롤러에서 사용
var result = _userService.CreateUser(request.Email);
return result.Match(
    user => Ok(user),
    errors => Problem(errors)
);
```

---

## Task 2: Repository 레이어 ErrorOr 적용

### Task 2.1: Repository 인터페이스 수정
**변경 대상**:
- `backend/src/repositories/IMessageRepository.cs`
- `backend/src/repositories/IChannelRepository.cs`
- `backend/src/repositories/IUserSessionRepository.cs`
- `backend/src/repositories/IRateLimitRepository.cs`

**변경 내용**: 모든 메서드 반환 타입을 `ErrorOr<T>`로 변경

### Task 2.2: Repository 구현체 수정
**변경 대상**:
- `backend/src/repositories/Redis/RedisMessageRepository.cs`
- `backend/src/repositories/Redis/RedisChannelRepository.cs`
- `backend/src/repositories/Redis/RedisUserSessionRepository.cs`
- `backend/src/repositories/Redis/RedisRateLimitRepository.cs`

**변경 패턴**:
```csharp
// 현재
public async Task<string> AddMessageAsync(Message message)
{
    var db = _connectionFactory.GetDatabase();
    // Redis 작업...
    return streamId.ToString();
}

// 변경 후
public async Task<ErrorOr<string>> AddMessageAsync(Message message)
{
    try
    {
        var db = _connectionFactory.GetDatabase();
        // Redis 작업...
        return streamId.ToString();
    }
    catch (RedisException ex)
    {
        return Error.Failure($"Redis operation failed: {ex.Message}");
    }
    catch (Exception ex)
    {
        return Error.Failure($"Database operation failed: {ex.Message}");
    }
}
```

---

## Task 3-5: MessageService 리팩토링

### Task 3: MessageService.SendMessageAsync
**위치**: `backend/src/services/MessageService.cs:33-92`

**현재 시그니처**:
```csharp
public async Task<Message> SendMessageAsync(string channelId, string userId, string nickname, string content)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<Message>> SendMessageAsync(string channelId, string userId, string nickname, string content)
```

**변경 내용**:
- 36-45줄: throw ArgumentException → return Error.Validation()
- 48-50줄: throw UnauthorizedAccessException → return Error.Unauthorized()
- 53-54줄: throw ArgumentException → return Error.NotFound()
- 61-62줄, 65-66줄: throw InvalidOperationException → return Error.Conflict()

### Task 4: MessageService.GetMessageHistoryAsync
**위치**: `backend/src/services/MessageService.cs:94-108`

**현재 시그니처**:
```csharp
public async Task<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)> GetMessageHistoryAsync(string channelId, string? cursor = null, int limit = 50)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)>> GetMessageHistoryAsync(string channelId, string? cursor = null, int limit = 50)
```

**변경 내용**:
- 98-101줄: throw ArgumentException → return Error.Validation()
- 104-105줄: throw ArgumentException → return Error.NotFound()

### Task 5: MessageService.GetMessageByIdAsync
**위치**: `backend/src/services/MessageService.cs:110-118`

**현재 시그니처**:
```csharp
public async Task<Message?> GetMessageByIdAsync(string channelId, string messageId)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<Message?>> GetMessageByIdAsync(string channelId, string messageId)
```

**변경 내용**:
- 112-115줄: throw ArgumentException → return Error.Validation()

---

## Task 6-9: ChannelService 리팩토링

### Task 6: ChannelService.JoinChannelAsync
**위치**: `backend/src/services/ChannelService.cs:33-97`

**현재 시그니처**:
```csharp
public async Task<Channel> JoinChannelAsync(string channelName, string userId)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<Channel>> JoinChannelAsync(string channelName, string userId)
```

**변경 내용**:
- 36-43줄: throw ArgumentException → return Error.Validation()
- 46-48줄: throw UnauthorizedAccessException → return Error.Unauthorized()

### Task 7: ChannelService.LeaveChannelAsync
**위치**: `backend/src/services/ChannelService.cs:99-145`

**현재 시그니처**:
```csharp
public async Task<bool> LeaveChannelAsync(string channelId, string userId)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<bool>> LeaveChannelAsync(string channelId, string userId)
```

**변경 내용**:
- 101-104줄: throw ArgumentException → return Error.Validation()
- 107-109줄: throw UnauthorizedAccessException → return Error.Unauthorized()
- 112-113줄: throw ArgumentException → return Error.NotFound()

### Task 8: ChannelService.GetChannelsAsync
**위치**: `backend/src/services/ChannelService.cs:147-171`

**현재 시그니처**:
```csharp
public async Task<IEnumerable<Channel>> GetChannelsAsync(string? currentUserId = null)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<IEnumerable<Channel>>> GetChannelsAsync(string? currentUserId = null)
```

**변경 내용**:
- Exception 없음, Repository ErrorOr 결과를 전파

### Task 9: ChannelService.GetRecentMessagesAsync
**위치**: `backend/src/services/ChannelService.cs:181-190`

**현재 시그니처**:
```csharp
public async Task<IEnumerable<Message>> GetRecentMessagesAsync(string channelId, int limit = 10)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<IEnumerable<Message>>> GetRecentMessagesAsync(string channelId, int limit = 10)
```

**변경 내용**:
- 183-186줄: throw ArgumentException → return Error.Validation()

---

## Task 10-12: UserSessionService 리팩토링

### Task 10: UserSessionService.CreateOrUpdateSessionAsync
**위치**: `backend/src/services/UserSessionService.cs:27-61`

**현재 시그니처**:
```csharp
public async Task<UserSession> CreateOrUpdateSessionAsync(string nickname, string? existingSessionId = null)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<UserSession>> CreateOrUpdateSessionAsync(string nickname, string? existingSessionId = null)
```

**변경 내용**:
- 30-31줄: throw ArgumentException → return Error.Validation()

### Task 11: UserSessionService.ValidateSessionAsync
**위치**: `backend/src/services/UserSessionService.cs:71-84`

**현재 시그니처**:
```csharp
public async Task<UserSession?> ValidateSessionAsync(string sessionId)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<UserSession?>> ValidateSessionAsync(string sessionId)
```

**변경 내용**:
- Exception 없음, Repository ErrorOr 결과를 전파 (null일 수 있음)

### Task 12: UserSessionService.UpdateSessionActivityAsync
**위치**: `backend/src/services/UserSessionService.cs:86-102`

**현재 시그니처**:
```csharp
public async Task UpdateSessionActivityAsync(string sessionId, string? connectionId = null)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr> UpdateSessionActivityAsync(string sessionId, string? connectionId = null)
```

**변경 내용**:
- 88-89줄: throw ArgumentException → return Error.Validation()
- 92-93줄: throw ArgumentException → return Error.NotFound()

---

## Task 13: ChannelSubscriptionService 리팩토링

### Task 13: ChannelSubscriptionService.SubscribeToChannelAsync
**위치**: `backend/src/services/ChannelSubscriptionService.cs:29-59`

**현재 시그니처**:
```csharp
public async Task<IAsyncEnumerable<string>> SubscribeToChannelAsync(string channelId, string userId, string? lastEventId = null, CancellationToken cancellationToken = default)
```

**변경 후 시그니처**:
```csharp
public async Task<ErrorOr<IAsyncEnumerable<string>>> SubscribeToChannelAsync(string channelId, string userId, string? lastEventId = null, CancellationToken cancellationToken = default)
```

**변경 내용**:
- 33-36줄: throw ArgumentException → return Error.Validation()
- 40-41줄: throw UnauthorizedAccessException → return Error.Unauthorized()

---

## Task 14-15: MessagesController 리팩토링

### Task 14: MessagesController.SendMessage
**위치**: `backend/src/api/MessagesController.cs:20-78`

**변경 내용**:
- 24-77줄: try-catch 블록 제거
- ErrorOr 패턴 매칭으로 변경:
  ```csharp
  var result = await _messageService.SendMessageAsync(...);
  return result.Match(
      message => CreatedAtAction(
          nameof(GetMessageHistory),
          new { channelId = message.ChannelId },
          MessageResponse.FromMessage(message)
      ),
      errors => errors[0].Type switch
      {
          ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
          ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
          ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "RATE_LIMITED")),
          _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
      }
  );
  ```

### Task 15: MessagesController.GetMessageHistory
**위치**: `backend/src/api/MessagesController.cs:80-116`

**변경 내용**:
- 86-115줄: try-catch 블록을 ErrorOr 패턴으로 변경
  ```csharp
  var result = await _messageService.GetMessageHistoryAsync(channelId, cursor, limit);
  return result.Match(
      success => Ok(new MessageHistoryResponse(
          success.Messages.Select(MessageResponse.FromMessage),
          success.HasMore,
          success.NextCursor
      )),
      errors => errors[0].Type switch
      {
          ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
          ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
          _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
      }
  );
  ```

---

## Task 16-18: ChannelsController 리팩토링

### Task 16: ChannelsController.JoinChannel
**위치**: `backend/src/api/ChannelsController.cs:42-94`

**변경 내용**:
- 79-93줄: try-catch 블록을 ErrorOr 패턴으로 변경
  ```csharp
  var channelResult = await _channelService.JoinChannelAsync(request.ChannelName, session.Id);
  if (channelResult.IsError)
  {
      return channelResult.Errors[0].Type switch
      {
          ErrorType.Validation => BadRequest(new ErrorResponse(channelResult.Errors[0].Description, "VALIDATION_ERROR")),
          ErrorType.Unauthorized => Unauthorized(new ErrorResponse(channelResult.Errors[0].Description, "UNAUTHORIZED")),
          _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
      };
  }

  var recentResult = await _channelService.GetRecentMessagesAsync(channelResult.Value.Id, 10);
  // 에러 처리...
  ```

### Task 17: ChannelsController.LeaveChannel
**위치**: `backend/src/api/ChannelsController.cs:97-130`

**변경 내용**:
- 99-129줄: try-catch 블록을 ErrorOr 패턴으로 변경

### Task 18: ChannelsController.GetChannels
**위치**: `backend/src/api/ChannelsController.cs:20-39`

**변경 내용**:
- 22-38줄: try-catch 블록을 ErrorOr 패턴으로 변경

---

## Task 19: AuthController 리팩토링

### Task 19: AuthController.CreateSession
**위치**: `backend/src/api/AuthController.cs:19-70`

**변경 내용**:
- 21-69줄: try-catch 블록을 ErrorOr 패턴으로 변경
  ```csharp
  var result = await _sessionService.CreateOrUpdateSessionAsync(request.Nickname, existingSessionId);
  return result.Match(
      session => {
          Response.Cookies.Append("TaproomSession", session.Id, cookieOptions);
          return Ok(SessionResponse.FromSession(session));
      },
      errors => errors[0].Type switch
      {
          ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
          _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
      }
  );
  ```

---

## Task 20: StreamController 리팩토링

### Task 20: StreamController.SubscribeToChannel
**위치**: `backend/src/api/StreamController.cs:19-85`

**변경 내용**:
- SSE 특성상 일부 Exception 처리 유지
- SubscribeToChannelAsync 호출 부분만 ErrorOr 패턴으로 변경
  ```csharp
  var subscriptionResult = await _subscriptionService.SubscribeToChannelAsync(channelId, session.Id, lastEventId, cancellationToken);
  if (subscriptionResult.IsError)
  {
      Response.StatusCode = subscriptionResult.Errors[0].Type switch
      {
          ErrorType.Validation => 400,
          ErrorType.Unauthorized => 401,
          ErrorType.NotFound => 404,
          _ => 500
      };
      await Response.WriteAsync($"Subscription error: {subscriptionResult.Errors[0].Description}");
      return;
  }

  var eventStream = subscriptionResult.Value;
  // 나머지 SSE 로직은 Exception 처리 유지
  ```

---

## Task 21: 단위 테스트 업데이트

### 테스트 파일 수정
- `backend/tests/unit/MessageServiceTests.cs`
- `backend/tests/unit/ChannelServiceTests.cs`
- `backend/tests/unit/UserSessionServiceTests.cs`

**변경 내용**:
- 반환 타입이 `ErrorOr<T>`로 변경된 메서드들의 assertion 수정
- Exception 테스트를 ErrorOr.IsError = true 테스트로 변경
  ```csharp
  // 현재
  await Assert.ThrowsAsync<ArgumentException>(() =>
      _messageService.SendMessageAsync("", "user", "nick", "content"));

  // 변경 후
  var result = await _messageService.SendMessageAsync("", "user", "nick", "content");
  Assert.True(result.IsError);
  Assert.Equal(ErrorType.Validation, result.Errors[0].Type);
  ```

---

## Repository 레이어 변경사항

### 새로운 원칙: Repository도 ErrorOr 반환
- **기존**: Repository에서 Exception throw
- **변경**: Repository 내부에서 Exception 처리 후 ErrorOr 반환
- **목적**: 모든 레이어에서 일관된 에러 처리

### Repository 변경 대상
- `backend/src/repositories/Redis/RedisMessageRepository.cs`
- `backend/src/repositories/Redis/RedisChannelRepository.cs`
- `backend/src/repositories/Redis/RedisUserSessionRepository.cs`
- `backend/src/repositories/Redis/RedisRateLimitRepository.cs`

---

## Middleware 레이어 (Exception 최종 안전망)

### 유지되는 Exception 처리
- `backend/src/middleware/ErrorHandlingMiddleware.cs` - 예상치 못한 Exception 최종 안전망
- `backend/src/middleware/SessionValidationMiddleware.cs` - 미들웨어 자체 Exception 처리

---

## 작업 순서

1. **Task 1**: ErrorOr NuGet 패키지 설치
2. **Task 2**: Repository 인터페이스 및 구현체 ErrorOr 적용
3. **Task 3-13**: 서비스 레이어 리팩토링 (인터페이스 먼저, 구현체 나중)
4. **Task 14-20**: 컨트롤러 레이어 리팩토링
5. **Task 21**: 테스트 업데이트

### 컴파일 에러 방지 전략
- 인터페이스와 구현체를 함께 수정
- 한 번에 한 서비스씩 진행
- ErrorOr 네임스페이스 `using ErrorOr;` 추가 필수

### ErrorOr 주요 메서드
- `Error.Validation(description)` - 유효성 검사 에러
- `Error.NotFound(description)` - 리소스 없음
- `Error.Unauthorized(description)` - 권한 없음
- `Error.Conflict(description)` - 충돌 (중복, 레이트 리미트 등)
- `Error.Failure(description)` - 일반 실패 (인프라 에러 등)