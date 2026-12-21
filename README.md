<p align="center">
  <img src="assets/ghubclick-logo.png" width="560" alt="G-HubClick" />
</p>

<p align="center">
  <b>Contrôle complet et indépendant de l'éclairage RGB du clavier Logitech G213 Prodigy (AZERTY) sous Windows 11 — sans G HUB.</b>
</p>

<p align="center">
  <a href="https://github.com/hempreur/G-HubClick/releases/latest"><img alt="Télécharger" src="https://img.shields.io/github/v/release/hempreur/G-HubClick?label=T%C3%A9l%C3%A9charger&style=for-the-badge&color=00B8D4"></a>
  <a href="https://github.com/hempreur/G-HubClick/releases/latest/download/Notice_G-HubClick.pdf"><img alt="Notice PDF" src="https://img.shields.io/badge/Notice-PDF-7C4DFF?style=for-the-badge"></a>
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4?style=for-the-badge&logo=windows">
  <img alt="Licence MIT" src="https://img.shields.io/badge/licence-MIT-555?style=for-the-badge">
</p>

<p align="center">
  <img src="docs/captures/tableau-de-bord.png" width="860" alt="Tableau de bord de G-HubClick" />
</p>

## Pourquoi G-HubClick ?

- **Sans G HUB, sans pilote, hors connexion** : le logiciel parle directement au clavier par le pilote USB standard de Windows.
- **39 effets** pensés pour les 5 zones du G213 (arc-en-ciel, aurore boréale, supernova, pluie de météores, flammes, glitch, cyberpunk…), **combinables en calques**.
- **Effets de frappe** en couleur fixe, arc-en-ciel, aléatoire ou dégradé.
- **Créateur d'animations** sans code : timeline à cinq pistes, images clés, courbes, boucles, export JSON.
- **Synchronisation** avec la musique jouée par le PC et avec les couleurs de l'écran.
- **Profils** illimités, changement automatique selon le jeu ou l'heure, raccourcis clavier globaux.
- **Calibrage des couleurs** du clavier, thème sombre ou clair, fond transparent Windows 11.
- **Tutoriel guidé** au premier lancement, qu'on peut passer à tout moment.
- **Léger et respectueux** : rien n'est enregistré ni transmis, le contenu des frappes n'est jamais lu.

## Téléchargement

Rendez-vous sur la page **[Releases](https://github.com/hempreur/G-HubClick/releases/latest)** :

| Fichier | Pour qui ? |
|---|---|
| `G-HubClick-Setup-…-win-x64.exe` | **Recommandé** — installateur classique (menu Démarrer, icône Bureau, désinstallation). |
| `G-HubClick-…-portable-win-x64.zip` | Version portable, à décompresser n'importe où. |
| `G-HubClick-…-win-x64.exe` | Exécutable seul. |
| `Notice_G-HubClick.pdf` | **Notice d'utilisation** illustrée (14 pages). |

> Les fichiers ne sont pas signés numériquement : si Windows SmartScreen s'affiche, cliquez sur « Informations complémentaires » puis « Exécuter quand même ».

## Captures d'écran

| Personnalisation RGB | Bibliothèque d'effets |
|---|---|
| <img src="docs/captures/personnalisation.png" alt="Personnalisation RGB" /> | <img src="docs/captures/bibliotheque.png" alt="Bibliothèque d'effets" /> |
| **Créateur d'animations** | **Synchronisation musicale** |
| <img src="docs/captures/createur-animations.png" alt="Créateur d'animations" /> | <img src="docs/captures/synchronisation-musicale.png" alt="Synchronisation musicale" /> |
| **Synchronisation écran** | **Profils** |
| <img src="docs/captures/synchronisation-ecran.png" alt="Synchronisation écran" /> | <img src="docs/captures/profils.png" alt="Profils" /> |
| **Paramètres** | **Thème clair** |
| <img src="docs/captures/parametres.png" alt="Paramètres" /> | <img src="docs/captures/tableau-de-bord-clair.png" alt="Thème clair" /> |

## Le G213 et ses 5 zones

Le G213 Prodigy possède **cinq zones RGB** : bloc gauche, bloc central, bloc droit, navigation/flèches et pavé numérique. Chaque zone affiche une couleur à la fois ; l'éclairage touche par touche n'existe pas sur ce modèle, et G-HubClick ne le simule pas.

## Documentation

- 📘 **[Notice d'utilisation (PDF)](https://github.com/hempreur/G-HubClick/releases/latest/download/Notice_G-HubClick.pdf)**
- [Guide d'installation](docs/GUIDE_INSTALLATION.md)
- [Manuel utilisateur](docs/MANUEL_UTILISATEUR.md)
- [Architecture technique](docs/ARCHITECTURE.md)
- [Notes de version](docs/NOTES_DE_VERSION.md)

## Pour les développeurs

```powershell
dotnet build GHubClick.sln -c Release
dotnet run --project tests/GHubClick.Tests -c Release          # tests automatisés du moteur
dotnet publish src/GHubClick.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish/app
python tools/generer_notice.py <version>                       # régénère la notice PDF
```

C# / .NET 8 / WPF, sans dépendance externe. À chaque envoi sur `main`, GitHub Actions compile, exécute les tests, lance l'interface pour la vérifier, puis produit l'exécutable, la version portable et l'installateur. Quand le numéro de version de `Directory.Build.props` change, une release est publiée automatiquement et les anciennes sont retirées.

## Licence

MIT — voir [LICENSE](LICENSE). Projet indépendant, non affilié à Logitech. Logitech, G213 et G HUB sont des marques de Logitech.
