#!/usr/bin/env python3
# YA-GT - raccoglie le tabelle prodotte da "tabella" per tutte le antenne di VOACAP e scrive voacap-antenne.gz:
#   "YAGTANT1", numero di antenne (int32), poi per ogni antenna: nome (percorso in antennas), descrizione (prima riga del file),
#   tipo (int32) e 30 frequenze (1..30 MHz; la 1 copia la 2) x [efficienza float32, 36 azimut x 91 elevazioni int16 in 0,1 dB].
# Uso: genera.py <cartella itshfbc> <eseguibile tabella> <uscita .gz>
import gzip, os, struct, subprocess, sys
root, exe, out = sys.argv[1], sys.argv[2], sys.argv[3]
ants = []
base = os.path.join(root, 'antennas')
for sub in ('default', 'samples'):
    for f in sorted(os.listdir(os.path.join(base, sub))):
        rel = sub + '/' + f
        lines = open(os.path.join(base, rel), encoding='latin-1').read().splitlines()
        if len(lines) < 3: continue
        desc = lines[0].strip()
        try: typ = int(float(lines[3].split()[0]))
        except Exception: continue
        if typ >= 90:
            print('salto', rel, '(tipo', typ, ': modelli Harris esterni)'); continue
        try:
            r = subprocess.run([exe, root, rel], capture_output=True, text=True, timeout=600)
        except subprocess.TimeoutExpired:
            print('tempo scaduto', rel); continue
        freqs = {}
        cur = None
        for ln in r.stdout.splitlines():
            ln = ln.strip()
            if not ln: continue
            if ln.startswith('F'):
                p = ln[1:].split(); cur = int(p[0]); freqs[cur] = [float(p[1]), []]
            elif cur is not None:
                freqs[cur][1].append([float(x) for x in ln.split()])
        ok = len(freqs) == 29 and all(len(v[1]) == 36 and all(len(row) == 91 for row in v[1]) for v in freqs.values())
        if not ok:
            print('NON riuscita', rel, r.returncode, r.stderr[-300:], r.stdout[-300:]); continue
        freqs[1] = freqs[2]
        mx = max(max(max(row) for row in v[1]) for v in freqs.values())
        print('%-22s tipo %2d  max %6.2f dBi  %s' % (rel, typ, mx, desc[:50]))
        ants.append((rel, desc, typ, freqs))
buf = bytearray(b'YAGTANT1')
buf += struct.pack('<i', len(ants))
for rel, desc, typ, freqs in ants:
    for s in (rel, desc):
        b = s.encode('utf-8'); buf += struct.pack('<i', len(b)) + b
    buf += struct.pack('<i', typ)
    for f in range(1, 31):
        eff, rows = freqs[f]
        buf += struct.pack('<f', eff)
        for row in rows:
            buf += struct.pack('<91h', *[max(-32000, min(32000, int(round(g * 10)))) for g in row])
with gzip.open(out, 'wb', 9) as z: z.write(bytes(buf))
print(len(ants), 'antenne,', os.path.getsize(out), 'byte compressi')
