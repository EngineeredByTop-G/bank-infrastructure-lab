#!/usr/bin/env bash
set -euo pipefail
read -r lab node a b left right <<< "$SPEC"
[[ $lab =~ ^bp[0-9]{1,3}$ && $node =~ ^(r[1234]|c|s|mon|log|a12|a24|b13|b34|west|east|mgmt)$ ]]
owner=$(pwd -P | sha256sum | cut -c1-24)
mark=/run/bank-portfolio
install -d -m 700 "$mark"
p=10.${lab#bp}
ns=$lab-$node
owns(){
  [[ -f $mark/$1 && $(cat "$mark/$1") == "$owner" ]] || { echo "not owned $1" >&2; exit 1; }
}
exists(){ [[ -e /run/netns/$1 ]]; }
case "$1:$2" in
endpoint:up)
  if exists "$ns"; then owns "$ns"; else
    echo "$owner" > "$mark/$ns"
    ip netns add "$ns"
  fi
  ip -n "$ns" link set lo up
  if [[ $node == r* ]]; then ip netns exec "$ns" sysctl -qw net.ipv4.ip_forward=1; fi ;;
endpoint:down)
  if exists "$ns"; then owns "$ns"; ip netns del "$ns"; fi
  if [[ -f $mark/$ns ]]; then owns "$ns"; rm -f "$mark/$ns"; fi ;;
segment:up)
  x=$lab-$a; y=$lab-$b; owns "$x"; owns "$y"
  if ! ip -n "$x" link show "$node" >/dev/null 2>&1; then
    ip -n "$x" link add "$node" type veth peer name "$node" netns "$y"
  fi
  ip -n "$x" addr replace "$p.$left" dev "$node"
  ip -n "$y" addr replace "$p.$right" dev "$node"
  ip -n "$x" link set "$node" up
  ip -n "$y" link set "$node" up
  if [[ $a == c ]]; then ip -n "$x" route replace default via "$p.0.1"; fi
  if [[ $b == s ]]; then ip -n "$y" route replace default via "$p.20.1"; fi ;;
segment:down)
  if exists "$lab-$a"; then owns "$lab-$a"
    if ip -n "$lab-$a" link show "$node" >/dev/null 2>&1; then ip -n "$lab-$a" link del "$node"; fi
  fi ;;
router:up)
  owns "$ns"
  dir=/run/frr/$ns
  install -d -o frr -g frr -m 750 "$dir"
  echo "$a" | base64 -d > "$dir/ospfd.conf"
  touch "$dir/zebra.conf"
  chown frr:frr "$dir/"*.conf
  for name in zebra ospfd; do
    if ! ip netns pids "$ns" | xargs -r ps -o comm= -p | grep -qx "$name"; then
      ip netns exec "$ns" /usr/lib/frr/"$name" -N "$ns" -d -f "$dir/$name.conf" -P 0 --limit-fds 1024
    fi
  done ;;
router:down)
  if exists "$ns"; then
    owns "$ns"
    for pid in $(ip netns pids "$ns"); do
      case "$(readlink /proc/"$pid"/exe || true)" in /usr/lib/frr/ospfd|/usr/lib/frr/zebra) kill -TERM "$pid" || true ;; esac
    done
    sleep .3
    dir=/run/frr/$ns
    if [[ -d $dir && ! -L $dir ]]; then
      find "$dir" -maxdepth 1 \( -type f -o -type s \) -delete
      rmdir "$dir"
    fi
  fi ;;
*) exit 2 ;;
esac
