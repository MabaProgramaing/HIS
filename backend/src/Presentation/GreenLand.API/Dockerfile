# Production image: publishes once, runs the published DLL from the slim ASP.NET runtime image.
# Restoring from just the .csproj files (not the full source) makes this layer cacheable across
# deploys - it only reruns when a project file actually changes. Build context is backend/.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Core/GreenLand.Domain/GreenLand.Domain.csproj src/Core/GreenLand.Domain/
COPY src/Core/GreenLand.Application/GreenLand.Application.csproj src/Core/GreenLand.Application/
COPY src/Infrastructure/GreenLand.Identity/GreenLand.Identity.csproj src/Infrastructure/GreenLand.Identity/
COPY src/Infrastructure/GreenLand.Infrastructure/GreenLand.Infrastructure.csproj src/Infrastructure/GreenLand.Infrastructure/
COPY src/Infrastructure/GreenLand.Persistence/GreenLand.Persistence.csproj src/Infrastructure/GreenLand.Persistence/
COPY src/Presentation/GreenLand.API/GreenLand.API.csproj src/Presentation/GreenLand.API/
RUN dotnet restore src/Presentation/GreenLand.API/GreenLand.API.csproj

COPY src/ src/
RUN dotnet publish src/Presentation/GreenLand.API/GreenLand.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# curl is needed for the deploy workflow's health check (docker compose exec api curl ...) - this
# container has no published host port, unlike the other services, so it can't be checked from
# outside the container the way they are.
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "GreenLand.API.dll"]
