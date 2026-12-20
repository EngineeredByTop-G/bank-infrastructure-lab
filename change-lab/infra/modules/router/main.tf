variable "spec" { type = string }
resource "terraform_data" "node" {
  triggers_replace = var.spec
  provisioner "local-exec" {
    command     = "bash adapter.sh router up"
    environment = { SPEC = self.triggers_replace }
  }
  provisioner "local-exec" {
    when        = destroy
    command     = "bash adapter.sh router down"
    environment = { SPEC = self.triggers_replace }
  }
}
