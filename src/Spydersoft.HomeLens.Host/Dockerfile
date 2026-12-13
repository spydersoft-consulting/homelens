FROM mcr.microsoft.com/dotnet/aspnet:10.0
LABEL org.opencontainers.image.source=https://github.com/spydersoft-consulting/homelens
LABEL org.opencontainers.image.description="HomeLens"
LABEL org.opencontainers.image.licenses=MIT

WORKDIR /app
COPY . /app

# Holds the database and the generated key; mount a volume here.
RUN mkdir /data && chown $APP_UID /data
ENV Data__Directory=/data
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

USER $APP_UID

ENTRYPOINT ["dotnet", "Spydersoft.HomeLens.Host.dll"]
