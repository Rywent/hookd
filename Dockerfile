FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY ["Hookd.API/Hookd.API.csproj", "Hookd.API/"]
COPY ["Hookd.Application/Hookd.Application.csproj", "Hookd.Application/"]
COPY ["Hookd.Domain/Hookd.Domain.csproj", "Hookd.Domain/"]
COPY ["Hookd.Infrastructure/Hookd.Infrastructure.csproj", "Hookd.Infrastructure/"]
COPY ["Hookd.Persistence/Hookd.Persistence.csproj", "Hookd.Persistence/"]
RUN dotnet restore "Hookd.API/Hookd.API.csproj"

COPY Hookd.API/ Hookd.API/
COPY Hookd.Application/ Hookd.Application/
COPY Hookd.Domain/ Hookd.Domain/
COPY Hookd.Infrastructure/ Hookd.Infrastructure/
COPY Hookd.Persistence/ Hookd.Persistence/
RUN dotnet publish "Hookd.API/Hookd.API.csproj" \
    --configuration Release --output /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

COPY --from=build /app/publish .
COPY docker/appsettings.Production.json ./appsettings.Production.json
RUN mkdir -p /app/data/responses /app/logs \
    && chown -R app:app /app/data /app/logs

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080

USER $APP_UID
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=3s --start-period=30s --retries=3 \
    CMD wget -q --spider http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "Hookd.API.dll"]
