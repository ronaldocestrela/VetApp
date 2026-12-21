# Configuração do Banco de Dados — SQL Server 2025

O **VetApp** utiliza o **SQL Server 2025** com arquitetura de **Monólito Modular**, isolando cada módulo de domínio em seu próprio *schema* lógico dentro do mesmo banco de dados.

## 1. Preparação das Variáveis de Ambiente (`.env`)

1. Copie o arquivo modelo na raiz do repositório:
   ```bash
   cp .env.example .env
   ```
2. Preencha uma senha forte em `SQLSERVER_SA_PASSWORD` (atendendo à política de complexidade do SQL Server: mínimo 8 caracteres, maiúsculas, minúsculas, números e símbolos) e atualize `DB_CONNECTION_STRING` com a mesma senha.
3. Defina uma chave simétrica segura de no mínimo **32 bytes (256 bits)** em `JWT_SECRET_KEY`.

> **Importante:** O arquivo `.env` está listado no `.gitignore` e **nunca** deve ser versionado.

## 2. Subindo o SQL Server 2025 com Docker Compose

Na raiz do repositório, execute:

```bash
docker compose up -d
```

Verifique se o container atingiu o status `healthy`:

```bash
docker compose ps
```

Os dados são preservados no volume nomeado `vetapp_sqlserver_data`. Para derrubar o container mantendo os dados:

```bash
docker compose down
```

## 3. Alternativa: Instância Local do SQL Server 2025

Caso utilize uma instância local instalada diretamente no sistema operacional:
- Ajuste `DB_CONNECTION_STRING` no `.env` apontando para sua instância local (ex.: `Server=localhost;Database=VetAppDb;...`).
- Mantenha todas as credenciais exclusivamente no `.env`.

## 4. Isolamento por Schemas no Monólito Modular

Cada módulo possui seu próprio `DbContext`, *schema* dedicado e tabela própria de histórico de *migrations* (`__EFMigrationsHistory` dentro do respectivo schema), definidos em `VetApp.Shared.Database.DatabaseSchemas`:

| Módulo | Schema | Responsabilidade |
| :--- | :--- | :--- |
| Identidade | `identity` | Usuários (`ASP.NET Core Identity`), roles e perfis |
| Animais | `animais` | Cadastro de grandes animais (bovinos, equinos, caprinos, etc.) |
| Vacinação | `vacinacao` | Cartão de vacinação e vermifugação |
| Acesso | `acesso` | Convites e permissões Proprietário ↔ Veterinário |
| Atendimento Clínico | `clinico` | Ficha de atendimento clínico e exames por sistemas |

**Regra arquitetural:** Um módulo nunca acessa diretamente o `DbContext` ou tabelas do schema de outro módulo. Toda comunicação entre módulos ocorre exclusivamente via interfaces públicas registradas na Injeção de Dependência (DI) padrão do .NET.

## 5. Aplicação Automática de Migrations no Arranque

Ao iniciar o `VetApp.Api`, o método `app.ApplyDatabaseMigrationsAsync()` resolve todos os migradores registrados via `IModuleDatabaseMigrator` (um por módulo) e executa `Database.MigrateAsync()` sequencialmente na ordem de registro (`Identidade`, `Animais`, `Vacinacao`, `Acesso`, `AtendimentoClinico`).

- Em ambientes com **SQL Server 2025** (desenvolvimento ou produção via Docker), o banco e todos os schemas/tabelas pendentes são criados e atualizados automaticamente no arranque da API.
- Em testes de integração que substituem os contextos por **SQLite In-Memory**, o migrador detecta que o provedor não é SQL Server e ignora a execução de migrations T-SQL automaticamente.
- Caso ocorra falha de conexão ou erro em alguma migration, a inicialização é interrompida (*fail-fast*) com registro em log crítico.
