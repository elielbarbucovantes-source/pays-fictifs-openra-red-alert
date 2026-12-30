#!/usr/bin/env python3
"""Vérifie mods/fictifs/succes.yaml : champs, doublons, compteurs connus du code, acteurs existants."""
import glob, os, re, sys

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
code = "".join(open(f, encoding="utf-8").read() for f in glob.glob(R + "/OpenRA.Mods.Fictifs/**/*.cs", recursive=True) if "/obj/" not in f)
regles = [f for d in ("engine/mods/ra/rules", "mods/fictifs") for f in glob.glob(f"{R}/{d}/**/*.yaml", recursive=True)]
textes = "\n".join(open(f, encoding="utf-8").read() for f in regles if not f.endswith("succes.yaml"))
acteurs = {a.lower() for a in re.findall(r"^([A-Za-z0-9][\w.\-]*):", textes, re.M)}
pouvoirs = {o.lower() for o in re.findall(r"OrderName: (\w+)", textes)}
GENRES = {"infanterie", "vehicule", "avion", "navire", "batiment", "mur", "unite"}
PAYS = {"elielistan", "rubenie", "australouis", "ananthanie", "fetichistan",
        "england", "france", "germany", "russia", "ukraine"}
IA = {"rush", "normal", "turtle", "naval", "desperate"}
FIN = {"victoire", "defaite", "fin", "abandon"}
# Compteurs qui ne font qu'augmenter : les seuls additionnables d'une partie à l'autre.
PAS_CUMULABLES = re.compile(r"^(avoir|max\.|tresor|energie$|temps$|heure|jour|mois|semaine|rapport|premier\.tue|treve\.premiere)|\.max$")

titres_partie = re.findall(r'new Titre\("([\w-]+)"', code)
succes, cat, cur, erreurs = {}, None, None, []
for n, l in enumerate(open(R + "/mods/fictifs/succes.yaml", encoding="utf-8"), 1):
    l = l.rstrip("\n")
    if not l.strip() or l.lstrip().startswith("#"):
        continue
    if "#" in l:
        erreurs.append(f"ligne {n} : # coupe le texte")
    ind = len(l) - len(l.lstrip("\t"))
    cle, _, val = l.strip().partition(":")
    if ind == 0:
        cat = cle
    elif ind == 1:
        if cle in succes:
            erreurs.append(f"identifiant en double : {cle}")
        cur = succes[cle] = {"cat": cat}
    else:
        cur[cle] = val.strip()

def connu(c):
    base, _, x = c.partition(":")
    if base.startswith("max."):
        base = base[4:]
        if not base.startswith("avoir"):
            return False
    if x:
        if base in ("pays", "victoires", "ennemis.pays"):
            return x in PAYS
        if base in ("victoires.ia", "ennemis.ia"):
            return x in IA
        if base == "pouvoir":
            return x in pouvoirs or x == "nukepowerinfoorder"
        if base == "titre":
            return x in titres_partie
        if base == "ordres":
            return x in ("stop", "scatter", "surrender")
        return f'"{base}:"' in code and x in acteurs
    if f'"{base}"' in code:
        return True
    if base.startswith("tues.arme."):
        return base[10:] in ("terre", "mer", "air", "pouvoir", "defense", "divers")
    p, _, g = base.rpartition(".")
    return g in GENRES and f'"{p}."' in code

titres = {}
for i, s in succes.items():
    for ch in ("Titre", "Texte", "Objectif"):
        if not s.get(ch):
            erreurs.append(f"{i} : {ch} manquant")
    if s.get("Titre") in titres:
        erreurs.append(f"{i} : même titre que {titres[s['Titre']]}")
    titres[s.get("Titre")] = i
    if s.get("Son") and not (s["Son"].startswith("fictifs|") and os.path.isfile(R + "/mods/fictifs/" + s["Son"][8:]) and s.get("DureeSon", "").isdigit()):
        erreurs.append(f"{i} : son introuvable ou DureeSon manquante")
    for ch in ("Partie", "Carriere"):
        noms = []
        for cl in filter(None, s.get(ch, "").split(",")):
            m = re.fullmatch(r"\s*(\S+) (>=|<=|=) (\d+)\s*", cl)
            if not m:
                erreurs.append(f"{i} : condition illisible « {cl} »")
                continue
            noms.append(m.group(1))
            if not connu(m.group(1)):
                erreurs.append(f"{i} : compteur inconnu {m.group(1)}")
            if ch == "Carriere" and PAS_CUMULABLES.search(m.group(1)):
                erreurs.append(f"{i} : {m.group(1)} ne peut pas s'additionner")
        s[ch + "Noms"] = noms
    cl = s.get("Partie", "")
    if cl and not re.search(r">=|(?<![<>])= ", cl) and not FIN & set(s["PartieNoms"]):
        erreurs.append(f"{i} : vrai dès le début de la partie")
    if s["cat"] in ("Elielistan", "Rubénie", "Australouis", "Ananthanie", "Fétichistan") and not re.search(r"pays:|victoires:", cl + s.get("Carriere", "")) and "pouvoir:" not in s.get("Carriere", ""):
        erreurs.append(f"{i} : succès de pays sans condition de pays")

# « Avoir tout lu » doit suivre le nombre de citations.
lignes = [l.strip() for l in open(R + "/mods/fictifs/chroniques.txt", encoding="utf-8")]
citations = len({l.split("|")[0].strip() for l in lignes if l and not l.startswith(";")})
if succes["lecteur-omniscient"].get("Carriere") != f"citations >= {citations}" or f" {citations} " not in succes["lecteur-omniscient"]["Objectif"]:
    erreurs.append(f"lecteur-omniscient : il y a {citations} citations dans chroniques.txt")

# « Tous les titres » doit suivre la liste de TitresPartie.cs.
collection = succes["collection-titres"]
if {n.partition(":")[2] for n in collection["CarriereNoms"]} != set(titres_partie) or f" {len(titres_partie)} " not in collection["Objectif"]:
    erreurs.append(f"collection-titres : il y a {len(titres_partie)} titres dans TitresPartie.cs")

compte = {}
for s in succes.values():
    compte[s["cat"]] = compte.get(s["cat"], 0) + 1
print(f"{len(succes)} succès :", ", ".join(f"{c} {n}" for c, n in compte.items()))
print("\n".join(erreurs) if erreurs else "Aucune erreur.")
sys.exit(bool(erreurs))
