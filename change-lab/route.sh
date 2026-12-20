#!/usr/bin/env bash
set -euo pipefail
octet=${TF_VAR_octet:-80}
[[ $octet =~ ^[0-9]{1,3}$ ]]
n=bp$octet
p=10.$octet
owner=$(cd change-lab/infra && pwd -P | sha256sum | cut -c1-24)
for node in c r1 r2 r3 r4 s mon log; do
 [[ -f /run/bank-portfolio/$n-$node && $(cat /run/bank-portfolio/$n-$node) == "$owner" ]] || { echo "lab not owned or not up"; exit 2; }
done
hop(){
 ip -n "$n-r1" route get "$p.20.10" from "$p.0.10" iif west
 ip -n "$n-r4" route get "$p.0.10" from "$p.20.10" iif east
}
case "$1" in
validate)
  for r in r1 r2 r3 r4;do
    case "$r" in r1) links='a12 b13';;r2) links='a12 a24';;r3) links='b13 b34';;r4) links='a24 b34';;esac
    for iface in $links; do
      cost=10
      if [[ $iface == b* ]];then cost=30;fi
      live=$(vtysh --vty_socket "/run/frr/$n-$r" -c "show ip ospf interface $iface")
      echo "$live"
      grep -q "Network Type POINTOPOINT, Cost: $cost$" <<< "$live"
      grep -q "Hello 1s, Dead 4s" <<< "$live"
      grep -q "Adjacent neighbor count is 1" <<< "$live"
    done
  done ;;
standby-out)
  for iface in b13 b34; do
    link=$(ip -n "$n-r3" link show "$iface"); echo "$link"
    grep -q 'state DOWN' <<< "$link"
  done ;;
primary|standby|both)
  [[ $2 == up || $2 == down ]]
  if [[ $1 != standby ]]; then for i in a12 a24; do ip -n "$n-r2" link set "$i" "$2"; done; fi
  if [[ $1 != primary ]]; then for i in b13 b34; do ip -n "$n-r3" link set "$i" "$2"; done; fi ;;
wait)
  if [[ $2 == primary ]]; then a=2; b=5; else a=10; b=13; fi
  for ((i=0;i<150;i++)); do
    hops=$(hop 2>&1 || true)
    if grep -Fq "via $p.10.$a " <<< "$hops" && grep -Fq "via $p.10.$b " <<< "$hops" &&
       ip netns exec "$n-c" ping -c1 -W1 "$p.20.10" >/dev/null &&
       ip netns exec "$n-s" ping -c1 -W1 "$p.0.10" >/dev/null; then echo "$hops"; exit 0; fi
    sleep .1
  done
  echo "$hops";exit 1 ;;
inspect)
  for node in r1 r2 r3 r4; do
    echo "---$node---"; cat /run/frr/"$n-$node"/ospfd.conf
    vtysh --vty_socket "/run/frr/$n-$node" -c 'show ip ospf neighbor' -c 'show ip route ospf' -c 'show ip ospf interface'
    ip -n "$n-$node" route
  done
  hop ;;
matrix)
  ip netns exec "$n-mon" ping -c1 -W1 "$p.99.2"
  if ip netns exec "$n-c" ping -c1 -W1 "$p.99.2";then exit 1;fi
  if ip netns exec "$n-mon" ping -c1 -W1 "$p.20.10";then exit 1;fi
  echo 'collector->telemetry ALLOW client->telemetry DENY collector->service DENY' ;;
outage)
  for ((i=0;i<60;i++)); do if ! hop >/dev/null 2>&1;then break;fi;sleep .1;done
  if hop 2>/dev/null || ip netns exec "$n-c" ping -c1 -W1 "$p.20.10";then exit 1;fi
  echo 'no service route'
  bash "$0" matrix ;;
*) exit 2 ;;
esac
