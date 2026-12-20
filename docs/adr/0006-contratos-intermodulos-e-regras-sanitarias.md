# 0006 - Contratos Inter-Módulos em VetApp.Shared, Fallback Fail-Closed de Acesso e Regras Sanitárias

## Status

Aceito

## Data

2026-12-20

## Contexto

Na implementação da **Fase 3 (Módulo do Proprietário — Animais e Vacinação)** surgiram três decisões arquiteturais e de domínio importantes:

1. **Comunicação entre módulos fisicamente isolados:** `VetApp.Modules.Vacinacao` precisa consultar a existência e propriedade de um animal (`IAnimaisModuleApi`), e tanto `Animais` quanto `Vacinacao` precisam consultar permissões de veterinários (`IAcessoModuleApi`). Referenciar diretamente o projeto de outro módulo quebraria a barreira de compilação definida no ADR-0005.
2. **Ordem incremental do roadmap (Fase 3 antes da Fase 4):** o módulo `Acesso` será implementado na Fase 4, mas os fluxos de `Animais` e `Vacinacao` já devem contemplar a validação de veterinários autorizados com segurança desde a Fase 3.
3. **Regras sanitárias do cartão de vacinação e soft delete de animais:** era necessário padronizar a janela de alerta de vencimento, a validação de datas de aplicação e o comportamento de consultas para animais inativados.

## Decisão

1. **Contratos inter-módulos em `VetApp.Shared.Contracts.Modules`:** interfaces públicas de comunicação entre módulos (`IAnimaisModuleApi` e `IAcessoModuleApi`) e seus DTOs de resumo residem em `VetApp.Shared`. Assim, cada módulo em `src/Modules/` referencia apenas `VetApp.Shared`, mantendo isolamento físico total entre `DbContext`s e entidades internas.
2. **Implementação padrão *fail-closed* (`DenyAllAcessoModuleApi`):** registrada em `VetApp.Api` via `TryAddScoped<IAcessoModuleApi, DenyAllAcessoModuleApi>()` até a entrada do módulo `Acesso` na Fase 4, garantindo que veterinários sem autorização explícita recebam `403 Forbidden` em runtime enquanto os testes TDD validam ambos os cenários via stubs.
3. **Regras sanitárias e soft delete padronizadas:**
   - Janela de `ProximaDoVencimento` definida em **30 dias** (`ProximaDose < hoje` → `Vencida`; `hoje <= ProximaDose <= hoje + 30 dias` → `ProximaDoVencimento`; demais casos → `EmDia`).
   - `DataAplicacao` não pode ser futura (`DataAplicacao <= hoje`) e `ProximaDose`, quando informada, deve ser `>= DataAplicacao`.
   - Suporte a `PUT` e `DELETE` em `/api/v1/animais/{animalId}/vacinas/{id}` restritos ao proprietário dono do animal ou ao autor do lançamento.
   - Animais inativados (`Ativo = false`) são ocultados da listagem padrão e retornam `404 Not Found` em consultas diretas, edições e novos lançamentos sanitários.

## Consequências

### Positivas
- Zero acoplamento de projeto entre módulos de domínio (`Animais` e `Vacinacao` desconhecem os `DbContext`s um do outro).
- Transição transparente para a Fase 4: basta registrar a implementação real de `IAcessoModuleApi` no módulo `Acesso` sem alterar código em `Animais` ou `Vacinacao`.
- Regras sanitárias determinísticas e testáveis via `TimeProvider`.

### Negativas / Trade-offs
- `VetApp.Shared` passa a conter as interfaces de contrato entre módulos (mantendo apenas assinaturas leves e DTOs públicos, sem dependências de infraestrutura).
