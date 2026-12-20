# 0007 - Módulo Acesso, Convites Temporários e Promoção de Contratos Inter-Módulos

## Status

Aceito

## Data

2026-12-20

## Contexto

Na implementação da **Fase 4 (Controle de Acesso e Permissões — Dono ↔ Veterinário)** surgiram decisões arquiteturais e de domínio para manter o isolamento físico do Monólito Modular e garantir privacidade estrita no compartilhamento de animais:

1. **Enriquecimento de dados sem acoplamento entre módulos:** `VetApp.Modules.Acesso` precisa exibir dados de médicos veterinários e proprietários (nome, e-mail, CRMV/UF) e metadados de animais autorizados (`Nome`, `Especie`, `Raca`), sem referenciar os projetos `VetApp.Modules.Identidade` ou `VetApp.Modules.Animais` nem seus `DbContext`s.
2. **Substituição do fallback *fail-closed*:** o `DenyAllAcessoModuleApi` (ADR-0006) precisa dar lugar à implementação real persistida no schema `acesso`, refletindo concessões e revogações imediatamente em `Animais` e `Vacinacao`.
3. **Ciclo de vida de convites e histórico de permissões:** era necessário definir a política de múltiplos convites pendentes, comportamento em caso de resgate duplicado e preservação de histórico após revogação.

## Decisão

1. **Promoção de `IIdentidadeModuleApi` para `VetApp.Shared.Contracts.Modules` e consultas em lote:**
   - `IIdentidadeModuleApi` foi movida para `VetApp.Shared.Contracts.Modules` e estendida com `ObterResumosUsuariosAsync(IReadOnlyCollection<Guid>)`.
   - `IAnimaisModuleApi` foi estendida com `ListarResumosAnimaisAsync(IReadOnlyCollection<Guid>)` (retornando apenas animais ativos).
   - Isso elimina consultas N+1 nas listagens de acessos e pacientes mantendo isolamento físico total entre projetos de módulo.
2. **Substituição definitiva de `DenyAllAcessoModuleApi` por `VetApp.Modules.Acesso`:**
   - `AddAcessoModule` registra `AcessoDbContext` (schema `acesso`), `IAcessoService` e `AcessoModuleApi` como implementação oficial de `IAcessoModuleApi`.
3. **Regras de domínio para convites e permissões:**
   - Códigos de convite possuem **8 caracteres alfanuméricos maiúsculos** gerados via `RandomNumberGenerator` com alfabeto sem ambiguidade visual (`0/O` e `1/I` excluídos), validade de **24 horas** e **uso único**.
   - São permitidos **múltiplos convites pendentes simultâneos** por animal.
   - Se um veterinário que **já possui acesso ativo** tentar resgatar um novo código para o mesmo animal, a operação retorna `409 Conflict` (`Acesso.JaAutorizado`) **sem consumir** o convite.
   - Um novo resgate após revogação anterior cria um **novo registro** em `AcessosVeterinarios`, preservando integralmente o histórico auditável de concessões e revogações (`DataConcessaoUtc` e `DataRevogacaoUtc`).

## Consequências

### Positivas
- Privacidade imediata: a revogação (`Ativo = false`) bloqueia instantaneamente leituras e escritas em `Animais`, `Vacinacao` e futuros módulos (como `AtendimentoClinico`).
- Histórico completo de acessos preservado para auditoria do proprietário.
- Zero acoplamento direto entre projetos em `src/Modules/` e sem problema de consultas N+1.

### Negativas / Trade-offs
- O contrato `IIdentidadeModuleApi` e o método em lote de `IAnimaisModuleApi` passam a compor a superfície pública de `VetApp.Shared`, exigindo disciplina para manter apenas DTOs leves de resumo.
