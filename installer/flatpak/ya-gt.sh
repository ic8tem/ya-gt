#!/bin/sh
# YA-GT nel Flatpak: il programma sta in /app (sola lettura); YA-GT.ini e Dati vanno in ~/.var/app/io.github.ic8tem.YA_GT/data/YA-GT
exec /app/lib/ya-gt/YA-GT "$@"
