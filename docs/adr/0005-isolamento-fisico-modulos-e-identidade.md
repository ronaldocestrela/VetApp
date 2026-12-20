# 0005 - Isolamento Físico de Módulos, Unicidade Composta de CRMV e Testes de Integração com SQLite In-Memory

## Status

Aceito

## Data

2026-12-20

## Contexto

Ao iniciar a implementação do primeiro módulo de domínio real (**Fase 2 — Identidade, Autenticação e Perfis**), surgiram três decisões arquiteturais e operacionais que estabelecem o padrão para todos os módulos futuros (`Animais`, `Vacinacao`, `Acesso` e `AtendimentoClinico`):

1. **Fronteira física dos módulos no Monólito Modular:** manter os módulos apenas como pastas dentro de `VetApp.Api` permitiria referências acidentais entre `DbContext`s e entidades internas.
2. **Unicidade do registro profissional (CRMV):** no Brasil, o Conselho Regional de Medicina Veterinária é estadual, podendo existir o mesmo número em UFs distintas (ex.: `12345/SP` e `12345/MG`).
3. **Execução determinística da suíte de integração:** exigir uma instância ativa do SQL Server 2025 via Docker em toda execução local ou CI de `dotnet test` adicionaria fragilidade operacional no ciclo TDD.

## Decisão

1. **Projetos dedicados por módulo em `src/Modules/`:** cada domínio será estruturado como uma biblioteca de classes independente (`src/Modules/VetApp.Modules.<Modulo>`), iniciando por `VetApp.Modules.Identidade`, referenciada apenas pela composição em `VetApp.Api` e pelos projetos de teste, impondo isolamento em tempo de compilação.
2. **Índice único composto `(CRMV, UF_CRMV)`:** na tabela `identity.VeterinariosPerfis`, a unicidade é aplicada sobre o par normalizado `(Crmv, UfCrmv)` (`UX_VeterinariosPerfis_Crmv_UfCrmv`), validando a UF contra as 27 siglas brasileiras oficiais.
3. **SQLite In-Memory na suíte `VetApp.Tests.Integration`:** `VetAppWebApplicationFactory` substitui o provedor EF Core por uma conexão SQLite em memória isolada por instância de teste (`Database.EnsureCreated()`), preservando **SQL Server 2025** como provedor oficial da aplicação e das migrations (`__EFMigrationsHistory` no schema de cada módulo).

## Consequências

### Positivas
- Isolamento arquitetural garantido pelo compilador (.NET) entre módulos do Monólito Modular.
- Modelagem fiel à regra real dos conselhos regionais brasileiros (CRMV por UF).
- Execução rápida (< 5s), offline e 100% determinística de toda a suíte `dotnet test` (xUnit + NUnit) sem dependência de containers.

### Negativas / Trade-offs
- Diferenças sutis entre SQLite e SQL Server (como suporte a schemas SQL) exigem atenção ao configurar `OnModelCreating` (ignorando `HasDefaultSchema` apenas quando o provedor for SQLite).
- Requer validação periódica das migrations contra o SQL Server 2025 real via `docker compose up -d` e `dotnet ef database update`.
