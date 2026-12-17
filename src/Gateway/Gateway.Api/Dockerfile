# Build context: repo kökü (deploy/docker-compose.yml içinde context: ..)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Önce sadece proje dosyaları: kod değişse de restore katmanı cache'ten gelir.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Gateway/Gateway.Api/*.csproj src/Gateway/Gateway.Api/
RUN dotnet restore src/Gateway/Gateway.Api/Gateway.Api.csproj

COPY src/Gateway/ src/Gateway/
RUN dotnet publish src/Gateway/Gateway.Api/Gateway.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Gateway.Api.dll"]
