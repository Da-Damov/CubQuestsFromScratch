#!/usr/bin/env bash
set -euo pipefail
MSG="${1:?сообщение коммита}"
[[ "$(git rev-parse --abbrev-ref HEAD)" == "slop" ]] || { echo "нужна ветка slop"; exit 1; }
git add -A
if git diff --cached --name-only | grep -qiE '\.(jks|keystore|pfx)$|secret'; then
  echo "секреты в индексе — отменено"; git reset -q; exit 1
fi
if ! git diff --cached --quiet; then
  git commit -m "slop: $MSG"
else
  echo "нет изменений — только пуш"
fi
git push -u origin slop
