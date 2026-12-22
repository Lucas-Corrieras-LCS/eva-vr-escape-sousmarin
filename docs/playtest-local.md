# Partie de test automatique — rejoindre en local

> 2026-12-22 13:43 · Unity 6000.3.23f1 · *Abysses → Tests*. 
> Énigmes coopératives résolues par le maître du jeu ; énigmes de module (disjoncteurs, morse, sonar) résolues par de vrais appuis. On vérifie l'enchaînement et les systèmes, pas les gestes au casque.

- ✅ « Jouer ensemble » sans personne autour : la partie est créée toute seule
- ✅ Attente avant la création : 2.7 s (moins de 8 s)
- ✅ Client Mac lancé, même bouton « Jouer ensemble »
- ✅ Le 2e plongeur trouve la partie et la rejoint, sans rien choisir
- ✅ Les 2 plongeurs détectés dans leur cabine
- ✅ Place du 2e plongeur libérée
- ✅ Code de la partie affiché chez l'hôte (87)
- ✅ Le 2e plongeur rejoint avec le code
- ✅ Place du 2e plongeur libérée
- ✅ Partie quittée, retour au menu
- ✅ L'éditeur a créé sa propre partie
- ✅ Deux parties créées en même temps : les deux plongeurs se retrouvent dans la même
- ✅ Toujours ensemble 8 s plus tard (l'éditeur est passé client)
- ✅ Plongée → étage 1 après le regroupement

**Console : aucune erreur.**

**Journal client_local_bouton.log** : 
  - `[Abysses] Version réseau : 497942D1`
  - `[Abysses] Connexion : Connecting — Partie trouvée, connexion…`
  - `[Abysses] Connexion : Online — Équipe rejointe`
  - `[Abysses] Cabine Q1 : plongeur à bord (Lobby)`

**Journal client_local_code.log** : 
  - `[Abysses] Version réseau : 497942D1`
  - `[Abysses] Connexion : Connecting — Partie trouvée, connexion…`

**Journal client_local_deux_hotes.log** : 
  - `[Abysses] Version réseau : 497942D1`
  - `[Abysses] Connexion : Connecting — Création de la partie…`
  - `[Abysses] Annonce LAN sur 255.255.255.255:47777, 192.168.1.255:47777 · adresses locales : 192.168.1.87`
  - `[Abysses] Connexion : Online — Partie créée, l'équipe peut rejoindre`
  - `[Abysses] Cabine Q0 : plongeur à bord (Lobby)`

**Résultat : OK**
