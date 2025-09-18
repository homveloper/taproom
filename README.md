# Taproom - 실시간 채팅 API

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet)
![C#](https://img.shields.io/badge/C%23-12-239120?style=flat-square&logo=c-sharp)
![Redis](https://img.shields.io/badge/Redis-7.0-DC382D?style=flat-square&logo=redis)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-8.0-512BD4?style=flat-square&logo=dotnet)
![HTMX](https://img.shields.io/badge/HTMX-1.9-3366CC?style=flat-square&logo=htmx)

ASP.NET Core로 구축된 Redis 기반의 실시간 채팅 API입니다. 다중 채팅 채널과 Server-Sent Events를 통한 실시간 메시징을 지원합니다.

## MVP 기능

- **실시간 메시징**: Server-Sent Events를 통한 즉시 메시지 송수신
- **다중 채널 지원**: 여러 채팅 채널 생성 및 참여
- **메시지 히스토리**: 페이지네이션을 통한 메시지 이력 조회
- **사용자 접속 상태**: 채널 입장/퇴장 사용자 추적

## 기술 스택

### 서버 사이드
- **ASP.NET Core 8+**: 웹 프레임워크 및 REST API 호스팅
- **C# 12**: ErrorOr 패턴을 사용한 명시적 에러 처리가 적용된 주 개발 언어
- **Redis 7+**: 주 데이터 저장소
  - Streams: 메시지 히스토리 및 실시간 전달용
  - Sets: 사용자 접속 상태 추적용
  - Hashes: 세션 관리 및 메타데이터용
- **Serilog**: JSON 출력을 지원하는 구조화된 로깅

### 클라이언트 사이드
- **Server-Sent Events (SSE)**: JSON-RPC 2.0 형식의 실시간 업데이트
- **REST API**: 표준 작업을 위한 HTTP/HTTPS 엔드포인트
- **HTMX**: JavaScript 없는 동적 웹 상호작용 (권장)
- **Alpine.js**: 경량 클라이언트 사이드 상태 관리 (선택사항)
- **Tailwind CSS**: UI 스타일링을 위한 유틸리티 우선 CSS 프레임워크

## 문서

### 📚 핵심 문서
- **[API 레퍼런스](docs/api-reference.md)** - 예제가 포함된 완전한 API 엔드포인트 문서
- **[아키텍처 가이드](docs/architecture.md)** - 시스템 설계, 데이터 플로우, Redis 구조
- **[개발 가이드](docs/development-guide.md)** - 설정, 구성, 개발 워크플로우

### 🚀 배포 및 운영
- **[배포 가이드](docs/deployment.md)** - Docker, Kubernetes, 클라우드 배포
- **[통합 가이드](docs/integration-guide.md)** - HTMX, JavaScript, 테스트 예제
