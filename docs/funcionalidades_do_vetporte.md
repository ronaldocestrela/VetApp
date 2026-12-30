# Lista Completa de Funcionalidades — VetPorte

Este documento consolida todas as funcionalidades planejadas e sugeridas para o **VetPorte**, abrangendo a visão de **Proprietário**, a **Ficha de Atendimento Clínico de Grandes Animais (Veterinário)**, o funcionamento **Offline (PWA)** e recursos estratégicos de evolução.

---

## 1. Funções Base do Proprietário
* **Cadastro simples de perfil:** Nome, telefone e endereço da propriedade (dados reaproveitados automaticamente no cabeçalho da ficha do veterinário).
* **Cadastro individual de animais:** Registro com nome, espécie/tipo (bovino, equino, caprino, entre outros), raça, idade, tamanho (altura/porte) e peso.
* **Histórico básico do animal:** Alimentação e ambiente em que vive.
* **Cartão de vacinação e vermifugação digital:** Controle de produto, doses aplicadas, datas e próximas doses.
* **Histórico clínico completo:** Consulta de doenças prévias, atendimentos e tratamentos realizados.
* **Gestão de acesso e permissões:** Concessão e revogação de acesso para veterinários (com níveis de permissão, como somente leitura ou edição total), usando código/QR Code de acesso ou busca por e-mail/CRMV.

---

## 2. Funções Base e Ficha Clínica Digital do Veterinário
* **Acesso autorizado por permissão:** Visualização dos prontuários dos animais liberados pelos donos.
* **Cabeçalho automático:** Puxa dados do animal e do proprietário já cadastrados, registrando a data do atendimento.
* **Anamnese geral:** Queixa principal (evolução do quadro, tratamentos, resultados), histórico médico pregresso e forma de contenção utilizada para o exame — com possibilidade de ditado por voz (*Web Speech API*).
* **Avaliação geral com seletores rápidos (*chips*):**
  * **Temperamento / atitude:** Dócil, Agressivo, Inseguro.
  * **Nível de consciência:** Apático, Alerta, Excitado, Coma.
  * **Postura:** Quadrupedal, Decúbito, Anormal.
  * **Estado nutricional:** Caquético, Magro, Regular, Gordo.
* **Funções vitais:** Campos numéricos com classificação (manual ou automática) para:
  * Frequência cardíaca (Taquicardia, Normocardia, Bradicardia).
  * Frequência respiratória (Taquipneia, Normopneia, Bradipneia).
  * Temperatura (Hipertermia, Normotermia, Hipotermia).
  * Hidratação (coloração, brilho, textura, temperatura das extremidades).
  * Mucosa, globo ocular, comportamento, tempo de preenchimento capilar e pulso.
* **Anamnese especial e exame físico específico por sistemas (painéis expansíveis):**
  * Respiratório, Cardíaco/Cardiovascular, Digestório, Urinário/Gênito-urinário, Reprodutor, Locomotor e Neurológico.
  * Campos estruturados de **Inspeção, Ausculta, Palpação e Percussão**.
* **Conclusão e prescrição:** Suspeita clínica, exames complementares, prognóstico e registro de diagnósticos, medicações, dosagens e procedimentos executados.

---

## 3. Documentos, Compartilhamento e Experiência de Campo (PWA)
* **Exportação de PDF (QuestPDF):** Geração de PDF formatado da ficha clínica completa + tratamento, pronto para envio via WhatsApp ao tutor.
* **Prescrição e laudos digitais em PDF:** Emissão de receitas, laudos e atestados com assinatura digital e número do CRMV visível.
* **Modo offline com sincronização automática:** PWA em Blazor WebAssembly com LocalStorage e SQLite para registrar atendimentos, rascunhos, pesagens e vacinas sem sinal no curral e sincronizar quando a internet voltar.
* **Painel multi-propriedades:** Visão central para o veterinário transitar facilmente entre rebanhos e fazendas de diferentes clientes.
* **Solicitação rápida de acesso:** O veterinário pode solicitar acesso direto via QR Code presencial ou CPF/código do produtor.

---

## 4. Gestão Sanitária e Medicamentosa Avançada
* **Alerta de período de carência (*Withdrawal Period*):** Cálculo e aviso automático do tempo em que carne ou leite não podem ser consumidos após aplicação de antibióticos ou antiparasitários.
* **Calendário profilático regional:** Alertas de campanhas oficiais e vacinas sazonais conforme a região da propriedade (febre aftosa, raiva, brucelose).
* **Controle e rodízio de antiparasitários:** Registro do princípio ativo usado em vermifugações e controle de carrapatos para sugerir rotação e evitar resistência parasitária.
* **Calculadora de dosagem:** Ferramenta onde o peso do animal e a concentração da bula retornam o volume exato (em mL) a aplicar.

---

## 5. Reprodução, Genealogia e Rastreabilidade
* **Histórico reprodutivo:** Controle de coberturas/montas, inseminação artificial (IA), diagnóstico de gestação por ultrassom e previsão de parto.
* **Árvore genealógica (Pedigree):** Registro de pai, mãe e linhagem genética para reprodutores e animais de raça.
* **Desempenho da cria/prole:** Acompanhamento de peso ao nascimento e peso à desmama.
* **Identificadores físicos:** Vínculo do cadastro a brincos visuais, chips RFID/microchips, marcas a ferro ou tatuagens.
* **QR Code individual:** QR Code para fixação na baia ou brinco que abre a ficha médica instantaneamente ao ser escaneado.
* **Documentação sanitária oficial:** Upload de fotos/PDFs de exames obrigatórios (como mormo e AIE) e dados organizados para emissão de GTA (Guia de Trânsito Animal).

---

## 6. Operações da Propriedade e Desempenho
* **Manejo coletivo por lotes/piquetes:** Aplicação de ações em lote (vacinar, vermifugar ou pesar vários animais juntos) sem lançamento individual repetitivo.
* **Curva de Ganho de Peso Médio Diário (GMD):** Gráficos de evolução de peso com alertas em caso de perda de peso atípica.

---

## 7. Gestão Financeira e Agenda *(Evolução / Inspiradas no VetNoCampo)*
* **Custo por cabeça:** Registro de gastos com medicamentos, ração, insumos e honorários veterinários vinculados ao animal ou lote.
* **Resumo financeiro da visita no PDF:** Soma de consulta, medicações e deslocamento, incluindo dados de pagamento (como Pix) no documento enviado ao tutor.
* **Agenda de visitas com Google Calendar:** Organização de próximas visitas e retornos (animal, tutor, horário e propriedade) com sincronização opcional.
* **Modo demonstração (`/demo`) sem login:** Ambiente com dados fictícios salvo localmente para que veterinários e produtores testem o app antes de criar conta.