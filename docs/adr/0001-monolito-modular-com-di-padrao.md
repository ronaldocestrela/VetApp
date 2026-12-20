# 0001 - Monólito Modular com Injeção de Dependência Padrão do .NET

## Status

Aceito

## Data

2026-12-20

## Contexto

O **VetApp** é uma aplicação PWA voltada à gestão sanitária e clínica de animais de grande porte, composta por domínios bem definidos: **Identidade**, **Animais**, **Vacinação**, **Acesso (Proprietário ↔ Veterinário)** e **Atendimento Clínico**.

Para o MVP, adotar microsserviços traria sobrecarga operacional desproporcional (múltiplos deploys, rede distribuída, consistência eventual e observabilidade distribuída). Por outro lado, um monólito em camadas sem fronteiras claras tende a gerar acoplamento forte entre tabelas, `DbContext` compartilhado e dificuldade de evolução.

Além disso, o uso de bibliotecas externas de mediação (como MediatR) acrescentaria indireção desnecessária para chamadas síncronas em processo entre módulos.

## Decisão

Adotar a arquitetura de **Monólito Modular** em **.NET 10** (`VetApp.Api` como host HTTP e raiz de composição), regida pelas seguintes regras obrigatórias:

1. **Isolamento estrito de módulos:** cada contexto de domínio (`Identidade`, `Animais`, `Vacinação`, `Acesso`, `AtendimentoClinico`) é isolado logicamente e encapsula suas próprias entidades, regras de negócio e persistência.
2. **Isolamento de banco por schema no SQL Server 2025:** cada módulo possui seu próprio `DbContext`, *schema* dedicado e tabela própria de histórico de migrations (`__EFMigrationsHistory` no respectivo schema), centralizados em `VetApp.Shared.Database.DatabaseSchemas`:
   - `identity`
   - `animais`
   - `vacinacao`
   - `acesso`
   - `clinico`
3. **Proibição de acesso cruzado a dados:** um módulo **nunca** referencia ou acessa diretamente o `DbContext` ou tabelas de outro módulo/schema.
4. **Comunicação exclusivamente via DI padrão do .NET:** toda integração entre módulos ocorre por meio de interfaces/contratos públicos e DTOs registrados no container nativo `IServiceCollection` (ex.: `IAnimaisModuleApi`, `IAcessoModuleApi`), sem introdução de mediators externos.

```mermaid
flowchart TB
    Api["VetApp.Api (Composição DI + Endpoints HTTP)"]
    Api --> ModId["Módulo Identidade"]
    Api --> ModAni["Módulo Animais"]
    Api --> ModVac["Módulo Vacinação"]
    Api --> ModAce["Módulo Acesso"]
    Api --> ModCli["Módulo Atendimento Clínico"]

    ModVac -. "DI: IAnimaisModuleApi / IAcessoModuleApi" .-> ModAni
    ModVac -. "DI: IAcessoModuleApi" .-> ModAce
    ModCli -. "DI: IAcessoModuleApi" .-> ModAce

    ModId --> DbId[("SQL Server 2025\nschema: identity")]
    ModAni --> DbAni[("SQL Server 2025\nschema: animais")]
    ModVac --> DbVac[("SQL Server 2025\nschema: vacinacao")]
    ModAce --> DbAce[("SQL Server 2025\nschema: acesso")]
    ModCli --> DbCli[("SQL Server 2025\nschema: clinico")]
```

## Consequências

### Positivas
- Simplicidade operacional de build, depuração, testes de integração (`WebApplicationFactory<Program>`) e deploy único.
- Fronteiras de domínio explícitas que impedem acoplamento acidental entre schemas e facilitam eventual extração futura para serviços independentes.
- Rastreabilidade direta de chamadas entre módulos via interfaces tipadas na DI nativa do .NET, sem dependência de bibliotecas de mediação de terceiros.

### Negativas / Trade-offs
- Consultas que combinem informações de múltiplos módulos exigem composição em memória via contratos públicos em vez de `JOIN` SQL direto entre schemas.
- Maior número de `DbContext`s e históricos de migrations a manter sincronizados durante o deploy.

### Riscos e Mitigações
- **Risco:** um módulo passar a referenciar entidades ou `DbContext` internos de outro módulo → **Mitigação:** revisão de código obrigatória seguindo [AGENTS.md](../../AGENTS.md), exposição apenas de contratos públicos e DTOs, e validação por testes automatizados.
- **Risco:** dependências circulares entre módulos via DI → **Mitigação:** manter o grafo de dependências acíclico, com contratos coesos e bem delimitados.
