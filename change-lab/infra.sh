#!/usr/bin/env bash
set -euo pipefail
what=$1
out=$(realpath "$2")
tf(){ terraform -chdir=change-lab/infra "$@"; }
export TF_IN_AUTOMATION=1 CHECKPOINT_DISABLE=1
tf fmt -check -recursive
tf init -input=false -no-color > "$out/init.txt"
tf validate -no-color > "$out/validate.txt"
case $what in
lab-plan)
 tf plan -no-color -input=false > "$out/plan.txt"
 grep -E 'Plan:|No changes' "$out/plan.txt" ;;
lab-up)
 octet=${TF_VAR_octet:-80}
 [[ $octet =~ ^[1-9][0-9]{0,2}$ && $octet -lt 255 ]] || { echo 'Invalid lab octet'; exit 2; }
 owner=$(cd change-lab/infra && pwd -P | sha256sum | cut -c1-24)
 # Check all names before creating the first namespace. Never adopt a foreign lab.
 for node in c s mon log r1 r2 r3 r4; do
   name=bp$octet-$node
   marker=/run/bank-portfolio/$name
   if [[ -e /run/netns/$name || -e /run/frr/$name || -e $marker ]]; then
     [[ -f $marker && ! -L $marker && $(cat "$marker") == "$owner" && ! -L /run/frr/$name ]] ||
       { echo "Namespace or FRR collision at $name" >&2; exit 2; }
   fi
 done
 tf apply -auto-approve -no-color -parallelism=1 > "$out/apply.txt"
 bash change-lab/route.sh wait primary > "$out/primary.txt"
 bash change-lab/route.sh inspect > "$out/topology.txt"
 bash change-lab/route.sh matrix > "$out/matrix.txt" 2>&1
 tf plan -no-color -detailed-exitcode > "$out/steady.txt" ;;
steady)
 tf plan -no-color -detailed-exitcode > "$out/steady.txt"
 grep 'No changes' "$out/steady.txt" ;;
lab-down)
 tf destroy -no-color -parallelism=1 -auto-approve > "$out/destroy.txt"
 test -z "$(tf state list)"
 if ip netns list | grep -q "^bp${TF_VAR_octet:-80}-"; then exit 1;fi
 tail -1 "$out/destroy.txt" ;;
*) exit 2 ;;
esac
