# TERRAFORM = infrastructure as code. Practise the workflow with Docker: no cloud account needed.
#   terraform init   ->  terraform plan  ->  terraform apply  ->  terraform destroy
terraform {
  required_providers {
    docker = { source = "kreuzwerker/docker", version = "~> 3.0" }
  }
}

provider "docker" {
  host = "npipe:////./pipe/docker_engine" # Docker Desktop on Windows
}

variable "port" { default = 6380 }

resource "docker_image" "redis" {
  name = "redis:8-alpine"
}

resource "docker_container" "redis" {
  name  = "tf-redis"
  image = docker_image.redis.image_id
  ports {
    internal = 6379
    external = var.port
  }
}

output "address" { value = "localhost:${var.port}" }
