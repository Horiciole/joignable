# syntax=docker/dockerfile:1
# Image de l’application Joignable et exécutable de migration.
#   docker build -t joignable .                     → application
#   docker build --target migrator -t joignable-migrator .  → migrations EF Core

ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src

# Restauration séparée pour profiter du cache des couches.
COPY global.json Directory.Build.props Directory.Packages.props dotnet-tools.json .editorconfig ./
COPY src/Joignable.Domain/Joignable.Domain.csproj src/Joignable.Domain/
COPY src/Joignable.Application/Joignable.Application.csproj src/Joignable.Application/
COPY src/Joignable.Infrastructure/Joignable.Infrastructure.csproj src/Joignable.Infrastructure/
COPY src/Joignable.Web/Joignable.Web.csproj src/Joignable.Web/
RUN dotnet restore src/Joignable.Web/Joignable.Web.csproj && dotnet tool restore

COPY src/ src/
RUN dotnet publish src/Joignable.Web/Joignable.Web.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# Exécutable de migration autonome, lancé avec le rôle de migration avant chaque version.
RUN dotnet ef migrations bundle \
      --project src/Joignable.Infrastructure \
      --startup-project src/Joignable.Infrastructure \
      --configuration Release --self-contained -r linux-x64 \
      --output /migrator/efbundle

# --- Migrations ---------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/runtime-deps:${DOTNET_VERSION}-noble-chiseled AS migrator
COPY --from=build /migrator/efbundle /efbundle
USER app
ENTRYPOINT ["/efbundle"]

# --- Application ---------------------------------------------------------------
# Image « chiseled-extra » : minimale, sans shell, utilisateur non administrateur,
# avec ICU (culture fr-CM) et les fuseaux horaires (Africa/Douala).
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-noble-chiseled-extra AS app
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Joignable.Web.dll"]
