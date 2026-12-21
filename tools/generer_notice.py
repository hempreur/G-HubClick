#!/usr/bin/env python3
"""Génère la notice d'utilisation PDF de G-HubClick (docs/Notice_G-HubClick.pdf).

Usage : python tools/generer_notice.py <version>
Dépendances : reportlab, Pillow ; polices DejaVu (paquet fonts-dejavu sous Linux).
"""
import os
import sys
from datetime import date

from PIL import Image as PILImage
from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (BaseDocTemplate, CondPageBreak, Frame, Image, KeepTogether, NextPageTemplate, PageBreak,
                                PageTemplate, Paragraph, Spacer, Table, TableStyle)

_Paragraph = Paragraph


def Paragraph(text, style, **kwargs):  # noqa: N802 — typographie française : espaces insécables
    for a, b in (("« ", "«\u00a0"), (" »", "\u00a0»"), (" :", "\u00a0:"), (" ;", "\u00a0;"), (" !", "\u00a0!"), (" ?", "\u00a0?")):
        text = text.replace(a, b)
    return _Paragraph(text, style, **kwargs)


ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VERSION = sys.argv[1] if len(sys.argv) > 1 else "1.0.0"
OUT = os.path.join(ROOT, "docs", "Notice_G-HubClick.pdf")
CAP = os.path.join(ROOT, "docs", "captures")

FONT_DIRS = ["/usr/share/fonts/truetype/dejavu", "C:/Windows/Fonts"]


def font(name):
    for d in FONT_DIRS:
        p = os.path.join(d, name)
        if os.path.exists(p):
            return p
    raise SystemExit(f"Police introuvable : {name}")


pdfmetrics.registerFont(TTFont("Sans", font("DejaVuSans.ttf")))
pdfmetrics.registerFont(TTFont("Sans-Bold", font("DejaVuSans-Bold.ttf")))
pdfmetrics.registerFont(TTFont("Sans-Oblique", font("DejaVuSans-Oblique.ttf")))
pdfmetrics.registerFontFamily("Sans", normal="Sans", bold="Sans-Bold", italic="Sans-Oblique", boldItalic="Sans-Bold")

DARK = colors.HexColor("#0B0D14")
INK = colors.HexColor("#1B2030")
DIM = colors.HexColor("#5A6378")
CYAN = colors.HexColor("#00A9C7")
VIOLET = colors.HexColor("#7C4DFF")
LIGHT = colors.HexColor("#F2F5FA")
LINE = colors.HexColor("#D5DAE6")
WARN_BG = colors.HexColor("#FFF6E0")
WARN = colors.HexColor("#B26A00")

W, H = A4
MARGIN = 18 * mm

st = {
    "body": ParagraphStyle("body", fontName="Sans", fontSize=10, leading=14.5, textColor=INK, spaceAfter=6),
    "small": ParagraphStyle("small", fontName="Sans", fontSize=8.5, leading=12, textColor=DIM),
    "caption": ParagraphStyle("caption", fontName="Sans-Oblique", fontSize=8.5, leading=11, textColor=DIM, alignment=TA_CENTER, spaceBefore=3, spaceAfter=10),
    "h1": ParagraphStyle("h1", fontName="Sans-Bold", fontSize=19, leading=24, textColor=DARK, spaceBefore=4, spaceAfter=10, keepWithNext=1),
    "h2": ParagraphStyle("h2", fontName="Sans-Bold", fontSize=12.5, leading=17, textColor=VIOLET, spaceBefore=10, spaceAfter=5, keepWithNext=1),
    "bullet": ParagraphStyle("bullet", fontName="Sans", fontSize=10, leading=14.5, textColor=INK, leftIndent=14, bulletIndent=3, spaceAfter=3),
    "step": ParagraphStyle("step", fontName="Sans", fontSize=10, leading=14.5, textColor=INK, leftIndent=18, bulletIndent=0, spaceAfter=4),
    "cell": ParagraphStyle("cell", fontName="Sans", fontSize=9, leading=12.5, textColor=INK),
    "cellb": ParagraphStyle("cellb", fontName="Sans-Bold", fontSize=9, leading=12.5, textColor=colors.white),
    "toc": ParagraphStyle("toc", fontName="Sans", fontSize=11, leading=19, textColor=INK),
}

story = []
section_no = [0]


def P(text, style="body"):
    story.append(Paragraph(text, st[style]))


def H1(text, need=55 * mm):
    """Titre de section ; « need » = place minimale requise sous le titre, sinon nouvelle page."""
    story.append(CondPageBreak(need))
    section_no[0] += 1
    story.append(Paragraph(f'<font color="#00A9C7">{section_no[0]:02d}</font>&nbsp;&nbsp;{text}', st["h1"]))


def H2(text):
    story.append(Paragraph(text, st["h2"]))


def bullets(items):
    for i in items:
        story.append(Paragraph(i, st["bullet"], bulletText="•"))


def steps(items):
    for n, i in enumerate(items, 1):
        story.append(Paragraph(i, st["step"], bulletText=f"{n}."))


def box(text, kind="astuce"):
    bg, fg, label = (colors.HexColor("#E6F8FB"), CYAN, "ASTUCE") if kind == "astuce" else (WARN_BG, WARN, "IMPORTANT")
    t = Table([[Paragraph(f'<font name="Sans-Bold" color="{fg.hexval()}">{label}</font>&nbsp;&nbsp;{text}', st["cell"])]],
              colWidths=[W - 2 * MARGIN])
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), bg),
        ("LINEBEFORE", (0, 0), (0, -1), 3, fg),
        ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 10),
        ("TOPPADDING", (0, 0), (-1, -1), 7), ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    story.append(Spacer(1, 4))
    story.append(t)
    story.append(Spacer(1, 8))


def table(rows, widths, header=True):
    data = [[Paragraph(c, st["cellb"] if header and r == 0 else st["cell"]) for c in row] for r, row in enumerate(rows)]
    t = Table(data, colWidths=widths, repeatRows=1 if header else 0)
    style = [
        ("GRID", (0, 0), (-1, -1), 0.5, LINE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 6), ("RIGHTPADDING", (0, 0), (-1, -1), 6),
        ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 4),
        ("ROWBACKGROUNDS", (0, 1 if header else 0), (-1, -1), [colors.white, LIGHT]),
    ]
    if header:
        style.append(("BACKGROUND", (0, 0), (-1, 0), DARK))
    t.setStyle(TableStyle(style))
    story.append(t)
    story.append(Spacer(1, 8))


def shot(name, caption, width=W - 2 * MARGIN - 20 * mm):
    path = os.path.join(CAP, name + ".png")
    w, h = PILImage.open(path).size
    img = Image(path, width=width, height=width * h / w)
    t = Table([[img]], colWidths=[width], hAlign="CENTER")
    t.setStyle(TableStyle([("BOX", (0, 0), (-1, -1), 0.6, LINE), ("LEFTPADDING", (0, 0), (-1, -1), 0),
                           ("RIGHTPADDING", (0, 0), (-1, -1), 0), ("TOPPADDING", (0, 0), (-1, -1), 0),
                           ("BOTTOMPADDING", (0, 0), (-1, -1), 0)]))
    story.append(CondPageBreak(width * h / w + 14 * mm))
    story.append(t)
    story.append(Paragraph(caption, st["caption"]))


# ---------------------------------------------------------------- mise en page

def cover(c, doc):
    c.saveState()
    c.setFillColor(DARK)
    c.rect(0, 0, W, H, stroke=0, fill=1)
    # bandeau dégradé
    steps_n = 120
    for i in range(steps_n):
        t = i / (steps_n - 1)
        r = 0x00 + (0x7C - 0x00) * t
        g = 0xE5 + (0x4D - 0xE5) * t
        b = 0xFF
        c.setFillColorRGB(r / 255, g / 255, b / 255)
        c.rect(i * W / steps_n, H - 6 * mm, W / steps_n + 1, 6 * mm, stroke=0, fill=1)
    logo = os.path.join(ROOT, "assets", "ghubclick-logo.png")
    lw = 150 * mm
    lh = lw * PILImage.open(logo).size[1] / PILImage.open(logo).size[0]
    c.drawImage(logo, (W - lw) / 2, H - 72 * mm, lw, lh, mask="auto")
    c.setFillColor(colors.white)
    c.setFont("Sans-Bold", 30)
    c.drawCentredString(W / 2, H - 95 * mm, "Notice d'utilisation")
    c.setFont("Sans", 12.5)
    c.setFillColor(colors.HexColor("#AAB3C8"))
    c.drawCentredString(W / 2, H - 105 * mm, "Logiciel d'éclairage RGB pour clavier Logitech G213 Prodigy (AZERTY)")
    c.drawCentredString(W / 2, H - 112 * mm, "Windows 11 · sans G HUB · sans connexion Internet")
    shotp = os.path.join(CAP, "tableau-de-bord.png")
    sw = 165 * mm
    sh = sw * PILImage.open(shotp).size[1] / PILImage.open(shotp).size[0]
    c.setStrokeColor(colors.HexColor("#2A3147"))
    c.setLineWidth(1)
    c.roundRect((W - sw) / 2 - 2, 38 * mm - 2, sw + 4, sh + 4, 6, stroke=1, fill=0)
    c.drawImage(shotp, (W - sw) / 2, 38 * mm, sw, sh)
    c.setFont("Sans", 9.5)
    c.setFillColor(colors.HexColor("#8A93A8"))
    c.drawCentredString(W / 2, 22 * mm, f"Version {VERSION} — {date.today().strftime('%d/%m/%Y')}")
    c.drawCentredString(W / 2, 16 * mm, "github.com/hempreur/G-HubClick")
    c.restoreState()


def page(c, doc):
    c.saveState()
    c.setFillColor(CYAN)
    c.rect(MARGIN, H - 12 * mm, 30 * mm, 1.2 * mm, stroke=0, fill=1)
    c.setFillColor(VIOLET)
    c.rect(MARGIN + 30 * mm, H - 12 * mm, 15 * mm, 1.2 * mm, stroke=0, fill=1)
    c.setFont("Sans", 8)
    c.setFillColor(DIM)
    c.drawRightString(W - MARGIN, H - 11.5 * mm, "G-HubClick — Notice d'utilisation")
    c.setStrokeColor(LINE)
    c.line(MARGIN, 13 * mm, W - MARGIN, 13 * mm)
    c.drawString(MARGIN, 9 * mm, f"Version {VERSION}")
    c.drawRightString(W - MARGIN, 9 * mm, f"{doc.page}")
    c.restoreState()


doc = BaseDocTemplate(OUT, pagesize=A4, leftMargin=MARGIN, rightMargin=MARGIN, topMargin=18 * mm, bottomMargin=18 * mm,
                      title="G-HubClick — Notice d'utilisation", author="G-HubClick", subject="Logitech G213 Prodigy")
frame = Frame(MARGIN, 18 * mm, W - 2 * MARGIN, H - 36 * mm, id="f")
doc.addPageTemplates([PageTemplate(id="cover", frames=[frame], onPage=cover),
                      PageTemplate(id="page", frames=[frame], onPage=page)])

# ---------------------------------------------------------------- contenu

story.append(NextPageTemplate("page"))
story.append(PageBreak())

story.append(Paragraph("Sommaire", st["h1"]))
toc = ["Présentation", "Installation", "Premier démarrage", "L'interface", "Personnaliser les couleurs",
       "Bibliothèque d'effets", "Créateur d'animations", "Synchronisation musicale et écran", "Profils",
       "Paramètres et calibrage", "Zone de notification et raccourcis", "Diagnostics et dépannage",
       "Confidentialité et caractéristiques"]
for i, t in enumerate(toc, 1):
    story.append(Paragraph(f'<font color="#00A9C7"><b>{i:02d}</b></font>&nbsp;&nbsp;&nbsp;{t}', st["toc"]))
story.append(Spacer(1, 14))
box("Cette notice décrit G-HubClick version " + VERSION + ". Le manuel détaillé et les mises à jour sont disponibles sur "
    "github.com/hempreur/G-HubClick.")
story.append(PageBreak())

# 1
H1("Présentation")
P("G-HubClick pilote l'éclairage RGB du clavier <b>Logitech G213 Prodigy</b> sous Windows 11, sans Logitech G HUB. "
  "Le logiciel communique directement avec le clavier par le pilote USB standard de Windows : aucun pilote à installer, "
  "aucun compte, aucune connexion Internet.")
H2("Les cinq zones du G213")
P("Le G213 possède <b>cinq zones lumineuses</b>. Chaque zone affiche une seule couleur à la fois ; l'éclairage touche par "
  "touche n'existe pas sur ce modèle. Tous les effets du logiciel sont conçus pour ces cinq zones.")
table([["Zone", "Touches concernées"],
       ["1 — Bloc gauche", "Échap, F1–F3, ² & é \" ', Tab A Z E, Verr. maj Q S D, Maj < W X C, Ctrl Win Alt"],
       ["2 — Bloc central", "F4–F7, ( - è _ ç, R T Y U I, F G H J K, V B N , ;, Espace"],
       ["3 — Bloc droit", "F8–F12, à ) = Retour arrière, O P ^ $ Entrée, L M ù *, : ! Maj, Alt Gr Win Menu Ctrl"],
       ["4 — Navigation", "Impr, Défil, Pause, Inser, Orig, Pg↑, Suppr, Fin, Pg↓, flèches"],
       ["5 — Pavé numérique", "Verr num et toutes les touches du pavé"]], [42 * mm, W - 2 * MARGIN - 42 * mm])
H2("Points forts")
bullets(["39 effets lumineux, combinables en calques.",
         "Couleur par zone (HEX, RGB, HSV), palettes favorites, dégradés et aperçu avant application.",
         "Créateur d'animations sans programmation.",
         "Synchronisation avec la musique et avec l'écran.",
         "Profils illimités, changement automatique selon le jeu ou l'heure.",
         "Calibrage des couleurs, thème sombre ou clair, fond transparent Windows 11."])

# 2
H1("Installation")
H2("Configuration requise")
bullets(["Windows 11 64 bits (Windows 10 version 1809 ou ultérieure également compatible).",
         "Clavier Logitech G213 Prodigy branché en USB — facultatif : sans clavier, le logiciel fonctionne en mode simulation.",
         "Aucun droit administrateur ni installation de .NET n'est nécessaire."])
H2("Téléchargement")
P("Rendez-vous dans la rubrique <b>Releases</b> du dépôt GitHub et choisissez :")
table([["Fichier", "Utilisation"],
       ["G-HubClick-Setup-…-win-x64.exe", "Installateur : menu Démarrer, icône Bureau, désinstallation, démarrage automatique facultatif."],
       ["G-HubClick-…-portable-win-x64.zip", "Version portable : à décompresser n'importe où (clé USB…). Les données restent dans le dossier."],
       ["G-HubClick-…-win-x64.exe", "Exécutable seul, à lancer directement."]], [68 * mm, W - 2 * MARGIN - 68 * mm])
H2("Installer")
steps(["Lancez l'installateur.",
       "Choisissez « pour moi uniquement » (recommandé, sans droits administrateur).",
       "Cochez si besoin « Lancer au démarrage de Windows ».",
       "Terminez : le logiciel démarre."])
box("Les fichiers ne sont pas signés numériquement. Si Windows SmartScreen affiche « Windows a protégé votre ordinateur », "
    "cliquez sur « Informations complémentaires » puis « Exécuter quand même ». Ne désactivez pas SmartScreen.", "important")
H2("Mettre à jour")
P("Quittez le logiciel depuis l'icône de la zone de notification (clic droit → <b>Quitter</b>), puis installez la nouvelle version. "
  "Vos profils, animations et réglages sont conservés.")

# 3
H1("Premier démarrage")
P("Au lancement, le clavier est détecté automatiquement. La pastille en bas du menu indique le mode :")
table([["Indicateur", "Signification"],
       ["Vert — « G213 connecté, contrôle réel »", "Les couleurs sont envoyées au clavier."],
       ["Orange — « Mode simulation »", "Aucun clavier n'est piloté : les effets s'affichent uniquement sur le clavier virtuel. "
                                        "Dès que le G213 est branché, il est reconnu (recherche toutes les 2 secondes)."]],
      [62 * mm, W - 2 * MARGIN - 62 * mm])
box("Si Logitech G HUB (ou un autre logiciel RGB) est ouvert, il peut renvoyer ses propres couleurs et provoquer des "
    "clignotements. Le Tableau de bord vous prévient : quittez ce logiciel depuis sa zone de notification.", "important")
P("Douze profils prédéfinis sont installés au premier lancement. Le dernier profil utilisé est restauré à chaque démarrage.")
H2("Le tutoriel guidé")
P("Au premier démarrage, un tutoriel présente chaque section en douze étapes : la fenêtre s'assombrit et l'élément expliqué est "
  "mis en évidence. Avancez avec <b>Suivant</b> ou les flèches du clavier. <b>Passer le tutoriel</b> (ou la touche Échap) le ferme à "
  "tout moment ; vous pourrez le revoir depuis <b>Paramètres → Apparence → Revoir le tutoriel</b> ou le menu de l'icône de notification.")

# 4
H1("L'interface", need=175 * mm)
P("Le menu latéral donne accès aux neuf sections. Le <b>Tableau de bord</b> montre en direct ce qu'affiche le clavier, "
  "le profil actif, la luminosité et les performances.")
shot("tableau-de-bord", "Tableau de bord : clavier virtuel en direct, périphérique, profil actif, éclairage et performances.")
table([["Section", "Rôle"],
       ["Tableau de bord", "Vue d'ensemble, profil actif, favoris, luminosité, marche/arrêt."],
       ["Personnalisation RGB", "Couleur de chaque zone, dégradés, zones actives, calques d'effets."],
       ["Bibliothèque d'effets", "Les 39 effets avec aperçu animé et réglages."],
       ["Créateur d'animations", "Timeline à cinq pistes pour créer vos propres animations."],
       ["Synchronisation musicale", "L'éclairage réagit au son joué par le PC."],
       ["Synchronisation écran", "Le clavier reprend les couleurs affichées."],
       ["Profils", "Création, favoris, import/export, applications associées, planification."],
       ["Paramètres", "Apparence, démarrage, énergie, calibrage, raccourcis."],
       ["Diagnostics", "Test du clavier, journal, rapport de diagnostic."]], [52 * mm, W - 2 * MARGIN - 52 * mm])

# 5
H1("Personnaliser les couleurs", need=175 * mm)
shot("personnalisation", "Personnalisation RGB : sélection des zones sur le clavier virtuel et sélecteur de couleur.")
steps(["<b>Sélectionnez une zone</b> en cliquant sur le clavier virtuel. Ctrl+clic ajoute d'autres zones ; « Tout sélectionner » les prend toutes.",
       "<b>Choisissez la couleur</b> dans le carré et la barre de teinte, ou saisissez une valeur HEX (#00E5FF), RGB (0 à 255) ou HSV.",
       "<b>Ajustez la luminosité globale</b> et décochez les zones que vous voulez éteindre.",
       "Observez le résultat sur le clavier virtuel. Activez « Aperçu en direct sur le clavier physique » pour le voir aussi sur le clavier.",
       "Cliquez sur <b>Appliquer au clavier</b>. Le profil est enregistré automatiquement. « Annuler les modifications » revient en arrière."])
H2("Palettes et dégradés")
bullets(["« + » ajoute la couleur courante à la palette choisie ; « Nouvelle » crée une palette ; clic droit sur une pastille pour la retirer.",
         "Les douze dernières couleurs utilisées sont proposées automatiquement.",
         "Dégradé : cliquez sur la barre pour ajouter un point de couleur, glissez les repères, puis « Appliquer le dégradé aux zones »."])
H2("Calques d'effets")
P("Plusieurs effets peuvent être superposés. Chaque calque possède un mode de fusion (Normal, Addition, Multiplication, Écran, "
  "Maximum), une opacité, ses zones et ses propres réglages (vitesse, direction, couleurs…). Exemple : « Vague multicolore » "
  "en fond et « Lumière réactive à la frappe » en mode Écran par-dessus.")

# 6
H1("Bibliothèque d'effets", need=175 * mm)
shot("bibliotheque", "Bibliothèque : chaque effet affiche un mini-aperçu animé de ses cinq zones.")
P("Recherchez un effet ou filtrez par catégorie, réglez ses paramètres, puis cliquez sur <b>Appliquer au profil actif</b> "
  "(remplace l'éclairage) ou <b>Ajouter comme calque</b> (superpose l'effet).")
table([["Catégorie", "Effets"],
       ["Base", "Couleurs par zone, Dégradé personnalisé"],
       ["Dynamique", "Arc-en-ciel dynamique, Vague multicolore, Tempête électrique, Éclairs aléatoires, Pulsation cardiaque, "
                     "Onde de choc, Mode cyberpunk, Glitch numérique, Scanner lumineux, Feu et glace, Cascade lumineuse"],
       ["Ambiance", "Respiration lumineuse, Flammes infernales, Lave volcanique, Océan profond, Néon futuriste"],
       ["Cosmique", "Aurore boréale, Galaxie, Nébuleuse cosmique, Supernova, Pluie de météores, Comète lumineuse"],
       ["Réactif clavier", "Lumière réactive à la frappe, Onde déclenchée par la frappe, Réactif à la vitesse de frappe"],
       ["Musique", "Disco musical, Visualiseur de basses, Réaction aux basses, Médiums et aigus, Spectre sur cinq zones, "
                   "Pulsation au rythme, Dégradés musicaux, Détection des pics"],
       ["Système", "Synchronisation avec l'écran, Température du processeur"],
       ["Personnalisé", "Animation aléatoire intelligente, Animation personnalisée"]], [34 * mm, W - 2 * MARGIN - 34 * mm])
box("Effets de frappe en arc-en-ciel : dans « Couleur de l'impact », choisissez Arc-en-ciel, Nouvelle teinte à chaque frappe, "
    "Selon la zone, Aléatoire ou Dégradé. Le fond peut être fixe, arc-en-ciel tamisé ou éteint. Le profil « Frappes arc-en-ciel » "
    "en donne un exemple.")

# 7
H1("Créateur d'animations", need=175 * mm)
shot("createur-animations", "Créateur d'animations : une piste par zone, images clés et tête de lecture.")
steps(["Cliquez sur <b>Nouvelle</b> et donnez un nom à l'animation.",
       "Choisissez la « Couleur des nouvelles images clés », puis <b>double-cliquez</b> sur une piste pour poser une image clé.",
       "Glissez les images clés pour les déplacer dans le temps ou vers une autre zone (Alt : sans aimantation).",
       "Sélectionnez une image clé pour modifier sa couleur, son instant et sa <b>courbe de transition</b> "
       "(linéaire, palier, douce, sinusoïdale, exponentielle, rebond, élastique).",
       "Réglez la durée et la boucle (infinie, nombre de répétitions, aller-retour).",
       "Ajoutez si vous le souhaitez un effet de la bibliothèque en <b>superposition</b> sur un intervalle de temps.",
       "Cliquez sur <b>Utiliser dans le profil actif</b>. L'enregistrement est automatique ; l'export JSON permet de partager l'animation."])
table([["Raccourci", "Action"],
       ["Espace", "Lecture / pause"], ["Ctrl+Z / Ctrl+Y", "Annuler / rétablir"],
       ["Ctrl+D", "Dupliquer la sélection"], ["Suppr", "Supprimer la sélection"],
       ["Ctrl+clic", "Sélection multiple"]], [40 * mm, W - 2 * MARGIN - 40 * mm])

# 8
H1("Synchronisation musicale et écran")
H2("Musique")
P("Le son joué par Windows (périphérique de sortie par défaut) est analysé en temps réel. Choisissez un mode, puis réglez la "
  "sensibilité, les fréquences prises en compte, le lissage et l'intensité. Le spectre affiché montre l'analyse en direct.")
shot("synchronisation-musicale", "Synchronisation musicale : modes, analyse en direct et réglages.")
H2("Écran")
P("Le clavier reprend les couleurs de l'écran choisi. Modes : <b>couleur dominante</b>, <b>cinq régions</b> (bandes verticales de "
  "gauche à droite), <b>cinéma</b> (bandes noires ignorées, transitions lentes), <b>gaming</b> (réaction rapide, couleurs "
  "saturées). Réglez la fréquence d'analyse, la saturation et le lissage.")
box("Certains jeux en plein écran exclusif empêchent la capture : utilisez le mode « fenêtré sans bordure » du jeu.")

# 9
H1("Profils", need=175 * mm)
shot("profils", "Profils : liste, applications associées et planification horaire.")
bullets(["<b>Nouveau, Dupliquer, Renommer, Supprimer, Favori</b> : gestion courante ; les favoris apparaissent sur le Tableau de bord.",
         "<b>Importer / Exporter</b> : un profil est un fichier JSON partageable.",
         "<b>Applications associées</b> : saisissez un exécutable (ex. valorant.exe), parcourez, ou choisissez une application ouverte. "
         "Le profil s'active quand l'application passe au premier plan.",
         "<b>Planification horaire</b> : profil, heure de début et de fin, jours de la semaine (les plages qui passent minuit sont gérées).",
         "Priorité : application associée, puis plage horaire, puis profil choisi manuellement.",
         "<b>Restaurer les profils par défaut</b> réinstalle les profils prédéfinis sans toucher aux vôtres."])

# 10
H1("Paramètres et calibrage", need=175 * mm)
shot("parametres", "Paramètres : apparence, démarrage, performances et énergie.")
H2("Apparence")
P("Thème sombre ou clair. Sous Windows 11 (22H2 ou ultérieur), la fenêtre peut être <b>acrylique</b> (arrière-plan flouté visible "
  "à travers la fenêtre), <b>Mica</b> (plus discret) ou <b>opaque</b>.")
H2("Calibrage des couleurs du clavier")
P("Les LED du clavier ne restituent pas les couleurs comme un écran. Le calibrage corrige uniquement ce qui est envoyé au clavier :")
steps(["Choisissez la mire <b>Niveaux de gris</b> : elle s'affiche sur le clavier.",
       "Réglez le <b>gamma</b> jusqu'à ce que les cinq zones paraissent régulièrement espacées, de très sombre (zone 1) à pleine intensité (zone 5).",
       "Passez à la mire <b>Blanc</b> et baissez le gain bleu (et un peu le vert) jusqu'à obtenir un blanc neutre.",
       "Vérifiez avec la mire « Dégradé » puis choisissez « Aucune ». « Point de départ G213 » propose une base, « Neutre » annule la correction."])
H2("Démarrage, énergie et session")
bullets(["Démarrage avec Windows, démarrage réduit, fermeture vers la zone de notification.",
         "Économie d'énergie sur batterie ou avec l'économiseur de batterie : luminosité et cadence réduites.",
         "Extinction au verrouillage de session et à la mise en veille ; reconnexion automatique à la reprise.",
         "À la fermeture : conserver les dernières couleurs ou éteindre le clavier."])

# 11
H1("Zone de notification et raccourcis")
P("L'icône G-HubClick près de l'horloge permet d'ouvrir la fenêtre, de changer de profil, d'allumer ou d'éteindre l'éclairage et "
  "de quitter. Fermer la fenêtre laisse l'éclairage actif en arrière-plan.")
P("Les raccourcis suivants fonctionnent même fenêtre masquée ; ils se modifient dans Paramètres → Raccourcis clavier globaux.")
table([["Action", "Raccourci par défaut"],
       ["Profil suivant", "Ctrl + Alt + flèche droite"], ["Profil précédent", "Ctrl + Alt + flèche gauche"],
       ["Allumer / éteindre l'éclairage", "Ctrl + Alt + L"], ["Augmenter la luminosité", "Ctrl + Alt + flèche haut"],
       ["Diminuer la luminosité", "Ctrl + Alt + flèche bas"], ["Afficher la fenêtre", "Ctrl + Alt + R"]],
      [80 * mm, W - 2 * MARGIN - 80 * mm])

# 12
H1("Diagnostics et dépannage", need=175 * mm)
shot("diagnostics", "Diagnostics : état de la connexion, test des zones, communication USB et journal.")
bullets(["<b>Rechercher le clavier</b> relance la détection.",
         "<b>Lister les interfaces HID Logitech</b> doit afficher une ligne « interface d'éclairage G213 ».",
         "<b>Lancer le test des zones</b> allume chaque zone puis tout le clavier en rouge, vert, bleu et blanc : comparez avec le clavier.",
         "<b>Exporter le rapport de diagnostic</b> crée un fichier texte à joindre à un signalement."])
table([["Problème", "Solution"],
       ["Mode simulation alors que le clavier est branché", "Fermez G HUB / OpenRGB, débranchez puis rebranchez le clavier, essayez un autre port USB."],
       ["Couleurs qui clignotent ou changent seules", "Un autre logiciel RGB est actif (voir l'alerte du Tableau de bord)."],
       ["Pas de réaction à la musique", "Vérifiez que le son sort par le périphérique de sortie par défaut de Windows."],
       ["Synchronisation écran noire", "Passez le jeu en mode fenêtré sans bordure."],
       ["Température processeur indisponible", "Le PC n'expose pas de capteur à Windows : l'effet utilise la charge du processeur."],
       ["Couleurs ternes ou blanc bleuté", "Utilisez le calibrage des couleurs (section 10)."]],
      [62 * mm, W - 2 * MARGIN - 62 * mm])

# 13
H1("Confidentialité et caractéristiques")
H2("Confidentialité et sécurité")
bullets(["Tout est traité localement, hors connexion : aucune donnée n'est transmise.",
         "Le contenu des frappes n'est jamais enregistré : chaque appui est immédiatement converti en numéro de zone, et ce suivi "
         "n'est actif que si un effet réactif est utilisé.",
         "Aucun son ni aucune image de l'écran ne sont enregistrés : seuls des niveaux et des couleurs moyennes sont calculés en mémoire.",
         "Le firmware du clavier n'est jamais modifié ; aucun pilote n'est installé ; aucune protection de Windows n'est désactivée."])
H2("Emplacement des données")
P("Profils, animations, paramètres et journaux : <b>%APPDATA%\\G-HubClick</b> (ou dossier « Donnees » à côté de "
  "l'exécutable en version portable). Pour tout effacer après désinstallation, supprimez ce dossier.")
H2("Caractéristiques techniques")
table([["Élément", "Valeur"],
       ["Système", "Windows 11 x64 (Windows 10 1809+ compatible)"],
       ["Clavier pris en charge", "Logitech G213 Prodigy (USB VID 046D, PID C336), disposition AZERTY"],
       ["Zones pilotables", "5 zones RGB indépendantes, 16,8 millions de couleurs"],
       ["Cadence d'envoi", "Jusqu'à 30 mises à jour par seconde ; seules les zones modifiées sont envoyées"],
       ["Communication", "Pilote HID de Windows (aucun pilote tiers), sans G HUB ni OpenRGB"],
       ["Licence", "MIT — logiciel libre"]], [52 * mm, W - 2 * MARGIN - 52 * mm])
P("Logitech, G213 et G HUB sont des marques de Logitech. G-HubClick est un projet indépendant, non affilié à Logitech.", "small")

doc.build(story)
print("Notice générée :", OUT)
