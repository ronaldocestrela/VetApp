# AGENTS.md — Guia de Desenvolvimento (VetApp PWA)

Este documento define a arquitetura, pilha tecnológica, convenções de código e regras obrigatórias para qualquer agente de IA (LLM) atuando no desenvolvimento do **VetApp**. **Siga estas diretrizes rigorosamente. Nunca tome decisões arquiteturais ou de negócio em aberto sem perguntar antes.**

## 1. Visão Geral do Produto

* **Nome do Produto / Solução:** `VetApp` (`VetApp.sln`)
* **Tipo:** Aplicação Web Progressiva (**PWA**) voltada para a gestão sanitária e clínica de animais de grande porte (**Bovinos, Equinos, Caprinos**, entre outros), conectando dois perfis principais:
  * **Proprietário:** Cadastra seus animais (nome, espécie, raça, idade, tamanho, peso, alimentação, ambiente), mantém o cartão de vacinação/vermifugação, acompanha o histórico clínico e concede/revoga permissão de acesso aos veterinários.
  * **Veterinário:** Acessa apenas os animais autorizados pelos proprietários, preenche a **Ficha de Atendimento Clínico de Grandes Animais** (Anamnese Geral e Especial, Avaliação Geral, Funções Vitais, Exame Físico por Sistemas, Suspeita Clínica, Exames Complementares, Prognóstico e Prescrição/Tratamentos).

## 2. Pilha Tecnológica (Tech Stack)

### Backend
* **Framework:** .NET 10 (ASP.NET Core Web API)
* **Arquitetura:** Monólito Modular (isolamento estrito de contextos/módulos dentro de uma única solução)
* **Comunicação entre Módulos:** Injeção de Dependência (DI) padrão do .NET via contratos/interfaces públicas (sem Mediators externos)
* **ORM / Acesso a Dados:** Entity Framework Core (EF Core 10)
* **Banco de Dados:** SQL Server 2025
* **Autenticação e Autorização:** ASP.NET Core Identity Framework com **JWT (Bearer Token)**
* **Documentação de API:** OpenAPI nativo (.NET) com **Scalar** como interface visual
* **Padrão de Retorno:** `Result<T>` (evitar uso de exceções para controle de fluxo de negócio)
* **Testes:** **xUnit** e **NUnit**
* **Segurança / Configurações:** Informações sensíveis (connection strings, chaves JWT, credenciais) **devem** residir exclusivamente em arquivos `.env` (nunca *hardcoded* ou versionados no Git).

### Frontend
* **Framework:** Blazor WebAssembly Standalone (PWA com *Service Worker* e `manifest.webmanifest`)
* **Biblioteca de UI:** **Radzen Blazor**
* **Armazenamento Offline (PWA):** **LocalStorage** combinado com **SQLite** (local/WASM) para persistência de dados e rascunhos de fichas clínicas em campo.

## 3. Estrutura e Organização do Monólito Modular

Cada módulo de domínio deve ser isolado logicamente (ex.: `Proprietarios`, `Animais`, `Acesso`, `AtendimentoClinico`, `Vacinacao`).

* Módulos **não devem** acessar diretamente o `DbContext` ou tabelas internas de outro módulo.
* A comunicação entre módulos deve ocorrer via **DI padrão do .NET**, expondo apenas interfaces/contratos públicos e DTOs.

## 4. Metodologia e Regras de Qualidade

### 4.1. TDD (Test-Driven Development)
* Todo novo comportamento de negócio ou correção de bug deve seguir o ciclo **Red → Green → Refactor**:
  1. Escrever o teste que falha (usando **xUnit** ou **NUnit**).
  2. Implementar o código mínimo para passar no teste.
  3. Refatorar mantendo os testes verdes.

### 4.2. Critério de Conclusão (Definition of Done)
* **Nenhuma tarefa deve ser considerada concluída até que toda a suíte de testes seja executada e validada com 100% de sucesso.**

### 4.3. Padrão `Result<T>`
* Serviços, handlers e casos de uso devem retornar `Result<T>` (ou `Result` sem valor), encapsulando sucesso/falha e erros tipados/descritivos.
* Controllers/Endpoints apenas traduzem o `Result<T>` para os códigos HTTP adequados (ex.: `200 OK`, `400 Bad Request`, `404 Not Found`, `403 Forbidden`).

## 5. Código, Comentários e Documentação Viva

### 5.1. Documentação XML (`<summary>`) e Comentários
* Todas as classes públicas, interfaces, métodos, DTOs, enums e endpoints **devem** possuir a tag `<summary>` (e `<param>`, `<returns>` quando aplicável).
* Utilize comentários claros no código (`//`) para explicar **o porquê** de regras de negócio complexas, validações clínicas ou decisões não óbvias.

### 5.2. Documentação Viva e ADRs
* Mantenha a documentação do projeto atualizada junto com o código (ex.: pasta `docs/`).
* Toda decisão arquitetural relevante deve ser registrada em um **ADR** (*Architecture Decision Record*) numerado em `docs/adr/` (ex.: `0001-uso-monolito-modular.md`), contendo: *Contexto, Decisão e Consequências*.

## 6. Segurança e Variáveis de Ambiente (`.env`)
* Nunca escreva senhas, strings de conexão do SQL Server 2025, chaves de assinatura de token JWT ou segredos diretamente em `appsettings.json` ou no código-fonte.
* Utilize um arquivo `.env` local (ignorado no `.gitignore`) e mantenha um `.env.example` atualizado apenas com os nomes das variáveis e valores fictícios.

## 7. Diretrizes de Conduta para a LLM
1. **Não invente requisitos:** Se alguma regra de negócio, fluxo de permissão ou detalhe técnico estiver ambíguo ou em aberto, **pare e pergunte ao usuário**. Não tome decisões sozinho.
2. **Respeite os limites da stack:** Não introduza bibliotecas concorrentes (ex.: não use MudBlazor se a stack é Radzen Blazor; não use MediatR se a comunicação entre módulos é DI padrão).
3. **Verifique antes de finalizar:** Sempre indique/execute a validação da suíte de testes antes de declarar uma tarefa como concluída.