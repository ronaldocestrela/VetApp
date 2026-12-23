# ADR-0015: Módulo Reprodução, Árvore Genealógica (Pedigree), Rastreabilidade Física e Documentação Sanitária Oficial

## Status

Aceito

## Data

2026-12-23

## Contexto

Na evolução para a V2 (Fase 4), o VetApp precisou incorporar quatro capacidades críticas de gestão zootécnica, sanitária e de rastreabilidade de animais de grande porte:

1. **Rastreabilidade física e QR Code individual:** suporte a múltiplos identificadores físicos por animal (brinco visual, chip RFID, marca a ferro, tatuagem, registro genealógico) com unicidade por propriedade e etiqueta imprimível apontando para `/a/{animalId}` sob política rigorosa de privacidade.
2. **Documentação sanitária oficial e checklist GTA:** armazenamento seguro de exames oficiais (como AIE e Mormo para equinos, certificados e GTA) no MinIO e consolidação de pendências impeditivas para trânsito animal.
3. **Ciclo reprodutivo:** registro de coberturas naturais, inseminação artificial (IA), diagnóstico de gestação, previsão automática de parto por espécie, partos e abortos, com agenda de partos previstos.
4. **Árvore genealógica (pedigree) e desempenho de cria:** vínculo opcional de `PaiId`/`MaeId` (ou ancestrais externos), linhagem genética e indicadores de nascimento → desmama sem permitir ciclos genealógicos.

## Decisão

1. **Novo Módulo Isolado `VetApp.Modules.Reproducao` (schema `reproducao`):**
   - Criado projeto dedicado em `src/Modules/VetApp.Modules.Reproducao` com `ReproducaoDbContext` isolado no schema `reproducao` do SQL Server 2025 e histórico de migrations próprio (`reproducao.__EFMigrationsHistory`).
   - Comunicação com os módulos `Animais` e `Acesso` exclusivamente via DI padrão do .NET (`IAnimaisModuleApi`, `IAcessoModuleApi` e `IReproducaoModuleApi`), sem acesso cruzado de `DbContext`.
   - Cálculo fisiológico de previsão de parto por espécie (`Bovino`: 285 dias, `Equino`: 340 dias, `Caprino`: 150 dias, `Outro`: manual). Ao registrar um `Parto` com `AnimalCriaId`, o módulo invoca `IAnimaisModuleApi.VincularFiliacaoCriaAsync` para preencher automaticamente `MaeId` (e `PaiId`, quando informado) se ainda estiverem nulos.

2. **Rastreabilidade Física e Fluxo Fail-Closed do QR Code Individual (`Animais`):**
   - Entidade `IdentificadorAnimal` no schema `animais` com índice único filtrado em `(ProprietarioId, Tipo, CodigoNormalizado)` para registros ativos (`Ativo = 1`), garantindo unicidade case-insensitive por propriedade.
   - Rota `/a/{animalId:guid}` no `VetApp.Client` respaldada por `GET /api/v1/animais/{id}/qr-status` com 4 cenários estritos: (a) deslogado → redireciona para `/login?returnUrl=/a/{animalId}`; (b) proprietário dono ou veterinário autorizado → abre `/animais/{id}/ficha`; (c) veterinário autenticado sem acesso → retorna `PodeSolicitarAcesso` **sem vazar nome ou dados do animal**, permitindo disparar solicitação rápida apenas com `AnimalId`; (d) outro proprietário → `403 Forbidden`.
   - Etiqueta imprimível em `GET /api/v1/animais/{id}/qrcode` utilizando **QuestPDF** + `QrCodeSvgGenerator` (`formato=pdf` padrão ou `formato=svg`), evitando dependências raster nativas adicionais.

3. **Documentação Sanitária Oficial com MinIO e Resumo GTA (`Animais` + `Vacinacao`):**
   - Entidade `DocumentoSanitarioOficial` no schema `animais` persistindo arquivos PDF/imagem via `IFileStorageService` (MinIO/S3) sob a chave `documentos-oficiais/animais/{animalId}/{docId}.{ext}`.
   - Endpoint `GET /api/v1/animais/{id}/resumo-gta` cruza `IIdentidadeModuleApi`, identificadores ativos, exames oficiais válidos (exigindo AIE e Mormo negativos e dentro da validade para `Equino`) e `IVacinacaoModuleApi.ListarVacinasVigentesAsync` + carências ativas.
   - Veterinários com permissão `EdicaoTotal` podem gerenciar identificadores físicos e documentos oficiais; veterinários `SomenteLeitura` recebem `403 Forbidden`.

4. **Genealogia Auto-Referenciada sem Ciclos (`Animais`):**
   - Adicionados em `Animal`: `PaiId`, `MaeId`, `NomePaiExterno`, `NomeMaeExterno`, `LinhagemGenetica`, `PesoNascimentoKg`, `DataNascimento`, `PesoDesmamaKg`, `DataDesmama`.
   - FKs auto-referenciadas configuradas com `DeleteBehavior.NoAction` para evitar erro de múltiplos caminhos em cascata no SQL Server 2025.
   - Validação centralizada em `GenealogiaValidator` (compartilhada entre `AnimaisService` e `AnimaisModuleApi.VincularFiliacaoCriaAsync`): exige que `PaiId`/`MaeId` estejam ativos e pertençam ao **mesmo `ProprietarioId`** (isolamento multi-tenant; ancestrais externos usam `NomePaiExterno`/`NomeMaeExterno`) e executa busca em largura nos ancestrais antes de persistir, impedindo auto-referência e ciclos indiretos em múltiplas gerações.
   - Na consulta `GET /api/v1/animais/{id}/pedigree?profundidade=1..5`, ancestrais inativados historicamente (`Ativo = false`) são preservados na árvore genealógica com `NoPedigreeDto.Ativo = false`, enquanto a lista de `Prole` exibe apenas crias ativas com cálculo de ganho e GMD nascimento → desmama.

## Consequências

- **Positivas:**
  - Isolamento modular preservado com 7 schemas independentes (`identity`, `animais`, `vacinacao`, `acesso`, `clinico`, `manejo`, `reproducao`).
  - Privacidade garantida na leitura presencial de QR Codes em baias e fazendas.
  - Consistência automática entre partos registrados em `Reproducao` e a árvore genealógica em `Animais`.
  - Etiquetas QR Code em PDF vetorial de alta nitidez sem dependência de bibliotecas gráficas nativas adicionais.
- **Trade-offs / Pontos de Atenção:**
  - A desnormalização de `ProprietarioId` em `IdentificadorAnimal` exige que transferências futuras de propriedade de animais atualizem também os identificadores vinculados.
  - A tabela `Animais` possui FKs auto-referenciadas com `NoAction`, portanto exclusões físicas (não usadas no sistema, que adota soft delete) exigiriam limpeza prévia das referências.
