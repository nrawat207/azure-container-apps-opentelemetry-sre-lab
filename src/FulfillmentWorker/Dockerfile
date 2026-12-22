# syntax=docker/dockerfile:1
# Build context is the repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0.402 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/SreLab.ServiceDefaults/ src/SreLab.ServiceDefaults/
COPY src/FulfillmentWorker/ src/FulfillmentWorker/
RUN dotnet publish src/FulfillmentWorker/FulfillmentWorker.csproj -c Release -o /app/publish --property:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "FulfillmentWorker.dll"]
