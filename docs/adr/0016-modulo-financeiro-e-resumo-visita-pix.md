# ADR-0016 — Módulo Financeiro, Rateio por Lote e Resumo da Visita com Pix no PDF

## Status

Aceito

## Data

2026-12-23

## Contexto

Na Fase 5 da V2 do VetApp, proprietários rurais precisam acompanhar os custos operacionais por cabeça e por lote (incluindo rateio automático de despesas coletivas entre os animais ativos do lote), e médicos veterinários precisam incluir opcionalmente um resumo financeiro da visita com dados de pagamento **Pix** (chave, código "Pix Copia e Cola" e QR Code) diretamente no PDF da Ficha de Atendimento Clínico.

## Decisão

1. **Novo Módulo Isolado `VetApp.Modules.Financeiro` (schema `financeiro`):**
   - `FinanceiroDbContext` dedicado com tabelas `LancamentosCustos` e `ResumosFinanceirosVisitas` e histórico de migrations isolado.
   - Comunicação exclusivamente via contratos públicos em DI: `IManejoModuleApi` (incluindo `ObterResumoLoteAsync` para validação de posse do lote e consolidação `PorLote`, além de `ListarLotesAtivosDoAnimalAsync` e `ContarAnimaisAtivosDoLoteAsync` para rateio por cabeça), `IAtendimentoClinicoModuleApi` (`ObterResumoAtendimentoAsync` para validação de existência e posse do atendimento em `SalvarResumoVisitaAsync` e `ObterResumoVisitaAsync`), `IAnimaisModuleApi`, `IAcessoModuleApi` e `IIdentidadeModuleApi`.
   - Exposição do contrato público `IFinanceiroModuleApi` consumido por `AtendimentoClinicoService` para anexar a seção financeira ao PDF quando `IncluirNoPdf == true`, sem dependências circulares de DI.
2. **Dados Pix no Perfil Veterinário (`Identidade`):**
   - Adição de `ChavePix`, `NomeBeneficiarioPix` e `CidadePix` (opcional, fallback `"BRASIL"`) em `VeterinarioPerfil`.
3. **Gerador Nativo Pix BR Code (EMVCo) + QR Code v1–12 (`VetApp.Shared`):**
   - Implementação de `PixPayloadGenerator` com cálculo oficial de CRC-16/CCITT-FALSE (`0x1021`), sanitização ASCII e suporte offline.
   - Extensão do `QrCodeSvgGenerator` de versões 1–6 (106 bytes) para versões 1–12 (até 287 bytes em Nível M com *Version Information* Golay(18,6)), garantindo renderização vetorial limpa de QR Codes Pix no QuestPDF sem dependências externas.

## Consequências

- **Positivas:** Isolamento modular preservado (9 schemas independentes), zero dependência de bibliotecas externas para Pix/QR Code, geração determinística e auditável do PDF da ficha clínica.
- **Trade-offs:** O rateio por lote utiliza a contagem atual de animais ativos do lote no momento da consulta; cenários futuros de histórico retroativo de lotação podem evoluir o contrato `IManejoModuleApi`.
