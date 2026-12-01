**YA-GT** — spot di un nominativo, LoTW, QLog e decodifiche UDP su una mappa a livelli. A cura di Costantino Cerrotta IC8TEM.
*Spots of a callsign, LoTW, QLog and UDP decodes on a layered map. By Costantino Cerrotta IC8TEM.*

- **Windows 10 e 11**: `YA-GT-…-windows-x64-setup.exe` (installa in `C:\YA-GT`, senza permessi di amministratore) oppure lo zip portatile `-windows-x64-portatile.zip`.
- **Linux** (x86_64 e aarch64): `YA-GT-…-linux-x64.tar.gz` o `-linux-arm64.tar.gz`; si estrae e si avvia `YA-GT/YA-GT` (nessuna installazione, .NET incluso).
- **Windows 7 SP1 e 8.1**: `YA-GT-…-windows7-x64-…` o `-windows7-x86-…` (setup o zip portatile). Richiede Microsoft .NET Framework 4.8: se manca, l'installatore apre la pagina di Microsoft.

Tutti i dati restano accanto al programma (`YA-GT.ini`, `CALL3.TXT`, cartella `Dati`): niente in AppData. La password LoTW non viene mai salvata.
*All data stays next to the program: nothing in AppData. The LoTW password is never stored.*

**1.1.3**: clic su un fumetto (casella attivabile): traiettoria SP piena e LP tratteggiata con azimut e km; con i quadrati colorati accesi, i fumetti delle stazioni in un quadrato non ancora lavorato lampeggiano (finché restano nuovi, e comunque almeno 2 minuti); doppio clic su un fumetto: YA-GT chiede via UDP a WSJT-X/JTDX/MSHV di chiamare quella stazione. / *Click a bubble (toggle): SP solid and LP dashed path with azimuth and km; with the coloured squares on, bubbles of stations in a not-yet-worked square blink (while still new, at least 2 minutes); double-click a bubble and YA-GT asks WSJT-X/JTDX/MSHV via UDP to call that station.*

**1.1.2**: greyline con due linee verdi tratteggiate, dove il sole tramonta fra un'ora e dove è sorto da un'ora; passando il mouse sulle linee (anche sul terminatore) esce il fumetto con l'ora. / *Greyline with two dashed green lines, where the sun sets in one hour and where it rose one hour ago; hovering the lines (and the terminator) shows a tooltip with the time.*

**1.1.1**: verifica UDP anche per CQRLOG; tutte le scritte nuove (verifica UDP, UDP secondaria, altri log di stazione) tradotte nelle 37 lingue. / *UDP check also for CQRLOG; all new texts (UDP check, secondary UDP, other station logs) translated into the 37 languages.*

**1.1.0**: interfaccia in 37 lingue, le stesse di tutti i programmi IC8TEM (YA-NEC, YA-MS, YAEC, E-LAYER ANALYZER, LIVETROPOVHF, IP-DESK-CTRL); al primo avvio la lingua del sistema, poi si sceglie in Impostazioni > Lingua (vale dal riavvio). / *Interface in 37 languages, the same as all IC8TEM programs; on first start the system language, then choose it in Settings > Language (applies after a restart).*

**1.1.0** (log e UDP): verifica UDP con correzione automatica di WSJT-X, JTDX, MSHV, MadModem, Aurora, N1MM Logger+ e QLog (anche all'avvio), con gli avvisi sulla UDP secondaria ADIF; lettura di tanti altri log di stazione insieme a QLog: ADIF/ADX (WSJT-X, JTDX, MSHV…), Cabrillo, SQLite (Log4OM, N1MM Logger+, KLog, MacLoggerDX), Access (DXKeeper, ACLog, Swisslog, HRD), MySQL (CQRLOG, HRD), Wavelog/Cloudlog, QRZ Logbook; ricerca automatica dei log sul computer. / *UDP check with automatic fixing of WSJT-X, JTDX, MSHV, MadModem, Aurora, N1MM Logger+ and QLog settings (also at start-up); reads many other station logs together with QLog: ADIF/ADX, Cabrillo, SQLite (Log4OM, N1MM Logger+, KLog, MacLoggerDX), Access (DXKeeper, ACLog, Swisslog, HRD), MySQL (CQRLOG, HRD), Wavelog/Cloudlog, QRZ Logbook; automatic search of logs on the computer.*

**1.0.3**: rimbalzo UDP nei due sensi con porta di ricezione e porta di ritrasmissione scelte a parte (i QSO arrivano a QLog, le risposte tornano a WSJT-X/JTDX/MSHV), avviso chiaro se la porta è già occupata, i QSO appena registrati colorano subito i quadrati. / *Two-way UDP relay with separately selectable receive and re-transmit ports (QSOs reach QLog, replies go back to WSJT-X/JTDX/MSHV), clear warning when the port is busy, freshly logged QSOs colour the squares at once.*

**1.0.2**: aggiornamento automatico dal GitHub (ogni 3 minuti, pacchetti con impronta e firma, come YA-NEC); riquadro delle statistiche in alto a destra (stazioni, quadrati, paesi, più lontana, miglior SNR, fonti, quadrati confermati); i quadrati si colorano per la banda scelta in alto e uniscono LoTW, ADIF e QLog. / *Automatic updates from GitHub (every 3 minutes, signed packages, as in YA-NEC); statistics box at top right; squares coloured for the band selected at the top, merging LoTW, ADIF and QLog.*

**1.0.1**: durata degli spot anche di 3 e 5 minuti; prima versione per Linux. / *Spot window also 3 and 5 minutes; first Linux build.*
