#!/usr/bin/env bash
# ==============================================================================
# VetApp — Utilitário de QA para Simulação de Expiração de Trial (Etapa 8 / 6.2)
# ==============================================================================
# Uso:
#   ./scripts/e2e/simular-trial-expirado.sh expirar   usuario@exemplo.com
#   ./scripts/e2e/simular-trial-expirado.sh restaurar usuario@exemplo.com
#
# Lê credenciais exclusivamente do arquivo `.env` na raiz do repositório.
# Opera sobre o container `vetapp-sqlserver-e2e` (docker-compose.e2e.yml).
# ==============================================================================

set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Uso: $0 <expirar|restaurar> <email-do-usuario>" >&2
  exit 1
fi

ACAO="$1"
EMAIL="$2"
EMAIL_NORM="$(printf '%s' "$EMAIL" | tr '[:lower:]' '[:upper:]' | sed "s/'/''/g")"

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ENV_FILE="$REPO_ROOT/.env"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "Erro: arquivo .env não encontrado em $ENV_FILE" >&2
  exit 1
fi

set -a
# shellcheck source=/dev/null
source "$ENV_FILE"
set +a

DB_NAME="${E2E_SQLSERVER_DATABASE:-VetAppE2eDb}"
CONTAINER_NAME="${E2E_SQLSERVER_CONTAINER:-vetapp-sqlserver-e2e}"

if [[ -z "${SQLSERVER_SA_PASSWORD:-}" ]]; then
  echo "Erro: SQLSERVER_SA_PASSWORD não definido no .env" >&2
  exit 1
fi

case "$ACAO" in
  expirar)
    SQL="UPDATE [identity].[AspNetUsers] SET DataInicioTrialUtc = DATEADD(DAY, -20, SYSUTCDATETIME()), DataFimTrialUtc = DATEADD(DAY, -6, SYSUTCDATETIME()), StatusPlano = 1 WHERE NormalizedEmail = N'${EMAIL_NORM}'; SELECT @@ROWCOUNT AS LinhasAtualizadas;"
    ;;
  restaurar)
    SQL="UPDATE [identity].[AspNetUsers] SET DataInicioTrialUtc = SYSUTCDATETIME(), DataFimTrialUtc = DATEADD(DAY, 14, SYSUTCDATETIME()), StatusPlano = 1 WHERE NormalizedEmail = N'${EMAIL_NORM}'; SELECT @@ROWCOUNT AS LinhasAtualizadas;"
    ;;
  *)
    echo "Ação inválida: '$ACAO'. Use 'expirar' ou 'restaurar'." >&2
    exit 1
    ;;
esac

docker exec "$CONTAINER_NAME" /opt/mssql-tools18/bin/sqlcmd \
  -S localhost \
  -U sa \
  -P "$SQLSERVER_SA_PASSWORD" \
  -d "$DB_NAME" \
  -C \
  -Q "$SQL"
