# 0011 - Evolução do Módulo Acesso: Permissões Granulares, Concessão Direta, Solicitações Rápidas e QR Code Offline

## Status

Aceito

## Data

2026-12-23

## Contexto

Na evolução Pós-MVP (**V2 — Fase 1.1**), o fluxo de compartilhamento Proprietário ↔ Veterinário precisava atender a cenários operacionais de campo sem violar o isolamento do Monólito Modular nem a estratégia PWA offline-first:

1. **Permissões granulares:** proprietários precisam liberar consultas para segunda opinião ou acompanhamento sem permitir escrita no prontuário ou cartão sanitário (`SomenteLeitura` vs `EdicaoTotal`).
2. **Concessão direta e solicitação rápida:** depender exclusivamente de códigos temporários de 8 caracteres gera atrito em atendimentos presenciais no curral; veterinários precisam poder solicitar acesso e proprietários precisam poder conceder acesso buscando por e-mail ou CRMV/UF.
3. **Identificação do proprietário sem alterar o schema `identity`:** o perfil de proprietário não possui campo CPF nem código externo dedicado nesta fase; era necessário definir como localizar o proprietário com segurança mantendo `Identidade` intacto.
4. **QR Code compatível com PWA offline:** a exibição e leitura de QR Codes em campo não devem depender de serviços externos ou CDNs.

## Decisão

1. **Níveis de permissão (`NivelPermissaoAcesso`) e reforço inter-módulos:**
   - Adicionado `NivelPermissaoAcesso` (`SomenteLeitura = 1`, `EdicaoTotal = 2`) em `VetApp.Shared` e nas entidades `ConviteAcesso` e `AcessoVeterinario` (default `EdicaoTotal` para retrocompatibilidade).
   - Estendida `IAcessoModuleApi` com `VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken ct)`.
   - `AtendimentoClinicoService.CriarAsync` e as operações de escrita de `VacinacaoService` (`RegistrarAsync`, `AtualizarAsync`, `ExcluirAsync`) passaram a exigir `VeterinarioPossuiPermissaoEdicaoAsync`, retornando `403 Forbidden` para acessos `SomenteLeitura`, mantendo leituras autorizadas via `VeterinarioPossuiAcessoAsync`.
2. **Busca de veterinários e localização de proprietários exclusivamente via contratos DI:**
   - `IIdentidadeModuleApi` foi estendida com `BuscarVeterinariosAsync` (e-mail ou CRMV/UF) e `ObterProprietarioPorEmailOuTelefoneAsync` (e-mail ou telefone normalizado já existentes em `ApplicationUser`, sem alterações de schema em `Identidade`).
   - `IAnimaisModuleApi` foi estendida com `ListarResumosAnimaisPorProprietarioAsync` para suportar liberação em lote na aprovação de solicitações sem acessar `AnimaisDbContext`.
3. **Entidade `SolicitacaoAcesso` no schema `acesso`:**
   - Permite abertura de solicitação com ou sem `AnimalId` específico.
   - Na aprovação (`POST /api/v1/acessos/solicitacoes/{id}/aprovar`), quando `AnimalId == null`, o proprietário escolhe explicitamente quais animais liberar (ou marca todos os animais ativos) e pode ajustar o `NivelPermissao` aprovado.
4. **QR Code 100% offline em C# + JS Interop:**
   - Implementado gerador nativo ISO/IEC 18004 em C# (`QrCodeSvgGenerator` em `VetApp.Shared`) produzindo SVG sem dependências externas.
   - Implementado leitor de câmera offline (`vetapp-qrcode.js`) utilizando `BarcodeDetector` nativo com fallback gracioso para digitação manual.

## Consequências

### Positivas
- Privacidade e controle fino: proprietários podem alternar imediatamente entre `SomenteLeitura` e `EdicaoTotal` (`PATCH /api/v1/acessos/{acessoId}/permissao`) ou aprovar solicitações selecionando exatamente quais animais compartilhar.
- Zero acoplamento físico entre módulos e zero migrations extras em `Identidade`.
- Geração de QR Code determinística, testável em xUnit e 100% funcional offline no Blazor WASM.

### Negativas / Trade-offs
- Navegadores sem suporte nativo à API `BarcodeDetector` recorrem à digitação manual do código de 8 caracteres ou e-mail/telefone até eventual adição de decodificador JS local adicional.
- O contrato `IIdentidadeModuleApi` passa a expor duas consultas adicionais de busca controlada para suporte ao módulo `Acesso`.
