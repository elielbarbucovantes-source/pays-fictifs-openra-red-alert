import sys, json, re, os
ID,DEB,FIN,COMMIT,D=sys.argv[1:6]
log=open(D+'/client-cassiopee.log',errors='replace').read()
comb=[l.split('COMBAT|',1)[1] for l in log.splitlines() if 'COMBAT|' in l]
plant='Unhandled exception' in log or 'Segmentation' in log
res='plantage' if plant else ('fin_normale' if 'FIN_COMBATS' in log else ('abandon' if comb else 'plantage'))
unites=sorted({p for c in comb for p in (c.split('|')[1],c.split('|')[3])})
ligne=dict(id=ID,auteur='claude-session-equilibrage',type='combat',debut=DEB,fin=FIN,machines=['cassiopee'],commit_mod=COMMIT,
  carte='combats (130x130, plaine + mer, Lua)',duree_jeu_min=None,joueurs=[{'nom':'P1','role':'unites A'},{'nom':'P2','role':'unites B'}],
  resultat=res,desync_frame=None,erreurs_ia=0,dossier='parties/'+ID,nb_combats=len(comb),unites_engagees=unites,
  notes="Combats N contre M sans IA (Lua, Hunt). Ligne COMBAT|idx|A|nA|B|nB|mode|domaine|vainqueur(A/B/egalite/aucun)|survivantsA|survivantsB|valeurA_depart|valeurB_depart|valeurA_fin|valeurB_fin|ticks. Modes : egal (même nombre), sous_nombre (A à 60 %). Valeur = coût x PV restants.")
with open(os.path.expanduser('~/pays-fictifs-parties/')+'parties.jsonl','a') as f: f.write(json.dumps(ligne,ensure_ascii=False)+'\n')
with open(os.path.expanduser('~/pays-fictifs-parties/')+'INDEX.md','a') as f: f.write(f"| {ID} | combat | combats (plaine + mer, Lua) | P1 unités A vs P2 unités B ({len(unites)} types) | - | {res} | {len(comb)} combats d'unités N contre M, sans IA, commit {COMMIT} |\n")
