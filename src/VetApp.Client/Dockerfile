# ==============================================================================
# VetApp.Client — Dockerfile de Produção (Blazor WebAssembly PWA + Caddy)
# Contexto de build: raiz do repositório (.)
# ==============================================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia arquivos de propriedades e projetos para cache eficiente de restore
COPY Directory.Build.props ./
COPY src/Directory.Build.props ./src/
COPY src/VetApp.Shared/VetApp.Shared.csproj ./src/VetApp.Shared/
COPY src/VetApp.Client/VetApp.Client.csproj ./src/VetApp.Client/

RUN dotnet restore src/VetApp.Client/VetApp.Client.csproj

COPY src/VetApp.Shared/ ./src/VetApp.Shared/
COPY src/VetApp.Client/ ./src/VetApp.Client/

RUN dotnet publish src/VetApp.Client/VetApp.Client.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ------------------------------------------------------------------------------
# Imagem final de runtime com Caddy (sem Nginx)
# ------------------------------------------------------------------------------
FROM caddy:2-alpine AS runtime

COPY --from=build /app/publish/wwwroot /srv/vetapp
COPY src/VetApp.Client/Caddyfile /etc/caddy/Caddyfile
COPY src/VetApp.Client/docker-entrypoint.sh /usr/local/bin/docker-entrypoint.sh

RUN chmod +x /usr/local/bin/docker-entrypoint.sh

ENV SITE_ADDRESS=:80 \
    API_BASE_URL=

EXPOSE 80 443

ENTRYPOINT ["/usr/local/bin/docker-entrypoint.sh"]
