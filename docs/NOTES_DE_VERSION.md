# G-HubClick 1.4.0

## Nouveautés

- **Tutoriel guidé au premier lancement** : douze étapes présentent chaque section en mettant en évidence l'élément concerné. Il peut être passé à tout moment (bouton « Passer le tutoriel » ou touche Échap) et revu depuis Paramètres → Apparence → « Revoir le tutoriel » ou le menu de l'icône de notification.
- Le logiciel porte désormais son nom **G-HubClick** partout, jusque dans le code source et le dossier de données (`%APPDATA%\G-HubClick`).

## Mise à jour depuis une version précédente

- Vos profils, animations et réglages sont **transférés automatiquement** vers le nouveau dossier au premier lancement.
- L'ancien exécutable, ses raccourcis et l'ancienne entrée de démarrage automatique sont remplacés par l'installateur.

---

# G-HubClick 1.3.2

## Changement

- L'exécutable, l'installateur et les fichiers de la release portent le nom G-HubClick.

---

# G-HubClick 1.3.1

## Nouveautés

- **Notice d'utilisation PDF** illustrée (14 pages), jointe à la release, incluse dans la version portable et installée avec un raccourci dans le menu Démarrer.
- Page GitHub refaite : logo G-HubClick et captures d'écran de toutes les sections.

---

# G-HubClick 1.3.0

## Nouveautés

- Nouvelle identité visuelle **G-HubClick** : logo dans le menu, icône de l'exécutable, des raccourcis, de l'installateur et de la zone de notification ; titre de la fenêtre.
- **Fond transparent façon Windows 11** : effet acrylique (arrière-plan flouté visible à travers la fenêtre) activé par défaut, ou Mica discret, ou opaque (Paramètres → Apparence). Les cartes deviennent légèrement translucides.

---

# G-HubClick 1.2.1

## Correction

- Erreur « L'élément spécifié est déjà l'enfant logique d'un autre élément » lors d'un retour sur la page Paramètres, ou en cliquant sur « Point de départ G213 » / « Neutre » dans le calibrage.

---

# G-HubClick 1.2.0

## Nouveautés

- **Calibrage des couleurs du clavier** (Paramètres) : gamma et balance des blancs par canal, avec mires affichées sur le clavier (niveaux de gris, blanc, dégradé, primaires). Corrige les dégradés délavés et le blanc bleuté des LED, sans changer l'aperçu à l'écran.
- **Apparence Windows 11** : fond translucide Mica, coins arrondis, barre de titre assortie au thème.
- **Bibliothèque** : mini-aperçu animé pour chaque effet.

## Retiré

- Les essais expérimentaux d'adressage touche par touche : vérifiés sur un G213 réel, ils confirment que le clavier n'accepte que ses 5 zones.

---

# G-HubClick 1.1.0

## Nouveautés

- **Effets de frappe en arc-en-ciel** : « Lumière réactive à la frappe » et « Onde lumineuse déclenchée par la frappe » proposent désormais six modes de couleur : couleur fixe, arc-en-ciel qui évolue pendant le fondu, nouvelle teinte à chaque frappe, arc-en-ciel selon la zone, couleur aléatoire, dégradé personnalisé (avec vitesse et saturation réglables).
- **Fond animé** pour ces effets : couleur fixe, arc-en-ciel tamisé ou éteint.
- **Vitesse de frappe** : nouveau style « Arc-en-ciel accéléré par la frappe ».
- Nouveau profil prédéfini **Frappes arc-en-ciel**.
- **Diagnostics → Expérimental — adressage touche par touche** :
  1. sondage des index de zone 6 à 31 pour détecter d'éventuelles zones cachées ;
  2. essai du protocole « par touche » des G410/G810 (rangée A Z E R T Y… en damier rouge/bleu), envoyé seulement si le clavier expose l'interface HID nécessaire.
  Ces essais n'envoient que des commandes de couleur, jamais d'écriture du firmware.

---

# G-HubClick 1.0.0

Première version : contrôle complet de l'éclairage du Logitech G213 Prodigy (AZERTY) sous Windows 11, sans G HUB ni OpenRGB.

## Contenu

- Pilotage direct par HID (pilote Microsoft), détection et reconnexion automatiques, mode simulation clairement signalé.
- 39 effets (dont les 30 effets du cahier des charges), calques combinables avec modes de fusion.
- Personnalisation par zone : HEX, RGB, HSV, palettes favorites, dégradés, zones désactivables, aperçu avant application.
- Créateur d'animations : 5 pistes, images clés, 9 courbes, boucles, superpositions d'effets, annuler/rétablir, JSON.
- Synchronisation musicale (WASAPI loopback) et écran, traitées localement sans enregistrement.
- Profils illimités, favoris, import/export, association aux applications, planification horaire.
- Zone de notification, démarrage avec Windows, raccourcis globaux, économie d'énergie, veille/reprise, détection des logiciels RGB concurrents.
- Outil de diagnostic : interfaces HID, mire de test des zones, effets matériels, journal et rapport.

## Fichiers

- `G-HubClick-Setup-…-win-x64.exe` : installateur (sans droits administrateur).
- `G-HubClick-…-portable-win-x64.zip` : version portable.
- `G-HubClick-…-win-x64.exe` : exécutable seul.

## Limites connues

- Le G213 ne dispose que de 5 zones : aucun éclairage par touche.
- Les exécutables ne sont pas signés : Windows SmartScreen peut demander une confirmation.
- La température du processeur dépend de ce que Windows expose (zone thermique ACPI) ; sinon la charge processeur est utilisée.
- La capture d'écran GDI ne voit pas certains jeux en plein écran exclusif.
- La communication avec le clavier physique a été implémentée d'après le protocole documenté par les projets libres, mais **n'a pas pu être testée sur un G213 réel** pendant le développement : utilisez la section Diagnostics pour vérifier chaque zone et signalez tout écart.
