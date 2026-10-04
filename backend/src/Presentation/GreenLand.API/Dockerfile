# Production image: publishes once, runs the published DLL from the slim ASP.NET runtime image.
# Restoring from just the .csproj files (not the full source) makes this layer cacheable across
# deploys - it only reruns when a project file actually changes. Build context is backend/
# (see backend/.dockerignore: source and project files only, never bin/obj/TestResults).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Memory-frugal compile (HIS-060). The production box builds this image itself and has OOM-killed
# csc on consecutive deploys (exit 137/255 with no compiler error, mid-way through
# GreenLand.Persistence). The real fix was squashing the migration history to one baseline
# (docs/backend/Shared/migrations.md: 4.06 M lines of Designer snapshots became 117 k); what
# follows keeps the rest of the build to a bounded, predictable footprint:
#   - the GC of every dotnet process in this stage is capped at 60% of the container's memory and
#     runs workstation (not server) mode, so the compiler cannot balloon past the box;
#   - GCConserveMemory=9 makes the GC compact hard before it asks for more: measured on the
#     squashed tree, GreenLand.Application (the largest project, 1.37 GB working set unconstrained)
#     compiles inside a 1 GB heap cap with it and dies of OutOfMemory without it; Persistence needs
#     1.09 GB unconstrained, down from more than 3 GB before the squash;
#   - tiered compilation is off so the SDK's own JIT does not keep two copies of hot methods;
#   - build servers (VBCSCompiler, Razor, MSBuild nodes) are disabled - each would be another
#     long-lived multi-hundred-MB process sitting next to the build.
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_GCHeapHardLimitPercent=60 \
    DOTNET_GCConserveMemory=9 \
    DOTNET_gcServer=0 \
    DOTNET_TieredCompilation=0 \
    DOTNET_TieredPGO=0

# `time` records the peak resident set of the publish so the deploy log says how much headroom
# the box actually has (see "Maximum resident set size" in the build output).
RUN apt-get update && apt-get install -y --no-install-recommends time && rm -rf /var/lib/apt/lists/*

COPY src/Core/GreenLand.Domain/GreenLand.Domain.csproj src/Core/GreenLand.Domain/
COPY src/Core/GreenLand.Application/GreenLand.Application.csproj src/Core/GreenLand.Application/
COPY src/Infrastructure/GreenLand.Identity/GreenLand.Identity.csproj src/Infrastructure/GreenLand.Identity/
COPY src/Infrastructure/GreenLand.Infrastructure/GreenLand.Infrastructure.csproj src/Infrastructure/GreenLand.Infrastructure/
COPY src/Infrastructure/GreenLand.Persistence/GreenLand.Persistence.csproj src/Infrastructure/GreenLand.Persistence/
COPY src/Presentation/GreenLand.API/GreenLand.API.csproj src/Presentation/GreenLand.API/
# The NuGet package folder is a BuildKit cache mount, so restore only downloads packages that
# are new since the last deploy. The publish below must see the same folder, because it runs
# --no-restore against the paths restore recorded in obj/.
RUN --mount=type=cache,id=his-nuget,target=/root/.nuget/packages \
    dotnet restore src/Presentation/GreenLand.API/GreenLand.API.csproj --disable-build-servers

COPY src/ src/
# One project at a time, in-process compiler, no parallel node fan-out: the six projects compile
# sequentially inside a single MSBuild process instead of six csc instances racing for the same RAM.
RUN --mount=type=cache,id=his-nuget,target=/root/.nuget/packages \
    /usr/bin/time -v dotnet publish src/Presentation/GreenLand.API/GreenLand.API.csproj \
      -c Release -o /app/publish --no-restore \
      -maxcpucount:1 \
      -p:UseSharedCompilation=false \
      -p:BuildInParallel=false \
      -p:UseRazorBuildServer=false \
      --disable-build-servers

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
