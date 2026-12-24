# Checklist de Validação de Campo Ponta a Ponta — VetApp V2 (Mobile PWA)

Este documento consolida o roteiro manual de validação em **dispositivo móvel (Android / iOS)** correspondente à **Fase 6.2** de [v2_roadmap.md](../roadmaps/v2_roadmap.md), complementando a suíte automatizada de integração [`FluxoCampoV2PontaAPontaIntegrationTests`](../../tests/VetApp.Tests.Integration/Campo/FluxoCampoV2PontaAPontaIntegrationTests.cs) nos pontos que dependem diretamente de hardware e APIs de navegador móvel (câmera, microfone, `<canvas>`, *Web Share API*, modo offline/avião e instalação PWA).

## Pré-requisitos do Ambiente

- [ ] `.env` configurado na raiz do projeto com todas as chaves obrigatórias de [`.env.example`](../../.env.example), incluindo **SQL Server 2025**, **JWT**, **MinIO** (`MINIO_*`) e, se desejar testar sincronização real, **Google Calendar OAuth** (`GOOGLE_OAUTH_*`, `GOOGLE_TOKEN_ENCRYPTION_KEY`).
- [ ] Serviços de infraestrutura ativos (`docker compose up -d` com SQL Server 2025 e MinIO saudáveis).
- [ ] `VetApp.Api` e `VetApp.Client` acessíveis via HTTPS (necessário em dispositivos móveis para *Service Worker*, *Web Speech API*, câmera e *Web Share API*).
- [ ] PWA instalado na tela inicial do aparelho ("Adicionar à tela inicial") para validação de experiência *standalone*.

---

## Roteiro das 8 Etapas em Campo

### 1. Cadastro de Novo Usuário e Período de Teste (14 Dias)
- [ ] Criar conta de **Proprietário** e conta de **Veterinário** em `/cadastro`.
- [ ] Confirmar exibição automática do banner discreto no `MainLayout` indicando **"Período de teste: restam 14 dias"**.
- [ ] Conferir em `GET /api/v1/auth/me` (ou tela de perfil) que `StatusPlano = Trial` e `DiasRestantesTrial = 14`.

### 2. Assinatura Visual (Rubrica) e Chave Pix do Veterinário
- [ ] Acessar o perfil do veterinário no smartphone.
- [ ] Desenhar a assinatura visual (rubrica) diretamente no `<canvas>` com o dedo (e opcionalmente testar upload de PNG transparente).
- [ ] Salvar e confirmar pré-visualização da rubrica armazenada no **MinIO**.
- [ ] Preencher `ChavePix`, `NomeBeneficiarioPix` e `CidadePix` e salvar.

### 3. Solicitação Rápida de Acesso via QR Code / CRMV e Aprovação
- [ ] Como **Proprietário**, cadastrar ao menos 1 animal e gerar o QR Code de convite (ou compartilhar CRMV/e-mail).
- [ ] Como **Veterinário**, abrir o leitor de câmera no Blazor WASM para escanear o QR Code ou disparar solicitação rápida de acesso.
- [ ] Como **Proprietário**, aprovar a solicitação com nível **`EdicaoTotal`**.
- [ ] Como **Veterinário**, acessar `/propriedades` (Painel Multi-Propriedades) e confirmar a propriedade e o animal listados.

### 4. Lote/Piquete, Manejo Coletivo Offline (SQLite WASM), Curva GMD e Carência
- [ ] Criar um lote/piquete em `/lotes` e vincular o animal.
- [ ] Ativar o **modo avião** (offline) no smartphone.
- [ ] Registrar uma **pesagem** e uma **vacina/vermífugo com período de carência** (ex.: Ivermectina, 28 dias carne) em modo offline, verificando o status `PendenteEnvio` na fila local SQLite WASM.
- [ ] Desativar o modo avião e confirmar a **sincronização automática e idempotente** sem duplicidade de registros.
- [ ] Abrir a ficha do animal e confirmar:
  - [ ] Gráfico de **curva GMD** (`RadzenChart`) renderizado corretamente com os pontos de pesagem.
  - [ ] Banner de alerta (`RadzenAlert`) exibindo a **carência ativa** de carne/leite e dias restantes.

### 5. Reprodução, Pedigree, Identificadores Físicos, Exame Oficial (MinIO) e QR Code da Baia
- [ ] Em `/animais/{id}/reproducao`, registrar uma **Inseminação Artificial** e validar o cálculo automático da **data prevista de parto** conforme a espécie.
- [ ] Registrar o **Parto** vinculando a cria e conferir na aba **Genealogia & Cria** a árvore genealógica (`RadzenTree`) e desempenho nascimento → desmama.
- [ ] Cadastrar um identificador físico (brinco visual ou chip RFID) e testar a busca pelo código.
- [ ] Fazer upload de um PDF/foto de exame **AIE / Mormo** (armazenado no **MinIO**) e abrir o **Resumo para GTA** confirmando aptidão para trânsito.
- [ ] Gerar a etiqueta com **QR Code individual** (`/a/{animalId}`) e escaneá-la com a câmera do celular:
  - [ ] Sem login → redireciona para `/login?returnUrl=/a/{animalId}`.
  - [ ] Com acesso → abre diretamente a ficha do animal.
  - [ ] Veterinário sem acesso → exibe opção de **Solicitação Rápida de Acesso**.

### 6. Ficha Clínica (Ditado por Voz, Vitais Automáticos, Dosagem, PDF + Pix + WhatsApp)
- [ ] Iniciar uma nova Ficha Clínica para o animal.
- [ ] Na Etapa 2 (Anamnese), tocar no botão de **microfone** (*Web Speech API*, `pt-BR`) e ditar o texto em `QueixaPrincipal` (verificar fallback gracioso caso o navegador não suporte reconhecimento de voz).
- [ ] Na Etapa 4 (Funções Vitais), informar FC, FR e Temperatura e confirmar a **classificação automática por espécie** (com possibilidade de ajuste manual).
- [ ] Abrir o modal da **Calculadora de Dosagem** (peso pré-preenchido) e validar o cálculo em `mg/kg` e regra de bula (`mL / X kg`).
- [ ] Na etapa final, preencher o **Resumo Financeiro da Visita** marcando `IncluirNoPdf = true`.
- [ ] Emitir **Receita / Laudo em PDF**, confirmar presença da **rubrica visual**, bloco **Pix (QR Code + copia e cola)** e **QR Code de verificação pública** (`/api/v1/documentos-clinicos/verificar/{codigo}`).
- [ ] Tocar em **"Compartilhar via WhatsApp"** e validar o compartilhamento via *Web Share API* (ou fallback de download + `wa.me`).

### 7. Agenda, Google Calendar e Exportação `.ics`
- [ ] Em `/agenda` (`RadzenScheduler`), criar um agendamento de retorno para o animal.
- [ ] (Opcional, se credenciais Google OAuth configuradas) Clicar em **"Conectar Google Calendar"**, concluir o consentimento OAuth 2.0 e confirmar o evento sincronizado no Google Calendar.
- [ ] Clicar em **"Exportar `.ics`"** e abrir o arquivo no aplicativo de calendário nativo do aparelho.

### 8. Expiração do Período de Teste (14 Dias)
- [ ] Simular expiração do trial (`DataFimTrialUtc < UtcNow` mantendo `StatusPlano = Trial`).
- [ ] Confirmar que a leitura básica de perfil continua acessível e que tentativas de escrita retornam `402 Payment Required` (`TRIAL_EXPIRED`), exibindo a tela amigável `/plano-expirado`.
