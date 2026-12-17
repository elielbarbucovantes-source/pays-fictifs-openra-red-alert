# Fétichistan : clé de l'acteur -> (nom, lore sur 3 lignes, stratégie)
TEXTES = {
# --- infanterie ---
"TALONNIER": ("Talonnier", """Le fantassin podolais : peu nombreux, mais le meilleur matériel que l'argent puisse acheter.
Fusil de précision moderne, plus de portée et de dégâts qu'un fusilier ordinaire.
Il descend, dit-on, de l'ancêtre commun qui chaussait du 67.""",
"Gardez-les groupés derrière les blindés : chaque Talonnier coûte cher, mais gagne les échanges de tirs à distance."),
"VOUTE": ("Voûte", """Fantassin lance-missiles : un missile antichar, un missile antiaérien, tous deux guidés.
La voûte plantaire de l'armée : elle soutient tout le reste.
Sans elle, le Fétichistan s'effondre.""",
"Accompagnez chaque groupe de Voûtes : elles couvrent la colonne contre les blindés comme contre les hélicoptères."),
"CHEVILLE": ("Cheville", """Tireur d'élite des services secrets, invisible tant qu'il ne bouge pas.
Une balle, un fantassin, à neuf cases.
Personne ne l'a jamais vu venir.""",
"Postez-la sur les accès de votre base ou devant une colonne ennemie : elle abat les fantassins un à un avant qu'ils ne comprennent d'où viennent les tirs. Elle révèle aussi le terrain pour l'Orteil-7 et la Sandale."),
"AGENT.FIRO": ("Agent du FIRO", """Agent de la Fetich International Relationship Organization, le vrai pouvoir du Fétichistan.
Il se déguise en soldat ennemi et entre partout.
Le FIRO a infiltré toutes les sphères ; il n'y a pas de raison que votre base fasse exception.""",
"Infiltrez une raffinerie pour voler de l'argent, une centrale pour couper le courant, un radar pour révéler la carte. Il perd son déguisement s'il tire."),
"PHALANGE": ("Phalange", """Pirate informatique : le Fétichistan est « extrêmement boosté en informatique ».
Il prend le contrôle d'un véhicule ennemi pendant vingt secondes.
Les blindés adverses se retournent contre leurs propres troupes.""",
"Visez le plus gros char de l'ennemi : pendant 20 s, il se bat pour vous. Escortez-la, elle ne se défend pas contre l'infanterie."),
# --- véhicules ---
"PANARD": ("Panard", """Buggy de reconnaissance en forme de pied, le plus rapide de l'arsenal podolais.
Une mitrailleuse montée sur la cheville.
Les maxi panards du Fétichistan sont connus dans le monde entier.""",
"Éclairez pour l'Orteil-7 et la Sandale, harcelez les récolteurs, fuyez tout ce qui est blindé."),
"TONG": ("Tong", """Transport de troupes : un pied chaussé d'une tong géante, sur six roues.
Rapide, cinq fantassins à bord, une mitrailleuse.
L'été est éternel à Hortielle.""",
"Déposez Voûtes et Talonniers au bon endroit, puis repartez : la Tong n'est pas faite pour encaisser."),
"ESCARPIN": ("Escarpin", """Défense antiaérienne mobile : un escarpin rouge à talon aiguille.
Ses missiles sol-air guidés partent du talon.
Élégant et mortel.""",
"Suivez vos colonnes avec deux ou trois Escarpins : l'aviation ennemie n'approche plus. Seul, il ne vaut rien au sol."),
"GRAND.PANARD": ("Grand Panard", """Le char de combat podolais : un énorme pied blindé sur chenilles.
Son canon de 120 mm de précision, monté sur le mollet, porte plus loin que ceux des chars ordinaires.
Cher, rare, et précieux : quand on en perd un, on a « un peu le seum ».""",
"Tenez la distance : à 6,5 cases, il frappe les chars ennemis avant qu'ils ne répondent. Ne le laissez pas sans infanterie contre les lance-roquettes."),
"ORTEIL7": ("Orteil-7", """Lanceur de missiles balistiques. Le missile est un orteil géant, ongle compris.
Portée extrême, énorme zone d'impact, cadence très lente.
On dit qu'il en existe six autres, cachés quelque part.""",
"Il lui faut des yeux : Panard, Cheville ou agent du FIRO. Visez les défenses et les bâtiments, jamais une unité qui bouge."),
"SANDALE": ("Sandale", """Lanceur de missile de précision, unique : il n'en existe qu'une par armée.
Son missile détruit n'importe quelle unité d'un seul coup : char, navire, avion ou fantassin.
Une cible, un missile, trente secondes de rechargement.""",
"Gardez-la pour ce qui compte : le char lourd, l'unité expérimentale, le bombardier. Il lui faut des yeux, et une escorte : au contact, elle est sans défense."),
"CHAUSSETTE": ("Chaussette", """Brouilleur furtif : une chaussette rayée sur chenilles, invisible.
Elle recouvre la zone autour d'elle d'un brouillard que l'ennemi ne perce pas.
Personne ne regarde jamais dans la chaussette.""",
"Placez-la au milieu de vos troupes : l'ennemi ne les voit plus approcher. Elle n'a pas d'arme ; si elle est touchée, elle redevient visible."),
# --- bâtiments ---
"BANQUE.HORTIELLE": ("Banque d'Hortielle", """Le secret bancaire d'Hortielle, l'un des plus grands paradis fiscaux du monde.
Un temple de marbre surmonté d'un pied d'or.
L'argent y travaille tout seul.""",
"Construisez-la tôt et gardez de l'argent en réserve : elle verse 2 % de vos fonds chaque minute (250 $ au plus). Protégez-la : c'est une cible de choix."),
"SIEGE.FIRO": ("Siège du FIRO", """La Fetich International Relationship Organization : le maire d'Hortielle ne gouverne que la ville, le chef du FIRO gouverne le reste.
Une tour de verre sombre, une parabole qui écoute le monde entier.
Débloque les agents, les pirates et les brouilleurs.""",
"Indispensable à la doctrine du Fétichistan : il voit à 12 cases et repère les unités camouflées."),
"ACADEMIE": ("Académie", """Les universités les plus prestigieuses du monde sont podolaises.
Le Fétichistan y forme les meilleurs ingénieurs, et en tire les meilleures armes.
Un pied d'or tourne au sommet de la tour de l'horloge.""",
"Débloque l'Orteil-7 et la Sandale, les deux armes à longue portée du Fétichistan."),
# --- défenses ---
"DURILLON": ("Durillon", """Batterie antiaérienne lourde : la défense aérienne podolaise est réputée imprenable.
Des salves de deux missiles guidés, à onze cases.
Dure comme de la corne.""",
"Deux ou trois Durillons suffisent à fermer le ciel au-dessus d'une base."),
"HALLUX": ("Batterie Hallux", """Batterie côtière : un canon lourd logé dans un gros orteil (hallux, en latin).
Le port d'Hortielle est l'un des plus grands du monde ; il est bien gardé.
Longue portée contre les navires et les blindés.""",
"Placez-la sur la côte face à la mer, ou sur l'axe d'arrivée des blindés."),
"COUP.DE.PIED": ("Coup de Pied", """Une jambe mécanique géante qui écrase tout ce qui s'approche.
Le pied tombe, la terre tremble.
La défense la plus littérale du Fétichistan.""",
"Au contact seulement (2,5 cases), mais elle écrase infanterie et véhicules par groupes : placez-la devant les entrées de la base, derrière un Talonnier qui attire l'ennemi."),
# --- bâtiment de l'aviation ---
"AEROPORT.HORTIELLE": ("Aéroport d'Hortielle", """L'aéroport de la capitale, l'un des plus fréquentés d'Océanie.
La tour de contrôle porte un pied d'or qui tourne comme un radar.
Les jets privés des clients de la banque y côtoient les chasseurs de l'armée.""",
"Indispensable pour la Plante et le Talon d'Achille, qui viennent s'y réarmer. Construisez-le loin du front."),
# --- aviation ---
"PLANTE": ("Plante", """Chasseur de supériorité aérienne : sa voilure a la forme d'une plante de pied, orteils à l'avant.
Le plus rapide du ciel.
Il ne tire que sur ce qui vole, mais il ne le rate pas.""",
"Gardez quelques Plantes au-dessus de la base et de la flotte : elles abattent hélicoptères et bombardiers avant qu'ils ne frappent. Inutiles contre les cibles au sol."),
"TALON.ACHILLE": ("Talon d'Achille", """Avion furtif d'attaque : invisible tant qu'il ne tire pas.
Une flèche dorée est plantée dans son talon : c'est son point faible, et tout le monde le sait.
Deux salves de missiles de précision, puis retour à l'aéroport.""",
"Visez ce qui coûte cher : chars lourds, navires, défenses. Il redevient visible en tirant : ne le laissez pas traîner au-dessus de la DCA ennemie. 4 au maximum."),
"MOLLET": ("Mollet", """Drone de reconnaissance à quatre rotors : un mollet couché, le pied en guise de dérive.
Il reste en vol stationnaire là où on l'envoie.
Ses caméras voient très loin, même les unités camouflées.""",
"Placez-le au-dessus d'un passage ou d'une base ennemie : il sert d'yeux à l'Orteil-7, à la Sandale et à l'Ongle. Il n'a pas d'arme et les systèmes anti-drone l'abattent."),
# --- marine ---
"SEMELLE": ("Semelle", """Sous-marin d'attaque : une grosse semelle crantée, le pied noir par-dessus.
Plus rapide et mieux armé que le sous-marin soviétique.
Le Fétichistan a beaucoup de sous-marins.""",
"Chassez en meute : trois ou quatre Semelles coulent n'importe quel navire. Méfiez-vous des destroyers et des frégates, qui les détectent."),
"ONGLE": ("Ongle", """Sous-marin lanceur de missiles : sur son dos, un ongle géant percé de silos dorés.
Il frappe la terre de très loin, puis replonge.
Ses missiles se défendent aussi contre l'aviation.""",
"Restez au large et bombardez les défenses côtières et les bâtiments ; il lui faut des yeux (Mollet, Panard). Escortez-le de Semelles contre les navires."),
"BUNION": ("Bunion", """Frégate antiaérienne. À la proue, un énorme oignon couleur chair : c'est le radar.
Salves de missiles sol-air, grenades anti-sous-marines.
Elle repère les sous-marins ennemis.""",
"La couverture aérienne de la flotte : un Bunion accompagne chaque groupe de sous-marins."),
"PANTOUFLE": ("Pantoufle", """Mini-sous-marin des agents du FIRO : une pantoufle à pompon, invisible en plongée.
Trois fantassins à bord.
Il s'approche des côtes ennemies sans bruit, en chaussons.""",
"Embarquez des agents du FIRO ou des Phalanges, longez la côte jusqu'à une plage près de la base ennemie et débarquez-les là où personne ne regarde."),
# --- lot 3 ---
"MAXI.PANARD": ("Maxi Panard", """« Les unités, elles ont des maxi panards. » Celui-ci les a plus grands que tout le monde.
Un marcheur géant sur deux pieds énormes, qui marche sur les véhicules ennemis et les écrase.
Ses coups de pied démolissent les bâtiments, ses mitrailleuses fauchent l'infanterie.
Quand il marche, le sol tremble : tout ennemi au sol trop près de ses pieds est piétiné.""",
"Un seul par armée : envoyez-le à travers les colonnes de chars ennemis, qu'il écrase en marchant, puis sur la base. Il ne voit pas venir l'aviation : escortez-le d'Escarpins. Vos propres véhicules ne sont pas écrasés, mais ils lui barrent le passage. Le piétinement épargne les alliés : faites-le marcher au milieu des défenses ennemies."),
"TEMPLE.PIED": ("Temple du Grand Pied", """Le cœur religieux d'Hortielle : un pied d'or géant flotte au-dessus de l'autel.
Quand les prêtres l'invoquent, le Grand Pied descend du ciel.
Il remplace le silo nucléaire allié.""",
"Porte la super-arme du Fétichistan. Construisez-le au fond de la base et protégez-le : tous les joueurs voient le compte à rebours."),
# --- Semelle céleste ---
"CALE.SEMELLE": ("Cale de la Semelle céleste", """Dans une cale sèche d'Hortielle, on assemble la Semelle céleste : une semelle géante qui vole sur seize rotors.
La coque, le pont d'envol et l'île de commandement montent à mesure que l'argent arrive.
Porte-avions : 12 avions de tous les pays (20 avec le hangar agrandi), réarmés et réparés.
Transport géant : 60 unités, chars compris, débarquées ou parachutées.
Base mobile : posée sur 5×5 cases plates (touche F), elle construit, produit et répare à 8 cases.
4 railguns (auto à 12 cases, cible désignée à 26), DCA, mitrailleuses ; 500 000 PV.
Modules, posée : hangar agrandi (3 000 $), bouclier d'énergie de 150 000 points (4 000 $).""",
"C'est l'objectif d'une partie : posez la cale au cœur de la base, entourez-la d'ateliers alimentés (6 au plus) et de défenses, et demandez à vos alliés d'en bâtir aussi. Une fois sortie, la Semelle ne combat pas seule : elle reste derrière l'offensive, ravitaille l'aviation alliée, débarque ou parachute une armée entière et frappe les blindés de loin avec ses railguns. Escortez-la contre l'aviation ennemie. Une seule Semelle à la fois."),
"ATELIER.SEMELLE": ("Atelier de la Semelle", """Halles à sheds, cheminées, rouleaux de gomme : les ateliers fabriquent les pièces de la Semelle céleste.
Tous les pays peuvent en bâtir autour d'une cale alliée.
Chaque atelier alimenté verse 20 $ par seconde de l'argent de son propriétaire.""",
"Placez-les à 5 cases au moins les uns des autres, à 12 cases au plus de la cale : une base étalée, plus longue à défendre. Coupez le courant d'un atelier et il s'arrête ; s'il tombe, la construction ralentit. Allié du Fétichistan : bâtissez-en un ou deux, c'est votre argent qui accélère la Semelle."),
}
