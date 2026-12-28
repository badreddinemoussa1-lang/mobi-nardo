FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MotoMobiNardo.csproj ./
RUN dotnet restore MotoMobiNardo.csproj

COPY . ./
RUN dotnet publish MotoMobiNardo.csproj --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /data && chown "$APP_UID" /data

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    MOBI_NARDO_DATA_PATH=/data \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MotoMobiNardo.dll"]
