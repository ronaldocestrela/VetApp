# ADR-0018 — Período de Teste Gratuito de 14 Dias no Módulo Identidade

## Status

Aceito

## Data

2026-12-23

## Contexto

Substituindo modos de demonstração sem autenticação, a V2 do VetApp adota um período de teste gratuito de **14 dias** de acesso integral para todo novo usuário (`Proprietario` ou `Veterinario`), seguido por bloqueio gracioso de operações de escrita caso o plano não tenha sido ativado, mantendo os dados do usuário seguros para leitura e exportação.

## Decisão

1. **Modelagem em `ApplicationUser` (schema `identity`):**
   - Adição de `StatusPlano` (`Trial = 1`, `Ativo = 2`, `Expirado = 3`), `DataInicioTrialUtc` e `DataFimTrialUtc` (`DataInicioTrialUtc + 14 dias`).
   - Para proprietários pré-cadastrados por veterinários (`CadastroPendente = true`), a contagem de 14 dias inicia apenas quando o proprietário ativa efetivamente sua conta.
   - A migration inicializa contas pré-existentes no banco com 14 dias a partir da data da migração para evitar bloqueios abruptos em ambientes em uso.
2. **Claims JWT e Consulta de Perfil:**
   - Emissão das claims `plan_status` e `trial_ends_at` no JWT e retorno de `StatusPlano`, `DataFimTrialUtc` e `DiasRestantesTrial` em `GET /api/v1/auth/me`.
3. **Bloqueio Gracioso via Middleware (`402 Payment Required`) e Persistência da Expiração:**
   - Adição de `ErrorType.PaymentRequired` mapeado para HTTP `402 Payment Required`, distinguindo semanticamente plano expirado de falta de permissão (`403 Forbidden`).
   - `TrialStatusMiddleware` valida o status efetivo em tempo real via `IIdentidadeModuleApi.ObterStatusPlanoEfetivoAsync` para métodos de escrita (`POST`, `PUT`, `PATCH`, `DELETE`), isentando estritamente as rotas públicas de autenticação/cadastro (`/api/v1/auth/login`, `/api/v1/auth/registrar-proprietario`, `/api/v1/auth/registrar-veterinario`) e `/health`, retornando `ProblemDetails` com `errorCode = "TRIAL_EXPIRED"`. Rotas autenticadas de escrita de perfil (`/api/v1/auth/veterinario/assinatura`, `/api/v1/auth/veterinario/pix`) também são bloqueadas quando o trial expira.
   - Na primeira detecção de vencimento (`StatusPlano == Trial && utcNow > DataFimTrialUtc`), o módulo `Identidade` persiste `StatusPlano = Expirado` de forma lazy (uma única atualização no banco), mantendo `AsNoTracking()` no caminho rápido para todas as demais requisições.
   - Requisições `GET` permanecem liberadas para leitura e exportação de dados/PDFs.
4. **Experiência no PWA (`VetApp.Client`) e Resiliência Offline:**
   - Banner discreto no `MainLayout.razor` exibindo os dias restantes (destacado nos últimos 3 dias), com leitura imediata pelas claims do JWT (offline) e sincronização com `GET /api/v1/auth/me` quando online.
   - Interceptor `AuthorizationMessageHandler` redireciona HTTP `402` para `/plano-expirado`, onde o usuário visualiza os dados da conta, acessa telas em modo somente leitura e pode revalidar a ativação do plano sem precisar refazer login.
   - Em `OfflineSyncService`, respostas HTTP `402` (`TRIAL_EXPIRED`) preservam integralmente animais, fichas clínicas, vacinas e pesagens em `StatusSincronizacao.PendenteEnvio` (nunca marcando como `Erro`) e sinalizam `TrialExpirado = true` em `ResultadoSincronizacaoDto`.

## Consequências

- **Positivas:** Separação clara entre autorização (`403`) e status comercial (`402`), revogação imediata mesmo com JWT já emitido e preservação integral dos dados clínicos para leitura.
- **Trade-offs:** Requisições de escrita autenticadas realizam uma consulta leve `AsNoTracking` ao status do plano; em escala futura pode ser adicionado cache curto em memória.
