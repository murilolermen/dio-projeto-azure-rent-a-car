const express = require('express');
const cors = require('cors');
const { DefaultAzureCredential } = require("@azure/identity");
const { SecretClient } = require("@azure/keyvault-secrets");
const { ServiceBusClient } = require("@azure/service-bus");
require('dotenv').config();

const app = express();
app.use(cors());
app.use(express.json());

app.post('/api/locacao', async (req, res) => {
  const { nome, email, modelo,ano, tempoAluguel} = req.body;

  const mensagem = {
    nome,
    email,
    modelo,
    ano,
    tempoAluguel,
    data: new Date().toISOString(),
  };

  try {
    const credential = new DefaultAzureCredential();
    const keyVaultUrl = process.env.KEY_VAULT_URL;
    const secretClient = new SecretClient(keyVaultUrl, credential);

    const serviceBusConnection = process.env.SERVICE_BUS_CONNECTION;

    const sbClient = new ServiceBusClient(serviceBusConnection);
    const sender = sbClient.createSender(process.env.SERVICE_BUS_QUEUE_NAME);

    const message = {
      body: mensagem,
      contentType: "application/json",
    };

    await sender.sendMessages(message);
    await sender.close();
    await sbClient.close();

    res.status(200).send("Locação enviada para a fila com sucesso");
  } catch (err) {
    console.error("Erro ao enviar mensagem para a fila:", err);
    res.status(500).send("Erro interno");
  }
});

const PORT = process.env.PORT || 5001;
app.listen(PORT, '0.0.0.0', () => {
  console.log(`BFF rodando na porta ${PORT}`);
});