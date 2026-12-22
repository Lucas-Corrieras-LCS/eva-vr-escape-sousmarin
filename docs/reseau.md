# Jouer à plusieurs : guide réseau

## Le cas normal : même Wi-Fi, un seul bouton

1. Tous les casques sur **le même Wi-Fi** : Wi-Fi d'EVA, ou partage de connexion d'un téléphone.
2. Sur **chaque** casque : **Jouer ensemble**. C'est tout. Le premier crée la partie (après environ 3 s de recherche), les autres la rejoignent.
   Dès qu'une partie est en vue, le bouton devient **Rejoindre l'équipe** avec le nombre de plongeurs qui attendent.
3. Chacun entre dans sa cabine. Quand tout le monde est à bord, n'importe qui lance la plongée.

Deux casques qui appuient en même temps ? Chacun crée sa partie, puis l'un des deux cède et rejoint l'autre tout seul.

### Si un casque ne trouve pas la partie

- Le casque qui a créé la partie affiche un **code** de 1 à 3 chiffres (par exemple 87). Sur l'autre : **Entrer un code**, taper le code, **Rejoindre**.
  (C'est la fin de son adresse sur le réseau. Sur un grand réseau, le code a deux nombres : 12.57.)
- **« Version différente »** : la version est écrite en bas du menu, elle doit être la même partout. Réinstaller **le même fichier APK** sur tous les casques :
  deux APK compilés séparément ne sont pas compatibles, même avec un code identique, si les scènes ont été régénérées entre les deux.
- **Le code ne marche pas non plus** : le Wi-Fi isole les appareils (école, entreprise). Passer sur un partage de connexion.

### Les autres boutons

- **Partie à part** : crée toujours une nouvelle partie, sans chercher (deux équipes sur le même Wi-Fi).
- **Par Internet** : voir plus bas.
- Le pupitre du maître du jeu (PC) peut aussi créer ou rejoindre, par recherche ou par code.

### Conseils

- **L'hôte garde son casque sur la tête.** Un Quest posé se met en veille : au-delà de 30 s, la partie s'arrête pour tout le monde. Sinon, faire héberger le PC du pupitre.
- **Un joueur qui décroche** (Wi-Fi, casque retiré quelques secondes) se reconnecte seul pendant 30 s. Il retrouve son module.
- **Wi-Fi d'école ou d'entreprise** : ces réseaux isolent souvent les appareils entre eux. Dans ce cas, aucune découverte ni connexion n'est possible : prendre un partage de connexion.

## En ligne (Internet)

Il faut Internet sur chaque casque. Le premier qui appuie crée la session ; les suivants la rejoignent par le relais Unity.

- Le casque cherche une équipe **qui attend encore en surface, avec la même version du jeu** ; s'il n'en trouve pas, il crée la session. Une partie déjà plongée n'apparaît plus dans la recherche.
- Le jeu tente 3 fois d'obtenir la session. Sans réponse de l'hôte en 25 s, il abandonne et propose le réseau local.
- Diagnostic des services : *Abysses → Tests → Diagnostic du mode en ligne* (résultat dans `docs/diagnostic-en-ligne.md`).

## Ce qui a été corrigé le 2026-11-06

| Symptôme | Cause | Correction |
|----------|-------|------------|
| « Aucune partie trouvée » au hasard, surtout sur un partage de connexion | Le Wi-Fi du Quest (Android) jette les broadcasts reçus si l'application ne tient pas de verrou multicast | Verrou multicast pris pendant la recherche et l'annonce ; permissions `CHANGE_WIFI_MULTICAST_STATE`, `ACCESS_WIFI_STATE`, `ACCESS_NETWORK_STATE` et `INTERNET` ajoutées au manifeste |
| Découverte bloquée sur certains points d'accès | Annonce envoyée seulement à 255.255.255.255 | Annonce aussi sur l'adresse de broadcast de chaque réseau (ex. 192.168.43.255, 172.20.10.15), et second canal : le casque qui cherche envoie une demande, l'hôte lui répond directement |
| En ligne : session pleine ou bloquée, « hors ligne » après un échec | Une session ratée n'était jamais quittée (membre fantôme), pas de nouvel essai, aucun délai maximal | Session toujours quittée en cas d'échec ou de coupure ; 3 essais ; abandon après 25 s sans réponse de l'hôte, avec un message clair |
| Décrochage trop vite définitif | 5 essais de reconnexion (15 s) | 10 essais (30 s) ; l'hôte garde le module libre 30 s |
| Impossible de rejoindre à la main | Adresse de l'hôte inconnue | L'hôte affiche son IP dans le menu |

Tests : partie à 2 + pupitre (le 2e plongeur trouve l'hôte par la découverte réseau local, coupure et reconnexion comprises) et partie solo, toutes deux réussies ; services en ligne vérifiés (authentification, sessions, Relay).

## Ce qui a été corrigé le 2026-12-17

| Symptôme | Cause | Correction |
|----------|-------|------------|
| En ligne : tout le monde se fait couper environ 25 s après avoir rejoint | La connexion au relais aboutissait *pendant* l'attente de la session ; le code repassait ensuite en « Connexion au relais… » et son délai de 25 s coupait la partie | Si Netcode est déjà connecté au retour de la session, on reste « En ligne » |
| En ligne : impossible de rejoindre, ou on tombe sur une autre équipe | Un seul nom de session pour toutes les parties : une session laissée par un casque éteint, ou une équipe en pleine partie, bloquait les suivants | Recherche filtrée (même version, plongée pas commencée, place libre) ou création ; l'hôte supprime sa session en partant ; la session se ferme à la recherche dès que la plongée part |
| Échec muet quand un casque a un vieil APK | Netcode refuse la connexion sans motif lisible | Empreinte de version du build (code + prefabs réseau) dans l'annonce LAN et la session en ligne : « version différente, installez le même APK » |
| Réseau local : bloqué une minute sur « Connexion… », sans bouton | 60 essais de connexion d'1 s par défaut, aucun bouton pendant la recherche | 10 essais (10 s), message « l'hôte X ne répond pas » ; bouton **Annuler** pendant la recherche et la connexion |
| Réseau local : on rejoint une partie complète ou commencée, puis refus | L'annonce ne disait rien de l'état de la partie | L'annonce porte joueurs / places / plongée commencée ; le casque continue de chercher et explique pourquoi il ignore un hôte |
| À-coups dans le menu pendant la recherche | ~1 000 sondes envoyées dans la même image chaque seconde | Sondes étalées sur plusieurs images (96 par image) |

Tests : *Abysses → Tests → Partie à 2 + pupitre* (86/86, réseau local) et *Connexion en ligne à 2* (nouveau, 8/8 : session créée, client trouvé par la recherche, toujours connectés après 30 s, plongée à 2).

## Ce qui a changé le 2026-12-22 : rejoindre sans réfléchir

| Avant | Maintenant |
|-------|------------|
| Il fallait se mettre d'accord : un seul casque « Héberger », les autres « Rejoindre ». Deux hôtes = deux équipes séparées | Un seul bouton pour tout le monde. Une partie créée automatiquement et restée vide cède devant une équipe déjà formée |
| Adresse IP complète à taper (`192.168.1.87`) | Code court (`87`) affiché en grand chez l'hôte |
| La recherche ne démarrait qu'après avoir appuyé | Le menu cherche en permanence : le bouton annonce la partie avant qu'on appuie |
| Annonce muette après une mise en veille ou un changement de Wi-Fi | Adresses et code recalculés au réveil, annonce relancée si elle est tombée |
| Deux APK compilés séparément pouvaient se connecter puis se désynchroniser (identifiants réseau des scènes différents) | Ces identifiants font partie de l'empreinte de version : message clair avant la connexion |

Test : *Abysses → Tests → Rejoindre en local* (bouton unique, code, deux hôtes simultanés), rapport dans [`playtest-local.md`](playtest-local.md).
Il se joue sur un seul Mac : **reste à vérifier avec de vrais casques sur le Wi-Fi du jour J**.
