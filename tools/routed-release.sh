#!/usr/bin/env bash
# Run in a dedicated Ubuntu guest after the unprivileged release build.
set -euo pipefail
export CHECKPOINT_DISABLE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
app=(dotnet bin/Release/net10.0/Portfolio.dll)
[[ -f ${app[1]} && -x .build/feed ]] || { echo 'Run make bootstrap first'; exit 2; }
bash tools/prereq.sh lab-up
octet=${TF_VAR_octet:-80}
[[ $octet =~ ^[1-9][0-9]{0,2}$ && $octet -lt 255 ]] || exit 2
if [[ -f change-lab/infra/terraform.tfstate ]]; then
  existing=$(terraform -chdir=change-lab/infra state list)
  [[ -z $existing ]] || { echo 'Active Terraform state. Finish your existing lab first.'; exit 2; }
fi
for name in c s mon log r1 r2 r3 r4; do
  for parent in /run/netns /run/bank-portfolio /run/frr; do
    [[ ! -e $parent/bp$octet-$name ]] || { echo "Existing lab entry bp$octet-$name"; exit 2; }
  done
done
owned=0
teardown() {
  if (( owned )); then
    "${app[@]}" lab-down || return 1
    owned=0
  fi
}
trap teardown EXIT
trap 'exit 130' INT TERM
"${app[@]}" lab-plan
for cycle in 1 2; do
  echo "Routed build $cycle"
  owned=1
  "${app[@]}" lab-up
  if (( cycle == 1 )); then
    "${app[@]}" lab-test
    "${app[@]}" story-routed
  fi
  teardown
done
echo 'PASS routed change, integrated incident, cold rebuild and both teardowns'
