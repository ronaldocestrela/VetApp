# ADR-0012: Storage S3/MinIO (`IFileStorageService`), Assinatura Visual do Veterinário e Documentos Clínicos em PDF

## Status

Aceito

## Data

2026-12-23

## Contexto

Com a evolução da V2 do **VetApp**, surgiu a necessidade de armazenar arquivos binários persistentes (iniciando pela assinatura visual/rubrica em PNG dos médicos veterinários e posteriormente exames oficiais como AIE, Mormo e GTA) e de emitir documentos clínicos formais (**Receitas, Laudos e Atestados**) em PDF com identificação profissional, rubrica visual, verificação pública de autenticidade via QR Code e compartilhamento prático via WhatsApp em campo.

Precisávamos garantir:
1. Isolamento estrito do Monólito Modular (os módulos de domínio não devem depender diretamente de um SDK de cloud específico).
2. Compatibilidade tanto com execução local/VPS via **MinIO** no Docker Compose quanto com buckets S3 nativos em nuvem.
3. Segurança operacional e LGPD: zero credenciais hardcoded (apenas `.env` com validação *fail-fast*), MinIO isolado em rede interna na produção (sem porta pública) e verificação pública de documentos expondo apenas metadados não sensíveis.

## Decisão

1. **Contrato `IFileStorageService` em `VetApp.Shared` + Implementação `MinioFileStorageService` com `AWSSDK.S3`:**
   - Criada a abstração `IFileStorageService` (`UploadAsync`, `DownloadAsync`, `DeleteAsync`, `GetPresignedUrlAsync`) e validações puras em `FileStorageValidation` (sanitização de chave, MIME permitido, tamanho máximo e *magic bytes* PNG).
   - Implementada `MinioFileStorageService` em `VetApp.Api/Infrastructure/Storage/` utilizando `AWSSDK.S3` com `ForcePathStyle = true` e criação idempotente do bucket padrão.
   - Adicionado serviço `minio` em `docker-compose.yml` (dev) e `docker-compose.prod.yml` (isolado em `vetapp_internal`).
   - Variáveis `MINIO_ENDPOINT`, `MINIO_ACCESS_KEY`, `MINIO_SECRET_KEY`, `MINIO_BUCKET_NAME` e `MINIO_USE_SSL` tornam-se obrigatórias com validação *fail-fast* em `EnvironmentConfigurationExtensions`.

2. **Assinatura Visual (Rubrica) do Veterinário no Módulo `Identidade`:**
   - Adicionada coluna `AssinaturaStorageKey` em `VeterinarioPerfil` (schema `identity`) e método `ObterAssinaturaStorageKeyAsync` em `IIdentidadeModuleApi` para consumo pelos demais módulos via DI.
   - Criados endpoints `PUT`, `GET` e `DELETE /api/v1/auth/veterinario/assinatura` (exclusivos para role `Veterinario`), validando MIME `image/png`, *magic bytes* PNG e limite máximo de 2 MB. O `GET` autenticado atua como proxy seguro para pré-visualização no Blazor WASM sem expor o MinIO à internet.
   - No Blazor WASM (`VetApp.Client`), criada a tela `/perfil` com `<canvas>` transparente (mouse/touch via `signaturePadInterop.js`) e upload de PNG.

3. **Documentos Clínicos (`Receita`, `Laudo`, `Atestado`) e Rubrica na Ficha Clínica (`AtendimentoClinico`):**
   - Criada entidade `DocumentoClinico` no schema `clinico` com `ConteudoEstruturadoJson` e `CodigoVerificacao` curto único (`XXXX-XXXX-XXXX`, índice único).
   - Emissão restrita a veterinários com permissão `EdicaoTotal` (`IAcessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync`).
   - Geração de PDF A4 via `QuestPDF` (Community License) embutindo a rubrica PNG do veterinário (tanto nos novos documentos quanto no PDF da Ficha Clínica existente), bloco CRMV/UF + data/hora UTC e QR Code SVG gerado offline por `QrCodeSvgGenerator` (`VetApp.Shared`).
   - Endpoint anônimo `GET /api/v1/documentos-clinicos/verificar/{codigo}` e página pública `/verificar/{codigo}` no Blazor retornando apenas metadados públicos de autenticidade (tipo, data/hora UTC, nome/CRMV do veterinário e nome/espécie do animal).
   - Compartilhamento via WhatsApp usando *Web Share API* com arquivo PDF no mobile e fallback automático de download + link `wa.me` no desktop.

## Consequências

- **Positivas:**
  - Módulos permanecem desacoplados do provedor S3/MinIO, facilitando troca para AWS S3, Cloudflare R2 ou Azure Blob (gateway S3) apenas por configuração no `.env`.
  - Testes de integração permanecem 100% determinísticos e sem dependência de Docker usando `InMemoryFileStorageService` na `VetAppWebApplicationFactory`.
  - Documentos emitidos em campo ganham rastreabilidade e verificação instantânea por proprietários e órgãos fiscalizadores sem expor dados clínicos sensíveis.
- **Trade-offs / Cuidados:**
  - Ambientes locais existentes precisam adicionar as 5 variáveis `MINIO_*` ao arquivo `.env` local (documentadas em `.env.example`) devido à validação *fail-fast*.
