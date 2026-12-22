# État du projet — ABYSSES

> Bilan des sessions du **2026-11-03** (audit, corrections, ajouts), du **2026-11-05** (passe artistique) et du **2026-11-06** (surface, coopération obligatoire, réseau local).
> Suivi détaillé tâche par tâche : [`BACKLOG.md`](../BACKLOG.md) · statut des consignes : [`CONSIGNES.md`](../CONSIGNES.md).

## Où on en est

Les **3 étages se jouent de bout en bout**, de la surface jusqu'à la remontée finale, **en solo et à 2 joueurs** dans l'éditeur. Console sans erreur ; seul avertissement : les manettes *simulées* de l'éditeur ne savent pas vibrer (sans conséquence sur le Quest).

## Mise à jour du 2026-12-22 — visuel, fluidité et réseau local, branche `feat/passe-visuelle`

Contient aussi la fusion de l'« Audit visuel P2 » de Jeremy (mer, caillebotis, bouées, final en 3 temps, combinaison plus épaisse).

| Sujet | Avant | Après |
|-------|-------|-------|
| Zones d'ombre | noir complet au bas des murs, au sol, sur les caisses | lumière d'appoint par étage : on lit toujours la forme (`AbyssPalette.fill`) |
| Couleur des lampes | tout rouge à l'étage 2, jaune qui vire au vert aux étages 3 et 4 | lumières désaturées, chaque étage garde sa teinte |
| Plafonniers | dalles unies écrêtées au blanc | diffuseur texturé (tube, verre strié), un par étage |
| Liserés des cabines et des vitres | larges bandes cyan | fins et atténués |
| Cuves du labo | cylindre vert uni | dégradé, traînées et bulles |
| Plongeurs | casque et visière en aplat fluo | peinture éclairée par la scène, visière sombre |
| Ciel de la surface | fond uni, nuages en galets, disque pâle | dégradé, soleil et halo, nuages (shader `Abysses/Sky`) |
| Potences | renfort qui finissait dans le vide | deux jambes de force jusqu'à la flèche |
| Rayon final | 3 cônes, marches visibles | un cône à bords doux |
| Flaques | taches sombres | retirées |
| Menu | boutons étirés, IP à taper | panneau arrondi, un gros bouton « Jouer ensemble », code court |
| Fluidité | les 4 modules dessinés à travers les murs | tri par module : 2 à 3 fois moins d'objets aux étages 1 à 3 ([`optimisation.md`](optimisation.md)) |
| Rejoindre en local | se mettre d'accord sur l'hôte | un seul bouton pour tous ([`reseau.md`](reseau.md)) |

Tests : solo 113/113, 2 + pupitre 95/95, rejoindre en local 14/14 (client Mac recompilé), ergonomie 505/505, tri par module 0 vue différente sur 1 344, 0 erreur de console. APK debug compilé.

**À vérifier au casque** : FPS (jamais mesurés), rejoindre à 2 vrais casques, lisibilité des zones sombres sur l'écran LCD du Quest 2.
**Tous les casques doivent recevoir le même APK** : la version réseau a changé.

## Mise à jour du 2026-12-17 (soir) — passe visuelle, branche `feat/passe-visuelle`

Partie de `fix/audit-robustesse`. Élément par élément, à partir des captures (`docs/captures/`, 3 nouvelles vues de cabine) :

| Élément | Avant | Après |
|---------|-------|-------|
| Tous les cylindres et sphères | primitives Unity à facettes (Etage2 : 456 cylindres, 192 sphères de 768 triangles) | maillages lisses biseautés, nombre de côtés selon le rayon réel (10 à 36), sphères allégées |
| Cabine | murs en carrelage 50 × 25 cm, hublot « bouée » | tôle en panneaux 1,2 × 0,6 m, hublot à collerette d'acier, lèvre en laiton, joint et 24 boulons, ceintures de renfort |
| Hublots ronds de l'étage 1 | cadre noir + joint = pneu accroché au mur | lèvre en laiton et couronne de boulons sur les deux faces |
| Étage 4 | liserés au sol et anneau de bobine rose fluo (« boîte de nuit ») | failles bioluminescentes bleu-vert en segments irréguliers (`M_Emit_Abysse`), même teinte en haut de la bobine |
| Luminaires de plafond | aplat lumineux « dalle de bureau » | grille de protection (longerons, barreaux, embouts), un maillage partagé |
| Cuves du labo | couvercle = disque noir | acier brossé, bride et 8 boulons |
| Flaques (étages 1 à 3) | disque noir parfait | 3 ellipses irrégulières, disque plat (le cylindre écrasé donnait sa lightmap à la tranche enterrée : noir) |
| Algues des hublots océan | lattes vertes droites | rubans ondulés qui s'affinent, feuilles alternées (3 variantes) |
| Potence de surface | montants plantés dans le pont, gros cylindre noir | platines boulonnées, tambour d'acier entre deux joues |
| Rayon final (étage 4) | triangle blanc plat | 3 cônes emboîtés : bord doux, cœur plus dense |
| Plongeurs | membres de 8,5 / 12 cm, peinture fluo | 12 / 15 cm (combinaison), lueur de la peinture 0,55 → 0,38 |

Tests : solo 113/113, 2 + pupitre 92/92 (client Mac recompilé), ergonomie 505/505, 0 erreur de console. Bake des 4 étages OK. **À vérifier au casque** : FPS (davantage de sommets sur les cylindres, quelques objets de plus par luminaire) et lisibilité des plongeurs dans le noir avec la lueur réduite.

## Mise à jour du 2026-12-17 (après-midi) — audit, branche `fix/audit-robustesse`

Partie de `feat/audit-visuel-p0` (passe visuelle de Jeremy, elle-même basée sur `feat/realisme-reseau-enigmes`).

### Vérifié sur la passe de Jeremy
- Play Mode sans erreur : solo 113/113, 2 + pupitre 86/86 ; shaders `Abysses/Beam`, `Realistic`, `Stylized` compatibles stéréo instanciée (Quest).
- Seul défaut trouvé : « O₂ » de la signalétique affiché « O□ » (glyphe absent de Barlow Condensed et de la police de secours).

### Corrigé
| Problème | Effet avant | Correction |
|---|---|---|
| Plongeur qui part pour de bon en plein étage (après 30 s de grâce) | Étage 1 : le rythme à frapper s'affichait chez l'absent ; étage 2 : sa jauge n'était plus pilotée ; étage 4 : sa couleur restait dans la séquence du réacteur → étage bloqué sans pupitre MJ | Les énigmes se recalculent sur `ModulesChanged` (mur résolu, anneau des vannes refermé, nouvelle séquence, créature du sonar replacée sur une case univoque) |
| Étage qui ne se charge pas | Phase figée en descente, relance MJ refusée → redémarrer chaque casque | Retour à la surface |
| Présence en cabine (bug du 26/11) | Un signal « à bord » perdu n'était jamais renvoyé → descente bloquée | Renvoi chaque seconde tant que l'hôte n'a pas le bon état |
| « O₂ » | Carré à la place du 2, 12 avertissements par partie | « O2 » |

### Tests
Solo 113/113 · 2 + pupitre **92/92** (6 nouveaux contrôles de départ en plein étage) · ergonomie 505/505 · en ligne non concluant : l'hôte n'atteint pas le serveur Relay sur le Wi-Fi actuel (à refaire sur un partage de connexion).

### Reste ouvert
- À 2 joueurs sur des modules non voisins, le mur à frapper et la balance sont résolus d'office (partie plus courte) : prévenir ou réattribuer les modules (à décider).
- FPS de la passe réaliste + lumières de Jeremy jamais mesurés au casque.

## Mise à jour du 2026-12-17 — branche `feat/realisme-reseau-enigmes`

Demande : visuels moins « dessin animé », plus propres et réalistes, moins de nausée et de lag ; rejoindre facilement en
local ou en ligne ; améliorer les énigmes ; remplir le monde.

| Sujet | Fait |
|-------|------|
| Rejoindre en ligne | Coupure de tous les joueurs au bout de 25 s corrigée. Recherche d'équipe filtrée (même version du jeu, partie pas commencée, place libre), sinon création. Empreinte de version partagée par le LAN et le mode en ligne (message clair si un casque n'a pas la même version). Bouton **Annuler** pendant la connexion. Détails : [`reseau.md`](reseau.md). |
| Visuels | Shader `Abysses/Realistic` (texture et relief complets, métal, brillance, reflets), caustiques et halos retirés (confort), néons plus calmes, récif et jaunes désaturés, lueur bleue des hublots à l'étage 1. Voir [`direction-artistique.md`](direction-artistique.md). |
| Monde rempli | ≈ 50 équipements muraux par étage (boîtiers électriques, manomètres, extincteurs, bouteilles d'O₂, ventilation, secours, interphones, signalétique propre à l'étage), posés automatiquement hors des énigmes, hublots et passages ; fusionnés : ~11 appels de rendu et ~22 000 triangles par étage. |
| Énigmes | Digicode à glyphes (étage 1) : marques A/B chez le coéquipier + règle de saisie sur le digicode, la recopie naïve est refusée. Voir [`repertoire-enigmes.md`](repertoire-enigmes.md), section 8. |
| Solo | Toujours **absent pour les joueurs** (2 plongeurs minimum). La « partie solo automatique » n'est qu'un test de l'éditeur. |

Vérifié automatiquement : partie solo automatique **113/113**, partie à 2 + pupitre **86/86**, connexion en ligne à 2
**8/8**, ergonomie **505 objets, 0 à revoir**, console sans erreur.

Reste à faire : **mesure au casque** (FPS, GPU) du nouveau shader et du décor, confort ressenti ; l'étage 1 en panne
reste sombre (choix d'ambiance, à valider au casque) ; l'océan derrière les hublots garde des formes simples (coraux
en cylindres).

## Mise à jour du 2026-11-24 (soir) — refonte des énigmes, même branche

Retours du test à 3 casques et réponses :

| Retour | Fait |
|--------|------|
| Hublot de cabine rond mais bords carrés qui dépassent | Ouverture ronde découpée dans le mur, cadre ajusté. |
| Coincé à la sortie de cabine quand on est grand | Pièces de cabine sans collision, hauteur du corps plafonnée à 1,6 m (`BodyHeightClamp`). |
| Relais de symboles chronométré répété partout ; « jamais 2 fois la même énigme » | Relais gardé **une seule fois** (étage 2). Chaque énigme n'apparaît qu'à un seul étage ([`repertoire-enigmes.md`](repertoire-enigmes.md), section 8). |
| Enlever le test du salon (tutoriel de cabine) | Retiré. |
| Nouvel étage bien mais vide | Étage 3 : collecteur, **labyrinthe électrifié**, **cloisons étanches**, **contrepoids**, code de cabine. |
| Toujours le même joueur qui aide le même | Routage des indices **tournant** : l'aide vient d'un partenaire différent à chaque énigme (`Routing`, décalages 1, 2…). |
| Se voir de mieux en mieux au fil des étages | Hublots de 80 cm (étage 1), baies (2), grandes vitres (3), salle vitrée (4). |
| Énigmes plus élaborées et plus dures | 8 nouvelles énigmes (N1 à N8) : manuel de désamorçage, labyrinthe, cloisons, triangulation du Léviathan, standard à 3 rôles, antidote (UV), code frappé, contrepoids. Fin d'étage par **méta-énigme** : code de cabine dont chaque chiffre est gagné dans une énigme et lu chez un autre plongeur. |

Corrigés en plus :
- **Plantage de l'éditeur Mac** pendant l'annonce LAN. Quand la route par défaut passe par un VPN ou un partage de connexion, `sendto` renvoie « Operation not supported ». Mono ne sait pas traduire cette erreur et tue le processus au lieu de lever une exception. Les envois passent désormais par la libc sur Mac/Mono ; le Quest, en IL2CPP, n'était pas concerné.
- **Cale électrifiée illisible** (dalles noires sur sol noir) : joints lumineux sous les dalles, on compte les cases sans voir lesquelles sont dangereuses.
- **Lests invisibles sur l'étagère** : peinture par masse (1 kg jaune, 2 kg rouge, 5 kg bleu) et masse gravée des deux côtés.
- **Plaque « FRAPPER » invisible** : laiton sur anneau rayé.

Vérifié automatiquement : partie solo **107/107**, partie à 2 + pupitre **86/86**, ergonomie **505 objets, 0 à revoir**. Chaque nouvelle énigme est jouée par de vrais appuis, erreurs comprises.

Reste à faire : test au casque à 2 puis 3-4 joueurs (durée visée 25-35 min, difficulté réelle des nouvelles énigmes), puis PR `feat/etage4-finitions` → `main`.

## Mise à jour du 2026-11-24 — branche `feat/etage4-finitions`

Retours de test :
- on a encore du mal à rejoindre les autres ;
- il faut retirer le solo ;
- il reste des éléments cubiques ;
- le morse est difficile à entendre ;
- la partie dure 15 min, c'est trop court.

| Demande | Fait |
|---------|------|
| Rejoindre les autres | Fusion avec le réseau de Jeremy (verrou multicast, canal demande/réponse) + **sondage direct de chaque adresse du réseau** (les partages de connexion bloquent souvent le broadcast) + **« Rejoindre par IP »** : pavé numérique, début d'adresse pré-rempli, dernière adresse mémorisée. |
| Pas de solo | Bouton solo retiré ; la plongée ne part qu'avec **2 plongeurs minimum** (solo réservé à l'éditeur pour les tests). |
| Morse | Radio de la balise à hauteur des yeux (1,45 m), lisible, avec un **gros voyant** qui clignote en même temps que le bip. |
| Durée de vie | **Nouvel étage 3 « Ballasts »** (-2 800 m) entre le labo et le cœur (le cœur devient l'étage 4). |
| Éléments cubiques | Tous les cubes du générateur ont des **arêtes arrondies** (maillages biseautés, normales corrigées, partagés entre pièces de mêmes proportions). |
| Détails / immersion | Textures procédurales sur les objets : **peinture usée** (grain, rayures, arêtes écaillées, crasse) pour boîtiers, cadres et tuyaux, **caoutchouc grainé** pour touches et poignées, **planches de bois** pour les caisses. |

### Étage 3 « Ballasts » — la salle des pompes prend l'eau

- **Eau qui monte** dans chaque module : lentement, jusqu'aux mollets au maximum, jamais de défaite.
- **Collecteur de vannes croisé**, sur le mur du fond :
  - 5 vannes quart de tour de couleur, poignée parallèle au tuyau = ouverte ;
  - la bonne combinaison est sur le **schéma hydraulique du partenaire**, visible de lui seul ;
  - mauvaise combinaison = **coup de bélier** : vapeur, choc, l'eau monte d'un coup, les vannes se referment ;
  - bonne combinaison = la pompe vide le module.
- **Relais d'appels** « purge des ballasts » (3 manches).
- **Leviers de chasse** à abaisser ensemble : fin de l'étage.
- Décor : pompes de cale (moteur à ailettes, volute, refoulement), puisard, flaques, gyrophares, panneau d'alerte, journaux de bord.

### Vérifié

- Partie solo automatique **73/73** (collecteur joué par de vrais appuis, coup de bélier compris), 2 plongeurs + pupitre **52/52**, ergonomie **321 objets, 0 à revoir**, console sans erreur.
- Les tests automatiques ne font plus de bruit : éditeur muet, client Mac lancé avec `-abysses-mute`.

### Reste à faire

- Au casque : performance avec les objets arrondis (plus de triangles), durée totale, « Rejoindre par IP ».

## Mise à jour du 2026-11-06 (après-midi) — branche `feat/coop-et-correctifs`

Retours du premier test à plusieurs casques :
- certaines énigmes se résolvaient seul, alors que les réponses doivent toujours être chez les autres ;
- l'étage 3 était trop court (partie finie en 13 min) ;
- on pouvait traverser un mur et tomber dans le vide ;
- le réseau local ne marchait pas.

### Corrigé

| Problème | Correctif |
|----------|-----------|
| Réseau local : aucun casque ne trouvait l'hôte | Verrou multicast Wi-Fi Android + permissions `CHANGE_WIFI_MULTICAST_STATE` / `ACCESS_WIFI_STATE` (`AbyssesAndroidManifest`). Le client sonde aussi **chaque adresse de son sous-réseau** en unicast, car les partages de connexion ne relaient souvent pas le broadcast. L'hôte affiche son IP, le client la sienne ; recherche de 20 s. |
| Jeu en ligne | La cause de l'échec s'affiche dans le menu. **À faire côté compte** : lier le projet à Unity Cloud (*Project Settings → Services*) et activer Relay + Lobby. |
| Chute dans le vide | Sol de secours invisible sous toute la piste ; `ZoneGuard` ramène au centre du module (fondu au noir) après une chute ou, au joystick, une sortie de zone de plus de 1,5 m. |
| Menu introuvable | Bouton **MENU** sur la montre (poignet gauche), en plus du bouton Menu de la manette. |
| Joueur soulevé par sa propre main | Le corps (CharacterController) ignore le collider du bouton de la montre. |

### Énigmes croisées (voir [`refonte-enigmes.md`](refonte-enigmes.md))

| Étage | Énigme | L'indice est chez… | L'action est chez… |
|-------|--------|--------------------|--------------------|
| 1 | Digicode | le partenaire (code **privé**, illisible par le hublot) | moi |
| 1 | Disjoncteurs | le partenaire (note sur **son** bureau) | moi |
| 2 | Morse | le partenaire (balise devant **son** hublot, radio chez lui) | moi (cadenas + table) |
| 3 | Sonar (Simon) | le partenaire (**récepteur** qui affiche ma séquence) | moi (touches) |
| 1, 2, 3 | **Relais d'appels** (nouveau) | l'appelant (symbole affiché chez lui seul) | la cible (6 boutons-symboles), rôles tirés à chaque appel |

- Relais : 3 manches à l'étage 1 (surtension), 3 à l'étage 2 (fuites), **4 à l'étage 3** (barres de contrôle). Les manches accélèrent (12 s puis 7 s par appel, ×1,5 en mode facile) ; une erreur ou un retard relance la manche.
- Partenaire absent : copie de la note, balise et bips locaux, séquence affichée sur les touches. Le solo reste jouable.
- `PrivateView` : un indice n'est rendu que pour le joueur du module. Le pupitre du maître du jeu voit tout.

### Vérifié

- Partie solo automatique **63/63**, relais joué par de vrais appuis (erreur comprise).
- Partie à 2 plongeurs + pupitre **41/41** : l'appelant n'est jamais la cible ; Simon croisé diffusé entre les deux machines.
- Ergonomie : 253 objets, 0 à revoir. Console sans erreur.
- Captures : `etage1_relais`, `etage2_relais`, `etage2_radio_balise`, `etage3_relais`, `etage3_recepteur`.

### Reste à faire

- **Au casque** : réseau local sur un partage de connexion, durée de partie (objectif 20 à 25 min), lisibilité du relais.
- Rendre les 6 symboles du relais plus difficiles à nommer (variantes, rotations) si c'est trop facile.
- Passe visuelle des objets d'énigme (liseré d'appel, animations de réussite) ; relier le projet à Unity Cloud.

## Mise à jour du 2026-11-06 — branche `feat/surface-et-plongee`

### Audit des branches

| Branche | État |
|---------|------|
| `main` | Passe artistique de Lucas (e4598ab). Ne contient pas encore les améliorations (pas de PR fusionnée). |
| `feat/ameliorations-jeu` | `main` + améliorations + fusion de la passe artistique (b8f153a, local). |
| `feat/test-casque` (Lucas) | Premier test Quest 2 : 57 FPS au lieu de 72, GPU à 98 % → rendu fovéal, résolution 0,9, rotation au stick, « Recommencer ». Fusionnée ici. |
| `feat/surface-et-plongee` | Tout ce qui précède + cette session. **C'est la branche à jour.** |

### Ajouté

| Domaine | Ajout |
|---------|-------|
| Surface (C8) | Plateforme offshore au large d'une île : pont percé d'un puits autour de chaque cabine, garde-corps le long de chaque zone de jeu, potence + câble au-dessus de chaque cabine, mer, 3 îles low poly avec palmiers, phare à faisceau tournant, bateau qui tangue, nuages, mouettes, soleil, ressac |
| Plongée | Première plongée de 22 s vue par les hublots (agrandis à 76 cm) : treuil qui lâche (secousse, vibration), la mer monte et passe les hublots (éclaboussure), l'eau s'assombrit, les piliers défilent ; un puits d'eau masque le chargement de l'étage ; remontée inverse en fin de partie (portes fermées jusqu'à l'émersion). La caméra n'est jamais bougée (confort). |
| Difficulté | Une énigme **par module et par étage**, jamais résolue automatiquement : en solo il y a vraiment de quoi chercher. Disjoncteurs (étage 1, note à lire, court-circuit si on se trompe), morse (étage 2, balise derrière le hublot, table au mur, cadenas), console sonar (étage 3, mémoire 6 notes). Tirages aléatoires à chaque partie. |
| Lisibilité | Vrai porte-fusible (socle céramique, pinces, voyant) et fusible à cartouche ; boutons physiques qui s'enfoncent avec un clic ; textes contrastés ; aide-mémoire des boutons collé aux manettes (surface + 2 premières minutes) |
| Tests sans casque | Déplacement à la manette de jeu (debug, coupé dans l'APK EVA) |

### Vérifié

- Partie solo automatique : 58/58, aucune erreur (les nouvelles énigmes sont résolues par de vrais appuis, erreurs comprises).
- Ergonomie et partie à 2 + pupitre : voir `docs/ergonomie.md` et `docs/playtest-multi.md`.
- Captures : `docs/captures/surface_*.png`, `etage1_disjoncteurs`, `etage1_fusible`, `etage2_morse`, `etage2_balise`, `etage3_sonar`.

### Reste à faire

- **Tester au casque** : FPS avec la surface (une lumière temps réel, maillages fusionnés), confort de la plongée, lisibilité de la note et de la table morse.
- Faire valider par Lucas les ajouts hors consignes (WORKFLOW), puis PR vers `main`.

## Passe artistique (2026-11-05)

Le décor n'est plus en blockout. Tout reste généré par *Abysses → Tout construire + baker l'éclairage* (nouveau fichier `AbyssesArt.cs`), sans aucun asset externe. Captures : [`docs/captures/`](captures/).

- **Matières** : textures PBR générées (couleur + relief) — coque à plaques rivetées, sol en tôle larmée, plafond ondulé, casiers, bandes de danger, écrans animés. Les textures suivent les coordonnées du monde, donc pas d'étirement quelle que soit la taille du mur.
- **Modules** : plinthes, bandeau lumineux à la couleur du joueur, membrures, poutres, conduites avec colliers, appliques murales, luminaires encastrés, cadres arrondis sur les hublots et les sas.
- **Mobilier propre à chaque étage** :
  - habitat : casiers, bureau, caisses, fûts ;
  - labo : paillasse avec fioles, cuves à échantillons lumineuses, baies serveurs ;
  - cœur : bobines en laiton, colonnes de conduites.
- **Cabine bathyscaphe** redessinée : hublots ronds cerclés de laiton, dôme, coins arrondis lumineux, console et main courante.
- **Appareils** (digicode, fusible, manomètre) montés sur des platines cerclées de bandes de danger, avec gaine vers le plafond. Le réacteur est habillé (socle, anneaux, haubans).
- **Lumière** : étage 2 moins monochrome (halos verts dans les cuves, contre le rouge de secours) ; vitres corrigées (elles devenaient blanches sous un angle rasant).
- **Étage 2 (labo)** : coque peinte claire et faïence blanche au lieu de l'acier sombre (le rouge de secours éclaire enfin les murs), hottes avec réglette froide au-dessus des paillasses, armoire à échantillons, fuite de vapeur et sol mouillé.
- **Étage 3 (cœur)** : armoires électriques, cage en laiton qui tourne autour du réacteur, liseré et lumière du réacteur, **balisage au sol à la couleur du joueur** de sa cabine jusqu'à sa console, lumière remontée au niveau de l'étage 1 (un écran LCD de Quest rend mal les scènes très sombres).
- **Corrigé** : bureaux, paillasses et baies serveurs étaient tournés vers le mur.
- **Perf (éditeur)** : 187 à 303 batches selon l'étage, 34 à 56 SetPass, 34 000 à 50 000 triangles, toujours 0 ombre dynamique — détail dans [`optimisation.md`](optimisation.md).

## Vérifié (dans l'éditeur, sans casque)

| Quoi | Résultat |
|------|----------|
| **Multijoueur à 2** (Multiplayer Play Mode) | Partie complète surface → fin : un module par joueur, sas, digicodes croisés, vannes en anneau, réacteur à deux couleurs, leviers synchronisés |
| **Passe ambiance de Jeremy en jeu** | Éclairage baké (lightmaps + 336 light probes par étage), caustiques, plancton, sons : OK |
| **Build Android** | APK debug produit sans erreur : 67 Mo, 7 min (`Projet/Builds/Abysses_debug.apk`) |
| **Performance (éditeur, étage 1)** | 154 draw calls, 29 SetPass, 22 000 triangles, 0 ombre dynamique — détail dans [`optimisation.md`](optimisation.md) |

## Bugs trouvés grâce au test à 2 joueurs, corrigés

| Bug | Cause | Correction |
|-----|-------|------------|
| Un fusible posé restait visible chez les autres joueurs | Netcode ne désactive pas chez les clients un objet placé dans la scène qu'on « despawn » | Chaque joueur masque le fusible consommé quand l'objectif passe à « résolu » |
| Le sas renvoyait l'objet dans le sas de départ juste après l'envoi | Seul le transform était téléporté ; le Rigidbody le ramenait au pas de physique suivant | Le Rigidbody est téléporté avec l'objet |
| Le client affichait « Remontée réussie en 0 min 00 s » | Netcode applique les variables dans leur ordre de déclaration : la phase « Finished » arrivait avant l'heure de fin | Horaires déclarés avant la phase |

## Ajouté

- **Calibration guidée** : le menu dit où se placer ; la plongée ne démarre que quand chaque joueur est dans sa cabine ; la porte se referme quand le joueur est à bord.
- **Menu en cours de partie** : bouton Menu de la manette gauche (touche **M** dans l'éditeur) pour recalibrer ou quitter ; le menu s'affiche toujours devant le joueur.
- **« Nouvelle plongée »** après la remontée, sans relancer la session (les groupes s'enchaînent chez EVA).
- **Arrivée refusée en cours de partie**, avec le motif affiché au joueur (« Plongée déjà commencée »).
- **Vibrations des manettes** : énigme réussie, mauvais code, leviers ratés, réacteur, descente, sortie de zone.
- **Menus Unity** :
  - *Abysses → Build → APK debug / APK EVA* — la version EVA coupe le joystick (consigne C3) ;
  - *Abysses → Test multijoueur* — un second éditeur s'ouvre et rejoint tout seul ;
  - *Abysses → Reconstruire la Station seulement* — sans recalculer l'éclairage des étages.

## Nettoyé

- Plus de faux changements git à chaque ouverture d'Unity ou génération des scènes (matériaux).
- 12 Mo de lightmaps identiques évités dans Git LFS (quota gratuit : 1 Go).
- Documentation à jour : [`CONSIGNES.md`](../CONSIGNES.md) (statut + preuve de chaque consigne), [`optimisation.md`](optimisation.md) (relevé « avant »), [`README.md`](../README.md) (comment tester, menus).

## Statut des consignes (résumé)

| # | Consigne | Statut |
|---|----------|--------|
| C1 | Application VR adaptée à EVA (pas un FPS) | ✅ |
| C2 | 15 × 8 m par joueur, échelle 1:1 | ✅ |
| C3 | Joystick désactivable, coupé en prod | ✅ (à valider sur casque) |
| C4 | Empêcher de sortir de sa zone (idée originale) | ✅ |
| C5 | Qualité finale | 🟡 playtests casque à faire |
| C6 | Lumière | 🟡 à juger au casque |
| C7 | DA claire et travaillée | 🟡 passe artistique faite, à juger au casque |
| C8 | Bonus « étendre l'univers » | ✅ bathyscaphe, 3 étages |
| C9 | Coopération + avatars visibles | ✅ testé à 2 joueurs |
| C10 | Marge de dérive 50 cm | ✅ |

## Ce qui reste, par priorité

1. **Tester sur un vrai Quest 2** — rien n'a encore tourné sur un casque : performances, confort, volumes sonores, joystick réellement coupé. L'APK est à régénérer pour inclure la passe artistique (*Abysses → Build → APK debug*), puis, casque branché en USB, mode développeur activé :
   ```bash
   /Applications/Unity/Hub/Editor/6000.3.23f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb install -r /Users/Eleve/Desktop/IUTS5/UNITY/TP_Unity/Projet/Builds/Abysses_debug.apk
   ```
2. **Mesurer la perf sur le casque** après la passe artistique (jusqu'à 303 batches à l'étage 2 dans l'éditeur) ; si besoin : occlusion culling, puis fusion des pièces de décor.
3. **Activer Relay** sur cloud.unity.com (projet *eva-vr-escape-sousmarin* → Multiplayer → Relay) pour jouer en ligne en plus du réseau local.
4. **Playtests** avec de vraies personnes : durée, compréhension des énigmes.

## Mise à jour du 2026-11-04 — branche `feat/ameliorations-jeu`

### Ajouté

| Domaine | Ajout |
|---------|-------|
| Lumière (C6) | Étage 1 en éclairage de secours ; à la remise sous tension, les néons se rallument un par un et l'éclairage complet revient (2 bakes échangés, aucune lumière temps réel en plus) |
| DA (C7) | Passe artistique de `main` (textures PBR, habillage, mobilier) ; hublots sur l'océan (neige marine, poissons, bioluminescence, silhouette géante) |
| Ambiance | Réverbération métallique, coque qui grince, gouttes, vapeur qui siffle, néon défaillant, eau qui monte (étage 2), oreilles qui se bouchent pendant la descente |
| Ressenti | Vibrations sur chaque interaction, surbrillance des objets à portée de main, avatars avec buste et bras |
| Prise en main | Tutoriel dans la cabine, montre de plongée (profondeur, O2, chrono), indices progressifs de l'IA de la station, mode facile, FR / EN |
| Exploitation EVA | Pupitre du maître du jeu sur PC (suivi, indice, message, résoudre, passer l'étage, relancer, caméras de surveillance, mode vitrine), classement des équipes, reconnexion automatique d'un casque |
| Récit / coop | Journaux de bord de l'équipage (FR / EN), plaques de coque à frapper (on s'entend à travers la cloison) |
| Fiabilité | Objets perdus qui reviennent ; étages déchargés quand on quitte une partie (bug existant corrigé : un étage restait affiché) |

### Vérifié automatiquement (*Abysses → Tests*, rapports `docs/playtest-*.md`)

- **Partie solo complète** ([`playtest-solo.md`](playtest-solo.md)) : 36 vérifications, 0 erreur de console — panne puis courant rétabli, indice, objet perdu, 3 étages, fin, classement, nouvelle plongée, relance par le pupitre, sortie propre.
- **Partie à 2 + pupitre** ([`playtest-multi.md`](playtest-multi.md)) : l'éditeur héberge, un client Mac compilé joue le 2e plongeur, un autre le pupitre spectateur. 28 vérifications, 0 erreur : pupitre sans avatar avec les droits du maître du jeu, indices envoyés par le pupitre, coupure du 2e plongeur en pleine partie puis **reconnexion automatique dans son module**, partie jusqu'à la fin.

### Bugs trouvés par la relecture et les tests, corrigés

| Bug | Correction |
|-----|------------|
| *(existant)* Après avoir quitté une partie, l'étage restait chargé (brouillard compris) ; la partie suivante en chargeait un second par-dessus | Les étages sont déchargés dès que la session s'arrête |
| Un casque reconnecté aurait été recalibré au centre de son module (décor décalé) | Pas de recentrage quand on retrouve le même quadrant |
| Reconnexion refusée après le délai de grâce | Acceptée tant que le quadrant est libre |
| Reconnexion jamais tentée : Netcode donne un motif même pour une simple coupure | Seuls nos refus d'admission (« Partie complète », « Plongée déjà commencée ») arrêtent les essais |
| Son et vibration du fusible rejoués à l'arrivée d'un joueur en cours de partie | Uniquement quand le fusible est posé |
| La montre gardait l'ancienne profondeur jusqu'à 1 s après l'arrivée | Rafraîchie à chaque changement de phase |

Tests relançables : *Abysses → Tests → Partie solo automatique*, *Compiler le client de test Mac*, puis *Partie à 2 + pupitre*.
- **Ergonomie** : 101 objets interactifs entre 0,8 et 1,6 m, aucun n'oblige à entrer dans la marge de 50 cm (`docs/ergonomie.md`).

### Reste à faire

- Tester au casque : confort, volumes, lisibilité de la montre, vibrations, surbrillance.
- Hors de portée pour l'instant : spatialiseur Meta XR Audio, vrais bruitages, énigmes morse / sonar / grue, Application SpaceWarp, modèles 3D importés.
- Les scènes d'étage pèsent 4 à 7 Mo (maillages de coque enregistrés dans la scène).
