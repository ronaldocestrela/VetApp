# Architecture Decision Records (ADRs) — VetApp

Este diretório concentra os **Architecture Decision Records (ADRs)** do **VetApp**, mantendo a documentação viva das decisões arquiteturais mais relevantes do projeto.

## Convenções

- **Nomenclatura:** `NNNN-titulo-em-kebab-case.md` (numeração sequencial de 4 dígitos, ex.: `0005-geracao-pdf-atendimento.md`).
- **Template obrigatório:** toda nova decisão deve partir de [template.md](./template.md), mantendo as seções `Status`, `Data`, `Contexto`, `Decisão` e `Consequências`.
- **Ciclo de vida (`Status`):**
  - `Proposto` — em discussão ou aguardando validação;
  - `Aceito` — decisão vigente adotada pelo time;
  - `Rejeitado` — alternativa avaliada e descartada;
  - `Substituído por ADR-XXXX` — substituído por uma decisão posterior (sem apagar o histórico);
  - `Obsoleto` — deixou de se aplicar por mudança de contexto.
- **Segurança:** nunca inclua credenciais, strings de conexão reais ou chaves secretas em ADRs.

## Índice de ADRs

| ID | Título | Status | Data | Arquivo |
| :--- | :--- | :--- | :--- | :--- |
| Template | Modelo Padrão de ADR | Referência | 2026-12-20 | [template.md](./template.md) |
| ADR-0001 | Monólito Modular com Injeção de Dependência Padrão do .NET | Aceito | 2026-12-20 | [0001-monolito-modular-com-di-padrao.md](./0001-monolito-modular-com-di-padrao.md) |
| ADR-0002 | Autenticação com ASP.NET Core Identity e JWT Bearer Token | Aceito | 2026-12-20 | [0002-autenticacao-identity-jwt.md](./0002-autenticacao-identity-jwt.md) |
| ADR-0003 | Estratégia Offline PWA com LocalStorage e SQLite WASM | Aceito | 2026-12-20 | [0003-estrategia-offline-localstorage-sqlite.md](./0003-estrategia-offline-localstorage-sqlite.md) |
| ADR-0004 | Padrão `Result<T>` para Fluxo de Negócio e TDD Obrigatório | Aceito | 2026-12-20 | [0004-padrao-result-t-e-tdd.md](./0004-padrao-result-t-e-tdd.md) |
| ADR-0005 | Isolamento Físico de Módulos, Unicidade Composta de CRMV e Testes com SQLite In-Memory | Aceito | 2026-12-20 | [0005-isolamento-fisico-modulos-e-identidade.md](./0005-isolamento-fisico-modulos-e-identidade.md) |
| ADR-0006 | Contratos Inter-Módulos em VetApp.Shared, Fallback Fail-Closed de Acesso e Regras Sanitárias | Aceito | 2026-12-20 | [0006-contratos-intermodulos-e-regras-sanitarias.md](./0006-contratos-intermodulos-e-regras-sanitarias.md) |
| ADR-0007 | Módulo Acesso, Convites Temporários e Promoção de Contratos Inter-Módulos | Aceito | 2026-12-20 | [0007-modulo-acesso-convites-e-permissoes.md](./0007-modulo-acesso-convites-e-permissoes.md) |
| ADR-0008 | Módulo de Atendimento Clínico (Ficha Digital) e Política de Prontuário | Aceito | 2026-12-20 | [0008-modulo-atendimento-clinico-ficha-digital.md](./0008-modulo-atendimento-clinico-ficha-digital.md) |
| ADR-0009 | Persistência Offline PWA com sql.js/IndexedDB e Exportação de Ficha Clínica em PDF com QuestPDF | Aceito | 2026-12-20 | [0009-pwa-sqlite-wasm-e-exportacao-pdf-questpdf.md](./0009-pwa-sqlite-wasm-e-exportacao-pdf-questpdf.md) |
| ADR-0010 | Cadastro de Animal pelo Veterinário com Proprietário Pré-cadastrado (Pendente) e Fila Offline | Aceito | 2026-12-21 | [0010-cadastro-animal-pelo-veterinario-e-proprietario-pendente.md](./0010-cadastro-animal-pelo-veterinario-e-proprietario-pendente.md) |
| ADR-0011 | Evolução do Módulo Acesso: Permissões Granulares, Concessão Direta, Solicitações Rápidas e QR Code Offline | Aceito | 2026-12-23 | [0011-evolucao-modulo-acesso-permissoes-e-solicitacoes.md](./0011-evolucao-modulo-acesso-permissoes-e-solicitacoes.md) |
| ADR-0012 | Storage S3/MinIO (`IFileStorageService`), Assinatura Visual do Veterinário e Documentos Clínicos em PDF | Aceito | 2026-12-23 | [0012-storage-minio-assinatura-visual-e-documentos-pdf.md](./0012-storage-minio-assinatura-visual-e-documentos-pdf.md) |
| ADR-0013 | Módulo Manejo: Lotes/Piquetes, Ações Coletivas e Curva de GMD | Aceito | 2026-12-23 | [0013-modulo-manejo-lotes-e-curva-gmd.md](./0013-modulo-manejo-lotes-e-curva-gmd.md) |
| ADR-0014 | Catálogo Híbrido de Princípios Ativos Antiparasitários e Inferência Automática de Grupo Químico | Aceito | 2026-12-23 | [0014-catalogo-hibrido-principios-ativos-antiparasitarios.md](./0014-catalogo-hibrido-principios-ativos-antiparasitarios.md) |
| ADR-0015 | Módulo Reprodução, Árvore Genealógica (Pedigree), Rastreabilidade Física e Documentação Sanitária Oficial | Aceito | 2026-12-23 | [0015-modulo-reproducao-pedigree-e-rastreabilidade.md](./0015-modulo-reproducao-pedigree-e-rastreabilidade.md) |
| ADR-0016 | Módulo Financeiro, Rateio por Lote e Resumo da Visita com Pix no PDF | Aceito | 2026-12-23 | [0016-modulo-financeiro-e-resumo-visita-pix.md](./0016-modulo-financeiro-e-resumo-visita-pix.md) |
| ADR-0017 | Módulo Agenda, Exportação `.ics` (RFC 5545) e Google Calendar OAuth 2.0 | Aceito | 2026-12-23 | [0017-modulo-agenda-google-calendar-oauth-e-ics.md](./0017-modulo-agenda-google-calendar-oauth-e-ics.md) |
| ADR-0018 | Período de Teste Gratuito de 14 Dias no Módulo Identidade | Aceito | 2026-12-23 | [0018-periodo-de-teste-14-dias-identidade.md](./0018-periodo-de-teste-14-dias-identidade.md) |
| ADR-0019 | Estratégia de Testes E2E Mobile PWA com Playwright sobre Docker Compose Real | Aceito | 2026-12-23 | [0019-estrategia-testes-e2e-mobile-pwa-playwright.md](./0019-estrategia-testes-e2e-mobile-pwa-playwright.md) |
