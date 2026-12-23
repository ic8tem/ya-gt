#!/usr/bin/env bash
# YA-GT - pacchetto .deb (Debian, Ubuntu, Mint, Raspberry Pi OS a 64 bit) dai file gia' compilati per Linux.
# Installa in /opt/YA-GT; impostazioni e dati stanno in /opt/YA-GT/data, scrivibile da tutti (accanto al programma, niente cartelle
# nascoste nella home), come in YA-NEC. Il file installato-da-pacchetto spegne l'aggiornamento automatico: YA-GT avvisa soltanto.
# Si installa con: sudo apt install ./ya-gt_<versione>_<arch>.deb
# Uso: make-deb.sh <arch: amd64|arm64> <versione> <cartella YA-GT compilata> <cartella di uscita>
set -euo pipefail
ARCH="$1"; VERSION="$2"; SRC="$3"; OUT="$4"
RADICE="$(cd "$(dirname "$0")/../.." && pwd)"
R="$(mktemp -d)"; chmod 755 "$R"
mkdir -p "$R/DEBIAN" "$R/opt" "$R/usr/bin" "$R/usr/share/applications" "$R/usr/share/icons/hicolor/256x256/apps" "$R/usr/share/icons/hicolor/512x512/apps"
cp -r "$SRC" "$R/opt/YA-GT"
touch "$R/opt/YA-GT/installato-da-pacchetto"
chmod -R u=rwX,go=rX "$R/opt/YA-GT"; chmod 755 "$R/opt/YA-GT/YA-GT"
ln -s /opt/YA-GT/YA-GT "$R/usr/bin/ya-gt"
sed 's/^Icon=.*/Icon=ya-gt/' "$RADICE/installer/flatpak/io.github.ic8tem.YA_GT.desktop" > "$R/usr/share/applications/ya-gt.desktop"
cp "$RADICE/assets/ya-gt-256.png" "$R/usr/share/icons/hicolor/256x256/apps/ya-gt.png"
cp "$RADICE/assets/ya-gt-512.png" "$R/usr/share/icons/hicolor/512x512/apps/ya-gt.png"
cat > "$R/DEBIAN/control" <<EOC
Package: ya-gt
Version: $VERSION
Section: hamradio
Priority: optional
Architecture: $ARCH
Installed-Size: $(du -sk "$R" | cut -f1)
Depends: libc6, libfontconfig1, libice6, libsm6, libx11-6
Recommends: libssl3 | libssl3t64 | libssl1.1, ca-certificates
Maintainer: IC8TEM <ic8tem@users.noreply.github.com>
Homepage: https://github.com/ic8tem/YA-GT
Description: YA-GT - map of who hears you and who you hear, LoTW, propagation
 Mappa di chi ti ascolta e di chi ascolti (PSKReporter, RBN, DX cluster), LoTW, propagazione VOACAP.
 Self-contained: .NET is included.
EOC
cat > "$R/DEBIAN/postinst" <<'EOP'
#!/bin/sh
mkdir -p /opt/YA-GT/data && chmod -R a+rwX /opt/YA-GT/data
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q /usr/share/applications || true
exit 0
EOP
chmod 755 "$R/DEBIAN/postinst"
mkdir -p "$OUT"
dpkg-deb --root-owner-group -Zxz --build "$R" "$OUT/ya-gt_${VERSION}_${ARCH}.deb"
(cd "$OUT" && sha256sum "ya-gt_${VERSION}_${ARCH}.deb" > "ya-gt_${VERSION}_${ARCH}.deb.sha256")
