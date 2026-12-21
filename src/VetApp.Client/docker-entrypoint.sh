#!/bin/sh
set -eu

# Gera wwwroot/appsettings.json em tempo de execução sem necessidade de rebuild da imagem.
# Quando API_BASE_URL estiver vazio, o Blazor WASM utiliza a própria origem (proxy /api/* do Caddy).
if [ -n "${API_BASE_URL:-}" ]; then
    escaped_url=$(printf '%s' "$API_BASE_URL" | sed 's/\\/\\\\/g; s/"/\\"/g')
    printf '{\n  "ApiBaseUrl": "%s"\n}\n' "$escaped_url" > /srv/vetapp/appsettings.json
else
    printf '{}\n' > /srv/vetapp/appsettings.json
fi

exec caddy run --config /etc/caddy/Caddyfile --adapter caddyfile
