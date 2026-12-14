#!/usr/bin/env bash
set -euo pipefail
# Значения по умолчанию; сверь с docs/PROJECT_LAYOUT.md (скилл 01)
TFM="${TFM:-net11.0}"; TFM_ANDROID="${TFM_ANDROID:-net11.0-android}"
DESKTOP="${DESKTOP:-src/CubQuestsFromScratch.Desktop}"; ANDROID="${ANDROID:-src/CubQuestsFromScratch.Android}"
OUT="artifacts"; CFG="Release"; mkdir -p "$OUT"
echo "── Windows x64 ──"
dotnet publish "$DESKTOP" -c "$CFG" -r win-x64 --self-contained true -f "$TFM" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$OUT/win-x64"
echo "── Linux x64 ──"
dotnet publish "$DESKTOP" -c "$CFG" -r linux-x64 --self-contained true -f "$TFM" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$OUT/linux-x64"
echo "── Android ARM (v7a+arm64, один APK) ──"
dotnet publish "$ANDROID" -c "$CFG" -f "$TFM_ANDROID" \
  -p:RuntimeIdentifiers="android-arm;android-arm64" \
  -p:AndroidPackageFormat=apk -p:EmbedAssembliesIntoApk=true -o "$OUT/android-arm"
echo "── Android x86 (x86+x64, один APK) ──"
dotnet publish "$ANDROID" -c "$CFG" -f "$TFM_ANDROID" \
  -p:RuntimeIdentifiers="android-x86;android-x64" \
  -p:AndroidPackageFormat=apk -p:EmbedAssembliesIntoApk=true -o "$OUT/android-x86"
echo "Готово. Подпись: ./scripts/sign-android.sh"
