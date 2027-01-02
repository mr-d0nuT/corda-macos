#!/bin/bash
# Instala el paquete en este Mac y comprueba que Corda se abre. Pensado para GitHub Actions.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(tr -d '[:space:]' < VERSION)
app=/Applications/Corda.app

fail() { echo "::error::$1"; exit 1; }
running() { pgrep -x Corda > /dev/null; }

# Quien tenía la 1.1.0, cuando se llamaba Cuerda.
old=$(mktemp -d)
curl -fsSL --retry 3 -o "$old/anterior.pkg" "https://github.com/${GITHUB_REPOSITORY:-mr-d0nuT/corda-macos}/releases/download/v1.1.0/CuerdaInstalador.pkg"
sudo installer -pkg "$old/anterior.pkg" -target /
sleep 6
pgrep -x Cuerda > /dev/null || fail "La versión anterior no se ha abierto"
data="$HOME/Library/Application Support"
touch "$data/Cuerda/Archivos-prueba"

for round in 1 2; do   # la segunda vez actualiza con Corda abierta
    sudo installer -pkg dist/CordaInstalador.pkg -target /
    [ -d "$app" ] || fail "No se ha instalado en Aplicaciones"
    [ "$(defaults read "$app/Contents/Info" CFBundleShortVersionString)" = "$version" ] || fail "La versión no coincide"
    [ -w "$app/Contents/MacOS/Corda" ] || fail "Este usuario no podría actualizarla"
    codesign --verify --strict "$app" || fail "La firma no es válida"
    codesign -d --entitlements - "$app" 2>/dev/null | grep -q "automation.apple-events" || fail "No podría vaciar la papelera"
    lipo -archs "$app/Contents/MacOS/Corda" | grep -q "x86_64" || fail "Falta la versión para Intel"
    lipo -archs "$app/Contents/MacOS/Corda" | grep -q "arm64" || fail "Falta la versión para Apple Silicon"
    sleep 6
    running || fail "Corda no se ha abierto, o se ha cerrado sola"
    [ "$(pgrep -x Corda | wc -l | tr -d ' ')" = "1" ] || fail "Hay más de una Corda abierta"
    [ "$(ps -o user= -p "$(pgrep -x Corda)" | tr -d ' ')" != "root" ] || fail "Se ha abierto como administrador"
done
[ ! -e /Applications/Cuerda.app ] || fail "Queda la app con el nombre de antes"
! pgrep -x Cuerda > /dev/null || fail "Sigue abierta la app con el nombre de antes"
[ -e "$data/Corda/Archivos-prueba" ] && [ ! -e "$data/Cuerda" ] || fail "No se han conservado los datos de antes"
echo "Instalador correcto"
