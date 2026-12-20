<p align="center">
  <img src="assets/rgbfusion-256.png" width="128" alt="Icône RGB Fusion Studio" />
</p>

<h1 align="center">RGB Fusion Studio</h1>

<p align="center">
  Contrôle complet et indépendant de l'éclairage RGB du <b>Logitech G213 Prodigy</b> (AZERTY) sous Windows 11 — sans G HUB.
</p>

---

## Points forts

- **Communication directe** avec le clavier par le pilote HID de Windows : ni G HUB, ni OpenRGB, ni pilote tiers, aucune connexion Internet.
- **Détection et reconnexion automatiques**, mode **simulation** clairement signalé quand le clavier est absent.
- **Respect du matériel** : 5 zones RGB indépendantes, aucun faux éclairage touche par touche ; capacités vérifiées avant chaque commande.
- **39 effets** dont Arc-en-ciel, Tempête électrique, Aurore boréale, Supernova, Pluie de météores, Glitch, Feu et glace, effets réactifs à la frappe, disco musical, synchronisation écran, température processeur, animation aléatoire intelligente…
- **Calques combinables** (Normal, Addition, Multiplication, Écran, Maximum), opacité et zones par calque.
- **Personnalisation par zone** : HEX, RGB, HSV, palettes favorites, dégradés, zones désactivables, aperçu avant application.
- **Créateur d'animations** sans code : timeline à 5 pistes, images clés, 9 courbes, boucles, superpositions d'effets, annuler/rétablir, JSON.
- **Synchronisation musicale** (WASAPI loopback) et **écran** (dominante, 5 régions, cinéma, gaming), 100 % locales, sans enregistrement.
- **Profils illimités** : favoris, import/export, association aux jeux, changement automatique, planification horaire.
- **Intégration Windows** : zone de notification, démarrage automatique, raccourcis globaux, économie d'énergie, veille/reprise, détection des logiciels RGB concurrents.
- **Diagnostics** : interfaces HID, mire de test des zones, effets matériels, journal, rapport exportable.
- Interface **française**, moderne, sombre ou claire, redimensionnable.

## Téléchargement

Voir la page [Releases](https://github.com/hempreur/G-HubClick/releases) : installateur, version portable et exécutable seul (Windows 11 x64).

## Documentation

- [Guide d'installation](docs/GUIDE_INSTALLATION.md)
- [Manuel utilisateur](docs/MANUEL_UTILISATEUR.md)
- [Architecture technique](docs/ARCHITECTURE.md)
- [Notes de version](docs/NOTES_DE_VERSION.md)

## Compilation

```powershell
dotnet build RgbFusionStudio.sln -c Release
dotnet run --project tests/RgbFusion.Tests -c Release      # tests automatisés du moteur
dotnet publish src/RgbFusion.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish/app
```

Le flux GitHub Actions compile, teste, publie l'exécutable, la version portable et l'installateur (Inno Setup) à chaque envoi, et crée une release pour chaque étiquette `v*`.

## État des tests

| Élément | Vérification |
|---|---|
| Moteur d'effets, composition, animations, profils, analyse audio et écran, protocole G213, reconnexion | Tests automatisés (`tests/RgbFusion.Tests`), exécutés en CI |
| Compilation de l'application WPF et de l'installateur | CI Windows (GitHub Actions) |
| Communication avec un G213 physique | **Non testée sur matériel réel pendant le développement** — implémentée d'après le protocole documenté (G213Colors, g810-led). Utilisez *Diagnostics → Lancer le test des zones* pour la vérifier. |
| Capture audio WASAPI, capture d'écran, crochet clavier, interface | Compilés en CI ; non exécutés sur un poste Windows pendant le développement |

## Licence

MIT — voir [LICENSE](LICENSE). Projet indépendant, non affilié à Logitech. Logitech, G213 et G HUB sont des marques de Logitech.
