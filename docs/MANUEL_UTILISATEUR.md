# Manuel utilisateur — G-HubClick

G-HubClick pilote l'éclairage du **Logitech G213 Prodigy** (disposition AZERTY française) sans G HUB.

## Ce que le G213 sait faire (et ne sait pas faire)

Le G213 possède **cinq zones RGB indépendantes** :

| Zone | Touches |
|---|---|
| 1 — Bloc gauche | Échap, F1–F3, ², &, é, ", ', Tab, A, Z, E, Verr. maj, Q, S, D, Maj gauche, <, W, X, C, Ctrl, Win, Alt |
| 2 — Bloc central | F4–F7, (, -, è, _, ç, R, T, Y, U, I, F, G, H, J, K, V, B, N, virgule, point-virgule, Espace |
| 3 — Bloc droit | F8–F12, à, ), =, Retour arrière, O, P, ^, $, Entrée, L, M, ù, *, :, !, Maj droite, Alt Gr, Win, Menu, Ctrl droit |
| 4 — Navigation | Impr, Défil, Pause, Inser, Suppr, Orig, Fin, Pg↑, Pg↓, flèches |
| 5 — Pavé numérique | Verr num et toutes les touches du pavé |

Les limites entre les zones 1, 2 et 3 du clavier virtuel suivent un découpage du bloc principal en trois tiers ; sur le clavier réel, une ou deux touches proches des limites peuvent appartenir à la zone voisine (vérifiable avec la mire de test de la section Diagnostics).

Chaque zone affiche **une seule couleur à la fois**. L'éclairage touche par touche n'existe pas sur ce modèle : G-HubClick ne le simule jamais. Les effets réactifs à la frappe allument donc la **zone** de la touche pressée. Les touches multimédias ont un rétroéclairage non RGB et ne sont pas pilotables.

## Tutoriel de premier lancement

Au premier démarrage, un tutoriel guidé présente chaque section en assombrissant la fenêtre et en mettant en évidence l'élément expliqué. Naviguez avec « Suivant » / « Précédent » (ou les flèches du clavier). Le bouton **Passer le tutoriel** (ou la touche Échap) le ferme à tout moment. Pour le revoir : *Paramètres → Apparence → Revoir le tutoriel*, ou clic droit sur l'icône de notification → *Revoir le tutoriel*.

## Mode réel et mode simulation

- **Contrôle réel** (pastille verte) : les couleurs sont envoyées au clavier.
- **Mode simulation** (pastille orange, mention « SIMULATION » sur le clavier virtuel) : aucun clavier n'est piloté. Tout fonctionne, mais uniquement à l'écran.

Le passage d'un mode à l'autre est automatique (débranchement, rebranchement, veille). Vous pouvez forcer la simulation dans *Paramètres → Périphérique*.

## Tableau de bord

- Clavier virtuel en direct (ce que reçoit le clavier).
- État du périphérique et nombre de zones.
- Profil actif et raison de son activation (manuel, application, planification), accès rapide aux favoris.
- Interrupteur d'éclairage et luminosité du profil.
- Performances : images calculées, commandes USB par seconde, erreurs.
- Alerte si un autre logiciel RGB (G HUB, OpenRGB, iCUE…) est en cours d'exécution.

## Personnalisation RGB

1. **Sélectionnez des zones** en cliquant sur le clavier virtuel (Ctrl+clic pour en ajouter), ou « Tout sélectionner ».
2. **Choisissez une couleur** : carré saturation/valeur, barre de teinte, ou saisie **HEX**, **RGB** (0–255) et **HSV** (teinte en degrés, saturation et valeur en %). 16,8 millions de couleurs disponibles.
3. **Palettes favorites** : « + » ajoute la couleur courante à la palette choisie, « Nouvelle » crée une palette ; clic droit sur une pastille pour la retirer. Les douze dernières couleurs sont mémorisées.
4. **Dégradé personnalisé** : cliquez sur la barre pour ajouter un arrêt, glissez les repères, cliquez sur la pastille pour changer la couleur, puis « Appliquer le dégradé aux zones ».
5. **Zones actives** : décochez une zone pour l'éteindre.
6. **Luminosité globale** du profil.
7. **Calques d'effets** : combinez plusieurs effets. Chaque calque a un mode de fusion (Normal, Addition, Multiplication, Écran, Maximum), une opacité, une liste de zones et ses propres réglages (vitesse, direction, couleurs…). Exemple : « Vague multicolore » + « Lumière réactive à la frappe » en mode Écran.

Les modifications sont d'abord visibles **en aperçu sur le clavier virtuel**. Activez « Aperçu en direct sur le clavier physique » pour les voir aussi sur le clavier. Rien n'est enregistré tant que vous n'avez pas cliqué sur **Appliquer au clavier** ; « Annuler les modifications » revient à l'état du profil.

## Bibliothèque d'effets

39 effets, filtrables par catégorie et par recherche. Chaque effet de la liste affiche un mini-aperçu animé de ses cinq zones (les effets musicaux, écran et frappe y sont animés avec des entrées simulées). Les 30 effets demandés sont tous présents :

Arc-en-ciel dynamique · Vague multicolore · Respiration lumineuse · Tempête électrique · Éclairs aléatoires · Flammes infernales · Lave volcanique · Océan profond · Aurore boréale · Galaxie · Nébuleuse cosmique · Supernova · Pluie de météores · Pulsation cardiaque · Onde de choc · Mode cyberpunk · Néon futuriste · Glitch numérique · Scanner lumineux · Comète lumineuse · Feu et glace · Cascade lumineuse · Lumière réactive à la frappe · Onde lumineuse déclenchée par la frappe · Éclairage réactif à la vitesse de frappe · Disco musical · Visualiseur de basses · Synchronisation avec les couleurs de l'écran · Indicateur de température du processeur · Animation aléatoire intelligente.

S'y ajoutent : Couleurs par zone, Dégradé personnalisé, Animation personnalisée et les modes musicaux (réaction aux basses, médiums et aigus, spectre sur cinq zones, pulsation au rythme, dégradés musicaux, détection des pics).

**Couleurs des effets de frappe** : « Lumière réactive à la frappe » et « Onde lumineuse déclenchée par la frappe » acceptent six modes de couleur — fixe, arc-en-ciel évolutif, nouvelle teinte à chaque frappe, arc-en-ciel selon la zone, aléatoire, dégradé personnalisé — ainsi qu'un fond fixe, arc-en-ciel tamisé ou éteint. Le profil « Frappes arc-en-ciel » combine les deux effets.

Chaque effet a ses propres paramètres (couleurs, dégradés, vitesse, intensité, direction, durée, fréquence…). « Appliquer au profil actif » remplace l'éclairage ; « Ajouter comme calque » le superpose.

## Créateur d'animations

- **Cinq pistes**, une par zone. La bande colorée de chaque piste montre le résultat interpolé.
- **Double-clic** sur une piste : ajoute une image clé (couleur « Couleur des nouvelles images clés »).
- **Clic** : sélectionne ; **Ctrl+clic** : sélection multiple ; **glisser** : déplace dans le temps et vers une autre zone (aimantation 0,05 s, maintenez **Alt** pour la désactiver).
- **Inspecteur** : couleur, instant précis, **courbe d'interpolation** (linéaire, palier, entrée/sortie douces, sinusoïdale, exponentielle, rebond, élastique) et transition par la teinte.
- **Durée** (avec option d'étirement des images clés), **boucle** infinie, limitée (nombre de répétitions) ou aller-retour.
- **Superpositions** : ajoutez un effet de la bibliothèque sur un intervalle de temps ; glissez la barre ou ses bords, réglez fusion, opacité, zones et paramètres.
- **Lecture / Pause / Arrêt**, clic sur la règle pour déplacer la tête de lecture.
- **Annuler / Rétablir** (Ctrl+Z / Ctrl+Y), **Dupliquer** (Ctrl+D), **Supprimer** (Suppr), **Espace** pour lecture/pause.
- Outils de piste : copier une piste vers une autre, rendre une piste muette.
- **Importer / Exporter JSON**, dupliquer une animation entière. Enregistrement automatique.
- **Utiliser dans le profil actif** ajoute l'animation comme calque.

## Synchronisation musicale

Le son réellement joué par Windows est analysé par **WASAPI loopback** (périphérique de sortie par défaut). Le spectre affiché montre les niveaux calculés.

Modes : réaction aux basses, médiums et aigus, spectre sur les cinq zones, pulsation au rythme, disco, dégradés musicaux, détection des pics, visualiseur de basses.
Réglages : sensibilité, filtrage des fréquences (minimum/maximum), lissage, intensité, couleurs.

**Confidentialité** : aucun son n'est enregistré ni transmis ; seuls des niveaux agrégés existent en mémoire. La capture ne fonctionne que lorsqu'un effet musical est actif ou en aperçu.

## Synchronisation avec l'écran

Modes : couleur dominante, cinq régions (bandes verticales de gauche à droite), cinéma (bandes noires ignorées, transitions lentes), gaming (réaction rapide, couleurs saturées).
Réglages : moniteur, fréquence d'analyse (2 à 60 Hz), correction de saturation, lissage des transitions, luminosité.

**Confidentialité** : l'écran est réduit à une vignette de 64×36 pixels analysée en mémoire, jamais enregistrée ni transmise. La capture ne fonctionne que lorsqu'un effet écran est actif ou en aperçu.

## Profils

- Nombre illimité de profils, **enregistrement automatique**.
- Créer, dupliquer, renommer, supprimer, marquer comme **favori**.
- **Importer / Exporter** au format JSON.
- **Applications associées** : saisissez un nom d'exécutable (`valorant.exe`), parcourez, ou choisissez parmi les applications ouvertes. Quand l'application passe au premier plan, le profil s'active ; il est quitté quand vous changez d'application.
- **Planification horaire** : profil, heure de début et de fin (les plages qui passent minuit sont gérées), jours de la semaine.
- Priorité : application associée → plage horaire → profil choisi manuellement. Un choix manuel reste prioritaire tant que l'application au premier plan ne change pas.
- **Restaurer les profils par défaut** réinstalle les douze profils prédéfinis sans toucher à vos profils.

## Paramètres

- Mode sombre ou clair ; **transparence** de la fenêtre sous Windows 11 22H2 et ultérieur : acrylique (arrière-plan flouté, par défaut), Mica (discret) ou opaque ; coins arrondis.
- **Calibrage des couleurs du clavier** : gamma et gains rouge/vert/bleu, appliqués uniquement à ce qui est envoyé au clavier. Choisissez une mire (niveaux de gris, blanc, dégradé, couleurs primaires) affichée sur le clavier, puis ajustez à l'œil : les niveaux de gris doivent paraître régulièrement espacés, le blanc neutre. « Point de départ G213 » propose gamma 1,8, vert 85 %, bleu 70 % ; « Neutre » désactive toute correction.
- Démarrage avec Windows, démarrage réduit, fermeture vers la zone de notification.
- Images par seconde.
- Économie d'énergie : sur batterie et/ou avec l'économiseur de batterie Windows (luminosité et cadence réduites).
- Extinction à la mise en veille et au verrouillage de session ; reconnexion automatique à la reprise.
- Comportement à la fermeture : conserver les couleurs ou éteindre.
- Mode simulation forcé, alerte des logiciels RGB concurrents.
- **Raccourcis clavier globaux** (fonctionnent fenêtre masquée) — par défaut :

| Action | Raccourci |
|---|---|
| Profil suivant | Ctrl+Alt+→ |
| Profil précédent | Ctrl+Alt+← |
| Allumer / éteindre | Ctrl+Alt+L |
| Luminosité + | Ctrl+Alt+↑ |
| Luminosité − | Ctrl+Alt+↓ |
| Afficher la fenêtre | Ctrl+Alt+R |

## Zone de notification

L'icône permet d'ouvrir la fenêtre, de changer de profil, d'allumer/éteindre l'éclairage et de quitter. Fermer la fenêtre laisse l'éclairage actif en arrière-plan (désactivable).

## Diagnostics

Voir le *Guide d'installation*, section « En cas de problème ». Les effets matériels (respiration, cycle) envoient au clavier ses animations intégrées, qui continuent sans le logiciel ; « Reprendre le contrôle logiciel » revient à l'éclairage du profil.

## Confidentialité et sécurité

- Tout est traité localement, hors connexion. Aucune donnée n'est transmise.
- Le contenu des frappes n'est jamais enregistré : le crochet clavier (installé seulement si un effet réactif est actif) convertit immédiatement chaque appui en numéro de zone.
- Le firmware du clavier n'est jamais modifié ; aucun pilote n'est installé ; aucune protection de Windows n'est désactivée.
- Les capacités du clavier sont vérifiées avant chaque commande (5 zones).

## Emplacement des données

`%APPDATA%\G-HubClick` (ou `Donnees` en version portable). Les données des versions précédentes sont transférées automatiquement dans ce dossier au premier lancement :

- `profils\*.json`, `animations\*.json`, `parametres.json`, `journaux\ghubclick.log`.
