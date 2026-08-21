# syntax=docker/dockerfile:1

# Stage 1: restore + publish the Web app (the only project that needs to end up in
# the runtime image - Core/Infrastructure are pulled in as project references).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/SlideControl.Core/SlideControl.Core.csproj src/SlideControl.Core/
COPY src/SlideControl.Infrastructure/SlideControl.Infrastructure.csproj src/SlideControl.Infrastructure/
COPY src/SlideControl.Web/SlideControl.Web.csproj src/SlideControl.Web/
RUN dotnet restore src/SlideControl.Web/SlideControl.Web.csproj

COPY src/ src/
COPY openapi.yaml openapi.yaml
# No --no-restore: the stub-only restore above (deliberately run before the full
# COPY, for Docker layer caching of NuGet packages) produces an incomplete static
# web assets manifest - it doesn't yet see the real wwwroot/source tree, so it
# silently omits framework-provided interop scripts like _framework/blazor.web.js
# from the publish output, which breaks Blazor Server interactivity everywhere
# (every @onclick/@bind is dead, forms just look inert) with no visible error.
# Publishing without --no-restore re-restores against the full source tree instead
# - NuGet packages are already warm from the stub restore, so this is cheap - and
# regenerates the manifest correctly.
RUN dotnet publish src/SlideControl.Web/SlideControl.Web.csproj -c Release -o /app

# Stage 2: minimal ASP.NET runtime image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends gosu && \
    rm -rf /var/lib/apt/lists/* && \
    useradd --create-home appuser && mkdir -p /data && chown appuser:appuser /data

COPY --from=build /app .
COPY docker-entrypoint.sh /usr/local/bin/docker-entrypoint.sh
RUN chmod +x /usr/local/bin/docker-entrypoint.sh

EXPOSE 8080
VOLUME /data
ENV DATA_DIR=/data \
    ASPNETCORE_HTTP_PORTS=8080

# Stays root at container start so the entrypoint can fix ownership of a freshly
# bind-mounted (root-owned) ./data before dropping to appuser - same reasoning as
# babymonitor-proxy's entrypoint.
ENTRYPOINT ["docker-entrypoint.sh"]
CMD ["dotnet", "SlideControl.Web.dll"]
