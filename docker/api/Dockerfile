# SouqSharm backend (SouqSharm.Api) container. Build context: SouqSharm-BackEnd/SouqSharm (see docker-compose.yml).
# SDK and runtime follow global.json (the scripts pass DOTNET_SDK_VERSION / DOTNET_RUNTIME_VERSION).
ARG SDK_VERSION=11.0.100
ARG RUNTIME_VERSION=11.0
FROM mcr.microsoft.com/dotnet/sdk:${SDK_VERSION} AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
WORKDIR /src
COPY . .
RUN dotnet publish src/Hosting/SouqSharm.Api/SouqSharm.Api.csproj -c Release -o /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:${RUNTIME_VERSION} AS runtime
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
WORKDIR /app
COPY --from=build /app/publish .
# Uploaded files (Storage "local" provider) live on a volume.
RUN mkdir -p /data/storage && chown -R app:app /data
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "SouqSharm.Api.dll"]
