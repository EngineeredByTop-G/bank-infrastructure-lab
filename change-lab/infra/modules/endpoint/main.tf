variable "spec" { type = string }
resource "terraform_data" "node" {
  triggers_replace = var.spec
  provisioner "local-exec" {
    command     = "bash adapter.sh endpoint up"
    environment = { SPEC = self.triggers_replace }
  }
  provisioner "local-exec" {
    when        = destroy
    command     = "bash adapter.sh endpoint down"
    environment = { SPEC = self.triggers_replace }
  }
}
