#!/usr/bin/env python3
"""Genera src/YaGt.Core/Assets/callarea.txt: call area dei paesi con zone numerate.
Dati: Natural Earth 10m admin-1 (pubblico dominio). Uso: genera.py ne_10m_admin_1_states_provinces.geojson uscita.txt
Righe: A;etichetta;lat;lon (etichetta della zona) e L;lon,lat;lon,lat;... (confine interno tra zone dello stesso paese)."""
import json, sys
from shapely.geometry import shape, LineString, MultiLineString
from shapely.ops import unary_union, linemerge

def g(d, a):  # gruppi "etichetta: codici"
    for lab, codes in d.items():
        for c in codes.split(): a[c] = lab

M = {}
g({"W1": "US-ME US-NH US-VT US-MA US-RI US-CT", "W2": "US-NY US-NJ", "W3": "US-PA US-DE US-MD US-DC",
   "W4": "US-VA US-NC US-SC US-GA US-FL US-AL US-TN US-KY", "W5": "US-MS US-LA US-AR US-OK US-TX US-NM",
   "W6": "US-CA", "W7": "US-WA US-OR US-ID US-MT US-WY US-NV US-UT US-AZ", "W8": "US-MI US-OH US-WV",
   "W9": "US-WI US-IL US-IN", "W0": "US-ND US-SD US-NE US-KS US-MN US-IA US-MO US-CO"}, M)
g({"VE1": "CA-NS", "VE2": "CA-QC", "VE3": "CA-ON", "VE4": "CA-MB", "VE5": "CA-SK", "VE6": "CA-AB", "VE7": "CA-BC",
   "VE8": "CA-NT", "VY0": "CA-NU", "VY1": "CA-YT", "VY2": "CA-PE", "VO1": "CA-NL", "VE9": "CA-NB"}, M)
j = lambda *n: " ".join("JP-%02d" % x for x in n)
g({"JA1": j(8, 9, 10, 11, 12, 13, 14, 19), "JA2": j(21, 22, 23, 24), "JA3": j(25, 26, 27, 28, 29, 30),
   "JA4": j(31, 32, 33, 34, 35), "JA5": j(36, 37, 38, 39), "JA6": j(40, 41, 42, 43, 44, 45, 46, 47),
   "JA7": j(2, 3, 4, 5, 6, 7), "JA8": j(1), "JA9": j(16, 17, 18), "JA0": j(15, 20)}, M)
g({"VK1": "AU-ACT", "VK2": "AU-NSW", "VK3": "AU-VIC", "VK4": "AU-QLD", "VK5": "AU-SA", "VK6": "AU-WA", "VK7": "AU-TAS", "VK8": "AU-NT"}, M)
g({"PY1": "BR-RJ BR-ES", "PY2": "BR-SP BR-GO BR-DF BR-TO", "PY3": "BR-RS", "PY4": "BR-MG", "PY5": "BR-PR BR-SC", "PY6": "BR-BA BR-SE",
   "PY7": "BR-PE BR-AL BR-PB BR-RN BR-CE", "PY8": "BR-PI BR-MA BR-PA BR-AP BR-RR BR-AM BR-RO BR-AC", "PY9": "BR-MT BR-MS"}, M)
g({"UA1": "RU-LEN RU-SPE RU-KR RU-MUR RU-ARK RU-NEN RU-VLG RU-NGR RU-PSK", "UA2": "RU-KGD",
   "UA3": "RU-MOS RU-MOW RU-TVE RU-SMO RU-BRY RU-KLU RU-TUL RU-RYA RU-VLA RU-IVA RU-YAR RU-KOS RU-ORL RU-KRS RU-BEL RU-VOR RU-LIP RU-TAM RU-NIZ",
   "UA4": "RU-KIR RU-ME RU-CU RU-TA RU-UD RU-MO RU-PNZ RU-ULY RU-SAM RU-SAR RU-VGG",
   "UA6": "RU-KDA RU-AD RU-ROS RU-STA RU-KB RU-KC RU-SE RU-IN RU-CE RU-DA RU-KL RU-AST",
   "UA9": "RU-KO RU-PER RU-SVE RU-CHE RU-KGN RU-TYU RU-KHM RU-YAN RU-BA RU-ORE RU-OMS RU-NVS RU-TOM RU-KEM RU-ALT RU-AL",
   "UA0": "RU-KYA RU-KK RU-TY RU-IRK RU-BU RU-ZAB RU-SA RU-AMU RU-KHA RU-PRI RU-SAK RU-MAG RU-KAM RU-CHU RU-YEV"}, M)
g({"BY1": "CN-BJ", "BY2": "CN-HL CN-JL CN-LN", "BY3": "CN-TJ CN-NM CN-HE CN-SX", "BY4": "CN-SH CN-SD CN-JS", "BY5": "CN-ZJ CN-JX CN-FJ",
   "BY6": "CN-AH CN-HA CN-HB", "BY7": "CN-HN CN-GD CN-GX CN-HI", "BY8": "CN-SC CN-CQ CN-GZ CN-YN", "BY9": "CN-SN CN-GS CN-NX CN-QH", "BY0": "CN-XJ CN-XZ"}, M)
g({"XE1": "MX-DIF MX-MEX MX-MOR MX-PUE MX-TLA MX-HID MX-QUE MX-GUA MX-MIC MX-JAL MX-COL MX-NAY MX-GRO",
   "XE2": "MX-BCN MX-BCS MX-SON MX-CHH MX-COA MX-NLE MX-TAM MX-SIN MX-DUR MX-ZAC MX-SLP MX-AGU",
   "XE3": "MX-VER MX-TAB MX-CAM MX-YUC MX-ROO MX-CHP MX-OAX"}, M)
g({"ZL1": "NZ-NTL NZ-AUK NZ-WKO NZ-BOP NZ-GIS", "ZL2": "NZ-HKB NZ-TKI NZ-MWT NZ-WGN NZ-NSN NZ-TAS NZ-MBH",
   "ZL3": "NZ-CAN NZ-WTC", "ZL4": "NZ-OTA NZ-STL"}, M)
# per regione (Italia, Spagna) o per nazione costitutiva (Regno Unito)
REG = {"IT": {"Piemonte": "I1", "Liguria": "I1", "Valle d'Aosta": "IX1", "Lombardia": "I2", "Veneto": "I3", "Friuli-Venezia Giulia": "IV3",
              "Trentino-Alto Adige": "IN3", "Emilia-Romagna": "I4", "Toscana": "I5", "Marche": "I6", "Abruzzo": "I6", "Apulia": "I7",
              "Basilicata": "I7", "Campania": "I8", "Calabria": "I8", "Molise": "I8", "Lazio": "I0", "Umbria": "I0", "Sardegna": "IS0", "Sicily": "IT9"},
       "ES": {"Galicia": "EA1", "Asturias": "EA1", "Cantabria": "EA1", "Castilla y León": "EA1", "País Vasco": "EA2", "Foral de Navarra": "EA2",
              "La Rioja": "EA2", "Aragón": "EA2", "Cataluña": "EA3", "Madrid": "EA4", "Castilla-La Mancha": "EA4", "Extremadura": "EA4",
              "Valenciana": "EA5", "Murcia": "EA5", "Islas Baleares": "EA6", "Andalucía": "EA7", "Canary Is.": "EA8", "Ceuta": "EA9", "Melilla": "EA9"}}
GB = {"England": "G", "Scotland": "GM", "Wales": "GW", "Northern Ireland": "GI"}

def area(p):
    cc = p.get("iso_a2")
    if cc in REG: return cc, REG[cc].get(p.get("region"))
    if cc == "GB": return cc, GB.get(p.get("geonunit"))
    return cc, M.get(p.get("iso_3166_2"))

feats = json.load(open(sys.argv[1]))["features"]
by = {}
for f in feats:
    cc, a = area(f["properties"])
    if not a or f["geometry"] is None: continue
    by.setdefault(cc, {}).setdefault(a, []).append(shape(f["geometry"]).buffer(0))

def pts(ls):
    return ";".join("%.2f,%.2f" % (x, y) for x, y in ls.coords)

out = []
for cc, areas in sorted(by.items()):
    polys = {a: unary_union(v) for a, v in areas.items()}
    for a, p in sorted(polys.items()):
        big = max(getattr(p, "geoms", [p]), key=lambda q: q.area)
        c = big.representative_point()
        out.append("A;%s;%.2f;%.2f" % (a, c.y, c.x))
    whole = unary_union(list(polys.values()))
    edge = whole.boundary.buffer(0.02)
    inner = unary_union([p.boundary for p in polys.values()]).difference(edge)
    inner = linemerge(inner) if not inner.is_empty else inner
    for ls in getattr(inner, "geoms", [inner]):
        if ls.is_empty or ls.geom_type != "LineString": continue
        ls = ls.simplify(0.03)
        if ls.length < 0.15: continue
        out.append("L;" + pts(ls))
open(sys.argv[2], "w").write("\n".join(out) + "\n")
print(len([o for o in out if o[0] == "A"]), "zone,", len([o for o in out if o[0] == "L"]), "linee")
