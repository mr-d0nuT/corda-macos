#!/bin/bash
# Instala el paquete en este Mac y comprueba que Cuerda se abre. Pensado para GitHub Actions.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(tr -d '[:space:]' < VERSION)
app=/Applications/Cuerda.app

fail() { echo "::error::$1"; exit 1; }
running() { pgrep -x Cuerda > /dev/null; }

for round in 1 2; do   # la segunda vez actualiza con Cuerda abierta
    sudo installer -pkg dist/CuerdaInstalador.pkg -target /
    [ -d "$app" ] || fail "No se ha instalado en Aplicaciones"
    [ "$(defaults read "$app/Contents/Info" CFBundleShortVersionString)" = "$version" ] || fail "La versión no coincide"
    [ -w "$app/Contents/MacOS/Cuerda" ] || fail "Este usuario no podría actualizarla"
    codesign --verify --strict "$app" || fail "La firma no es válida"
    lipo -archs "$app/Contents/MacOS/Cuerda" | grep -q "x86_64" || fail "Falta la versión para Intel"
    lipo -archs "$app/Contents/MacOS/Cuerda" | grep -q "arm64" || fail "Falta la versión para Apple Silicon"
    sleep 6
    running || fail "Cuerda no se ha abierto, o se ha cerrado sola"
    [ "$(pgrep -x Cuerda | wc -l | tr -d ' ')" = "1" ] || fail "Hay más de una Cuerda abierta"
    [ "$(ps -o user= -p "$(pgrep -x Cuerda)" | tr -d ' ')" != "root" ] || fail "Se ha abierto como administrador"
done
echo "Instalador correcto"
