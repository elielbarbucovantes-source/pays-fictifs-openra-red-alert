#!/usr/bin/env python3
"""Rapport comparatif unités / factions à partir de la base ~/pays-fictifs-parties.

Sources :
- parties de type "combat" : lignes COMBAT|idx|A|nA|B|nB|mode|domaine|vainqueur|survA|survB|valA0|valB0|valA1|valB1|ticks
- parties "multi"/"solo" : lignes BILAN t=… joueur=… faction=… ia=… gagne=… armee=… | type=n …
Usage : analyse_equilibrage.py [catalogue.json] > rapport.md
"""
import json, os, re, sys, glob, collections
R = os.path.expanduser('~/pays-fictifs-parties')
CAT = sys.argv[1] if len(sys.argv) > 1 else R + '/outils/catalogue-equilibrage.json'
cat = {x['actor']: x for x in json.load(open(CAT)) if 'actor' in x}
pf = json.load(open(R + '/outils/unites-par-faction.json'))
F = ['elielistan', 'rubenie', 'australouis', 'ananthanie', 'fetichistan']
own = collections.defaultdict(list)
for f, us in pf.items():
    for u in us: own[u].append(f)
cost = lambda u: cat.get(u, {}).get('cost', 0)
nom = lambda u: (cat.get(u, {}).get('nom') or u)

# ---------------- combats ----------------
S = collections.defaultdict(lambda: collections.Counter())
combats = []
for log in glob.glob(R + '/parties/*combat*/client-*.log'):
    for l in open(log, errors='replace'):
        if 'COMBAT|' not in l: continue
        p = l.strip().split('COMBAT|', 1)[1].split('|')
        if len(p) < 15: continue
        idx, a, na, b, nb, mode, dom, g, sa, sb, _, _, va1, vb1, t = p[:15]
        na, nb, va1, vb1 = int(na), int(nb), int(va1), int(vb1)
        va0, vb0 = cost(a) * na, cost(b) * nb
        combats.append(dict(a=a, b=b, na=na, nb=nb, mode=mode, dom=dom, g=g, va0=va0, vb0=vb0, va1=va1, vb1=vb1))
for c in combats:
    for side, u, other, v0, v1, ov0, ov1 in (('A', c['a'], c['b'], c['va0'], c['va1'], c['vb0'], c['vb1']),
                                             ('B', c['b'], c['a'], c['vb0'], c['vb1'], c['va0'], c['va1'])):
        m = c['mode'] if c['mode'] in ('egal', 'cout_egal', 'train') else ('sous_nombre' if side == 'A' else 'surnombre')
        s = S[u]
        s[m + '_n'] += 1
        res = 'v' if c['g'] == side else ('d' if c['g'] in ('A', 'B') else 'n')
        s[m + '_' + res] += 1
        s['detruit'] += max(0, ov0 - ov1); s['perdu'] += max(0, v0 - v1)
def taux(s, m):
    n = s[m + '_n']
    if not n: return None
    return 100 * (s[m + '_v'] + 0.5 * (n - s[m + '_v'] - s[m + '_d'])) / n
def eff(s):
    return s['detruit'] / s['perdu'] if s['perdu'] else (float('inf') if s['detruit'] else None)
f1 = lambda x: '–' if x is None else ('∞' if x == float('inf') else f'{x:.0f}')
f2 = lambda x: '–' if x is None else ('∞' if x == float('inf') else f'{x:.2f}')

out = []
P = out.append
P('# Comparatif d\'équilibrage — Pays fictifs\n')
P(f'Généré automatiquement par `outils/analyse_equilibrage.py` à partir de la base `~/pays-fictifs-parties` '
  f'({len(combats)} combats d\'unités, {len(set(u for c in combats for u in (c["a"], c["b"])))} types d\'unités engagés).\n')
P('**Lecture.** *Égal* : même nombre d\'unités de chaque côté (5 contre 5, 3 contre 3 au-delà de 1 600 $). '
  '*Coût égal* : environ 4 000 $ de chaque côté (le nombre d\'unités suit le prix). *Sous-nombre* : l\'unité est à 60 % de l\'effectif adverse (3 contre 5, 2 contre 3). *Surnombre* : l\'inverse. '
  'Taux de victoire : victoire = 1, égalité (temps écoulé, les deux camps survivent) = ½. '
  '*Efficacité* : valeur ennemie détruite / valeur perdue (coût × PV) ; > 1 = rentable. '
  'Les adversaires sont choisis de coût proche dans les autres pays, même domaine (sol, air, mer) ; '
  'les avions affrontent aussi des unités au sol. Combats sans IA (ordre « chasser »), donc la micro-gestion ne compte pas.\n')

# --- par faction ---
P('## 1. Par faction (combats d\'unités)\n')
P('| Faction | Combats | Victoires à égalité de nombre | À coût égal | En sous-nombre | En surnombre | Efficacité moyenne | Unités testées |')
P('|---|---|---|---|---|---|---|---|')
for f in F:
    agg = collections.Counter(); n_u = 0
    for u in pf[f]:
        if u in S: agg.update(S[u]); n_u += 1
    P(f'| {f.capitalize()} | {agg["egal_n"] + agg["cout_egal_n"] + agg["sous_nombre_n"] + agg["surnombre_n"]} | {f1(taux(agg, "egal"))} % | {f1(taux(agg, "cout_egal"))} % | '
      f'{f1(taux(agg, "sous_nombre"))} % | {f1(taux(agg, "surnombre"))} % | {f2(eff(agg))} | {n_u} |')
P('\n*Les unités communes (ex. ingénieur, char léger allié) comptent pour chaque pays qui peut les construire.*\n')

# --- par unité ---
P('## 2. Par unité\n')
for f in F:
    P(f'### {f.capitalize()}\n')
    P('| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |')
    P('|---|---|---|---|---|---|---|---|---|')
    rows = []
    for u in pf[f]:
        s = S.get(u)
        if not s: continue
        n = s['egal_n'] + s['cout_egal_n'] + s['sous_nombre_n'] + s['surnombre_n'] + s['train_n']
        x = cat.get(u, {})
        d = 'air' if x.get('loco') == 'air' else ('mer' if 'Ship' in x.get('queue', []) else ('rail' if 'Train' in x.get('queue', []) else 'sol'))
        rows.append((cost(u), f'| {nom(u)} (`{u}`) | {cost(u)} | {d} | {n} | {f1(taux(s, "egal"))} % ({s["egal_n"]}) | {f1(taux(s, "cout_egal"))} % ({s["cout_egal_n"]}) | '
                              f'{f1(taux(s, "sous_nombre"))} % ({s["sous_nombre_n"]}) | {f1(taux(s, "surnombre"))} % ({s["surnombre_n"]}) | {f2(eff(s))} |'))
    for _, r in sorted(rows): P(r)
    if any(S.get(u, {}).get('train_n') for u in pf[f]):
        P('\n*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*')
    non = [u for u in pf[f] if u not in S]
    if non: P(f'\nNon engagées en combat (sans arme, trains, transport, ou pas encore tirées) : {", ".join(non)}.\n')
    P('')

# --- meilleures / pires ---
P('## 3. Unités les plus et les moins rentables (≥ 3 combats)\n')
elig = [(u, S[u]) for u in S if S[u]['egal_n'] + S[u]['cout_egal_n'] + S[u]['sous_nombre_n'] + S[u]['surnombre_n'] >= 3 and eff(S[u]) is not None]
srt = sorted(elig, key=lambda x: eff(x[1]) if eff(x[1]) != float('inf') else 1e9, reverse=True)
P('**Les 15 plus rentables** : ' + ', '.join(f'{nom(u)} ({"/".join(own[u])[:24]}, {f2(eff(s))})' for u, s in srt[:15]) + '\n')
P('**Les 15 moins rentables** : ' + ', '.join(f'{nom(u)} ({"/".join(own[u])[:24]}, {f2(eff(s))})' for u, s in srt[-15:]) + '\n')

# ---------------- parties multi / solo ----------------
P('## 4. Parties complètes (IA) : revenus, bâtiments, armée\n')
B = re.compile(r'BILAN t=(\d+) joueur=(\S+) faction=(\S+) ia=(\S+) .*?gagne=(-?\d+) .*?armee=(-?\d+).*?\| ?(.*)$')
courbes = collections.defaultdict(lambda: collections.defaultdict(list))  # faction -> minute -> [gagne]
bats = collections.defaultdict(lambda: collections.defaultdict(list))
armee = collections.defaultdict(lambda: collections.defaultdict(list))
ia_stats = collections.Counter(); parties = 0
for log in glob.glob(R + '/parties/*/client-cassiopee.log'):
    if 'combat' in log: continue
    vus = False
    for l in open(log, errors='replace'):
        m = B.search(l)
        if not m: continue
        vus = True
        t, j, f, ia, g, a, reste = m.groups()
        mn = int(t) // 1500
        nb = sum(int(kv.split('=')[1]) for kv in reste.split() if '=' in kv and cat.get(kv.split('=')[0].lower(), {}).get('building'))
        courbes[f][mn].append(int(g)); bats[f][mn].append(nb); armee[f][mn].append(int(a))
    parties += vus
P(f'{parties} parties avec bilans minute par minute. Attention : les parties multi de la session « crashs » tournent sur le commit 559482b + correctifs de crash (0974cf3, 885fddc), donc SANS l\'équilibrage Ananthanie 08a0318 (Ratha, Khesh-Thal, Lunkra), alors que les combats d\'unités l\'incluent.\n')
if parties:
    mins = [5, 10, 15, 20, 30, 40]
    for titre, src, unite in (('Revenus cumulés moyens ($)', courbes, ''), ('Nombre moyen de bâtiments', bats, ''), ('Valeur moyenne de l\'armée ($)', armee, '')):
        P(f'### {titre}\n')
        P('| Faction | ' + ' | '.join(f'{m} min' for m in mins) + ' |')
        P('|---|' + '---|' * len(mins))
        for f in F:
            P(f'| {f.capitalize()} | ' + ' | '.join((f'{sum(src[f][m]) / len(src[f][m]):.0f}' if src[f].get(m) else '–') for m in mins) + ' |')
        P('')

# ---------------- parties solo IA contre IA (lignes TEST … argent= bat= unites= armee=) ----------------
P('## 5. Parties IA contre IA (solo) : victoires, bâtiments, armée\n')
regs = [json.loads(l) for l in open(R + '/parties.jsonl') if l.strip()]
T5 = re.compile(r'TEST (\d+) : (P\d) (\w+)/(\w+) argent=(\d+) bat=(\d+) unites=(\d+) armee=(\d+)\$ tues=(\d+)\$ pertes=(\d+)\$')
vic = collections.Counter(); jeu = collections.Counter(); iav = collections.Counter(); iaj = collections.Counter()
b5 = collections.defaultdict(lambda: collections.defaultdict(list)); a5 = collections.defaultdict(lambda: collections.defaultdict(list))
k5 = collections.defaultdict(lambda: collections.defaultdict(list))
n5 = 0
for g in regs:
    if g.get('type') != 'solo': continue
    logs = glob.glob(R + '/' + g['dossier'] + '/client-*.log')
    if not logs: continue
    n5 += 1
    fac = {}
    for l in open(logs[0], errors='replace'):
        m = T5.search(l)
        if not m: continue
        t, pj, f, ia, arg, bat, un, arm, tues, pertes = m.groups()
        fac[pj] = (f, ia); mn = int(t) // 1500
        b5[f][mn].append(int(bat)); a5[f][mn].append(int(arm)); k5[f][mn].append(int(tues) - int(pertes))
    for pj, (f, ia) in fac.items():
        jeu[f] += 1; iaj[ia] += 1
        if pj == g.get('vainqueur_estime'): vic[f] += 1; iav[ia] += 1
P(f'{n5} parties. Vainqueur estimé = survivant avec la plus grande armée + valeur tuée à l\'arrêt. Les moyennes de bâtiments et d\'armée comptent les joueurs éliminés (0), ce qui tire vers le bas les factions souvent éliminées.\n')
if n5:
    P('| Faction | Parties | Victoires | Taux |')
    P('|---|---|---|---|')
    for f in F:
        if jeu[f]: P(f'| {f.capitalize()} | {jeu[f]} | {vic[f]} | {100 * vic[f] / jeu[f]:.0f} % |')
    P('\n| Type d\'IA | Parties | Victoires |')
    P('|---|---|---|')
    for ia in sorted(iaj): P(f'| {ia} | {iaj[ia]} | {iav[ia]} |')
    mins = [4, 8, 12, 16, 18]
    for titre, src in (('Bâtiments (moyenne)', b5), ('Valeur de l\'armée ($, moyenne)', a5), ('Solde tués − pertes ($, moyenne)', k5)):
        P(f'\n### {titre}\n')
        P('| Faction | ' + ' | '.join(f'{m} min' for m in mins) + ' |')
        P('|---|' + '---|' * len(mins))
        for f in F:
            P(f'| {f.capitalize()} | ' + ' | '.join((f'{sum(src[f][m]) / len(src[f][m]):.0f}' if src[f].get(m) else '–') for m in mins) + ' |')

print('\n'.join(out))
