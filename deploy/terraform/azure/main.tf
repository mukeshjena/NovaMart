# Run only when you have an Azure subscription: these resources cost money.
terraform {
  required_providers {
    azurerm = { source = "hashicorp/azurerm", version = "~> 4.0" }
  }
}

provider "azurerm" {
  features {}
}

variable "location" { default = "centralindia" }
variable "sql_password" { sensitive = true } # pass with TF_VAR_sql_password

resource "azurerm_resource_group" "main" {
  name     = "novamart-rg"
  location = var.location
}

resource "azurerm_container_registry" "main" {
  name                = "novamartacr" # must be globally unique
  resource_group_name = azurerm_resource_group.main.name
  location            = var.location
  sku                 = "Basic"
}

resource "azurerm_kubernetes_cluster" "main" {
  name                = "novamart-aks"
  resource_group_name = azurerm_resource_group.main.name
  location            = var.location
  dns_prefix          = "novamart"

  default_node_pool {
    name       = "default"
    node_count = 2
    vm_size    = "Standard_B2s"
  }

  identity { type = "SystemAssigned" } # MANAGED IDENTITY: no passwords to store
}

# Lets AKS pull images from the registry.
resource "azurerm_role_assignment" "pull" {
  scope                = azurerm_container_registry.main.id
  role_definition_name = "AcrPull"
  principal_id         = azurerm_kubernetes_cluster.main.kubelet_identity[0].object_id
}

resource "azurerm_mssql_server" "main" {
  name                         = "novamart-sql-server" # must be globally unique
  resource_group_name          = azurerm_resource_group.main.name
  location                     = var.location
  version                      = "12.0"
  administrator_login          = "novaadmin"
  administrator_login_password = var.sql_password
}

resource "azurerm_mssql_database" "main" {
  name      = "NovaMart"
  server_id = azurerm_mssql_server.main.id
  sku_name  = "Basic"
}
