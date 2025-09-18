# Taproom Backend Makefile
# Provides convenient commands for development and deployment

.PHONY: help build test clean dev prod deploy k8s-deploy docker-build docker-push

# Default target
help:
	@echo "Taproom Backend - Available Commands:"
	@echo ""
	@echo "Development:"
	@echo "  dev                 Start development environment with Docker Compose"
	@echo "  test                Run all tests"
	@echo "  build               Build the application"
	@echo "  clean               Clean build artifacts"
	@echo ""
	@echo "Production:"
	@echo "  prod                Start production environment with Docker Compose"
	@echo "  docker-build        Build Docker image"
	@echo "  docker-push         Push Docker image to registry"
	@echo ""
	@echo "Deployment:"
	@echo "  k8s-deploy          Deploy to Kubernetes"
	@echo "  k8s-cleanup         Clean up Kubernetes resources"
	@echo "  deploy              Full deployment (build + push + k8s-deploy)"
	@echo ""
	@echo "Monitoring:"
	@echo "  monitoring          Start monitoring stack"
	@echo "  logs                Show application logs"
	@echo "  health              Check application health"

# Variables
IMAGE_NAME := taproom-backend
TAG := $(shell git rev-parse --short HEAD)
REGISTRY := ghcr.io/yourusername
NAMESPACE := taproom-prod

# Development commands
dev:
	@echo "Starting development environment..."
	docker-compose up -d
	@echo "Development environment started. Access at http://localhost:5000"

test:
	@echo "Running tests..."
	dotnet test tests/ --logger trx --results-directory TestResults/

build:
	@echo "Building application..."
	dotnet build --configuration Release

clean:
	@echo "Cleaning build artifacts..."
	dotnet clean
	rm -rf bin/ obj/ TestResults/

# Production commands
prod:
	@echo "Starting production environment..."
	docker-compose -f docker-compose.prod.yml up -d
	@echo "Production environment started."

docker-build:
	@echo "Building Docker image: $(IMAGE_NAME):$(TAG)"
	docker build -t $(IMAGE_NAME):$(TAG) .
	docker tag $(IMAGE_NAME):$(TAG) $(IMAGE_NAME):latest

docker-push: docker-build
	@echo "Pushing Docker image to registry..."
	docker tag $(IMAGE_NAME):$(TAG) $(REGISTRY)/$(IMAGE_NAME):$(TAG)
	docker tag $(IMAGE_NAME):latest $(REGISTRY)/$(IMAGE_NAME):latest
	docker push $(REGISTRY)/$(IMAGE_NAME):$(TAG)
	docker push $(REGISTRY)/$(IMAGE_NAME):latest

# Kubernetes deployment
k8s-deploy:
	@echo "Deploying to Kubernetes namespace: $(NAMESPACE)"
	kubectl apply -f k8s/namespace.yaml
	kubectl apply -f k8s/configmap.yaml
	kubectl apply -f k8s/appsettings-configmap.yaml
	kubectl apply -f k8s/secret.yaml
	kubectl apply -f k8s/redis-deployment.yaml
	kubectl apply -f k8s/redis-service.yaml
	@# Update image tag in deployment
	sed -i.bak 's|IMAGE_TAG|$(TAG)|g' k8s/deployment.yaml
	kubectl apply -f k8s/deployment.yaml
	kubectl apply -f k8s/service.yaml
	kubectl apply -f k8s/ingress.yaml
	kubectl apply -f k8s/hpa.yaml
	kubectl apply -f k8s/network-policy.yaml
	@# Restore original deployment file
	mv k8s/deployment.yaml.bak k8s/deployment.yaml
	@echo "Waiting for deployment to be ready..."
	kubectl rollout status deployment/taproom-backend -n $(NAMESPACE) --timeout=300s
	@echo "Deployment completed successfully!"

k8s-cleanup:
	@echo "Cleaning up Kubernetes resources..."
	kubectl delete -f k8s/ --ignore-not-found=true
	@echo "Cleanup completed."

deploy: docker-push k8s-deploy

# Monitoring and utilities
monitoring:
	@echo "Starting monitoring stack..."
	docker-compose -f docker-compose.prod.yml --profile monitoring up -d
	@echo "Monitoring stack started:"
	@echo "  Grafana: http://localhost:3000 (admin/admin)"
	@echo "  Prometheus: http://localhost:9090"

logs:
	@echo "Showing application logs..."
	@if command -v kubectl > /dev/null 2>&1 && kubectl get namespace $(NAMESPACE) > /dev/null 2>&1; then \
		kubectl logs -f deployment/taproom-backend -n $(NAMESPACE); \
	else \
		docker-compose logs -f taproom-backend; \
	fi

health:
	@echo "Checking application health..."
	@if command -v kubectl > /dev/null 2>&1 && kubectl get namespace $(NAMESPACE) > /dev/null 2>&1; then \
		kubectl get pods -n $(NAMESPACE); \
		echo ""; \
		kubectl get services -n $(NAMESPACE); \
	else \
		curl -s http://localhost:5000/health | jq .; \
	fi

# Development utilities
dev-setup:
	@echo "Setting up development environment..."
	@if [ ! -f .env ]; then \
		cp .env.example .env; \
		echo "Created .env file from .env.example"; \
		echo "Please review and update the values in .env"; \
	fi
	@echo "Installing .NET dependencies..."
	dotnet restore
	@echo "Development setup completed!"

dev-clean:
	@echo "Cleaning development environment..."
	docker-compose down -v
	docker system prune -f

# Security scanning
security-scan:
	@echo "Running security scan..."
	docker run --rm -v $(PWD):/src aquasec/trivy fs /src

# Database operations
redis-cli:
	@echo "Connecting to Redis..."
	@if command -v kubectl > /dev/null 2>&1 && kubectl get namespace $(NAMESPACE) > /dev/null 2>&1; then \
		kubectl exec -it deployment/redis -n $(NAMESPACE) -- redis-cli; \
	else \
		docker-compose exec redis redis-cli; \
	fi

redis-backup:
	@echo "Creating Redis backup..."
	@if command -v kubectl > /dev/null 2>&1 && kubectl get namespace $(NAMESPACE) > /dev/null 2>&1; then \
		kubectl exec deployment/redis -n $(NAMESPACE) -- redis-cli BGSAVE; \
	else \
		docker-compose exec redis redis-cli BGSAVE; \
	fi

# Performance testing
load-test:
	@echo "Running load test..."
	@echo "Note: This requires 'ab' (Apache Bench) to be installed"
	ab -n 1000 -c 10 http://localhost:5000/health

# Documentation
docs:
	@echo "Generating API documentation..."
	@echo "Documentation available at: http://localhost:5000/swagger (when running)"

# Install dependencies
install:
	@echo "Installing project dependencies..."
	dotnet restore
	@echo "Dependencies installed successfully!"