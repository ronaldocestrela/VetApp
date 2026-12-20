# 0004 - Padrão `Result<T>` para Fluxo de Negócio e TDD Obrigatório

## Status

Aceito

## Data

2026-12-20

## Contexto

Em sistemas de gestão clínica e controle de acesso, falhas esperadas de domínio (ex.: validação de campos, animal não encontrado, CRMV duplicado, permissão revogada) ocorrem com frequência e fazem parte do fluxo normal da aplicação. Lançar exceções para controlar esses fluxos torna os contratos dos serviços implícitos, degrada a legibilidade e mistura erros de negócio com falhas técnicas inesperadas.

Simultaneamente, a confiabilidade das regras de permissão (Proprietário ↔ Veterinário) e dos registros sanitários/clínicos exige cobertura de testes consistente desde a fundação do projeto.

## Decisão

Estabelecer o padrão **`Result` / `Result<T>`** e o ciclo **TDD (Red → Green → Refactor)** como práticas obrigatórias em todo o projeto:

1. **Abolição de exceções para fluxo de negócio:**
   - Serviços, handlers e casos de uso devem retornar `Result` ou `Result<T>` (implementados em `VetApp.Shared.Results`);
   - Falhas são representadas pelo record tipado `Error(string Code, string Message, ErrorType Type)`, classificadas em `Validation`, `NotFound`, `Unauthorized`, `Forbidden`, `Conflict` e `Failure`;
   - Exceções ficam restritas a violações de invariantes de programação ou falhas críticas de infraestrutura (ex.: acesso a `Result<T>.Value` em resultado com falha, ou ausência de variáveis obrigatórias do `.env` na inicialização).
2. **Tradução padronizada na borda HTTP:**
   - Endpoints da `VetApp.Api` apenas delegam ao serviço e traduzem o resultado por meio de `ResultHttpExtensions` (`ToHttpResult()` e `ToCreatedHttpResult()`), retornando `200 OK`, `201 Created`, `204 No Content` ou `ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `500`) com `errorCode` e `errorType`.
3. **Ciclo TDD obrigatório com xUnit e NUnit:**
   - Todo novo comportamento de negócio ou correção de bug segue **Red → Green → Refactor**;
   - A suíte utiliza **xUnit** e **NUnit** em `VetApp.Tests.Unit` e testes de contrato/integração com `WebApplicationFactory<Program>` em `VetApp.Tests.Integration`;
   - **Critério de conclusão (Definition of Done):** nenhuma tarefa é considerada concluída sem **100% da suíte passando** (`dotnet test`) e build limpo com documentação XML (`<summary>`) sem warnings `CS1591`.

## Consequências

### Positivas
- Assinaturas explícitas nos serviços: quem consome um método sabe imediatamente que a operação pode falhar e trata o desfecho de forma tipada.
- Endpoints HTTP enxutos e consistentes, com respostas `ProblemDetails` previsíveis para o cliente Blazor e para o Scalar.
- Alta segurança para refatorações contínuas graças à rede de testes construída em TDD desde a Fase 1.

### Negativas / Trade-offs
- Maior verbosidade inicial na definição de códigos de erro e no encadeamento de verificações `IsFailure` nos serviços.
- Disciplina constante para escrever o teste antes da implementação e manter documentação XML em todos os símbolos públicos.

### Riscos e Mitigações
- **Risco:** proliferação de códigos de erro inconsistentes entre módulos → **Mitigação:** adotar convenção hierárquica `<Modulo>.<Motivo>` (ex.: `Animal.NaoEncontrado`) e centralizar erros de domínio em classes estáticas por módulo.
- **Risco:** uso indevido de `Result<T>.Value` sem verificar `IsSuccess` → **Mitigação:** guarda explícita em `Result<T>.Value` lançando `InvalidOperationException` com código e mensagem do erro, coberta por testes unitários.
