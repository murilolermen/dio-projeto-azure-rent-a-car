# ============================================================
#  Comandos de build e deploy do BFF (Container App)
#  NÃO coloque senhas reais aqui. Use variáveis ou Key Vault.
# ============================================================

# Login no Azure
az login

# Login no Azure Container Registry
az acr login --name acrlab007eastus

# Build / tag da imagem
docker tag bff-projeto-azure-rent-a-car-local:latest acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest

# Push da imagem
docker push acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest

# Criação do ambiente do Container App
az containerapp env create `
  --name bff-projeto-azure-rent-a-car-local `
  --resource-group DIO-LAB-FINAL-007 `
  --location eastus

# Recupere a senha do ACR de forma segura (NÃO fixe no script):
$ACR_PASSWORD = az acr credential show --name acrlab007eastus --query "passwords[0].value" -o tsv

# Criação do Container App
az containerapp create `
  --name bff-projeto-azure-rent-a-car `
  --resource-group DIO-LAB-FINAL-007 `
  --environment blog-murilo-env `
  --image acrlab007eastus.azurecr.io/bff-projeto-azure-rent-a-car-local:latest `
  --ingress external `
  --target-port 5001 `
  --registry-server acrlab007eastus.azurecr.io `
  --registry-username acrlab007eastus `
  --registry-password $ACR_PASSWORD
