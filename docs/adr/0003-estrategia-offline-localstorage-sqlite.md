# 0003 - Estratégia Offline PWA com LocalStorage e SQLite WASM

## Status

Aceito

## Data

2026-12-20

## Contexto

O atendimento clínico de animais de grande porte (bovinos, equinos, caprinos) ocorre majoritariamente em propriedades rurais, haras e pastagens onde a conexão móvel é instável ou totalmente ausente. Perder uma **Ficha de Atendimento Clínico** preenchida em campo compromete diretamente a adoção do **VetApp**.

O frontend (`VetApp.Client`) é desenvolvido em **Blazor WebAssembly Standalone (PWA)** com **Radzen Blazor**, `manifest.webmanifest` e `service-worker.published.js`, exigindo uma estratégia clara de armazenamento local que equilibre simplicidade para dados de sessão e robustez estrutural para dados clínicos offline.

## Decisão

Adotar uma estratégia híbrida de persistência offline no cliente combinando **LocalStorage** e **SQLite (WASM)** com responsabilidades estritamente separadas:

1. **LocalStorage (dados leves de sessão e preferências):**
   - Token JWT de autenticação e metadados mínimos de sessão lidos pelo `JwtAuthenticationStateProvider`;
   - Preferências de interface (ex.: tema e configurações locais do usuário).
2. **SQLite (WASM) (dados clínicos estruturados e fila offline):**
   - Persistência de rascunhos da **Ficha de Atendimento Clínico** preenchidos no fluxo Wizard, controlados por `StatusSincronizacao` (`Rascunho`, `PendenteEnvio`, `Sincronizado`);
   - Cache local dos animais autorizados para consulta básica pelo veterinário quando estiver sem sinal;
   - Fila de sincronização com envio manual ("Sincronizar Rascunhos") e automático ao detectar retorno da conectividade (`navigator.onLine`).
3. **Cache de aplicação via Service Worker:**
   - `manifest.webmanifest` configurado para instalação em modo `standalone` (Android/iOS) e `service-worker.published.js` responsável pelo cache de assets estáticos e binários WASM.

## Consequências

### Positivas
- Continuidade operacional em campo: o veterinário consulta dados essenciais do animal e preenche toda a ficha clínica sem depender de internet.
- Separação limpa entre armazenamento chave-valor simples (`LocalStorage`) e dados relacionais/estruturados (`SQLite` WASM), evitando serialização frágil de grandes volumes em `LocalStorage`.
- Base sólida para indicadores de conectividade (`Online` / `Offline`) e sincronização confiável.

### Negativas / Trade-offs
- Aumento do tamanho inicial do pacote WASM devido ao runtime do SQLite no navegador.
- Complexidade adicional no frontend para controlar estados de sincronização, reenvio em caso de falha de rede e limpeza do armazenamento local ao encerrar a sessão.

### Riscos e Mitigações
- **Risco:** token JWT expirar enquanto o veterinário trabalha offline, impedindo o envio imediato ao reconectar → **Mitigação:** preservar os rascunhos no SQLite com status `PendenteEnvio`, solicitar reautenticação ao detectar HTTP `401` e retomar a sincronização sem perda de dados.
- **Risco:** exposição de token ou dados clínicos em dispositivo compartilhado ou via XSS → **Mitigação:** limpar `LocalStorage` e dados sensíveis em cache no logout, evitar renderização de HTML não sanitizado e restringir políticas de CORS na API.
