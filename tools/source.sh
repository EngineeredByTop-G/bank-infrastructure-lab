#!/bin/bash
set -eo pipefail
{ find register change-lab feed-recovery integration contracts fixtures tools -type f ! -path '*/bin/*' ! -path '*/obj/*' ! -path '*/.terraform/*' ! -name '*.tfstate*' ! -name '*.tfplan'
  echo Makefile; echo Portfolio.csproj; echo packages.lock.json; echo global.json
} | LC_ALL=C sort | xargs -d '\n' sha256sum | sha256sum | cut -d' ' -f1
