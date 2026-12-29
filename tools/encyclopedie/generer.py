"""Génère « Encyclopédie ultime du mod.txt » à la racine du dépôt.

Comme l'encyclopédie du mod ratc : les statistiques sont lues dans les règles du
jeu (regles.py, stats.py), le lore et les stratégies sont dans textes_*.py.
Seul le contenu propre aux pays fictifs est décrit (acteurs créés dans
mods/fictifs/<pays>/) ; le contenu de Red Alert reste celui du jeu de base.
Relancer ce script après un rééquilibrage met l'encyclopédie à jour.

Usage : python3 tools/encyclopedie/generer.py
"""
import os
import sys
import textwrap

sys.path.insert(0, os.path.dirname(__file__))
import regles  # noqa: E402
import stats  # noqa: E402
from textes_elielistan import TEXTES as T_ELI  # noqa: E402
from textes_rubenie import TEXTES as T_RUB  # noqa: E402
from textes_australouis import TEXTES as T_AUS  # noqa: E402
from textes_ananthanie import TEXTES as T_ANA  # noqa: E402
from textes_fetichistan import TEXTES as T_FET  # noqa: E402
from textes_pouvoirs import TEXTES as T_POW  # noqa: E402
from textes_communs import TEXTES as T_COM  # noqa: E402
from textes_chroniques import HISTOIRE, HISTOIRE_PAYS, HISTOIRE_COMMUNE, PERSONNAGES  # noqa: E402

SORTIE = os.path.join(regles.ROOT, "Encyclopédie ultime du mod.txt")
LARGEUR = 92
TEXTES = {**T_ELI, **T_RUB, **T_AUS, **T_ANA, **T_FET, **T_COM}
ORDRE_PAYS = ["Elielistan", "Rubénie", "Australouis", "Ananthanie", "Fétichistan", "Tous les pays"]
# Éléments communs décrits quand même (créés dans mods/fictifs/common/).
COMMUNS = set(T_COM)

SECTIONS = [
    ("BÂTIMENTS", lambda s: s["queue"] == "Building"),
    ("DÉFENSES", lambda s: s["queue"] == "Defense"),
    ("INFANTERIE", lambda s: s["queue"] == "Infantry"),
    ("VÉHICULES", lambda s: s["queue"] == "Vehicle"),
    ("AVIATION", lambda s: s["queue"] == "Aircraft"),
    ("MARINE", lambda s: s["queue"] == "Ship"),
    ("TRAINS", lambda s: s["queue"] == "Train"),
]

PAYS = {
"Elielistan": ("Frapper puis disparaître", """
Camp : Alliés (base alliée, usine et héliport propres).
Doctrine : « Tu ne combats pas l'armée elielistanaise. Tu combats l'endroit où elle était il y a dix secondes. »
L'Elielistan mise sur la vitesse, la reconnaissance et la projection : raids rapides, drones, frappes aériennes, puis retraite. Ses unités sont moins blindées que leurs équivalents étrangers, et il perd les combats qui durent.
""", [
"Décrochage : après avoir tiré, une unité elielistanaise gagne +35 % de vitesse pendant 4 secondes (+60 % pour l'artillerie Trueno et Lanzador).",
"Désignation laser : l'Explorador et l'Ojo del Aguila marquent leurs cibles (losange vert) ; une cible désignée subit +25 % de dégâts.",
"Mandat présidentiel : le Palacio dispose de 10 ordres prioritaires par quinquennat de 15 minutes.",
"Largage : un véhicule déposé par le Cóndor ou parachuté par le Pelícano reste sonné 4 secondes (+50 % de dégâts reçus, vitesse réduite, ne tire pas).",
"Transport : un fantassin occupe 1 place, un char (Carro Aguila, Aguila Nuclear) ou une pièce d'artillerie (Trueno, Lanzador) en occupe 3. Aguila Carrier : 5 véhicules ; Pelícano et porte-avions : 15 places (15 fantassins ou 5 véhicules).",
"Projection : jusqu'à 3 antennes de gouvernement provisoire pour construire loin de la base.",
]),
"Rubénie": ("Si ça tient, touche à rien", """
Camp : Soviétiques (base soviétique, QG, chantier naval et base aérienne propres).
Doctrine : défendre, contre-attaquer, se replier, réparer, recommencer.
La Rubénie est une forteresse : tranchées, bunkers, casemates, défense aérienne en couches et artillerie lourde. Ses unités sont plus solides, plus lentes et un peu plus chères que celles de l'Elielistan ; ses armes frappent moins fort par coup mais avec des cadences soutenues et de la portée.
""", [
"Logistique : le chantier de construction, le QG, les centres logistiques et le véhicule logistique ravitaillent les unités terrestres rubéniennes autour d'eux (efficacité normale, réparation lente hors combat).",
"Isolement : une unité hors de tout rayon de ravitaillement depuis 30 secondes est isolée : −25 % de dégâts, −25 % de cadence, plus de réparation.",
"Détection sismique : l'Éclaireur, le véhicule de reconnaissance et le QG repèrent le Tunnelier ennemi sous terre.",
"Aura du Second Galactique : +15 % de dégâts et −15 % de dégâts reçus pour les unités rubéniennes à 5 cases.",
]),
"Australouis": ("Le peuple des îles", """
Camp : Alliés (base alliée, base aéronavale propre).
Doctrine : tenir le ciel et la mer. L'Australouis est un archipel ; sa puissance tient à son aviation et à sa marine.
Il construit la base alliée, plus un chantier naval avancé et une centrale d'enrichissement. Sa caserne forme l'infanterie soviétique et le Révolutionnaire ; son usine produit les chars de base alliés et le Cheaper.
""", [
"Écopage : le Cormoran se remplit en survolant l'eau (1 seconde au total) ; un plein = un brouillard.",
"Brouillard : les ennemis perdent tout ce qu'ils avaient découvert dans un rayon de 6 cases, sauf ce que leurs unités voient encore.",
"Court-circuit : pendant 10 secondes, les bâtiments ennemis touchés par le brouillard sont hors service (défenses, radar, pouvoirs) ; véhicules et navires ennemis y sont 30 % plus lents et voient deux fois moins loin.",
"Essaim : 3 drones Moustique suffisent à détruire un char léger ; 2 ne suffisent pas.",
"Îles : le Mothership fait sortir de l'océan des îles de 8×8 cases (plage autour, terrain constructible au centre) où un chantier de construction peut s'installer.",
"Révolution : le Révolutionnaire fait passer dans votre camp tout ce qui est ennemi à 5 cases (recharge 5 minutes).",
"Enrichissement : +5 % de revenus du minerai avec la centrale d'enrichissement, +20 % de plus pendant le Raffinerie boost.",
]),
"Ananthanie": ("Je contrôle le champ de bataille", """
Camp : Soviétiques (base soviétique, Haut Commandement, fabrique de drones, institut d'innovation, base aérienne et chantier naval propres).
Devise : « Prospérité, innovation, puissance, Fraternité. »
L'Ananthanie est une superpuissance technologique, démocratie parlementaire très stable. Sa doctrine : blitzkrieg en attaque, usure en défense, quantité ET qualité. Blindés modernes, drones explosifs et missiles : « L'Ananthanie gagne une bataille en 7 minutes. »
""", [
"Masse : le Thal est formé très vite ; l'armée ananthanienne compte sur le nombre autant que sur la technologie.",
"Drones : la fabrique de drones produit 15 % plus vite le Nayrak, le Mukhar et la Ruche.",
"Désignation : le Lunkar marque ses cibles (+25 % de dégâts reçus pendant 3 secondes).",
"Protection active : le Karnvasha reçoit 35 % de dégâts en moins des missiles et roquettes.",
"Faiblesse : les montagnes. Les véhicules ananthaniens perdent 20 % de vitesse en terrain accidenté.",
"Anti-drone : les avions ananthaniens détruisent les drones ennemis à 1 case.",
"Furtivité : le Lunkravyn est invisible tant qu'il ne tire pas.",
"Avion radar : le Nayra-Ambar donne +20 % de portée aux avions ananthaniens et alliés à 10 cases.",
]),
"Fétichistan": ("Liberté, égalité, pied", """
Camp : Alliés (base alliée ; banque, siège du FIRO, académie et aéroport propres).
Devise : « Liberté, égalité, pied. » Capitale : Hortielle. Langue : le podolais.
République populaire de Fétichistan : une ville-État insulaire d'Océanie, sur un ancien volcan, fondée au XIXe siècle par les fétichs, peuple dispersé qui se dit descendu d'un ancêtre commun chaussant du 67. Paradis fiscal richissime, universités prestigieuses, services secrets (le FIRO) infiltrés partout. Le Fétichistan ne cherche pas à conquérir : il soutient ses alliés, affaiblit l'ennemi et fait tourner son économie. Ses unités sont peu nombreuses, chères, rapides et précises : il faut les protéger. Et tout ce qui peut être un pied est un pied.
""", [
"Paradis fiscal : tant que le Fétichistan est en jeu, ses raffineries et celles de ses alliés rapportent 10 % de plus.",
"Secret bancaire : la Banque d'Hortielle verse 2 % de votre argent chaque minute (250 $ au plus).",
"Infiltration : l'agent du FIRO se déguise et infiltre les bâtiments ; la Phalange prend le contrôle d'un véhicule ennemi pendant 20 s ; la Chaussette cache vos troupes dans le brouillard.",
"Précision : la Cheville abat un fantassin d'une balle ; la Sandale détruit n'importe quelle unité d'un missile (une seule Sandale par armée).",
"Sous-marins : le chantier naval allié produit la Semelle, l'Ongle et la Pantoufle (à la place de la vedette et du destroyer) ; la frégate Bunion couvre la flotte contre l'aviation.",
"Pouvoirs : Secret bancaire et Réseau FIRO (siège du FIRO), Frappe balistique (académie), Le Grand Pied (temple, super-arme).",
"Maxi Panard : marche sur les véhicules ennemis et les écrase, et piétine tout ennemi au sol autour de lui (un seul par armée).",
"Semelle céleste : méga-structure volante (porte-avions, transport de 60 unités, base mobile) construite dans sa cale et financée par des ateliers que les alliés peuvent bâtir et payer. Panneau en bas à gauche : contenu, 4 railguns pilotables, modules.",
"Faiblesse : le prix. Chaque perte coûte cher.",
]),
}


def ordre_pays(p):
    return ORDRE_PAYS.index(p) if p in ORDRE_PAYS else len(ORDRE_PAYS)


def para(texte, retrait="    "):
    return textwrap.fill(texte, LARGEUR, initial_indent=retrait, subsequent_indent=retrait)


def puce(texte):
    return textwrap.fill(texte, LARGEUR, initial_indent="  • ", subsequent_indent="    ")


def bloc_stats(s):
    lignes = []
    l1 = []
    if s["cost"]:
        l1.append(f"Coût {stats.fmt_int(s['cost'])} $")
    if s["hp"]:
        l1.append(f"PV {stats.fmt_int(s['hp'])}")
    if s["armor"]:
        l1.append("Blindage " + " + ".join(s["armor"]))
    if s["speed"]:
        l1.append(f"Vitesse {s['speed']}")
    if s["vision"]:
        l1.append(f"Vision {stats.fmt_cells(s['vision'])}")
    if l1:
        lignes.append(" · ".join(l1))
    for w in s["weapons"]:
        lignes.append("Arme : " + stats.weapon_line(w))
    if not s["weapons"] and s["queue"] in ("Infantry", "Vehicle", "Aircraft", "Ship"):
        lignes.append("Arme : aucune")
    l3 = []
    if s["power"]:
        p = int(s["power"])
        l3.append(f"Énergie {'+' if p > 0 else ''}{p}")
    if s["cargo"]:
        l3.append(f"Transport {s['cargo']} places")
    if s["cloak"]:
        l3.append("Furtif")
    if s["detect"]:
        l3.append(f"Détecte les furtifs ({stats.fmt_cells(s['detect'])})")
    if s["limit"]:
        l3.append(f"Limite {s['limit']} exemplaire{'s' if int(s['limit']) > 1 else ''}")
    if l3:
        lignes.append(" · ".join(l3))
    req = f"Prérequis : {s['prereq_text']}"
    if s["techlevel"]:
        req += f" · Niveau technologique : {s['techlevel']}"
    lignes.append(req)
    for p in s["powers"]:
        charge = f" (recharge {stats.fmt_ticks(p['charge'])})" if p["charge"] else ""
        nom = T_POW.get(p["name"], (p["name"],))[0]
        lignes.append(f"Pouvoir de soutien : {nom}{charge}")
    return lignes


def entree(s, manquants):
    nom, lore, strat = TEXTES.get(s["key"], (None, None, None))
    if nom is None:
        manquants.append(s["key"])
        nom = s["name"]
    titre = nom.upper()
    if s["name"] and s["name"].lower() != nom.lower():
        titre += f"  ({s['name']})"
    out = ["-" * LARGEUR, f"■ {titre}", f"  Pays : {s['faction']}"]
    if lore:
        out.append("  Lore :")
        out += ["    " + l.strip() for l in lore.strip().splitlines()]
    elif s["description"]:
        out.append("  Description :")
        out.append(para(s["description"]))
    if s["key"] in HISTOIRE:
        out.append("  Histoire :")
        out.append(para(HISTOIRE[s["key"]]))
    out.append("  Statistiques :")
    for l in bloc_stats(s):
        out.append(para(l))
    if strat:
        out.append("  Stratégie :")
        out.append(para(strat))
    return out


def main():
    R = regles.load_rules()
    W = regles.load_weapons()
    pays = regles.pays_des_acteurs()
    pays.update({k: "Tous les pays" for k in COMMUNS})
    tous = []
    for k in stats.buildable(R):
        if k in pays:
            s = stats.actor_stats(R, W, k)
            s["faction"] = pays[k]
            s["prereq_text"] = prereq_pays(s["prereq"], R)
            tous.append(s)
    pouvoirs_pays = regles.pouvoirs_des_pays(stats.POWER_TRAITS)
    manquants = []

    out = ["=" * LARGEUR,
           "ENCYCLOPÉDIE ULTIME DU MOD".center(LARGEUR),
           "Pays fictifs pour OpenRA Red Alert".center(LARGEUR),
           "=" * LARGEUR, "",
           para("Chaque bâtiment, défense, unité et pouvoir de soutien propre aux pays fictifs : un peu "
                "d'histoire, les statistiques et la façon de s'en servir. Les bâtiments et unités de Red Alert "
                "que ces pays partagent avec les autres nations (centrales, raffineries, casernes...) sont ceux "
                "du jeu de base.", ""),
           "",
           para("Les statistiques sont lues directement dans les règles du jeu par "
                "tools/encyclopedie/generer.py : après un rééquilibrage, relancez ce script pour mettre "
                "l'encyclopédie à jour.", ""),
           "",
           "Repères :",
           "  • PV : points de vie. Une case = une case de la carte.",
           "  • Les durées sont données à la vitesse de jeu normale (25 images par seconde).",
           "  • Blindage : aucun (infanterie), léger, lourd, béton, léger de bâtiment (bois).",
           "",
           para("Rayon de construction (tous les pays) : +50 %. On construit à 3 cases de ses bâtiments, "
                "murs, voies ferrées et pipelines à 10 cases, chantiers navals à 12 cases ; avec l'option "
                "« rayon de construction limité », 24 cases autour du chantier de construction.", ""),
           "",
           para("Débarquement amphibie (tous les pays) : transports chargés ou Base logistique amphibie "
                "sélectionnés, bouton Débarquement (touche K), puis rectangle glissé sur la côte (débarquement "
                "étendu : les transports se répartissent le long de la zone et chaque unité part vers sa propre "
                "case) ou simple clic (débarquement concentré autour du point). Les cases inaccessibles sont "
                "évitées ; une zone sans case accessible est refusée. Navette amphibie (touche J) : transport "
                "sélectionné, escale de chargement puis de déchargement (Base logistique amphibie ou rectangle "
                "sur une plage) ; il fait la boucle seul, comme les navettes ferroviaires.", ""),
           "",
           para("Diplomatie (tous les pays) : drapeau blanc en haut à gauche, à droite du virement. Cessez-"
                "le-feu : proposez 2, 5 ou 10 minutes à un ennemi, qui accepte ou refuse (le panneau s'ouvre "
                "seul quand une proposition arrive). Pendant la trêve, plus de tirs, de captures, "
                "d'espionnage ni d'écrasement entre vous ; vous restez ennemis (pas de vision partagée). Pour"
                " proposer, il faut un ambassadeur (500 $) dans votre ambassade (500 $) ; la paix est "
                "gratuite et accepter ne demande rien. Zone interdite : on n'entre pas à moins de 12 cases "
                "des bâtiments de l'autre (contour rouge). Les collecteurs et les avions sont libres. Les "
                "pouvoirs spéciaux, les espions et les unités sans arme (sauf les transporteurs) y entrent et "
                "y agissent aussi : frappe, infiltration, vol, capture... Trahir : la victime voit les unités du traître "
                "jusqu'à la guerre, 30, 50 ou 90 s plus tard selon la durée de la trêve (2, 5 ou 10 min). "
                "Casus belli : une unité laissée plus de 30 s dans la base de l'autre lui permet de rompre "
                "sans trahir. Réputation (sur 100) : -25 par trahison, -10 par casus belli subi, +10 par "
                "trêve tenue ; pendant la trêve, -50 par frappe d'un pouvoir et -30 par capture, et la victime "
                "a un casus belli. Plus elle baisse, plus les IA se méfient, et à 25 elles refusent toujours. "
                "Énergie : vendez de l'énergie à un allié ou à un ennemi en trêve (10 MW pour 11 $ par "
                "minute), par des transformateurs reliés par des lignes haute tension. Les IA acceptent une "
                "trêve sauf si leur armée vaut plus de 125 % de la vôtre (moins si votre réputation est "
                "mauvaise). Elles bâtissent aussi leur ambassade et, à partir de 7 min, proposent la paix à "
                "l'ennemi le plus fort si elles n'ont pas l'avantage.", ""),
           "",
           para("Titres de partie : à partir de 3 min, le jeu décerne des titres au meilleur du moment, "
                "annoncés dans le chat, avec un palmarès à la fin. Équipe seulement : « Je te carry, mec » "
                "(points), « Sac à dos », « La Banque de Maman » (virements), « Picsou » (caisse), « C'est "
                "qui le papa ? » (armée), « Le vrai patron du CAC 40 » (gains). Tous les joueurs : « Sors de "
                "ce corps, Rambo », « Permis de démolir », « Chair à canon premium », « Expulsé sans préavis "
                "», « Rapport qualité-prix », « Doigts en feu », « Touriste », « Couteau dans le dos ». Ils "
                "n'ont aucun effet sur la partie. Succès et titres décrochés : menu principal > Succès.", ""),
           "",
           para("IA : quand aucune route terrestre ne mène à l'ennemi (îles), l'IA construit un transport "
                "amphibie (ou une Base logistique amphibie), charge ses unités et débarque sur la côte la "
                "moins défendue près de la base adverse. Sur une carte toute terrestre, elle ne débarque pas.", ""),
           "",
           para("Desperate AI : la 5e IA, hyper-agressive et expansionniste. Jusqu'à 4 chantiers de "
                "construction posés sur les champs de minerai libres, 3 récolteurs par raffinerie, 5 usines, "
                "6 aérodromes et 3 chantiers navals ; elle attaque dès que son armée au repos vaut 3000 $ (au"
                " moins 4 unités). Elle débarque aussi quand l'ennemi est joignable par la terre : toutes les"
                " 2 minutes, si assez de troupes attendent, elle vise sa cible prioritaire la moins défendue "
                "(chantier, raffinerie, technologie…), sur ses arrières. Ses attaques sont coordonnées : "
                "aviation, marine et autres escouades convergent sur la cible de l'assaut ou du débarquement."
                " Elo fixe : 1400.", ""),
           "",
           para("Elle ne triche pas : elle ne connaît que ce qu'elle voit, ce qu'elle a déjà vu (bâtiments) "
                "et ce qui vient de lui tirer dessus. Elle envoie des éclaireurs (une unité rapide et bon "
                "marché, un Mollet dans les airs) vérifier les points de départ puis la carte.", ""),
           "",
           para("Elle s'adapte : elle produit ce qui contre les unités ennemies qu'elle a vues, construit de "
                "la DCA contre l'aviation repérée, grossit son prochain assaut après un échec et évite un "
                "moment les zones où elle a échoué deux fois. Ses assauts marchent en formation : chars "
                "devant, infanterie en soutien, artillerie derrière à portée, unités fragiles protégées, "
                "réserve mobile à la base ; une escouade trop affaiblie se replie, deux escouades proches "
                "fusionnent.", ""),
           "",
           para("Air, mer et logistique : ses bombardiers visent les cibles de valeur les moins couvertes par"
                " la DCA connue, ses chasseurs couvrent les assauts, son escadre escorte les transports "
                "chargés. Elle protège ses récolteurs, transports, trains, VCM et Semelle céleste avec la "
                "bonne force (au sol, en mer ou par les airs) ; un récolteur abîmé rentre à la raffinerie. Le"
                " Maxi Panard du Fétichistan va exprès écraser les ennemis proches.", ""),
           "",
           para("Entre IA Desperate alliées : renseignement partagé, un ennemi prioritaire différent pour "
                "chacune, offensives conjointes (une alliée qui attaque entraîne les autres) et renforts vers"
                " l'alliée dont la base est attaquée. Chacune garde ses forces et ses décisions ; un ex-allié"
                " n'est plus aidé.", ""),
           ""]
    sommaire = [f"  0. LES PAYS ({len(PAYS)})"]
    corps = ["", "=" * LARGEUR, "0. LES PAYS".center(LARGEUR), "=" * LARGEUR]
    for nom, (devise, texte, regles_pays) in PAYS.items():
        corps += ["-" * LARGEUR, f"■ {nom.upper()} — « {devise} »"]
        corps += [para(l.strip(), "  ") for l in texte.strip().splitlines()]
        if nom in HISTOIRE_PAYS:
            corps.append(para("Histoire : " + HISTOIRE_PAYS[nom], "  "))
        corps.append("  Règles propres :")
        corps += [puce(r) for r in regles_pays]

    for i, (titre, filtre) in enumerate(SECTIONS, 1):
        items = sorted((s for s in tous if filtre(s)),
                       key=lambda s: (ordre_pays(s["faction"]), TEXTES.get(s["key"], (s["name"],))[0].lower()))
        sommaire.append(f"  {i}. {titre} ({len(items)})")
        corps += ["", "=" * LARGEUR, f"{i}. {titre}".center(LARGEUR), "=" * LARGEUR]
        courant = None
        for s in items:
            if s["faction"] != courant:
                courant = s["faction"]
                corps += ["", f"  ▶ PAYS : {courant.upper()}", ""]
            corps += entree(s, manquants)

    # Pouvoirs de soutien propres aux pays, regroupés par nom
    pouvoirs = {}
    for s in [stats.actor_stats(R, W, k) for k in stats.buildable(R)]:
        for p in s["powers"]:
            if p["name"] in pouvoirs_pays:
                s["faction"] = pouvoirs_pays[p["name"]]
                pouvoirs.setdefault(p["name"], []).append((s, p))
    n = len(SECTIONS) + 1
    sommaire.append(f"  {n}. POUVOIRS DE SOUTIEN ({len(pouvoirs)})")
    corps += ["", "=" * LARGEUR, f"{n}. POUVOIRS DE SOUTIEN".center(LARGEUR), "=" * LARGEUR]
    courant = None
    for nom_regles, porteurs in sorted(pouvoirs.items(), key=lambda kv: (ordre_pays(pouvoirs_pays[kv[0]]),
                                                                        T_POW.get(kv[0], (kv[0],))[0].lower())):
        if pouvoirs_pays[nom_regles] != courant:
            courant = pouvoirs_pays[nom_regles]
            corps += ["", f"  ▶ PAYS : {courant.upper()}", ""]
        nom, lore, strat = T_POW.get(nom_regles, (None, None, None))
        if nom is None:
            manquants.append(f"pouvoir « {nom_regles} »")
            nom = nom_regles
        corps += ["-" * LARGEUR, f"■ {nom.upper()}"]
        if lore:
            corps.append("  Lore :")
            corps += ["    " + l.strip() for l in lore.strip().splitlines()]
        corps.append("  Statistiques :")
        vus = set()
        for s, p in porteurs:
            porteur = TEXTES.get(s["key"], (s["name"],))[0]
            if porteur in vus:
                continue
            vus.add(porteur)
            charge = f", recharge {stats.fmt_ticks(p['charge'])}" if p["charge"] else ""
            corps.append(para(f"Porté par : {porteur}{charge}"))
        desc = porteurs[0][1]["description"]
        if desc and not lore:
            corps.append(para(f"Effet : {desc}"))
        if strat:
            corps.append("  Stratégie :")
            corps.append(para(strat))

    # Chroniques : histoire commune, grands personnages, citations de l'écran de chargement
    n += 1
    citations = lire_chroniques()
    sommaire.append(f"  {n}. CHRONIQUES ({len(citations)} citations)")
    corps += ["", "=" * LARGEUR, f"{n}. CHRONIQUES".center(LARGEUR), "=" * LARGEUR]
    corps += ["-" * LARGEUR, "■ L'HISTOIRE COMMUNE"]
    corps += [para(l, "  ") for l in HISTOIRE_COMMUNE]
    corps += ["-" * LARGEUR, "■ LES GRANDS PERSONNAGES",
              para("Le nom de chaque grand personnage est un anagramme exact du nom d'origine de son pays.", "  ")]
    for p, (origine, noms) in PERSONNAGES.items():
        corps.append(puce(f"{p} ({origine}) : {noms}."))
    corps += ["-" * LARGEUR, "■ CITATIONS",
              para("Affichées au hasard sur l'écran de chargement (mods/fictifs/chroniques.txt).", "  ")]
    for groupe, lignes in citations_par_groupe(citations):
        corps += ["", f"  ▶ {groupe.upper()}", ""]
        for cit, auteur in lignes:
            corps.append(puce(cit))
            corps.append(para(auteur, "    "))

    out += ["SOMMAIRE"] + sommaire + corps + ["", "=" * LARGEUR, "Fin de l'encyclopédie.".center(LARGEUR), "=" * LARGEUR]
    with open(SORTIE, "w", encoding="utf-8") as f:
        f.write("\n".join(out) + "\n")
    print(f"{SORTIE} : {len(tous)} éléments constructibles + {len(pouvoirs)} pouvoirs")
    if manquants:
        print("SANS TEXTE :", ", ".join(manquants))
    inutiles = set(TEXTES) - {s["key"] for s in tous}
    if inutiles:
        print("Textes sans élément correspondant :", ", ".join(sorted(inutiles)))


def lire_chroniques():
    """Citations de mods/fictifs/chroniques.txt : (groupe, citation, auteur)."""
    chemin = os.path.join(regles.ROOT, "mods", "fictifs", "chroniques.txt")
    groupe, res = "", []
    with open(chemin, encoding="utf-8") as f:
        for l in f:
            l = l.strip()
            if l.startswith(";"):
                m = l.strip("; -")
                if l.startswith("; ---"):
                    groupe = m
                continue
            if "|" in l:
                cit, auteur = l.split("|", 1)
                res.append((groupe, cit.strip(), auteur.strip()))
    return res


def citations_par_groupe(citations):
    groupes = []
    for g, cit, auteur in citations:
        if not groupes or groupes[-1][0] != g:
            groupes.append((g, []))
        groupes[-1][1].append((cit, auteur))
    return groupes


def prereq_pays(prereq, R):
    """Prérequis lisibles : noms des bâtiments tels qu'affichés en jeu (y compris ceux des pays)."""
    noms = dict(stats.BUILDING_NAMES)
    for k, n in R.items():
        nom = stats.val(n, "Tooltip", "Name")
        if nom and not k.startswith("^"):
            noms.setdefault(k.lower(), TEXTES.get(k, (nom,))[0])
    # Prérequis « nom de bâtiment » fournis sous un autre nom
    noms.update({"aerodromo": "Aeródromo", "palacio": "Palacio Presidencial"})
    out = []
    for t in (prereq or "").split(","):
        t = t.strip()
        if not t or t.startswith("~techlevel") or t.startswith("~!") or \
                t.lstrip("~").split(".")[0] in ("vehicles", "structures", "infantry", "aircraft", "ships"):
            continue
        b = t.lstrip("~")
        out.append(noms.get(b, b))
    return ", ".join(out) if out else "aucun"


if __name__ == "__main__":
    main()
