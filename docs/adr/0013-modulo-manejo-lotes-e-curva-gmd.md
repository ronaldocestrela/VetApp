# ADR-0013 — Módulo Manejo: Lotes/Piquetes, Ações Coletivas e Curva de GMD

## Status

Aceito

## Data

2026-12-23

## Contexto

Na evolução pós-MVP (Fase 3 da V2), o VetApp precisava escalar a operação de propriedades rurais permitindo:

1. Organizar animais de grande porte em **lotes e piquetes**, mantendo o histórico temporal de movimentações.
2. Executar **ações de manejo coletivo** (vacinação, vermifugação e pesagem em lote) com escala no curral e suporte offline no PWA.
3. Registrar o **histórico de pesagens** e calcular o **Ganho de Peso Médio Diário (GMD)** com detecção automática de perda de peso atípica.

Tudo isso preservando o isolamento estrito entre módulos do Monólito Modular (`AGENTS.md`), sem acesso cruzado de `DbContext`.

## Decisão

1. **Novo Módulo Isolado (`VetApp.Modules.Manejo` — schema `manejo`):**
   - Criado o projeto `src/Modules/VetApp.Modules.Manejo` com `ManejoDbContext` dedicado no schema SQL Server `manejo` e histórico próprio de migrations (`[manejo].[__EFMigrationsHistory]`).
   - Entidades persistidas: `Lote`, `LoteAnimal`, `OperacaoManejoLote` e `RegistroPesagem`.
2. **Comunicação Inter-Módulos Exclusiva via DI (`VetApp.Shared.Contracts.Modules`):**
   - `Manejo` consome `IAcessoModuleApi`, `IAnimaisModuleApi` (estendida com `AtualizarPesosEmLoteAsync`) e `IVacinacaoModuleApi` (estendida com `RegistrarEmLoteAsync`).
   - `Manejo` expõe `IManejoModuleApi` (`ListarAnimaisAtivosDoLoteAsync` e `ContarAnimaisAtivosDoLoteAsync`) para consumo futuro pelo módulo `Financeiro` (Fase 5).
3. **Regras de Negócio Estruturais:**
   - **1 Lote Ativo por Animal:** Cada animal possui no máximo um vínculo `LoteAnimal` com `DataSaidaUtc == null` (garantido em domínio e via índice único filtrado no SQL Server). Ao vincular ou transferir para outro lote, o vínculo anterior é encerrado automaticamente preservando o histórico.
   - **Permissões Proprietário vs. Veterinário:** Apenas o `Proprietario` gerencia o ciclo de vida dos lotes e movimentações (CRUD, adicionar, remover, transferir). O `Veterinario` visualiza lotes contendo animais autorizados e executa manejo coletivo (vacinar/vermifugar/pesar) apenas quando possui `NivelPermissaoAcesso.EdicaoTotal` em todos os animais-alvo.
   - **Unicidade de Pesagem por Data e Idempotência Offline:** Índice único `(AnimalId, DataPesagem)` rejeita segunda pesagem distinta no mesmo dia (evitando divisão por zero no cálculo de GMD). Reenvios da fila offline com o mesmo `ClientRequestId` são tratados de forma idempotente via índice único filtrado em `ClientRequestId`.
   - **Edição, Vínculo Automático de Lote e Ressincronização de Peso:** Pesagens individuais sem `LoteId` explícito vinculam-se automaticamente ao lote ativo atual do animal (quando existir). A edição (`PUT /api/v1/animais/{animalId}/pesagens/{id}`) respeita autoria/permissão (`Proprietario` dono ou autor com `EdicaoTotal`) e unicidade de data. Tanto na edição quanto na exclusão (`DELETE`), o peso atual em `Animais` é ressincronizado automaticamente com a pesagem mais recente restante (preservando o peso cadastral caso não reste nenhuma pesagem no histórico).
   - **Cálculo de GMD e Alerta de Perda Atípica:** `CalculadoraGmdService` calcula `GMD = (P2 - P1) / (D2 - D1)` em `kg/dia`, GMD acumulado do período, preserva `Observacoes` e `LoteId` em cada `PontoCurvaGmdDto` e dispara `AlertaPerdaPeso = true` quando `GMD < 0` ou a queda percentual atinge/ultrapassa o limiar configurável (padrão `5%`).
4. **Integração Offline e Visualização no PWA (`VetApp.Client`):**
   - `ManejoApiClient` implementa `IPesagemOfflineSyncClient`, conectando automaticamente o wizard de pesagem no curral (`PesagemLoteWizardDialog`) e a tela de pesagens individuais (`AnimalPesagensGmd`) à fila offline existente em `OfflineSyncService` (SQLite WASM), exibindo pesagens pendentes offline na própria tela.
   - `AnimalFichaCompleta` incorpora banner de alerta ativo de perda de peso e aba dedicada **Pesagens & GMD** com gráfico `RadzenChart` + `RadzenLineSeries` destacando pontos anômalos com marcadores dedicados (sem segmentos de linha entre alertas não consecutivos).

## Consequências

- **Positivas:**
  - Isolamento físico e lógico preservado entre os 6 módulos do Monólito Modular.
  - Operações de vacinação e pesagem em lote mantêm consistência e rastreabilidade individual por animal sem duplicar lógica sanitária ou cadastral.
  - Uso em curral sem sinal de internet garantido via SQLite WASM + sincronização idempotente.
- **Trade-offs:**
  - A sincronização de peso atual em `Animais` após pesagem ocorre via chamada inter-módulo `IAnimaisModuleApi.AtualizarPesosEmLoteAsync` após o `SaveChangesAsync` de `Manejo` (consistência coordenada em processo único).
