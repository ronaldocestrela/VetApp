# Especificação de Telas e Comportamentos — VetApp (PWA)

Este documento descreve todas as telas do **VetApp**, o que cada tela contém (seções, campos, ações e estados visuais) e como ela deve se comportar. Foi estruturado para servir tanto como **documentação viva de interface** quanto como **guia completo para prototipação no Google Stitch**.

---

## 1. Diretrizes Gerais de Design e UX

* **Produto:** VetApp — Aplicação Web Progressiva (**PWA**) para gestão sanitária e clínica de **animais de grande porte** (Bovinos, Equinos, Caprinos e Outros).
* **Prioridade Mobile-First:** O veterinário utiliza o aplicativo em campo (fazendas, currais, haras), frequentemente com uma mão só e sob luz solar forte. Alvos de toque devem ser generosos, com contraste alto e formulários otimizados para celular, adaptando-se em grid responsivo no desktop/tablet.
* **Perfis de Usuário:**
  * **Proprietário:** Gerencia seus animais, cartão de vacinação/vermifugação, histórico clínico e permissões de acesso de veterinários.
  * **Veterinário:** Acessa apenas animais autorizados (ou pré-cadastrados por ele), preenche fichas de atendimento clínico em campo (inclusive **offline**) e exporta laudos em PDF.
* **Comportamento Offline (PWA):** O app detecta automaticamente perda/retorno de conexão (`Online` / `Offline`), salva rascunhos de fichas clínicas e cadastros de animais em **SQLite WASM** local e sincroniza automaticamente quando a internet retorna.
* **Feedback Padrão:** Notificações toast para sucesso, aviso e erro; estados de carregamento (*spinner* / botão `IsBusy`); estados vazios informativos (*empty states*); e diálogos de confirmação antes de ações destrutivas (exclusão, inativação, revogação ou saída com rascunhos pendentes).

---

## 2. Mapa de Navegação

```mermaid
flowchart LR
    Home["/ Início"] --> Login["/login"]
    Home --> Cadastro["/cadastro"]
    Login -->|"Role: Proprietário"| MeusAnimais["/meus-animais"]
    Login -->|"Role: Veterinário"| Pacientes["/pacientes"]
    Cadastro -->|"Proprietário"| MeusAnimais
    Cadastro -->|"Veterinário"| Pacientes

    MeusAnimais --> AnimalForm["/animais/novo ou /animais/{id}/editar"]
    MeusAnimais --> Vacinacao["/animais/{id}/vacinacao"]
    MeusAnimais --> Acessos["/animais/{id}/acessos"]
    MeusAnimais --> Historico["/animais/{id}/historico"]

    Pacientes --> VetAnimalForm["/pacientes/novo-animal ou /pacientes/{id}/editar-animal"]
    Pacientes --> NovoAtendimento["/pacientes/{id}/novo-atendimento"]
    Pacientes --> Historico
    Pacientes --> Vacinacao
    Historico -->|"Veterinário"| NovoAtendimento
```

---

## 3. Shell Global (Layout e Navegação)

Presente em todas as telas da aplicação (`MainLayout` + `NavMenu`).

### O que tem
* **Barra Lateral / Drawer Responsivo:**
  * Marca **VetApp** e botão hambúrguer no mobile.
  * Links condicionais por autenticação/perfil:
    * Sempre visível: `Início` (`/`).
    * Não autenticado: `Entrar` (`/login`), `Cadastro` (`/cadastro`).
    * Proprietário: `Meus Animais` (`/meus-animais`).
    * Veterinário: `Pacientes` (`/pacientes`).
* **Barra Superior (Header):**
  * **Badge de Conectividade:** `Online` (verde) ou `Offline` (amarelo/alerta).
  * **Botão Condicional de Sincronização (Veterinário):** `Sincronizar Rascunhos (N)` — exibido apenas quando houver fichas pendentes de envio na fila local.
  * **Área do Usuário:**
    * Autenticado: Nome do usuário + botão `Sair`.
    * Não autenticado: Links `Entrar` e `Criar conta`.

### Como se comporta
* **Troca de Conectividade:**
  * Ao ficar offline, exibe toast de aviso informando que rascunhos serão salvos localmente.
  * Ao voltar online, exibe toast informativo e dispara sincronização automática caso existam itens pendentes.
* **Sincronização Manual:** Desabilitada se offline ou se já houver sincronização em andamento. Exibe resumo de quantas fichas foram enviadas, eventuais falhas ou aviso de sessão expirada (preservando rascunhos locais).
* **Logout (`Sair`):**
  * Para veterinários com rascunhos ou fichas offline não sincronizadas, abre **modal de confirmação** avisando que os rascunhos serão preservados no dispositivo para o próximo login, mas o cache de pacientes será limpo.
  * Limpa preferências/token e redireciona para `/login`.

---

## 4. Telas Públicas e Autenticação

### Tela 1 — Início (`/`)
* **Acesso:** Público.
* **Objetivo:** Apresentar o VetApp PWA e servir como ponto de entrada para login ou criação de conta.
* **O que tem:**
  * Título **VetApp PWA** e subtítulo *"Gestão sanitária e clínica para animais de grande porte."*
  * Ações rápidas de entrada/boas-vindas (e acesso pelo menu/header para `Entrar` ou `Criar conta`).
* **Como se comporta:**
  * Exibe a apresentação do aplicativo; usuários autenticados podem navegar diretamente para seu painel (`Meus Animais` ou `Pacientes`).

---

### Tela 2 — Login (`/login`)
* **Acesso:** Público.
* **Objetivo:** Autenticar Proprietários e Veterinários via e-mail e senha (JWT).
* **O que tem:**
  * Card centralizado (largura máxima ~440px).
  * Título `Acessar VetApp` e subtítulo explicativo.
  * Campo **E-mail** (obrigatório, validação de formato).
  * Campo **Senha** (obrigatório, input mascarado).
  * Botão primário largura total: `Entrar` (estado ocupado: `Autenticando...`).
  * Rodapé com link `Ainda não tem conta? Cadastre-se aqui` (`/cadastro`).
* **Como se comporta:**
  * Valida campos inline antes de enviar.
  * Em erro (credenciais inválidas/API indisponível), exibe toast de erro sem limpar o e-mail.
  * Em sucesso, exibe toast de boas-vindas com o nome do usuário e redireciona automaticamente por perfil:
    * `Proprietario` → `/meus-animais`
    * `Veterinario` → `/pacientes`

---

### Tela 3 — Cadastro de Conta (`/cadastro`)
* **Acesso:** Público.
* **Objetivo:** Permitir criação de conta diferenciando Proprietário e Veterinário, com reivindicação automática de pré-cadastros feitos por veterinários.
* **O que tem:**
  * Card centralizado (largura máxima ~560px).
  * Título `Criar conta no VetApp`.
  * **Seletor de Perfil (Segmented Control):** `Sou Proprietário` | `Sou Veterinário`.
  * **Campos Comuns (Obrigatórios):**
    * `Nome completo` (máx. 150)
    * `E-mail` (máx. 256, formato válido)
    * `Telefone` (máx. 20)
    * `Senha` (mín. 8 caracteres, contendo maiúscula, minúscula e número)
  * **Campos Condicionais — Se Proprietário (`Dados da Propriedade — opcional`):**
    * `Nome da propriedade` (máx. 150)
    * `Endereço da propriedade` (máx. 300)
    * `Cidade` (máx. 100) e `Estado (UF)` (2 letras)
  * **Campos Condicionais — Se Veterinário (`Registro Profissional — obrigatório`):**
    * `Número do CRMV` (máx. 30)
    * `UF do CRMV` (2 letras)
  * Botão primário largura total: `Finalizar Cadastro` (`Cadastrando...`).
  * Rodapé com link `Já possui conta? Entrar` (`/login`).
* **Como se comporta:**
  * Alternar o seletor de perfil troca dinamicamente a seção inferior do formulário.
  * Em erro (ex.: e-mail ou CRMV já cadastrado), exibe toast com o motivo.
  * **Reivindicação de Pré-cadastro (ADR-0010):** Se um proprietário se cadastrar com o mesmo e-mail ou telefone de um pré-cadastro feito anteriormente por um veterinário, sua conta é ativada automaticamente herdando todos os animais e histórico clínico, exibindo toast de sucesso específico informando o vínculo automático.
  * Após sucesso, autentica automaticamente e redireciona para `/meus-animais` ou `/pacientes`.

---

### Tela 4 — Página Não Encontrada (`/not-found`)
* **Acesso:** Público / Autenticado.
* **O que tem:** Mensagem clara de página não encontrada e botão/link para retornar ao início.
* **Como se comporta:** Exibida quando o usuário acessa uma rota inexistente.

---

## 5. Fluxo do Proprietário

### Tela 5 — Meus Animais (`/meus-animais`)
* **Acesso:** Exclusivo `Proprietario`.
* **Objetivo:** Dashboard principal do proprietário para listar, filtrar e gerenciar seu rebanho/animais.
* **O que tem:**
  * **Cabeçalho:** Título `Meus Animais` + botão primário `Novo Animal`.
  * **Card de Filtros:**
    * Filtro rápido por espécie (Segmented Control): `Todos`, `Bovinos`, `Equinos`, `Caprinos`, `Outros`.
    * Barra de busca por nome (`Buscar animal pelo nome...`) + botão `Buscar`.
  * **Grid Responsivo de Cards (1 coluna mobile, 2 tablet, 3 desktop):**
    * Cada card exibe: `Nome` do animal, badge da `Espécie`, `Raça` (se preenchida), `Idade` formatada (anos/meses) e `Peso (kg)`.
    * **Ações no Card:** `Histórico`, `Vacinas`, `Acessos`, ícone `Editar` e ícone `Excluir` (inativar).
* **Como se comporta:**
  * Ao selecionar uma espécie ou clicar em `Buscar`, recarrega a lista filtrada exibindo spinner de carregamento.
  * **Estado Vazio:** Alerta informativo orientando a clicar em `Novo Animal`.
  * **Exclusão (Soft Delete):** Ao clicar em `Excluir`, abre modal de confirmação; confirmado, inativa o animal, exibe toast de sucesso e atualiza a lista.

---

### Tela 6 — Cadastro e Edição de Animal (`/animais/novo` e `/animais/{id}/editar`)
* **Acesso:** Exclusivo `Proprietario`.
* **Objetivo:** Cadastrar um novo animal ou editar os dados cadastrais de um animal existente.
* **O que tem:**
  * Botão `Voltar` (`/meus-animais`) + título dinâmico (`Cadastrar Novo Animal` ou `Editar Animal`).
  * **Formulário (largura máxima ~720px):**
    * `Nome do Animal *` (obrigatório, máx. 100)
    * `Espécie *` (select: Bovino, Equino, Caprino, Outro)
    * `Raça` (opcional, máx. 80)
    * `Idade (meses)` (numérico, ≥ 0)
    * `Tamanho / Altura (cm)` (decimal, > 0)
    * `Peso (kg)` (decimal, > 0)
    * `Alimentação` (textarea 2 linhas, máx. 300)
    * `Ambiente onde vive` (textarea 2 linhas, máx. 300)
  * Rodapé com botões `Cancelar` e `Cadastrar Animal` / `Salvar Alterações`.
* **Como se comporta:**
  * No modo edição, carrega os dados atuais do animal exibindo spinner antes de mostrar o formulário.
  * Valida campos obrigatórios e limites numéricos inline.
  * Ao salvar com sucesso, exibe toast de confirmação e redireciona para `/meus-animais`.

---

### Tela 7 — Controle de Acessos de Veterinários (`/animais/{animalId}/acessos`)
* **Acesso:** Exclusivo `Proprietario`.
* **Objetivo:** Permitir que o proprietário conceda acesso temporário por código a um veterinário e revogue permissões a qualquer momento.
* **O que tem:**
  * Botão `Voltar` (`/meus-animais`) + título `Acessos de Veterinários — {Nome do Animal}`.
  * **Card "Compartilhar com Veterinário":**
    * Texto explicativo sobre o código temporário de uso único (válido por 24 horas).
    * Botão primário `Gerar Código de Acesso`.
    * **Banner de Código Gerado (condicional):** Exibido em destaque após gerar código, contendo validade (`dd/MM/yyyy HH:mm`), código de 8 caracteres em fonte monoespaçada ampliada (ex.: `AB34CD56`) e botão `Copiar`.
  * **Tabela/Lista Responsiva de Veterinários Autorizados:**
    * Colunas: `Veterinário`, `CRMV/UF`, `E-mail`, `Concedido em`, `Status` (badge verde `Ativo` ou cinza `Revogado`), `Revogado em` e coluna `Ações` com botão destrutivo `Revogar Acesso` (somente para acessos ativos).
* **Como se comporta:**
  * Clicar em `Gerar Código de Acesso` cria o convite na API e exibe imediatamente o banner com o código.
  * Clicar em `Copiar` copia o código para a área de transferência e mostra toast de confirmação.
  * Clicar em `Revogar Acesso` abre modal de confirmação; após confirmar, bloqueia imediatamente o veterinário e atualiza o status da linha para `Revogado` com data/hora.
  * **Estado Vazio:** Mensagem indicando que nenhum veterinário foi autorizado ainda.

---

## 6. Fluxo do Veterinário

### Tela 8 — Pacientes Autorizados (`/pacientes`)
* **Acesso:** Exclusivo `Veterinario`.
* **Objetivo:** Central operacional do veterinário — consultar pacientes autorizados, vincular novos animais por código, cadastrar animais com pré-cadastro de proprietário e gerenciar a fila offline.
* **O que tem:**
  * **Cabeçalho:** Título `Pacientes Autorizados`, botão primário `Cadastrar Animal` (`/pacientes/novo-animal`) e botão condicional `Sincronizar Fila Offline` (amarelo, se houver animais ou fichas pendentes).
  * **Banner de Modo Offline (condicional):** Aviso informando que a lista vem do cache local (SQLite) e que novas fichas podem ser preenchidas normalmente.
  * **Card de Perfil do Veterinário:** Badge `Médico Veterinário`, nome completo, e-mail, telefone e `CRMV/UF`.
  * **Seção Condicional — Cadastros de Animais Offline (`N`):**
    * Cards individuais de animais cadastrados sem internet, mostrando nome, espécie, proprietário, badge de status (`Pendente de Envio` ou `Conflito`), mensagem de erro (se conflito) e botões `Novo Atendimento`, `Editar` / `Corrigir Conflito` e `Excluir`.
  * **Seção Condicional — Rascunhos e Fila Offline (`N`):**
    * Cards individuais de fichas clínicas em rascunho ou aguardando envio, mostrando animal, espécie, badge de status (`Rascunho` / `Pendente de Envio`), última atualização, trecho da queixa principal, eventual erro de sincronização e botões `Continuar / Editar`, `Excluir` e `Sincronizar Agora`.
  * **Card "Vincular Animal por Código de Acesso":**
    * Campo de texto maiúsculo/monoespaçado (máx. 8 caracteres, placeholder `Ex.: AB34CD56`) + botão `Vincular Animal`.
  * **Grid Responsivo de Cards de Pacientes Autorizados:**
    * Cada card exibe: `Nome do Animal`, badge da `Espécie`, `Raça`, `Proprietário` (com badge amarelo `Cadastro pendente` quando o proprietário ainda não ativou conta própria) e data da autorização.
    * **Ações no Card:** `Novo Atendimento`, `Histórico`, `Vacinas`, e — apenas quando o veterinário cadastrou o animal e o proprietário ainda está pendente — `Editar` e `Inativar`.
* **Como se comporta:**
  * **Online:** Busca dados atualizados da API e atualiza o cache local no SQLite.
  * **Offline:** Carrega automaticamente os pacientes do SQLite local; desabilita ações que exigem servidor em tempo real (`Vincular Animal`, `Histórico`, `Vacinas`, `Editar/Inativar` remoto), mantendo `Cadastrar Animal` e `Novo Atendimento` 100% funcionais.
  * **Vincular Código:** Ao resgatar um código válido, exibe toast de sucesso e recarrega a lista de pacientes.
  * **Sincronizar Fila:** Envia primeiro animais offline pendentes (remapeando IDs locais para IDs remotos nos rascunhos vinculados) e depois envia as fichas clínicas pendentes. Em caso de conflito (`409` — telefone/e-mail já pertence a um proprietário ativo), marca o item como `Conflito` sem perder nenhuma ficha clínica.

---

### Tela 9 — Cadastro e Edição de Animal pelo Veterinário (`/pacientes/novo-animal` e `/pacientes/{id}/editar-animal`)
* **Acesso:** Exclusivo `Veterinario`.
* **Objetivo:** Permitir ao veterinário cadastrar um animal em campo vinculando-o a um proprietário pré-cadastrado (pendente), online ou offline, ou corrigir conflitos de sincronização.
* **O que tem:**
  * Botão `Voltar` (`/pacientes`) + título dinâmico (`Cadastrar Animal`, `Editar Animal` ou `Corrigir Cadastro Offline`).
  * **Banners Condicionais:**
    * Aviso amarelo de **Modo Offline** (explicando que será salvo no SQLite para atendimento imediato).
    * Alerta vermelho de **Conflito na Sincronização** (quando aberto via `?localAnimalId=...` em estado de conflito, explicando o motivo e orientando a corrigir telefone/e-mail).
  * **Seção 1 — Proprietário do Animal (Pré-cadastro)** *(ocultada na edição remota de animal já criado)*:
    * Texto explicativo sobre a reivindicação automática futura pelo proprietário.
    * Radio buttons (se já existirem pré-cadastros): `Novo proprietário` | `Reutilizar pré-cadastro existente`.
    * Se **Reutilizar:** Dropdown listando proprietários pendentes (`Nome — Telefone (Fazenda)`).
    * Se **Novo:** `Nome Completo *`, `Telefone / WhatsApp *`, `E-mail (opcional)`, `Nome da Fazenda / Propriedade`, `Cidade`, `UF`, `Endereço / Localização`.
  * **Seção 2 — Dados do Animal:**
    * Mesmos campos da Tela 6 (`Nome *`, `Espécie *`, `Raça`, `Idade (meses)`, `Tamanho (cm)`, `Peso (kg)`, `Alimentação`, `Ambiente onde vive`).
  * Rodapé com botões `Cancelar` e botão de ação (`Cadastrar Animal`, `Salvar Offline` ou `Salvar Alterações`).
* **Como se comporta:**
  * **Online:** Cria/reutiliza o proprietário pendente, cadastra o animal e concede acesso clínico automático ao veterinário. Se telefone/e-mail pertencer a um proprietário já ativo (`409`), exibe erro orientando a pedir o código de acesso.
  * **Offline:** Salva o animal na tabela local `animais_pendentes` com `LocalAnimalId` temporário e já o disponibiliza no cache para iniciar atendimento clínico imediatamente.
  * **Correção de Conflito:** Ao salvar novamente os dados corrigidos, recoloca o item como `Pendente de Envio` (e tenta sincronizar se online), preservando todas as fichas clínicas vinculadas.

---

### Tela 10 — Ficha de Atendimento Clínico (Wizard 6 Etapas) (`/pacientes/{animalId}/novo-atendimento`)
* **Acesso:** Exclusivo `Veterinario` (com acesso ativo ao animal ou paciente salvo em cache/offline).
* **Objetivo:** Digitalizar integralmente a Ficha de Atendimento Clínico de Grandes Animais em um fluxo guiado rápido para uso em campo.
* **O que tem:**
  * **Cabeçalho:** Título `Ficha de Atendimento Clínico`, botão `Salvar Rascunho` e botão `Voltar aos Pacientes`.
  * **Banner Condicional (Offline):** Alerta informando que, ao finalizar sem internet, a ficha entrará na fila local como `Pendente de Envio`.
  * **Componente Stepper / Wizard (6 Etapas) com botões `Anterior` e `Próximo`:**
    1. **Etapa 1 — Identificação (somente leitura):** Card com `Animal` (nome + espécie), `Proprietário`, `Raça`, `Peso (kg)` e `Data e Hora do Atendimento`.
    2. **Etapa 2 — Anamnese Geral:**
       * `Queixa Principal *` (obrigatório, textarea 3 linhas, máx. 1000)
       * `Histórico Médico Pregresso` (textarea 3 linhas, máx. 2000)
       * `Forma de Contenção` (textarea 2 linhas, máx. 300)
    3. **Etapa 3 — Avaliação Geral (Seletores de Toque Rápido / `SelectBar`, todos opcionais e limpáveis):**
       * `Temperamento`: `Dócil`, `Agressivo`, `Inseguro`
       * `Nível de Consciência`: `Apático`, `Alerta`, `Excitado`, `Coma`
       * `Postura`: `Quadrupedal`, `Decúbito`, `Anormal`
       * `Estado Nutricional`: `Caquético`, `Magro`, `Regular`, `Gordo`
    4. **Etapa 4 — Funções Vitais:**
       * `Freq. Cardíaca (bpm)` (numérico 1–300) + classificação rápida (`Bradi`, `Normo`, `Taqui`)
       * `Freq. Respiratória (mpm)` (numérico 1–200) + classificação rápida (`Bradi`, `Normo`, `Taqui`)
       * `Temperatura (°C)` (decimal 25–46, passo 0.1) + classificação rápida (`Hipo`, `Normo`, `Hiper`)
       * Campos de texto: `Hidratação`, `Mucosa`, `Globo Ocular`, `Comportamento`, `Tempo de Preenchimento Capilar (TPC)` e `Pulso`.
    5. **Etapa 5 — Exame Físico por Sistemas:**
       * Acordeão múltiplo com 6 sistemas corporais: `Respiratório`, `Cardíaco`, `Digestório`, `Gênito-urinário`, `Locomotor` e `Neurológico`.
       * Cada item expandido possui 4 textareas: `Inspeção`, `Ausculta`, `Palpação` e `Percussão` (máx. 1000 cada).
    6. **Etapa 6 — Conclusão e Prescrição:**
       * `Suspeita Clínica` (textarea 3 linhas, máx. 2000)
       * `Exames Complementares` (textarea 2 linhas, máx. 2000)
       * `Prognóstico` (textarea 2 linhas, máx. 1000)
       * `Prescrição e Tratamentos` (textarea 4 linhas, máx. 3000)
       * Botões finais: `Salvar Rascunho` e botão verde dinâmico (`Finalizar Atendimento` se online | `Salvar na Fila Offline` se offline).
  * **Estado Pós-Conclusão (Tela de Sucesso):**
    * Card com borda verde e ícone de check: `Atendimento Clínico Concluído!`, resumo do animal, data/hora, queixa principal e suspeita clínica.
    * Ações: `Baixar / Compartilhar PDF`, `Ver Histórico do Animal` e `Voltar aos Pacientes`.
* **Como se comporta:**
  * **Auto-save / Rascunhos:** Permite retomar um rascunho via `?rascunhoId={guid}` e salvar rascunho manualmente ou ao navegar entre etapas no SQLite local.
  * **Validação:** Exige `Queixa Principal` preenchida antes de finalizar. Sistemas corporais deixados totalmente em branco são ignorados no envio.
  * **Finalização Online:** Envia para a API, remove o rascunho local e transita para o **Estado Pós-Conclusão** com download imediato do PDF.
  * **Finalização Offline (ou falha de rede):** Salva no SQLite como `PendenteEnvio`, exibe toast confirmando o salvamento na fila e redireciona para `/pacientes`.
  * **Erro de Permissão:** Se o acesso do veterinário tiver sido revogado e não houver cache, exibe alerta de erro impedindo o preenchimento.

---

## 7. Telas Compartilhadas (Proprietário e Veterinário Autorizado)

### Tela 11 — Cartão de Vacinação e Vermifugação (`/animais/{animalId}/vacinacao`)
* **Acesso:** `Proprietario` (dono do animal) ou `Veterinario` (com acesso ativo).
* **Objetivo:** Registrar, editar, excluir e acompanhar o status das vacinas e vermífugos de um animal.
* **O que tem:**
  * Botão `Voltar` (retorna para `/meus-animais` ou `/pacientes` conforme o perfil) + título `Vacinação e Vermifugação — {Nome do Animal}`.
  * **Card de Formulário Inline (`Nova Aplicação Sanitária` / `Editar Aplicação Sanitária`):**
    * Seletor de tipo: `Vacina` | `Vermífugo`.
    * `Nome do Produto *` (obrigatório, máx. 150).
    * `Data de Aplicação *` (DatePicker `dd/MM/yyyy`, obrigatório).
    * `Próxima Dose` (DatePicker `dd/MM/yyyy`, opcional).
    * `Observações` (textarea 2 linhas, máx. 500).
    * Botões: `Cancelar Edição` (quando editando) e `Registrar Aplicação` / `Atualizar Registro`.
  * **Tabela / Lista Responsiva (ordenada por Data de Aplicação decrescente):**
    * Colunas: `Tipo` (badge `Vacina` ou `Vermífugo`), `Produto`, `Aplicação`, `Próxima Dose`, `Status` (badges coloridos: `Em dia`, `Próxima do vencimento`, `Atrasada` / `Sem reforço`), `Observações` e `Ações` (`Editar` e `Excluir`).
* **Como se comporta:**
  * Valida que `Próxima Dose` (quando informada) deve ser maior ou igual à `Data de Aplicação`.
  * Clicar em `Editar` em uma linha preenche o formulário superior em modo de edição.
  * Clicar em `Excluir` abre modal de confirmação e remove o registro após aceite.
  * **Estado Vazio:** Exibe mensagem na tabela indicando ausência de registros sanitários.

---

### Tela 12 — Histórico Clínico e Detalhes da Ficha (`/animais/{animalId}/historico`)
* **Acesso:** `Proprietario` (dono do animal) ou `Veterinario` (com acesso ativo).
* **Objetivo:** Permitir consulta cronológica de todos os atendimentos clínicos do animal, visualização completa de cada ficha e exportação em PDF.
* **O que tem:**
  * **Cabeçalho:** Título `Histórico Clínico`, subtítulo com `Nome`, `Espécie` e `Raça` do animal; botões: `Novo Atendimento` (apenas para `Veterinario`) e botão `Voltar` (`Meus Animais` ou `Pacientes`).
  * **Lista Cronológica de Cards de Atendimentos (mais recente primeiro):**
    * Cada card exibe: `Data/Hora`, `Nome do Veterinário` + `CRMV/UF`, badge com `N sistema(s)` avaliados, `Queixa Principal`, `Suspeita Clínica` (se preenchida) e botões `Ver Ficha Completa` e `Baixar / Compartilhar PDF`.
  * **Painel / Card Expandido de Detalhes da Ficha Clínica (quando selecionado):**
    * Cabeçalho com data/hora, botão `Baixar / Compartilhar PDF` e botão `Fechar (X)`.
    * Metadados: Veterinário (CRMV/UF) e Proprietário.
    * Blocos organizados (exibindo apenas campos preenchidos):
      * `Anamnese` (Queixa principal, histórico pregresso, contenção)
      * `Avaliação Geral & Funções Vitais` (Temperamento, consciência, postura, nutrição, FC + classificação, FR + classificação, Temperatura + classificação, hidratação, mucosa, TPC, pulso)
      * `Exame Físico por Sistemas` (subcards por sistema avaliado com inspeção, ausculta, palpação e percussão)
      * `Conclusão & Prescrição` (Suspeita clínica, exames complementares, prognóstico, prescrição/tratamentos)
* **Como se comporta:**
  * **Estado Vazio:** Alerta informativo indicando que ainda não há atendimentos registrados.
  * Clicar em `Ver Ficha Completa` busca os detalhes completos na API (com indicador `IsBusy` no botão) e exibe o painel detalhado.
  * Clicar em `Baixar / Compartilhar PDF` baixa o arquivo gerado pelo servidor (`atendimento-{nomeAnimal}-{yyyyMMdd}.pdf`) usando compartilhamento nativo/download do navegador.
