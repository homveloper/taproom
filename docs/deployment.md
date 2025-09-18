# Deployment Guide

## Production Deployment Options

### 1. Docker Deployment (Recommended)

#### Single Container Setup
```bash
# Build production image
docker build -t taproom:latest -f backend/Dockerfile backend/

# Run with external Redis
docker run -d \
  --name taproom-app \
  -p 8080:8080 \
  -e REDIS_CONNECTION_STRING="redis-host:6379" \
  -e ASPNETCORE_ENVIRONMENT=Production \
  taproom:latest
```

#### Docker Compose (Development/Testing)
```yaml
# docker-compose.prod.yml
version: '3.8'

services:
  app:
    build:
      context: ./backend
      dockerfile: Dockerfile
    ports:
      - "8080:8080"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - REDIS_CONNECTION_STRING=redis:6379
    depends_on:
      - redis
    restart: unless-stopped

  redis:
    image: redis:7-alpine
    ports:
      - "6379:6379"
    volumes:
      - redis-data:/data
    command: redis-server --appendonly yes
    restart: unless-stopped

volumes:
  redis-data:
```

```bash
# Deploy with compose
docker-compose -f docker-compose.prod.yml up -d

# Scale application instances
docker-compose -f docker-compose.prod.yml up -d --scale app=3
```

### 2. Kubernetes Deployment

#### Namespace and ConfigMap
```yaml
# k8s/namespace.yaml
apiVersion: v1
kind: Namespace
metadata:
  name: taproom

---
# k8s/configmap.yaml
apiVersion: v1
kind: ConfigMap
metadata:
  name: taproom-config
  namespace: taproom
data:
  ASPNETCORE_ENVIRONMENT: "Production"
  REDIS_CONNECTION_STRING: "redis-service:6379"
  MAX_USERS_PER_CHANNEL: "50"
  MAX_CONCURRENT_USERS: "100"
```

#### Application Deployment
```yaml
# k8s/deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: taproom-app
  namespace: taproom
spec:
  replicas: 3
  selector:
    matchLabels:
      app: taproom
  template:
    metadata:
      labels:
        app: taproom
    spec:
      containers:
      - name: taproom
        image: taproom:latest
        ports:
        - containerPort: 8080
        envFrom:
        - configMapRef:
            name: taproom-config
        - secretRef:
            name: taproom-secrets
        resources:
          requests:
            memory: "256Mi"
            cpu: "250m"
          limits:
            memory: "512Mi"
            cpu: "500m"
        livenessProbe:
          httpGet:
            path: /health
            port: 8080
          initialDelaySeconds: 30
          periodSeconds: 10
        readinessProbe:
          httpGet:
            path: /health/ready
            port: 8080
          initialDelaySeconds: 5
          periodSeconds: 5
```

#### Service and Ingress
```yaml
# k8s/service.yaml
apiVersion: v1
kind: Service
metadata:
  name: taproom-service
  namespace: taproom
spec:
  selector:
    app: taproom
  ports:
  - port: 80
    targetPort: 8080
  type: ClusterIP

---
# k8s/ingress.yaml
apiVersion: networking.k8s.io/v1
kind: Ingress
metadata:
  name: taproom-ingress
  namespace: taproom
  annotations:
    nginx.ingress.kubernetes.io/rewrite-target: /
    nginx.ingress.kubernetes.io/ssl-redirect: "true"
spec:
  tls:
  - hosts:
    - your-domain.com
    secretName: taproom-tls
  rules:
  - host: your-domain.com
    http:
      paths:
      - path: /
        pathType: Prefix
        backend:
          service:
            name: taproom-service
            port:
              number: 80
```

#### Redis Deployment
```yaml
# k8s/redis-deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: redis
  namespace: taproom
spec:
  replicas: 1
  selector:
    matchLabels:
      app: redis
  template:
    metadata:
      labels:
        app: redis
    spec:
      containers:
      - name: redis
        image: redis:7-alpine
        ports:
        - containerPort: 6379
        volumeMounts:
        - name: redis-storage
          mountPath: /data
        command: ["redis-server", "--appendonly", "yes"]
      volumes:
      - name: redis-storage
        persistentVolumeClaim:
          claimName: redis-pvc

---
# k8s/redis-service.yaml
apiVersion: v1
kind: Service
metadata:
  name: redis-service
  namespace: taproom
spec:
  selector:
    app: redis
  ports:
  - port: 6379
    targetPort: 6379
```

#### Deploy to Kubernetes
```bash
# Apply all configurations
kubectl apply -f k8s/

# Check deployment status
kubectl get pods -n taproom
kubectl get services -n taproom

# Scale deployment
kubectl scale deployment taproom-app --replicas=5 -n taproom

# View logs
kubectl logs -f deployment/taproom-app -n taproom
```

### 3. Cloud Platform Deployment

#### Azure Container Apps
```bash
# Create resource group
az group create --name taproom-rg --location eastus

# Create container app environment
az containerapp env create \
  --name taproom-env \
  --resource-group taproom-rg \
  --location eastus

# Deploy application
az containerapp create \
  --name taproom-app \
  --resource-group taproom-rg \
  --environment taproom-env \
  --image taproom:latest \
  --target-port 8080 \
  --env-vars REDIS_CONNECTION_STRING=redis-connection-string \
  --min-replicas 1 \
  --max-replicas 10
```

#### AWS ECS/Fargate
```json
{
  "family": "taproom-task",
  "networkMode": "awsvpc",
  "requiresCompatibilities": ["FARGATE"],
  "cpu": "256",
  "memory": "512",
  "executionRoleArn": "arn:aws:iam::account:role/ecsTaskExecutionRole",
  "containerDefinitions": [
    {
      "name": "taproom",
      "image": "taproom:latest",
      "portMappings": [
        {
          "containerPort": 8080,
          "protocol": "tcp"
        }
      ],
      "environment": [
        {
          "name": "ASPNETCORE_ENVIRONMENT",
          "value": "Production"
        },
        {
          "name": "REDIS_CONNECTION_STRING",
          "value": "elasticache-endpoint:6379"
        }
      ],
      "logConfiguration": {
        "logDriver": "awslogs",
        "options": {
          "awslogs-group": "/ecs/taproom",
          "awslogs-region": "us-east-1",
          "awslogs-stream-prefix": "ecs"
        }
      }
    }
  ]
}
```

## Production Configuration

### 1. Environment Variables

#### Required Settings
```bash
# Application
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:8080

# Redis
REDIS_CONNECTION_STRING=redis-cluster-endpoint:6379
REDIS_PASSWORD=secure-password
REDIS_DATABASE=0

# Session Configuration
SESSION_TIMEOUT_DAYS=7
SESSION_COOKIE_NAME=TaproomSession
SESSION_COOKIE_SECURE=true

# Rate Limiting
MESSAGE_RATE_LIMIT=5
MESSAGE_RATE_WINDOW_SECONDS=10
DUPLICATE_MESSAGE_LIMIT=3
DUPLICATE_MESSAGE_WINDOW_SECONDS=60

# Performance
MAX_USERS_PER_CHANNEL=50
MAX_CONCURRENT_USERS=100
MESSAGE_TTL_DAYS=30

# Security
ALLOWED_HOSTS=your-domain.com,api.your-domain.com
CORS_ALLOWED_ORIGINS=https://your-domain.com
```

#### Optional Settings
```bash
# Logging
SERILOG_MINIMUM_LEVEL=Information
LOG_TO_FILE=true
LOG_FILE_PATH=/app/logs/taproom.log

# Monitoring
HEALTH_CHECK_INTERVAL_SECONDS=30
METRICS_ENABLED=true
PROMETHEUS_ENDPOINT=/metrics

# Performance Tuning
REDIS_CONNECTION_POOL_SIZE=10
HTTP_CLIENT_TIMEOUT_SECONDS=30
SSE_HEARTBEAT_INTERVAL_SECONDS=30
```

### 2. Production appsettings.json
```json
{
  "ConnectionStrings": {
    "Redis": "#{REDIS_CONNECTION_STRING}#"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "System": "Warning"
    }
  },
  "AllowedHosts": "#{ALLOWED_HOSTS}#",
  "RateLimiting": {
    "MessageRateLimit": "#{MESSAGE_RATE_LIMIT}#",
    "MessageRateWindow": "#{MESSAGE_RATE_WINDOW_SECONDS}#",
    "DuplicateMessageLimit": "#{DUPLICATE_MESSAGE_LIMIT}#",
    "DuplicateMessageWindow": "#{DUPLICATE_MESSAGE_WINDOW_SECONDS}#"
  },
  "Performance": {
    "MaxUsersPerChannel": "#{MAX_USERS_PER_CHANNEL}#",
    "MaxConcurrentUsers": "#{MAX_CONCURRENT_USERS}#",
    "MessageTtlDays": "#{MESSAGE_TTL_DAYS}#"
  },
  "HealthChecks": {
    "Enabled": true,
    "IntervalSeconds": 30
  }
}
```

## Database Setup

### 1. Redis Production Configuration

#### Redis Cluster Setup
```bash
# Redis cluster with 6 nodes (3 masters, 3 replicas)
redis-cli --cluster create \
  redis-node1:6379 \
  redis-node2:6379 \
  redis-node3:6379 \
  redis-node4:6379 \
  redis-node5:6379 \
  redis-node6:6379 \
  --cluster-replicas 1
```

#### Redis Configuration (redis.conf)
```conf
# Network
bind 0.0.0.0
port 6379
protected-mode yes
requirepass your-secure-password

# Persistence
save 900 1
save 300 10
save 60 10000
appendonly yes
appendfsync everysec

# Memory Management
maxmemory 2gb
maxmemory-policy allkeys-lru

# Security
rename-command FLUSHDB ""
rename-command FLUSHALL ""
rename-command CONFIG ""

# Performance
tcp-keepalive 300
timeout 300
```

#### Managed Redis Services

**AWS ElastiCache:**
```bash
# Create Redis cluster
aws elasticache create-replication-group \
  --replication-group-id taproom-redis \
  --description "Taproom Redis Cluster" \
  --num-cache-clusters 3 \
  --cache-node-type cache.r6g.large \
  --engine redis \
  --engine-version 7.0 \
  --parameter-group-name default.redis7 \
  --port 6379 \
  --security-group-ids sg-12345678
```

**Azure Cache for Redis:**
```bash
# Create Redis instance
az redis create \
  --name taproom-redis \
  --resource-group taproom-rg \
  --location eastus \
  --sku Premium \
  --vm-size P1 \
  --enable-non-ssl-port
```

### 2. Data Migration and Backup

#### Backup Strategy
```bash
# Redis backup script
#!/bin/bash
DATE=$(date +%Y%m%d_%H%M%S)
BACKUP_FILE="taproom_backup_${DATE}.rdb"

# Create backup
redis-cli --rdb ${BACKUP_FILE}

# Upload to cloud storage
aws s3 cp ${BACKUP_FILE} s3://taproom-backups/
```

#### Data Migration
```bash
# Export data from old instance
redis-cli --scan --pattern "channel:*" | xargs redis-cli dump

# Import to new instance
cat backup.txt | redis-cli --pipe
```

## Monitoring and Observability

### 1. Health Checks and Metrics

#### Health Check Endpoints
```csharp
// Configure health checks
builder.Services.AddHealthChecks()
    .AddCheck<RedisHealthCheck>("redis")
    .AddCheck<ApplicationHealthCheck>("application")
    .AddCheck<MemoryHealthCheck>("memory");

// Health check responses
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});
```

#### Prometheus Metrics
```bash
# Metrics exposed at /metrics endpoint
# Example metrics:
taproom_active_connections_total{channel="general"} 25
taproom_messages_sent_total{channel="general"} 1500
taproom_message_delivery_duration_seconds{quantile="0.95"} 0.45
taproom_redis_operations_total{operation="xadd",status="success"} 1200
```

### 2. Logging Configuration

#### Structured Logging with Serilog
```json
{
  "Serilog": {
    "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.File"],
    "MinimumLevel": "Information",
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      },
      {
        "Name": "File",
        "Args": {
          "path": "/app/logs/taproom-.log",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 7,
          "outputTemplate": "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      }
    ],
    "Enrich": ["FromLogContext", "WithMachineName", "WithThreadId"]
  }
}
```

#### Log Aggregation (ELK Stack)
```yaml
# docker-compose.monitoring.yml
version: '3.8'

services:
  elasticsearch:
    image: docker.elastic.co/elasticsearch/elasticsearch:8.5.0
    environment:
      - discovery.type=single-node
      - xpack.security.enabled=false
    ports:
      - "9200:9200"

  logstash:
    image: docker.elastic.co/logstash/logstash:8.5.0
    volumes:
      - ./logstash.conf:/usr/share/logstash/pipeline/logstash.conf
    ports:
      - "5000:5000"

  kibana:
    image: docker.elastic.co/kibana/kibana:8.5.0
    environment:
      - ELASTICSEARCH_HOSTS=http://elasticsearch:9200
    ports:
      - "5601:5601"
```

### 3. Alerting and Monitoring

#### Grafana Dashboard
```json
{
  "dashboard": {
    "title": "Taproom Monitoring",
    "panels": [
      {
        "title": "Active Connections",
        "type": "stat",
        "targets": [
          {
            "expr": "sum(taproom_active_connections_total)"
          }
        ]
      },
      {
        "title": "Message Throughput",
        "type": "graph",
        "targets": [
          {
            "expr": "rate(taproom_messages_sent_total[5m])"
          }
        ]
      }
    ]
  }
}
```

#### Alert Rules
```yaml
# alert_rules.yml
groups:
- name: taproom
  rules:
  - alert: HighErrorRate
    expr: rate(taproom_errors_total[5m]) > 0.1
    for: 5m
    labels:
      severity: warning
    annotations:
      summary: "High error rate in Taproom application"

  - alert: RedisConnectionDown
    expr: up{job="redis"} == 0
    for: 1m
    labels:
      severity: critical
    annotations:
      summary: "Redis connection is down"

  - alert: HighMemoryUsage
    expr: taproom_memory_usage_bytes / taproom_memory_limit_bytes > 0.9
    for: 10m
    labels:
      severity: warning
    annotations:
      summary: "High memory usage in Taproom application"
```

## Security Considerations

### 1. SSL/TLS Configuration

#### Nginx Reverse Proxy
```nginx
server {
    listen 443 ssl http2;
    server_name your-domain.com;

    ssl_certificate /etc/ssl/certs/your-domain.com.crt;
    ssl_certificate_key /etc/ssl/private/your-domain.com.key;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_ciphers ECDHE-RSA-AES256-GCM-SHA512:DHE-RSA-AES256-GCM-SHA512;

    location / {
        proxy_pass http://taproom-backend;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }

    location /api/stream/ {
        proxy_pass http://taproom-backend;
        proxy_set_header Host $host;
        proxy_set_header Connection '';
        proxy_http_version 1.1;
        chunked_transfer_encoding off;
        proxy_buffering off;
        proxy_cache off;
    }
}
```

### 2. Security Headers
```csharp
// Configure security headers
app.UseSecurityHeaders(options =>
{
    options.AddDefaultSecurePolicy()
           .AddStrictTransportSecurity(maxAge: TimeSpan.FromDays(365))
           .AddContentTypeOptions()
           .AddFrameOptions(XFrameOptionsPolicy.Deny)
           .AddXssProtection()
           .AddReferrerPolicy(ReferrerPolicy.StrictOriginWhenCrossOrigin);
});
```

### 3. Rate Limiting and DDoS Protection
```csharp
// Enhanced rate limiting
services.AddRateLimiter(options =>
{
    options.AddPolicy("api", httpContext =>
        RateLimitPartition.CreateFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString(),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1)
            }));
});
```

## Performance Optimization

### 1. Caching Strategy
```csharp
// Redis caching configuration
services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = connectionString;
    options.InstanceName = "Taproom";
});

// Application-level caching
services.AddMemoryCache(options =>
{
    options.SizeLimit = 1000;
    options.CompactionPercentage = 0.25;
});
```

### 2. Connection Pooling
```csharp
// Redis connection pooling
services.AddSingleton<IConnectionMultiplexer>(provider =>
{
    var options = ConfigurationOptions.Parse(connectionString);
    options.ConnectRetry = 3;
    options.ConnectTimeout = 5000;
    options.SyncTimeout = 5000;
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});
```

### 3. Load Balancing
```yaml
# HAProxy configuration
backend taproom_backend
    balance roundrobin
    option httpchk GET /health
    server app1 taproom-app1:8080 check
    server app2 taproom-app2:8080 check
    server app3 taproom-app3:8080 check
```

## Troubleshooting Production Issues

### 1. Common Issues and Solutions

#### High Memory Usage
```bash
# Check memory usage
docker stats taproom-app

# Analyze memory dump
dotnet-dump collect -p $(pgrep dotnet)
dotnet-dump analyze memory.dump
```

#### Redis Connection Issues
```bash
# Check Redis connectivity
redis-cli -h redis-host -p 6379 ping

# Monitor Redis performance
redis-cli -h redis-host -p 6379 --latency-history

# Check Redis memory usage
redis-cli -h redis-host -p 6379 info memory
```

#### SSL/TLS Issues
```bash
# Test SSL certificate
openssl s_client -connect your-domain.com:443 -servername your-domain.com

# Check certificate expiration
echo | openssl s_client -connect your-domain.com:443 2>/dev/null | openssl x509 -noout -dates
```

### 2. Emergency Procedures

#### Scale Up Quickly
```bash
# Kubernetes
kubectl scale deployment taproom-app --replicas=10 -n taproom

# Docker Swarm
docker service scale taproom_app=10

# Docker Compose
docker-compose -f docker-compose.prod.yml up -d --scale app=10
```

#### Emergency Maintenance Mode
```nginx
# Nginx maintenance mode
location / {
    return 503 "Service temporarily unavailable";
}
```

#### Data Recovery
```bash
# Restore from backup
redis-cli --rdb backup.rdb
redis-cli < backup.txt
```