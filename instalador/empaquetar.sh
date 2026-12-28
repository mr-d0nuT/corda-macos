#!/bin/bash
# Compila Cuerda.app para Apple Silicon e Intel y crea dist/CuerdaInstalador.pkg.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(tr -d '[:space:]' < VERSION)
work=.build/paquete
app="$work/raiz/Cuerda.app"
rm -rf "$work" dist
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$work/recursos" "$work/scripts" dist

swift build -c release --arch arm64 --arch x86_64 --product Cuerda
cp "$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)/Cuerda" "$app/Contents/MacOS/Cuerda"

swift run CuerdaArte icono "$work/Cuerda.iconset"
iconutil -c icns "$work/Cuerda.iconset" -o "$app/Contents/Resources/Cuerda.icns"
sed "s/__VERSION__/$version/g" instalador/Info.plist > "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist"

# Firma local, sin cuenta de desarrollador de Apple. Con un certificado, ponlo en FIRMA.
codesign --force --options runtime --sign "${FIRMA:--}" "$app"
codesign --verify --strict "$app"

cp instalador/recursos/*.html LICENSE "$work/recursos/"
cp instalador/scripts/* "$work/scripts/"
chmod +x "$work/scripts/"*
sed "s/__VERSION__/$version/g" instalador/distribucion.xml > "$work/distribucion.xml"

pkgbuild --root "$work/raiz" --component-plist instalador/componentes.plist --install-location /Applications \
    --identifier io.github.mr-d0nut.cuerda --version "$version" --scripts "$work/scripts" "$work/Cuerda.pkg"
productbuild --distribution "$work/distribucion.xml" --resources "$work/recursos" --package-path "$work" dist/CuerdaInstalador.pkg
echo "Listo: dist/CuerdaInstalador.pkg ($version)"
