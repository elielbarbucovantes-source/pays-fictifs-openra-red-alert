# Éléments communs à tous les pays : clé de l'acteur -> (nom, lore sur 3 lignes, stratégie)
TEXTES = {
"BASE.AMPHIBIE": ("Base logistique amphibie", """Quai, hangar et tour de contrôle des opérations, à cheval sur la côte.
Elle produit les transports amphibies du pays, abrite les troupes et remplit d'elle-même dix transports à quai.
Une seule commande, et toute la flotte de débarquement part vers la plage.""",
"Envoyez vos unités dans la base (clic droit, ou point de ralliement d'une caserne ou d'une usine posé sur la base) : elle en stocke 30 à pied et 15 véhicules. Jusqu'à 10 transports à quai sont remplis automatiquement avec ce stock. Base sélectionnée, Débarquement (K) : glissez un rectangle sur la côte ennemie, tous les transports chargés partent, débarquent chacun sur leur part de la zone, puis reviennent à quai pour la vague suivante. Navette amphibie (J) : un transport fait la boucle entre deux escales (base ou plage) ; il part plein, ou après 30 s sans nouvelle unité, décharge dans le stock de la base ou débarque sur la plage, puis revient. Les troupes embarquées par la base subissent 25 % de dégâts en moins pendant 20 s après le débarquement."),
"HOBIE": ("Hobie", """Une maman en tablier, un rouleau à pâtisserie à la main, venue d'on ne sait où.
Elle n'a jamais tiré un coup de feu : elle fait des gâteaux.
Personne, dans aucune armée, n'a jamais su y résister.""",
"Ne se construit qu'avec un Biological Lab capturé, et une seule à la fois. Touche de déploiement (F) : elle pose un gâteau sur sa case (un seul à la fois ; le suivant est prêt 2 min après la fin du précédent). Toutes les unités terrestres à 10 cases, de tous les joueurs, y compris les vôtres, y courent et le mangent : on ne peut plus leur donner d'ordre et elles ne tirent plus. Chaque mangeur coûte 3 $ par seconde à son propriétaire, versés au vôtre. Le gâteau a 300 bouchées ; mangé ou détruit, les unités redeviennent libres. Ceux qui le mangent ne peuvent pas l'abîmer : pour s'en débarrasser, il faut l'artillerie, l'aviation, la marine ou les défenses. Posez-le sur le chemin d'une attaque ennemie, loin de vos propres troupes. Les IA en construisent parfois et posent le gâteau quand des ennemis approchent."),
"INGENIEUR.CPC": ("Ingénieur CPC", """L'ingénieur du Corps des ponts et chaussées : ni arme, ni peur de l'eau.
Il jette des ponts au-dessus des rivières et des bras de mer, et bétonne la mer elle-même.
Là où il passe, la carte change.""",
"Touche de déploiement (F), puis tracer sur la carte (glisser, ou deux clics) ; F de nouveau : mode suivant. Pont : de la rive vers l'autre rive, 16 travées au plus, 100 $ la travée ; retracer sur un pont coupé le complète. Béton : rectangle de 8 × 8 cases au plus sur l'eau, 40 $ la case, qui devient une dalle de béton constructible, bordée d'un quai. Pont ferroviaire (75 $ la travée, les trains y roulent) ou pont fortifié (300 $ la travée : tourelle antiaérienne, mitrailleuse et canon antichar en alternance) : un clic sur un de vos ponts. Les travées se réparent comme des bâtiments (un clic répare tout le pont) ; une travée détruite noie les unités terrestres qui étaient dessus. La voie d'un pont ferroviaire se raccorde aux voies des rives. Escortez-le : il ne se défend pas. Les IA s'en servent aussi (ponts vers l'ennemi, béton, fortification)."),
"AMBASSADE": ("Ambassade", """Une façade à colonnes, un drapeau bleu, et un tapis rouge que personne n'a le droit de salir.
Pendant la guerre contre le 4e Reich, c'est dans un salon comme celui-là que les pays ont juré de s'entendre.
Depuis, on y sert le même thé, et on y croit un peu moins.""",
"Il faut un ambassadeur à l'intérieur pour proposer un cessez-le-feu à n'importe quel ennemi (drapeau blanc en haut à gauche). La paix elle-même est gratuite, et celui qui accepte n'a besoin de rien. Elle se pose à 8 cases au plus de vos bâtiments ou de ceux d'un allié, et voit à 5 cases. Elle n'agrandit pas la zone constructible et ne compte pas pour survivre. Déploiement (F) ou vente : l'ambassadeur sort. Détruite : il meurt avec elle, mais les trêves déjà signées continuent. Celui qui l'a détruite perd 50 % de sa vision, unités et bâtiments, jusqu'à la fin de la partie : les unités ne tirent donc dessus que sur ordre."),
"AMBASSADEUR": ("Ambassadeur", """Haut-de-forme, écharpe bleue, et une réponse polie à tout, même aux obus.
Il a signé plus de traités de paix qu'il n'y a eu de guerres.
Il garde toujours un deuxième stylo, pour le jour où l'on trahira le premier.""",
"Se forme à la caserne une fois l'ambassade construite. Clic droit sur l'ambassade pour l'y faire entrer. Sans arme et fragile : gardez-le à l'abri. Il ne monte pas dans les transports."),
"TRANSFORMATEUR": ("Transformateur", """Un poste haute tension cerné de grillage, qui grésille et sent l'ozone.
Inventé pendant la guerre contre le 4e Reich, quand les pays partageaient leurs centrales pour tenir.
Ce que l'on ne peut plus se dire en face, on se l'envoie encore par les câbles.""",
"Il envoie ou reçoit l'énergie vendue dans le panneau Diplomatie (drapeau blanc en haut à gauche) : 10 MW pour 11 $ par minute, payés chaque seconde par l'acheteur. Reliez-le au transformateur d'un allié, ou d'un ennemi en cessez-le-feu, par des lignes haute tension ; tant que la ligne tient, l'énergie passe (+ chez l'acheteur, - chez le vendeur). Le contrat s'arrête si l'acheteur ne peut plus payer, à la fin de la trêve ou à la demande de l'un des deux. Les IA ne font pas de commerce d'énergie."),
"LIGNE.HT": ("Ligne haute tension", """Des pylônes en treillis, alignés à travers champs, d'une base à l'autre.
Les lignes de tous les pays se raccordent : les ingénieurs ont fixé la norme bien avant la guerre.
Un seul pylône à terre, et c'est une ville entière qui retombe dans le noir.""",
"Se pose en ligne, comme un mur, à partir d'un transformateur ou d'un pylône (25 $ le pylône). Vos lignes se raccordent à celles des autres joueurs : il suffit qu'une ligne touche le transformateur de l'autre ou l'une de ses lignes. Les unités passent dessous. Un pylône détruit coupe l'énergie et le paiement jusqu'à ce que la ligne soit refaite : protégez-les, ou visez ceux de l'adversaire."),
}
