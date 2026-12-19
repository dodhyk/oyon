# ==============================================================================
# Oyon API Multi-Stage Dockerfile
# Targets:
#   dev   - Local development with SDK and hot reload (dotnet watch)
#   final - Minimal non-root production runtime image
# ==============================================================================

FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS dev
WORKDIR /src
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_USE_POLLING_FILE_WATCHER=1
ENV DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
ENV DOTNET_NOLOGO=1
ENTRYPOINT ["dotnet", "watch", "--project", "src/Oyon.Api/Oyon.Api.csproj", "run", "--no-launch-profile"]

FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

# Copy solution and project files first for better layer caching
COPY Oyon.sln ./
COPY src/Oyon.Domain/Oyon.Domain.csproj src/Oyon.Domain/
COPY src/Oyon.Application/Oyon.Application.csproj src/Oyon.Application/
COPY src/Oyon.Infrastructure/Oyon.Infrastructure.csproj src/Oyon.Infrastructure/
COPY src/Oyon.ComparisonEngine/Oyon.ComparisonEngine.csproj src/Oyon.ComparisonEngine/
COPY src/Oyon.Api/Oyon.Api.csproj src/Oyon.Api/
COPY tests/Oyon.UnitTests/Oyon.UnitTests.csproj tests/Oyon.UnitTests/
COPY tests/Oyon.IntegrationTests/Oyon.IntegrationTests.csproj tests/Oyon.IntegrationTests/

RUN dotnet restore src/Oyon.Api/Oyon.Api.csproj

# Copy source code and publish
COPY src/ src/
RUN dotnet publish src/Oyon.Api/Oyon.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM base AS final
WORKDIR /app

# Run as built-in non-root user ($APP_UID = 1654)
USER $APP_UID

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 \
    CMD wget -qO- http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "Oyon.Api.dll"]
