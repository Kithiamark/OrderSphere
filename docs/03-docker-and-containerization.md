# 03. Docker & Containerization

> **The Donkey & Soup Analogy**:
> Imagine you run a bakery that makes legendary sourdough bread.
> You give your recipe to a friend who lives in another town:
> - Their oven runs 20° hotter than yours.
> - Their tap water has different mineral content.
> - Their kitchen altitude makes yeast rise twice as fast.
> 
> When they bake it, it turns into a rock. They complain: *"Your recipe is broken!"*
> You reply: *"It worked in my kitchen!"*
> 
> **Docker is literally picking up your entire kitchen (the exact oven, water, altitude, and tools), sealing it in a steel shipping box, and dropping it on your friend's lawn.**

---

## 1. What is a Container vs a Virtual Machine?

Beginners often confuse Containers with Virtual Machines (VMs):

| Feature | Virtual Machine (VirtualBox, VMware) | Docker Container |
| :--- | :--- | :--- |
| **What does it bundle?** | Entire OS kernel (10GB+), virtual BIOS, virtual hardware drivers | Only your app binaries + necessary runtime libraries (200MB) |
| **Boot Time** | 1 to 5 minutes | **100 milliseconds** |
| **RAM Usage** | Eats 2GB–8GB of RAM idling | Shares the host Linux kernel (eats ~50MB RAM) |
| **Portability** | Huge `.vmdk` files | Lightweight container images pulled from a registry |

A container is not a computer inside a computer. A container is just a **regular Linux process** with isolation walls (namespaces and cgroups) around its memory, filesystem, and network.

---

## 2. Multi-Stage Docker Builds: The Step-by-Step Breakdown

In enterprise development, your `Dockerfile` must produce the smallest, most secure image possible.
Look at our [Dockerfile](file:///home/kithia/Documents/antigravity/goofy-bardeen/Dockerfile):

```dockerfile
# =========================================================================
# STAGE 1: The Heavy Workshop (Only exists during build time)
# Base image: mcr.microsoft.com/dotnet/sdk:9.0 (~850 MB)
# Contains: C# Roslyn compiler, MSBuild, NuGet CLI, development tools.
# =========================================================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Disable IPv6 inside docker build to prevent socket hang on some cloud networks
ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

# TRICK 1: Layer Caching Optimization
# We copy ONLY the solution and .csproj files FIRST!
COPY OrderSphere.sln ./
COPY src/OrderSphere.Domain/OrderSphere.Domain.csproj src/OrderSphere.Domain/
COPY src/OrderSphere.Application/OrderSphere.Application.csproj src/OrderSphere.Application/
COPY src/OrderSphere.Infrastructure/OrderSphere.Infrastructure.csproj src/OrderSphere.Infrastructure/
COPY src/OrderSphere.Api/OrderSphere.Api.csproj src/OrderSphere.Api/
COPY tests/OrderSphere.UnitTests/OrderSphere.UnitTests.csproj tests/OrderSphere.UnitTests/
COPY tests/OrderSphere.IntegrationTests/OrderSphere.IntegrationTests.csproj tests/OrderSphere.IntegrationTests/

# TRICK 2: Restore dependencies BEFORE copying C# source code
RUN dotnet restore OrderSphere.sln

# Now copy the actual C# code (.cs files)
COPY . .

# Compile and publish in Release mode (optimizes binaries, strips debug symbols)
WORKDIR /src/src/OrderSphere.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

# =========================================================================
# STAGE 2: The Lightweight Delivery Van (The only thing shipped to production!)
# Base image: mcr.microsoft.com/dotnet/aspnet:9.0 (~220 MB)
# Contains: Clean Linux kernel slice + ASP.NET Core runtime.
# DOES NOT CONTAIN: C# compiler, source code, git, or build tools!
# =========================================================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Tell the container which network port to open
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

# TRICK 3: Copy ONLY the compiled .dll and config files from Stage 1
COPY --from=build /app/publish .

# The command that starts when the container boots
ENTRYPOINT ["dotnet", "OrderSphere.Api.dll"]
```

### Why is the `COPY *.csproj` trick so important?
Docker builds images in **layers**. Each instruction (`COPY`, `RUN`) creates a layer.
- If a layer hasn't changed, Docker **skips it and reuses the cache**.
- NuGet packages (`EntityFrameworkCore`, `MediatR`) rarely change.
- When you edit a line of code in `Order.cs`, only the `COPY . .` step changes.
- Docker reuses the cached `dotnet restore` layer! Your builds complete in **2 seconds** instead of redownloading 200MB of NuGet packages every time.

---

## 3. What is `.dockerignore` and Why Do You Need It?

Look at [.dockerignore](file:///home/kithia/Documents/antigravity/goofy-bardeen/.dockerignore):
```
**/.git
**/.vs
**/bin
**/obj
**/*.db
```

### What happens if you forget `.dockerignore`?
1. **Accidental Architecture Pollution**: If you compile on your laptop, your local `bin/` and `obj/` folders contain binaries compiled for your host OS. Copying them into the Linux container corrupts the Linux build.
2. **Massive Image Bloat**: The `.git` history folder can be 500MB+. Copying it wastes upload bandwidth.
3. **Leaking Local Databases**: Without `*.db` ignored, your local test database file gets baked into the production image, potentially leaking test data to the public internet!

---

## 4. Multi-Container Orchestration with Docker Compose

An API rarely lives alone. In production, it needs a database and a logging engine.
Look at [docker-compose.yml](file:///home/kithia/Documents/antigravity/goofy-bardeen/docker-compose.yml):

```yaml
services:
  # 1. PostgreSQL Database Service
  ordersphere-db:
    image: postgres:16-alpine
    container_name: ordersphere-postgres
    environment:
      POSTGRES_USER: ordersphere
      POSTGRES_PASSWORD: ordersphere_password
      POSTGRES_DB: orderspheredb
    ports:
      - "5432:5432"
    volumes:
      - pgdata:/var/lib/postgresql/data # Persists database data on disk even if container stops!
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ordersphere -d orderspheredb"]
      interval: 5s

  # 2. Our .NET 9 Web API
  ordersphere-api:
    image: ordersphere:latest
    build:
      context: .
      dockerfile: Dockerfile
    container_name: ordersphere-api
    depends_on:
      ordersphere-db:
        condition: service_healthy # Wait until Postgres is healthy before starting the API!
    ports:
      - "8080:8080" # Maps host machine port 8080 to container port 8080
    environment:
      - ASPNETCORE_ENVIRONMENT=Development
      - ConnectionStrings__Database=Host=ordersphere-db;Port=5432;Database=orderspheredb;Username=ordersphere;Password=ordersphere_password;Maximum Pool Size=100;Minimum Pool Size=10;

volumes:
  pgdata:
```

### Crucial Concepts:
- **`volumes: pgdata`**: Containers are ephemeral (temporary). If a container is restarted, any files written inside it are deleted. A volume tells Docker to store database data in a permanent folder on the host hard drive.
- **Internal DNS**: Notice the connection string says `Host=ordersphere-db`. Inside Docker Compose, containers can talk to each other **using their service name as the domain name**! Docker's built-in DNS handles the IP routing automatically.

---

## 5. Cheat Sheet: The Commands You Run Every Day

```bash
# 1. Build the Docker image manually
docker build -t ordersphere:latest .

# 2. Run the single container
docker run -d -p 8080:8080 --name ordersphere-app ordersphere:latest

# 3. Boot all services (API + DB + Elastic + Kibana) with Docker Compose
docker compose up -d

# 4. View real-time live logs from the running container
docker logs -f ordersphere-api

# 5. Stop and clean up containers
docker compose down
```
