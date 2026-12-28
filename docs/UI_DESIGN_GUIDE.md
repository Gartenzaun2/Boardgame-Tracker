# Boardgame Tracker – UI Design Guide

## 1. Geltungsbereich

Kanonische Quelle für spielübergreifende visuelle Sprache, wiederverwendbare
Interaktionsmuster und Accessibility. Spielergänzungen stehen unter
`docs/Games/<GameName>/UI_DESIGN_GUIDE.md`.

Konkrete Screenstruktur/Maße: [UI_WIREFRAME.md](UI_WIREFRAME.md).
Fachverhalten: [PRODUCT_SPEC.md](PRODUCT_SPEC.md).
XAML-/Binding-/ViewModel-Regeln: [CODE_GUIDELINES.md](CODE_GUIDELINES.md).

> Das Theme bildet den neutralen App-Rahmen. Fachliche Spielvisuals behalten ihre
> eigene Semantik.

Ein Theme ändert visuelle Ressourcen, aber nicht Navigation, Abstände, Größen,
Informationshierarchie oder fachliches Verhalten.

## 2. Themes und Tokens

Themes:

```text
Arche Nova (hell)
TFM (hell)
Arche Nova (Dunkel)
TFM (Dunkel)
```

**Arche Nova (Dunkel) ist der Default** ohne gültige gespeicherte Auswahl.
Gespeicherte Auswahl vor der ersten App-Ansicht anwenden; Wechsel ohne Neustart.

Die native Splashfläche bleibt fest `#141A17`, weil sie vor dem Laden der
MAUI-Preferences entsteht.

Für Theme-Farben verwenden Screens und Features die semantischen Farbrollen aus
Abschnitt 3, keine konkreten Theme-Namen oder Ad-hoc-Farben. Neue semantische
Statusrollen nur für reale Zustände zentral bereitstellen.

- `GameContextText` / `GameContextBorder`: ausschließlich nicht-interaktive
  Spielkontext-Capsule, kein Status oder Auswahlzustand, nicht pro Spiel verschieden.
- `DisabledSurface` / `DisabledText`: deaktivierte Aktionen.
- `IconSurface`: eingebettete Grafik-/Farbwahlfelder; `GameGraphicText` ist der
  feste dunkle Textton auf hellen fachlichen Grafikbadges.
- `ModalOverlay`: Hintergrund hinter Dialogen/modaler Auswahl dimmen, Screen
  bleibt erkennbar. `BusyOverlay` / `BusyIndicator` nur für tatsächliche
  blockierende Busy-/Ladezustände.

### Live-Spielanzeige

Die Live-Spielanzeige folgt dem aktuellen App-Theme einschließlich Wechsel
während der Partie. Kein separates Widget-Theme oder unabhängig gepflegte native
Palette. Native Systemdarstellung, Kontrast, Schriftgröße, Touchflächen und
Always-On-Anzeige haben bei Bedarf Vorrang vor pixelgenauer Gleichheit.
Spielerfarben behalten ihre fachliche Semantik und sind nicht das einzige
Unterscheidungsmerkmal. Die Spielkontext-Capsule folgt den gemeinsamen Regeln
(`Game.BadgeText`, `GameContextText` / `GameContextBorder`). Auch individuelle
Darstellungen verwenden das BGT-App-Logo, niemals ein Spiellogo.

Kontextaktionen bevorzugt direkt beim zugehörigen Inhalt anbieten, sofern die
Plattform dies unterstützt. Aktionen erkennbar und für Accessibility beschrieben;
reine Statusinformationen bleiben nicht-interaktiv. Keine Aktion pro Darstellung
doppeln. Kompakt bleiben, ohne Scrollbereiche, Untermenüs, Seitenwechsel oder
komplexe Eingabeformulare.
Konkrete Anordnung, Umfang und Varianten: [UI_WIREFRAME.md](UI_WIREFRAME.md).

## 3. Paletten

| Rolle | Arche Nova (hell) | TFM (hell) | Arche Nova (Dunkel) | TFM (Dunkel) |
|---|---|---|---|---|
| AppBackground | `#E5F2EC` | `#F3EEE8` | `#101A1B` | `#141214` |
| Surface | `#F7FBF9` | `#FCFAF7` | `#1B2B30` | `#231C1D` |
| CardSurface | `#D5ECF2` | `#E8C6BE` | `#263D49` | `#482A2B` |
| CardOutline | `#78B0BE` | `#C18575` | `#426070` | `#80504A` |
| SurfaceSecondary | `#E5F0DA` | `#F1E8E0` | `#213B37` | `#2B2223` |
| Primary | `#427C35` | `#A8643B` | `#70A98E` | `#B97849` |
| PrimaryPressed | `#326427` | `#8C512E` | `#61977E` | `#AF7047` |
| PrimaryForeground | `#FFFFFF` | `#FFFFFF` | `#10251C` | `#1C130F` |
| SelectedSurface | `#D6EABC` | `#E7D6C8` | `#34594E` | `#5A3332` |
| SelectedBorder | `#6F9C4E` | `#B97C56` | `#729B87` | `#D09464` |
| TextPrimary | `#263D32` | `#43342E` | `#F0F5F6` | `#F5EEE8` |
| TextSecondary | `#4F696B` | `#625047` | `#C0D0D7` | `#D3BEB5` |
| Outline | `#BBD4CE` | `#D7C9BD` | `#354A49` | `#4C3A36` |
| NavigationBackground | `#F7FBF9` | `#FCFAF7` | `#172326` | `#1A1516` |
| NavigationText | `#4F696B` | `#625047` | `#AEBBB4` | `#B8AAA2` |
| NavigationSelectedSurface | `#DCECC7` | `#E8DCD2` | `#34594E` | `#5A3332` |
| NavigationSelectedText | `#263D32` | `#43342E` | `#F0F5F6` | `#FFF7F1` |
| MarsStatus | `#A33722` | `#A33722` | `#FF9A80` | `#FF9A80` |
| Danger | `#B3261E` | `#B3261E` | `#FFB4AB` | `#FFB4AB` |
| DangerSurface | `#F9DEDC` | `#F9DEDC` | `#5F2423` | `#5F2423` |
| DisabledSurface | `#DAE4DF` | `#E8E3DE` | `#222A26` | `#231C1D` |
| DisabledText | `#4F696B` | `#625047` | `#F0F4F1` | `#D3BEB5` |
| BusyOverlay | `#99000000` | `#99000000` | `#99000000` | `#99000000` |
| ModalOverlay | `#66000000` | `#66000000` | `#66000000` | `#66000000` |
| IconSurface | `#EEF5F1` | `#EEF3FB` | `#EEF5F1` | `#EEF5F1` |
| GameGraphicText | `#101713` | `#101713` | `#101713` | `#101713` |
| BusyIndicator | `#FFFFFF` | `#FFFFFF` | `#FFFFFF` | `#FFFFFF` |
| RecognitionHigh | `#256A37` | `#256A37` | `#8CD9A3` | `#8CD9A3` |
| RecognitionMedium | `#806000` | `#806000` | `#F5D45E` | `#F5D45E` |
| GameContextText | `#176B80` | `#4B6C78` | `#678AB8` | `#D8AA87` |
| GameContextBorder | `#176B80` | `#4B6C78` | `#678AB8` | `#D8AA87` |

Die Capsule nutzt einen eigenständigen Theme-Akzent statt `Primary` oder
`SelectedBorder`: Petrolblau in Arche Nova (hell), Blaugrau in TFM (hell),
dezentes Blau in Arche Nova (Dunkel). `GameContextText` und `GameContextBorder`
haben innerhalb eines Themes denselben Farbwert (Tabelle); Verwendung gemäß Abschnitt 2.

Theme-Identitäten und Farbwelten:

- **Arche Nova (hell)**: Arche Nova Light – Lagoon Blue + Natural Leaf; hellgrünlicher
  Hintergrund, lagoonblaue Karten, blattgrüne Aktionen und frischgrüne Auswahl.
  Gespeicherte ID `DeepForest = 0`.
- **TFM (hell)**: Polar Mars – Balanced Copper; neutral-warmer Polar-Hintergrund,
  kupferrosafarbene Karten, kupferbraune Hauptaktionen. `RoyalBlue = 1`.
- **Arche Nova (Dunkel)**: Ark Nova Midnight; dunkelgrünliche Grundfläche,
  blaugraue Karten und gedämpftes Salbeigrün für Hauptaktionen. `AppTheme.Dark = 2`
  bleibt auch mit zusätzlichem Theme unverändert; keine Migration erforderlich.
  Nicht neu festgelegte Sonderrollen behalten ihre bisherigen Werte.
- **TFM (Dunkel)**: Terraforming Mars Dark – Marsrot V2; Basalt-Hintergrund,
  marsrote Karten, kupferne Aktionen über eigene Rollen getrennt von Navigation
  und Auswahl. `DarkTfm = 3`.

TFM (hell) nutzt den nativen Light-Modus, beide Dark-Themes den nativen Dark-Modus.
Theme-Auswahl gilt appweit, unabhängig vom ausgewählten Spiel.

## 4. Flächen und Formulare

- `AppBackground`: Screen-Grundfläche.
- `Surface`: allgemeine Interaktionsfläche, etwa Formularelemente.
- `CardSurface` / `CardOutline`: Hintergrund und Kontur normaler Inhaltskarten über den zentralen `CardBorder`-Stil. Fachlich eingefärbte Spielerflächen und bewusst farbcodierte Elemente behalten ihre eigenen Ressourcen; ausgewählte Elemente ihre Auswahlfarben. Dialoge behalten ihre Dialogressourcen.
- `NavigationBackground`: eigene Bottom-Navigationsfläche, unabhängig von Inhaltskarten.
- `SelectedSurface`: tatsächlich ausgewählter Zustand.
- `SurfaceSecondary`: leichte Fläche sekundärer Aktionen, keine weitere Kartenebene.

> Karten sind Inhalt, Buttons sind Aktionen, Formulare bleiben flach,
> Metainformation benötigt keine Karte.

Sektionen werden zuerst über Abstand/Überschrift getrennt; `HeaderDivider` nur
gezielt. Detail-/Bearbeitungsheader bleiben auf `AppBackground`.
Leerzustände erhalten keine dekorative Karte.

Fachlich farbige Spielerflächen bleiben als bewusste Ausnahme themeunabhängig
(siehe Abschnitt 9).

## 5. Aktionen und Icons

- **PrimaryCompactButton:** wichtigste Seitenaktion.
- **SecondaryActionButton:** normale nachgeordnete Aktion. Der quadratische
  Würfelbutton zur Startspielerwahl übernimmt Höhe, Hintergrund, Umrandung und
  Rundung der benachbarten Vorbereitungsaktionen über den gemeinsamen Iconbuttonstil.
- **TextActionButton:** kleine kontextuelle Aktion ohne starke Fläche.
- **DangerButton:** destruktive Aktion; bei weitreichenden Folgen bestätigen.

`CompactActionButton` ist nur gemeinsame Stilbasis. Disabled bleibt technisch
deaktiviert und visuell erkennbar.

**Untere Aktionsbereiche:** Seitenbezogene Hauptaktionen im unteren
Aktionsbereich stehen fest außerhalb des scrollbaren Inhalts, unabhängig von
Listenlänge und Scrollposition. Bei sichtbarer Tab-Navigation liegt der Bereich
unmittelbar darüber. Vergleichbare Seiten verwenden gemeinsame Layoutmechanismen,
einheitliche Abstände und Buttonhöhen unter Berücksichtigung der Safe Areas.
Status- und Fehlermeldungen dürfen keinen Leerraum unter den Aktionen erzeugen.
Inhaltsbezogene Aktionen verbleiben beim Inhalt; ohne untere Aktionen entfällt
der Bereich vollständig.

Sichtbare Aktionsicons einheitlich zurückhaltend (**20–24 dp**), unabhängig von
ihren mindestens **44–48 dp** großen Touchflächen. Zurück, Info, Bearbeiten und
Farbpalette appweit gleich verwenden. Bildressourcen statt fontabhängiger
Unicode-Icons; Iconbuttons transparent, mit semantischer Beschreibung (Pointer
optional Tooltip). Touchflächen dürfen sichtbare Grafiken nicht vergrößern.
Bei verschachtelten Aktionen Mindesttouchfläche bzw. feste Grafikmaße auf der
jeweils zuständigen Ebene setzen; Rahmen und Grafik ausrichten. Keine doppelten
oder konkurrierenden Größenanforderungen.

Navigierbare ganze Listenzeilen/Karten öffnen genau ein Ziel und zeigen rechts
einen dekorativen Chevron ohne eigene Tap-/Fokusaktion. Separate Aktionen
(Bearbeiten, Kamera, Info, Palette, Hoch/Runter, Spezialkarten) haben eigene,
nicht überlappende Touchflächen. Rein informative Karten ohne Chevron/Tap;
Auswahlkacheln ohne Navigations-Chevron. In der Spieler-/Gruppenverwaltung
öffnet ausschließlich der Stift den Editor.

Die Vorschau der letzten Partie in der Vorbereitung liegt als kompakte
Metainformation direkt auf der Seitenfläche. Sie hat keinen eigenen
Hintergrund, Rahmen, Schatten oder zusätzliche Button-Optik. Ein dezenter
Chevron kennzeichnet die Navigation. Die gesamte Vorschau ist
ein natives, mindestens 44 dp hohes Touch- und Screenreader-Ziel. Datum,
Uhrzeit und Ergebnis dürfen umbrechen. Der Leerzustand ist normaler Text
ohne Touchziel.

**Einstellungen:** flache Übersichten mit markanten größeren Gruppenüberschriften
statt dekorativer Karten oder zusätzlicher Zwischen-Seiten. Allgemeine und
spielspezifische Einstellungen nutzen dieselben Styles:

- `SettingsPageBody`: 20 dp horizontal; `SettingsContent`: 12 dp Abstand;
  `SettingsRow`: mindestens 48 dp; `SettingsSectionTitle`: 21 dp.
- `SettingsItemLabel`: 16 dp, `TextPrimary`; Auswahlwerte 15 dp,
  `SettingsHintLabel`: 13 dp. Vergleichbare Auswahlen rechtsbündig, 132 dp breit.
- `SettingsLookup` mit `SettingsLookupHost`: mindestens 44 dp hohe gemeinsame
  Button-Touchfläche. Einzige sichtbare Kontur `SettingsLookupFrame`:
  Rundung 8 dp, vertikal 2 dp eingerückt (40 dp hoch bei 44 dp Gesamthöhe).
  Transparenter nativer Button ohne eigenen Rahmen, Padding 8/2 dp;
  SVG-Chevron nach unten 14 × 10 dp, Abstand zum Text 4 dp.
  Kontur/Pfeil ohne eigene Touch-/Accessibility-Ziele.
- Lange Werte/Beschriftungen und größere Systemschrift dürfen umbrechen;
  Höhe wächst ohne feste Maximalhöhe oder Auslassungspunkte.
- Abschnitte mit `SettingsSectionTitle` beginnen. Navigierbare Zeilen behalten
  den Chevron rechts, Auswahlen die gemeinsamen Lookup-Styles.
- Boolesche Einstellungen einschließlich Live-Spielanzeige verwenden
  `SettingsSwitchRow` mit `SettingsRow`. Beschriftung links, optionales Info-Icon
  und nativer Switch rechts, jeweils vertikal zur gemeinsamen Zeilenmitte
  ausgerichtet. Zwischen sichtbaren Elementen liegen 12 dp. Ein konkreter
  Hinweis steht 4 dp darunter. Fehlende Elemente belegen keinen Platz.
  Switch und Info-Aktion sind für Screenreader beschriftet.
- Allgemeine Erklärungen in App-Informationsdialogen hinter dem Info-Icon neben
  der Beschriftung.
  Info/Switch jeweils mindestens 44 dp Touchfläche, getrennte Spalten ohne
  Überlappung. Konkrete Sperrbegründung sichtbar, solange Bedienung gesperrt.

Spielzeitdauern werden in kompakten App-eigenen Anzeigen einheitlich als
`H:mm h` dargestellt (z. B. `1:20 h` oder `0:08 h`; Stunden ohne führende
Null, Minuten zweistellig, volle Minuten abgeschnitten, keine Sekunden).
Der Partieheader stellt nach Beginn der Zeitmessung „Dauer:“ voran. Für die
Überschrift der Zeitübersicht im Ergebnis wird die Dauer ausgeschrieben,
z. B. „Dauer: 1 Stunde 20 Minuten“. Beide Varianten stellt der gemeinsame
Formatter bereit, einschließlich lokalisierter Einheiten und korrekter Singular-/
Pluralformen. Native Live-Spielanzeigen folgen weiterhin ihren
plattformspezifischen Produktregeln. Die Anzeigepräzision verändert
gespeicherte Zeitwerte nicht.

Sichtbare echte Zeitpunkte werden lokal im kulturabhängigen kurzen Datum-/Uhrzeitformat dargestellt (bei deutscher Kultur etwa 31.07.2026 13:55). Reine Kalenderdaten und Monatsüberschriften behalten ihr fachlich passendes Format. Persistenz, Offset-/UTC-Behandlung und Serialisierung werden dadurch nicht verändert.

### Gemeinsame Zeitübersicht

- `SessionTimeBreakdownView` verwendet den bestehenden Abschnittsüberschriftenstil.
  Sie bestimmt Sichtbarkeit und Layout anhand der Zahl der gelieferten
  Abschnitte. Bei weniger als zwei Abschnitten entfällt die gesamte Übersicht
  samt Überschrift und Abständen.
- Bei zwei bis drei Abschnitten stehen die ausgeschriebene Beschriftung links
  und die kompakte Dauer rechtsbündig über dem jeweiligen Balken. Dieser
  nutzt die gesamte Inhaltsbreite.
- Ab vier Abschnitten stehen Kurzbeschriftung oder Symbol links, der Balken
  mittig und die kompakte Dauer rechtsbündig. Die linke Spalte richtet sich nach
  ihrem Inhalt. Fehlen Kurzbeschriftung und Symbol, erscheint die
  ausgeschriebene Beschriftung. Lange Beschriftungen und größere Systemschrift
  dürfen die Zeilenhöhe vergrößern.
- Verwaltungszeit erscheint im kompakten Layout als monochromes Klemmbrett.
  Symbole und Kurzbeschriftungen haben ihre ausgeschriebene Bedeutung für
  Screenreader. Wenn das Modul lokalisierte Erklärungen zu den sichtbaren
  Symbolen oder Kürzeln liefert, öffnet das Info-Icon neben der Überschrift den
  gemeinsamen App-Informationsdialog.
- Balkenfüllung und dezente Spur sind abgerundet und etwa 6–8 dp hoch.
  Die Füllung ist proportional zur längsten angezeigten Dauer. Die Skala
  verwendet tatsächliche Zeitwerte. Abschnittsdauern mit der Anzeige
  `0:00 h` haben eine leere Spur, auch bei einer positiven Dauer unter
  einer Minute.
- Standardfarbe ist `Primary`. Verwaltungszeit verwendet eine neutrale,
  kontrastreiche Farbrolle. Der Abschnitt erhält keine zusätzliche Kartenumrandung.
- Das Spielmodul liefert Überschrift und fachlich relevante Abschnitte in
  Anzeigereihenfolge mit vollständiger Beschriftung, Dauer und optionaler
  Kurzbeschriftung, Symbolquelle, Erklärung und semantischer Farbressource.
  Die Komponente formatiert und skaliert diese Werte.

### Asset-Aufbereitung und Dateigröße

Produktive Bildressourcen hinsichtlich Auflösung, Dateigröße und Dateiformat
auf ihren tatsächlichen Verwendungszweck optimieren.

- Rastergrafiken nur so groß vorhalten, wie es die maximale vorgesehene
  Darstellung einschließlich relevanter Pixeldichten erfordert. Die erforderliche
  Darstellungsqualität auf allen unterstützten Plattformen erhalten.
- Geeignete Vektorformate für skalierbare Grafiken bevorzugen.
- Unnötige Auflösungsvarianten, Duplikate und ungenutzte Bildressourcen vermeiden.
- Bei neuen oder geänderten Bildressourcen Dateigröße und Darstellungsqualität
  prüfen.
- Hochauflösende Originale und Bearbeitungsdateien gemäß
  [SETUP.md](../SETUP.md#entwicklungs--und-arbeitsmaterial) extern archivieren,
  sofern sie nicht unmittelbar für die App benötigt werden.

## 6. Navigation und Filter

Bottom-Navigation verwendet `NavigationBackground` und eine obere `Outline`.
Aktiver Tab: `NavigationSelectedSurface` + `NavigationSelectedText` hinter Icon
und Beschriftung; nicht nur über Textfarbe kenntlich machen.

**Spielen-Tab und Aktiv-Symbol sind verschiedene Zeichen:** Das Spielen-Tab-Icon
zeigt das abstrahierte **App-Logo**. Das nicht interaktive Aktiv-Symbol an einem
Spiel- oder Gruppeneintrag signalisiert ausschließlich eine aktuell offene
Partie/Wertung; es ist **nicht** das Spielen-Tab-Logo und darf nicht durch dieses
ausgetauscht werden. Das Aktiv-Symbol muss in allen Themes über eine geeignete
semantische Vordergrundfarbe deutlich sichtbar sein; ein fest schwarzes Symbol
auf dunklem Hintergrund ist unzulässig.

Kurze Filter sind kompakte Chips:

- normal `Surface` + `Outline`;
- ausgewählt `SelectedSurface` + `SelectedBorder` + sichtbare Markierung.

Sie sind nicht unnötig vollbreit; lange Auswahllisten dürfen bei realem Bedarf
suchbar werden.

### Segmente und gemeinsamer Seitenheader

**Mitspieler** nutzt den Segment-Umschalter **Spieler | Gruppen** für gleichrangige
Verwaltungsansichten unterhalb von Header und Divider. Segmente sind keine
Filterchips und verschieben den Titel nicht.

Der gemeinsame `SegmentButton` nutzt ausschließlich diese VisualStates:

- **Normal:** `SurfaceSecondary` / `TextPrimary`.
- **Selected:** `SelectedSurface` / `SelectedBorder`, kontrastreiche Schrift.
- **Disabled:** sichtbar gesperrt, aber lesbar; Vorrang vor Selected. Nach
  Reaktivierung Zustand aus der erhaltenen Auswahl wieder bestimmen.

Jeder Zustand definiert Hintergrund, Text, Kontur, Konturstärke und Opazität
vollständig über semantische dynamische Ressourcen; keine konkurrierenden
Auswahl-Trigger. Hintergrund/Text gemeinsam auf Kontrast prüfen, nicht durch
pauschal reduzierte Opazität unleserlich machen. Theme-Wechsel ohne Neustart.

Alle regulären Pages verwenden **eine wiederverwendbare allgemeine Header-Komponente** mit zwei Varianten:

```text
Hauptbereich (Spielen, Historie, Mitspieler, Einstellungen):
[Titel]                                              [Aktionsicons]
HeaderDivider

Unterseite:
[Zurück] [Titel]                                     [Aktionsicons]
[Spielkontext-Capsule] [erste Unterüberschrift]
[zweite Unterüberschrift]
HeaderDivider
```

- **Feste Geometrie:** Linker sichtbarer Anker bei **16 dp** für Hauptseitentitel,
  linke Zurück-Pfeilspitze, Badge-Außenkante und Metadaten. Unterseitentitel
  **12 dp nach dem sichtbaren rechten Pfeilende**, Platz auch bei verborgenem
  Pfeil reservieren. Titel je Variante immer an identischer X-/Y-Position mit
  identischer Schriftgröße/-stärke, Zeilenhöhe und oberem Abstand. Beide Varianten
  liegen vertikal gleich hoch; nur der Zurück-Bereich verschiebt den Unterseitentitel
  horizontal. Aktionsicons und optionale Kontextzeilen verschieben den Titel nicht.
- **Zurück und Aktionen:** Zurück, Titel und Aktionsgrafiken vertikal mittig auf
  gemeinsamer Achse. Feste Größe, Touchfläche und Anker für Zurück und Aktionen.
  Rechte **44-dp-Touchflächen** ohne Zwischenraum (44 dp Mittelpunktabstand),
  Grafiken etwa 24 dp. Rechter äußerer Anker bleibt fest; Icons wachsen mit festem
  Abstand nach links. Entfällt ein linkes Icon, bleiben rechts liegende Icons
  unverändert; entfällt das äußerste rechte Icon, übernimmt das nun rechte seinen
  Anker. Titelstart unverändert, keine Überlappung mit Aktionen.
- **Kontextzeilen:** Capsule am linken Header-Inhaltsrand ohne Zurück-Spalte.
  Erste Unterüberschrift **6 dp rechts neben der tatsächlich gemessenen Capsule**,
  vertikal mittig auf derselben Zeile; keine feste Badge-Spalte oder künstliche
  Leerspalte. Die Position ist deshalb relativ zur Capsule, nicht absolut fixiert. Zweite optionale
  Unterüberschrift im dritten Zeilenbereich am linken Inhaltsrand. Ohne Badge
  beginnt bereits der erste Kontexttext dort. Nur benötigte Zeilen anzeigen;
  lange Namen dürfen im vorgesehenen Bereich verständlich umbrechen.
- **Abstände:** Sichtbare Titelzeile mindestens **36 dp**, bei größeren Schriftmetriken
  wachsend. 44-dp-Touchflächen bestimmen nicht die Zeilenhöhe; sie dürfen in freie
  Bereiche ragen, aber nicht in Kontextzeilen oder andere Controls. Titel/Icons
  mittig ohne lokale Titel-Margins. **4 dp** bis zur ersten und zwischen den
  Kontextzeilen. Header-Inhaltsrand und Abstand zentral; übriges Page-Padding
  beeinflusst die Geometrie nicht. Seitenlokale negative Ausgleichs-Margins
  vermeiden, bestehende bei Umstellung durch konsistente Einbettung ersetzen.
- **Divider:** Nur seine vertikale Position folgt Anzahl/Höhe der tatsächlich
  vorhandenen Kontextzeilen mit einheitlichem Abstand.
- **Verwandte Screens:** Titel, Zurück, Badge-Anker und unveränderte Icons bleiben
  über Seitenwechsel hinweg stabil (insbesondere Wertung, Gleichstände, Ergebnis
  und Korrektur). Keine Page-eigenen Header mit abweichenden Font-/Paddingwerten.

- **Pausenaktion:** Der gemeinsame Spielkontext-Header bietet laufenden Partien und Vorbereitungen mit bereits gestarteter Zeitmessung
  rechts eine 56 dp breite Aktion, deren Touchfläche 30 dp vom rechten
  Headerrand eingerückt ist. Sie erstreckt sich über Titel und Kontextzeilen
  und sitzt vertikal mittig oberhalb des Dividers. Pause und Play stehen
  im gleichen Kreis und behalten beim Wechsel Position und Touchfläche bei.
  Accessibility benennt die jeweils verfügbare Aktion. Titel, Zurück und
  Kontext behalten ihre linken Anker.
- **Zuständigkeit:** Die Komponente regelt Darstellung und Slots, nicht Rücknavigation, Screenzustand oder konkrete Spieltypen. Pages liefern Handler/Aktionen; Spielmodule liefern Badge-Text und vollständigen Spielnamen. Modal- und Auswahlheader verwenden dieselbe Geometrie, soweit sie als reguläre Seitenheader auftreten; Dialoge behalten ihre dokumentierten Dialogmuster.

Die **Spielkontext-Capsule** ist ein nicht-interaktives Kontextlabel, kein Button
oder Auswahlchip. Innerhalb eines Themes für alle Spiele einheitlich:
**24 dp Gesamthöhe** einschließlich Kontur/Padding, transparenter Hintergrund,
vollständig gerundete Pille, **2 dp** Kontur, **8 dp** horizontales Padding,
**13 dp Bold** (Schrift nicht für stärkere Betonung vergrößern). Vertikales Padding
vergrößert die Gesamthöhe nicht; Text mittig. Breite aus Text/Padding ohne
Mindestbreite oder feste Spalte. Nur registrierter Badge-Text variiert;
Screenreader erhalten stets den vollständigen Spielnamen.

**Badge-Regel:** Jede Unterseite mit genau einem konkreten Spielkontext zeigt die Capsule; rein allgemeine Unterseiten (etwa Spieler oder Gruppe anlegen/bearbeiten, Spiele verwalten) sowie die Spieleübersicht zeigen keine. Der Titel benennt die **Funktion** (z. B. „Einstellungen“), die Capsule das **Spiel**. Der allgemeine Header kennt keine konkreten Spiele.

## 7. Dialoge und modale Auswahl

Jede reine Auswahlansicht zeigt oben links den gemeinsamen Zurück-/Exit-IconButton und keinen zusätzlichen Schließen-Textbutton unten. Auf normalen Pages navigiert er zurück, bei modaler Auswahl bricht er ab. Dies gilt auch für Single-Choice-Listen über `AppDialogPage.ChooseAsync`. Informations-, Bestätigungs-, Sicherheits- und destruktive Dialoge behalten ihre expliziten Textaktionen.

### SelectionDialog

Page-interne Auswahl verwendet `SelectionDialog`:

```text
Root
├─ deaktivierter Page-Inhalt mit Screen-Padding
├─ modales Auswahl-Overlay (ModalOverlay)
└─ Busy-Layer (BusyOverlay)
```

Modale und Busy-Overlays decken die gesamte ContentPage-Fläche ab. Der gemeinsame
Root-Container besitzt kein Screen-Padding; dieses liegt auf dem normalen
Seiteninhalt. Overlays liegen direkt im Root, Dialogcontainer erhalten ihren
eigenen Abstand zum Bildschirmrand.

Hintergrundinhalt ist auch für Fokus/Accessibility deaktiviert. Globale
Shell-Navigation bleibt unberührt. Eine offene Auswahl ist kein Busy-Zustand; Busy
bleibt separat und sperrt gegebenenfalls auch Dialogaktionen. System-Zurück schließt
zuerst die Auswahl.

Darstellung: `AppBackground` außen, `Surface`-Einträge, ausgewählt
`SelectedSurface` + `SelectedBorder` + sichtbare Markierung.

Zum Schließen gilt der gemeinsame Zurück-/Exit-IconButton (Stil `IconButton`),
kein zusätzliches X oder Text-Schließen.

### AppDialogPage

Informationen, Fehler, Sicherheitsabfragen und einfache App-Auswahlen verwenden
`AppDialogPage`. System-Zurück bricht ab und bestätigt niemals implizit.
Längere Inhalte sind scrollbar. In Informations- und Bestätigungsdialogen nutzt Bestätigung Primary bzw. Danger, Abbruch eine
getrennte Textaktion.

Durchsuchbare Auswahldialoge fokussieren beim Öffnen einmalig das geladene
Suchfeld und fordern die Bildschirmtastatur an. Die Suche ignoriert äußere
Leerzeichen und Groß-/Kleinschreibung. Leere Eingaben liefern keine Treffer.
Der Suchtext muss am Namensanfang, nach Leerraum oder trennenden Satzzeichen
oder an einem Großbuchstaben des hinterlegten Namens beginnen. So findet
„Lo“ auch „PhobLog“ und „Phob Log“, aber nicht „Phoblog“. Namensanfänge
stehen zuerst. Innerhalb beider Treffergruppen bleibt die Reihenfolge der
angebotenen Auswahl erhalten.

Dialoge verändern keine ungespeicherten Entwürfe der darunterliegenden Page.

## 8. Info, Busy und Fehler

Längere Sektionserklärungen liegen hinter dem gemeinsamen Info-Icon statt als
dauerhafte Infokarten oder wiederholte Hilfetexte.

Nur bei **wirklich global null Spielern oder Gruppen** darf ein kurzer sichtbarer Einstiegshinweis den ersten notwendigen Schritt erklären. Gefilterte Listen und Spiele ohne zugeordnete Gruppen trotz vorhandener globaler Gruppen zeigen keinen solchen Onboarding-Text.

Busy blockiert betroffenen Inhalt und offene Dialogaktionen über die Ressourcen
in Abschnitt 2. Fehler nur bei vorhandenem Fehlertext anzeigen.

Technische Mehrfachaufruf-/Async-Regeln stehen in
[CODE_GUIDELINES.md](CODE_GUIDELINES.md).

## 9. PlayerColor-Darstellung

Globale Presentation-Palette:

| Farbe | Hintergrund | Text |
|---|---|---|
| Red | `#D96B63` | `#312220` |
| Yellow | `#E7C84A` | `#403716` |
| Green | `#73A66F` | `#243723` |
| Blue | `#6FA9D2` | `#253B4B` |
| Black | `#555B58` | `#E4E9E6` |
| White | `#F4F4F1` | `#39413D` |
| Orange | `#E59A45` | `#493117` |
| Brown | `#805B42` | `#F0E8E2` |
| Purple | `#70599E` | `#EEEAF4` |
| Pink | `#D985AD` | `#472838` |
| Turquoise | `#6EB7B4` | `#264543` |
| Gray | `#9AA2A0` | `#323936` |

Die Paare bleiben in allen Themes identisch; unbekannte Darstellungswerte fallen
auf Gray zurück. Jede Kombination muss für normalen Text mindestens 4,5:1 Kontrast
erreichen. Die Kontrastprüfung verwendet relative sRGB-Luminanz ohne Rundung der
Prüfschwelle. UI-Hexwerte sind keine Kamera-/Trainingswerte.

Farbe ist nie die einzige Identifikation; Name und gegebenenfalls Reihenfolge bleiben sichtbar. In Partievorbereitung, laufender Partie, Wertung und Ergebnis erscheint bei erfasster Farbe ihr lokalisierter Name direkt hinter dem Spielernamen in Klammern, kleiner (12 dp) und nicht fett. Bei Platzmangel ist ein Umbruch zulässig; keine grundsätzlich reservierte zusätzliche Farbzeile.

### Spielabhängige Farbauswahl in der Partievorbereitung

Wenn ein Spiel `PlayerColor` verwendet:

- nur seine erlaubte Teilmenge anbieten;
- optional **Keine Farbe**;
- Inline-Auswahl unter dem jeweiligen Spielerkopf per Palette, keine separate
  Auswahldialogseite; die aktuelle Farbe nicht nochmals als Option anbieten;
- verfügbare Farboptionen kompakt in bis zu zwei Zeilen bei üblicher
  Bildschirmbreite (maximal zwölf Katalogfarben); bei schmaler Breite/großer
  Schrift weiter umbrechen, gemeinsame Touchflächen und Accessibility wahren;
- Auswahl unmittelbar übernehmen und Inline-Palette schließen, erneuter Tap
  auf Palette schließt ohne Änderung;
- Änderungen im Formularentwurf sofort sichtbar machen;
- bei Auswahl einer bereits belegten Farbe die sichtbaren Zuordnungen tauschen
  statt eine doppelte Zuordnung darzustellen;
- ohne Farbunterstützung Farbstatus und Palettenaktion ausblenden.

Diese Auswahl steht nicht in der allgemeinen Gruppe-/Spielerverwaltung unter **Mitspieler**. Änderungen im Vorbereitungsentwurf dürfen den Gruppendefault erst beim erfolgreichen Partiestart verändern.

Speicher-/Validierungsregeln: [PRODUCT_SPEC.md](PRODUCT_SPEC.md) und
[DATA_MODEL.md](DATA_MODEL.md).

## 10. Erkennungsstatus

Wenn ein assistierter Erkennungspfad die gemeinsamen Zustände **High** und
**Medium** verwendet, nutzt er `RecognitionHigh` bzw. `RecognitionMedium`.
Unsicher/Fehler verwendet vorhandene Danger-Semantik.

Sicherheits-/Confidence-Zustand wird zusätzlich durch Text/Icon vermittelt, niemals
nur durch Farbe. Die fachliche Bedeutung definiert das jeweilige Feature/Spielmodul.

## 11. Accessibility, Layout und Sprache

- Zustände nie nur durch Farbe vermitteln.
- `TextSecondary` ist für `Surface`-Flächen gedacht; kleine Texte direkt auf
  `AppBackground` verwenden `TextPrimary`, weil `TextSecondary` in den hellen
  Paletten dort den 4,5:1-Kontrast nicht erreicht.
- Zielbaseline: 6,1 Zoll, Hochformat, **1170 × 2532 px** Referenzauflösung;
  konkrete Screenmaße stehen im Wireframe.
- Bevorzugte Abstände: `4/8/12/16/20/24/32 dp`.
- Moderate Rundungen, keine starken Standardschatten.
- Große Schrift/Tastatur dürfen Kernaktionen nicht verdecken; betroffene Inhalte
  sind scrollbar.
- Android/iOS teilen Informationsarchitektur, respektieren native Bedienerwartungen.
- Alle sichtbaren App-Texte laufen über Lokalisierung.
- Deutsch verwendet sichtbar konsequent **Spieler**; technische Typen bleiben
  `Player`.
- Für sichtbare Aktionen einheitliches Vokabular: **anlegen** für neue eigenständige Entitäten (Spieler, Gruppe, Spezialkarte), **hinzufügen** für die Zuordnung zu einer Liste/einem Entwurf, **auswählen** für die Wahl eines bestehenden Eintrags, **bearbeiten** für Änderungen an Bestehendem, **speichern** für deren Übernahme. **Fertig** beendet einen vorgesehenen Ablauf. Kürzere Beschriftungen wie „Neuer Spieler“ sind im engen Aktionskontext zulässig; der zugehörige Seitentitel lautet „Spieler anlegen“. Fachaktionen wie „Partie starten“, „Wertung abschließen“, „Gruppe übernehmen“ bleiben präzise und werden nicht mechanisch umbenannt. Dieselbe Aktion erhält auf unterschiedlichen Screens dieselbe Bezeichnung.

## 12. Gemeinsame Styles

Vorhandene semantische Styles wiederverwenden, insbesondere:

```text
PrimaryCompactButton SecondaryActionButton TextActionButton DangerButton
HeaderDivider InlineFormEntry IconButton CardBorder SelectionDialog FilterChip
GroupPlayerCard GroupPlayerText GroupPlayerAction GroupPlayerRemoveAction
GroupPlayerPalette
```

Neue globale Styles nur bei realem mehrfachen Bedarf.
