# Multi-stage Dockerfile for FixFlow.API (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY FixFlow.sln ./
COPY src/FixFlow.Domain/FixFlow.Domain.csproj src/FixFlow.Domain/
COPY src/FixFlow.Application/FixFlow.Application.csproj src/FixFlow.Application/
COPY src/FixFlow.Infrastructure/FixFlow.Infrastructure.csproj src/FixFlow.Infrastructure/
COPY src/FixFlow.API/FixFlow.API.csproj src/FixFlow.API/

RUN dotnet restore src/FixFlow.API/FixFlow.API.csproj

COPY src/FixFlow.Domain/ src/FixFlow.Domain/
COPY src/FixFlow.Application/ src/FixFlow.Application/
COPY src/FixFlow.Infrastructure/ src/FixFlow.Infrastructure/
COPY src/FixFlow.API/ src/FixFlow.API/

RUN dotnet publish src/FixFlow.API/FixFlow.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "FixFlow.API.dll"]
