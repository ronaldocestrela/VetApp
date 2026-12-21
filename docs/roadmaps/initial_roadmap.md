# Roadmap Detalhado do MVP — VetApp (PWA)

Este documento especifica em profundidade cada fase, tarefa macro e subtarefa para a construção do **Produto Mínimo Viável (MVP)** do **VetApp**, seguindo rigorosamente as diretrizes arquiteturais e operacionais definidas em `agents.md`.

> **Regra de Ouro (Definition of Done Global):** Nenhuma tarefa ou subtarefa deve ser marcada como concluída até que:
> 1. O código tenha sido desenvolvido seguindo o ciclo **TDD (Red → Green → Refactor)**.
> 2. **100% da suíte de testes** (**xUnit** e **NUnit**) execute e passe sem falhas.
> 3. Todas as classes, interfaces, DTOs, enums, métodos públicos e endpoints possuam documentação XML (`<summary>`, `<param>`, `<returns>`).
> 4. Nenhuma credencial ou segredo exista fora do arquivo `.env`.
> 5. As decisões arquiteturais relevantes estejam registradas em `docs/adr/`.

---

## Fase 1: Fundação, Arquitetura e Infraestrutura

*Objetivo: Estabelecer a solução em Monólito Modular (.NET 10), banco SQL Server 2025, padrão `Result<T>`, segurança via `.env`, OpenAPI com Scalar e documentação viva.*

### 1.1. Setup da Solução e Projetos (.NET 10)
* [x] **1.1.1. Criação da Solution e Estrutura de Pastas**
  * **Especificação:** Criar `VetApp.sln` com pastas lógicas `src/` e `tests/`.
  * **Subprojetos obrigatórios:**
    * `src/VetApp.Api`: ASP.NET Core Web API (.NET 10), ponto de entrada HTTP e composição de DI dos módulos.
    * `src/VetApp.Client`: Blazor WebAssembly Standalone com flag `--pwa` (`manifest.webmanifest` e `service-worker.published.js`).
    * `src/VetApp.Shared`: Biblioteca de classes com DTOs públicos, Enums compartilhados, `Result<T>` e contratos de validação.
    * `tests/VetApp.Tests.Unit`: Testes unitários utilizando **xUnit** e **NUnit**.
    * `tests/VetApp.Tests.Integration`: Testes de integração utilizando `WebApplicationFactory<Program>`, SQL Server 2025 (ou container/banco de teste) e validação de contratos HTTP.
* [x] **1.1.2. Configuração do OpenAPI Nativo e Scalar no `VetApp.Api`**
  * **Especificação:** Habilitar `AddOpenApi()` nativo do .NET 10 e registrar a interface visual do **Scalar** (`MapScalarApiReference()`).
  * **Detalhes técnicos:** Configurar suporte a autenticação **Bearer JWT** no documento OpenAPI para permitir testes autenticados diretamente pelo Scalar. Garantir que os comentários XML (`<summary>`) sejam gerados (`GenerateDocumentationFile=true`) e incluídos no schema.
* [x] **1.1.3. Instalação e Configuração do Radzen Blazor no `VetApp.Client`**
  * **Especificação:** Adicionar pacote `Radzen.Blazor`, registrar serviços (`AddRadzenComponents()`), incluir CSS do tema escolhido e `<RadzenComponents />` no layout principal (`MainLayout.razor`).
  * **Critério de aceite:** Aplicação Blazor WASM compila e renderiza um componente `RadzenButton` sem erros no console.

### 1.2. Padrões Base, `Result<T>` e Segurança (`.env`)
* [x] **1.2.1. Implementação do Padrão `Result<T>` e `Result` em `VetApp.Shared`**
  * **Especificação:** Criar record/classe `Error(string Code, string Message, ErrorType Type)` onde `ErrorType` contém: `Validation`, `NotFound`, `Unauthorized`, `Forbidden`, `Conflict`, `Failure`.
  * **Estrutura:** `Result` (`IsSuccess`, `IsFailure`, `Error`) e `Result<T>` (`Value`, `IsSuccess`, `IsFailure`, `Error`, operadores implícitos para conversão limpa).
  * **Mapeamento HTTP na API:** Criar método de extensão `ToHttpResult()` para converter `Result<T>` automaticamente em `200 OK`, `201 Created`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found` ou `409 Conflict` usando `ProblemDetails`.
  * **Testes (TDD):** Testar criação de sucesso, falha, acesso a `Value` em resultado com falha (deve lançar exceção de guarda interna ou ser protegido) e mapeamento para códigos HTTP.
* [x] **1.2.2. Gestão de Variáveis de Ambiente (`.env`)**
  * **Especificação:** Configurar carregamento de `.env` na inicialização de `VetApp.Api` (ex.: `DotNetEnv`).
  * **Variáveis obrigatórias no `.env.example`:**
    * `DB_CONNECTION_STRING` (string de conexão do SQL Server 2025)
    * `JWT_SECRET_KEY` (chave simétrica mínima de 256 bits)
    * `JWT_ISSUER` e `JWT_AUDIENCE`
    * `JWT_EXPIRATION_MINUTES`
    * `CORS_ALLOWED_ORIGINS`
  * **Segurança:** Adicionar `.env`, `*.env.local` e secrets ao `.gitignore`. Validar na inicialização da API se todas as variáveis críticas estão preenchidas (fail-fast).
* [x] **1.2.3. Configuração do Banco de Dados SQL Server 2025**
  * **Especificação:** Criar `docker-compose.yml` (ou guia de instância local) subindo **SQL Server 2025** com volume persistente e senha lida via `.env`.
  * **Isolamento por Schema no Monólito Modular:** Definir schemas distintos no mesmo banco (`identity`, `animais`, `vacinacao`, `acesso`, `clinico`) para garantir separação lógica estrita entre módulos.

### 1.3. Documentação Viva e ADRs Iniciais (`docs/adr/`)
* [x] **1.3.1. Criar template padrão de ADR** contendo: *Título, Status, Data, Contexto, Decisão e Consequências*.
* [x] **1.3.2. `0001-monolito-modular-com-di-padrao.md`:** Documentar isolamento de módulos, proibição de acesso cruzado a `DbContext` e uso exclusivo de interfaces públicas via DI padrão do .NET.
* [x] **1.3.3. `0002-autenticacao-identity-jwt.md`:** Documentar ASP.NET Core Identity + JWT Bearer Token e separação de roles (`Proprietario`, `Veterinario`).
* [x] **1.3.4. `0003-estrategia-offline-localstorage-sqlite.md`:** Documentar armazenamento de token/preferências no `LocalStorage` e rascunhos/cache clínico no `SQLite` WASM.
* [x] **1.3.5. `0004-padrao-result-t-e-tdd.md`:** Documentar abolição de exceções para fluxo de negócio e obrigatoriedade do ciclo TDD com xUnit/NUnit.

---

## Fase 2: Identidade, Autenticação e Perfis (Identity + JWT)

*Objetivo: Implementar autenticação segura com ASP.NET Core Identity e JWT, diferenciando Proprietários e Veterinários.*

### 2.1. Módulo de Identidade (Backend — Schema `identity`)
* [x] **2.1.1. Configuração do `IdentityDbContext`**
  * **Especificação:** Herdar de `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` no schema `identity`.
  * **Campos extras em `ApplicationUser`:** `NomeCompleto` (obrigatório, max 150), `Telefone` (obrigatório, max 20), `TipoPerfil` (`Proprietario` | `Veterinario`), `DataCriacaoUtc`, `Ativo`.
* [x] **2.1.2. Entidades de Perfil Complementar**
  * **`ProprietarioPerfil`:** `UserId` (FK), `NomePropriedade` (max 150), `EnderecoPropriedade` (max 300), `Cidade`, `Estado` (UF).
  * **`VeterinarioPerfil`:** `UserId` (FK), `CRMV` (obrigatório, max 30, único), `UF_CRMV` (char 2).
* [x] **2.1.3. Serviço de Token JWT (`IJwtTokenService`)**
  * **Especificação:** Gerar token assinado com `HmacSha256` usando `JWT_SECRET_KEY` do `.env`.
  * **Claims obrigatórias:** `sub` (`UserId`), `email`, `name`, `role` (`Proprietario` ou `Veterinario`), `crmv` (quando aplicável), `jti`.
* [x] **2.1.4. Endpoints da API (`/api/v1/auth`)**
  * `POST /api/v1/auth/registrar-proprietario` → Cria usuário, atribui role `Proprietario`, cria `ProprietarioPerfil`, retorna `Result<AuthResponseDto>`.
  * `POST /api/v1/auth/registrar-veterinario` → Cria usuário, valida unicidade do CRMV, atribui role `Veterinario`, cria `VeterinarioPerfil`, retorna `Result<AuthResponseDto>`.
  * `POST /api/v1/auth/login` → Valida credenciais, retorna JWT + dados básicos do perfil.
  * `GET /api/v1/auth/me` (Autenticado) → Retorna perfil completo do usuário logado.
* [x] **2.1.5. Testes de Autenticação (TDD — xUnit & NUnit)**
  * Cadastro de proprietário com sucesso e falha por e-mail duplicado.
  * Cadastro de veterinário com sucesso e falha por CRMV duplicado ou inválido.
  * Login com senha válida (retorna JWT válido com claims corretas) e senha inválida (retorna `ErrorType.Unauthorized`).
  * Acesso a `/me` sem token (`401`) e com token válido (`200`).

### 2.2. Interface de Autenticação (Blazor + Radzen)
* [x] **2.2.1. `JwtAuthenticationStateProvider`**
  * **Especificação:** Ler token JWT do `LocalStorage`, fazer parse das claims, verificar expiração (`exp`) e notificar o estado de autenticação do Blazor.
  * **Interceptor HTTP (`AuthorizationMessageHandler`):** Anexar automaticamente `Authorization: Bearer {token}` em todas as requisições para `VetApp.Api`.
* [x] **2.2.2. Telas em Radzen Blazor**
  * **Tela `/login`:** `RadzenTemplateForm` com e-mail, senha, feedback de erro via `RadzenNotification` e redirecionamento por role.
  * **Tela `/cadastro`:** Seletor de perfil (`RadzenSelectBar`: *Sou Proprietário* vs. *Sou Veterinário*) exibindo campos condicionais (Endereço da propriedade ou CRMV/UF).

---

## Fase 3: Módulo do Proprietário (Animais e Vacinação)

*Objetivo: Permitir que o proprietário cadastre seus animais (bovino, equino, caprino) e gerencie o cartão de vacinação/vermifugação.*

### 3.1. Módulo `Animais` (Backend — Schema `animais`)
* [x] **3.1.1. Modelagem de Entidades e Enums**
  * **Especificação:**
  * **Enum `EspecieAnimal`:** `Bovino = 1`, `Equino = 2`, `Caprino = 3`, `Outro = 99`.
  * **Entidade `Animal`:**
    * `Id` (`Guid`), `ProprietarioId` (`Guid`), `Nome` (obrigatório, max 100), `Especie` (`EspecieAnimal`), `Raca` (max 80), `IdadeMeses` (int? / cálculo exibido em anos/meses), `TamanhoCm` (decimal?, altura/porte), `PesoKg` (decimal?, peso > 0), `Alimentacao` (max 300), `AmbienteVive` (max 300), `Ativo` (bool, soft delete), `DataCadastroUtc`, `DataAtualizacaoUtc`.
* [x] **3.1.2. `AnimaisDbContext` e Migrations**
  * Configurar Fluent API com índices em `ProprietarioId` e `Especie`. Gerar migration inicial no SQL Server 2025.
* [x] **3.1.3. Contrato Público (`IAnimaisModuleApi`) e Serviços**
  * Expor interface para outros módulos consultarem metadados básicos de um animal (`ObterResumoAnimalAsync(Guid animalId)`) sem expor o `DbContext`.
  * Implementar `CriarAnimalAsync`, `AtualizarAnimalAsync`, `InativarAnimalAsync`, `ObterPorIdAsync`, `ListarPorProprietarioAsync` (todos retornando `Result<T>`).
* [x] **3.1.4. Endpoints (`/api/v1/animais`) — Role: `Proprietario` (leitura estendida para `Veterinario` autorizado)**
  * `POST /api/v1/animais`, `PUT /api/v1/animais/{id}`, `DELETE /api/v1/animais/{id}`, `GET /api/v1/animais`, `GET /api/v1/animais/{id}`.
* [x] **3.1.5. Testes (TDD)**
  * Validação de peso/tamanho negativos, nome obrigatório.
  * Garantia de isolamento: Proprietário A **não** pode ler, editar ou inativar animal do Proprietário B (`ErrorType.Forbidden`).

### 3.2. Módulo `Vacinacao` (Backend — Schema `vacinacao`)
* [x] **3.2.1. Modelagem de Entidades**
  * **Enum `TipoAplicacaoSanitaria`:** `Vacina = 1`, `Vermifugo = 2`.
  * **Entidade `RegistroVacinaVermifugo`:** `Id` (`Guid`), `AnimalId` (`Guid`), `Tipo` (`TipoAplicacaoSanitaria`), `NomeProduto` (obrigatório, max 150), `DataAplicacao` (`DateOnly`), `ProximaDose` (`DateOnly?`), `Observacoes` (max 500), `RegistradoPorUserId` (`Guid`).
* [x] **3.2.2. Regras de Negócio e Endpoints (`/api/v1/animais/{animalId}/vacinas`)**
  * Validar via `IAnimaisModuleApi` se o animal existe e pertence ao proprietário (ou se o veterinário possui acesso ativo via `IAcessoModuleApi`).
  * Validar que `ProximaDose`, quando informada, deve ser maior ou igual à `DataAplicacao`.
  * Retornar lista ordenada por `DataAplicacao` decrescente com flag calculada `Vencida` / `ProximaDoVencimento`.
* [x] **3.2.3. Testes (TDD)**
  * Criação de registro de vacina e vermífugo.
  * Rejeição quando `ProximaDose < DataAplicacao`.
  * Rejeição quando usuário não é dono nem veterinário autorizado.

### 3.3. Interface do Proprietário (Blazor + Radzen)
* [x] **3.3.1. Painel `/meus-animais`:** Filtro por espécie (`RadzenSelectBar`), barra de busca por nome, cards responsivos (`RadzenCard`) mostrando nome, espécie, raça, peso e botão rápido para "Vacinas" e "Acessos".
* [x] **3.3.2. Modal/Página `/animais/novo` e `/animais/{id}/editar`:** Formulário mobile-first com validações inline e feedback via notificação.
* [x] **3.3.3. Tela `/animais/{id}/vacinacao`:** Linha do tempo ou tabela responsiva (`RadzenDataGrid`) com badges coloridos (`RadzenBadge`) destacando vacinas em dia, próximas do vencimento ou atrasadas.

---

## Fase 4: Controle de Acesso e Permissões (Dono ↔ Veterinário)

*Objetivo: Garantir segurança e privacidade total — o veterinário só visualiza e atende animais explicitamente autorizados pelo proprietário.*

### 4.1. Módulo `Acesso` (Backend — Schema `acesso`)
* [x] **4.1.1. Modelagem de Entidades**
  * **Entidade `ConviteAcesso`:** `Id` (`Guid`), `AnimalId` (`Guid`), `ProprietarioId` (`Guid`), `CodigoAcesso` (string 8 chars alfanumérico único, maiúsculo), `ExpiraEmUtc` (`DateTime`), `Utilizado` (`bool`).
  * **Entidade `AcessoVeterinario`:** `Id` (`Guid`), `AnimalId` (`Guid`), `ProprietarioId` (`Guid`), `VeterinarioId` (`Guid`), `DataConcessaoUtc` (`DateTime`), `DataRevogacaoUtc` (`DateTime?`), `Ativo` (`bool`).
* [x] **4.1.2. Contrato Público (`IAcessoModuleApi`)**
  * `Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken ct);`
  * `Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken ct);`
* [x] **4.1.3. Endpoints (`/api/v1/acessos`)**
  * `POST /api/v1/acessos/convites` (`Proprietario`) → Gera código de acesso com validade de 24h para um animal específico.
  * `POST /api/v1/acessos/resgatar` (`Veterinario`) → Recebe `CodigoAcesso`, valida existência/expiração/uso, ativa `AcessoVeterinario` e marca convite como utilizado.
  * `DELETE /api/v1/acessos/{acessoId}` (`Proprietario`) → Revoga o acesso imediatamente (`Ativo = false`, `DataRevogacaoUtc = now`).
  * `GET /api/v1/acessos/animal/{animalId}` (`Proprietario`) → Lista veterinários com acesso ativo/revogado.
  * `GET /api/v1/acessos/meus-pacientes` (`Veterinario`) → Lista animais que o veterinário possui acesso ativo.
* [x] **4.1.4. Testes (TDD)**
  * Geração e resgate de código válido com sucesso.
  * Falha ao resgatar código expirado ou já utilizado.
  * Bloqueio imediato de leitura/escrita após revogação pelo proprietário.

### 4.2. Interface de Permissões (Blazor + Radzen)
* [x] **4.2.1. Área do Proprietário (`/animais/{id}/acessos`):** Botão "Gerar Código de Acesso", exibição do código em destaque + botão "Copiar", e lista de veterinários autorizados com botão "Revogar Acesso" (com `DialogService.Confirm`).
* [x] **4.2.2. Área do Veterinário (`/pacientes`):** Campo para inserir o código de acesso ("Vincular Animal") e grid/cards exibindo apenas os animais autorizados.

---

## Fase 5: Módulo de Atendimento Clínico (Ficha Digital)

*Objetivo: Digitalizar integralmente a Ficha de Atendimento Clínico de Grandes Animais em um fluxo rápido (Wizard) otimizado para celular no campo.*

### 5.1. Modelagem e Backend (`AtendimentoClinico` — Schema `clinico`)
* [x] **5.1.1. Enums Clínicos em `VetApp.Shared`**
  * `Temperamento`: `Docil`, `Agressivo`, `Inseguro`.
  * `NivelConsciencia`: `Apatico`, `Alerta`, `Excitado`, `Coma`.
  * `Postura`: `Quadrupedal`, `Decubito`, `Anormal`.
  * `EstadoNutricional`: `Caquetico`, `Magro`, `Regular`, `Gordo`.
  * `ClassificacaoFrequenciaCardiaca`: `Bradicardia`, `Normocardia`, `Taquicardia`.
  * `ClassificacaoFrequenciaRespiratoria`: `Bradipneia`, `Normopneia`, `Taquipneia`.
  * `ClassificacaoTemperatura`: `Hipotermia`, `Normotermia`, `Hipertermia`.
  * `SistemaCorporal`: `Respiratorio`, `Cardiaco`, `Digestorio`, `GenitoUrinario`, `Locomotor`, `Neurologico`.
* [x] **5.1.2. Entidade `AtendimentoClinico`**
  * **Identificação:** `Id`, `AnimalId`, `VeterinarioId`, `DataAtendimentoUtc`.
  * **Anamnese Geral:** `QueixaPrincipal`, `HistoricoMedicoPregresso`, `FormaContencao`.
  * **Avaliação Geral:** `Temperamento`, `NivelConsciencia`, `Postura`, `EstadoNutricional`.
  * **Funções Vitais:** `FrequenciaCardiacaBpm`, `ClassificacaoFC`, `FrequenciaRespiratoriaMpm`, `ClassificacaoFR`, `TemperaturaCelsius`, `ClassificacaoTemp`, `Hidratacao`, `Mucosa`, `GloboOcular`, `Comportamento`, `TempoPreenchimentoCapilar`, `Pulso`.
  * **Exame Físico por Sistemas (`ICollection<ExameSistema>`):** `Sistema` (`SistemaCorporal`), `Inspecao`, `Ausculta`, `Palpacao`, `Percussao`.
  * **Conclusão:** `SuspeitaClinica`, `ExamesComplementares`, `Prognostico`, `PrescricaoTratamentos`.
* [x] **5.1.3. Regras de Negócio e Endpoints (`/api/v1/atendimentos`)**
  * `POST /api/v1/atendimentos` (`Veterinario`) → **Obrigatório** validar permissão ativa via `IAcessoModuleApi.VeterinarioPossuiAcessoAsync`.
  * `GET /api/v1/atendimentos/animal/{animalId}` (`Proprietario` do animal ou `Veterinario` autorizado) → Histórico ordenado do mais recente ao mais antigo.
  * `GET /api/v1/atendimentos/{id}` (`Proprietario` ou `Veterinario` autorizado) → Detalhes completos da ficha.
* [x] **5.1.4. Testes (TDD)**
  * Bloqueio de criação de atendimento por veterinário sem acesso ou com acesso revogado (`403 Forbidden`).
  * Criação e recuperação completa da ficha incluindo múltiplos `ExameSistema`.
  * Visibilidade do histórico pelo proprietário do animal.

### 5.2. Interface Wizard Mobile-First (Blazor + Radzen)
* [x] **5.2.1. Página `/pacientes/{animalId}/novo-atendimento` com `RadzenSteps`:**
  * **Etapa 1 — Identificação:** Card somente leitura com dados do animal e proprietário + data/hora atual.
  * **Etapa 2 — Anamnese Geral:** Campos `RadzenTextArea` para queixa principal, histórico médico pregresso e forma de contenção.
  * **Etapa 3 — Avaliação Geral:** Botões/seletores de toque rápido (`RadzenSelectBar`) para Temperamento, Nível de consciência, Postura e Estado nutricional.
  * **Etapa 4 — Funções Vitais:** Campos numéricos (`RadzenNumeric`) para FC, FR e Temperatura com seleção rápida da classificação (Taqui/Normo/Bradi, Hiper/Normo/Hipo) + inputs para Hidratação, Mucosa, Globo ocular, TPC e Pulso.
  * **Etapa 5 — Exame Físico por Sistemas:** `RadzenAccordion` permitindo expandir apenas os sistemas avaliados (Respiratório, Cardíaco, Digestório, Gênito-urinário, Locomotor e Neurológico) com campos Inspeção, Ausculta, Palpação e Percussão.
  * **Etapa 6 — Conclusão e Prescrição:** Suspeita clínica, exames complementares, prognóstico e prescrição/tratamentos + botão "Finalizar Atendimento".
* [x] **5.2.2. Página `/animais/{animalId}/historico`:** Lista cronológica de todos os atendimentos clínicos com acesso aos detalhes e botão para PDF.

---

## Fase 6: Recursos Offline (PWA) e Exportação em PDF

*Objetivo: Garantir que o veterinário consiga trabalhar no campo sem sinal de internet e compartilhar o laudo/receita em PDF.*

### 6.1. Persistência Offline (`LocalStorage` + `SQLite`) e PWA
* [x] **6.1.1. Configuração de Manifesto e Service Worker**
  * Atualizar `wwwroot/manifest.webmanifest` (`name`: "VetApp", `short_name`: "VetApp", `display`: "standalone", ícones 192x192 e 512x512).
  * Revisar `service-worker.published.js` para cachear assets estáticos e binários WASM.
* [x] **6.1.2. Camada Offline no Cliente (`LocalStorage` + `SQLite`)**
  * **LocalStorage:** Token JWT, tema/preferências e metadados de sessão.
  * **SQLite (WASM):** Armazenar rascunhos da Ficha de Atendimento Clínico (`StatusSincronizacao`: `Rascunho`, `PendenteEnvio`, `Sincronizado`) e cache dos animais autorizados para consulta offline.
* [x] **6.1.3. Indicador de Conexão e Fila de Sincronização**
  * Exibir badge discreto no cabeçalho (`Online` / `Offline`).
  * Botão "Sincronizar Rascunhos" e sincronização automática ao detectar retorno da rede (`navigator.onLine`).

### 6.2. Exportação da Ficha Clínica em PDF
* [x] **6.2.1. Endpoint de Geração de PDF (`GET /api/v1/atendimentos/{id}/pdf`)**
  * Gerar documento PDF formatado (cabeçalho do animal/proprietário, anamnese, avaliação geral, funções vitais, exames por sistema preenchidos, suspeita clínica, prognóstico, prescrição e assinatura/CRMV do veterinário).
  * Retornar `application/pdf` com nome amigável (ex.: `atendimento-{nomeAnimal}-{yyyyMMdd}.pdf`).
* [x] **6.2.2. Integração no Frontend**
  * Botão "Baixar / Compartilhar PDF" na tela de conclusão do atendimento e no histórico do animal.

---

## Fase 7: Validação Final e Prontidão para Lançamento do MVP

*Objetivo: Auditar qualidade técnica, segurança, documentação e experiência real em dispositivos móveis.*

### 7.1. Auditoria Técnica e Testes
* [x] Executar **100% da suíte de testes** (`dotnet test`) cobrindo projetos **xUnit** e **NUnit** com zero falhas.
* [x] Verificar build em modo `Release` (`dotnet build -c Release`) sem erros e sem warnings de documentação XML ausente (`CS1591`).
* [x] Revisar interface do **Scalar** garantindo que todos os endpoints possuam descrição, exemplos de payload e respostas HTTP documentadas.
* [x] Executar busca no repositório garantindo zero credenciais/chaves fora do `.env`.

### 7.2. Teste de Campo Ponta a Ponta (Mobile)
* [ ] Testar instalação do PWA em navegador **Android (Chrome)** e **iOS (Safari)** via "Adicionar à tela inicial".
* [x] Validar fluxo completo:
  1. Cadastro do Proprietário → Cadastro de um Animal (ex.: Equino ou Bovino).
  2. Registro de uma Vacina/Vermífugo.
  3. Geração de Código de Acesso.
  4. Cadastro/Login do Veterinário → Resgate do Código.
  5. Preenchimento da Ficha Clínica completa (testando salvamento de rascunho offline e envio posterior).
  6. Download/Compartilhamento do PDF gerado.
  7. Visualização do atendimento no painel do Proprietário.
  8. Revogação do acesso pelo Proprietário e confirmação de bloqueio imediato para o Veterinário.