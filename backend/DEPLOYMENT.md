# Taproom Deployment Guide

This guide provides comprehensive instructions for deploying the Taproom application in different environments using modern DevOps practices.

## Quick Start

### Prerequisites
- Docker and Docker Compose
- .NET 8.0 SDK (for local development)
- Redis server
- Git

### Local Development
```bash
# Clone the repository
git clone <repository-url>
cd taproom/backend

# Copy environment file
cp .env.example .env

# Start with Docker Compose
docker-compose up -d

# Or run locally with .NET
dotnet run
```

## Deployment Options

### 1. Docker Compose (Recommended for Small Scale)

#### Development Environment
```bash
# Start development environment
docker-compose up -d

# View logs
docker-compose logs -f taproom-backend

# Stop services
docker-compose down
```

#### Production Environment
```bash
# Start production environment
docker-compose -f docker-compose.prod.yml up -d

# Scale backend services
docker-compose -f docker-compose.prod.yml up -d --scale taproom-backend=3

# Enable monitoring
docker-compose -f docker-compose.prod.yml --profile monitoring up -d
```

### 2. Kubernetes (Recommended for Production)

#### Prerequisites
- Kubernetes cluster (AWS EKS, GKE, AKS, or on-premises)
- kubectl configured
- Helm (optional but recommended)

#### Deployment Steps
```bash
# Create namespace
kubectl apply -f k8s/namespace.yaml

# Apply ConfigMaps and Secrets
kubectl apply -f k8s/configmap.yaml
kubectl apply -f k8s/secret.yaml

# Deploy Redis
kubectl apply -f k8s/redis-deployment.yaml
kubectl apply -f k8s/redis-service.yaml

# Deploy Application
kubectl apply -f k8s/deployment.yaml
kubectl apply -f k8s/service.yaml

# Configure Ingress
kubectl apply -f k8s/ingress.yaml

# Set up Auto-scaling
kubectl apply -f k8s/hpa.yaml

# Apply Network Policies
kubectl apply -f k8s/network-policy.yaml
```

#### Verify Deployment
```bash
# Check pod status
kubectl get pods -n taproom-prod

# Check services
kubectl get services -n taproom-prod

# Check ingress
kubectl get ingress -n taproom-prod

# View logs
kubectl logs -f deployment/taproom-backend -n taproom-prod
```

### 3. Cloud-Specific Deployments

#### AWS EKS
```bash
# Update kubeconfig
aws eks update-kubeconfig --region us-west-2 --name taproom-prod

# Deploy using GitHub Actions
# Push to main branch to trigger automated deployment
```

#### Azure AKS
```bash
# Get AKS credentials
az aks get-credentials --resource-group taproom-rg --name taproom-aks

# Deploy manifests
kubectl apply -f k8s/
```

#### Google GKE
```bash
# Get cluster credentials
gcloud container clusters get-credentials taproom-gke --zone us-central1-a

# Deploy manifests
kubectl apply -f k8s/
```

## Configuration Management

### Environment Variables
All configuration is managed through environment variables. See `ENV_VARIABLES.md` for complete documentation.

#### Critical Production Variables
```bash
# Required for production
ASPNETCORE_ENVIRONMENT=Production
REDIS_PASSWORD=<strong-password>
Taproom__Security__EnableCorsRestrictions=true
Taproom__Security__AllowedOrigins__0=https://yourdomain.com
SSL_CERT_PATH=/etc/ssl/certs/taproom.crt
SSL_KEY_PATH=/etc/ssl/private/taproom.key
```

### Secrets Management

#### Kubernetes Secrets
```bash
# Create Redis password secret
kubectl create secret generic taproom-secrets \
  --from-literal=redis-password=your-secure-password \
  --namespace=taproom-prod

# Create TLS secret
kubectl create secret tls taproom-tls \
  --cert=path/to/tls.crt \
  --key=path/to/tls.key \
  --namespace=taproom-prod
```

#### Docker Secrets
```bash
# Create secrets
echo "your-redis-password" | docker secret create redis-password -
echo "your-jwt-secret" | docker secret create jwt-secret -
```

## Monitoring and Observability

### Health Checks
The application provides multiple health check endpoints:

- `/health` - Overall application health
- `/health/live` - Liveness probe (for Kubernetes)
- `/health/ready` - Readiness probe (for Kubernetes)

### Metrics and Monitoring
```bash
# Start monitoring stack
docker-compose -f docker-compose.prod.yml --profile monitoring up -d

# Access Grafana dashboard
open http://localhost:3000
# Default: admin / admin (change immediately)

# Access Prometheus
open http://localhost:9090
```

### Log Management
```bash
# View application logs
docker-compose logs -f taproom-backend

# In Kubernetes
kubectl logs -f deployment/taproom-backend -n taproom-prod

# Structured logging with Serilog
# Logs are written to:
# - Console (stdout)
# - File (logs/taproom-{date}.log)
# - External systems (if configured)
```

## Scaling

### Horizontal Scaling

#### Docker Compose
```bash
# Scale to 3 instances
docker-compose -f docker-compose.prod.yml up -d --scale taproom-backend=3
```

#### Kubernetes
```bash
# Manual scaling
kubectl scale deployment taproom-backend --replicas=5 -n taproom-prod

# Auto-scaling is configured via HPA
# Scales based on CPU (70%) and Memory (80%) utilization
# Min: 2 replicas, Max: 10 replicas
```

### Vertical Scaling
Update resource limits in deployment manifests:

```yaml
resources:
  requests:
    memory: "512Mi"
    cpu: "500m"
  limits:
    memory: "1Gi"
    cpu: "1000m"
```

## Security

### SSL/TLS Setup
```bash
# Generate self-signed certificate (development)
openssl req -x509 -newkey rsa:4096 -keyout taproom.key -out taproom.crt -days 365 -nodes

# Use Let's Encrypt for production
certbot certonly --webroot -w /var/www/html -d api.yourdomain.com
```

### Security Hardening
- Enable CORS restrictions in production
- Use strong Redis passwords
- Apply network policies in Kubernetes
- Regular security updates via CI/CD
- Container image vulnerability scanning

See `SECURITY.md` for complete security configuration.

## Backup and Recovery

### Redis Backup
```bash
# Manual backup
redis-cli --rdb /backup/dump.rdb

# Automated backup in Kubernetes
# Configured via CronJob in k8s/backup-cronjob.yaml
```

### Configuration Backup
All configuration is stored in Git and can be restored by re-applying manifests.

### Disaster Recovery
```bash
# Complete cluster restoration
kubectl apply -f k8s/

# Restore from backup
# 1. Restore Redis data
# 2. Redeploy application
# 3. Verify health checks
```

## CI/CD Pipeline

### GitHub Actions
The CI/CD pipeline automatically:

1. **Tests**: Runs unit and integration tests
2. **Security**: Performs security scanning
3. **Build**: Builds and pushes Docker images
4. **Deploy**: Deploys to staging/production
5. **Verify**: Runs post-deployment verification

### Pipeline Triggers
- **Push to main**: Deploy to production
- **Push to develop**: Deploy to staging
- **Pull requests**: Run tests and security scans

### Manual Deployment
```bash
# Build and push manually
docker build -t taproom-backend:latest .
docker tag taproom-backend:latest ghcr.io/yourusername/taproom-backend:latest
docker push ghcr.io/yourusername/taproom-backend:latest

# Deploy to Kubernetes
kubectl set image deployment/taproom-backend \
  taproom-backend=ghcr.io/yourusername/taproom-backend:latest \
  -n taproom-prod
```

## Troubleshooting

### Common Issues

#### Application Won't Start
```bash
# Check environment variables
kubectl describe pod <pod-name> -n taproom-prod

# Check logs
kubectl logs <pod-name> -n taproom-prod

# Check Redis connectivity
kubectl exec -it <backend-pod> -- redis-cli -h redis-service ping
```

#### High Memory Usage
```bash
# Check memory metrics
kubectl top pods -n taproom-prod

# Scale up resources
kubectl patch deployment taproom-backend -p '{"spec":{"template":{"spec":{"containers":[{"name":"taproom-backend","resources":{"limits":{"memory":"1Gi"}}}]}}}}' -n taproom-prod
```

#### Redis Connection Issues
```bash
# Check Redis status
kubectl get pods -l app=redis -n taproom-prod

# Test Redis connectivity
kubectl exec -it deployment/redis -- redis-cli ping

# Check Redis logs
kubectl logs deployment/redis -n taproom-prod
```

### Performance Tuning

#### Redis Optimization
```bash
# Monitor Redis performance
redis-cli --latency-history -h redis-service

# Optimize Redis configuration
# Edit k8s/configmap.yaml and update Redis settings
```

#### Application Optimization
- Enable response compression
- Implement connection pooling
- Use Redis pipelining for batch operations
- Monitor and optimize database queries

## Maintenance

### Regular Tasks
- **Weekly**: Update dependencies and base images
- **Monthly**: Security patches and vulnerability scans
- **Quarterly**: Performance review and optimization
- **Annually**: Disaster recovery testing

### Updates and Rollbacks
```bash
# Rolling update
kubectl rollout status deployment/taproom-backend -n taproom-prod

# Rollback to previous version
kubectl rollout undo deployment/taproom-backend -n taproom-prod

# Rollback to specific revision
kubectl rollout undo deployment/taproom-backend --to-revision=2 -n taproom-prod
```

## Support

### Documentation
- API Documentation: `/swagger` (development)
- Health Checks: `/health`
- Metrics: `/metrics` (if enabled)

### Monitoring Dashboards
- Grafana: http://localhost:3000
- Prometheus: http://localhost:9090
- Application: https://api.yourdomain.com/health

### Contact
- Technical Support: tech-support@yourdomain.com
- Security Issues: security@yourdomain.com
- Emergency: +1-XXX-XXX-XXXX