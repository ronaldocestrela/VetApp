# Roadmap Detalhado da V2 — VetApp (PWA)

Este documento especifica em profundidade cada fase, tarefa macro e subtarefa para a evolução pós-MVP (**V2**) do **VetApp**, consolidando todas as funcionalidades novas e lacunas identificadas em `docs/funcionalidades_do_vetporte.md` que não foram cobertas no MVP (`docs/roadmaps/initial_roadmap.md`), seguindo rigorosamente as diretrizes arquiteturais e operacionais definidas em `AGENTS.md`.

> **Regra de Ouro (Definition of Done Global):** Nenhuma tarefa ou subtarefa deve ser marcada como concluída até que:
> 1. O código tenha sido desenvolvido seguindo o ciclo **TDD (Red → Green → Refactor)**.
> 2. **100% da suíte de testes** (**xUnit** e **NUnit**) execute e passe sem falhas.
> 3. Todas as classes, interfaces, DTOs, enums, métodos públicos e endpoints possuam documentação XML (`<summary>`, `<param>`, `<returns>`).
> 4. Nenhuma credencial ou segredo exista fora do arquivo `.env`.
> 5. As decisões arquiteturais relevantes estejam registradas em `docs/adr/` (sequência a partir de `0011`).

---

## Visão Arquitetural da V2 (Monólito Modular)

* **Módulos existentes estendidos:** `Identidade` (`identity`), `Acesso` (`acesso`), `Animais` (`animais`), `Vacinacao` (`vacinacao`), `AtendimentoClinico` (`clinico`).
* **Novos módulos isolados (SQL Server 2025):**
  * `VetApp.Modules.Manejo` (schema `manejo`) — Lotes/piquetes, manejo coletivo e histórico de pesagens/GMD.
  * `VetApp.Modules.Reproducao` (schema `reproducao`) — Histórico reprodutivo, IA, diagnóstico de gestação e previsão de parto.
  * `VetApp.Modules.Financeiro` (schema `financeiro`) — Custo por cabeça/lote e resumo financeiro da visita.
  * `VetApp.Modules.Agenda` (schema `agenda`) — Agenda de visitas/retornos, integração Google Calendar (OAuth 2.0) e exportação `.ics`.
* **Armazenamento de arquivos:** Abstração `IFileStorageService` respaldada por **MinIO** (compatível com S3), configurado via `docker-compose.yml` e variáveis no `.env`.

---

## Fase 1: Refinamentos de Acesso, Ficha Clínica, PDFs e Experiência de Campo (PWA)

*Objetivo: Fechar as lacunas operacionais de campo do MVP — permissões granulares e solicitação ativa de acesso, ditado por voz e classificação automática na ficha clínica, receitas/laudos/atestados com assinatura visual em PDF (via MinIO), painel multi-propriedades e offline ampliado.*

### 1.1. Evolução do Módulo `Acesso` (Schema `acesso`)
* [x] **1.1.1. Níveis de Permissão (`NivelPermissaoAcesso`)**
  * **Especificação:** Criar enum `NivelPermissaoAcesso` (`SomenteLeitura = 1`, `EdicaoTotal = 2`) em `VetApp.Shared` e adicionar coluna `NivelPermissao` em `ConviteAcesso` e `AcessoVeterinario`.
  * **Regras de negócio:** Atualizar `IAcessoModuleApi` com `VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken ct)`. Veterinários com `SomenteLeitura` visualizam dados do animal, vacinas e histórico, mas recebem `403 Forbidden` ao tentar criar atendimentos ou registrar aplicações.
  * **Endpoints:** Permitir atualizar o nível de permissão de um acesso ativo (`PATCH /api/v1/acessos/{acessoId}/permissao`, role `Proprietario`).
* [x] **1.1.2. Concessão por E-mail/CRMV e QR Code de Convite**
  * **Especificação:**
    * Permitir que o proprietário busque um veterinário por **e-mail ou CRMV/UF** (`GET /api/v1/acessos/buscar-veterinario?termo=...`) e conceda acesso diretamente (`POST /api/v1/acessos/conceder-direto`) sem depender apenas do código de 8 caracteres.
    * Exibir QR Code do convite gerado na tela do proprietário (payload contendo o `CodigoAcesso`) com leitor de câmera no Blazor WASM para resgate presencial instantâneo.
* [x] **1.1.3. Solicitação Rápida de Acesso pelo Veterinário**
  * **Especificação:** Criar entidade `SolicitacaoAcesso` (`Id`, `AnimalId?`, `ProprietarioId`, `VeterinarioId`, `NivelSolicitado`, `Status`: `Pendente | Aprovada | Recusada`, `DataSolicitacaoUtc`, `DataDecisaoUtc`).
  * **Endpoints (`/api/v1/acessos/solicitacoes`):**
    * `POST /api/v1/acessos/solicitacoes` (`Veterinario`) → Solicitar acesso via CPF/código do produtor ou QR Code presencial.
    * `GET /api/v1/acessos/solicitacoes/pendentes` (`Proprietario`) → Listar solicitações pendentes.
    * `POST /api/v1/acessos/solicitacoes/{id}/aprovar` e `POST /api/v1/acessos/solicitacoes/{id}/recusar` (`Proprietario`) → Ao aprovar, ativa `AcessoVeterinario` automaticamente.
* [x] **1.1.4. Testes (TDD — xUnit & NUnit)**
  * Bloqueio de escrita para veterinário `SomenteLeitura` (`ErrorType.Forbidden`).
  * Concessão direta por CRMV/e-mail e fluxo completo de solicitação → aprovação/recusa.

### 1.2. Evolução da Ficha Clínica Digital (`AtendimentoClinico` — Schema `clinico`)
* [x] **1.2.1. Sistema Reprodutor nos Exames Físicos por Sistemas**
  * **Especificação:** Evoluir `SistemaCorporal` em `VetApp.Shared` para contemplar explicitamente `Urinario` / `GenitoUrinario` e `Reprodutor` (garantindo compatibilidade com registros existentes no banco). Atualizar o `RadzenAccordion` da Etapa 5 da ficha clínica.
* [x] **1.2.2. Classificação Automática de Funções Vitais por Espécie**
  * **Especificação:** Criar serviço de domínio `IClassificadorFuncoesVitais` com faixas fisiológicas de referência por `EspecieAnimal` (`Bovino`, `Equino`, `Caprino`) para **Frequência Cardíaca**, **Frequência Respiratória** e **Temperatura**.
  * **Detalhes técnicos:** Ao digitar o valor numérico no frontend (ou ao validar no backend quando a classificação não é sobrescrita), sugerir automaticamente `Bradicardia/Normocardia/Taquicardia`, `Bradipneia/Normopneia/Taquipneia` e `Hipotermia/Normotermia/Hipertermia`, preservando a opção de ajuste manual pelo veterinário.
* [x] **1.2.3. Ditado por Voz na Anamnese Geral (*Web Speech API*)**
  * **Especificação:** Criar módulo JS interop (`speechInterop.js`) usando `SpeechRecognition` / `webkitSpeechRecognition` (`lang = "pt-BR"`) integrado aos campos `QueixaPrincipal`, `HistoricoMedicoPregresso` e `FormaContencao` na Etapa 2 do Wizard.
  * **Critério de aceite:** Botão de microfone ao lado dos campos `RadzenTextArea` com indicador visual de gravação e fallback gracioso (oculto/desabilitado com tooltip) em navegadores sem suporte à *Web Speech API*.
* [x] **1.2.4. Testes (TDD)**
  * Testes unitários das faixas fisiológicas por espécie (limites inferiores, normais e superiores) e preservação de classificação manual.

### 1.3. Infraestrutura de Storage (MinIO) e Documentos PDF com Assinatura Visual
* [x] **1.3.1. Integração MinIO e Abstração `IFileStorageService`**
  * **Especificação:** Adicionar serviço **MinIO** no `docker-compose.yml` com volume persistente e bucket padrão.
  * **Variáveis obrigatórias no `.env.example`:** `MINIO_ENDPOINT`, `MINIO_ACCESS_KEY`, `MINIO_SECRET_KEY`, `MINIO_BUCKET_NAME`, `MINIO_USE_SSL`.
  * **Contrato:** Criar `IFileStorageService` (`UploadAsync`, `DownloadAsync`, `DeleteAsync`, `GetPresignedUrlAsync`) implementado com cliente compatível com S3, com validação de tipo MIME e tamanho máximo.
* [x] **1.3.2. Cadastro de Assinatura Visual (Rubrica) do Veterinário**
  * **Especificação:** Adicionar `AssinaturaStorageKey` (string?, caminho do PNG no MinIO) em `VeterinarioPerfil` (`Identidade`).
  * **Interface:** Tela de perfil do veterinário com componente de desenho livre em `<canvas>` (JS interop) ou upload de imagem PNG transparente + pré-visualização.
  * **Endpoint:** `PUT /api/v1/auth/veterinario/assinatura` (multipart/form-data) e `DELETE /api/v1/auth/veterinario/assinatura`.
* [x] **1.3.3. Emissão de Receitas, Laudos e Atestados em PDF (QuestPDF)**
  * **Especificação:** Criar entidade `DocumentoClinico` (`Id`, `AtendimentoId?`, `AnimalId`, `VeterinarioId`, `Tipo`: `Receita | Laudo | Atestado`, `ConteudoEstruturadoJson`, `CodigoVerificacao` [hash curto único], `DataEmissaoUtc`) no schema `clinico`.
  * **Layout PDF (QuestPDF):** Cabeçalho com dados do animal/proprietário, corpo específico do documento, imagem da rubrica do veterinário (carregada via `IFileStorageService`), bloco de identificação (**Nome, CRMV/UF, data/hora UTC**) e **QR Code / código de verificação**.
  * **Endpoints:** `POST /api/v1/documentos-clinicos`, `GET /api/v1/documentos-clinicos/{id}/pdf`, `GET /api/v1/documentos-clinicos/verificar/{codigo}` (endpoint público somente-leitura para confirmar autenticidade do documento emitido).
  * **Compartilhamento WhatsApp:** Botão "Compartilhar via WhatsApp" no Blazor WASM usando *Web Share API* (`navigator.share` com arquivo PDF no mobile) e fallback de download + link `wa.me`.
* [x] **1.3.4. Testes (TDD)**
  * Upload/validação de assinatura (rejeitar arquivos inválidos ou maiores que o limite).
  * Geração de PDF de receita, laudo e atestado com retorno `application/pdf` válido e validação do `CodigoVerificacao`.

### 1.4. Painel Multi-Propriedades e Expansão Offline (PWA)
* [x] **1.4.1. Painel Multi-Propriedades do Veterinário (`/propriedades`)**
  * **Especificação:** Endpoint `GET /api/v1/acessos/meus-pacientes/por-propriedade` agrupando animais autorizados por `ProprietarioId` / `NomePropriedade` / cidade-UF, com contadores de animais, pendências sanitárias e último atendimento.
  * **Interface (Radzen Blazor):** Tela central com cards/abas por fazenda, busca rápida e filtro por propriedade para transitar entre clientes com um toque.
* [x] **1.4.2. Modo Offline Estendido (SQLite WASM para Vacinas e Pesagens)**
  * **Especificação:** Expandir o banco local SQLite WASM em `VetApp.Client` com tabelas de fila offline para registros de **vacinas/vermífugos** e **pesagens** (`StatusSincronizacao`: `PendenteEnvio | Sincronizado | Erro`).
  * **Sincronização:** Integrar à fila existente de rascunhos clínicos, sincronizando automaticamente ao detectar retorno de conexão (`navigator.onLine`) com resolução idempotente via `ClientRequestId` (`Guid`).
* [x] **1.4.3. ADRs da Fase 1 (`docs/adr/`)**
  * `0011-evolucao-modulo-acesso-permissoes-e-solicitacoes.md`
  * `0012-storage-minio-assinatura-visual-e-documentos-pdf.md`

---

## Fase 2: Gestão Sanitária e Medicamentosa Avançada

*Objetivo: Transformar o módulo `Vacinacao` em uma central sanitária inteligente com alertas de carência (carne/leite), campanhas profiláticas regionais, rodízio de antiparasitários e calculadora de dosagem.*

### 2.1. Alerta de Período de Carência (*Withdrawal Period*) — Schema `vacinacao`
* [x] **2.1.1. Modelagem de Carência em Aplicações Sanitárias e Prescrições**
  * **Especificação:** Adicionar campos opcionais em `RegistroVacinaVermifugo` (e em entidade dedicada `RegistroAplicacaoMedicamento` no schema `vacinacao` para antibióticos/antiparasitários): `PrincipioAtivo` (max 150), `CarenciaCarneDias` (int?), `CarenciaLeiteDias` (int?), `DataLiberacaoCarne` (`DateOnly?`), `DataLiberacaoLeite` (`DateOnly?`).
  * **Regras de negócio:** Calcular automaticamente as datas de liberação (`DataAplicacao + CarenciaDias`). Expor método no contrato `IVacinacaoModuleApi`: `ObterCarenciasAtivasAsync(Guid animalId, CancellationToken ct)`.
* [x] **2.1.2. Endpoints e Interface de Alertas**
  * `GET /api/v1/animais/{animalId}/carencias-ativas` → Retorna medicamentos com carência vigente para carne ou leite e dias restantes.
  * **UI (Radzen Blazor):** Banner/badge de destaque (`RadzenAlert` em tom de aviso) no card e cabeçalho da ficha do animal sempre que houver carência ativa para abate (carne) ou ordenha (leite).
* [x] **2.1.3. Testes (TDD)**
  * Cálculo exato de `DataLiberacaoCarne` e `DataLiberacaoLeite`, filtragem de carências expiradas e rejeição de dias negativos.

### 2.2. Calendário Profilático Regional — Schema `vacinacao`
* [x] **2.2.1. Catálogo Configurável de Campanhas por UF/Região**
  * **Especificação:** Criar entidade `CampanhaProfilaticaRegional` (`Id`, `NomeCampanha`, `DoencaAlvo` [ex.: Febre Aftosa, Raiva, Brucelose], `UF` [char 2 ou `"BR"` para nacional], `EspecieAlvo` [`EspecieAnimal`], `MesInicio` [1–12], `MesFim` [1–12], `FaixaEtariaMinMeses` [int?], `FaixaEtariaMaxMeses` [int?], `Obrigatoria` [bool], `Observacoes`, `Ativa` [bool]).
  * **Seed inicial:** Popular migration/seed com calendário oficial brasileiro de referência por UF/espécie, facilmente atualizável sem dependência de APIs externas.
* [x] **2.2.2. Cruzamento com o Rebanho da Propriedade**
  * **Especificação:** Endpoint `GET /api/v1/vacinacao/calendario-regional` que cruza a `UF` do proprietário (`Identidade`), a espécie/idade dos animais (`IAnimaisModuleApi`) e vacinas já aplicadas no período, retornando campanhas **Pendentes**, **Em Andamento** e **Cumpridas**.
  * **UI (Radzen Blazor):** Tela `/calendario-sanitario` com visão mensal/sazonal e atalho para registrar aplicação em lote ou individual.
* [x] **2.2.3. Testes (TDD)**
  * Filtragem correta por UF, espécie e faixa etária (ex.: brucelose em bezerras bovinas); marcação automática como cumprida quando há registro compatível no período.

### 2.3. Controle e Rodízio de Antiparasitários — Schema `vacinacao`
* [x] **2.3.1. Catálogo de Princípios Ativos e Grupos Químicos**
  * **Especificação:** Enum `GrupoQuimicoAntiparasitario` (`Avermectinas`, `Benzimidazois`, `Imidazotiazois`, `Organofosforados`, `Piretroides`, `Salicilanilidas`, `Formamidinas`, `Fenilpirazois`, `Benzoilfenilureias`, `Outro`) e catálogo híbrido de princípios ativos (`PrincipioAtivoAntiparasitario` com seed no schema `vacinacao` + `CatalogoAntiparasitariosPadrao` offline em `VetApp.Shared`, endpoint `GET /api/v1/vacinacao/principios-ativos`, autocomplete `RadzenAutoComplete` e inferência automática do grupo químico no backend/lote) vinculados a `RegistroVacinaVermifugo` e `RegistroAplicacaoMedicamento`.
* [x] **2.3.2. Motor de Sugestão de Rotação**
  * **Especificação:** Serviço `ISugestorRodizioAntiparasitario` que analisa as últimas N aplicações no animal/propriedade e emite alerta quando o mesmo grupo químico foi usado consecutivamente (risco de resistência parasitária), sugerindo grupos alternativos.
  * **Endpoint:** `GET /api/v1/animais/{animalId}/rodizio-antiparasitarios`.
* [x] **2.3.3. Testes (TDD)**
  * Detecção de uso repetido consecutivo do mesmo grupo químico e geração correta de sugestões de rotação.

### 2.4. Calculadora de Dosagem
* [x] **2.4.1. Serviço de Cálculo (`VetApp.Shared`) e Tela/Modal Rápido**
  * **Especificação:** Implementar `CalculadoraDosagemService` em `VetApp.Shared` (para funcionar **100% offline** no Blazor WASM e reutilizável no backend):
    * **Modo Concentração (`Calcular`):** `PesoKg`, `DoseRecomendadaMgPorKg` com `UnidadeDoseDosagem` (`mg/kg` ou `mcg/kg`, onde `1 mg = 1000 mcg`) e `ConcentracaoProduto` (`mg/mL` ou `%`, onde `1% = 10 mg/mL`) → `Result<ResultadoDosagemDto>` com volume exato/arredondado em `mL` e dose total em `mg`.
    * **Modo Regra de Bula (`CalcularPorProporcaoBula`):** `PesoKg`, `VolumeReferenciaMl` e `PesoReferenciaKg` (`mL por X kg`, ex.: `1 mL / 50 kg`) → `Result<ResultadoDosagemProporcionalDto>` com volume por kg, volume exato e arredondado em `mL`.
  * **UI (Radzen Blazor):** Ferramenta acessível tanto no menu principal (`/calculadora-dosagem`) quanto em modal rápido dentro da Ficha Clínica e do registro de vacina/vermífugo, pré-preenchendo automaticamente o peso do animal selecionado e permitindo alternar entre modo concentração e regra direta de bula.
* [x] **2.4.2. Testes (TDD)**
  * Validação de entradas nulas/negativas/zero (`ErrorType.Validation`), precisão de cálculo em `mg/kg`, `mcg/kg`, `mg/mL`, conversão percentual (`%`) e regra direta de bula (`mL por X kg`).

---

## Fase 3: Operações da Propriedade — Manejo em Lotes e Curva GMD

*Objetivo: Criar o novo módulo `Manejo` (schema `manejo`) para dar escala operacional à fazenda com ações coletivas por lote/piquete e monitoramento zootécnico via Ganho de Peso Médio Diário (GMD).*

### 3.1. Novo Módulo `Manejo` — Lotes, Piquetes e Ações Coletivas (Schema `manejo`)
* [x] **3.1.1. Setup do Projeto `src/Modules/VetApp.Modules.Manejo`**
  * **Especificação:** Criar `ManejoDbContext` (schema `manejo`), DI extension `AddManejoModule()`, contrato público `IManejoModuleApi` e migrations iniciais no SQL Server 2025.
* [x] **3.1.2. Modelagem de Lotes e Piquetes**
  * **Entidade `Lote`:** `Id`, `ProprietarioId`, `Nome` (max 120), `PiqueteLocalizacao` (max 150), `EspeciePredominante` (`EspecieAnimal?`), `Observacoes`, `Ativo`, `DataCriacaoUtc`.
  * **Entidade `LoteAnimal`:** `Id`, `LoteId`, `AnimalId`, `DataEntradaUtc`, `DataSaidaUtc?` (mantém histórico de movimentação entre lotes/piquetes).
  * **Endpoints (`/api/v1/lotes`):** CRUD de lotes, adicionar/remover/transferir animais em massa (`POST /api/v1/lotes/{id}/animais`, `POST /api/v1/lotes/{id}/transferir`).
* [x] **3.1.3. Ações de Manejo Coletivo (Vacinação, Vermifugação e Pesagem em Lote)**
  * **Especificação:** Criar entidade `OperacaoManejoLote` (`Id`, `LoteId`, `TipoOperacao`: `Vacinacao | Vermifugacao | Pesagem`, `ExecutadoPorUserId`, `DataOperacao`, `TotalAnimaisAfetados`, `ResumoObservacoes`).
  * **Integração entre módulos (DI):**
    * Vacinação/Vermifugação em lote (`POST /api/v1/lotes/{id}/aplicar-sanitario`) invoca `IVacinacaoModuleApi.RegistrarEmLoteAsync(...)` criando os registros individuais vinculados a cada animal do lote (com carência e princípio ativo).
    * Pesagem em lote (`POST /api/v1/lotes/{id}/registrar-pesagens`) grava o histórico de pesagem de cada animal (aceitando peso individual por animal na grade rápida ou peso médio estimado) e atualiza o peso atual via `IAnimaisModuleApi`.
* [x] **3.1.4. Interface de Manejo Coletivo (Blazor + Radzen)**
  * Tela `/lotes` com cards de lotes/piquetes, contagem de cabeças e ações rápidas ("Vacinar Lote", "Vermifugar Lote", "Pesar Lote").
  * Wizard de pesagem em lote otimizado para uso no curral (lista com input numérico rápido por animal + suporte offline via SQLite WASM).
* [x] **3.1.5. Testes (TDD)**
  * Isolamento por proprietário e permissão de veterinário (`EdicaoTotal`).
  * Garantia de atomicidade/consistência ao aplicar vacinação coletiva e transferências de animais entre lotes.

### 3.2. Histórico de Pesagens e Curva de GMD (Schema `manejo`)
* [x] **3.2.1. Modelagem de Pesagens e Cálculo de GMD**
  * **Entidade `RegistroPesagem`:** `Id`, `AnimalId`, `LoteId?`, `PesoKg` (`decimal > 0`), `DataPesagem` (`DateOnly`), `Observacoes`, `RegistradoPorUserId`.
  * **Regra de negócio (GMD):** Para cada intervalo consecutivo $(P_1, D_1) \to (P_2, D_2)$, calcular `GMD = (P2 - P1) / (D2 - D1)` em `kg/dia` e o GMD acumulado do período.
  * **Alerta de Perda de Peso Atípica:** Sinalizar `AlertaPerdaPeso = true` quando `GMD < 0` ou quando a queda percentual ultrapassar o limiar configurável (ex.: perda > 5% em relação à última pesagem).
* [x] **3.2.2. Endpoints e Gráficos (`RadzenChart`)**
  * `POST /api/v1/animais/{animalId}/pesagens` e `GET /api/v1/animais/{animalId}/gmd?inicio=...&fim=...` (retorna série histórica, GMD por intervalo, GMD médio e alertas ativos).
  * **UI (Radzen Blazor):** Gráfico de linha (`RadzenChart` + `RadzenLineSeries`) na ficha do animal mostrando evolução de peso e destaque visual nos pontos com alerta de perda atípica.
* [x] **3.2.3. Testes (TDD)**
  * Cálculo exato de GMD positivo, nulo e negativo; rejeição de duas pesagens inválidas ou peso $\le 0$; disparo correto do alerta de perda atípica.
* [x] **3.2.4. ADR da Fase 3 (`docs/adr/`)**
  * `0013-modulo-manejo-lotes-e-curva-gmd.md`

---

## Fase 4: Rastreabilidade, Reprodução, Genealogia e Documentação Oficial

*Objetivo: Equipar o VetApp com rastreabilidade física (brincos/RFID/QR Code), exames oficiais para trânsito (Mormo/AIE/GTA), pedigree/desempenho de cria e o novo módulo `Reproducao`.*

### 4.1. Identificadores Físicos e QR Code Individual (`Animais` — Schema `animais`)
* [x] **4.1.1. Entidade `IdentificadorAnimal`**
  * **Especificação:**
    * **Enum `TipoIdentificadorFisico`:** `BrincoVisual = 1`, `ChipRfid = 2`, `MarcaFerro = 3`, `Tatuagem = 4`, `RegistroGenealogico = 5`.
    * **Entidade:** `Id`, `AnimalId`, `Tipo` (`TipoIdentificadorFisico`), `Codigo` (obrigatório, max 80), `Ativo` (`bool`), `DataVinculoUtc`.
    * Índice único por `(ProprietarioId/AnimalId, Tipo, Codigo)` para códigos ativos e suporte a busca de animal pelo número do brinco/chip RFID.
* [x] **4.1.2. QR Code Individual (Baia / Brinco)**
  * **Especificação:** Rota dedicada `/a/{animalId:guid}` no `VetApp.Client` + endpoint de geração de etiqueta imprimível em PDF/PNG com QR Code, nome e brinco do animal (`GET /api/v1/animais/{id}/qrcode`).
  * **Regra de Segurança (Obrigatória):**
    * Usuário não autenticado → redireciona para `/login?returnUrl=/a/{animalId}`.
    * Proprietário do animal ou Veterinário com acesso ativo → abre diretamente a ficha completa do animal.
    * Veterinário autenticado **sem** acesso → exibe tela restrita apenas com opção de disparar **Solicitação Rápida de Acesso** ao proprietário.
    * Outro proprietário sem relação → retorna estado de acesso negado (`403`).
* [x] **4.1.3. Testes (TDD)**
  * Cadastro e busca por múltiplos identificadores físicos; validação rigorosa dos 4 cenários de segurança do QR Code individual.

### 4.2. Documentação Sanitária Oficial — Exames (Mormo, AIE) e GTA (`Animais` + MinIO)
* [x] **4.2.1. Entidade `DocumentoSanitarioOficial`**
  * **Especificação:** `Id`, `AnimalId`, `Tipo`: `ExameMormo | ExameAie | CertificadoVacinacao | Gta | Outro`, `NumeroDocumento` (max 80), `LaboratorioOrgaoEmissor` (max 150), `DataEmissao` (`DateOnly`), `DataValidade` (`DateOnly?`), `Resultado`: `Negativo | Positivo | NaoAplicavel`, `ArquivoStorageKey` (MinIO), `NomeArquivoOriginal`, `ContentType`, `RegistradoPorUserId`.
* [x] **4.2.2. Upload Seguro e Checklist para GTA**
  * **Endpoints (`/api/v1/animais/{animalId}/documentos-oficiais`):** Upload (foto/PDF via `IFileStorageService` no MinIO), listagem com status (`Valido | Vencendo | Vencido`), download autenticado e exclusão.
  * **Resumo para GTA (`GET /api/v1/animais/{animalId}/resumo-gta`):** Consolida dados do proprietário, propriedade, identificadores físicos, exames obrigatórios válidos (ex.: AIE e Mormo para equinos) e vacinas vigentes em tela/exportação pronta para preenchimento da Guia de Trânsito Animal.
* [x] **4.2.3. Testes (TDD)**
  * Upload/download via mock de `IFileStorageService`, cálculo de validade de exames (AIE/Mormo vencidos sinalizados como pendência no resumo GTA).

### 4.3. Novo Módulo `Reproducao` (Schema `reproducao`)
* [x] **4.3.1. Setup do Projeto `src/Modules/VetApp.Modules.Reproducao`**
  * **Especificação:** Criar `ReproducaoDbContext` (schema `reproducao`), DI extension `AddReproducaoModule()`, contrato `IReproducaoModuleApi` e migrations iniciais.
* [x] **4.3.2. Modelagem do Ciclo Reprodutivo**
  * **Enum `TipoEventoReprodutivo`:** `CoberturaNatural = 1`, `InseminacaoArtificial = 2`, `DiagnosticoGestacao = 3`, `Parto = 4`, `Aborto = 5`.
  * **Enum `ResultadoGestacao`:** `Positivo = 1`, `Negativo = 2`, `Inconclusivo = 3`.
  * **Entidade `EventoReprodutivo`:** `Id`, `AnimalFemeaId`, `AnimalReprodutorId?` (opcional se cadastrado no sistema), `NomeSemenOuReprodutorExterno` (max 150), `Tipo` (`TipoEventoReprodutivo`), `DataEvento` (`DateOnly`), `MetodoDiagnostico` (ex.: Ultrassom, Palpação), `ResultadoGestacao` (`ResultadoGestacao?`), `DataPrevistaParto` (`DateOnly?`), `Observacoes`, `RegistradoPorUserId`.
  * **Regra de negócio:** Calcular `DataPrevistaParto` automaticamente a partir da cobertura/IA conforme a espécie (ex.: Bovino ~285 dias, Equino ~340 dias, Caprino ~150 dias), permitindo ajuste após ultrassom.
* [x] **4.3.3. Endpoints e Interface (`/animais/{id}/reproducao`)**
  * `POST /api/v1/reproducao/eventos`, `GET /api/v1/reproducao/animal/{animalId}`, `GET /api/v1/reproducao/partos-previstos` (agenda de partos próximos do rebanho).
  * **UI (Radzen Blazor):** Linha do tempo reprodutiva na ficha da fêmea e painel de alertas de partos previstos.
* [x] **4.3.4. Testes (TDD)**
  * Cálculo automático de previsão de parto por espécie, validação de acesso (proprietário ou vet com `EdicaoTotal`) e vínculo de cria ao registrar parto.

### 4.4. Árvore Genealógica (Pedigree) e Desempenho da Cria (`Animais` — Schema `animais`)
* [x] **4.4.1. Genealogia e Dados de Cria em `Animal`**
  * **Especificação:** Adicionar em `Animal`: `PaiId` (`Guid?`, FK auto-referenciada opcional), `MaeId` (`Guid?`, FK auto-referenciada opcional), `NomePaiExterno` (max 120), `NomeMaeExterno` (max 120), `LinhagemGenetica` (max 150), `PesoNascimentoKg` (`decimal?`), `DataNascimento` (`DateOnly?`), `PesoDesmamaKg` (`decimal?`), `DataDesmama` (`DateOnly?`).
  * **Regras de negócio:** Impedir ciclos na árvore genealógica (um animal não pode ser pai/mãe de si mesmo nem de seus ancestrais).
* [x] **4.4.2. Endpoint e Visualização de Pedigree + Prole**
  * `GET /api/v1/animais/{id}/pedigree?profundidade=3` → Retorna árvore recursiva (pais, avós, bisavós) e lista de filhos/prole com resumo de peso ao nascimento e peso à desmama.
  * **UI (Radzen Blazor):** Aba "Genealogia & Cria" exibindo a árvore genealógica visual (`RadzenTree` / cards hierárquicos) e tabela de desempenho da prole.
* [x] **4.4.3. Testes (TDD)**
  * Bloqueio de referência circular em `PaiId`/`MaeId`, recuperação multi-geracional do pedigree e cálculo de ganho nascimento → desmama.
* [x] **4.4.4. ADR da Fase 4 (`docs/adr/`)**
  * `0015-modulo-reproducao-pedigree-e-rastreabilidade.md` (sequência após `0014-catalogo-hibrido-principios-ativos-antiparasitarios.md`)

---

## Fase 5: Gestão Financeira, Agenda com Google Calendar e Período de Teste (14 Dias)

*Objetivo: Introduzir visão financeira por animal/lote e cobrança no PDF da visita, agenda integrada ao Google Calendar e controle de período de teste gratuito de 14 dias.*

### 5.1. Novo Módulo `Financeiro` (Schema `financeiro`)
* [x] **5.1.1. Setup do Projeto `src/Modules/VetApp.Modules.Financeiro`**
  * **Especificação:** Criar `FinanceiroDbContext` (schema `financeiro`), DI extension `AddFinanceiroModule()`, contrato `IFinanceiroModuleApi` e migrations iniciais.
* [x] **5.1.2. Custo por Cabeça e por Lote**
  * **Enum `CategoriaCusto`:** `Medicamento = 1`, `RacaoAlimentacao = 2`, `Insumo = 3`, `HonorarioVeterinario = 4`, `Deslocamento = 5`, `Exame = 6`, `Outro = 99`.
  * **Entidade `LancamentoCusto`:** `Id`, `ProprietarioId`, `AnimalId?`, `LoteId?`, `AtendimentoId?`, `Categoria` (`CategoriaCusto`), `Descricao` (max 200), `Valor` (`decimal(18,2) > 0`), `DataLancamento` (`DateOnly`), `RatearPorLote` (`bool`), `RegistradoPorUserId`.
  * **Regras de negócio:** Quando vinculado a um `LoteId` com `RatearPorLote = true`, calcular automaticamente o custo rateado por cabeça com base nos animais ativos do lote (`IManejoModuleApi`).
  * **Endpoints (`/api/v1/financeiro`):** CRUD de lançamentos + `GET /api/v1/financeiro/custo-animal/{animalId}` e `GET /api/v1/financeiro/resumo-propriedade?inicio=...&fim=...`.
* [x] **5.1.3. Resumo Financeiro da Visita no PDF (com Pix)**
  * **Especificação:**
    * Adicionar `ChavePix` (max 150), `NomeBeneficiarioPix` (max 150) e `CidadePix` (max 60, opcional) em `VeterinarioPerfil` (`Identidade`).
    * Criar entidade `ResumoFinanceiroVisita` (`Id`, `AtendimentoId`, `VeterinarioId`, `ValorConsulta`, `ValorMedicacoes`, `ValorDeslocamento`, `Desconto`, `ValorTotal`, `ObservacoesPagamento`, `IncluirNoPdf` [`bool`]).
    * Estender o gerador de PDF (QuestPDF) em `AtendimentoClinico` para consultar `IFinanceiroModuleApi` e anexar a seção "Resumo Financeiro da Visita" com tabela de itens, total e bloco de pagamento **Pix** (chave + payload/QR Code Pix copia e cola) quando `IncluirNoPdf == true`.
* [x] **5.1.4. Interface Financeira (Blazor + Radzen)**
  * Tela `/financeiro` para o proprietário (custos por animal, por lote e gráfico por categoria com `RadzenChart`).
  * Seção opcional de cobrança/honorários na etapa final da ficha clínica do veterinário.
* [x] **5.1.5. Testes (TDD)**
  * Rateio de custo de lote por cabeça, cálculo de `ValorTotal` da visita, rejeição de valores negativos e geração do PDF com e sem resumo financeiro.

### 5.2. Novo Módulo `Agenda` e Integração Google Calendar (Schema `agenda`)
* [x] **5.2.1. Setup do Projeto `src/Modules/VetApp.Modules.Agenda`**
  * **Especificação:** Criar `AgendaDbContext` (schema `agenda`), DI extension `AddAgendaModule()` e migrations iniciais.
* [x] **5.2.2. Modelagem de Visitas e Retornos**
  * **Enum `StatusVisita`:** `Agendada = 1`, `Confirmada = 2`, `Concluida = 3`, `Cancelada = 4`.
  * **Entidade `AgendamentoVisita`:** `Id`, `VeterinarioId`, `ProprietarioId`, `AnimalId?`, `Titulo` (max 150), `Descricao` (max 500), `LocalPropriedade` (max 300), `InicioUtc` (`DateTime`), `FimUtc` (`DateTime`), `Status` (`StatusVisita`), `GoogleEventId` (string?), `DataCriacaoUtc`.
  * **Endpoints (`/api/v1/agenda`):** CRUD de agendamentos, mudança de status e `GET /api/v1/agenda/visitas/{id}/ics` (gera arquivo `.ics` padrão RFC 5545 para importação offline ou em qualquer calendário).
* [x] **5.2.3. Integração Opcional com Google Calendar (OAuth 2.0)**
  * **Especificação:**
    * **Variáveis obrigatórias no `.env.example`:** `GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET`, `GOOGLE_OAUTH_REDIRECT_URI`, `GOOGLE_TOKEN_ENCRYPTION_KEY`.
    * **Entidade `IntegracaoGoogleCalendar`:** `UserId`, `AccessTokenCriptografado`, `RefreshTokenCriptografado`, `ExpiraEmUtc`, `CalendarId` (`"primary"`), `SincronizacaoAtiva` (`bool`).
    * **Fluxo:** Endpoints `GET /api/v1/agenda/google/conectar`, `GET /api/v1/agenda/google/callback` e `DELETE /api/v1/agenda/google/desconectar`. Ao criar, editar ou cancelar uma visita, sincronizar com a Google Calendar API (de forma resiliente: falhas externas não bloqueiam o agendamento local, retornando aviso e permitindo nova tentativa).
* [x] **5.2.4. Interface da Agenda (Blazor + Radzen)**
  * Tela `/agenda` usando `RadzenScheduler` (visão dia/semana/mês), criação rápida de retorno a partir da ficha clínica, botão "Conectar Google Calendar" e botão "Exportar `.ics`".
* [x] **5.2.5. Testes (TDD)**
  * Validação de intervalo (`FimUtc > InicioUtc`), geração de `.ics` válido, isolamento de agendamentos por usuário e testes com mock do cliente HTTP da Google Calendar API.

### 5.3. Período de Teste Gratuito de 14 Dias (`Identidade` — Schema `identity`)
* [x] **5.3.1. Modelagem de Trial e Status do Plano**
  * **Especificação:** Substituindo o modo `/demo` sem login, todo novo usuário (`Proprietario` ou `Veterinario`) recebe automaticamente **14 dias de acesso completo gratuito** ao criar a conta.
  * **Enum `StatusPlano`:** `Trial = 1`, `Ativo = 2`, `Expirado = 3`.
  * **Campos em `ApplicationUser`:** `StatusPlano` (`StatusPlano`), `DataInicioTrialUtc` (`DateTime`), `DataFimTrialUtc` (`DateTime` = `DataInicioTrialUtc.AddDays(14)`).
* [x] **5.3.2. Middleware/Filtro de Verificação e Claims**
  * **Especificação:** Incluir claims `plan_status` e `trial_ends_at` no JWT e retornar `DiasRestantesTrial` em `GET /api/v1/auth/me`.
  * **Bloqueio gracioso após 14 dias:** Quando `StatusPlano == Trial` e `UtcNow > DataFimTrialUtc`, atualizar estado efetivo para `Expirado`, mantendo leitura básica de perfil/exportação de dados mas bloqueando novas operações de escrita (`402 Payment Required` com `ErrorCode = "TRIAL_EXPIRED"`).
* [x] **5.3.3. Interface de Acompanhamento do Trial (Blazor + Radzen)**
  * Banner discreto no `MainLayout.razor` exibindo "Período de teste: restam X dias" (destacado nos últimos 3 dias).
  * Tela `/plano-expirado` amigável explicando o término dos 14 dias de teste e canais de ativação/contato (sem gateway de pagamento nesta versão).
* [x] **5.3.4. Testes (TDD)**
  * Criação de usuário definindo exatamente 14 dias de trial; cálculo de dias restantes; bloqueio de escrita após expiração e liberação integral quando `StatusPlano == Ativo`.
* [x] **5.3.5. ADRs da Fase 5 (`docs/adr/`)**
  * `0016-modulo-financeiro-e-resumo-visita-pix.md`
  * `0017-modulo-agenda-google-calendar-oauth-e-ics.md`
  * `0018-periodo-de-teste-14-dias-identidade.md`

---

## Fase 6: Validação Final, Auditoria Técnica e Prontidão para Lançamento da V2

*Objetivo: Auditar qualidade técnica, isolamento entre os 9 módulos, segurança de credenciais e experiência ponta a ponta em campo antes da liberação da V2.*

### 6.1. Auditoria Técnica, Testes e Documentação
* [x] Executar **100% da suíte de testes** (`dotnet test`) cobrindo todos os projetos **xUnit** e **NUnit** (unitários e integração) com zero falhas.
* [x] Verificar build em modo `Release` (`dotnet build -c Release`) sem erros e sem warnings de documentação XML ausente (`CS1591`).
* [x] Validar o isolamento modular: confirmar que nenhum módulo referencia o `DbContext` de outro módulo (comunicação exclusiva via interfaces públicas em DI).
* [x] Revisar o **Scalar** garantindo que todos os novos endpoints (`/lotes`, `/reproducao`, `/financeiro`, `/agenda`, `/documentos-clinicos`, `/documentos-oficiais`, `/calendario-regional`) estejam documentados com exemplos e códigos HTTP.
* [x] Auditar `.env` e `.env.example` garantindo que todas as novas variáveis (**MinIO** e **Google Calendar OAuth**) estejam documentadas no `.env.example` e zero segredos estejam versionados no repositório.
* [x] Revisar todos os ADRs em `docs/adr/` (`0011` a `0018`) e atualizar `docs/adr/README.md`.

### 6.2. Teste de Campo Ponta a Ponta (V2 — Mobile PWA)
* [x] Validar fluxo completo da V2 em dispositivo móvel (cobertura automatizada HTTP em `FluxoCampoV2PontaAPontaIntegrationTests`, suíte E2E Mobile PWA com Playwright + Docker Compose real em `tests/VetApp.Tests.E2E` — `ADR-0019` — e checklist manual de hardware/navegador móvel em `docs/qa/checklist-campo-v2-pwa.md`):
  1. Cadastro de novo usuário → confirmação automática do banner de **14 dias de teste**.
  2. Cadastro de assinatura visual (rubrica) e chave Pix no perfil do veterinário.
  3. Solicitação de acesso pelo veterinário via QR Code/CRMV → aprovação com nível `EdicaoTotal` pelo proprietário.
  4. Criação de lote/piquete → vacinação e pesagem em lote (testando modo **offline** no SQLite WASM e sincronização posterior) → verificação da **curva GMD** e alerta de **carência**.
  5. Registro de evento reprodutivo (IA + previsão de parto), pedigree, identificadores físicos e upload de exame de AIE/Mormo no **MinIO** → leitura do **QR Code individual** da baia.
  6. Preenchimento de ficha clínica com **ditado por voz**, classificação automática de vitais, cálculo na **calculadora de dosagem** e emissão de **receita/laudo em PDF** com assinatura visual + **resumo financeiro com Pix** + compartilhamento via WhatsApp.
  7. Agendamento de retorno na **Agenda** com sincronização no **Google Calendar** e download `.ics`.
  8. Simulação de expiração do trial de 14 dias confirmando o bloqueio gracioso de escrita.
