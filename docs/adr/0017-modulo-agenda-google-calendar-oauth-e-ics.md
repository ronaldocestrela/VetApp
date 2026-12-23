# ADR-0017 — Módulo Agenda, Exportação `.ics` (RFC 5545) e Google Calendar OAuth 2.0

## Status

Aceito

## Data

2026-12-23

## Contexto

Veterinários de grandes animais atendem múltiplas propriedades em regiões rurais com conectividade intermitente. A Fase 5 exige uma agenda integrada de visitas e retornos com exportação universal `.ics` e sincronização opcional com o **Google Calendar** via OAuth 2.0, sem comprometer o funcionamento local quando não houver credenciais Google configuradas ou quando a API externa estiver indisponível.

## Decisão

1. **Novo Módulo Isolado `VetApp.Modules.Agenda` (schema `agenda`):**
   - `AgendaDbContext` dedicado com `AgendamentosVisitas` e `IntegracoesGoogleCalendar`.
   - Veterinários gerenciam (criam, editam, concluem, cancelam e excluem) visitas; proprietários visualizam suas visitas e podem confirmar ou cancelar.
2. **Exportação Universal `.ics` (RFC 5545):**
   - `IcsCalendarGenerator` gera arquivos `text/calendar` padrão RFC 5545 (`VCALENDAR`/`VEVENT`, timestamps UTC, escape de caracteres) para importação em qualquer calendário (Google, Apple, Outlook) inclusive offline.
3. **Integração Opcional e Resiliente com Google Calendar (OAuth 2.0):**
   - Variáveis `GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET`, `GOOGLE_OAUTH_REDIRECT_URI` e `GOOGLE_TOKEN_ENCRYPTION_KEY` residem exclusivamente no `.env` e são **opcionais no startup** da API, permitindo execução local e CI sem credenciais Google.
   - Tokens OAuth (`AccessToken` e `RefreshToken`) são criptografados em repouso com **AES-256-GCM** (`AesGcmTokenCryptoService`).
   - O parâmetro `state` do fluxo OAuth é assinado com HMAC-SHA256 e expiração de 15 minutos para proteger o endpoint de callback contra CSRF.
   - Falhas na Google Calendar API nunca bloqueiam o agendamento local: a operação persiste no SQL Server e retorna aviso não bloqueante (`AvisoSincronizacaoGoogle`) com possibilidade de nova tentativa manual.

## Consequências

- **Positivas:** Alta resiliência em campo, proteção criptográfica dos tokens OAuth em repouso e compatibilidade universal via `.ics`.
- **Trade-offs:** A revogação manual de acesso no painel do Google exige reconexão pelo usuário caso o refresh token seja invalidado.
