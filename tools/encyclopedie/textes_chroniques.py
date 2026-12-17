"""Chroniques des pays fictifs : histoire commune, grands personnages et histoire des unités.

Mêmes textes que dans le jeu : les paragraphes d'histoire des infobulles (Buildable.Description)
et des descriptions de pays (common/rules.yaml). Les citations de l'écran de chargement sont lues
directement dans mods/fictifs/chroniques.txt.
"""

HISTOIRE_COMMUNE = [
"La guerre contre le 4e Reich est le grand événement de l'histoire des pays fictifs. Le Reich occupa la Rubénie, dont la capitale Kardova subit un long siège, puis l'Ananthanie.",
"Les armées alliées, menées par les raids elielistanais, lancèrent la Grande Invasion de la Rubénie puis la libération de l'Ananthanie. L'Australouis tint la mer pendant toute la guerre ; le Fétichistan resta neutre et finança les deux camps.",
"Depuis, la Rubénie bétonne (« plus jamais occupés »), l'Ananthanie gagne toutes ses batailles en sept minutes, par tradition, et le traité d'Hortielle, signé par toutes les armées du monde, reste protégé par le secret bancaire.",
]

# Les noms des grands personnages sont tous des anagrammes.
PERSONNAGES = {
"Elielistan": ("eliel barbu covantes", "Esteban Cuervo-Llabi (général), Isabel Cuervo Blante (présidente), Abel Cortés Bulvaine (ingénieur en chef de l'Aguila Nuclear), Octavia Bersel-Lubén (opérations spéciales), Lucas Belabert-Vineo (fusilier Aguila), Benito Vela Cubarles (pilote de Gavilán), Vicente Barbal Lusoé (pilote de Harpía)"),
"Rubénie": ("ruben diallo", "Leonid Brula (maréchal), Danilo Bruel (général), Ilona Brudel (intendante de la logistique), Branilo Dulé (Second Galactique), Radul Belino (artillerie lourde), Odilla Brune (génie)"),
"Australouis": ("louis gillot", "Sol Guilliot (amiral), Guillo Tilos (cartographe royal), Tullio Gilos (directeur des usines), Gil Louistol (le Révolutionnaire), Lili Gostoul (as de l'aéronavale)"),
"Ananthanie": ("nathan fernandez", "Nazendra Fanthen (Premier ministre), Zarathen Fendann (chef d'état-major), Dhanzé Fernantan (Institut d'innovation), Fazendra Nathenn (opérateur Nayrak), Thanzen Fernanda (amirale), Nandrea Fenthanz (ministre des Finances), Zennath Fandrane (génie ferroviaire)"),
"Fétichistan": ("matthieu perraut", "Pierre Tutu-Matha (maire d'Hortielle), Arthur Tempiteau (chef du FIRO), Maïté Ruth-Prateu (gouverneure de la Banque d'Hortielle), Ruth Ampère-Tatui (directrice de l'Académie), Théa Murat-Puiter (grande prêtresse du Temple du Grand Pied)"),
}

# Histoire et citation de chaque pays (descriptions du lobby).
HISTOIRE_PAYS = {
"Elielistan": "République présidentielle des hauts plateaux. Pendant la guerre contre le 4e Reich, ses raids ont mené la Grande Invasion de la Rubénie et la libération de l'Ananthanie. La doctrine citée plus haut est du général Esteban Cuervo-Llabi.",
"Rubénie": "Occupée par le 4e Reich, libérée au prix fort, la Rubénie a juré de ne plus jamais céder un mètre. Depuis, elle bétonne : elle compte plus de bunkers que d'habitants. « Si ça tient, touche à rien. » — Maréchal Leonid Brula, à l'ingénieur qui voulait repeindre son bunker",
"Australouis": "Archipel dont la carte change toutes les 2 minutes 50 : le Mothership y fait naître des îles. Sa flotte a tenu la mer pendant toute la guerre contre le 4e Reich. « Il n'y avait pas d'île ici hier ? Maintenant, il y en a une. Vous êtes chez nous. » — Amiral Sol Guilliot, à l'ambassadeur rubénien",
"Ananthanie": "Démocratie parlementaire très stable, libérée du 4e Reich en sept minutes. Depuis, toutes ses batailles durent sept minutes, par tradition. « Une bataille, c'est sept minutes. Les six premières, on prend le thé. » — Zarathen Fendann, chef d'état-major",
"Fétichistan": "Ville-État d'Océanie, sur un ancien volcan, fondée par les fétichs, qui chaussaient du 67. Neutre pendant la guerre contre le 4e Reich : elle a financé les deux camps. « Le FIRO n'existe pas, et il vous remercie de votre visite. » — Arthur Tempiteau, chef du FIRO",
}

# Histoire des unités et bâtiments (infobulles), par clé d'acteur.
HISTOIRE = {
# Elielistan
'GAVILAN': "Véhicule clé de la Grande Invasion de la Rubénie et de la libération de l'Ananthanie, pendant la guerre contre le 4e Reich. Les vétérans jurent qu'il franchissait la frontière avant que la guerre soit déclarée.",
'CONDOR': "Pendant la libération de l'Ananthanie, les Cóndor ont déposé 312 Jaguar derrière les lignes du 4e Reich. Ils en ont repris 311 ; le dernier est devenu un monument.",
'JAGUAR': "Premier char entré dans Kardova, la capitale rubénienne occupée, lors de la Grande Invasion. Il en est ressorti quatre secondes plus tard : doctrine oblige.",
'AGUILA.NUCLEAR': "Né d'un pari de l'ingénieur Abel Cortés Bulvaine : « un char lourd aussi rapide qu'un char léger ». Il a gagné le pari, mais personne n'ose s'approcher pour le payer.",
'PALACIO': "Reconstruit trois fois depuis la guerre contre le 4e Reich. Selon la tradition, le premier ordre prioritaire de chaque quinquennat sert à commander le café.",
'NATHAN': "Officiellement, il n'a jamais existé. Officieusement, il a marqué au laser le quartier général du 4e Reich, puis sa cantine, « par erreur ».",
'CAZADOR': "Un Cazador n'a jamais reçu l'ordre de fin de la guerre contre le 4e Reich. On dit qu'il attend toujours, immobile, quelque part dans les rochers.",
'PELICANO': "Le Pelícano a largué la 3e brigade aéroportée sur la Rubénie occupée. Elle a touché le sol avant d'avoir reçu son ordre de mission.",
'TRUENO': "Pendant la Grande Invasion, une batterie de Trueno a changé 214 fois de position en une journée. Elle n'a jamais été touchée, ni retrouvée par son ravitaillement.",
'B2.SPIRIT': "Deux exemplaires seulement. Un troisième a existé : il est si furtif que l'armée elielistanaise le cherche toujours.",
# Rubénie
'SICATIENT': "Son nom vient de la phrase du maréchal Leonid Brula, devenue la devise nationale au lendemain de la libération. Les équipages n'en changent jamais les réglages, ni la peinture.",
'FORTERESSE': "Conçu après l'occupation par le 4e Reich, avec un cahier des charges d'une seule ligne : « ne plus jamais reculer ». Il n'avance guère non plus.",
'TUNNELIER.AVANCE': "Baptisé d'après le grand ingénieur des canaux. Le général Danilo Bruel en fit construire un en sacrifiant toute son économie, juste avant qu'une bombe atomique ne tombe dessus.",
'SECOND.GALACTIQUE': "Le grade de Premier Galactique a été supprimé après la guerre contre le 4e Reich. Personne ne sait pourquoi, et aucun Second Galactique n'accepte d'en parler.",
'BP42': "Le BP-42 a ravitaillé Kardova pendant tout le siège du 4e Reich. Son équipage affirme qu'il roulait si lentement que la voie avait le temps d'être réparée devant lui.",
'TUNNELIER': "Pendant la libération, un Tunnelier a émergé au milieu d'un état-major du 4e Reich. Les dix chasseurs antichars sont sortis en s'excusant d'être en avance.",
'QG.RUB': "Le QG du maréchal Brula n'a jamais été repeint. Un ingénieur a essayé, une fois ; on a construit un bunker exprès pour lui.",
'ARTILLERIE.LOURDE': "La « Vieille Tante » de Kardova a tiré sans interruption pendant toute la guerre contre le 4e Reich. On ne l'a déplacée qu'une fois : de deux mètres, pour passer le balai.",
'RAVITAILLEUR': "Huit fantassins, une bâche et la soupe chaude. Selon l'intendante Ilona Brudel, le Ravitailleur a gagné plus de batailles que tous les chars rubéniens réunis.",
'BUNKER.RUB': "La Rubénie compte plus de bunkers que d'habitants. Le recensement continue : on cherche encore qui vit dans le 4 812e.",
# Australouis
'CHEAPER': "Produit à 41 000 exemplaires pendant la guerre contre le 4e Reich. Aucun n'a jamais gagné un duel. Tous ensemble, ils ont gagné la guerre.",
'REVOLUTIONNAIRE': "Gil Louistol, le premier Révolutionnaire, a fait changer de camp une division entière du 4e Reich en lui promettant des vacances à la plage.",
'MOTHERSHIP': "Les cartographes de l'archipel ont renoncé à publier un atlas : depuis la mise en service du Mothership, il est périmé avant l'impression.",
'CORMORAN': "Inventé par un pompier de l'archipel qui trouvait dommage d'écoper la mer pour rien. Ceux qui le croisent oublient tout ce qu'ils savaient, parfois même leur mot de passe.",
'ALBATROS': "Lili Gostoul a abattu 23 bombardiers du 4e Reich avec un Albatros, puis elle a apponté sur le mauvais porte-avions. Il était ennemi ; il ne l'est pas resté longtemps.",
'MOUSTIQUE': "Né d'un essai raté de drone de livraison de pizzas. Les clients ne recevaient rien ; les chars, si.",
'BALEINE': "La Baleine a évacué onze mille civils des îles bombardées par le 4e Reich. Elle n'a toujours aucune arme : l'archipel dit qu'elle n'en a jamais eu besoin.",
'L0U15': "Son nom vient d'une faute de frappe sur le bon de commande. L'amirauté a jugé que la corriger coûterait plus cher qu'un destroyer.",
'WARTHOG': "Le bruit de son canon est classé au patrimoine sonore de l'archipel. Les tankistes ennemis le classent autrement.",
'PORTE.AVIONS.AUS': "Le Southern Cross a tenu la mer pendant toute la guerre contre le 4e Reich. Son équipage n'a jamais revu le même port : à chaque escale, le Mothership avait ajouté une île.",
# Ananthanie
'THAL': "Les Thal de la libération ont repris la capitale au 4e Reich en sept minutes. Le chronomètre est exposé au Haut Commandement.",
'NAYRAK': "Le premier Nayrak était champion national de course de drones. Il a remporté la finale en passant par la trappe d'un char ennemi.",
'LUNKRA': "Le Lunkra orne le billet de 100 ananths. À Hortielle, ce billet paie tout juste un café.",
'KARNVASHA': "Sa tourelle est inhabitée : l'équipage a refusé d'y entrer après avoir lu le rapport des essais de tir. Il conduit depuis la caisse et s'en porte beaucoup mieux.",
'AGNAR': "Son premier missile de croisière a manqué sa cible d'essai de trois centimètres. L'Institut d'innovation a présenté ses excuses officielles au Parlement.",
'HAUT.COMMANDEMENT': "Dans la tour de verre, une horloge ne compte que jusqu'à sept minutes. Elle a été offerte par les vétérans de la libération de l'Ananthanie.",
'LUNKRAVYN': "Si furtif que son premier défilé militaire s'est tenu devant des tribunes perplexes : personne ne l'a vu passer.",
'GUSTAV': "Pris dans les arsenaux du 4e Reich à la libération. L'Ananthanie a gardé le canon, et le nom : il fait plus peur en allemand.",
'VIDRA': "Pendant la libération, un Vidra a percé les lignes du 4e Reich si vite qu'il a atteint la frontière avant l'annonce de la victoire.",
'INSTITUT': "Fondé au lendemain de la libération avec une seule consigne : ne plus jamais être en retard d'une invention. Depuis : le Vidrakarn, l'Ananta et la machine à café sans fil.",
# Fétichistan
'TALONNIER': "Chaque Talonnier signe un contrat de confidentialité avant son engagement, et un autre avant de lire le premier.",
'AGENT.FIRO': "Pendant la guerre contre le 4e Reich, un agent du FIRO a été deux ans cuisinier à l'état-major ennemi. Le Reich a perdu la guerre ; le cuisinier a gagné une étoile au guide.",
'CHAUSSETTE': "Le FIRO a perdu sa jumelle en 1931. Les recherches continuent, dans le plus grand secret.",
'SANDALE': "Une seule par armée : la seconde Sandale de la paire est gardée au Temple du Grand Pied, pour le jour où il faudra vraiment courir.",
'MAXI.PANARD': "Le prototype a traversé Hortielle en ligne droite, de l'Académie jusqu'au port. La ville a reconstruit trois quartiers et donné son nom à l'avenue ainsi tracée.",
'BANQUE.HORTIELLE': "Pendant la guerre contre le 4e Reich, la banque a financé les deux camps. Les deux camps lui doivent encore des intérêts.",
'TEMPLE.PIED': "Les fétichs descendent d'un ancêtre qui chaussait du 67. Son empreinte est sous l'autel : les pèlerins y mesurent leur pied et repartent humbles.",
'ORTEIL7': "Le premier Orteil-7 a été tiré pour fêter la fin de la guerre contre le 4e Reich. Personne ne sait où il est tombé ; le Reich ne s'est jamais relevé.",
'TALON.ACHILLE': "Les pilotes ennemis visent toujours la flèche dorée plantée dans son talon. Ils la touchent rarement : il faut d'abord le voir.",
'PHALANGE': "Une Phalange a un jour piraté un char du 4e Reich pour lui faire jouer l'hymne podolais. Le char a été décoré à titre posthume.",
'COUP.DE.PIED': "Il y en a un à chaque coin de rue d'Hortielle, « pour garder la neutralité ». Les touristes le prennent en photo ; les armées ennemies, rarement deux fois.",
'TONG': "L'été est éternel à Hortielle : la Tong est le seul transport de troupes au monde homologué pour la plage.",
}
