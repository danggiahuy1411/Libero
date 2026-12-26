FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY Libero.API/Libero.API.csproj Libero.API/
COPY Libero.Shared/Libero.Shared.csproj Libero.Shared/
RUN dotnet restore Libero.API
COPY Libero.Shared/ Libero.Shared/
COPY Libero.API/ Libero.API/
RUN dotnet publish Libero.API -c Release --no-restore -o /publish -p:UseAppHost=false -p:DebugType=None

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
WORKDIR /app
COPY --from=build /publish .
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=4s --start-period=25s --retries=4 CMD wget -qO- http://127.0.0.1:8080/health >/dev/null || exit 1
ENTRYPOINT ["dotnet", "Libero.API.dll"]
