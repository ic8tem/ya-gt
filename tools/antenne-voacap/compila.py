#!/usr/bin/env python3
# Compila le parti di voacapl che servono a "tabella" senza autotools: stessi file e stesse opzioni dei Makefile.am di voacapl,
# una libreria statica per cartella e il collegamento nell'ordine di voacapl (voacapw, hfmufesw, voa_lib, wp10dwin, modules).
# Uso: compila.py <cartella src di voacapl> <tabella.f90> <cartella di lavoro>
import os, re, subprocess, sys
src, driver, work = sys.argv[1], os.path.abspath(sys.argv[2]), sys.argv[3]
os.makedirs(work, exist_ok=True)
FF = ['-w', '-fno-backslash', '-ffixed-line-length-none', '-fno-sign-zero', '-cpp', '-I', work, '-J', work]
def sources(d, var):
    t = open(os.path.join(src, d, 'Makefile.am')).read()
    m = re.search(var + r'_SOURCES\s*=\s*((?:.*\\\n)*.*)', t)
    return [f for f in m.group(1).replace('\\', ' ').split() if f.endswith(('.for', '.f95', '.f90'))]
def run(cmd):
    r = subprocess.run(cmd, cwd=work, capture_output=True, text=True)
    if r.returncode != 0: print(' '.join(cmd)); print(r.stdout[-3000:], r.stderr[-3000:]); sys.exit(1)
def lib(d, var, name):
    objs = []
    for f in sources(d, var):
        o = os.path.join(work, d + '_' + os.path.splitext(f)[0] + '.o')
        extra = ['-DVERSION="0.0.0"'] if d == 'modules' else []
        run(['gfortran', '-c'] + FF + extra + [os.path.join(src, d, f), '-o', o])
        objs.append(o)
    if name:
        a = os.path.join(work, name)
        run(['ar', 'rcs', a] + objs)
        return a
    return objs
mods = lib('modules', 'libmodules_a', 'libmodules.a')
voa = lib('voa_lib', 'libvoa_a', 'libvoa.a')
wp = lib('wp10dwin', 'libwp10dwin_a', 'libwp10dwin.a')
hf = lib('hfmufesw', 'libhfmufesw_a', 'libhfmufesw.a')
main = [o for o in lib('voacapw', 'voacapl', None) if not o.endswith('voacapw_voacapw.o')]
run(['gfortran'] + FF + ['-O1', driver] + main + [hf, voa, wp, mods, '-o', os.path.join(work, 'tabella')])
print('tabella compilata in', work)
