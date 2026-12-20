# 0002 - Autenticação com ASP.NET Core Identity e JWT Bearer Token

## Status

Aceito

## Data

2026-12-20

## Contexto

O **VetApp** atende dois perfis de usuários com responsabilidades e permissões estritamente distintas:
- **Proprietário:** gerencia seus animais, cartão de vacinação/vermifugação, histórico clínico e concede ou revoga permissões de acesso a veterinários.
- **Veterinário:** visualiza e registra atendimentos clínicos **exclusivamente** para animais explicitamente autorizados pelo respectivo proprietário.

Como o frontend é uma aplicação **Blazor WebAssembly Standalone (PWA)** consumindo a API REST (`VetApp.Api`) — inclusive com documentação interativa no **Scalar** —, a autenticação precisa ser *stateless*, padronizada em HTTP e compatível com clientes SPA/PWA.

## Decisão

Adotar **ASP.NET Core Identity** integrado a **JWT (Bearer Token)** sob as seguintes diretrizes:

1. **Persistência de identidade isolada:** utilizar `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` no schema `identity` do SQL Server 2025, estendendo `ApplicationUser` com `NomeCompleto`, `Telefone`, `TipoPerfil`, `DataCriacaoUtc` e `Ativo`.
2. **Separação explícita de roles e perfis:**
   - Roles fixas do sistema: `Proprietario` e `Veterinario`.
   - Perfis complementares dedicados: `ProprietarioPerfil` (dados da propriedade) e `VeterinarioPerfil` (`CRMV` obrigatório e único + `UF_CRMV`).
3. **Emissão e validação de JWT:**
   - Tokens assinados com algoritmo simétrico `HmacSha256` por meio de serviço dedicado (`IJwtTokenService`);
   - Claims obrigatórias: `sub` (`UserId`), `email`, `name`, `role` (`Proprietario` ou `Veterinario`), `crmv` (quando aplicável) e `jti`.
4. **Integração com OpenAPI e Scalar:** expor o esquema de segurança Bearer JWT no documento OpenAPI v1 via `BearerSecuritySchemeTransformer`, permitindo testes autenticados diretamente pelo Scalar.
5. **Segurança de segredos via `.env` (fail-fast):** `JWT_SECRET_KEY` (mínimo 256 bits / 32 bytes UTF-8), `JWT_ISSUER`, `JWT_AUDIENCE` e `JWT_EXPIRATION_MINUTES` devem residir exclusivamente no arquivo `.env` (ignorado pelo Git) e são validados na inicialização da API por `EnvironmentSettings` / `ValidateEnvironmentOnStartup()`.

## Consequências

### Positivas
- Autenticação *stateless* ideal para Blazor WASM PWA, APIs REST e testes interativos via Scalar.
- Reaproveitamento de recursos maduros de segurança do ASP.NET Core Identity (hash de senhas, gerenciamento de usuários e roles).
- Separação clara entre autorização por role (`Proprietario` vs. `Veterinario`) e autorização de domínio por animal (verificada pelo módulo `Acesso`).

### Negativas / Trade-offs
- Tokens JWT emitidos permanecem válidos até sua expiração (`JWT_EXPIRATION_MINUTES`), exigindo atenção ao tempo de vida configurado.
- O cliente Blazor precisa implementar `JwtAuthenticationStateProvider` e um `AuthorizationMessageHandler` para anexar o cabeçalho `Authorization: Bearer` e tratar expiração.

### Riscos e Mitigações
- **Risco:** vazamento ou uso de chave JWT fraca no repositório → **Mitigação:** proibição de segredos em `appsettings.json`/código, `.env` no `.gitignore` e validação *fail-fast* de tamanho mínimo (32 bytes UTF-8) em `EnvironmentConfigurationExtensions`.
- **Risco:** veterinário tentar acessar animal após revogação de permissão enquanto o JWT ainda é válido → **Mitigação:** a autorização de acesso por animal não depende de claims estáticas no JWT, sendo sempre validada em tempo real via `IAcessoModuleApi`.
