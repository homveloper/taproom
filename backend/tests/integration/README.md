# Quickstart Validation Tests

This directory contains comprehensive automated validation tests for all 6 quickstart scenarios as documented in `/specs/001-taproom/quickstart.md`.

## Overview

The `QuickstartValidationTests.cs` file implements automated tests that validate the complete user flows described in the quickstart guide:

1. **Scenario 1**: First-Time User Experience
2. **Scenario 2**: Send and Receive Messages
3. **Scenario 3**: Channel Creation and Switching
4. **Scenario 4**: Message History and Pagination
5. **Scenario 5**: Rate Limiting
6. **Scenario 6**: Session Persistence

Additionally, the tests include:
- Performance validation (message delivery <500ms, channel switching <1s)
- Concurrent user scenarios (10 users simultaneously)
- Redis data integrity validation
- Comprehensive test output and logging

## Prerequisites

### Required Software
- **.NET 8+ SDK** - Install from [dotnet.microsoft.com](https://dotnet.microsoft.com/download)
- **Docker Desktop** - Required for TestContainers Redis integration
  - Download from [docker.com](https://www.docker.com/products/docker-desktop)
  - Ensure Docker is running before executing tests

### Environment Setup
1. **Start Docker Desktop**
   ```bash
   # Verify Docker is running
   docker --version
   docker ps
   ```

2. **Restore dependencies**
   ```bash
   cd backend
   dotnet restore
   ```

## Running the Tests

### Run All Quickstart Validation Tests
```bash
# From the backend directory
dotnet test tests/Taproom.Tests.csproj --filter "FullyQualifiedName~QuickstartValidationTests" --logger "console;verbosity=detailed"
```

### Run Individual Scenarios
```bash
# Scenario 1: First-Time User Experience
dotnet test --filter "Scenario1_FirstTimeUserExperience"

# Scenario 2: Send and Receive Messages
dotnet test --filter "Scenario2_SendAndReceiveMessages"

# Scenario 3: Channel Creation and Switching
dotnet test --filter "Scenario3_ChannelCreationAndSwitching"

# Scenario 4: Message History and Pagination
dotnet test --filter "Scenario4_MessageHistoryAndPagination"

# Scenario 5: Rate Limiting
dotnet test --filter "Scenario5_RateLimiting"

# Scenario 6: Session Persistence
dotnet test --filter "Scenario6_SessionPersistence"

# Concurrent Users Test
dotnet test --filter "ConcurrentUsers_MultipleUsersInSameChannel"
```

### Run with Detailed Output
```bash
dotnet test tests/Taproom.Tests.csproj --filter "QuickstartValidationTests" --logger "console;verbosity=detailed" --verbosity normal
```

## Test Architecture

### TestContainers Integration
- Uses **TestContainers.Redis** to create isolated Redis instances
- Each test class gets a fresh Redis container
- Ensures realistic testing environment without external dependencies
- Automatically handles container lifecycle (start/stop/cleanup)

### WebApplicationFactory
- Creates full ASP.NET Core application instances for testing
- Configures test-specific services (Redis connection override)
- Enables full end-to-end HTTP testing
- Supports cookie-based session testing

### Performance Validation
- Measures actual execution times for key operations
- Validates message delivery < 500ms requirement
- Validates channel switching < 1s requirement
- Tests concurrent user scenarios

### Redis Data Integrity
- Validates all data stored correctly in Redis
- Checks Redis key naming conventions
- Verifies Redis Stream operations for messages
- Confirms user session management

## What Each Test Validates

### Scenario 1: First-Time User Experience
✅ User registration and redirect to chat interface
✅ Automatic placement in #general channel
✅ Session creation and storage in Redis
✅ User added to channel user set

### Scenario 2: Send and Receive Messages
✅ Real-time message sending and receiving
✅ Message delivery within 500ms performance limit
✅ Message history visibility for new users
✅ Proper message storage in Redis Streams
✅ Message format and metadata validation

### Scenario 3: Channel Creation and Switching
✅ New channel creation functionality
✅ Channel switching within 1s performance limit
✅ User movement between channels
✅ Channel list updates
✅ Redis channel data management

### Scenario 4: Message History and Pagination
✅ Sending 55+ messages for pagination testing
✅ Default page size (50 messages) enforcement
✅ Chronological message ordering
✅ Pagination with "before" parameter
✅ Message count validation in Redis

### Scenario 5: Rate Limiting
✅ Rate limit enforcement (5 messages per 10 seconds)
✅ Proper HTTP 429 responses for exceeded limits
✅ Rate limit reset after time window
✅ Rate limit data storage in Redis

### Scenario 6: Session Persistence
✅ Session persistence across browser "restarts"
✅ Automatic user re-authentication
✅ Channel state restoration
✅ Message history accessibility
✅ Session data maintained in Redis

### Concurrent Users Test
✅ 10 simultaneous users in same channel
✅ All users can send and receive messages
✅ Message ordering and delivery integrity
✅ Redis data consistency under load

## Expected Test Output

When tests run successfully, you'll see detailed output like:

```
=== SCENARIO 1: First-Time User Experience ===
Step 1: Navigate to home page
Step 2: Join chat as 'TestUser1'
Step 3: Verify placement in #general channel
✅ Scenario 1 completed in 245ms
✅ User automatically placed in #general channel
✅ Session persisted in Redis
✅ User added to channel user set

=== SCENARIO 2: Send and Receive Messages ===
Step 1: User 'TestUser1' joins
Step 2: User 'TestUser1' sends message: 'Hello everyone!'
Message delivery time: 127ms
Step 3: User 'TestUser2' joins and checks message history
✅ User2 can see User1's message history
Step 4: User 'TestUser2' sends message: 'Hi there!'
✅ Scenario 2 completed successfully
✅ Messages appear immediately with delivery time < 500ms
✅ Message history visible to new users
✅ Both users in same channel can exchange messages
✅ Messages stored correctly in Redis Stream
```

## Troubleshooting

### Docker Not Running
```
Error: Docker is either not running or misconfigured
```
**Solution**: Start Docker Desktop and ensure it's running properly.

### Port Conflicts
```
Error: Port 6379 already in use
```
**Solution**: TestContainers automatically selects available ports. If you have a local Redis running, it won't conflict.

### Test Timeouts
```
Error: Test exceeded timeout
```
**Solution**: Some tests are designed to be thorough. Increase timeout if needed:
```bash
dotnet test --blame-hang-timeout 5m
```

### Redis Connection Issues
If you see Redis connection errors:
1. Verify Docker is running: `docker ps`
2. Check container logs: `docker logs <container-id>`
3. Restart Docker Desktop if needed

### Performance Test Failures
If performance tests fail:
- Tests are run on containerized Redis, which may be slower than native
- Performance thresholds are realistic for production but may vary by system
- Check system resources (CPU, memory) during test execution

## Integration with CI/CD

These tests are designed to run in CI/CD environments:

### GitHub Actions Example
```yaml
- name: Start Docker
  run: docker --version

- name: Run Integration Tests
  run: dotnet test tests/Taproom.Tests.csproj --filter "QuickstartValidationTests" --logger trx --results-directory TestResults

- name: Publish Test Results
  uses: dorny/test-reporter@v1
  if: success() || failure()
  with:
    name: Quickstart Validation Tests
    path: TestResults/*.trx
    reporter: dotnet-trx
```

### Test Categories
Tests are organized by category for selective execution:
- `Integration` - Full application integration tests
- `Performance` - Performance and load testing
- `Unit` - Individual component tests

## Maintenance

### Updating Test Data
- Modify test constants at the top of `QuickstartValidationTests.cs`
- Update performance thresholds if requirements change
- Add new scenarios by following existing patterns

### Adding New Validations
1. Create new test method following naming convention: `ScenarioN_Description_ShouldExpectedBehavior`
2. Use existing helper methods for common operations
3. Add comprehensive assertions and logging
4. Update this README with new scenario description

## Success Criteria

All tests must pass to validate quickstart functionality:
- ✅ All 6 scenarios execute without errors
- ✅ Performance requirements met (message delivery <500ms, channel switching <1s)
- ✅ Concurrent user support validated
- ✅ Redis data integrity confirmed
- ✅ Session persistence working correctly

These tests ensure the Taproom application meets all functional requirements before production deployment.