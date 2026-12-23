# ADR-0014: Catálogo Híbrido de Princípios Ativos Antiparasitários e Inferência Automática de Grupo Químico

- **Status:** Aceito
- **Data:** 2026-12-23
- **Módulos afetados:** `VetApp.Shared`, `VetApp.Modules.Vacinacao`, `VetApp.Api`, `VetApp.Client`

## Contexto

Na entrega inicial do item **2.3 (Controle e Rodízio de Antiparasitários)** da V2, o controle de resistência parasitária dependia exclusivamente do enum `GrupoQuimicoAntiparasitario` com 6 grupos químicos básicos (`Avermectinas`, `Benzimidazois`, `Imidazotiazois`, `Organofosforados`, `Piretroides`, `Salicilanilidas`) e seleção manual pelo usuário. Isso apresentava três limitações práticas no uso em campo:

1. Produtores e veterinários frequentemente conhecem o **princípio ativo** (ex.: *Ivermectina*, *Amitraz*, *Fipronil*, *Fluazuron*), mas podem não selecionar manualmente o grupo químico correspondente — fazendo com que a aplicação fosse ignorada pelo motor `SugestorRodizioAntiparasitario`.
2. Grupos químicos essenciais para controle de carrapatos em grandes animais no Brasil (`Formamidinas`, `Fenilpirazois` e `Benzoilfenilureias`) não estavam representados como opções próprias.
3. Os rótulos de grupos químicos estavam duplicados entre backend (`SugestorRodizioAntiparasitario`) e telas Blazor (`AnimalVacinacao.razor` e `AplicacaoSanitariaLoteDialog.razor`).

## Decisão

1. **Expansão de `GrupoQuimicoAntiparasitario` (`VetApp.Shared`):**
   - Adicionados `Formamidinas = 7`, `Fenilpirazois = 8` e `Benzoilfenilureias = 9`, preservando todos os valores inteiros anteriores e `Outro = 99`.
2. **Arquitetura Híbrida para o Catálogo de Princípios Ativos:**
   - **Backend (`vacinacao.PrincipiosAtivosAntiparasitarios`):** Entidade EF Core persistida no schema isolado `vacinacao` com índice único em `NomeNormalizado`, semeada deterministicamente via `PrincipiosAtivosSeed` e exposta em `GET /api/v1/vacinacao/principios-ativos` (filtros opcionais `termo` e `grupoQuimico`).
   - **Shared / Offline (`CatalogoAntiparasitariosPadrao` em `VetApp.Shared`):** Fonte única dos 23 princípios ativos iniciais (com `Guid`s determinísticos compartilhados com o seed do banco), dos rótulos amigáveis dos grupos químicos e da lógica de normalização/inferência, servindo como fallback transparente 100% offline no PWA Blazor WebAssembly.
3. **Inferência Automática Não-Invasiva:**
   - Em `VacinacaoService` (`RegistrarAsync`, `AtualizarAsync`, `RegistrarMedicamentoAsync`) e `VacinacaoModuleApi.RegistrarEmLoteAsync`, quando `GrupoQuimico` não é informado (`null`) e `PrincipioAtivo` corresponde a um item do catálogo (exato ou contido no texto, como `"Amitraz 12,5%"`), o grupo químico é inferido automaticamente.
   - Qualquer seleção explícita do usuário (inclusive `Outro`) é sempre preservada; aplicações do tipo `Vacina` não sofrem inferência antiparasitária.
4. **Experiência de Campo (Radzen Blazor):**
   - Substituídos os inputs simples de `Princípio Ativo` por `RadzenAutoComplete` em `AnimalVacinacao.razor` e `AplicacaoSanitariaLoteDialog.razor`, pré-selecionando automaticamente o `GrupoQuimico` ao escolher um princípio ativo do catálogo e permitindo texto livre para itens não catalogados.

## Consequências

### Positivas
- Reduz drasticamente falsos negativos no motor de rodízio de antiparasitários causados por omissão manual do grupo químico.
- Funciona tanto conectado à API (permitindo futura expansão/curadoria do catálogo no banco sem redeploy) quanto 100% offline no curral via `CatalogoAntiparasitariosPadrao`.
- Elimina duplicação de rótulos de `GrupoQuimicoAntiparasitario` entre backend e frontend.

### Pontos de Atenção
- O catálogo padrão em `VetApp.Shared` deve ser mantido sincronizado com novas entradas padrão caso o time deseje que elas também estejam disponíveis offline antes da primeira carga online.
- Os ADRs previstos para as Fases 4 e 5 no `v2_roadmap.md` passam a iniciar a partir de `0015`.
