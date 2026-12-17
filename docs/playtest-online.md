# Partie de test automatique — connexion en ligne à 2

> 2026-12-17 11:45 · Unity 6000.3.23f1 · *Abysses → Tests*. 
> Énigmes coopératives résolues par le maître du jeu ; énigmes de module (disjoncteurs, morse, sonar) résolues par de vrais appuis. On vérifie l'enchaînement et les systèmes, pas les gestes au casque.

- ✅ Éditeur : session en ligne obtenue
- ✅ Éditeur : aucune équipe en attente → il crée la session et l'héberge (Relay) — Partie créée — en attente de l'équipe
- ✅ Client Mac lancé (« En ligne »)
- ✅ Client Mac : équipe trouvée par la recherche, connecté par le relais
- ✅ Les 2 plongeurs détectés dans leur cabine
- ✅ Toujours connectés 30 s plus tard (plus de coupure au délai du relais)
- ✅ Plongée en ligne → étage 1
- ✅ Les 2 plongeurs sont à l'étage 1

**Console : aucune erreur.**

**Journal client_en_ligne.log** : 
  - `[Abysses] Version réseau : E99F795F`
  - `[Abysses] Connexion : Connecting — Connexion aux services Unity…`
  - `[Abysses] Connexion : Connecting — Recherche de l'équipe…`
  - `[Abysses] Connexion : Online — Équipe rejointe`
  - `[Abysses] Cabine Q1 : plongeur à bord (Lobby)`

**Résultat : OK**
