#!/usr/bin/env bash
set -u
uname -smr; grep -m1 'model name' /proc/cpuinfo; nproc; grep MemTotal /proc/meminfo
for resource in cpu.max memory.max; do if test -e /sys/fs/cgroup/$resource;then cat /sys/fs/cgroup/$resource;else echo "$resource unavailable · see guest totals";fi;done
bad=0
for bin in git make dotnet cmake g++ sqlite3 curl clang-format; do
 if command -v "$bin" >/dev/null;then "$bin" --version | head -1;else echo "missing $bin"; bad=1;fi
done
for lib in /usr/include/openssl/sha.h /usr/lib/x86_64-linux-gnu/libsqlite3.so;do test -e "$lib" || { echo "missing $lib";bad=1; };done
if [[ $bad == 1 ]];then echo 'sudo apt install git make dotnet-sdk-10.0 cmake g++ sqlite3 libsqlite3-dev libssl-dev curl clang-format';fi
if command -v terraform >/dev/null;then terraform version | head -1;else echo 'Optional Terraform missing · bash tools/terraform.sh';fi
if [[ -x /usr/lib/frr/ospfd ]];then dpkg-query -W frr;else echo 'Routed NOT_RUN · sudo apt install frr iproute2 iputils-ping';fi
echo 'ROUTED_FIXTURE needs root in an isolated Linux guest with network namespaces. QBFT NOT_RUN · optional extension omitted.'
exit "$bad"
