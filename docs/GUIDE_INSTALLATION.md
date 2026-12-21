# Guide d'installation — RGB Fusion Studio

## Configuration requise

- Windows 11 64 bits (Windows 10 version 1809 ou ultérieure fonctionne également).
- Un clavier **Logitech G213 Prodigy** branché en USB (facultatif : sans clavier, le logiciel fonctionne en **mode simulation**).
- Aucun droit administrateur, aucun pilote, aucune connexion Internet.
- .NET n'a pas besoin d'être installé : l'exécutable embarque son environnement.

## Téléchargement

Rendez-vous sur la page **Releases** du dépôt : <https://github.com/hempreur/G-HubClick/releases>

Quatre fichiers sont proposés :

| Fichier | Usage |
|---|---|
| `RGBFusionStudio-Setup-<version>-win-x64.exe` | Installateur classique (menu Démarrer, désinstallation, démarrage automatique facultatif). |
| `RGBFusionStudio-<version>-portable-win-x64.zip` | Version portable : décompressez et lancez, rien n'est écrit en dehors du dossier. |
| `RGBFusionStudio-<version>-win-x64.exe` | Exécutable seul. |
| `Notice_G-HubClick.pdf` | Notice d'utilisation illustrée. |

Les fichiers ne sont pas signés numériquement. Au premier lancement, Windows SmartScreen peut afficher « Windows a protégé votre ordinateur » : cliquez sur **Informations complémentaires** puis **Exécuter quand même**. Ne désactivez pas SmartScreen.

## Installation avec l'installateur

1. Lancez `RGBFusionStudio-Setup-<version>-win-x64.exe`.
2. Choisissez l'installation pour vous seul (recommandé, aucun droit administrateur) ou pour tous les utilisateurs.
3. Cochez éventuellement « Lancer RGB Fusion Studio au démarrage de Windows ».
4. Terminez : l'application démarre.

Désinstallation : *Paramètres Windows → Applications → Applications installées → RGB Fusion Studio → Désinstaller*. Vos profils restent dans `%APPDATA%\RGB Fusion Studio` (supprimez ce dossier pour tout effacer).

## Version portable

1. Décompressez l'archive où vous voulez (clé USB, dossier personnel…).
2. Lancez `RGBFusionStudio.exe`.

Le fichier `portable.txt` présent à côté de l'exécutable active le mode portable : profils, animations et journaux sont enregistrés dans le sous-dossier `Donnees`.

## Logitech G HUB et OpenRGB

RGB Fusion Studio communique **directement** avec le clavier par le pilote HID générique de Windows (fourni et signé par Microsoft). **G HUB et OpenRGB ne sont pas nécessaires** ; aucune configuration d'OpenRGB n'est requise.

En revanche, si G HUB (ou un autre logiciel RGB) est ouvert, il peut renvoyer ses propres couleurs au clavier et provoquer des clignotements. RGB Fusion Studio détecte ces logiciels et l'indique sur le Tableau de bord. Pour un fonctionnement optimal :

- quittez G HUB depuis sa zone de notification, ou désinstallez-le ;
- ou, dans G HUB, désactivez le contrôle de l'éclairage du G213.

## Premier lancement

- Si le G213 est branché, le Tableau de bord affiche **« CONTRÔLE RÉEL DU CLAVIER »**.
- Sinon, il affiche **« MODE SIMULATION »** : les animations ne s'affichent que sur le clavier virtuel. Dès que vous branchez le clavier, il est détecté automatiquement (recherche toutes les 2 secondes).
- Douze profils prédéfinis sont installés ; le dernier profil utilisé est restauré à chaque démarrage.

## En cas de problème

Ouvrez la section **Diagnostics** :

1. **Rechercher le clavier** force une nouvelle détection.
2. **Lister les interfaces HID Logitech** doit afficher une ligne marquée « interface d'éclairage G213 » (VID 046D, PID C336, rapports de sortie de 20 octets).
3. **Lancer le test des zones** allume chaque zone puis tout le clavier en rouge, vert, bleu, blanc : comparez avec ce que vous voyez.
4. **Exporter le rapport de diagnostic** produit un fichier texte à joindre à un signalement.

Problèmes fréquents :

| Symptôme | Solution |
|---|---|
| Mode simulation alors que le clavier est branché | Fermez G HUB / OpenRGB, débranchez et rebranchez le clavier, essayez un autre port USB. |
| Couleurs qui clignotent ou changent seules | Un autre logiciel RGB est actif (voir Tableau de bord). |
| Synchronisation écran noire | Certains jeux en plein écran exclusif bloquent la capture : utilisez le mode « fenêtré sans bordure ». |
| Pas de réaction à la musique | Vérifiez que le son sort bien par le périphérique de sortie **par défaut** de Windows. |
| Température processeur « indisponible » | Votre PC n'expose pas de zone thermique à Windows ; l'effet utilise alors la charge processeur (indiqué clairement). |

## Compiler depuis les sources

Prérequis : SDK .NET 8 sur Windows.

```powershell
git clone https://github.com/hempreur/G-HubClick.git
cd G-HubClick
dotnet build RgbFusionStudio.sln -c Release
dotnet run --project tests/RgbFusion.Tests -c Release
dotnet publish src/RgbFusion.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish/app
```

L'installateur se construit avec Inno Setup 6 : `ISCC.exe installer\RGBFusionStudio.iss`.
Le flux GitHub Actions `.github/workflows/build.yml` réalise toutes ces étapes automatiquement.
