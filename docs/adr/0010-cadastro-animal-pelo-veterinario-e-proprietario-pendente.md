# ADR-0010: Cadastro de Animal pelo Veterinário com Proprietário Pré-cadastrado (Pendente) e Fila Offline

- **Status:** Aceito
- **Data:** 2026-12-21
- **Decisores:** Time VetApp

## Contexto

Em atendimentos de campo com animais de grande porte, é comum que o proprietário não queira realizar seu cadastro imediato no VetApp no momento da consulta. Ainda assim, o veterinário precisa cadastrar o animal para registrar fichas clínicas e vacinas, mantendo o animal vinculado a um proprietário real para que, caso o proprietário decida criar conta no futuro, herde automaticamente todos os seus animais e histórico sem perda ou migração manual de dados. Além disso, o fluxo precisa operar offline em fazendas sem sinal de internet (PWA com SQLite WASM).

## Decisão

1. **Proprietário Pré-cadastrado (Pendente) no Módulo `Identidade`:**
   - Estendemos `ApplicationUser` com `TelefoneNormalizado` (apenas dígitos, 10 a 15 caracteres), `CadastroPendente` (`bool`, padrão `false`) e `CadastradoPorVeterinarioId` (`Guid?`).
   - Um proprietário pré-cadastrado nasce com `Ativo = false`, `CadastroPendente = true` e sem senha (impossibilitando login antes da ativação), exigindo apenas `NomeCompleto` e `Telefone` (com `Email` e dados da propriedade opcionais).
   - `IIdentidadeModuleApi` passa a expor `ObterOuCriarProprietarioPendenteAsync`, `ValidarProprietarioPendenteAsync` e `ListarProprietariosPendentesPorVeterinarioAsync`.
   - Caso o telefone ou e-mail informado já exista como **proprietário pendente**, o mesmo `UserId` é reutilizado sem expor animais de outros veterinários; caso já pertença a uma **conta ativa**, retorna `409 Conflict` orientando o veterinário a solicitar o código de acesso ao proprietário.

2. **Reivindicação Automática no Registro do Proprietário (`AuthService.RegistrarProprietarioAsync`):**
   - Ao se cadastrar normalmente, o sistema busca correspondência em proprietários pendentes por **e-mail** ou **telefone normalizado**.
   - Encontrando um pré-cadastro, ativa a conta mantendo o **mesmo `Guid`** (`Ativo = true`, `CadastroPendente = false`, definição de senha e atualização de perfil preservando dados opcionais já preenchidos), retornando `CadastroPendenteReivindicado = true` no `AuthResponseDto`.

3. **Permissões no Módulo `Animais` e Acesso Automático no Módulo `Acesso`:**
   - `Animal` passa a registrar `CadastradoPorVeterinarioId` (`Guid?`).
   - `POST /api/v1/animais/veterinario` valida/cria o proprietário pendente via `IIdentidadeModuleApi`, persiste o animal e concede acesso clínico automático e idempotente via `IAcessoModuleApi.ConcederAcessoAutomaticoAsync`.
   - Enquanto o proprietário estiver com `CadastroPendente == true`, o veterinário autor (`CadastradoPorVeterinarioId`) pode editar e inativar o animal. Assim que o proprietário ativa sua conta, apenas o proprietário pode editar/inativar o animal (mantendo-se o acesso clínico do veterinário até eventual revogação).

4. **Suporte Offline Completo (`VetApp.Client` — SQLite WASM):**
   - Criamos as tabelas locais `animais_pendentes` e `proprietarios_pendentes_cache` no SQLite WASM (`vetapp-offline.js`), e o status `StatusSincronizacao.Conflito`.
   - Ao cadastrar um animal offline, um `LocalAnimalId` temporário é gerado e adicionado ao cache de pacientes para permitir abertura imediata de fichas clínicas em campo.
   - `OfflineSyncService` sincroniza primeiro `animais_pendentes`, remapeando `LocalAnimalId` para o `AnimalId` remoto em todos os rascunhos de fichas clínicas locais antes de enviá-las. Em caso de `409 Conflict` no servidor, o animal é pausado em `StatusSincronizacao.Conflito` preservando o cadastro e todas as fichas clínicas vinculadas para revisão do veterinário.

## Consequências

### Positivas
- Mantém o `ProprietarioId` imutável em todos os módulos (`Animais`, `Acesso`, `Vacinacao`, `AtendimentoClinico`), eliminando qualquer necessidade de migração cruzada entre schemas quando o proprietário ativa sua conta.
- Preserva o modelo de consentimento do VetApp: proprietários já ativos continuam no controle de seus animais via código de acesso.
- Garante operação ininterrupta em campo sem internet, sem perda de fichas clínicas em caso de conflito de sincronização.

### Negativas / Trade-offs
- Exige `RequireUniqueEmail = false` na configuração do ASP.NET Core Identity para suportar pré-cadastros sem e-mail, transferindo a garantia de unicidade de e-mails não nulos para validações explícitas em `AuthService` e `IdentidadeModuleApi`.
- Introduz duas novas migrations EF Core (`AddProprietarioPendenteSupport` em `Identidade` e `AddCadastradoPorVeterinarioId` em `Animais`).
