#!/usr/bin/env bash
set -euo pipefail
: "${KS:?путь к keystore}"; : "${KS_ALIAS:?alias}"; : "${KS_PASS:?пароль}"
BT="$(ls -d "${ANDROID_HOME:-$HOME/Android/Sdk}"/build-tools/* 2>/dev/null | sort -V | tail -1)"
[[ -n "$BT" ]] || { echo "build-tools не найдены"; exit 1; }
for apk in artifacts/android-*/*.apk; do
  [[ "$apk" == *-signed.apk ]] && continue
  "$BT/zipalign" -f 4 "$apk" "${apk%.apk}-aligned.apk"
  "$BT/apksigner" sign --ks "$KS" --ks-key-alias "$KS_ALIAS" --ks-pass "pass:$KS_PASS" \
    --out "${apk%.apk}-signed.apk" "${apk%.apk}-aligned.apk"
  rm "${apk%.apk}-aligned.apk"; echo "подписан: ${apk%.apk}-signed.apk"
done
