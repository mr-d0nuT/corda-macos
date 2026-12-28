#!/bin/bash
# Compila Corda.app para Apple Silicon e Intel y crea dist/CordaInstalador.pkg, que se instala
# a mano, y dist/Corda.zip (más Cuerda.zip, para la 1.1.0), que descarga la propia app para actualizarse.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(tr -d '[:space:]' < VERSION)
work=.build/paquete
app="$work/raiz/Corda.app"
rm -rf "$work" dist
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$work/recursos" "$work/scripts" dist

swift build -c release --arch arm64 --arch x86_64 --product Corda
cp "$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)/Corda" "$app/Contents/MacOS/Corda"

swift run CordaArte icono "$work/Corda.iconset"
iconutil -c icns "$work/Corda.iconset" -o "$app/Contents/Resources/Corda.icns"
sed "s/__VERSION__/$version/g" instalador/Info.plist > "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist"
mkdir -p "$app/Contents/Resources/es.lproj"
cp -R instalador/ca.lproj "$app/Contents/Resources/"

# Firma local, sin cuenta de desarrollador de Apple. Con un certificado, ponlo en FIRMA.
codesign --force --options runtime --sign "${FIRMA:--}" "$app"
codesign --verify --strict "$app"

ditto -c -k --norsrc --noextattr --keepParent "$app" dist/Corda.zip
# Sin la clave no se firma, y las apps instaladas no aceptarían ese paquete.
if [ -n "${CLAVE_ACTUALIZACIONES:-}" ]; then swift run CordaArte firmar dist/Corda.zip; fi

# La 1.1.0 se llamaba Cuerda y solo sabe buscar esto: la misma app, con el nombre de antes.
former="$work/antes/Cuerda.app"
mkdir -p "$work/antes"
ditto --norsrc --noextattr "$app" "$former"
ditto -c -k --norsrc --noextattr --keepParent "$former" dist/Cuerda.zip
if [ -n "${CLAVE_ACTUALIZACIONES:-}" ]; then swift run CordaArte firmar dist/Cuerda.zip; fi

cp -R instalador/recursos/*.lproj LICENSE "$work/recursos/"
cp -R instalador/recursos/es.lproj "$work/recursos/en.lproj"   # con el Mac en otro idioma, en castellano
cp instalador/scripts/* "$work/scripts/"
chmod +x "$work/scripts/"*
sed "s/__VERSION__/$version/g" instalador/distribucion.xml > "$work/distribucion.xml"

pkgbuild --root "$work/raiz" --component-plist instalador/componentes.plist --install-location /Applications \
    --identifier io.github.mr-d0nut.cuerda --version "$version" --scripts "$work/scripts" "$work/Corda.pkg"
productbuild --distribution "$work/distribucion.xml" --resources "$work/recursos" --package-path "$work" dist/CordaInstalador.pkg
echo "Listo: dist/CordaInstalador.pkg ($version)"
