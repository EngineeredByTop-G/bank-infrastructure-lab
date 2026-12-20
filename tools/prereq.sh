#!/usr/bin/env bash
set -eu
command -v terraform >/dev/null || { echo 'Terraform absent. Run bash tools/terraform.sh';exit 1; }
if [[ $1 != lab-plan ]]; then
  if [[ $(id -u) != 0 || ! -x /usr/lib/frr/ospfd ]];then echo 'Run with root in the Linux guest with FRR installed.';exit 1;fi
  unshare -n true || { echo 'Linux network namespaces unavailable';exit 1; }
fi
if [[ $1 == lab-test || $1 == story-routed ]]; then
  [[ -e /run/netns/bp${TF_VAR_octet:-80}-r1 ]] || { echo 'Isolated lab absent. Run make lab-up first.';exit 1; }
fi
