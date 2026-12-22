# syntax=docker/dockerfile:1
# Build context is the repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0.402 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/SreLab.ServiceDefaults/ src/SreLab.ServiceDefaults/
COPY src/InventoryApi/ src/InventoryApi/
RUN dotnet publish src/InventoryApi/InventoryApi.csproj -c Release -o /app/publish --property:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "InventoryApi.dll"]
