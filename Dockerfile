# ==========================================
# STAGE 1: Build & Publish (The Heavy Workshop)
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Disable IPv6 inside docker build to prevent socket hang on some networks
ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

# Copy solution and project files first to leverage Docker layer caching
COPY OrderSphere.sln ./
COPY src/OrderSphere.Domain/OrderSphere.Domain.csproj src/OrderSphere.Domain/
COPY src/OrderSphere.Application/OrderSphere.Application.csproj src/OrderSphere.Application/
COPY src/OrderSphere.Infrastructure/OrderSphere.Infrastructure.csproj src/OrderSphere.Infrastructure/
COPY src/OrderSphere.Api/OrderSphere.Api.csproj src/OrderSphere.Api/
COPY tests/OrderSphere.UnitTests/OrderSphere.UnitTests.csproj tests/OrderSphere.UnitTests/
COPY tests/OrderSphere.IntegrationTests/OrderSphere.IntegrationTests.csproj tests/OrderSphere.IntegrationTests/

# Restore dependencies
RUN dotnet restore OrderSphere.sln

# Copy the rest of the source code
COPY . .

# Build and Publish in Release mode
WORKDIR /src/src/OrderSphere.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

# ==========================================
# STAGE 2: Runtime (The Lightweight Delivery Van)
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Create persistent folders for SQLite database and online backups
RUN mkdir -p /app/data /app/backups

# Expose standard ASP.NET Core 8/9 port
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

# Copy only the compiled binaries from Stage 1
COPY --from=build /app/publish .

# Run the app
ENTRYPOINT ["dotnet", "OrderSphere.Api.dll"]
