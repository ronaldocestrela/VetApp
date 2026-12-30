# ==============================================================================
# VetApp.Api — Dockerfile de Produção (.NET 10, multi-stage, non-root)
# Contexto de build: raiz do repositório (.)
# ==============================================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia arquivos de propriedades e projetos primeiro para aproveitar o cache de camadas do Docker
COPY Directory.Build.props ./
COPY src/Directory.Build.props ./src/
COPY src/VetApp.Shared/VetApp.Shared.csproj ./src/VetApp.Shared/
COPY src/Modules/VetApp.Modules.Acesso/VetApp.Modules.Acesso.csproj ./src/Modules/VetApp.Modules.Acesso/
COPY src/Modules/VetApp.Modules.Agenda/VetApp.Modules.Agenda.csproj ./src/Modules/VetApp.Modules.Agenda/
COPY src/Modules/VetApp.Modules.Animais/VetApp.Modules.Animais.csproj ./src/Modules/VetApp.Modules.Animais/
COPY src/Modules/VetApp.Modules.AtendimentoClinico/VetApp.Modules.AtendimentoClinico.csproj ./src/Modules/VetApp.Modules.AtendimentoClinico/
COPY src/Modules/VetApp.Modules.Financeiro/VetApp.Modules.Financeiro.csproj ./src/Modules/VetApp.Modules.Financeiro/
COPY src/Modules/VetApp.Modules.Identidade/VetApp.Modules.Identidade.csproj ./src/Modules/VetApp.Modules.Identidade/
COPY src/Modules/VetApp.Modules.Manejo/VetApp.Modules.Manejo.csproj ./src/Modules/VetApp.Modules.Manejo/
COPY src/Modules/VetApp.Modules.Reproducao/VetApp.Modules.Reproducao.csproj ./src/Modules/VetApp.Modules.Reproducao/
COPY src/Modules/VetApp.Modules.Vacinacao/VetApp.Modules.Vacinacao.csproj ./src/Modules/VetApp.Modules.Vacinacao/
COPY src/VetApp.Api/VetApp.Api.csproj ./src/VetApp.Api/

RUN dotnet restore src/VetApp.Api/VetApp.Api.csproj

# Copia o logo embutido na ficha clínica em PDF (QuestPDF) e o código-fonte dos módulos e da API
COPY logo.jpeg ./
COPY src/VetApp.Shared/ ./src/VetApp.Shared/
COPY src/Modules/ ./src/Modules/
COPY src/VetApp.Api/ ./src/VetApp.Api/

RUN dotnet publish src/VetApp.Api/VetApp.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# ------------------------------------------------------------------------------
# Imagem final de runtime (enxuta e sem privilégios de root)
# ------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Dependências mínimas: curl (healthcheck) e fontes/fontconfig (geração de PDF via QuestPDF)
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl libfontconfig1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

USER $APP_UID

ENTRYPOINT ["dotnet", "VetApp.Api.dll"]
