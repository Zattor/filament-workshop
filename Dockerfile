# syntax=docker/dockerfile:1

# Build on the machine's own platform and publish for the target platform, so that no emulation is needed.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
ARG TARGETARCH
# The version the instance shows to the operator; the release workflow sets it from the tag.
ARG VERSION=0.0.0-local
WORKDIR /src

# Restore first, from the project files only, so that the packages stay cached while the code changes.
COPY global.json Directory.Build.props ./
COPY src/FilamentWorkshop.Core/FilamentWorkshop.Core.csproj src/FilamentWorkshop.Core/
COPY src/FilamentWorkshop.Infrastructure/FilamentWorkshop.Infrastructure.csproj src/FilamentWorkshop.Infrastructure/
COPY src/FilamentWorkshop.Web/FilamentWorkshop.Web.csproj src/FilamentWorkshop.Web/
RUN dotnet restore src/FilamentWorkshop.Web/FilamentWorkshop.Web.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/FilamentWorkshop.Web/FilamentWorkshop.Web.csproj \
        --no-restore -c Release -a $TARGETARCH --self-contained false \
        -p:UseAppHost=false -p:Version=$VERSION \
        -o /app \
    && mkdir /data

# Chiseled: no shell, no package manager, a non-root user (app, 1654) by default.
# The "extra" variant brings ICU and time zone data, which German formats and the instance's time zone need.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app ./
# Owned by the app user, so that a new named volume mounted here is writable for it.
COPY --from=build --chown=1654:1654 /data /data
USER 1654
ENV DataDirectory=/data \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Without a shell or curl in the image, the application asks itself.
HEALTHCHECK --interval=30s --timeout=10s --start-period=2m --retries=3 \
    CMD ["dotnet", "FilamentWorkshop.Web.dll", "health-check"]
ENTRYPOINT ["dotnet", "FilamentWorkshop.Web.dll"]
