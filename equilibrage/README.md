# Équilibrage — données de tests

- `comparatif-equilibrage.md` : le rapport (par faction, par unité, unités les plus et les moins rentables, revenus, bâtiments et armée au fil des parties). Données du 22/12/2026 : 1 150 combats d'unités sans IA + parties complètes entre IA.
- `parties.jsonl` / `INDEX.md` : registre de toutes les parties de test (une ligne par partie). Les journaux bruts (~74 Mo) ne sont pas dans le dépôt.
- `outils/` : de quoi relancer les combats et regénérer le rapport.
  - `gen_combats.py` : construit la liste des combats (`liste_combats.json`) à partir du catalogue (`catalogue-equilibrage.json`, `unites-par-faction.json`).
  - `lots_combats.py` : découpe la liste en cartes de 25 combats (`combatsNNN`) dans `~/openra-combats`, avec `harnais_combats.lua`.
  - `lancer_combats.sh`, `lancer_combats_suite.sh` : jouent les lots l'un après l'autre (Xephyr :7, petite fenêtre, arrêt à heure fixe).
  - `registre_combats.py` : ajoute chaque lot au registre ; `analyse_equilibrage.py` produit le rapport.
  - Dossier de travail : variable `TRAVAIL` (par défaut `~/openra-combats/travail`).

Les combats nécessitent un trait temporaire d'accélération (`TestTournoiTemp`, non inclus) : sans lui ils tournent à vitesse normale.
