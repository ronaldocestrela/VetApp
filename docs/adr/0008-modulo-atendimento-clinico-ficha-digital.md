# 0008 - Módulo de Atendimento Clínico (Ficha Digital) e Política de Prontuário

## Status

Aceito

## Data

2026-12-20

## Contexto

Na implementação da **Fase 5 (Módulo de Atendimento Clínico — Ficha Digital)** foi necessário modelar integralmente a **Ficha de Atendimento Clínico de Grandes Animais** preservando o isolamento físico do Monólito Modular, a privacidade clínica entre proprietários e veterinários e a agilidade de preenchimento em campo pelo celular:

1. **Isolamento de dados clínicos:** fichas clínicas e exames físicos por sistema corporal pertencem exclusivamente ao contexto clínico e não podem acoplar diretamente nos `DbContext`s de `Animais`, `Acesso` ou `Identidade`.
2. **Auditabilidade do prontuário:** atendimentos veterinários compõem o histórico sanitário/clínico do animal e exigem integridade após finalização.
3. **Agilidade em campo (emergências):** no atendimento a grandes animais em fazendas e haras, nem sempre todos os sistemas corporais ou parâmetros vitais são preenchidos em uma única consulta, sendo necessário equilibrar rigor de validação com praticidade.
4. **Continuidade assistencial:** um animal pode ser atendido ao longo da vida por mais de um médico veterinário autorizado pelo proprietário.

## Decisão

1. **Módulo físico `VetApp.Modules.AtendimentoClinico` no schema `clinico`:**
   - Criado `AtendimentoClinicoDbContext` isolado com tabelas `AtendimentosClinicos` e `ExamesSistemas` (relacionamento `1:N` com `DeleteBehavior.Cascade` e índice único `UX_ExamesSistemas_AtendimentoClinicoId_Sistema` impedindo duplicidade de sistema na mesma ficha).
   - Comunicação inter-módulos feita exclusivamente via DI padrão do .NET pelos contratos públicos `IAcessoModuleApi`, `IAnimaisModuleApi` e `IIdentidadeModuleApi` (incluindo enriquecimento em lote via `ObterResumosUsuariosAsync` para evitar consultas N+1).
2. **Prontuário imutável no MVP:**
   - Após a finalização (`POST /api/v1/atendimentos`), a ficha clínica é imutável no MVP, expondo apenas criação e consultas (`GET /api/v1/atendimentos/animal/{animalId}` e `GET /api/v1/atendimentos/{id}`).
3. **Validação pragmática de campo:**
   - Apenas `AnimalId` e `QueixaPrincipal` são obrigatórios para registrar o atendimento; os demais campos (Avaliação Geral, Funções Vitais, Exame por Sistemas e Conclusão) são opcionais, porém validados quanto a enums válidos, limites de caracteres e faixas fisiológicas plausíveis (`FC: 1–300 bpm`, `FR: 1–200 mpm`, `Temperatura: 25,0–46,0 °C`) quando preenchidos.
   - Sistemas corporais sem achados preenchidos no Wizard não são persistidos em `ExamesSistemas`.
4. **Autorização e continuidade clínica:**
   - A criação de fichas exige role `Veterinario` e permissão ativa verificada em `IAcessoModuleApi.VeterinarioPossuiAcessoAsync`.
   - O proprietário dono do animal e qualquer veterinário com acesso ativo visualizam o **histórico clínico completo** do animal (incluindo atendimentos anteriores realizados por outros veterinários), com bloqueio imediato (`403 Forbidden`) após revogação.

## Consequências

### Positivas
- Privacidade rigorosa e revogação instantânea herdadas diretamente de `IAcessoModuleApi`.
- Prontuário clínico íntegro, auditável e pronto para geração de laudo/receita em PDF na Fase 6.
- Experiência mobile-first ágil com Wizard em 6 etapas (`RadzenSteps`) e `RadzenAccordion` sob demanda.

### Negativas / Trade-offs
- Eventuais correções em fichas já finalizadas exigirão, em fases futuras, um fluxo explícito de adendo/retificação auditada em vez de sobrescrita direta.
