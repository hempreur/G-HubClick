# Architecture technique

```
RgbFusionStudio.sln
├── src/RgbFusion.Core        net8.0 — moteur pur, sans dépendance, entièrement testable
│   ├── Color/                RgbColor (HEX/RGB/HSV), Gradient, ColorPalette
│   ├── Layout/               G213Layout : 105 touches AZERTY, 5 zones, codes de balayage → zone
│   ├── Effects/              39 effets, paramètres typés, contexte de rendu, bruit, utilitaires audio
│   ├── Composition/          Calques, modes de fusion, Compositor (état des effets conservé)
│   ├── Animation/            Animation personnalisée, images clés, courbes, boucles, édition, annuler/rétablir
│   ├── Audio/                FFT radix-2, AudioAnalyzer (bandes log, battements, pics)
│   ├── Screen/               ScreenAnalyzer (dominante, régions, bandes noires, saturation)
│   ├── Input/                KeyboardActivity (zones et instants uniquement)
│   ├── Engine/               LightingEngine (boucle temps réel), FrameDispatcher (limitation USB), IRgbDevice
│   ├── Profiles/             Profils, paramètres, planification, résolution automatique, stockage JSON atomique
│   └── Diagnostics/          Journal circulaire
├── src/RgbFusion.Devices     net8.0 — périphériques
│   ├── G213Protocol          trames HID de 20 octets (rapport 0x11)
│   ├── WindowsHid            SetupAPI + hid.dll (pilote HID Microsoft, aucun pilote tiers)
│   ├── Keyboards             IKeyboardDriver (extensible), G213Keyboard, SimulatedKeyboard
│   └── DeviceManager         détection, reconnexion, bascule simulation
├── src/RgbFusion.Platform    net8.0 (API Windows) — services système
│   ├── WasapiLoopbackCapture COM WASAPI en mode loopback
│   ├── ScreenCapture         GDI StretchBlt (HALFTONE) vers vignette 64×36
│   ├── KeyboardHook          WH_KEYBOARD_LL → numéro de zone
│   ├── SystemServices        premier plan, démarrage (HKCU\Run), alimentation, conflits RGB, capteurs (PDH)
│   └── InputHub              démarre/arrête les services selon les effets actifs
├── src/RgbFusion.App         net8.0-windows WPF — interface
│   ├── Services/AppServices  contrôleur central (profils, moteur, veille, bascule auto)
│   ├── Controls/             KeyboardView, ColorPicker, GradientEditor, ParameterEditor, TimelineControl…
│   ├── Views/                9 pages (tableau de bord … diagnostics)
│   └── Themes/               sombre, clair, styles
├── tests/RgbFusion.Tests     tests automatisés (exécutable autonome, sans dépendance)
├── installer/                script Inno Setup
├── presets/                  profils prédéfinis (JSON)
└── .github/workflows         compilation, tests, exécutable, portable, installateur, release
```

## Flux d'une image

1. `LightingEngine` (thread dédié, 10–60 images/s) prépare un `EffectContext` avec les instantanés d'entrée
   (`AudioSnapshot`, `ScreenSnapshot`, `KeyboardSnapshot`, `SensorSnapshot`).
2. La source active (`SetupFrameSource` → `Compositor`) rend chaque calque dans un tampon de 5 couleurs puis les fusionne.
   Une source d'aperçu (page en cours d'édition) est rendue en parallèle pour le clavier virtuel.
3. Luminosité globale, zones désactivées et économie d'énergie sont appliquées.
4. `FrameDispatcher` n'envoie que les zones modifiées, plafonne la cadence (30/s pour le G213) et remplace
   cinq commandes identiques par une commande « toutes zones ». Une erreur d'écriture marque le clavier déconnecté ;
   `DeviceManager` bascule alors en simulation et relance la recherche toutes les 2 s.

## Protocole G213

Commandes de 20 octets envoyées comme rapport de sortie HID 0x11 à l'interface 1 (page d'usage 0xFF43) :

| Commande | Octets |
|---|---|
| Couleur fixe d'une zone | `11 FF 0C 3A <zone 1–5, 0 = toutes> 01 RR GG BB 02 00…` |
| Respiration matérielle | `11 FF 0C 3A 00 02 RR GG BB <période ms sur 2 octets> 00 64 00…` |
| Cycle matériel | `11 FF 0C 3A 00 03 FF FF FF 00 00 <période ms> 64 00…` |

Source : projets libres G213Colors et g810-led. Aucune commande d'écriture de firmware n'est utilisée.

## Ajouter un autre clavier

1. Implémenter `IKeyboardDriver` (identification de l'interface HID + création d'un `IRgbDevice`) dans `RgbFusion.Devices`.
2. Déclarer ses `DeviceCapabilities` (nombre de zones, cadence maximale).
3. L'ajouter à la liste des pilotes dans `AppServices`.

Les effets travaillent sur des zones positionnées (`ZoneCenters`) : une disposition différente nécessite sa propre définition de touches.

## Choix techniques

- **Aucune dépendance NuGet** : HID, WASAPI, GDI, PDH et hooks sont appelés directement. Le logiciel ne dépend ni de G HUB ni d'OpenRGB.
- Les services d'entrée (audio, écran, crochet clavier, capteurs) ne tournent que lorsqu'un effet actif ou en aperçu en a besoin.
- L'état des effets est conservé quand un paramètre change (pas de redémarrage de l'animation).
- Stockage JSON lisible, écritures atomiques (fichier temporaire puis remplacement), fichiers corrompus isolés.
