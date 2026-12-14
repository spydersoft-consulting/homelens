ARG BUILD_VERSION=latest

# The application is portable .NET, so the one published image serves both architectures; only the runtime differs.
FROM --platform=linux/amd64 ghcr.io/spydersoft-consulting/homelens:${BUILD_VERSION} AS app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
COPY --from=app /app /app
WORKDIR /app
ENV Data__Directory=/data ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Runs as root: the supervisor's /data volume belongs to root.
ENTRYPOINT ["dotnet", "Spydersoft.HomeLens.Host.dll"]
