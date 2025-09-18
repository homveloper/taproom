# Environment Variables Documentation

This document describes all environment variables used in the Taproom application for different deployment scenarios.

## Core Application Settings

### ASP.NET Core Configuration
- `ASPNETCORE_ENVIRONMENT`: Application environment (Development, Staging, Production)
- `ASPNETCORE_URLS`: URLs the application listens on (default: http://+:8080)
- `ASPNETCORE_HTTP_PORTS`: HTTP ports to listen on
- `ASPNETCORE_HTTPS_PORTS`: HTTPS ports to listen on

### Database Configuration
- `ConnectionStrings__Redis`: Redis connection string (default: localhost:6379)
- `REDIS_CONNECTION_STRING`: Alternative Redis connection string for production
- `REDIS_PASSWORD`: Redis authentication password (production only)

## Taproom Application Settings

### User Limits
- `Taproom__MaxConcurrentUsers`: Maximum concurrent users across all channels (default: 100)
- `Taproom__MaxUsersPerChannel`: Maximum users per individual channel (default: 50)
- `MAX_CONCURRENT_USERS`: Docker environment alias for MaxConcurrentUsers
- `MAX_USERS_PER_CHANNEL`: Docker environment alias for MaxUsersPerChannel

### Message Configuration
- `Taproom__MessageRetentionDays`: Days to retain messages in Redis (default: 30)
- `MESSAGE_RETENTION_DAYS`: Docker environment alias for MessageRetentionDays

### Rate Limiting
- `Taproom__RateLimiting__MessagesPerWindow`: Messages allowed per time window (default: 5)
- `Taproom__RateLimiting__WindowSizeSeconds`: Rate limiting window size in seconds (default: 10)
- `Taproom__RateLimiting__DuplicatePreventionWindowSeconds`: Duplicate message prevention window (default: 60)
- `Taproom__RateLimiting__MaxDuplicateMessagesInWindow`: Max duplicate messages allowed (default: 3)
- `RATE_LIMIT_MESSAGES`: Docker environment alias for MessagesPerWindow
- `RATE_LIMIT_WINDOW`: Docker environment alias for WindowSizeSeconds

### Security Settings
- `Taproom__Security__EnableCorsRestrictions`: Enable CORS restrictions in production (default: true)
- `Taproom__Security__AllowedOrigins__0`: First allowed CORS origin
- `Taproom__Security__AllowedOrigins__1`: Second allowed CORS origin (add more as needed)
- `Taproom__Security__RequireHttps`: Require HTTPS in production (default: true)
- `Taproom__Security__MaxRequestBodySize`: Maximum request body size in bytes (default: 32768)
- `Taproom__Security__RequestTimeoutSeconds`: Request timeout in seconds (default: 30)

### Performance Settings
- `Taproom__Performance__RedisCommandTimeoutSeconds`: Redis command timeout (default: 5)
- `Taproom__Performance__RedisConnectTimeoutSeconds`: Redis connection timeout (default: 10)
- `Taproom__Performance__MaxConnectionsPerEndpoint`: Max Redis connections (default: 10)
- `Taproom__Performance__MessageBatchSize`: Message batch size for operations (default: 100)

### Monitoring Settings
- `Taproom__Monitoring__EnableMetrics`: Enable metrics collection (default: true)
- `Taproom__Monitoring__MetricsEndpoint`: Metrics endpoint path (default: /metrics)
- `Taproom__Monitoring__EnableDetailedHealthChecks`: Enable detailed health checks (default: true)
- `Taproom__Monitoring__HealthCheckTimeoutSeconds`: Health check timeout (default: 10)

## Logging Configuration

### Serilog Settings
- `Serilog__MinimumLevel__Default`: Default log level (Information, Warning, Error, etc.)
- `Serilog__MinimumLevel__Override__Microsoft`: Log level for Microsoft components
- `Serilog__MinimumLevel__Override__System`: Log level for System components
- `LOG_CONNECTION_STRING`: External log storage connection string (optional)

## Docker Compose Specific

### Development Environment (.env file)
```bash
COMPOSE_PROJECT_NAME=taproom
ASPNETCORE_ENVIRONMENT=Development
REDIS_CONNECTION_STRING=redis:6379
```

### Production Environment (.env.prod file)
```bash
COMPOSE_PROJECT_NAME=taproom-prod
ASPNETCORE_ENVIRONMENT=Production
REDIS_CONNECTION_STRING=redis:6379
REDIS_PASSWORD=your-secure-redis-password
MAX_CONCURRENT_USERS=200
MAX_USERS_PER_CHANNEL=100
MESSAGE_RETENTION_DAYS=30
RATE_LIMIT_MESSAGES=5
RATE_LIMIT_WINDOW=10
LOG_CONNECTION_STRING=your-log-storage-connection
GRAFANA_PASSWORD=your-secure-grafana-password
```

## Kubernetes Specific

### ConfigMap Variables
- Applied via ConfigMaps for non-sensitive configuration
- See k8s/configmap.yaml for complete list

### Secret Variables
- Applied via Secrets for sensitive configuration
- `REDIS_PASSWORD`: Redis authentication password
- `LOG_CONNECTION_STRING`: External logging connection string
- `JWT_SECRET_KEY`: JWT signing key (if authentication is added)

## Health Check Configuration

### Health Check Settings
- `HealthChecks__Redis__ConnectionString`: Redis connection for health checks
- `HealthChecks__Redis__TimeoutSeconds`: Health check timeout (default: 5)

## Monitoring and Observability

### Prometheus Configuration
- `PROMETHEUS_PORT`: Prometheus metrics port (default: 9090)
- `PROMETHEUS_SCRAPE_INTERVAL`: Scrape interval for metrics collection

### Grafana Configuration
- `GRAFANA_PASSWORD`: Grafana admin password
- `GRAFANA_PORT`: Grafana web interface port (default: 3000)

## SSL/TLS Configuration

### Certificate Settings (Production)
- `SSL_CERT_PATH`: Path to SSL certificate file
- `SSL_KEY_PATH`: Path to SSL private key file
- `SSL_CA_PATH`: Path to CA certificate file

## Example Environment Files

### Development (.env)
```bash
ASPNETCORE_ENVIRONMENT=Development
REDIS_CONNECTION_STRING=localhost:6379
MAX_CONCURRENT_USERS=50
MAX_USERS_PER_CHANNEL=25
```

### Production (.env.prod)
```bash
ASPNETCORE_ENVIRONMENT=Production
REDIS_CONNECTION_STRING=redis-cluster:6379
REDIS_PASSWORD=super-secure-password-here
MAX_CONCURRENT_USERS=500
MAX_USERS_PER_CHANNEL=100
MESSAGE_RETENTION_DAYS=90
GRAFANA_PASSWORD=another-secure-password
SSL_CERT_PATH=/etc/ssl/certs/taproom.crt
SSL_KEY_PATH=/etc/ssl/private/taproom.key
```

## Security Best Practices

1. **Never commit .env files** containing production passwords to version control
2. **Use strong passwords** for Redis and Grafana in production
3. **Enable CORS restrictions** in production environments
4. **Use HTTPS** in production environments
5. **Limit Redis command access** using Redis ACLs in production
6. **Rotate passwords regularly** in production environments
7. **Use container orchestration secrets** (Kubernetes Secrets, Docker Swarm Secrets) for sensitive values

## Validation

The application validates environment variables on startup and will fail to start if required variables are missing or invalid. Check the application logs for specific validation errors.