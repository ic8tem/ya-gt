<p align="center"><img src="assets/ya-gt-256.png" width="128" alt="YA-GT"></p>

# YA-GT

![YA-GT](assets/screenshot-linux.jpg)

**Italiano** · [English](#english)

YA-GT mostra su una mappa del mondo chi riceve il tuo nominativo e chi ricevi tu, con un **fumetto ben visibile con il valore SNR** per ogni stazione, insieme ai tuoi QSO di LoTW, di QLog e degli altri log di stazione, alle tue decodifiche UDP, alla greyline, alla propagazione KC2G e all'aurora del NOAA. **Ogni funzione è un livello della mappa** e si accende o si spegne a scelta.

Interfaccia in **38 lingue** (le stesse di tutti i programmi IC8TEM): al primo avvio quella del sistema, poi si sceglie in *Impostazioni > Lingua*.

A cura di **Costantino Cerrotta • IC8TEM** — ccerrotta@gmail.com · ic8tem@gmail.com · [qrz.com/db/ic8tem](https://www.qrz.com/db/ic8tem) · [ko-fi.com/ic8tem](https://ko-fi.com/ic8tem)

## Avvio

Alla prima apertura si inseriscono **nominativo** e **locatore a 6 caratteri** (es. `JN70cn`). Il locatore fa da centro della mappa azimutale e serve a calcolare distanza e azimut di ogni spot.

## La mappa

- **Mercatore** oppure **azimutale equidistante** centrata sul tuo locatore (menu *Proiezione*).
- Rotella = zoom sul punto, trascinamento = spostamento, doppio clic = vista intera. Passando sopra un fumetto si leggono i dettagli (SNR, banda, modo, fonte, ora, distanza, azimut).
- **Aggiornamento dei dati** con il menu a tendina: 1, 3, 5, 10, 15 o 30 minuti, più il pulsante *Aggiorna ora*.
- Filtri: banda e durata degli spot (3 min - 6 h).

## Livelli

| Livello | Che cosa mostra |
|---|---|
| Chi mi sente | Stazioni che ricevono il tuo segnale: fumetto rettangolare con l'SNR (bordo blu) |
| Chi sento io | Stazioni che ricevi tu (PSKReporter, tuo skimmer): fumetto rettangolare (bordo viola) |
| Le mie decodifiche (UDP) | Decodifiche di WSJT-X, JTDX o MSHV ricevute via UDP: **nuvoletta ovale con le bollicine** (forma diversa) |
| Percorsi | Cerchio massimo dalla tua stazione a ogni stazione |
| Griglia Maidenhead | Campi e, ingrandendo, quadrati |
| Call area dei prefissi | Zone numerate di tutti i paesi che le hanno (USA W1…W0, Canada VE1…VY2, Giappone JA1…JA0, Australia VK1…VK8, Italia I0…I9, IS0, IT9, IX1, IN3, IV3, Spagna EA1…EA9, Brasile PY1…PY9, Russia UA1…UA0, Cina BY1…BY0, Messico XE1…XE3, Nuova Zelanda ZL1…ZL4, Regno Unito G, GM, GW, GI) con i confini tratteggiati, e il prefisso principale di tutti gli altri paesi DXCC. Idea di IC8FAX |
| Quadrati nuovi | Con i quadrati colorati accesi, i fumetti (chi mi sente, chi sento, le mie decodifiche) di stazioni in un quadrato non ancora lavorato nella banda scelta **lampeggiano**, finché restano nuovi e comunque almeno 2 minuti. **Doppio clic su un fumetto**: YA-GT chiede via UDP al programma digitale di chiamare quella stazione ("Reply" come il doppio clic in WSJT-X se c'è una sua decodifica, altrimenti DX Call e DX Grid con i messaggi pronti). Nel programma digitale va acceso "Accept UDP requests". |
| Greyline | Notte e crepuscoli, terminatore (arancio) e punto subsolare, più due linee verdi tratteggiate: dove il sole tramonta fra un'ora e dove è sorto da un'ora. Passando il mouse sulle linee esce il fumetto con l'ora (ricalcolato ogni minuto) |
| Propagazione KC2G | Curve della MUF(3000) o della foF2 di [prop.kc2g.com](https://prop.kc2g.com) e valori delle ionosonde, con opacità regolabile |
| Aurora NOAA | Probabilità di aurora del modello OVATION del NOAA SWPC, ridisegnata nelle due proiezioni, con opacità regolabile |
| Copertura VOACAP | SNR previsto dal motore VOACAP dalla tua stazione a tutto il mondo (o verso di te, se nella linguetta Propagazione ricevi tu) per la banda scelta in alto (20 m se sono tutte) e l'ora attuale, con modo, potenza, antenna e rumore della linguetta Propagazione e la correzione con gli spot: stessi colori dei fumetti, niente colore dove non si arriva all'SNR richiesto. Griglia di 4 gradi, ricalcolata ogni ora e a ogni cambio; opacità regolabile |
| Tropo VHF/UHF (da LIVETROPOVHF) | **Previsione tropo propria** dai profili verticali GFS (guadagno stimato in dB, scala fissa da 7 dB, come in LIVETROPOVHF) in una zona di circa 2000×3000 km attorno alla tua stazione, aggiornata a ogni nuova corsa GFS; **mappe Hepburn e F5LEN** (indice 0–10, media delle due); **spot da 144 MHz in su** di tutte le stazioni viste nei cluster accesi, colorati per banda. Bande 144, 222, 432, 1296 e 2320 MHz, ora della previsione fino a 3 giorni avanti, opacità regolabile. Idea di IC8FAX |
| Quadrati LoTW | Quadrati lavorati e confermati (vedi sotto) |
| QSO dei log (QLog e altri) | Stazioni dei tuoi log (QLog, Log4OM, N1MM, ADIF…): verde = LoTW, blu = QSL, arancio = lavorato |

**Banda «Auto»**: nella tendina Banda, oltre a «Tutte» e alle singole bande, c'è «Auto»: la mappa segue la banda di NBMODES (o di WSJT-X, JTDX, MSHV) letta via UDP. Serve la fonte «Decodifiche UDP». Con più programmi aperti segue l'ultimo che cambia banda.

**Colore della banda**: con «Tutte», un pallino colorato sul fumetto dice la banda (40 m verde, 20 m rosso, 17 m giallo, 15 m blu…); la legenda in basso elenca le bande presenti. Si spegne con la casella «Colore della banda sui fumetti». Idee di IK6BFH.

La scala dei colori dell'SNR va dal rosso (forte) al blu (debole); per l'RBN in CW e RTTY l'SNR è in dB sopra il rumore. Un fumetto tratteggiato vuol dire che la posizione è solo quella del paese (cty.dat).

## Fonti degli spot

- **PSKReporter**: flusso MQTT `mqtt.pskreporter.info` filtrato sul tuo nominativo, più lo storico dell'ultima ora via HTTP (al massimo una richiesta ogni 5 minuti).
- **Reverse Beacon Network**: `telnet.reversebeacon.net` porte 7000 (CW/RTTY) e 7001 (FT8/FT4).
- **DM4X**: cluster telnet `dm4x.ddns.net:8500` (indirizzo fisso).
- **DXMAPS**: secondo cluster telnet `dxmaps.com:7300` (indirizzo fisso) con la **rete skimmer attivabile** (`set/skimmer`).
- **UDP**: protocollo WSJT-X (porta predefinita 2237, indirizzo configurabile anche multicast) con **rimbalzo UDP nei due sensi** verso uno o più indirizzi `host:porta` (es. QLog, GridTracker, JTAlert): i pacchetti passano identici, QSO registrati compresi, così QLog scrive il QSO da solo, e le risposte (doppio clic, evidenziazioni) tornano al programma digitale. La **porta di ricezione** e la **porta di ritrasmissione** si scelgono a parte nelle Impostazioni (predefinite 2237 e 2238), più altre destinazioni facoltative; in QLog la porta WSJT-X va messa uguale a quella di ritrasmissione. I QSO appena registrati colorano subito i quadrati.

## Posizione delle stazioni: CALL3.TXT

La base è il **CALL3.TXT da circa 18 MB** incluso, che fonde quello di LIVETROPOVHF con i database locatori di MSHV-IC8TEM (oltre un milione di nominativi). Le regole sono le stesse di LIVETROPOVHF e MSHV-IC8TEM:

- un **unico CALL3.TXT** universale (leggibile da WSJT-X, JTDX, MSHV), nessun file a parte e nulla scritto nel codice;
- le **correzioni dal web** entrano dentro CALL3.TXT: locatori a 6 caratteri imparati da PSKReporter, locatori dichiarati dalle stazioni negli spot DM4X/RBN, risposte di G7VRD;
- le **ricerche automatiche** dei nominativi senza locatore (G7VRD) partono **ogni 6 ore**; ogni 6 ore si controlla anche se riscrivere CALL3.TXT dalle fonti (WSJT-X Improved, W7GJ, JTDX: al massimo una volta alla settimana, il vecchio resta come CALL3.bak);
- se un nominativo non c'è, la posizione è quella del paese da **cty.dat** (AD1C).

## LoTW (da LoTW Grid Map v2)

*Scarica da LoTW…* scarica il report ADIF con le conferme (la **password non viene mai salvata**); *Apri ADIF…* unisce il file del tuo log. Colori confermati:

- **arancione** = lavorato non confermato, **verde** = confermato via LoTW, **blu** = confermato solo con QSL;
- **grigio** = confermato su **ognuna** delle bande 80, 40, 30, 20, 17, 15, 12 e 10 m (**esclusi i 60 m**); il grigio compare in *Tutte le bande*, in *HF 80-10 m* e nelle singole bande da 80 a 10 m.

Gruppi: Tutte le bande, **HF 80-10 m** (senza 160 m e 6 m), VHF 6 m-1,25 m, UHF e oltre, e ogni singola banda presente. Opzioni *Solo confermati* e *Solo EME*.

## QLog

YA-GT legge il database di [QLog](https://github.com/foldynl/QLog) (`qlog.db`, tabella `contacts`): su Windows è in `%LOCALAPPDATA%\hamradio\QLog\qlog.db`, oppure si sceglie in *Impostazioni*. Il file di QLog non viene mai modificato: si copia (con i file `-wal` e `-shm`) nella cartella `Dati` e si legge la copia.

## Verifica UDP

In *Impostazioni → Verifica UDP…* YA-GT legge le impostazioni UDP degli altri programmi e le confronta con le sue (porta di ricezione e porta di ritrasmissione); con *Correggi* le sistema da solo. Lo fa anche all'avvio (si può spegnere) e apre la finestra solo se c'è qualcosa da correggere.

| Programma | Dove stanno le impostazioni | Che cosa si controlla e si corregge |
|---|---|---|
| WSJT-X / WSJT-X Improved | `WSJT-X.ini` (`%LOCALAPPDATA%\WSJT-X`, `~/.config`), anche le configurazioni multiple | `UDPServer`, `UDPServerPort`, `AcceptUDPRequests` |
| JTDX | `JTDX.ini` (`%LOCALAPPDATA%\JTDX`, `~/.config`) | come WSJT-X |
| MSHV | `settings/ms_stinfonet` nella cartella del programma (anche MSHV-IC8TEM) | server e porta UDP, invio delle decodifiche e dei QSO |
| MadModem | `settings.mad` accanto al programma o nella cartella utente | invio UDP dei QSO, server e porta |
| Aurora | `%APPDATA%\Aurora\settings-motore.json` | `UDPServer`, `UDPServerPort`, `AcceptUDPRequests` |
| N1MM Logger+ | `Documenti\N1MM Logger+\N1MM Logger.ini`, sezione `[ExternalBroadcast]` | invio dei QSO (XML): avvisi se va alla porta di YA-GT o di QLog o se nessuno ascolta; spegnimento o pulizia delle destinazioni sbagliate a scelta |
| CQRLOG (Linux) | `~/.config/cqrlog/cqrlog.cfg` (o `local.cfg`), sezione `[wsjt]` | porta d'ascolto WSJT-X uguale alla porta di ritrasmissione di YA-GT |
| QLog | tabella `log_param` del suo `qlog.db` | porta d'ascolto WSJT-X uguale alla porta di ritrasmissione di YA-GT |

**UDP secondaria (ADIF).** Molti programmi hanno anche un secondo invio UDP con il solo ADIF del QSO, pensato per un altro log: il 2° server UDP di JTDX, MSHV e Aurora, l'invio "N1MM Logger+" di WSJT-X. Di base YA-GT **non la tocca**, perché può alimentare altri programmi (Log4OM, N1MM, HRD, GridTracker…), ma segnala con un avviso le scelte fuorvianti: ADIF mandato alla porta di YA-GT o alla porta WSJT-X di QLog (protocollo sbagliato), ADIF mandato al ricevitore ADIF di QLog mentre QLog riceve già il QSO dal rimbalzo (QSO doppi), nessun programma in ascolto. In *Impostazioni* si può scegliere invece di farla impostare verso un indirizzo e una porta, oppure di farla spegnere.

Le impostazioni si correggono solo a programma chiuso (alla chiusura i programmi riscrivono le loro), e prima se ne fa una copia in `Dati\copie-impostazioni`. Si controlla anche che qualcuno ascolti davvero sulla porta di ritrasmissione.

## Altri log di stazione

Oltre a QLog, in *Impostazioni → Altri log di stazione* si possono aggiungere, uno per riga, tutti i log che si vogliono (i QSO si sommano; lo stesso QSO in due log conta una volta, con le conferme di entrambi). Il pulsante *Trova i log sul computer* cerca quelli nelle cartelle abituali.

| Tipo | Programmi | Come si scrive |
|---|---|---|
| ADIF / ADX | WSJT-X, JTDX, MSHV (`wsjtx_log.adi`), Logger32, UcxLog, qualsiasi esportazione | percorso del file `.adi` / `.adx` |
| Cabrillo | log dei contest | percorso del file `.log` / `.cbr` |
| SQLite | Log4OM 2 (conferme LoTW/QSL da `qsoconfirmations`), Log4OM 1, N1MM Logger+ (`.s3db`), KLog, MacLoggerDX | percorso del file |
| Access (solo Windows) | DXLab DXKeeper, N3FJP ACLog, Swisslog, HRD Logbook | percorso del file `.mdb` / `.accdb` (serve il driver Microsoft Access) |
| MySQL / MariaDB | CQRLOG, HRD Logbook, Log4OM su MySQL | `mysql: server=…;database=…;user=…;password=…` |
| Wavelog / Cloudlog | log web | `wavelog: https://indirizzo CHIAVE_API ID_STAZIONE` |
| QRZ Logbook | logbook di QRZ.com (abbonamento) | `qrz: CHIAVE_API` |

I file si rileggono quando cambiano, i log in rete al più ogni 30 minuti. I file degli altri programmi non vengono mai modificati: i database si copiano nella cartella `Dati` e si legge la copia. Nei database la tabella e le colonne del log si riconoscono dai nomi, così la lettura regge alle varie versioni dei programmi. Password e chiavi restano solo in `YA-GT.ini`.

## Propagazione (sperimentale)

Linguetta accanto alla mappa. Si clicca un fumetto (o si scrive un locatore in alto) e YA-GT calcola la previsione verso quella stazione con il **motore VOACAP**, portato in C# da DVOACAP di Alex Shovkoplyas VE3NEA (licenza MIT) e verificato sul suo caso di prova Tangeri-Belgrado: 240 previsioni su 240 uguali a quelle di DVOACAP (SNR e affidabilità alla cifra stampata), che a sua volta riproduce l'uscita di VOACAP.

- **Tabella 24 ore UTC × bande** da 160 a 10 m: il colore è l'affidabilità (sotto il 10% la cella resta vuota), il numero l'SNR mediano in 2500 Hz come in WSJT-X; colonna della MUF del circuito e della **banda migliore** ora per ora; l'ora attuale è riquadrata. Al passaggio del mouse: affidabilità, SNR con i decili, MUFday, modo (es. 2F2), angolo di partenza.
- **Via corta o lunga** (SP/LP), **io trasmetto o io ricevo**, modo con l'SNR richiesto (FT8 -21, FT4 -17, CW -15, SSB +3 dB, modificabile), potenza, rumore del luogo (industriale, residenziale, rurale, isolato).
- **Indice solare del giorno**: eSSN di prop.kc2g.com (se non risponde, SSN previsto del NOAA; oppure valore manuale) e Kp del NOAA: con Kp ≥ 5 su percorsi ad alte latitudini magnetiche compare un avviso.
- **Previsto contro ascoltato**: gli spot dell'ultima ora (chi mi sente, chi sento io) si confrontano con la previsione per lo stesso percorso; la differenza media per banda corregge le ore vicine all'adesso (punto blu/rosso nelle celle) e si contano gli spot arrivati su percorsi che il modello dava chiusi. Riga **Previsti aperti**: quanti di quegli spot il modello dava aperti (affidabilità almeno 50%), con lo scarto medio in valore assoluto nel fumetto; ogni ora i conti per banda vanno in `Dati/verifica-previsione.csv`, per tarare la correzione.
- **La mia antenna**: antenne pronte (dipolo, V invertita, verticale λ/4 e 5/8 λ, Yagi da 2 a 6 elementi, Moxon, quad, delta loop) all'altezza data, calcolate sul suolo scelto (mare, buono, medio, scarso) con l'immagine e i coefficienti di Fresnel; le Yagi hanno le correnti del metodo delle impedenze mutue (progetti ottimizzati, 6,6-12,0 dBi in spazio libero), Moxon, quad e delta sono modelli semplificati. Oppure **le antenne di VOACAP già dentro YA-GT**: le 71 antenne delle cartelle `default` e `samples` di `itshfbc/antennas` di voacapl (cortine CCIR HR e TR, rombiche, log-periodiche, verticali, dipoli, Yagi, V inclinate, L rovesciate e le altre ITSA-1 e ITS-78), calcolate con le routine d'antenna di voacapl stesso per ogni MHz da 2 a 30, ogni 10 gradi di azimut e ogni grado di elevazione (le due di tipo 90 e 99, modelli esterni Harris, mancano). Oppure un file d'antenna nel formato VOACAP (tipo 11 guadagno per elevazione, 13 per azimut ed elevazione, 14 per frequenza ed elevazione), gli stessi di VOACAP, voacapl e HamCAP, o l'isotropa. Antenna rotativa o direzione fissa. **Per banda…**: un'antenna diversa per ogni banda (es. verticale sui 160-80 m, dipolo sui 40 m, Yagi sui 20-10 m). In testa alla tabella il primo lobo per banda verso la stazione.
- **Terreno reale** (casella): gli angoli di partenza si calcolano dalla posizione vera dell'antenna con il metodo di YA-NEC alla HFTA (raggio diretto con diffrazione sui crinali, riflessioni su ogni tratto del profilo, mare e terra) sul profilo di 5 km verso la stazione preso dal modello **Copernicus GLO-30**; vale per le antenne orizzontali scelte (il loro diagramma vero nel piano verso la stazione); le verticali restano sul suolo piatto; locatore preciso dell'antenna (8-10 caratteri). Le mattonelle si scaricano al primo uso in `Dati/dem/copernicus`; dove non esistono (mare aperto) il profilo è mare. In testa alla tabella: quota della base, orizzonte e primo lobo per banda; nel fumetto delle celle il guadagno all'angolo di VOACAP. GLO-30 è un modello di superficie: comprende edifici e alberi.
- **Esporta per voacapl**: scrive `voacapx.dat` (schede di VOACAP, da mettere in `itshfbc/run` e lanciare con `voacapl ~/itshfbc`) e lo stesso circuito in formato `.voa` di VOACAP per Windows, per confrontare le previsioni.
- **Limiti**: è la mediana mensile del modello; non prevede Es, scatter, aurora, TEP, il miglioramento in greyline né le tempeste del momento.

## Tropo

Linguetta accanto alla Propagazione, fatta come la linguetta Previsioni di [LIVETROPOVHF](https://github.com/ic8tem/LIVETROPOVHF) e con lo stesso motore. Ha una **mappa propria con la previsione tropo sovrapposta** (previsione propria GFS, mappe Hepburn e F5LEN, spot da 144 MHz in su, griglia; valori della previsione sotto il mouse; «Calcola la zona visibile» per averla dove serve), il **percorso** verso il corrispondente scelto con un clic sulla mappa e una **barra con l'andamento lungo il percorso nelle prossime 72 ore** (clic su una casella = ora della mappa). Per il calcolo del segnale si scrive il locatore del corrispondente (o si prende dalla stazione cliccata sulla mappa), la banda e le due stazioni (altezza dell'antenna dal suolo, boom della yagi DL6WU, cavo, potenza, cifra di rumore) e YA-GT calcola il segnale all'ora scelta col cursore «Ora» degli strati tropo: profili verticali GFS lungo il percorso, terreno Copernicus GLO-30, diffrazione, troposcatter (P.617, TN101), condotti, P.452 e rumore (P.372), con l'SNR in SSB, CW e FT8. I dati scaricati stanno in `Dati/Tropo`. Le previsioni sono indicazioni, non garanzie. Idea di IC8FAX.

## Base comune dei programmi IC8TEM

- **Impostazioni**: `YA-GT.ini` conserva le voci che YA-GT non conosce; al salvataggio si rilegge il file e si scrivono solo le chiavi cambiate, così due copie aperte insieme non si cancellano a vicenda; la scrittura passa da un file temporaneo.
- **Aggiornamenti**: se GitHub non risponde il controllo automatico tace e riprova dopo un'ora; le versioni si confrontano anche con rc, beta e numero di collaudo; le compilazioni fatte a mano non controllano da sole; l'avviso del controllo automatico non prende la tastiera e Invio vale «Più tardi»; *Controlla adesso* lo porta davanti. Nel titolo e nell'About la versione esatta (le compilazioni di prova hanno `-collaudo.N`).
- **Collegamenti**: nella barra in basso PSKReporter, RBN e cluster con ● o ○ e, se non arrivano dati, l'ora dell'ultimo dato e l'errore; pulsante **Riconnetti**; da soli si riprovano ogni 5 secondi; mai finestre per gli errori di rete.
- **Schermi piccoli**: finestre e impostazioni che stanno in 1366×768 e scorrono; nella versione per Windows 7 la rotella cambia tendine e cursori solo col mouse sopra, scorrendo un pannello non si cambia niente per sbaglio.

## Aspetto

Stile di YA-NEC: carattere **Inter** (incluso nel programma, anche nella versione per Windows 7) a 8 punti; il cursore **Grandezza** in alto porta interfaccia e scritte della mappa dall'80 al 150 % e si salva in `YA-GT.ini`.

## Aggiornamento automatico

Come YA-NEC, YA-GT controlla ogni 3 minuti se su GitHub c'è una versione nuova; se c'è, scarica il pacchetto della tua piattaforma e ne controlla l'impronta SHA-256 e la firma digitale. Su Windows è il setup: YA-GT chiede se installarlo, si chiude, il setup gira in silenzio nella stessa cartella e riapre YA-GT (dalla 1.2.1; il programma non sostituisce più da sé il proprio eseguibile, cosa che alcuni antivirus come Avira bloccavano). Su Linux è il pacchetto portatile, che si installa da sé e parte al prossimo avvio. Non vengono mai toccati `YA-GT.ini`, `CALL3.TXT` e la cartella `Dati`; la versione precedente resta in `Dati/aggiornamenti`. Si spegne in *Impostazioni*.

## Installazione

- **Windows 10 e 11**: `YA-GT-…-windows-x64-setup.exe` (installa in `C:\YA-GT`) oppure lo zip portatile.
- **Linux** x86_64 e aarch64: archivio `tar.gz` con .NET incluso; si estrae e si avvia `YA-GT/YA-GT`. Il database di QLog si cerca in `~/.local/share/hamradio/QLog/qlog.db`.
- **Debian, Ubuntu, Mint, Raspberry Pi OS a 64 bit**: `sudo apt install ./ya-gt_…_amd64.deb` (o `_arm64.deb`).
- **Arch Linux, Manjaro, EndeavourOS** (x86_64 e aarch64): `sudo pacman -U ya-gt-…-1-x86_64.pkg.tar.zst`; si avvia dal menu o con `ya-gt`. Il programma sta in `/opt/YA-GT`, impostazioni e dati in `/opt/YA-GT/data`; si aggiorna installando il pacchetto nuovo (YA-GT avvisa quando esce).
- **Fedora, openSUSE** (x86_64, aarch64, armv7hl): `sudo dnf install ./ya-gt-….x86_64.rpm` o `sudo zypper install --allow-unsigned-rpm ./ya-gt-….x86_64.rpm`.
- **Slackware** (x86_64 e aarch64): `installpkg ya-gt-…-1_ic8tem.txz`.
- **Altri Linux** (x86_64 e aarch64): `YA-GT-…-x86_64.AppImage`; al primo avvio il programma si copia in `~/YA-GT`, dove restano anche impostazioni e dati.
- **Alpine Linux** (x86_64 e aarch64): `YA-GT-…-alpine-x64.tar.gz` o `-alpine-arm64.tar.gz`.
- **Raspberry Pi OS a 32 bit** (ARMv7): `_armhf.deb` o `-linux-armv7l.tar.gz`.
- **Windows a 32 bit e Windows ARM**: `-windows-x86-…` e `-windows-arm64-…` (setup o zip portatile).
- **Linux con Flatpak** (Mint, Fedora, Steam Deck…, x86_64): `YA-GT-…-linux-x86_64.flatpak`, si installa con `flatpak install --user ./YA-GT-…-linux-x86_64.flatpak` e si aggiorna installando il pacchetto nuovo (YA-GT avvisa quando esce). Impostazioni e dati in `~/.var/app/io.github.ic8tem.YA_GT/data/YA-GT`.
- **Mac** (macOS 14 Sonoma o più recente; Apple Silicon M1-M4 o Intel): `YA-GT-…-mac-apple-silicon.dmg` o `-mac-intel.dmg`, si apre e si fa doppio clic su *Installa YA-GT.command* (installa in `~/YA-GT` e toglie il blocco di "scaricato da Internet"); oppure con Homebrew `brew tap ic8tem/tap`, `brew trust --cask ic8tem/tap/ya-gt`, `brew install --cask ic8tem/tap/ya-gt` (installa in `/Applications/YA-GT`; il programma non è notarizzato da Apple: al primo avvio *Impostazioni di Sistema › Privacy e sicurezza › Apri comunque*). `YA-GT.ini` e la cartella `Dati` stanno accanto a `YA-GT.app`; quando esce una versione nuova YA-GT avvisa e la si installa nello stesso modo.
- **winget, Scoop, Chocolatey** (Windows 10/11): a ogni versione la Release contiene le descrizioni pronte (`…-gestori-winget-scoop-chocolatey.zip`); finché non sono accettate nei registri si usa il setup.
- **Windows 7 SP1 e 8.1**: pacchetti `-windows7-x64-` o `-windows7-x86-` (setup o zip), per Microsoft .NET Framework 4.8; la mappa e le funzioni sono le stesse, la finestra è in WinForms.

Tutti i dati restano accanto al programma (`YA-GT.ini`, `CALL3.TXT`, cartella `Dati`): **niente in AppData**.

## Licenza

GNU GPL versione 3 (come LIVETROPOVHF e YA-NEC, da cui riprende codice). Copyright © 2026 Costantino Cerrotta IC8TEM.

## Riconoscimenti

PSKReporter (Philip Gladstone N1DQ) · Reverse Beacon Network · cluster DM4X · DXMAPS (EA6VQ) · prop.kc2g.com (Andrew Rodland KC2G) · NOAA SWPC (OVATION Prime, SSN, Kp) · DVOACAP (Alex Shovkoplyas VE3NEA, MIT, licenza in `licenses/DVOACAP-MIT.txt`) · VOACAP (NTIA/ITS) e voacapl (Jim Watson M0DNS) · ARRL LoTW · QLog (Ladislav Foldyna OK1MLG) · Log4OM (Daniele Pistollato IW3HMH) · protocollo UDP di WSJT-X (K1JT e WSJT Development Group), JTDX, MSHV (LZ2HV) · CALL3.TXT: WSJT-X Improved (DG2YCB), W7GJ, JTDX, MSHV-IC8TEM, LIVETROPOVHF · G7VRD · cty.dat (AD1C) · Natural Earth · carattere Inter (SIL OFL 1.1) · Avalonia UI, MQTTnet, Microsoft.Data.Sqlite. Codice ripreso da LIVETROPOVHF e LoTW Grid Map v2 (IC8TEM). Strati tropo e linguetta Tropo: motore di LIVETROPOVHF, mappe tropo di W. R. Hepburn e F5LEN, NOAA GFS e Open-Meteo, ECMWF ERA5 (Copernicus, CC BY 4.0), NTIA/ITS ITM, ITU-R P.452, P.617, P.453, NBS TN101. Call area: Natural Earth admin-1. **Grazie a IC8FAX** (idee degli strati tropo e delle call area) e **a Paolo IK6BFH** (banda «Auto» e colore della banda sui fumetti). Idee della base comune dei programmi IC8TEM (impostazioni, aggiornamenti, errori di rete, riconnessione, schermi piccoli) da [JTDX-VU](https://github.com/vu2cpl/jtdx-vu) e [MSHV per macOS](https://github.com/vu2cpl/mshv-macos-port) di Manoj Kumar R **VU2CPL** (GPLv3): sono idee, il codice è scritto da capo.

---

<a id="english"></a>
## English

YA-GT shows on a world map who hears your callsign and who you hear, with a **clearly visible SNR bubble** for every station, together with your LoTW, QLog and other station-log QSOs, your UDP decodes, the greyline, KC2G propagation and NOAA aurora. **Every feature is a map layer** that can be switched on or off.

Interface in **38 languages** (the same as all IC8TEM programs): the system language on first start, then choose it in *Settings > Language*.

By **Costantino Cerrotta • IC8TEM** — ccerrotta@gmail.com · ic8tem@gmail.com · [qrz.com/db/ic8tem](https://www.qrz.com/db/ic8tem) · [ko-fi.com/ic8tem](https://ko-fi.com/ic8tem)

- **Start window**: callsign and 6-character locator (centre of the azimuthal map, distance and bearing of every spot).
- **Map**: Mercator or azimuthal equidistant centred on your locator; wheel zoom, drag to pan, double click for the whole view; hover a bubble for details. **Data refresh** drop-down: 1, 3, 5, 10, 15 or 30 minutes.
- **Layers**: heard me (rectangular SNR bubbles, blue border) · I heard (purple border) · my UDP decodes (oval thought bubble, a different shape) · great-circle paths · Maidenhead grid · greyline · KC2G MUF/foF2 · NOAA aurora (OVATION) · LoTW squares · QSOs from QLog and other logs.
- **Sources**: PSKReporter MQTT (plus last-hour HTTP history), Reverse Beacon Network (ports 7000/7001), DM4X telnet cluster `dm4x.ddns.net:8500`, second telnet cluster DXMAPS `dxmaps.com:7300` with switchable skimmer network, WSJT-X UDP protocol with **two-way UDP relay** to one or more `host:port` targets: packets pass unchanged (logged QSOs included, so QLog logs the QSO itself) and replies go back to the digital-mode program.
- **Station positions**: the bundled ~18 MB **CALL3.TXT** (LIVETROPOVHF merged with the MSHV-IC8TEM locator databases), one universal file; web corrections are written into it; automatic look-ups (G7VRD) every 6 hours; cty.dat country position as a last resort.
- **LoTW** (from LoTW Grid Map v2): orange = worked, green = LoTW confirmed, blue = QSL only, grey = confirmed on **each** of 80, 40, 30, 20, 17, 15, 12 and 10 m (60 m excluded); groups All, HF 80-10 m, VHF, UHF and single bands. The password is never stored.
- **QLog**: reads a copy of `qlog.db` (table `contacts`), never modifies QLog's file.
- **UDP check**: reads and, on request, fixes the UDP settings of WSJT-X, JTDX, MSHV, MadModem, Aurora, N1MM Logger+, CQRLOG and QLog (only when they are closed, after a backup copy); also at start-up.
- **Other station logs**: ADIF/ADX (WSJT-X, JTDX, MSHV, Logger32…), Cabrillo, SQLite (Log4OM 2/1, N1MM Logger+, KLog, MacLoggerDX), Access on Windows (DXKeeper, ACLog, Swisslog, HRD), MySQL/MariaDB (CQRLOG, HRD), Wavelog/Cloudlog and QRZ Logbook APIs. Other programs' files are never modified: databases are read from a copy.
- **Propagation (experimental) tab**: click a bubble (or type a locator) for a **VOACAP** forecast to that station, using a C# port of VE3NEA's DVOACAP (MIT), checked against its test cases. 24 UTC hours × 160-10 m bands (colour = reliability, number = median SNR in 2500 Hz), circuit MUF, best band per hour; short or long path, I transmit or I receive, mode with required SNR, power, local noise; daily eSSN from KC2G (NOAA predicted SSN or manual as fallback) and NOAA Kp; **forecast vs heard**: last-hour spots correct the hours around now; your antenna from ready-made models (dipole, inverted V, λ/4 and 5/8 λ verticals, 2-6 element Yagis with mutual-impedance currents, Moxon, quad, delta loop) over the chosen ground, VOACAP antenna files (types 11, 13, 14), one antenna per band, or **on the real terrain** (YA-NEC's HFTA-style calculation on a Copernicus GLO-30 profile toward the station); **export for voacapl** (`voacapx.dat`) and VOACAP for Windows (`.voa`), with your antenna as a type 14 file (`ya-gt.ant`). Monthly median model: no Es, scatter, aurora, TEP, greyline enhancement or current storms.
- **Call areas layer** (idea by IC8FAX): numbered call areas of every country that has them (W1…W0, VE1…, JA1…JA0, VK1…VK8, I0…I9, EA1…EA9, PY1…PY9, UA1…UA0, BY1…BY0, XE1…XE3, ZL1…ZL4, G/GM/GW/GI) with dashed boundaries, and the main prefix of every other DXCC entity.
- **VHF/UHF tropo layers from LIVETROPOVHF** (idea by IC8FAX): own tropo forecast from GFS vertical profiles (estimated gain in dB) around your station, Hepburn and F5LEN maps, spots from 144 MHz up of all stations seen on the clusters; 144-2320 MHz, up to 3 days ahead. **Tropo tab**: signal between you and another station with LIVETROPOVHF's engine (GFS profiles along the path, Copernicus GLO-30 terrain, diffraction, troposcatter, ducts, noise). Thanks to IC8FAX and to Paolo IK6BFH for their ideas.
- **Automatic updates** from GitHub every 3 minutes (signed packages; YA-GT.ini, CALL3.TXT and Dati are never touched).
- **Install**: Windows 10/11 setup or portable zip; Linux x86_64/aarch64 tar.gz, `.deb` for Debian/Ubuntu/Mint/Raspberry Pi OS 64-bit (`sudo apt install ./ya-gt_…_amd64.deb`), Arch Linux package (`sudo pacman -U ya-gt-…-1-x86_64.pkg.tar.zst`) or Flatpak bundle (`flatpak install --user ./YA-GT-…-linux-x86_64.flatpak`); Mac (macOS 14+, Apple Silicon or Intel) dmg/zip or Homebrew `brew install --cask ic8tem/tap/ya-gt`; Windows 7 SP1/8.1 packages for .NET Framework 4.8. All data stays next to the program, nothing in AppData.

Credits as listed above.
