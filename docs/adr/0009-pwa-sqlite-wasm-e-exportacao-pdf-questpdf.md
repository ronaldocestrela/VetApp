# 0009 - Persistência Offline PWA com sql.js/IndexedDB e Exportação de Ficha Clínica em PDF com QuestPDF

## Status

Aceito

## Data

2026-12-20

## Contexto

Na **Fase 6 (Recursos Offline PWA e Exportação em PDF)** foi necessário concretizar a estratégia híbrida definida no ADR-0003 (`LocalStorage` + `SQLite WASM`) no cliente Blazor WebAssembly Standalone (`VetApp.Client`) e implementar a geração de laudo/prescrição clínica em PDF (`GET /api/v1/atendimentos/{id}/pdf`) no módulo `VetApp.Modules.AtendimentoClinico`:

1. **SQLite no navegador sem acoplamento de build nativo:** rodar `SQLitePCLRaw` nativo em .NET WASM exigiria o workload `wasm-tools`/Emscripten em todos os ambientes de build e CI.
2. **Operação 100% offline em campo:** os assets do motor SQLite WASM não podem depender de CDN externa; precisam ser cacheados localmente pelo Service Worker (`service-worker.published.js`) e persistidos entre recarregamentos do navegador.
3. **Exportação de PDF leve e padronizada no backend:** a ficha clínica precisa ser renderizada com identidade visual consistente (`logo.jpeg`), layout legível para impressão/WhatsApp e sem dependências pesadas de navegador headless (Chromium/Playwright) no servidor.
4. **Experiência mobile-first e proteção contra perda de dados:** no campo, o veterinário compartilha o PDF diretamente pelo celular e pode encerrar sessão com rascunhos ainda não sincronizados ou enfrentar expiração de JWT (`401`).

## Decisão

1. **Motor SQLite WASM via `sql.js` + IndexedDB empacotado localmente:**
   - Empacotar `sql-wasm.js` e `sql-wasm.wasm` em `src/VetApp.Client/wwwroot/lib/sqljs/` (inclusos no cache do `service-worker.published.js`) e persistir o arquivo binário exportado do banco SQLite no `IndexedDB` (`vetapp-sqlite-storage`).
   - Isolar o acesso no cliente por meio da interface `IOfflineDatabaseService` (`SqliteWasmOfflineDatabaseService`), mantendo tabelas `pacientes_cache` e `rascunhos_atendimento` controladas por `StatusSincronizacao` (`Rascunho`, `PendenteEnvio`, `Sincronizado`).
   - Manter no `LocalStorage` apenas token JWT e preferências/metadados leves (`PreferenciasLocalStorageService`).
   - Excluir rotas `/api/*` do cache do Service Worker para evitar respostas obsoletas ou mascaramento de falhas offline.
2. **Conectividade, Fila de Sincronização e Proteção no Logout:**
   - Monitorar `navigator.onLine` (`IConnectivityService`) exibindo badge discreto `Online`/`Offline` no cabeçalho (`MainLayout.razor`) e disparando sincronização automática via `IOfflineSyncService` ao retornar a conexão (além do botão manual "Sincronizar Rascunhos").
   - Em resposta HTTP `401 Unauthorized`, preservar os rascunhos em `PendenteEnvio` e sinalizar necessidade de reautenticação sem perda de dados.
   - No logout, limpar `LocalStorage` e o cache de pacientes; havendo rascunhos não sincronizados, solicitar confirmação explícita via `DialogService.Confirm` preservando-os para o próximo login.
3. **Geração de PDF no módulo `AtendimentoClinico` com `QuestPDF` (Community License):**
   - Adotar `QuestPDF` (`LicenseType.Community`) encapsulado atrás da interface `IAtendimentoClinicoPdfGenerator` (`QuestPdfAtendimentoClinicoGenerator`), mantendo o isolamento do Monólito Modular.
   - Embutir `logo.jpeg` como `EmbeddedResource` no módulo clínico para o cabeçalho do laudo e gerar os ícones PWA (`icon-192.png`, `icon-512.png`, `favicon.png`) a partir da mesma identidade visual.
   - Padronizar o nome do arquivo via `PdfArquivoHelper` no formato `atendimento-{nomeAnimalSlug}-{yyyyMMdd}.pdf` e expor o endpoint `GET /api/v1/atendimentos/{id}/pdf` herdando as mesmas regras de autorização de `ObterPorIdAsync`.
4. **Download / Compartilhamento Mobile no Frontend:**
   - Utilizar *Web Share API* (`navigator.share` com arquivo `application/pdf`) quando suportada pelo dispositivo, com fallback transparente para download via `Blob`/Object URL, acessível tanto no card de conclusão de `NovoAtendimento.razor` quanto em `AnimalHistoricoClinico.razor`.

## Consequências

### Positivas
- Build simples em .NET 10 sem necessidade de instalar `wasm-tools`/Emscripten, preservando SQLite relacional real no navegador com persistência em IndexedDB.
- Geração de PDF rápida, determinística, 100% em C# e com layout institucional consistente contendo `logo.jpeg` e assinatura/CRMV.
- Regras de privacidade e revogação instantânea aplicadas automaticamente também ao download de PDF.
- Fluxo de campo resiliente: rascunhos salvos automaticamente entre etapas, envio offline enfileirado e compartilhamento nativo do PDF no celular.

### Negativas / Trade-offs
- O pacote estático do cliente recebe ~693 KB adicionais (`sql-wasm.js` + `sql-wasm.wasm`), mitigado pelo cache permanente do Service Worker após o primeiro carregamento.
- A licença `QuestPDF Community` exige revisão para licença comercial caso a receita anual da organização ultrapasse USD 1 milhão; o uso da interface `IAtendimentoClinicoPdfGenerator` permite trocar a implementação sem impactar o domínio ou os endpoints.
