# 🚗 Azure Rent a Car — Aplicação Cloud-Native

> **Projeto Final** do Bootcamp **Introdução à Experiência Microsoft Azure Cloud Native 2026** (DIO).
> Uma aplicação de aluguel de carros **100% Cloud-Native**, construída de ponta a ponta sobre a plataforma Azure, integrando **contêineres, mensageria assíncrona, serverless, bancos SQL e NoSQL, automação e segurança**.

<p align="center">
  <img src="https://img.shields.io/badge/Microsoft_Azure-0078D4?style=for-the-badge&logo=microsoftazure&logoColor=white" alt="Azure"/>
  <img src="https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET"/>
  <img src="https://img.shields.io/badge/Node.js-339933?style=for-the-badge&logo=nodedotjs&logoColor=white" alt="Node.js"/>
  <img src="https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white" alt="Docker"/>
  <img src="https://img.shields.io/badge/Cosmos_DB-0078D4?style=for-the-badge&logo=azurecosmosdb&logoColor=white" alt="Cosmos DB"/>
  <img src="https://img.shields.io/badge/Status-Concluído-success?style=for-the-badge" alt="Status"/>
</p>

---

## 🎯 Sobre o projeto

Este foi o **desafio final** do bootcamp e, sem dúvida, o **projeto mais complexo** da jornada. Diferente dos labs individuais, aqui foi necessário **amarrar praticamente todos os conhecimentos adquiridos ao longo do curso em uma única solução funcionando de ponta a ponta**:

- Aplicações **conteinerizadas** publicadas via **Azure Container Registry** + **Container Apps**;
- **Mensageria assíncrona e desacoplada** com **Azure Service Bus** (múltiplas filas);
- Processamento **serverless** com **Azure Functions** (.NET, gatilho de fila);
- Persistência em **dois paradigmas**: **Azure SQL** (relacional) e **Azure Cosmos DB** (NoSQL);
- **Automação de notificações** com **Azure Logic Apps** disparando e-mails;
- **Segurança e governança** com **Azure Key Vault**;
- **Observabilidade** com **Application Insights**.

O grande aprendizado foi **orquestrar todos esses serviços conversando entre si de forma assíncrona**, respeitando o padrão de arquitetura orientada a eventos (event-driven), lidando inclusive com restrições reais do ambiente (limitação de região/quota na conta de testes, tratada mais abaixo).

> 💡 **Resumo:** um pedido de locação entra por uma API, cai numa fila, é gravado no banco relacional, gera um pagamento processado por outra função serverless, é registrado no Cosmos DB e — caso não haja pagamento aprovado — dispara um e-mail de notificação automaticamente. Tudo desacoplado por filas.

---

## 🏗️ Arquitetura

O diagrama abaixo representa o fluxo completo da solução, do tráfego HTTP até o disparo do e-mail de notificação:

```mermaid
flowchart LR
    HTTP([🌐 Tráfego HTTP]) --> DNS[DNS]
    DNS --> FRONT["🖥️ Front RentACar<br/>(Container App)"]
    FRONT --> BFF["⚙️ BFF RentACar Node<br/>(Container App)"]

    ACR[("📦 acrlab007eastus<br/>Container Registry")] -. imagens .-> FRONT
    ACR -. imagens .-> BFF

    BFF -->|POST /api/locacao| Q1[["📨 fila-locacao-auto<br/>Service Bus Queue"]]
    Q1 --> FN1["⚡ RentProcess<br/>Azure Function (.NET)"]
    FN1 -->|grava locação| SQL[("🗄️ Azure SQL<br/>Tabela Locacao")]
    FN1 -->|envia pagamento| Q2[["📨 payment-queue<br/>Service Bus Queue"]]

    Q2 --> FN2["⚡ PaymentProcess<br/>Azure Function (.NET)"]
    FN2 -->|registra status| COSMOS[("🪐 Cosmos DB<br/>PaymentsStatus")]
    FN2 -->|notifica| Q3[["📨 notification-queue<br/>Service Bus Queue"]]

    Q3 --> LOGIC["🔔 EmailNotification<br/>Logic App"]
    LOGIC --> MAIL([📧 Send Email])

    subgraph GOV ["🔐 Governança & Observabilidade"]
        KV["🔑 Key Vault"]
        AI["📊 Application Insights"]
    end

    FN1 -.-> AI
    FN2 -.-> AI
    BFF -.-> KV
    FN1 -.-> KV
    FN2 -.-> KV
```

> A imagem original do desenho de arquitetura feito à mão está em [`assets/09-arquitetura-diagrama.jpeg`](assets/09-arquitetura-diagrama.jpeg).

![Diagrama de Arquitetura](assets/09-arquitetura-diagrama.jpeg)

---

## 🔄 Fluxo detalhado (passo a passo)

1. **Entrada da locação** — O cliente envia um `POST` para o **BFF (Node/Express)** hospedado em Container App, no endpoint `/api/locacao`.
2. **Publicação na fila** — O BFF valida o payload e publica a mensagem na fila **`fila-locacao-auto`** do Service Bus. A API responde imediatamente (`Locação enviada para a fila com sucesso`), sem travar esperando o processamento.
3. **Processamento da locação** — A Azure Function **`fnSBRentProcess`** (gatilho de fila) consome a mensagem, grava o registro na tabela **`Locacao`** do **Azure SQL** e, na sequência, publica uma nova mensagem na fila **`payment-queue`**.
4. **Processamento do pagamento** — A Azure Function de pagamento consome a **`payment-queue`**, processa o pagamento e registra o documento de status no **Cosmos DB** (`paymentDB-01` / `paymentcontainer01`), com `Status: "Em análise"`.
5. **Notificação** — Para os registros sem pagamento aprovado, é publicada uma mensagem na fila **`notification-queue`**.
6. **Disparo de e-mail** — O **Logic App** monitora a `notification-queue` e dispara automaticamente o **e-mail de notificação** ao cliente.

---

## 🧩 Recursos Azure provisionados

Todos os recursos ficaram no Resource Group **`DIO-LAB-FINAL-007`**:

| Recurso | Tipo | Região | Função no projeto |
|---|---|---|---|
| `acrlab007eastus` | Container Registry | East US | Armazena as imagens Docker do front e do BFF |
| `capp-murilo-dev-eastus` | Container App | East US | Aplicação front-end conteinerizada |
| `bff-projeto-azure-rent-a-car` | Container App | East US | BFF em Node.js que recebe a locação e publica na fila |
| `blog-murilo-env` | Container Apps Environment | East US | Ambiente dos Container Apps |
| `sb-murilo-dev-centralusa-lab007` | Service Bus Namespace | Central US | Mensageria (filas de locação, pagamento e notificação) |
| `fapp-murilo-lab007-dev-centralus` | Function App (Consumption) | Central US | Function de processamento da locação → SQL → payment-queue |
| `fapp-paymentProcess-dev-centralus` | Function App (Consumption) | Central US | Function de processamento de pagamento → Cosmos DB → notification-queue |
| `db-sql-murilo-dev-centralusa-lab007` | Azure SQL Database | Central US | Banco relacional com a tabela `Locacao` |
| `cosmosdb-nosql-murilo-dev-eastus2-lab007` | Azure Cosmos DB (NoSQL) | East US 2 | Registro de status de pagamento |
| `logicapp-murilo-dev-centralusa-lab007` | Logic App | Central US | Automação de disparo de e-mail |
| `akvmurilodevlab007` | Key Vault | East US | Guarda segredos / connection strings |
| `Application Insights` | Application Insights | Central US | Telemetria e monitoramento das Functions |

> ⚠️ **Nota técnica sobre regiões:** as duas Function Apps, o Service Bus e o Azure SQL foram criados em **Central US** por uma **limitação de quota/espaço da conta de testes** — a intenção original era manter tudo em **East US** junto aos demais recursos. Contornar essa restrição de região foi um dos desafios reais do projeto.

---

## 🛠️ Tecnologias & Ferramentas

- **Azure Container Registry (ACR)** — registro de imagens Docker
- **Azure Container Apps** — hospedagem do front e do BFF
- **Azure Service Bus** — filas para comunicação assíncrona
- **Azure Functions (.NET 10 / isolated worker)** — processamento serverless com *Service Bus Queue trigger*
- **Azure SQL Database** — persistência relacional
- **Azure Cosmos DB (API NoSQL)** — persistência de status de pagamento
- **Azure Logic Apps** — automação de notificações por e-mail
- **Azure Key Vault** — gestão de segredos
- **Application Insights** — observabilidade
- **Node.js + Express** (BFF) e **.NET / C#** (Functions)
- **Azure CLI, VS Code e Visual Studio** para desenvolvimento e deploy

---

## 📁 Estrutura do repositório

```
azure-rent-a-car/
├── assets/                              # Prints e diagramas do projeto
├── bff/                                 # BFF em Node.js/Express (POST /api/locacao)
│   ├── index.js                         # Recebe a locação e publica na fila do Service Bus
│   ├── package.json
│   ├── Dockerfile                       # Imagem do BFF publicada no ACR
│   └── .env.example                     # Modelo de variáveis (sem segredos)
├── functions/
│   ├── fnSBRentProcess/                 # Function: processa locação → SQL → payment-queue
│   │   ├── Function1.cs
│   │   ├── RentModel.cs
│   │   ├── Program.cs
│   │   ├── host.json
│   │   └── local.settings.example.json  # Modelo (o real está no .gitignore)
│   └── fnPayment/                       # Function: processa pagamento → Cosmos DB → notification-queue
│       ├── Function1.cs
│       ├── Model/PaymentModel.cs
│       ├── Program.cs
│       ├── host.json
│       └── local.settings.example.json
├── sql/
│   └── create_table_locacao.sql
├── scripts/
│   └── comandos.ps1                     # Comandos de build/deploy do Container App
├── .env.example
├── .gitignore
└── README.md
```

> ⚙️ **Regra de negócio do pagamento:** a `fnPayment` sorteia aleatoriamente o status entre **Aprovado**, **Reprovado** e **Em análise**. Quando **Aprovado**, grava a `DataAprovacao`, persiste no Cosmos DB e publica na `notification-queue` — o que dispara o e-mail de confirmação pelo Logic App.

---

## 🗄️ Modelos de dados

### Azure SQL — Tabela `Locacao`

```sql
CREATE TABLE Locacao (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    Nome          NVARCHAR(200) NOT NULL,
    Email         NVARCHAR(150) NOT NULL,
    Modelo        NVARCHAR(100) NOT NULL,
    Ano           INT NOT NULL,
    TempoAluguel  NVARCHAR(50) NOT NULL,
    Data          DATETIME2 NOT NULL,
    DataInsercao  DATETIME2 DEFAULT GETDATE()
);
```

### Cosmos DB — Documento de pagamento

- **Database:** `paymentDB-01`
- **Container:** `paymentcontainer01`
- **Chave de partição:** `/idPayment`

```json
{
  "id": "c26e4e9d-...",
  "idPayment": "dcbb153d-...",
  "nome": "Thalles",
  "email": "thalles.silva@email.com",
  "modelo": "Nivus",
  "ano": 2024,
  "tempoAluguel": "7 dias",
  "data": "2026-07-08T02:44:40.641Z",
  "Status": "Em análise",
  "DataAprovacao": null
}
```

---

## 📦 Build & Deploy do BFF

O BFF é empacotado em uma imagem Docker (`bff/Dockerfile`), publicada no **Azure Container Registry** e implantada como **Container App**. Os comandos completos estão em [`scripts/comandos.ps1`](scripts/comandos.ps1) — em resumo:

```powershell
az login
az acr login --name acrlab007eastus
docker tag  bff-projeto-azure-rent-a-car-local:latest acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest
docker push acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest
az containerapp create --name bff-projeto-azure-rent-a-car --resource-group DIO-LAB-FINAL-007 `
  --environment blog-murilo-env --ingress external --target-port 5001 `
  --image acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest
```

> 🔐 A senha do ACR **não** deve ser fixada no script — recupere-a em runtime com `az acr credential show`. As Azure Functions são publicadas via *Zip Deploy* pelo Visual Studio.

---

## 🚀 Como executar / testar

### 1. Enviar uma locação (via BFF)

```http
POST https://bff-projeto-azure-rent-a-car.orangeground.eastus.azurecontainerapps.io/api/locacao
Content-Type: application/json

{
  "nome": "Gustavo Lima",
  "email": "gustavo.lima@exemplo.com",
  "modelo": "Audi Q7",
  "ano": 2025,
  "tempoAluguel": "10 dias"
}
```

**Resposta esperada:** `200 OK` → `Locação enviada para a fila com sucesso`

![Teste do POST /api/locacao](assets/13-teste-post-api-locacao-final.png)

### 2. Verificar o processamento

- Consulte a tabela `Locacao` no Azure SQL: `SELECT * FROM Locacao;`
- Verifique o documento gerado no Cosmos DB (`paymentcontainer01`)
- Acompanhe as mensagens nas filas do Service Bus
- Confira o e-mail disparado pelo Logic App

### 3. Resultado final 🎉

Quando o pagamento é **aprovado**, o cliente recebe automaticamente o e-mail de confirmação da reserva, disparado pelo Logic App a partir da `notification-queue`:

![E-mail de aprovação de reserva](assets/14-email-aprovacao-reserva.png)

---

## 📷 Galeria — passo a passo em imagens

| # | Etapa | Print |
|---|---|---|
| 01 | Criação da Function App no portal | [`10-criacao-function-app-portal.jpeg`](assets/10-criacao-function-app-portal.jpeg) |
| 02 | Desenho da arquitetura da solução | [`09-arquitetura-diagrama.jpeg`](assets/09-arquitetura-diagrama.jpeg) |
| 03 | Solução `fnSBRentProcess` no Visual Studio | [`05-visual-studio-solucao-fnsbrentprocess.jpeg`](assets/05-visual-studio-solucao-fnsbrentprocess.jpeg) |
| 04 | Function com *Service Bus Queue trigger* | [`04-azure-functions-servicebus-trigger.jpeg`](assets/04-azure-functions-servicebus-trigger.jpeg) |
| 05 | Teste do `POST /api/locacao` (200 OK) | [`07-teste-post-api-locacao.jpeg`](assets/07-teste-post-api-locacao.jpeg) |
| 06 | Registro gravado na tabela SQL `Locacao` | [`08-sql-locacao-primeiro-registro.jpeg`](assets/08-sql-locacao-primeiro-registro.jpeg) |
| 07 | Múltiplos registros de locação no SQL | [`06-sql-locacao-resultado.jpeg`](assets/06-sql-locacao-resultado.jpeg) |
| 08 | Criação do container no Cosmos DB | [`03-cosmosdb-novo-container.jpeg`](assets/03-cosmosdb-novo-container.jpeg) |
| 09 | Documento de pagamento no Cosmos DB | [`02-cosmosdb-data-explorer-pagamento.jpeg`](assets/02-cosmosdb-data-explorer-pagamento.jpeg) |
| 10 | Filas no Service Bus | [`11-service-bus-filas.jpeg`](assets/11-service-bus-filas.jpeg) |
| 11 | Logic App de notificação por e-mail | [`01-logic-app-notificacao.jpeg`](assets/01-logic-app-notificacao.jpeg) |
| 12 | Todos os recursos no Resource Group | [`12-resource-group-recursos.jpeg`](assets/12-resource-group-recursos.jpeg) |
| 13 | Teste final do `POST /api/locacao` | [`13-teste-post-api-locacao-final.png`](assets/13-teste-post-api-locacao-final.png) |
| 14 | E-mail de aprovação de reserva recebido | [`14-email-aprovacao-reserva.png`](assets/14-email-aprovacao-reserva.png) |

---

## 🎓 Sobre o bootcamp

Este projeto consolidou os módulos do bootcamp **Introdução à Experiência Microsoft Azure Cloud Native 2026**:

- **Fundamentos da Plataforma Azure** — introdução e plataforma de aplicações
- **Contêineres e Orquestração** — AKS (Kubernetes) e App Service
- **Aplicações Web com Azure** — Container Apps
- **Gerenciamento e Segurança de APIs** — API Management
- **Computação Serverless e Automação** — Azure Functions
- **IA no Desenvolvimento** — GitHub Copilot + VS Code
- **Projeto Final** — Construção de uma Aplicação de Aluguel de Carros totalmente Cloud-Native

---

## ✅ Aprendizados

- Modelar e implementar uma **arquitetura orientada a eventos** desacoplada por filas.
- Integrar **serviços gerenciados** heterogêneos (SQL + NoSQL + mensageria + serverless + automação).
- Publicar aplicações **conteinerizadas** via ACR + Container Apps.
- Lidar com **restrições reais de ambiente** (quota/região) sem quebrar a solução.
- Aplicar **segurança** (Key Vault) e **observabilidade** (Application Insights) desde o início.

---

<p align="center">
  Desenvolvido como projeto final do Bootcamp <strong>DIO — Microsoft Azure Cloud Native 2026</strong> 🚀
</p>
