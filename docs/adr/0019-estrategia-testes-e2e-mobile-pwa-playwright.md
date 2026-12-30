# ADR-0019: Estratégia de Testes E2E Mobile PWA com Playwright sobre Docker Compose Real

- **Status:** Aceito
- **Data:** 2026-12-23

## Contexto

Na conclusão da **Fase 6.1** da V2 do **VetApp**, todos os 9 módulos do backend já possuíam cobertura unitária (**xUnit** e **NUnit**) e de integração HTTP (`FluxoCampoV2PontaAPontaIntegrationTests` via `WebApplicationFactory` com SQLite em memória e dublês de MinIO/Google Calendar).

Entretanto, a **Fase 6.2** ([v2_roadmap.md](../../docs/roadmaps/v2_roadmap.md#L303-L312)) exige validar a experiência completa de campo no **Mobile PWA** (`VetApp.Client` em Blazor WebAssembly + Radzen Blazor + SQLite WASM + `<canvas>` + Service Worker), onde falhas reais de integração (CORS, proxy reverso Caddy `/api/*`, persistência no SQL Server 2025, upload S3 no MinIO, fila offline SQLite WASM e renderização responsiva em telas móveis) só aparecem quando o navegador executa a aplicação completa de ponta a ponta.

## Decisão

Adotar uma **estratégia híbrida de validação ponta a ponta para a V2**:

1. **Suíte Automatizada E2E Mobile PWA (`tests/VetApp.Tests.E2E`):**
   - Implementada com **Microsoft.Playwright** + **xUnit** em .NET 10, mantendo aderência à stack definida em `AGENTS.md`.
   - Executa em viewport móvel (`390×844`, `IsMobile = true`, `HasTouch = true`, `pt-BR`) contra a stack real isolada em `docker-compose.e2e.yml` (**SQL Server 2025 + MinIO + VetApp.Api + VetApp.Client/Caddy**), sem compartilhar volumes com o banco de desenvolvimento.
   - Protegida por `[Trait("Category", "E2E")]` e pelo atributo `[E2eFact]` (`E2E_ENABLED=true`), garantindo que `dotnet test VetApp.sln` em ambientes sem Docker continue verde e rápido, enquanto a execução completa E2E valida todas as 8 etapas da jornada de campo.
   - Zero acoplamento a `DbContext` internos dos módulos (referencia apenas `VetApp.Shared` e lê configurações/credenciais exclusivamente do `.env`).
2. **Validação Manual Complementar em Smartphone Físico:**
   - Recursos dependentes de hardware nativo ou conta externa real (leitura de QR Code pela câmera traseira, microfone real na *Web Speech API*, instalação PWA na tela inicial, *Web Share API* com WhatsApp e consentimento OAuth real do Google Calendar) permanecem cobertos pelo roteiro estruturado em [checklist-campo-v2-pwa.md](../qa/checklist-campo-v2-pwa.md), apoiado por `docker-compose.e2e.yml` e pelo utilitário `scripts/e2e/simular-trial-expirado.sh`.

## Consequências

### Positivas
- Valida ponta a ponta o fluxo real **Blazor WASM → Caddy → ASP.NET Core API → SQL Server 2025 + MinIO**, incluindo modo offline/reconexão no **SQLite WASM**, desenho de rubrica em `<canvas>` e bloqueio de trial expirado (`402 TRIAL_EXPIRED` → `/plano-expirado`).
- Captura automaticamente screenshots diagnósticas em `TestResults/e2e/` quando uma etapa falha.
- Mantém o banco de desenvolvimento protegido por volumes dedicados (`vetapp-e2e`).

### Negativas / Trade-offs
- A execução completa da suíte E2E requer Docker Compose ativo e o binário Chromium do Playwright instalado localmente.
- A validação final em aparelho físico (Android/iOS) continua necessária antes de grandes releases para atestar hardware (câmera/microfone) e políticas de PWA do sistema operacional.
