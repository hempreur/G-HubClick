# RGB Fusion Studio 1.0.0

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

- `RGBFusionStudio-Setup-…-win-x64.exe` : installateur (sans droits administrateur).
- `RGBFusionStudio-…-portable-win-x64.zip` : version portable.
- `RGBFusionStudio-…-win-x64.exe` : exécutable seul.

## Limites connues

- Le G213 ne dispose que de 5 zones : aucun éclairage par touche.
- Les exécutables ne sont pas signés : Windows SmartScreen peut demander une confirmation.
- La température du processeur dépend de ce que Windows expose (zone thermique ACPI) ; sinon la charge processeur est utilisée.
- La capture d'écran GDI ne voit pas certains jeux en plein écran exclusif.
- La communication avec le clavier physique a été implémentée d'après le protocole documenté par les projets libres, mais **n'a pas pu être testée sur un G213 réel** pendant le développement : utilisez la section Diagnostics pour vérifier chaque zone et signalez tout écart.
