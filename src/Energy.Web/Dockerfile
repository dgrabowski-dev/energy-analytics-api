# Build from the repository root: docker build -f src/Energy.Web/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Energy.Analytics/Energy.Analytics.csproj src/Energy.Analytics/
COPY src/Energy.Data/Energy.Data.csproj src/Energy.Data/
COPY src/Energy.Web/Energy.Web.csproj src/Energy.Web/
RUN dotnet restore src/Energy.Web/Energy.Web.csproj
COPY src/ src/
RUN dotnet publish src/Energy.Web/Energy.Web.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Energy.Web.dll"]
