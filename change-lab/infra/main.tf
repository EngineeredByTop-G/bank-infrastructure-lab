terraform {
  required_version = "= 1.12.2"
}
variable "octet" {
  type    = number
  default = 80
  validation {
    condition     = var.octet >= 1 && var.octet <= 254 && floor(var.octet) == var.octet
    error_message = "Use one integral private network octet from 1 to 254."
  }
}
locals {
  p   = "10.${var.octet}"
  lab = "bp${var.octet}"
  segments = {
    west = "c r1 0.10/24 0.1/24"
    a12  = "r1 r2 10.1/30 10.2/30"
    a24  = "r2 r4 10.5/30 10.6/30"
    b13  = "r1 r3 10.9/30 10.10/30"
    b34  = "r3 r4 10.13/30 10.14/30"
    east = "r4 s 20.1/24 20.10/24"
    mgmt = "mon log 99.1/24 99.2/24"
  }
  routers = {
    r1 = { a12 = 10, b13 = 30, west = 0 }
    r2 = { a12 = 10, a24 = 10 }
    r3 = { b13 = 30, b34 = 30 }
    r4 = { a24 = 10, b34 = 30, east = 0 }
  }
}
module "endpoint" {
  source   = "./modules/endpoint"
  for_each = toset(["c", "s", "mon", "log", "r1", "r2", "r3", "r4"])
  spec     = "${local.lab} ${each.key}"
}
module "segment" {
  source     = "./modules/segment"
  for_each   = local.segments
  spec       = "${local.lab} ${each.key} ${each.value}"
  depends_on = [module.endpoint]
}
module "router" {
  source     = "./modules/router"
  for_each   = local.routers
  spec       = "${local.lab} ${each.key} ${base64encode(templatefile("${path.module}/ospf.tftpl", { links = each.value, id = substr(each.key, 1, 1) }))}"
  depends_on = [module.segment]
}
output "topology" {
  value = { network = local.p, links = local.segments, costs = local.routers }
}
