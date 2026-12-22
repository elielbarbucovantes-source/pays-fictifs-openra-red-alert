# Comparatif d'équilibrage — Pays fictifs

Généré automatiquement par `outils/analyse_equilibrage.py` à partir de la base `~/pays-fictifs-parties` (1150 combats d'unités, 146 types d'unités engagés).

**Lecture.** *Égal* : même nombre d'unités de chaque côté (5 contre 5, 3 contre 3 au-delà de 1 600 $). *Coût égal* : environ 4 000 $ de chaque côté (le nombre d'unités suit le prix). *Sous-nombre* : l'unité est à 60 % de l'effectif adverse (3 contre 5, 2 contre 3). *Surnombre* : l'inverse. Taux de victoire : victoire = 1, égalité (temps écoulé, les deux camps survivent) = ½. *Efficacité* : valeur ennemie détruite / valeur perdue (coût × PV) ; > 1 = rentable. Les adversaires sont choisis de coût proche dans les autres pays, même domaine (sol, air, mer) ; les avions affrontent aussi des unités au sol. Combats sans IA (ordre « chasser »), donc la micro-gestion ne compte pas.

## 1. Par faction (combats d'unités)

| Faction | Combats | Victoires à égalité de nombre | À coût égal | En sous-nombre | En surnombre | Efficacité moyenne | Unités testées |
|---|---|---|---|---|---|---|---|
| Elielistan | 662 | 52 % | 51 % | 27 % | 75 % | 1.24 | 39 |
| Rubenie | 487 | 55 % | 47 % | 26 % | 73 % | 1.02 | 30 |
| Australouis | 521 | 48 % | 53 % | 27 % | 70 % | 0.96 | 28 |
| Ananthanie | 526 | 50 % | 50 % | 31 % | 74 % | 0.97 | 31 |
| Fetichistan | 491 | 48 % | 49 % | 31 % | 68 % | 0.88 | 26 |

*Les unités communes (ex. ingénieur, char léger allié) comptent pour chaque pays qui peut les construire.*

## 2. Par unité

### Elielistan

| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |
|---|---|---|---|---|---|---|---|---|
| Fusilier Aguila (`aguila`) | 130 | sol | 20 | 71 % (7) | 60 % (5) | 0 % (3) | 80 % (5) | 1.56 |
| Medic (`medi`) | 200 | sol | 17 | 36 % (11) | 0 % (2) | 0 % (2) | 0 % (2) | 0.27 |
| Explorador (Recon Aguila) (`explorador`) | 250 | sol | 20 | 40 % (10) | 50 % (4) | 25 % (4) | 50 % (2) | 0.57 |
| Wagon rapide léger (`wagon.leger.eli`) | 250 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Avispa (`avispa`) | 300 | air | 15 | 25 % (8) | 100 % (3) | 0 % (3) | 100 % (1) | 1.86 |
| Cazador (`cazador`) | 350 | sol | 20 | 20 % (5) | 20 % (5) | 0 % (3) | 86 % (7) | 0.63 |
| Wagon rapide lourd (`wagon.lourd.eli`) | 400 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Gavilán (`gavilan`) | 450 | sol | 17 | 86 % (7) | 75 % (4) | 33 % (3) | 100 % (3) | 2.53 |
| Mechanic (`mech`) | 500 | sol | 20 | 43 % (7) | 17 % (6) | 33 % (3) | 50 % (4) | 0.37 |
| Spy (`spy`) | 500 | sol | 16 | 25 % (8) | 33 % (3) | 0 % (3) | 50 % (2) | 0.48 |
| Pico (`pico`) | 550 | air | 18 | 56 % (9) | 40 % (5) | 33 % (3) | 100 % (1) | 0.81 |
| Vigía (`vigia`) | 650 | sol | 30 | 50 % (6) | 40 % (5) | 0 % (3) | 80 % (5) | 1.05 |
| Centinela (`centinela`) | 700 | mer | 19 | 70 % (10) | 100 % (3) | 50 % (4) | 50 % (2) | 4.08 |
| Locomotive rapide (`locomotive.eli`) | 700 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Jaguar (`jaguar`) | 800 | sol | 23 | 100 % (6) | 50 % (6) | 25 % (4) | 100 % (5) | 2.87 |
| Halcón AT (`halcon`) | 850 | sol | 26 | 44 % (9) | 29 % (7) | 0 % (3) | 86 % (7) | 0.93 |
| Garra (`garra`) | 900 | air | 26 | 44 % (9) | 60 % (5) | 50 % (6) | 50 % (6) | 1.65 |
| Trueno (`trueno`) | 950 | sol | 26 | 57 % (7) | 43 % (7) | 0 % (3) | 100 % (8) | 1.42 |
| Wagon-citerne de kérosène (`wagon.carburant`) | 1000 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Tiburón (`tiburon`) | 1100 | mer | 40 | 57 % (14) | 50 % (10) | 50 % (6) | 70 % (10) | ∞ |
| Wagon-atelier aérien (`wagon.atelier.aerien`) | 1200 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Carro Aguila (`carro.aguila`) | 1300 | sol | 21 | 67 % (6) | 100 % (4) | 0 % (3) | 100 % (4) | 1.73 |
| Lanzador Aguila (`lanzador`) | 1300 | sol | 17 | 33 % (6) | 25 % (4) | 0 % (3) | 100 % (4) | 0.90 |
| Tormenta (`tormenta`) | 1300 | mer | 30 | 44 % (16) | 50 % (6) | 33 % (3) | 80 % (5) | 1.43 |
| Black Hawk (`blackhawk`) | 1500 | air | 22 | 57 % (7) | 40 % (5) | 33 % (3) | 57 % (7) | 1.00 |
| Locomotive du train aérien (`locomotive.aerienne`) | 1500 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Nathan (`nathan`) | 1500 | sol | 17 | 43 % (7) | 25 % (4) | 33 % (3) | 67 % (3) | 0.88 |
| Tanya (`e7`) | 1500 | sol | 31 | 50 % (18) | 60 % (5) | 33 % (3) | 80 % (5) | 1.04 |
| Wagon de munitions (`wagon.munitions`) | 1500 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Caimán (`caiman`) | 1600 | sol | 27 | 35 % (17) | 75 % (4) | 67 % (3) | 100 % (3) | 1.22 |
| Harpía (`harpia`) | 1600 | air | 17 | 62 % (8) | 25 % (4) | 0 % (3) | 50 % (2) | 1.17 |
| Bombardier tactique (`bombardier.tactique`) | 2000 | air | 27 | 43 % (7) | 44 % (9) | 33 % (3) | 50 % (8) | 0.52 |
| Longbow (`heli`) | 2000 | air | 20 | 80 % (5) | 83 % (6) | 75 % (4) | 100 % (5) | 10.12 |
| Krajina Ekspres (`krajina`) | 2200 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.15 |
| Kirov (`kirov`) | 2500 | air | 29 | 55 % (11) | 67 % (6) | 50 % (4) | 50 % (8) | 1.44 |
| Aguila Nuclear (`aguila.nuclear`) | 2600 | sol | 25 | 54 % (13) | 100 % (4) | 0 % (3) | 100 % (5) | 1.36 |
| B-2 Spirit (`b2.spirit`) | 2800 | air | 22 | 73 % (11) | 50 % (6) | 50 % (4) | 0 % (1) | 1.40 |
| Locomotive nucléaire (`locomotive.nucleaire`) | 3000 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.05 |
| Porte-avions Aguila (`porta.aguila`) | 3000 | mer | 22 | 70 % (10) | 50 % (4) | 25 % (4) | 75 % (4) | 2.20 |

*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*

Non engagées en combat (sans arme, trains, transport, ou pas encore tirées) : aguila.carrier, barcaza, condor, e6, harv, ingenieur.cpc, lst, mcv, mnly, pelicano, tran, truk.


### Rubenie

| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |
|---|---|---|---|---|---|---|---|---|
| Fusilier rubénien (`fusilier`) | 120 | sol | 16 | 57 % (7) | 0 % (3) | 0 % (3) | 100 % (3) | 1.05 |
| Grenadier (`grenadier`) | 180 | sol | 17 | 43 % (7) | 25 % (4) | 33 % (3) | 33 % (3) | 0.74 |
| Attack Dog (`dog`) | 200 | sol | 21 | 75 % (12) | 75 % (4) | 100 % (2) | 100 % (3) | 2.12 |
| Wagon logistique léger (`wagon.leger.rub`) | 200 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Wagon logistique lourd (`wagon.lourd.rub`) | 300 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Éclaireur (`eclaireur`) | 300 | sol | 18 | 50 % (6) | 25 % (4) | 0 % (3) | 80 % (5) | 0.75 |
| Chasseur antichar (`chasseur.at`) | 350 | sol | 18 | 30 % (10) | 33 % (3) | 0 % (3) | 100 % (2) | 0.63 |
| Véhicule de reconnaissance (`reco.rub`) | 450 | sol | 16 | 71 % (7) | 100 % (3) | 33 % (3) | 100 % (3) | 2.15 |
| Locomotive logistique (`locomotive.rub`) | 600 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Lance-roquettes multiple (`lrm`) | 700 | sol | 16 | 86 % (7) | 100 % (3) | 100 % (3) | 100 % (3) | 5.89 |
| Véhicule antiaérien (`aa.rub`) | 700 | sol | 24 | 75 % (8) | 100 % (3) | 0 % (3) | 100 % (3) | 2.74 |
| Canon automoteur (`canon.auto`) | 1000 | sol | 22 | 40 % (10) | 33 % (3) | 0 % (3) | 75 % (4) | 0.71 |
| Char de contre-attaque (`contreattaque`) | 1000 | sol | 17 | 71 % (7) | 67 % (3) | 0 % (3) | 100 % (4) | 1.83 |
| Escorteur (`escorteur`) | 1000 | mer | 29 | 43 % (7) | 50 % (8) | 25 % (4) | 60 % (10) | 0.58 |
| Sous-marin (`sous.marin`) | 1000 | mer | 29 | 53 % (15) | 50 % (6) | 60 % (5) | 67 % (3) | ∞ |
| Chaland lourd (`chaland.rub`) | 1100 | mer | 24 | 56 % (9) | 43 % (7) | 0 % (3) | 40 % (5) | 0.62 |
| Lance-missiles mobile (`lancemissile`) | 1300 | sol | 23 | 33 % (6) | 0 % (4) | 0 % (3) | 75 % (4) | 0.78 |
| « Si ça tient, touche à rien » (`sicatient`) | 1350 | sol | 16 | 62 % (8) | 67 % (3) | 0 % (3) | 100 % (2) | 1.08 |
| Artillerie lourde (`artillerie.lourde`) | 1600 | sol | 20 | 20 % (10) | 75 % (4) | 33 % (3) | 33 % (3) | 0.58 |
| Intercepteur (`intercepteur`) | 1600 | air | 21 | 77 % (13) | 100 % (3) | 75 % (4) | 100 % (1) | 2.93 |
| Frégate lance-missiles (`fregate`) | 1700 | mer | 28 | 60 % (15) | 20 % (5) | 0 % (3) | 80 % (5) | 1.19 |
| Avion d'attaque (`avion.attaque`) | 1800 | air | 21 | 71 % (7) | 20 % (5) | 40 % (5) | 75 % (4) | 1.06 |
| Chasseur polyvalent (`chasseur.poly`) | 2000 | air | 19 | 50 % (12) | 0 % (2) | 0 % (2) | 33 % (3) | 0.51 |
| Second Galactique (`second.galactique`) | 2000 | sol | 17 | 22 % (9) | 33 % (3) | 0 % (3) | 50 % (2) | 0.29 |
| Zaamurets (`zaamurets`) | 2200 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.17 |
| BP-42 (`bp42`) | 2400 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.02 |
| Porte-avions rubénien (`porte.avions.rub`) | 2500 | mer | 27 | 50 % (10) | 43 % (7) | 67 % (3) | 57 % (7) | 0.54 |
| Char lourd de forteresse (`forteresse`) | 2600 | sol | 22 | 45 % (11) | 40 % (5) | 0 % (3) | 100 % (3) | 0.90 |
| Bastion roulant (`bastion`) | 3000 | sol | 21 | 67 % (9) | 60 % (5) | 33 % (3) | 75 % (4) | 1.91 |
| BP-43 (`bp43`) | 4500 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.03 |

*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*

Non engagées en combat (sans arme, trains, transport, ou pas encore tirées) : avion.reco, e6, harv, ingenieur.cpc, lst, mcv, ravitailleur, rubenla.den, truk, tunnelier, tunnelier.avance, vehicule.logistique.


### Australouis

| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |
|---|---|---|---|---|---|---|---|---|
| Rifle Infantry (`e1`) | 100 | sol | 16 | 86 % (7) | 33 % (3) | 0 % (3) | 100 % (3) | 1.49 |
| Grenadier (`e2`) | 160 | sol | 17 | 0 % (7) | 50 % (4) | 33 % (3) | 33 % (3) | 0.64 |
| Moustique (`moustique`) | 250 | air | 20 | 44 % (9) | 40 % (5) | 25 % (4) | 50 % (2) | 1.16 |
| Flamethrower (`e4`) | 300 | sol | 15 | 88 % (8) | 100 % (3) | 67 % (3) | 100 % (1) | 4.57 |
| Rocket Soldier (`e3`) | 300 | sol | 18 | 71 % (7) | 50 % (4) | 0 % (3) | 75 % (4) | 1.18 |
| Wagon côtier léger (`wagon.leger.aus`) | 300 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Cheaper (`cheaper`) | 350 | sol | 18 | 60 % (10) | 100 % (3) | 0 % (3) | 100 % (2) | 1.81 |
| Wagon côtier lourd (`wagon.lourd.aus`) | 400 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Gunboat (`pt`) | 500 | mer | 19 | 60 % (10) | 40 % (5) | 33 % (3) | 0 % (1) | 1.82 |
| Ranger (`jeep`) | 500 | sol | 17 | 67 % (9) | 67 % (3) | 100 % (2) | 100 % (3) | 2.17 |
| Wagon porte-bateaux (`wagon.bateaux`) | 600 | rail | 4 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Locomotive côtière (`locomotive.aus`) | 800 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Artillery (`arty`) | 850 | sol | 20 | 46 % (13) | 67 % (3) | 0 % (3) | 100 % (1) | 0.86 |
| Medium Tank (`2tnk`) | 850 | sol | 43 | 27 % (26) | 86 % (7) | 0 % (3) | 83 % (6) | 1.14 |
| L-0U15 (`l0u15`) | 900 | mer | 22 | 25 % (8) | 40 % (5) | 25 % (4) | 80 % (5) | 0.62 |
| Cormoran (`cormoran`) | 1000 | air | 24 | 43 % (7) | 50 % (6) | 50 % (6) | 80 % (5) | 1.26 |
| Destroyer (`dd`) | 1000 | mer | 23 | 50 % (10) | 50 % (6) | 25 % (4) | 67 % (3) | 0.82 |
| Black Hawk (`mh60`) | 1500 | air | 31 | 54 % (13) | 29 % (7) | 0 % (3) | 62 % (8) | 0.44 |
| Révolutionnaire (`revolutionnaire`) | 1500 | sol | 40 | 17 % (29) | 0 % (4) | 0 % (3) | 50 % (4) | 0.24 |
| Albatros (`albatros`) | 1900 | air | 18 | 50 % (8) | 50 % (4) | 0 % (3) | 33 % (3) | 0.73 |
| Longbow (`heli`) | 2000 | air | 20 | 80 % (5) | 83 % (6) | 75 % (4) | 100 % (5) | 10.12 |
| Porte-Drone (`porte.drone`) | 2000 | mer | 19 | 42 % (12) | 100 % (3) | 0 % (3) | 100 % (1) | 0.65 |
| Sous-marin ICBM (`sousmarin.icbm`) | 2000 | mer | 15 | 44 % (9) | 100 % (3) | 67 % (3) | – % (0) | 1.72 |
| Manta (`manta`) | 2200 | air | 18 | 89 % (9) | 40 % (5) | 33 % (3) | 100 % (1) | 3.73 |
| Cruiser (`ca`) | 2400 | mer | 23 | 45 % (11) | 40 % (5) | 0 % (3) | 75 % (4) | 1.12 |
| Warthog (`warthog`) | 2500 | air | 25 | 56 % (9) | 25 % (4) | 50 % (6) | 33 % (6) | 0.58 |
| Porte-avions Southern Cross (`porte.avions.aus`) | 3250 | mer | 19 | 55 % (11) | 33 % (3) | 0 % (3) | 50 % (2) | 0.67 |
| Mothership (`mothership`) | 3500 | mer | 22 | 57 % (14) | 50 % (4) | 33 % (3) | 100 % (1) | 1.17 |

*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*

Non engagées en combat (sans arme, trains, transport, ou pas encore tirées) : baleine, e6, harv, ingenieur.cpc, lst, mcv, mnly, mrj, thf, truk, tunnelier.avance.


### Ananthanie

| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |
|---|---|---|---|---|---|---|---|---|
| Thal (`thal`) | 125 | sol | 16 | 43 % (7) | 67 % (3) | 0 % (3) | 100 % (3) | 0.92 |
| Attack Dog (`dog`) | 200 | sol | 21 | 75 % (12) | 75 % (4) | 100 % (2) | 100 % (3) | 2.12 |
| Wagon de personnel (`wagon.leger.ana`) | 300 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Khesh-Thal (`khesh.thal`) | 400 | sol | 18 | 25 % (8) | 50 % (4) | 0 % (3) | 33 % (3) | 0.62 |
| Nayrak (`nayrak`) | 600 | sol | 26 | 22 % (9) | 0 % (3) | 0 % (3) | 100 % (1) | 0.55 |
| Wagon industriel (`wagon.industriel`) | 600 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Lunkar (`lunkar`) | 750 | sol | 17 | 38 % (8) | 0 % (3) | 0 % (3) | 50 % (2) | 0.31 |
| Vasha (`vasha`) | 750 | mer | 22 | 40 % (10) | 25 % (4) | 50 % (4) | 50 % (4) | 0.51 |
| Vidra (`vidra`) | 800 | sol | 23 | 67 % (6) | 40 % (5) | 50 % (4) | 83 % (6) | 1.79 |
| Karnthal (`karnthal`) | 950 | sol | 17 | 38 % (8) | 0 % (3) | 0 % (3) | 100 % (3) | 0.50 |
| Locomotive industrielle (`locomotive.ana`) | 950 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Ratha (`ratha`) | 1000 | sol | 17 | 88 % (8) | 100 % (3) | 33 % (3) | 100 % (2) | 2.91 |
| Ambarkesh (`ambarkesh`) | 1100 | sol | 16 | 30 % (10) | 67 % (3) | 0 % (3) | – % (0) | 0.61 |
| Ulkar (`ulkar`) | 1100 | air | 23 | 75 % (8) | 50 % (4) | 40 % (5) | 67 % (6) | 1.02 |
| Lunkra (`lunkra`) | 1250 | sol | 24 | 50 % (10) | 67 % (3) | 33 % (3) | – % (0) | 1.67 |
| Rathambar (`rathambar`) | 1250 | mer | 19 | 30 % (10) | 50 % (4) | 0 % (3) | 100 % (2) | 0.37 |
| Kheshar (`kheshar`) | 1400 | air | 20 | 75 % (8) | 40 % (5) | 33 % (3) | 50 % (4) | 1.74 |
| Mukhar (`mukhar`) | 1500 | sol | 22 | 33 % (9) | 60 % (5) | 25 % (4) | 75 % (4) | 0.70 |
| Ulmar (`ulmar`) | 1500 | mer | 23 | 73 % (11) | 60 % (5) | 50 % (6) | 100 % (1) | ∞ |
| Vidravyn (`vidravyn`) | 1500 | air | 18 | 50 % (8) | 75 % (4) | 33 % (3) | 100 % (3) | 2.09 |
| Ambarkarn (`ambarkarn`) | 1600 | mer | 21 | 50 % (10) | 50 % (4) | 25 % (4) | 67 % (3) | 0.75 |
| Agnar (`agnar`) | 1900 | sol | 21 | 31 % (13) | 33 % (3) | 0 % (3) | 100 % (2) | 0.51 |
| Karnvasha (`karnvasha`) | 2100 | sol | 22 | 67 % (12) | 100 % (4) | 100 % (3) | 100 % (3) | 2.42 |
| Agnikhesh (`agnikhesh`) | 2250 | mer | 18 | 12 % (8) | 50 % (4) | 0 % (2) | 75 % (4) | 0.45 |
| Agnivyn (`agnivyn`) | 2250 | air | 19 | 33 % (9) | 50 % (4) | 25 % (4) | 50 % (2) | 0.67 |
| Lunkravyn (`lunkravyn`) | 2500 | air | 29 | 56 % (9) | 50 % (8) | 60 % (5) | 57 % (7) | 3.32 |
| Porte-avions Ambarnath (`porte.avions.ana`) | 3250 | mer | 20 | 64 % (11) | 67 % (3) | 67 % (3) | 100 % (3) | 2.10 |
| Ananta (`ananta`) | 3750 | sol | 19 | 56 % (9) | 20 % (5) | 0 % (3) | 50 % (2) | 0.43 |
| Vidrakarn (`vidrakarn`) | 4400 | sol | 16 | 75 % (8) | 25 % (4) | 0 % (3) | 0 % (1) | 1.03 |
| Ambaroth (`ambaroth`) | 6250 | air | 21 | 64 % (11) | 60 % (5) | 60 % (5) | – % (0) | 1.91 |
| Schwerer Gustav (`gustav`) | 7500 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |

*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*

Non engagées en combat (sans arme, trains, transport, ou pas encore tirées) : e6, harv, ingenieur.cpc, lst, mcv, mnly, nayra.ambar, nayrath, truk.


### Fetichistan

| Unité | Coût | Domaine | Combats | Égal | Coût égal | Sous-nombre | Surnombre | Efficacité |
|---|---|---|---|---|---|---|---|---|
| Talonnier (`talonnier`) | 160 | sol | 16 | 56 % (9) | 100 % (3) | 100 % (3) | 100 % (1) | 2.30 |
| Medic (`medi`) | 200 | sol | 17 | 36 % (11) | 0 % (2) | 0 % (2) | 0 % (2) | 0.27 |
| Wagon de transport léger (`wagon.leger`) | 300 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Voûte (`voute`) | 400 | sol | 16 | 22 % (9) | 33 % (3) | 33 % (3) | 100 % (1) | 0.52 |
| Wagon de transport lourd (`wagon.lourd`) | 400 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Mechanic (`mech`) | 500 | sol | 20 | 43 % (7) | 17 % (6) | 33 % (3) | 50 % (4) | 0.37 |
| Agent du FIRO (`agent.firo`) | 600 | sol | 26 | 44 % (9) | 67 % (3) | 0 % (3) | 100 % (1) | 0.97 |
| Panard (`panard`) | 650 | sol | 18 | 33 % (6) | 50 % (4) | 0 % (3) | 75 % (4) | 0.61 |
| Cheville (`cheville`) | 800 | sol | 26 | 33 % (12) | 60 % (5) | 25 % (4) | 50 % (4) | 0.51 |
| Locomotive diesel (`locomotive.diesel`) | 800 | rail | 3 | – % (0) | – % (0) | – % (0) | – % (0) | 0.00 |
| Escarpin (`escarpin`) | 900 | sol | 19 | 20 % (10) | 0 % (3) | 25 % (4) | – % (0) | 0.31 |
| Phalange (`phalange`) | 900 | sol | 18 | 44 % (9) | 50 % (6) | 0 % (3) | – % (0) | 0.98 |
| Tong (`tong`) | 900 | sol | 14 | 50 % (8) | 67 % (3) | 0 % (3) | – % (0) | 0.80 |
| Semelle (`semelle`) | 1100 | mer | 35 | 52 % (21) | 60 % (5) | 50 % (6) | 67 % (3) | ∞ |
| Bunion (`bunion`) | 1300 | mer | 26 | 25 % (12) | 40 % (5) | 0 % (3) | 67 % (6) | 0.16 |
| Grand Panard (`grand.panard`) | 1300 | sol | 27 | 71 % (7) | 50 % (4) | 0 % (3) | 100 % (4) | 1.86 |
| Black Hawk (`mh60`) | 1500 | air | 31 | 54 % (13) | 29 % (7) | 0 % (3) | 62 % (8) | 0.44 |
| Tanya (`e7`) | 1500 | sol | 31 | 50 % (18) | 60 % (5) | 33 % (3) | 80 % (5) | 1.04 |
| Orteil-7 (`orteil7`) | 1800 | sol | 23 | 46 % (13) | 50 % (4) | 33 % (3) | 67 % (3) | 0.68 |
| Plante (`plante`) | 1800 | air | 17 | 80 % (10) | 100 % (3) | 67 % (3) | 100 % (1) | 5.65 |
| Longbow (`heli`) | 2000 | air | 20 | 80 % (5) | 83 % (6) | 75 % (4) | 100 % (5) | 10.12 |
| Cruiser (`ca`) | 2400 | mer | 23 | 45 % (11) | 40 % (5) | 0 % (3) | 75 % (4) | 1.12 |
| Ongle (`ongle`) | 2400 | mer | 20 | 50 % (10) | 50 % (4) | 25 % (4) | 50 % (2) | 0.84 |
| Sandale (`sandale`) | 2500 | sol | 22 | 36 % (11) | 0 % (4) | 0 % (3) | 50 % (4) | 0.45 |
| Talon d'Achille (`talon.achille`) | 2600 | air | 32 | 45 % (11) | 43 % (7) | 50 % (6) | 50 % (8) | 0.41 |
| Maxi Panard (`maxi.panard`) | 5000 | sol | 17 | 90 % (10) | 100 % (3) | 100 % (3) | 100 % (1) | 1.32 |

*Trains (domaine rail) : combats en mode « train » (train posé sur une voie contre des blindés), comptés dans « Combats » mais pas dans les colonnes de taux ; le train, immobile et à portée trop courte, perd presque toujours.*

Non engagées en combat (sans arme, trains, transport, ou pas encore tirées) : chaussette, e6, harv, ingenieur.cpc, lst, mcv, mollet, pantoufle, tran, truk.


## 3. Unités les plus et les moins rentables (≥ 3 combats)

**Les 15 plus rentables** : Ulmar (ananthanie, ∞), Semelle (fetichistan, ∞), Sous-marin (rubenie, ∞), Tiburón (elielistan, ∞), Longbow (elielistan/australouis/f, 10.12), Lance-roquettes multiple (rubenie, 5.89), Plante (fetichistan, 5.65), Flamethrower (australouis, 4.57), Centinela (elielistan, 4.08), Manta (australouis, 3.73), Lunkravyn (ananthanie, 3.32), Intercepteur (rubenie, 2.93), Ratha (ananthanie, 2.91), Jaguar (elielistan, 2.87), Véhicule antiaérien (rubenie, 2.74)

**Les 15 moins rentables** : Karnthal (ananthanie, 0.50), Spy (elielistan, 0.48), Agnikhesh (ananthanie, 0.45), Sandale (fetichistan, 0.45), Black Hawk (australouis/fetichistan, 0.44), Ananta (ananthanie, 0.43), Talon d'Achille (fetichistan, 0.41), Mechanic (elielistan/fetichistan, 0.37), Rathambar (ananthanie, 0.37), Escarpin (fetichistan, 0.31), Lunkar (ananthanie, 0.31), Second Galactique (rubenie, 0.29), Medic (elielistan/fetichistan, 0.27), Révolutionnaire (australouis, 0.24), Bunion (fetichistan, 0.16)

## 4. Parties complètes (IA) : revenus, bâtiments, armée

14 parties avec bilans minute par minute. Attention : les parties multi de la session « crashs » tournent sur le commit 559482b + correctifs de crash (0974cf3, 885fddc), donc SANS l'équilibrage Ananthanie 08a0318 (Ratha, Khesh-Thal, Lunkra), alors que les combats d'unités l'incluent.

### Revenus cumulés moyens ($)

| Faction | 5 min | 10 min | 15 min | 20 min | 30 min | 40 min |
|---|---|---|---|---|---|---|
| Elielistan | 10507 | 34788 | 61123 | 90020 | 180316 | – |
| Rubenie | 8526 | 22331 | 46676 | 73018 | 133485 | – |
| Australouis | 9627 | 32968 | 62447 | 96485 | 185570 | – |
| Ananthanie | 11040 | 36422 | 60364 | 87481 | 159889 | – |
| Fetichistan | 9317 | 30367 | 45341 | 76162 | 159757 | – |

### Nombre moyen de bâtiments

| Faction | 5 min | 10 min | 15 min | 20 min | 30 min | 40 min |
|---|---|---|---|---|---|---|
| Elielistan | 14 | 21 | 30 | 38 | 54 | – |
| Rubenie | 9 | 15 | 24 | 29 | 33 | – |
| Australouis | 13 | 21 | 31 | 41 | 51 | – |
| Ananthanie | 9 | 17 | 22 | 25 | 43 | – |
| Fetichistan | 11 | 15 | 17 | 24 | 37 | – |

### Valeur moyenne de l'armée ($)

| Faction | 5 min | 10 min | 15 min | 20 min | 30 min | 40 min |
|---|---|---|---|---|---|---|
| Elielistan | 24601 | 32331 | 41981 | 34133 | 35561 | – |
| Rubenie | 22765 | 35032 | 40924 | 48407 | 39453 | – |
| Australouis | 32996 | 54081 | 72488 | 68130 | 57535 | – |
| Ananthanie | 27382 | 35285 | 50978 | 36058 | 38750 | – |
| Fetichistan | 21531 | 34271 | 47111 | 35373 | 40453 | – |

## 5. Parties IA contre IA (solo) : victoires, bâtiments, armée

12 parties. Vainqueur estimé = survivant avec la plus grande armée + valeur tuée à l'arrêt. Les moyennes de bâtiments et d'armée comptent les joueurs éliminés (0), ce qui tire vers le bas les factions souvent éliminées.

| Faction | Parties | Victoires | Taux |
|---|---|---|---|
| Elielistan | 6 | 3 | 50 % |
| Rubenie | 5 | 4 | 80 % |
| Australouis | 5 | 3 | 60 % |
| Ananthanie | 7 | 0 | 0 % |
| Fetichistan | 3 | 2 | 67 % |

| Type d'IA | Parties | Victoires |
|---|---|---|
| desperate | 1 | 1 |
| normal | 23 | 11 |
| rush | 1 | 0 |
| turtle | 1 | 0 |

### Bâtiments (moyenne)

| Faction | 4 min | 8 min | 12 min | 16 min | 18 min |
|---|---|---|---|---|---|
| Elielistan | 10 | 16 | 18 | 22 | 24 |
| Rubenie | 11 | 15 | 20 | 25 | 26 |
| Australouis | 11 | 17 | 22 | 26 | 27 |
| Ananthanie | 8 | 11 | 11 | 10 | 10 |
| Fetichistan | 12 | 20 | 22 | 26 | 28 |

### Valeur de l'armée ($, moyenne)

| Faction | 4 min | 8 min | 12 min | 16 min | 18 min |
|---|---|---|---|---|---|
| Elielistan | 3845 | 15247 | 14290 | 21817 | 27548 |
| Rubenie | 4666 | 14574 | 17722 | 33336 | 38660 |
| Australouis | 4704 | 15724 | 18122 | 27812 | 33318 |
| Ananthanie | 7511 | 16841 | 11273 | 11873 | 8519 |
| Fetichistan | 4533 | 13913 | 21303 | 34560 | 36250 |

### Solde tués − pertes ($, moyenne)

| Faction | 4 min | 8 min | 12 min | 16 min | 18 min |
|---|---|---|---|---|---|
| Elielistan | -40 | 28 | 1570 | 7049 | 6234 |
| Rubenie | 160 | 1474 | 10124 | 17673 | 19929 |
| Australouis | 80 | -894 | 1905 | -5891 | -1951 |
| Ananthanie | -11 | 111 | -8165 | -13188 | -18024 |
| Fetichistan | -293 | -1283 | -4170 | -3163 | -643 |
