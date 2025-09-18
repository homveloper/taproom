# Taproom Backend - Deployment Configuration

This directory contains comprehensive deployment configuration for the Taproom real-time chat application backend. The deployment supports modern DevOps practices including containerization, orchestration, monitoring, and security.

## 🚀 Quick Start

### Local Development
```bash
# Copy environment variables
cp .env.example .env

# Start development environment
make dev
# OR
docker-compose up -d

# Application available at: http://localhost:5000
```

### Production Deployment
```bash
# Build and deploy to production
make deploy

# Or step by step:
make docker-build
make docker-push
make k8s-deploy
```

## 📁 File Structure

### Docker Configuration
- **`Dockerfile`** - Multi-stage production container build
- **`.dockerignore`** - Optimized Docker build context
- **`docker-compose.yml`** - Development environment
- **`docker-compose.prod.yml`** - Production environment with monitoring

### Kubernetes Manifests (`k8s/`)
- **`namespace.yaml`** - Isolated namespace for production
- **`deployment.yaml`** - Application deployment with auto-scaling
- **`service.yaml`** - Internal service discovery
- **`ingress.yaml`** - External traffic routing with SSL
- **`configmap.yaml`** - Non-sensitive configuration
- **`secret.yaml`** - Sensitive configuration (passwords, keys)
- **`redis-*.yaml`** - Redis database deployment
- **`hpa.yaml`** - Horizontal Pod Autoscaler
- **`network-policy.yaml`** - Network security policies

### Configuration Files
- **`appsettings.Production.json`** - Production app settings
- **`redis.conf`** - Redis development configuration
- **`redis.prod.conf`** - Redis production configuration (hardened)

### CI/CD Pipeline (`.github/workflows/`)
- **`ci-cd.yml`** - Complete CI/CD pipeline
- **`security.yml`** - Security scanning automation

### Monitoring (`monitoring/`)
- **`prometheus.yml`** - Metrics collection configuration
- **`alert_rules.yml`** - Alerting rules
- **`grafana/`** - Dashboard and data source configuration

### Security & Documentation
- **`SECURITY.md`** - Comprehensive security guide
- **`ENV_VARIABLES.md`** - Environment variable documentation
- **`DEPLOYMENT.md`** - Detailed deployment guide
- **`.env.example`** - Environment variable template

### Utilities
- **`Makefile`** - Development and deployment commands
- **`nginx/nginx.conf`** - Reverse proxy configuration

## 🛠 Technology Stack

### Core Technologies
- **Backend**: ASP.NET Core 8.0, C#
- **Database**: Redis (with Streams for messaging)
- **Containerization**: Docker, Docker Compose
- **Orchestration**: Kubernetes
- **Reverse Proxy**: Nginx
- **Monitoring**: Prometheus, Grafana
- **Logging**: Serilog

### Deployment Technologies
- **CI/CD**: GitHub Actions
- **Container Registry**: GitHub Container Registry (GHCR)
- **Cloud Platforms**: AWS EKS, Azure AKS, Google GKE
- **Security Scanning**: Trivy, CodeQL

## 🔧 Features

### Production-Ready Features
- ✅ **Auto-scaling**: Horizontal Pod Autoscaler based on CPU/Memory
- ✅ **Health Checks**: Liveness and readiness probes
- ✅ **Security**: Network policies, non-root containers, secrets management
- ✅ **Monitoring**: Prometheus metrics, Grafana dashboards, alerting
- ✅ **SSL/TLS**: Automated certificate management
- ✅ **Rate Limiting**: API and connection limits
- ✅ **Logging**: Structured logging with retention policies
- ✅ **Backup**: Redis persistence and backup strategies

### DevOps Features
- ✅ **Infrastructure as Code**: Complete Kubernetes manifests
- ✅ **GitOps**: Git-based configuration management
- ✅ **CI/CD Pipeline**: Automated testing, building, and deployment
- ✅ **Security Scanning**: Vulnerability detection and reporting
- ✅ **Rolling Updates**: Zero-downtime deployments
- ✅ **Rollback Support**: Easy rollback to previous versions

## 🎯 Deployment Targets

### 1. Development Environment
- **Purpose**: Local development and testing
- **Components**: Application + Redis + Redis Insight
- **Access**: http://localhost:5000
- **Resources**: Minimal resource requirements

### 2. Production Environment
- **Purpose**: Production workloads
- **Components**: Application + Redis + Nginx + Monitoring
- **Access**: https://api.yourdomain.com
- **Features**: Auto-scaling, monitoring, security hardening

### 3. Kubernetes Production
- **Purpose**: Enterprise production deployment
- **Features**: High availability, auto-scaling, monitoring, security
- **Scaling**: 2-10 replicas based on load
- **Resources**: Configurable resource requests/limits

## 📊 Monitoring & Observability

### Health Checks
- **`/health`** - Overall application health
- **`/health/live`** - Liveness probe (container is running)
- **`/health/ready`** - Readiness probe (ready to serve traffic)

### Metrics
- **Application Metrics**: Request rate, response time, error rate
- **System Metrics**: CPU, memory, disk usage
- **Redis Metrics**: Connection count, operation rate, memory usage
- **Custom Metrics**: Active connections, message throughput

### Dashboards
- **Grafana**: Comprehensive application dashboard
- **Prometheus**: Raw metrics and alerting interface
- **Health Status**: Real-time health monitoring

## 🔒 Security

### Container Security
- Non-root user execution
- Read-only root filesystem where possible
- Minimal attack surface (distroless base images)
- Regular vulnerability scanning

### Network Security
- Kubernetes Network Policies
- TLS encryption for external traffic
- Rate limiting and DDoS protection
- CORS configuration for production

### Secrets Management
- Kubernetes Secrets for sensitive data
- Redis password protection
- SSL certificate management
- Environment-specific configurations

## 🚦 Getting Started

### Prerequisites
1. **Docker**: For containerization
2. **kubectl**: For Kubernetes management
3. **make**: For convenient commands (optional)

### Development Setup
```bash
# 1. Clone and setup
git clone <repository>
cd taproom/backend
make dev-setup

# 2. Start development environment
make dev

# 3. Verify deployment
make health
```

### Production Deployment
```bash
# 1. Configure environment
cp .env.example .env.prod
# Edit .env.prod with production values

# 2. Deploy to Kubernetes
make k8s-deploy

# 3. Monitor deployment
make logs
```

## 📚 Documentation

- **[DEPLOYMENT.md](DEPLOYMENT.md)** - Complete deployment guide
- **[SECURITY.md](SECURITY.md)** - Security configuration and best practices
- **[ENV_VARIABLES.md](ENV_VARIABLES.md)** - Environment variable reference
- **[CLAUDE.md](CLAUDE.md)** - Project architecture and guidelines

## 🛟 Support

### Commands
```bash
make help              # Show all available commands
make dev               # Start development environment
make prod              # Start production environment
make k8s-deploy        # Deploy to Kubernetes
make monitoring        # Start monitoring stack
make logs              # Show application logs
make health            # Check application health
```

### Troubleshooting
- Check logs: `make logs`
- Verify health: `make health`
- Security scan: `make security-scan`
- Load test: `make load-test`

### Contact
- **Technical Issues**: Create GitHub issue
- **Security Concerns**: See SECURITY.md
- **Emergency**: Check monitoring alerts

---

**Built with ❤️ for modern cloud-native deployments**

This deployment configuration follows industry best practices for production-ready applications including security, scalability, observability, and maintainability.