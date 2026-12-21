# Guia Completo de Deploy — VetApp (GitHub Actions + Docker + Cloudflare)

Este guia apresenta o procedimento ponta a ponta para automatizar o **build, testes e deploy** do **VetApp** (`.NET 10 Web API` + `Blazor WebAssembly PWA com Caddy` + `SQL Server 2025`) usando **GitHub Actions**, **GitHub Container Registry (GHCR)**, **Docker Compose** em uma VPS Linux e **apontamento de DNS + SSL/TLS na Cloudflare**.

---

## 1. Visão Geral da Arquitetura de Deploy

```mermaid
flowchart LR
    Dev["Desenvolvedor (git push main)"] --> GHA["GitHub Actions"]
    subgraph CI_CD["Pipeline CI/CD"]
        GHA --> Test["1. Build & Testes (.NET 10)"]
        Test --> Build["2. Docker Build & Push"]
        Build --> GHCR["GitHub Container Registry (GHCR)"]
        Build --> SSH["3. Deploy via SSH"]
    end

    User["Usuário (Browser / PWA)"] --> CF["Cloudflare (DNS + Proxy + SSL/TLS)"]
    CF -->|"HTTPS 443 / HTTP 80"| Caddy["Container: vetapp-client-prod (Caddy + Blazor WASM)"]
    SSH -->|"docker compose pull & up -d"| VPS["VPS Linux (/opt/vetapp)"]
    GHCR -->|"Pull imagens"| VPS

    subgraph RedeInterna["Rede Interna Docker (vetapp_prod_internal)"]
        Caddy -->|"/api/*"| Api["Container: vetapp-api-prod (.NET 10)"]
        Api -->|"TCP 1433"| SQL["Container: vetapp-sqlserver-prod (SQL Server 2025)"]
    end
```

### Por que compilar no GitHub Actions e publicar no GHCR?
* **Zero sobrecarga na VPS:** compilar `.NET 10` e `Blazor WebAssembly` consome bastante CPU e RAM; fazer isso nos runners do GitHub mantém a VPS estável em produção.
* **Qualidade garantida:** o deploy só ocorre se **100% dos testes** passarem na etapa anterior.
* **Rollback instantâneo:** cada deploy gera imagens versionadas com o SHA do commit (`sha-xxxxxxx`), permitindo voltar a uma versão anterior em segundos.

---

## 2. Pré-requisitos

* Repositório do projeto hospedado no **GitHub**.
* **VPS Linux** (recomendado: Ubuntu 22.04/24.04 LTS, mínimo **2 vCPU e 4 GB de RAM**, considerando o consumo do SQL Server 2025 + API).
* **Domínio próprio** (ex.: `seudominio.com.br`) com conta gratuita na **Cloudflare**.
* Acesso SSH inicial à VPS.

---

## 3. Passo 1 — Preparar a VPS de Produção

Conecte-se à sua VPS e execute as configurações abaixo.

### 3.1. Criar usuário dedicado para deploy

Evite fazer deploy como `root`. Crie um usuário `deploy`:

```bash
sudo adduser --disabled-password --gecos "" deploy
sudo usermod -aG sudo deploy
```

### 3.2. Instalar Docker Engine e Docker Compose v2

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker deploy
```

Valide a instalação:

```bash
docker --version
docker compose version
```

### 3.3. Configurar o Firewall (UFW)

Libere apenas SSH, HTTP e HTTPS. A porta `1433` do SQL Server **não** deve ser exposta (o `docker-compose.prod.yml` já isola o banco na rede interna `vetapp_prod_internal`).

```bash
sudo ufw allow 22/tcp
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw enable
sudo ufw status
```

### 3.4. Gerar chave SSH exclusiva para o GitHub Actions

Na sua máquina local (ou na própria VPS), gere um par de chaves **ED25519** sem senha (*passphrase*) para automação:

```bash
ssh-keygen -t ed25519 -C "github-actions-vetapp" -f ~/.ssh/vetapp_deploy -N ""
```

Copie o conteúdo da **chave pública** (`~/.ssh/vetapp_deploy.pub`) para o arquivo `/home/deploy/.ssh/authorized_keys` na VPS:

```bash
sudo mkdir -p /home/deploy/.ssh
sudo nano /home/deploy/.ssh/authorized_keys
# Cole o conteúdo de vetapp_deploy.pub, salve e ajuste as permissões:
sudo chmod 700 /home/deploy/.ssh
sudo chmod 600 /home/deploy/.ssh/authorized_keys
sudo chown -R deploy:deploy /home/deploy/.ssh
```

> **Importante:** Guarde o conteúdo da **chave privada** (`~/.ssh/vetapp_deploy`) para cadastrar como Secret no GitHub no Passo 5. Nunca versione chaves privadas no repositório.

### 3.5. Criar diretório da aplicação e o arquivo `.env` de produção

```bash
sudo mkdir -p /opt/vetapp
sudo chown -R deploy:deploy /opt/vetapp
```

Gere uma chave JWT segura (mínimo 32 bytes) para usar no `.env`:

```bash
openssl rand -base64 48
```

Crie o arquivo `/opt/vetapp/.env` na VPS (nunca no Git):

```bash
nano /opt/vetapp/.env
```

Preencha com base no [`.env.example`](../../.env.example), ajustando para produção:

```dotenv
# --- Imagens e Versão ---
APP_VERSION=latest
TZ=America/Sao_Paulo

# --- SQL Server 2025 ---
SQLSERVER_PID=Express
SQLSERVER_SA_PASSWORD=TroquePorUmaSenhaMuitoForte!2026

# --- Banco de Dados (apontando para o container interno `sqlserver`) ---
DB_CONNECTION_STRING=Server=sqlserver,1433;Database=VetAppDb;User Id=sa;Password=TroquePorUmaSenhaMuitoForte!2026;TrustServerCertificate=True;Encrypt=True;

# --- Autenticação JWT ---
JWT_SECRET_KEY=COLE_AQUI_A_CHAVE_GERADA_COM_OPENSSL
JWT_ISSUER=VetApp.Api
JWT_AUDIENCE=VetApp.Client
JWT_EXPIRATION_MINUTES=60

# --- CORS (use exatamente a URL HTTPS do seu domínio) ---
CORS_ALLOWED_ORIGINS=https://app.seudominio.com.br

# --- Caddy / Blazor WASM PWA ---
# Use o seu domínio para HTTPS automático via Let's Encrypt (recomendado com Cloudflare Full Strict)
# OU use :80 caso utilize Cloudflare Tunnel / Load Balancer externo
SITE_ADDRESS=app.seudominio.com.br
HTTP_PORT=80
HTTPS_PORT=443

# Deixe vazio para o Blazor usar o proxy interno `/api/*` do Caddy na mesma origem
CLIENT_API_BASE_URL=
```

Proteja o arquivo `.env` para que apenas o usuário `deploy` possa lê-lo:

```bash
chmod 600 /opt/vetapp/.env
```

---

## 4. Passo 2 — Configurar DNS e SSL/TLS na Cloudflare

### 4.1. Adicionar o domínio à Cloudflare

1. Acesse o painel da [Cloudflare](https://dash.cloudflare.com/) e clique em **Add a domain** (Adicionar domínio).
2. Informe o seu domínio (ex.: `seudominio.com.br`) e selecione o plano **Free**.
3. A Cloudflare exibirá dois **Nameservers** (ex.: `ada.ns.cloudflare.com` e `bob.ns.cloudflare.com`).
4. Acesse o painel do seu registrador de domínio (ex.: **Registro.br**, GoDaddy, Namecheap) e substitua os servidores DNS atuais pelos Nameservers fornecidos pela Cloudflare.
5. Aguarde a propagação (normalmente de 15 minutos a algumas horas) até o status na Cloudflare ficar **Active**.

### 4.2. Criar os registros DNS

No menu lateral da Cloudflare, acesse **DNS → Records** e adicione:

| Tipo | Nome | Conteúdo (IPv4) | Status do Proxy | TTL | Finalidade |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `A` | `app` (ou `@` para raiz) | `<IP_PUBLICO_DA_VPS>` | **Proxied (Nuvem Laranja)** | Auto | Acesso HTTPS dos usuários ao VetApp |
| `A` | `ssh` *(opcional)* | `<IP_PUBLICO_DA_VPS>` | **DNS only (Nuvem Cinza)** | Auto | Acesso SSH/Deploy (a nuvem laranja bloqueia porta 22) |

> **Atenção sobre SSH:** O proxy da Cloudflare (nuvem laranja) só encaminha tráfego HTTP/HTTPS. Para conectar o GitHub Actions via SSH na VPS, use o **IP público direto** da VPS ou um subdomínio dedicado com **nuvem cinza (DNS only)**.

### 4.3. Configurar SSL/TLS (Evitando loop de redirecionamento)

No menu lateral, vá em **SSL/TLS → Overview** e escolha o modo compatível com a variável `SITE_ADDRESS` do seu `.env`:

#### Opção A — Recomendada: **Full (strict)** com HTTPS automático do Caddy
* **Na Cloudflare:**
  * **SSL/TLS → Overview:** selecione **Full (strict)**.
  * **SSL/TLS → Edge Certificates:** ative **Always Use HTTPS** e defina **Minimum TLS Version** como `TLS 1.2`.
* **Na VPS (`.env`):**
  * `SITE_ADDRESS=app.seudominio.com.br`
* **Observação na primeira emissão do certificado:** o Caddy obtém e renova certificados Let's Encrypt automaticamente pela porta `80` (desafio HTTP-01). Se no primeiro deploy o Caddy não conseguir emitir o certificado por causa do redirecionamento da Cloudflare, alterne temporariamente o registro `A` de `app` para **DNS only (nuvem cinza)** por 2 minutos até o certificado ser emitido, e depois volte para **Proxied (nuvem laranja)**.
* **Alternativa sem renovação HTTP-01:** você pode gerar um **Origin Certificate** gratuito na Cloudflare (**SSL/TLS → Origin Server → Create Certificate**, válido por até 15 anos) e montá-lo no container do Caddy.

#### Opção B — **NUNCA** use `Flexible` com `SITE_ADDRESS=app.seudominio.com.br`
* O modo `Flexible` faz a Cloudflare falar em HTTP (porta 80) com a VPS. Se o Caddy estiver configurado com domínio real (`SITE_ADDRESS=app.seudominio.com.br`), o Caddy redirecionará para HTTPS e causará o erro **`ERR_TOO_MANY_REDIRECTS`**.
* Use `SITE_ADDRESS=:80` **somente** se o TLS for terminado por um proxy reverso externo na frente do container (como **Cloudflare Tunnel / `cloudflared`** ou um Load Balancer gerenciado).

### 4.4. Ajustes essenciais na Cloudflare para Blazor WebAssembly PWA

Para evitar problemas de cache antigo no Service Worker ou falhas no carregamento do Blazor WASM:

1. **Desativar Rocket Loader:**
   * Vá em **Speed → Optimization → Content Optimization** e **desative o Rocket Loader** (ele reescreve tags `<script>` e pode quebrar o boot do Blazor WebAssembly).
2. **Regras de Cache (Cache → Cache Rules):**
   * Crie uma regra **Bypass Cache** para:
     * URI Path starts with `/api/`
     * URI Path equals `/index.html`
     * URI Path equals `/service-worker.js`
     * URI Path equals `/service-worker-assets.js`
     * URI Path equals `/manifest.webmanifest`
     * URI Path equals `/appsettings.json`
   * O [`Caddyfile`](../../src/VetApp.Client/Caddyfile) já envia `Cache-Control: no-cache, no-store, must-revalidate` para esses arquivos e `immutable` para `/_framework/*`. A regra na Cloudflare garante que nenhum cache de borda sobrescreva esse comportamento.

---

## 5. Passo 3 — Arquivo de Override do Docker Compose para GHCR

O [`docker-compose.prod.yml`](../../docker-compose.prod.yml) possui blocos `build:` locais. Para que a VPS baixe diretamente as imagens pré-compiladas do **GHCR** sem compilar código no servidor, o repositório já conta com o arquivo [`docker-compose.ghcr.yml`](../../docker-compose.ghcr.yml):

```yaml
# docker-compose.ghcr.yml
# Sobrescreve os nomes das imagens de produção para usar o GitHub Container Registry (GHCR)
services:
  api:
    image: ghcr.io/${GHCR_OWNER}/vetapp-api:${APP_VERSION:-latest}

  client:
    image: ghcr.io/${GHCR_OWNER}/vetapp-client:${APP_VERSION:-latest}
```

> Substitua ou informe `GHCR_OWNER` em letras **minúsculas** (nome do seu usuário ou organização no GitHub). Você pode passá-lo via variável de ambiente no comando do GitHub Actions ou adicioná-lo ao `/opt/vetapp/.env`.

---

## 6. Passo 4 — Configurar Secrets e Environment no GitHub

No seu repositório no GitHub:

1. Acesse **Settings → Environments** e crie um ambiente chamado `production`.
   * *(Opcional)* Em **Deployment branches and tags**, restrinja para apenas a branch `main`.
   * *(Opcional)* Ative **Required reviewers** se quiser aprovação manual antes de cada deploy.
2. Acesse **Settings → Secrets and variables → Actions** (ou diretamente nos Secrets do environment `production`) e cadastre:

| Secret | Exemplo de Valor | Descrição |
| :--- | :--- | :--- |
| `VPS_HOST` | `203.0.113.10` | IP público da VPS (ou subdomínio DNS-only / nuvem cinza) |
| `VPS_PORT` | `22` | Porta SSH da VPS |
| `VPS_USER` | `deploy` | Usuário Linux criado no Passo 1 |
| `VPS_SSH_KEY` | `-----BEGIN OPENSSH PRIVATE KEY----- ...` | Conteúdo completo da chave privada (`vetapp_deploy`) |
| `VPS_APP_DIR` | `/opt/vetapp` | Diretório de deploy na VPS |

> **Permissão do GHCR:** O token automático `GITHUB_TOKEN` já consegue publicar imagens no GHCR quando o workflow declara `packages: write`. Para a VPS conseguir fazer `docker pull` de imagens privadas do GHCR, o workflow fará `docker login ghcr.io` usando o próprio `GITHUB_TOKEN` durante a sessão SSH (ou você pode criar um **Personal Access Token (classic)** com escopo `read:packages` caso queira executar `docker compose pull` manualmente na VPS).

---

## 7. Passo 5 — Workflow do GitHub Actions

O workflow de CI/CD já está configurado no repositório em [`.github/workflows/deploy.yml`](../../.github/workflows/deploy.yml). Ele executa toda a suíte de testes (`VetApp.sln` — unitários e integração) em `pull_request` e `push`, e publica/faz deploy automaticamente em `push` na `main` ou disparo manual (`workflow_dispatch`):

```yaml
name: CI/CD — Build, Test & Deploy (VetApp)

on:
  push:
    branches:
      - main
  workflow_dispatch: # Permite disparar o deploy manualmente pela aba Actions

concurrency:
  group: deploy-production
  cancel-in-progress: false

env:
  DOTNET_VERSION: "10.0.x"
  REGISTRY: ghcr.io

jobs:
  # ============================================================================
  # 1. CI — Build e execução dos testes (bloqueia o deploy se qualquer teste falhar)
  # ============================================================================
  test:
    name: Build & Testes (.NET 10)
    runs-on: ubuntu-latest

    steps:
      - name: Checkout do repositório
        uses: actions/checkout@v4

      - name: Configurar .NET SDK ${{ env.DOTNET_VERSION }}
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: ${{ env.DOTNET_VERSION }}

      - name: Restaurar dependências
        run: dotnet restore VetApp.sln

      - name: Compilar solução (Release)
        run: dotnet build VetApp.sln -c Release --no-restore

      - name: Executar toda a suíte de testes (Unit + Integration)
        run: dotnet test VetApp.sln -c Release --no-build --verbosity normal

  # ============================================================================
  # 2. Build das imagens Docker e publicação no GHCR
  # ============================================================================
  build-and-push:
    name: Build & Push Docker Images
    needs: test
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write

    outputs:
      image_tag: ${{ steps.vars.outputs.image_tag }}
      ghcr_owner: ${{ steps.vars.outputs.ghcr_owner }}

    steps:
      - name: Checkout do repositório
        uses: actions/checkout@v4

      - name: Definir tag da imagem e owner em minúsculas
        id: vars
        run: |
          echo "image_tag=sha-${GITHUB_SHA::7}" >> "$GITHUB_OUTPUT"
          echo "ghcr_owner=${GITHUB_REPOSITORY_OWNER,,}" >> "$GITHUB_OUTPUT"

      - name: Configurar Docker Buildx
        uses: docker/setup-buildx-action@v3

      - name: Login no GitHub Container Registry (GHCR)
        uses: docker/login-action@v3
        with:
          registry: ${{ env.REGISTRY }}
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}

      - name: Build & Push — VetApp.Api
        uses: docker/build-push-action@v6
        with:
          context: .
          file: src/VetApp.Api/Dockerfile
          push: true
          tags: |
            ${{ env.REGISTRY }}/${{ steps.vars.outputs.ghcr_owner }}/vetapp-api:${{ steps.vars.outputs.image_tag }}
            ${{ env.REGISTRY }}/${{ steps.vars.outputs.ghcr_owner }}/vetapp-api:latest
          cache-from: type=gha,scope=vetapp-api
          cache-to: type=gha,mode=max,scope=vetapp-api

      - name: Build & Push — VetApp.Client (Blazor WASM + Caddy)
        uses: docker/build-push-action@v6
        with:
          context: .
          file: src/VetApp.Client/Dockerfile
          push: true
          tags: |
            ${{ env.REGISTRY }}/${{ steps.vars.outputs.ghcr_owner }}/vetapp-client:${{ steps.vars.outputs.image_tag }}
            ${{ env.REGISTRY }}/${{ steps.vars.outputs.ghcr_owner }}/vetapp-client:latest
          cache-from: type=gha,scope=vetapp-client
          cache-to: type=gha,mode=max,scope=vetapp-client

  # ============================================================================
  # 3. CD — Deploy na VPS via SSH + Docker Compose
  # ============================================================================
  deploy:
    name: Deploy em Produção (VPS)
    needs: build-and-push
    runs-on: ubuntu-latest
    environment: production

    steps:
      - name: Checkout do repositório
        uses: actions/checkout@v4

      - name: Enviar arquivos Docker Compose para a VPS
        uses: appleboy/scp-action@v0.1.7
        with:
          host: ${{ secrets.VPS_HOST }}
          username: ${{ secrets.VPS_USER }}
          port: ${{ secrets.VPS_PORT }}
          key: ${{ secrets.VPS_SSH_KEY }}
          source: "docker-compose.prod.yml,docker-compose.ghcr.yml"
          target: ${{ secrets.VPS_APP_DIR }}

      - name: Executar atualização na VPS via SSH
        uses: appleboy/ssh-action@v1.2.0
        env:
          GHCR_TOKEN: ${{ secrets.GITHUB_TOKEN }}
          GHCR_USER: ${{ github.actor }}
          GHCR_OWNER: ${{ needs.build-and-push.outputs.ghcr_owner }}
          APP_VERSION: ${{ needs.build-and-push.outputs.image_tag }}
          APP_DIR: ${{ secrets.VPS_APP_DIR }}
        with:
          host: ${{ secrets.VPS_HOST }}
          username: ${{ secrets.VPS_USER }}
          port: ${{ secrets.VPS_PORT }}
          key: ${{ secrets.VPS_SSH_KEY }}
          envs: GHCR_TOKEN,GHCR_USER,GHCR_OWNER,APP_VERSION,APP_DIR
          script: |
            set -euo pipefail
            cd "$APP_DIR"

            echo "$GHCR_TOKEN" | docker login ghcr.io -u "$GHCR_USER" --password-stdin

            # Atualiza a stack usando a versão exata (SHA) recém-publicada
            GHCR_OWNER="$GHCR_OWNER" APP_VERSION="$APP_VERSION" \
              docker compose -f docker-compose.prod.yml -f docker-compose.ghcr.yml --env-file .env pull api client

            GHCR_OWNER="$GHCR_OWNER" APP_VERSION="$APP_VERSION" \
              docker compose -f docker-compose.prod.yml -f docker-compose.ghcr.yml --env-file .env up -d --remove-orphans

            # Aguarda os containers ficarem saudáveis
            echo "Aguardando healthchecks..."
            sleep 10
            docker compose -f docker-compose.prod.yml -f docker-compose.ghcr.yml ps

            # Remove imagens antigas não utilizadas (mantém volumes intactos)
            docker image prune -f
            docker logout ghcr.io
```

---

## 8. Passo 6 — Validar o Deploy Ponta a Ponta

Após fazer `git push origin main` e o workflow concluir com sucesso na aba **Actions** do GitHub, valide cada camada:

### 8.1. Verificar propagação DNS (Cloudflare)
```bash
dig +short app.seudominio.com.br
```
> Se o proxy (nuvem laranja) estiver ativo, o retorno será um IP da rede da Cloudflare (o que é esperado e oculta o IP real da sua VPS).

### 8.2. Verificar saúde da API e HTTPS
```bash
curl -i https://app.seudominio.com.br/api/v1/health
```
Esperado: `HTTP/2 200` com resposta de saúde da API.

### 8.3. Verificar containers e logs na VPS
```bash
cd /opt/vetapp
docker compose -f docker-compose.prod.yml -f docker-compose.ghcr.yml ps
docker logs --tail 50 vetapp-api-prod
docker logs --tail 50 vetapp-client-prod
```
Todos os três serviços (`vetapp-sqlserver-prod`, `vetapp-api-prod`, `vetapp-client-prod`) devem aparecer com status `Up (healthy)`.

### 8.4. Verificar o PWA no navegador
1. Acesse `https://app.seudominio.com.br`.
2. Abra o **DevTools → Application → Service Workers** e confirme que o Service Worker está registrado e ativo.
3. Confirme que o ícone de instalação do PWA aparece na barra de endereço.

---

## 9. Operação: Rollback e Backup

### 9.1. Como fazer Rollback rápido
Se uma versão apresentar problema em produção, basta subir o SHA anterior publicado no GHCR diretamente na VPS:

```bash
cd /opt/vetapp
GHCR_OWNER=seu-usuario-github APP_VERSION=sha-1a2b3c4 \
  docker compose -f docker-compose.prod.yml -f docker-compose.ghcr.yml --env-file .env up -d
```

### 9.2. Backup do SQL Server 2025
O volume `vetapp_sqlserver_prod_data` persiste os arquivos do banco. Agende um backup diário lógico (`.bak`) via `cron` na VPS enviando para um storage externo (ex.: Cloudflare R2, S3 ou Backblaze B2):

```bash
docker exec vetapp-sqlserver-prod /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SQLSERVER_SA_PASSWORD" -C \
  -Q "BACKUP DATABASE [VetAppDb] TO DISK = N'/var/opt/mssql/data/VetAppDb_$(date +%F).bak' WITH COMPRESSION, INIT"
```

---

## 10. Resolução de Problemas Comuns (Troubleshooting)

| Sintoma | Causa Provável | Solução |
| :--- | :--- | :--- |
| **`ERR_TOO_MANY_REDIRECTS`** ao acessar o domínio | Cloudflare em modo SSL `Flexible` + Caddy com `SITE_ADDRESS=app.seudominio.com.br` | Altere SSL/TLS na Cloudflare para **Full (strict)**. |
| **Timeout no SSH** durante o job `deploy` | `VPS_HOST` está apontando para um domínio com proxy **nuvem laranja** da Cloudflare | Use o IP público direto da VPS em `VPS_HOST` ou um subdomínio em modo **DNS only (nuvem cinza)**. |
| **Caddy não emite certificado Let's Encrypt** | Porta 80 bloqueada no firewall ou Cloudflare redirecionando o desafio HTTP-01 | Libere portas `80` e `443` no UFW; se necessário, deixe o DNS em **DNS only** por 2 minutos na primeira emissão e depois reative a nuvem laranja. |
| **Erro de CORS no navegador** | `CORS_ALLOWED_ORIGINS` no `.env` não bate exatamente com a URL acessada | Confira protocolo (`https://`), subdomínio e ausência de barra final (`/`) em `CORS_ALLOWED_ORIGINS`. |
| **SQL Server reiniciando (`unhealthy`)** | Memória RAM insuficiente na VPS (SQL Server 2025 requer mínimo de 2 GB livres) | Garanta uma VPS com pelo menos 4 GB de RAM ou configure swap temporário e revise `docker logs vetapp-sqlserver-prod`. |
| **PWA não atualiza após novo deploy** | Cache agressivo da Cloudflare em `/service-worker.js` ou `/index.html` | Crie a regra de **Bypass Cache** descrita no Passo 2.4 e faça *Purge Everything* na Cloudflare. |
