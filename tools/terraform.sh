#!/usr/bin/env bash
set -euo pipefail
work=$(mktemp -d)
cd "$work"
for file in terraform_1.12.2_linux_amd64.zip terraform_1.12.2_SHA256SUMS; do
 curl -fsSLO https://releases.hashicorp.com/terraform/1.12.2/"$file"
done
grep linux_amd64.zip terraform_1.12.2_SHA256SUMS | sha256sum -c -
unzip terraform_1.12.2_linux_amd64.zip terraform
mkdir -p "$HOME/.local/bin"
install terraform "$HOME/.local/bin/terraform"
