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
3. **Bloqueio Gracioso via Middleware (`402 Payment Required`):**
   - Adição de `ErrorType.PaymentRequired` mapeado para HTTP `402 Payment Required`, distinguindo semanticamente plano expirado de falta de permissão (`403 Forbidden`).
   - `TrialStatusMiddleware` valida o status efetivo em tempo real via `IIdentidadeModuleApi.ObterStatusPlanoEfetivoAsync` para métodos de escrita (`POST`, `PUT`, `PATCH`, `DELETE`, exceto `/api/v1/auth/*` e `/health`), retornando `ProblemDetails` com `errorCode = "TRIAL_EXPIRED"`.
   - Requisições `GET` permanecem liberadas para leitura e exportação de dados/PDFs.
4. **Experiência no PWA (`VetApp.Client`):**
   - Banner discreto no `MainLayout.razor` exibindo os dias restantes (destacado nos últimos 3 dias), interceptor `AuthorizationMessageHandler` redirecionando HTTP `402` para a página `/plano-expirado`.

## Consequências

- **Positivas:** Separação clara entre autorização (`403`) e status comercial (`402`), revogação imediata mesmo com JWT já emitido e preservação integral dos dados clínicos para leitura.
- **Trade-offs:** Requisições de escrita autenticadas realizam uma consulta leve `AsNoTracking` ao status do plano; em escala futura pode ser adicionado cache curto em memória.
