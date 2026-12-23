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
   - Tanto na criação quanto na edição, quando `AnimalId` é informado, valida-se via DI (`IAcessoModuleApi` e `IAnimaisModuleApi`) que o veterinário possui acesso ativo e que o animal pertence ao `ProprietarioId` da visita.
2. **Exportação Universal `.ics` (RFC 5545):**
   - `IcsCalendarGenerator` gera arquivos `text/calendar` padrão RFC 5545 (`VCALENDAR`/`VEVENT`, timestamps UTC, escape de caracteres) para importação em qualquer calendário (Google, Apple, Outlook) inclusive offline.
3. **Integração Opcional e Resiliente com Google Calendar (OAuth 2.0):**
   - Variáveis `GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET`, `GOOGLE_OAUTH_REDIRECT_URI` e `GOOGLE_TOKEN_ENCRYPTION_KEY` residem exclusivamente no `.env` e são **opcionais no startup** da API, permitindo execução local e CI sem credenciais Google.
   - Tokens OAuth (`AccessToken` e `RefreshToken`) são criptografados em repouso com **AES-256-GCM** (`AesGcmTokenCryptoService`). Caso o Google não retorne `refresh_token`, o campo não reutiliza o `access_token`, exigindo reconexão limpa após expiração.
   - O parâmetro `state` do fluxo OAuth é assinado com HMAC-SHA256 e expiração de 15 minutos para proteger o endpoint de callback contra CSRF. O endpoint `GET /api/v1/agenda/google/callback` negocia o cabeçalho `Accept`: redireciona navegadores (`text/html`) para `/agenda?google=conectado|erro` e retorna `200 OK` JSON para chamadas de API.
   - Falhas na Google Calendar API nunca bloqueiam o agendamento local: a operação persiste no SQL Server e retorna aviso não bloqueante (`AvisoSincronizacaoGoogle`) com possibilidade de nova tentativa manual (inclusive exclusão de evento para visitas canceladas).
4. **Experiência de Campo no Blazor WASM + Radzen:**
   - Tela `/agenda` com `RadzenScheduler` interativo (visões Dia/Semana/Mês, `SlotSelect` e `AppointmentSelect`), CRUD completo, filtro por status, re-sincronização manual com Google Calendar e download `.ics`.
   - Criação rápida de retorno a partir da ficha clínica (`NovoAtendimento.razor`) e do histórico clínico (`AnimalHistoricoClinico.razor`) via modal reutilizável `AgendarRetornoDialog`.

## Consequências

- **Positivas:** Alta resiliência em campo, proteção criptográfica dos tokens OAuth em repouso e compatibilidade universal via `.ics`.
- **Trade-offs:** A revogação manual de acesso no painel do Google exige reconexão pelo usuário caso o refresh token seja invalidado.
