#!/bin/sh
# YA-GT - installazione per Mac nella cartella personale ~/YA-GT (YA-GT.app, YA-GT.ini e cartella Dati insieme)
SRC="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/YA-GT"
echo "Installo YA-GT in $DEST"
mkdir -p "$DEST"
rm -rf "$DEST/YA-GT.app"
cp -R "$SRC/YA-GT.app" "$DEST/"
# il programma non e' firmato da Apple: tolgo il blocco di "scaricato da Internet"
xattr -dr com.apple.quarantine "$DEST/YA-GT.app" 2>/dev/null || true
echo "Fatto. Apro YA-GT..."
open "$DEST/YA-GT.app"
