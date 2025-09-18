# Security Configuration for Taproom Production

This document outlines the security configurations and best practices implemented for the Taproom application in production environments.

## Security Headers

### Implemented Headers
- **X-Frame-Options**: DENY - Prevents clickjacking attacks
- **X-Content-Type-Options**: nosniff - Prevents MIME type sniffing
- **X-XSS-Protection**: 1; mode=block - Enables XSS filtering
- **Referrer-Policy**: no-referrer-when-downgrade - Controls referrer information
- **Content-Security-Policy**: Restricts resource loading to prevent XSS

### SSL/TLS Configuration
- **Protocols**: TLSv1.2, TLSv1.3 only
- **Ciphers**: Strong cipher suites only (ECDHE-RSA-AES256-GCM-SHA512, etc.)
- **HSTS**: Force HTTPS connections
- **Certificate**: Valid SSL certificate required

## CORS Configuration

### Development Environment
```csharp
// Allow all origins (development only)
builder.AllowAnyOrigin()
       .AllowAnyMethod()
       .AllowAnyHeader();
```

### Production Environment
```csharp
// Strict CORS policy
builder.WithOrigins("https://yourdomain.com", "https://www.yourdomain.com")
       .WithMethods("GET", "POST", "OPTIONS")
       .WithHeaders("DNT", "User-Agent", "X-Requested-With", "If-Modified-Since",
                   "Cache-Control", "Content-Type", "Range", "Authorization")
       .SetIsOriginAllowedToReturnTrue(false);
```

## Rate Limiting

### API Endpoints
- **Default Rate**: 10 requests/second per IP
- **Burst Capacity**: 20 requests
- **Health Checks**: 1 request/second per IP

### Connection Limits
- **Per IP**: 20 concurrent connections
- **Total**: 1000 concurrent connections

## Authentication & Authorization

### Redis Security
- **Password Authentication**: Required in production
- **Command Restrictions**: Dangerous commands disabled
- **Network Isolation**: Redis accessible only from backend containers

### Application Security
- **Input Validation**: All user inputs validated and sanitized
- **SQL Injection**: N/A (NoSQL Redis backend)
- **XSS Prevention**: Output encoding and CSP headers

## Container Security

### Docker Security
- **Non-root User**: Application runs as non-root user (taproom:taproom)
- **Read-only Filesystem**: Root filesystem is read-only where possible
- **Capability Dropping**: All unnecessary capabilities dropped
- **Security Context**: Restricted security context in Kubernetes

### Image Security
- **Base Image**: Microsoft official .NET images (regularly updated)
- **Vulnerability Scanning**: Trivy security scanning in CI/CD
- **Image Signing**: Container images signed and verified
- **Multi-stage Build**: Minimal production image

## Network Security

### Kubernetes Network Policies
```yaml
# Restrict ingress traffic
ingress:
- from:
  - namespaceSelector:
      matchLabels:
        name: ingress-nginx
  ports:
  - protocol: TCP
    port: 8080

# Restrict egress traffic
egress:
- to:
  - podSelector:
      matchLabels:
        app: redis
  ports:
  - protocol: TCP
    port: 6379
```

### Firewall Rules
- **Ingress**: Only HTTPS (443) and HTTP (80) allowed
- **Egress**: Only required services and DNS
- **Internal**: Container-to-container communication restricted

## Data Protection

### Data at Rest
- **Redis Persistence**: AOF and RDB with encryption
- **Logs**: Structured logging with sensitive data filtering
- **Secrets**: Kubernetes Secrets for sensitive configuration

### Data in Transit
- **TLS**: All external communication encrypted
- **Internal**: Container mesh encryption (Istio/Linkerd)

### Data Retention
- **Messages**: 30-day retention with automatic cleanup
- **Logs**: 90-day retention with rotation
- **Metrics**: 1-year retention with aggregation

## Monitoring & Alerting

### Security Monitoring
- **Failed Authentication**: Alert on multiple failures
- **Rate Limit Violations**: Monitor and alert on abuse
- **Unusual Traffic**: Alert on traffic spikes or patterns
- **Resource Exhaustion**: Monitor memory/CPU/disk usage

### Log Analysis
- **Security Events**: Centralized security event logging
- **Audit Trail**: Complete audit trail for administrative actions
- **Compliance**: GDPR/SOC2 compliant logging practices

## Vulnerability Management

### CI/CD Security
- **Static Analysis**: CodeQL security scanning
- **Dependency Scanning**: Automated vulnerability detection
- **Container Scanning**: Trivy security scanning
- **Secret Detection**: Prevent secret commits

### Patch Management
- **Base Images**: Regular updates of base container images
- **Dependencies**: Automated dependency updates with testing
- **Operating System**: Regular OS security updates
- **Application**: Security patches deployed immediately

## Incident Response

### Security Incidents
1. **Detection**: Automated alerts and monitoring
2. **Response**: Incident response team notification
3. **Containment**: Automatic scaling and isolation
4. **Recovery**: Rollback and service restoration
5. **Analysis**: Post-incident security review

### Backup & Recovery
- **Data Backup**: Encrypted backups with offsite storage
- **Configuration**: Infrastructure as Code for rapid recovery
- **Testing**: Regular disaster recovery testing

## Compliance

### Security Standards
- **OWASP Top 10**: Protection against common vulnerabilities
- **NIST Framework**: Cybersecurity framework implementation
- **ISO 27001**: Information security management
- **SOC 2 Type II**: Service organization controls

### Data Protection
- **GDPR**: European data protection regulation compliance
- **CCPA**: California consumer privacy act compliance
- **Data Minimization**: Collect only necessary data
- **Right to Deletion**: Automated data deletion capabilities

## Security Configuration Files

### Environment Variables
```bash
# Redis security
REDIS_PASSWORD=strong-random-password
REDIS_CONFIG_FILE=/etc/redis/redis-secure.conf

# Application security
ASPNETCORE_URLS=https://+:443;http://+:80
ASPNETCORE_Kestrel__Certificates__Default__Password=cert-password
ASPNETCORE_Kestrel__Certificates__Default__Path=/app/certs/aspnetapp.pfx

# Security headers
Security__EnableCorsRestrictions=true
Security__AllowedOrigins__0=https://yourdomain.com
Security__RequireHttps=true
Security__MaxRequestBodySize=32768
```

### Redis Security Configuration
```redis
# Authentication
requirepass ${REDIS_PASSWORD}

# Disable dangerous commands
rename-command FLUSHDB ""
rename-command FLUSHALL ""
rename-command EVAL ""
rename-command DEBUG ""
rename-command CONFIG "CONFIG_SAFE_d1f2e3"

# Network security
bind 0.0.0.0
protected-mode yes
port 6379
```

## Security Checklist

### Pre-Production
- [ ] SSL certificates installed and validated
- [ ] Strong passwords for all services
- [ ] CORS configured for production domains
- [ ] Rate limiting enabled and tested
- [ ] Security headers verified
- [ ] Container security scanning passed
- [ ] Network policies applied
- [ ] Secrets properly configured
- [ ] Monitoring and alerting active
- [ ] Backup and recovery tested

### Regular Maintenance
- [ ] Security patches applied monthly
- [ ] Dependency updates reviewed weekly
- [ ] Security logs reviewed daily
- [ ] Vulnerability scans run weekly
- [ ] Access reviews quarterly
- [ ] Incident response tested annually
- [ ] Security training updated annually

## Contact Information

### Security Team
- **Security Email**: security@yourdomain.com
- **Incident Response**: +1-XXX-XXX-XXXX
- **Bug Bounty**: security-bounty@yourdomain.com

### External Resources
- **CVE Database**: https://cve.mitre.org/
- **OWASP**: https://owasp.org/
- **Microsoft Security**: https://docs.microsoft.com/en-us/aspnet/core/security/