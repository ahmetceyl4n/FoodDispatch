# Build context: repo kökü (deploy/docker-compose.yml içinde context: ..)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Önce sadece proje dosyaları: kod değişse de restore katmanı cache'ten gelir.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BuildingBlocks/BuildingBlocks.Domain/*.csproj src/BuildingBlocks/BuildingBlocks.Domain/
COPY src/BuildingBlocks/BuildingBlocks.Infrastructure/*.csproj src/BuildingBlocks/BuildingBlocks.Infrastructure/
COPY src/Services/Ordering/Ordering.Domain/*.csproj src/Services/Ordering/Ordering.Domain/
COPY src/Services/Ordering/Ordering.Contracts/*.csproj src/Services/Ordering/Ordering.Contracts/
COPY src/Services/Ordering/Ordering.Api/*.csproj src/Services/Ordering/Ordering.Api/
RUN dotnet restore src/Services/Ordering/Ordering.Api/Ordering.Api.csproj

COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Services/Ordering/ src/Services/Ordering/
RUN dotnet publish src/Services/Ordering/Ordering.Api/Ordering.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Ordering.Api.dll"]
