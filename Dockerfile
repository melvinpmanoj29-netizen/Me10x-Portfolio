FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["server/Portfolio.Api/Portfolio.Api.csproj", "server/Portfolio.Api/"]
RUN dotnet restore "server/Portfolio.Api/Portfolio.Api.csproj"

COPY ["server/Portfolio.Api/", "server/Portfolio.Api/"]
RUN dotnet publish "server/Portfolio.Api/Portfolio.Api.csproj" -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV DOTNET_EnableDiagnostics=0

COPY --from=build /app/publish .
USER $APP_UID

EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet Portfolio.Api.dll"]
