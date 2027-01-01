# Boardgame Tracker – Screens und Navigation

## 1. Dokumentgrenze

Diese Datei ist die kanonische Quelle für **spielübergreifende Screenstruktur und Navigation**.

Hier stehen nur:
- vorhandene Screens/Bereiche und ihre Reihenfolge;
- sichtbare Controls/Inhalte;
- konkrete verbindliche Layoutmaße;
- Navigation zu Screens, Dialogen und Systemflows;
- sichtbare Screenzustände sowie Back-/Modal-Navigation.

Nicht hierher gehören Fach-/Speicherregeln (`PRODUCT_SPEC.md`), allgemeine Darstellung/Accessibility (`UI_DESIGN_GUIDE.md`), Persistenz (`DATA_MODEL.md`), Importlogik (`IMPORT_EXPORT.md`) oder technische Schulden (`TODO.md`).

Spielspezifische Screens: `docs/Games/<GameName>/UI_WIREFRAME.md`.

### Wireframes und visuelle Referenzen

Immer das einfachste ausreichende Darstellungsformat verwenden: eindeutiger
Text, bei Bedarf ASCII-Wireframes direkt in dieser Datei bzw. ihrer
Spielergänzung. SVG-Mockups nur, wenn ASCII relevante visuelle Eigenschaften
nicht ausreichend vermitteln kann. PNG oder interaktive HTML-Prototypen nur
in begründeten Sonderfällen. Keine parallelen Darstellungen desselben Layouts
ohne zusätzlichen Informationsgewinn.

Freigegebene, notwendige Mockup-Dateien werden relativ zur zugehörigen
Wireframe-Datei unter `mockups/` abgelegt und aus dieser eingebunden oder
verlinkt; den Ordner nur bei tatsächlichem Bedarf anlegen. Entwürfe und
Arbeitsmaterial folgen den Archivregeln in [SETUP.md](../SETUP.md).

Die textlichen Anforderungen sind kanonisch. Wireframes und Mockups
visualisieren Struktur, Hierarchie, Controls und relevante Zustände, führen
aber keine eigenen Anforderungen ein. ASCII-Raster und Beispielwerte sind
keine pixelgenauen Layoutmaße oder Design-Tokens. Bei relevanten UI-Änderungen
die betroffenen Referenzen konsistent mitpflegen. Es ist nicht erforderlich,
für jede vorhandene Oberfläche oder Zustandskombination ein Mockup zu erstellen.

## 2. Hauptnavigation und gemeinsamer Spielkontext

**Direkte Zielanzeige:** Jeder Seitenwechsel zeigt unmittelbar die beabsichtigte Zielseite, ohne sichtbare Zwischenstationen. Zusammengehörige Weiterleitungen werden als ein Shell-Ziel geöffnet; technische Stackseiten dürfen nicht zwischenrendern. Auch ein erneuter Haupttab-Tap verwirft den Unterstack und den bisherigen Session-Rückkontext; für einen Wechsel zwischen Hauptbereichen bei offener Vorbereitung gilt die unten beschriebene Ausnahme. Die logische Kette Spieleübersicht → Gruppenübersicht → Session sowie tatsächliche Aufrufer (insbesondere Historie) bleiben als Rückziele erhalten.

Permanente Tabs: **Spielen · Historie · Mitspieler · Einstellungen**.

Ein expliziter Tab-Tap öffnet den Root des gewählten Hauptbereichs; tiefere Seiten werden verworfen. Ausnahme: Beim Wechsel aus einer offenen Partievorbereitung zu einem anderen Haupttab bleibt die Vorbereitung im Spielen-Bereich erhalten. Bei Rückkehr zu Spielen wird sie direkt wieder angezeigt, einschließlich ihres laufenden oder pausierten Zeitentwurfs. Ein erneuter Tap auf den bereits aktiven Spielen-Tab oder bewusstes Zurück beendet dagegen die Vorbereitung. Die übrigen Root- und Rückkontextregeln bleiben bestehen.

**Spielen** öffnet ohne die vorgenannte Vorbereitungsausnahme:
- bei offenen Sessions/Wertungen für ausschließlich ein Spiel direkt dessen `GroupListPage` – auch bei mehreren offenen Gruppen desselben Spiels;
- sonst die `GamesPage`.

`GroupListPage` hat immer `GamesPage` als direktes Rückziel, auch nach einem Shortcut.

Der App-Start darf eine zuletzt explizit geöffnete offene Session/Wertung wiederherstellen; ein späterer expliziter Tab-Tap folgt der Root-Regel mit der genannten Ausnahme für eine im Speicher erhaltene Vorbereitung.

Öffnet eine bestehende GameSession aus Gruppenübersicht oder Historie, bleibt der aufrufende Screen als Rückziel erhalten. Interne Wechsel zwischen laufender Partie, Wertung, Ergebnis und Korrektur verändern dieses Rückziel nicht. Header-/System-Zurück und erfolgreiches Verwerfen führen dorthin; ein Haupttab-Tap hat Vorrang.

### Gemeinsame Seitenheader

Es gibt zwei Varianten **einer gemeinsamen Header-Komponente**:

```text
Hauptbereich: [Titel]                              [Icons]
              HeaderDivider

Unterseite:   [Zurück] [Titel]                      [Icons]
                         [Spielbadge] [erste Unterüberschrift]
                         [zweite Unterüberschrift]
              HeaderDivider
```

Die vier Hauptbereiche **Spielen, Historie, Mitspieler, Einstellungen** nutzen den Hauptbereichsheader ohne Zurück. Segmentbuttons, Filter und sonstige Bedienelemente stehen erst **unter** dessen Divider.

Alle anderen regulären Screens nutzen den Unterseitenheader mit fest reserviertem, gegebenenfalls ausgeblendetem Zurück-Pfeil. Bei einem konkreten Spielkontext ist die Spielkontext-Capsule verpflichtend, insbesondere auf spielbezogenen Einstellungen, Spezialkarten- und Wertungsseiten. Allgemeine Spieler-, Gruppen-, Einstellungs- und Lizenz-Unterseiten haben keinen Spielbadge.

Titel, Zurück und rechts verankerte Aktionsicons stehen in jeder jeweiligen Variante stets an denselben festen Positionen. Rechts wächst die Iconfolge von rechts nach links; nur die Höhe des Dividers richtet sich nach den vorhandenen optionalen Unterüberschriften. Die geometrischen Regeln stehen ausschließlich im `UI_DESIGN_GUIDE.md`.

Reine Auswahlseiten verwenden den gemeinsamen Zurück-/Exit-IconButton ohne unteren Schließen-Textbutton; Auswahl- und Dialogverhalten folgt dem `UI_DESIGN_GUIDE.md`.

### Gemeinsame Partievorbereitung

Header **Partie vorbereiten**, Spiel-Capsule und Gruppenname. Sobald die
vorbereitende Zeitmessung gestartet ist, zeigt derselbe Header wie bei laufenden
Partien die Netto-Zeit als **Dauer: H:mm h** in einer weiteren Unterüberschrift
und rechts Pause/Fortsetzen.
Ohne Zeitmessung oder nach Reset entfallen beide Elemente. Das Würfelicon steht
nicht mehr im Header.

Im scrollbaren Inhalt:

1. Schlichte [Informationsfläche](UI_DESIGN_GUIDE.md#5-aktionen-und-icons)
   der letzten Partie mit „Letzte Partie:“ und fett dargestelltem
   lokalem Datum mit Uhrzeit gemäß Designsystem; ohne Historie „Letzte Partie:
   **Noch keine**“. Darunter, falls vorhanden, Ergebnisreihenfolge mit Platz,
   Name und tatsächlich erfassten Punkten in Klammern (z. B.
   `1. Anna (42) · 2. Ben (28)`). Bei anderen Ergebnisarten entsprechend der
   Produktregel Sieger, kooperativer Ausgang und/oder Punkte wie in der [Historie](#4-historie). Umbruch ist
   möglich. Bei vorhandener Partie bildet die gesamte Vorschau einschließlich
   Datum, Uhrzeit und sämtlicher Ergebniszeilen eine gemeinsame Touchfläche mit
   dezentem Chevron; sie öffnet direkt deren historische Ergebnisansicht im
   Historie-Bereich. Der Tap auf **Spielen** stellt die aktuelle Vorbereitung
   gemäß Tabwechsel-Ausnahme wieder her. Ohne Historie kein Chevron und keine
   Aktion.
2. Gemeinsame Aktionszeile: optionale spielspezifische Auslosung links,
   **Spieler rotieren** und rechts ein kompakter Würfel-IconButton für die
   zufällige Startspielerwahl. Reihenfolgeaktionen nur bei erfasster
   Startreihenfolge; fehlende Aktionen reservieren keinen Platz. Bei wenig
   Platz dürfen die Aktionen sinnvoll umbrechen, Touchflächen bleiben erhalten.
   Die Würfelaktion verwendet die bestehende kurze Dreh-/Skalierungsrückmeldung
   auch bei manuellen Spielen; erneute Auslösung während der Animation
   verhindern. Rotation, Auslosung und Farbwahl aktualisieren den bestehenden
   Entwurf ohne erneutes Laden der Vorbereitung.
3. Spielabhängige Vorbereitungsdaten und Spielerkacheln in aktueller Reihenfolge.
   Gemeinsamer Spielerkopf: gegebenenfalls 32-dp-Positionskreis, Name fett,
   Farbname in Klammern kleiner und nicht fett direkt hinter dem Namen;
   gemeinsame Icons rechts in der Reihenfolge Hoch, Runter, Palette. Nur
   fachlich verfügbare Aktionen anzeigen; Grenzaktionen deaktivieren.
   Spielspezifische Informationen unterhalb des Kopfes.
4. Fixierter unterer Aktionsbereich: links kompakter Zeitmessungs-IconButton
   (Stundenglas mit Play, nach Zeitstart Stundenglas mit Reset); rechts
   **Partie starten** (Primary, übrige Breite). Icon und Accessibility-Name
   unterscheiden Zeitmessung starten bzw. Zeitmessung zurücksetzen.
   Pause/Fortsetzen ausschließlich im Header. Der Zeitbutton ist auch bei
   unvollständigem Spielentwurf verfügbar. Startvalidierung des Spielmoduls gilt
   unverändert. Busy-/Navigationsschutz bleibt erhalten.

```text
[Zurück] Partie vorbereiten              [Pause/Play]*
[Spiel-Capsule] Gruppenname
Dauer: 0:12 h*
------------------------------------------------
Letzte Partie: 28.12.2026 18:30                >
1. Anna (42) · 2. Ben (28)
[ Auslosung* ] [ Spieler rotieren* ] [Würfel*]
[1] Anna (Blau)                     [↑][↓][Palette]
    spielabhängige Zusatzinformationen*
...
[Zeit-/Reset-Icon] [       Partie starten       ]
```

Stern markiert optionale Inhalte; Darstellung und Abstände folgen dem bestehenden
Designsystem. Farbwahl inline unterhalb des Spielerkopfes gemäß
`UI_DESIGN_GUIDE.md`.

### Gemeinsame laufende Partie

Laufende Spielseiten zeigen die Netto-Spielzeit als **Dauer: H:mm h** im gemeinsamen
Spielkontext-Header. Rechts im Header befindet sich die gemeinsame
**Partie pausieren**-Aktion. Bei aktiver Pause erscheint dort
**Partie fortsetzen**. Spieler verwenden denselben Kopfbereich wie in der
Vorbereitung. Reihenfolge- und Farbaktionen entfallen samt Platzbedarf.
Spielspezifische Zusatzinhalte bleiben erhalten. Gemeinsame Inhaltsränder 18 dp; Abstand zwischen Header und
Live-Spielanzeige 8 dp; Fehlermeldung oberhalb des scrollbaren Spielbereichs
(nur bei vorhandenem Fehler). Die fixierten Abschlussaktionen stehen
nebeneinander: **Verwerfen** als kompakte destruktive Nebenaktion links,
**Partie beenden** rechts als Primary mit der übrigen Breite. Verwerfen verlangt
eine Sicherheitsabfrage. Keine künstlich gleich breiten Buttons.
Pause/Fortsetzen und Timing-Synchronisation verändern nur betroffene
Anzeigeelemente, ohne bildschirmfüllenden Busy-Overlay oder sichtbaren
Neuaufbau der Spielerlisten; konkurrierende Aktionen bleiben geschützt.

Bei global und spielbezogen freigegebener Live-Spielanzeige steht auf jeder
laufenden Spielseite zusätzlich ein gemeinsames, kompaktes Bedienelement
**Live-Spielanzeige** (Ein/Aus) zur Verfügung. Es liegt bei den allgemeinen
Partiefunktionen, nicht in der spielspezifischen Spielfläche. Die konkrete
Control-Anordnung folgt dem gemeinsamen Header-/Funktionsbereich und dem
verfügbaren Platz.

### Gemeinsame Wertungserfassung

Jede Wertungsseite zeigt im Spielkontext-Header unter Capsule und Gruppe
die beim Spielende fixierte Netto-Spielzeit als **Dauer: H:mm h**.
Das gilt auch für Folgeschritte, Wiederaufnahme und historische Korrektur.
Ohne bekannte Dauer entfällt die Zeile. Die Erfassungszeit zählt nicht mit.

### Gemeinsame Ergebnisansicht

Header **Ergebnis** mit Spiel-Capsule, Gruppe und `Datum mit Uhrzeit · Dauer` (kompaktes Zeitformat gemäß Designsystem); historische
Bearbeitung über Edit-Icon gemäß dem folgenden gemeinsamen Ablauf. Direkt unter dem Divider
steht bei vollständig historisch erfasster Order die Metazeile
`Start: Anna → Ben → Chris`, sortiert ausschließlich nach
`GameSessionPlayer.Order`. Ansonsten entfällt sie. Namen und Pfeile sind
separate vertikal zentrierte Elemente mit gleichmäßig 5 dp Abstand; zentrierte
SVG-Pfeile 14 × 12 dp in `TextPrimary`, `Start:` als Text. Bei schmalem
Platz bricht die Folge um; ein Pfeil bleibt mit dem nachfolgenden Namen
zusammen. Vollständige Textalternative für Accessibility.

Ergebniskarten orientieren sich an der Arche-Nova-Struktur: bei vollständigen
Platzierungen feste linke Platzierungsspalte (44 dp, 22 dp Bold), Name
(16 dp Bold) mit optionalem kleinerem Farbname in Klammern und Punkte
(16 dp Bold) rechts; Zusatzinformationen unterhalb des Namens. Abstand der
Karten 8 dp, gemeinsame Kartenstyles; andere tatsächlich erfasste Ergebnisarten
(z. B. reine Siegerkennzeichnung oder kooperativer Ausgang) bleiben möglich.
Die Ergebnisreihenfolge folgt der gespeicherten Platzierung, nicht der
Startreihenfolge. Zeitinformationen stehen nach den Spielerresultaten im
scrollbaren Bereich. Manuelle Spiele zeigen dort bekannte positive Verwaltungszeit
als einzelne Zeile. Arche Nova und Terraforming Mars verwenden dort die
[`SessionTimeBreakdownView`](UI_DESIGN_GUIDE.md#gemeinsame-zeitübersicht) mit
der ausgeschriebenen Netto-Gesamtdauer als Überschrift. Die Netto-Gesamtdauer
steht unabhängig davon kompakt im Header.

Beispiel-Wireframes: [Arche Nova](Games/ArkNova/UI_WIREFRAME.md#8-ergebnis-und-historische-wertung)
und [Terraforming Mars](Games/TerraformingMars/UI_WIREFRAME.md#5-wertung-und-ergebnis).
Abschluss-/Korrekturablauf und Rückziele bleiben unverändert.

### Historische Bearbeitung und Löschung

Historisch geöffnete Ergebnisse sind zunächst schreibgeschützt. Das Header-
Edit-Icon (**Ergebnis bearbeiten**) öffnet die historische Wertung des
zuständigen Spielmoduls mit **Korrektur speichern** und **Partie löschen**
(Danger-Aktion). Löschen abgeschlossener Partien ist ausschließlich in diesem
Bearbeitungsmodus erreichbar, nicht über Swipe oder andere direkte Listenaktionen.
Die Sicherheitsabfrage identifiziert die Partie durch Spiel, Datum und Gruppe.
Abbrechen erhält die Partie und den Bearbeitungszustand; erfolgreiches Löschen
führt zum ursprünglichen Aufrufer zurück und aktualisiert dessen Inhalt.
Scheitert diese Rückkehr nach persistenter Löschung, bleiben Bearbeitung,
Speichern und Löschen gesperrt. Header- und System-Zurück wiederholen nur die Rückkehr.
Bei bestehender Partie verwirft Zurück ungespeicherte Korrekturen und zeigt wieder das Ergebnis.
**Korrektur speichern** führt nach gegebenenfalls nötigen Wertungsschritten zum
aktualisierten Ergebnis derselben Partie; dessen ursprüngliches Rückziel bleibt
erhalten.

## 3. Spielen: Spiele und Gruppen

### Spieleübersicht

Header **Spiele**; darunter die scrollende Liste sichtbarer Spiele mit **vollständigem Namen**. Fest unten **Spiel anlegen** als Primary-Aktion zur Neuanlage eines manuellen Spiels. Keine Bearbeiten-Stifte an Spieleinträgen.

Spiele mit offenen Partien/Wertungen stehen zuerst und tragen direkt am Namen das gemeinsame Aktiv-Symbol. Danach folgen Spiele nach zuletzt gestartetem Spielbeginn, ungenutzte zuletzt. Das Statussymbol hat keine eigene Touchfläche. Die gesamte Spieleintrag-Fläche mit rechtem Chevron öffnet die Gruppenübersicht.

### Gruppenübersicht eines Spiels

Header: Zurück · **Gruppen** · Bearbeiten-Icon; darunter die Spielkontext-Capsule, dann `HeaderDivider`. Das Icon öffnet die globalen Einstellungen des aktuellen Spiels über dieselbe Seite und Navigation wie **Spiele verwalten**. Zurück bzw. Abschluss des Einstellungsablaufs führt zur Gruppenübersicht zurück; relevante geänderte Einstellungen werden dort berücksichtigt. Kein gruppenspezifischer Einstellungseditor.

Der Eintrag zeigt Gruppenname, Mitglieder und die letzte Nutzung im aktuellen
Spiel, sofern vorhanden. Bei offener Partie oder Wertung steht das Aktiv-Symbol
am Gruppennamen. Bei einer pausierten Partie erscheint dort das Pause-Symbol.
Die gesamte Gruppenfläche mit rechtem Chevron öffnet die offene Partie, die
Wertung oder die Vorbereitung. **Kein Bearbeiten-Stift** in der Spielliste.

Die Gruppenliste zeigt ausschließlich aktive Gruppen mit aktueller Zuordnung zum Spiel. Offene Partie/Wertung steht oben, anschließend nach zuletzt gestarteter Partie der Spiel-Gruppe-Kombination; ungenutzte Gruppen zuletzt.

Fest unten:

```text
[ Neue Gruppe ]      [ Vorhandene auswählen ]
   Secondary                  Primary
```

`Vorhandene auswählen` ist deaktiviert, wenn keine aktive, noch nicht zugeordnete Gruppe innerhalb des Spielerlimits verfügbar ist.

Bei global null Spielern sind beide Aktionen deaktiviert und ein kurzer sichtbarer Hilfetext verweist auf die Spieleranlage. Bei mindestens einem Spieler, aber global null Gruppen, ist **Neue Gruppe** verfügbar und die zweite Aktion deaktiviert; ein kurzer sichtbarer Hilfetext erklärt den ersten Schritt. Existieren Gruppen, aber keine für das Spiel, erscheint nur **Keine Gruppen für dieses Spiel** ohne Onboarding-Text.

**Vorhandene auswählen** öffnet einen `SelectionDialog` mit allen aktiven, dem Spiel noch nicht zugeordneten Gruppen innerhalb des Spielerlimits. Tap auf einen Eintrag stellt die Zuordnung her, schließt den Dialog und öffnet ohne weitere Bestätigung die laufende Partie, die offene Wertung oder andernfalls die Vorbereitung. Zurück aus der Vorbereitung führt zur Gruppenübersicht; die gespeicherte Zuordnung bleibt erhalten.

## 4. Historie

Oben: Filterchips **Spiel** und **Gruppe**. Sie dürfen bei Platzmangel umbrechen;
eine gesetzte Auswahl ist zusätzlich durch die gemeinsame sichtbare Markierung
gekennzeichnet. Darunter nach lokalem Kalendermonat gruppierte Partien;
Monatsüberschriften sind einfache, nicht-sticky Texte.

Die Partiekarte hat drei, mit Zusatzangaben höchstens vier logische Zeilen.
Inhalte linksbündig direkt mit ` · ` verbinden, ohne flexible Zwischenräume.
Bei vielen Teilnehmern, langen Namen, schmaler Anzeige oder großer Schrift
dürfen Inhalte umbrechen. Ergebnisse weder abschneiden noch horizontal scrollen.

1. Spielkontext-Capsule mit zugänglichem vollständigem Spielnamen · lokales Datum mit Uhrzeit.
2. Gruppe · kompakte Dauer, sofern bekannt.
3. Kompaktes Ergebnis nach [Produktregel](PRODUCT_SPEC.md#10-historie-und-korrektur).
4. Optionale, optisch zurückhaltende Modulinfos im gemeinsamen Layout.
   Fehlende Werte samt Trenner auslassen, leere Zeile ohne Platzbedarf.
   Icons nur für zusätzliche Bedeutung. Keine eigenen Modulaktionen.

| Ergebnis | Beispiel für Zeile 3 |
|---|---|
| Vollständige Plätze, Punkte optional | 1. Anna (66) · 1. Ben (66) · 3. Hans (−3) |
| Nur Sieger | Sieger: Anna · Ben |
| Sieger mit Einzelpunkten | Sieger: Anna (12) · Ben (8) · Hans (0) |
| Kooperativ, gemeinsame Punkte optional | Gewonnen (127) oder Verloren |
| Kooperativ mit Einzelpunkten | Gewonnen · Anna (42) · Ben (38) |
| Nur Punkte | Anna (42) · Ben (0) |
| Ohne Wertung | Anna · Ben · Hans |

Bei Siegerwertung mit Einzelpunkten zuerst alle Sieger eindeutig als solche
kennzeichnen (bei mehreren jeweils „Sieger:“), dann die übrigen Teilnehmer.
Gleichstände und die gespeicherte Ergebnisart auch bei ausschließlich ersten
Plätzen erhalten.

Die gesamte Partiekarte mit rechtem Chevron öffnet die Ergebnisansicht des zuständigen Spielmoduls. Bearbeitung und Löschung folgen ausschließlich dem gemeinsamen historischen Bearbeitungsablauf in Abschnitt 2. Verborgene Spiele fehlen in der Liste und den Spiel-Filteroptionen. Die Liste besitzt
einen eigenen Leer-/Fehlerzustand; Busy blockiert den betroffenen Screen gemäß
`UI_DESIGN_GUIDE.md`.

Unter der scrollenden Liste liegt fest: **Importieren** (Secondary) und **N Partien exportieren** (Primary); Export ist bei `N = 0` deaktiviert.

Export berücksichtigt weiterhin alle gespeicherten Partien im gewählten Filterumfang, auch die regulär ausgeblendeten Spiele bei „Alle Spiele“. Wenn der Export mehr Partien als die sichtbare Liste umfasst, erklärt ein kurzer Hinweis diesen Umfang.

Export öffnet den App-Dialog **Exportieren** mit **Speichern · Teilen · Abbrechen**. Speichern öffnet den System-Dokumentflow, Teilen den Share-Sheet.

Import öffnet die System-Dateiauswahl. Falls nötig folgen App-Auswahlen für
Zuordnungen, insbesondere **Spieler zuordnen und Gruppen zusammenführen** oder
**Gruppen trennen**. Danach erscheint die Importvorschau mit Zusammenfassung,
neuen Gruppennamen sowie **Jetzt importieren · Abbrechen**.

Import/Export besitzt keinen zweiten Einstieg unter Einstellungen. Fachliche
Importregeln stehen ausschließlich in `IMPORT_EXPORT.md`.

## 5. Mitspieler: Spieler und Gruppen

Root **Mitspieler** mit zwei Segmenten:

```text
[ Spieler | Gruppen ]
```

### Spielerübersicht

Initial Segment **Spieler**. Bei global null Spielern ist **Gruppen** deaktiviert; ein kurzer Hilfetext fordert zum Anlegen des ersten Spielers auf. Die Historie bleibt über die Hauptnavigation erreichbar.

Filter **Gäste anzeigen** und **Archivierte anzeigen**, initial aus. Spielerkarte: Name, Erstelldatum, optionale Gast-/Archiv-Chips sowie Bearbeiten-Stift. **Keine** Zuletzt-gespielt- oder andere Spielen-Aktion. Nur der Stift öffnet den Editor.

Unten **Spieler anlegen** (neue eigenständige Entität, keine Zuordnung zu einer Gruppe).

**Spieler anlegen:** Header Zurück · **Spieler anlegen**; Name und Gast-Switch. Unten links **Weiteren hinzufügen** (Secondary), rechts **Fertig** (Primary). Kein automatischer Wechsel zu Spielen. Verhalten beim Speichern und Abbrechen siehe `PRODUCT_SPEC.md`.

**Spieler bearbeiten:** Header **Spieler bearbeiten**; Name, Archiv-Switch und **Speichern**, kein Gast-Control.

Nach erfolgreichem Speichern im Spielereditor, in der Gruppenanlage oder in der Gruppenbearbeitung bleiben die Eingaben gesperrt. Ein sichtbarer Hinweis bestätigt die Speicherung; die bisherige Speicheraktion heißt dann **Fertig**. Schlägt die anschließende Navigation fehl, führen Fertig und Zurück nur den Abschluss erneut aus. **Weiteren hinzufügen** öffnet nach erfolgreicher Spieleranlage weiterhin einen neuen leeren Entwurf.

### Gruppenübersicht (Verwaltung)

Die Spielauswahl in Gruppenanlage und Gruppenbearbeitung bietet nur zur Mitgliederzahl passende Spiele an. Bereits gewählte, durch weitere Mitglieder unpassende Spiele bleiben im Entwurf sichtbar; eine lokalisierte Fehlermeldung verhindert das Speichern.

Segment **Gruppen**. Filter **Archivierte anzeigen**; Karten mit Gruppenname, Mitgliedern und Bearbeiten-Stift. Kein Spielstart und kein **Zuletzt gespielt**. Unten **Gruppe anlegen**.

### Gruppe anlegen

Header: Zurück · **Gruppe anlegen** · Info; rechts **Speichern**.

Inhaltsreihenfolge:

1. **Gruppenname** als normale Abschnittsüberschrift, darunter ein eigenes Eingabefeld;
2. **Gruppenmitglieder** mit Positionsnummer, Name, Hoch/Runter (Randaktionen deaktiviert) und kleinem Entfernen-X; darunter nebeneinander **Vorhandenen Spieler hinzufügen** und **Neuer Spieler**, gleichwertig Secondary;
3. **Spiele** mit vollständigen lokalisierten Namen der ausgewählten Spiele und Entfernen-X; darunter **Spiel hinzufügen**. Die Auswahl zeigt nur noch nicht enthaltene Spiele und übernimmt einen Tap direkt in den Entwurf.

Vorhandene Spieler werden per `SelectionDialog` gewählt, bereits enthaltene Spieler fehlen in der Auswahl. **Neuer Spieler** öffnet ein Overlay mit gemeinsamem Zurück-Pfeil, Titel **Spieler anlegen**, Name, Gast-Switch und **Hinzufügen**. Hinzufügen übernimmt nur in den Gruppenentwurf; Zurück verwirft nur den Overlay-Entwurf. Das Gruppenformular bleibt erhalten. Spieler und Gruppe werden erst beim Gruppenspeichern gemeinsam angelegt.

Im allgemeinen Gruppenformular gibt es keine Spiel-Farbpalette.

Aus **Spielen** bleibt das aufrufende Spiel sichtbar ausgewählt. Die Entfernen-Aktion ist gesperrt und ein Hinweis erklärt die Bindung an das aufrufende Spiel. Weitere Spiele lassen sich hinzufügen und entfernen. Bei unpassender Spielerzahl bleibt die Auswahl sichtbar und die Mitgliederliste korrigierbar. Aus **Mitspieler** ist kein Spiel vorausgewählt und eine leere Auswahl ist erlaubt.

### Dublette beim Anlegen

Eigene abbrechbare Auswahlseite mit dem gemeinsamen Zurück-Pfeil oben links und
der Überschrift **Gruppe bereits vorhanden**. Sie erscheint bei einem oder
mehreren Treffern mit exakt identischer Menge an Spieler-IDs.

Alle Treffer werden als scrollende, gleichwertige Einträge angezeigt, mit
**Gruppenname**, **Mitgliedern in gespeicherter Ausgangsreihenfolge** und bei
Bedarf dem sichtbaren Status **Archiviert**. Jeder Eintrag besitzt genau einen
direkten Aktionsbutton:

- aktive Gruppe: **Gruppe übernehmen**;
- archivierte Gruppe: **Gruppe reaktivieren**.

Die Einträge folgen der vom Application-Read-Model gelieferten stabilen
Reihenfolge (Name, danach ID). Es gibt **keine Radio-Buttons**, keine
vorgeschaltete Auswahl und keine zusätzliche Bestätigung nach dem Tap.
Die Übernahme-/Reaktivierungsaktionen sind innerhalb der Trefferliste
visuell gleichwertig; sie dürfen nicht alle als dominierende globale
Primary-Aktion erscheinen.

Unter der scrollenden Trefferliste steht optisch getrennt und stets erreichbar
**Neue Gruppe anlegen** als Secondary-Aktion. Sie erlaubt ausdrücklich eine
weitere Gruppe mit denselben Mitgliedern. Der gemeinsame Zurück-Pfeil bricht
die Dubletten-Auswahl ohne Speichern ab und führt zum Gruppenentwurf zurück.

Das Muster gilt auch bei genau einem Treffer. Übernehmen/Reaktivieren übernimmt
ausschließlich die ausdrücklich angetippte Gruppenidentität und setzt den
Ablauf unmittelbar fort. Wie bei der Neuanlage und der zusätzlichen Gruppe führt **Spielen** direkt zur laufenden Partie oder offenen Wertung dieser Spiel-Gruppe-Kombination, sonst zur Vorbereitung. Zurück führt zur Gruppenübersicht. Aus **Mitspieler** geht es zur Gruppenverwaltung. Regeln zur Beibehaltung von Name, Reihenfolge,
Mitgliedschaft und Spieldefaults sowie zur Vereinigung der Spielzuordnungen
stehen in `PRODUCT_SPEC.md`.

### Gruppe bearbeiten

Abschnitte **Gruppenname → Gruppenmitglieder → Spiele**. Mitgliedermenge fest: Positionsnummer und Hoch/Runter, keine Hinzufügen-/Entfernen-Aktionen für Mitglieder. Spiele als ausgewählte Einträge mit Entfernen und darunter **Spiel hinzufügen**. Gesperrte Zuordnungen zeigen den Grund direkt am deaktivierten Entfernen. Die allgemeine Archivierungserklärung steht in der Gruppen-Info; konkrete Archivierungssperren bleiben am Switch sichtbar.

Archiv-Switch und **Speichern** bleiben erhalten; keine spielabhängige Farbauswahl.

Ist irgendeine Session dieser Gruppe Running/Scoring, ist **Archivieren** nicht möglich; der Switch wird entsprechend deaktiviert und erläutert. Die erneute Prüfung beim Speichern liegt im Produkt-/Datenmodell. Eine zugeordnete Spielverknüpfung mit offener Session/Wertung darf ebenfalls nicht entfernt werden und wird verständlich blockiert.

## 6. Einstellungen

Die Root-Seite bleibt flach und scrollt. Reihenfolge der deutlich hervorgehobenen Gruppen:

1. **Allgemein**: **Sprache** (nur Deutsch) und **Darstellung** (bestehende Themes). Beide öffnen denselben App-Auswahldialog über gemeinsame kompakte Lookup-Buttons mit Chevron nach unten. Danach steht der Switch **Live-Spielanzeige**.
2. **Spiele**: genau ein navigierbarer Eintrag **Spiele verwalten** mit Chevron.
3. **Über & Rechtliches**: nicht antippbare Runtime-Anzeige **Version &lt;DisplayVersion&gt; (Build &lt;BuildNumber&gt;)**, danach der Eintrag **Open-Source-Lizenzen** mit Chevron direkt zur bestehenden Lizenzübersicht.

**Spiele verwalten** ist eine eigene scrollbare Liste aller integrierten und manuellen Spiele einschließlich verborgener Spiele. Jede Zeile zeigt Name, bei manuellen Spielen **Manuelles Spiel**, bei verborgenen Spielen **Deaktiviert** und den Chevron. Die Zeile öffnet die jeweiligen Spieleinstellungen, dort steht **Spiel anzeigen** an erster Stelle. Bei offener Partie/Wertung ist Abschalten gesperrt und der Grund sichtbar. Name/Tag, manuelle Wertungsoptionen und Löschaktion sind nur in den ManualGames-Einstellungen bearbeitbar. Reaktivierung erfolgt über denselben administrativen Weg.

Direkt nach **Spiel anzeigen** steht in allen Spieleinstellungen der Switch
**Live-Spielanzeige**. Bei globaler Deaktivierung ist er gesperrt mit
verständlicher Erläuterung; seine individuelle Einstellung bleibt erhalten.
Er ist unabhängig von der Sperre des Switches **Spiel anzeigen** bei
offenen Partien.

### Material- und Katalogverwaltung

Unter dem Unterseitenheader mit Spielkontext-Capsule steht **Archivierte anzeigen**.
Nur die Kartenliste im verbleibenden Bereich scrollt. Jede Karte zeigt den Namen,
gegebenenfalls **Archiviert** und rechts die für diesen Eintrag zulässigen Aktionen.
Die Anlegen-Aktion bleibt unter der Liste sichtbar. Listenfehler stehen direkt
darüber, Eingabefehler im Editor. Das gemeinsame Layout verwendet `ActionPageBody`
mit Zeilen `Auto,*,Auto` und `CardBorder` mit 12 dp Innen- und 8 dp Kartenabstand.

## 7. Open-Source-Lizenzen

Übersicht: Header mit Zurück/Divider, direkt darunter der erforderliche IJG-Hinweis, dann eine Liste aus **Komponentenname + Version** und **Lizenzbezeichnung**. Die gesamte Zeile mit rechtem Chevron öffnet die Detailseite.

Detail: Zurück/Divider, Version, Lizenzname, optional SPDX, Attribution/Copyright und scrollbarer lokaler Lizenz-/NOTICE-Text. Kein Browser/WebView und keine Zustimmung/Checkbox. Fehlendes lokales Asset zeigt Fehler + **Wiederholen**.

## 8. Live-Spielanzeige

### Standarddarstellung (Sperrbildschirm bzw. erweiterte Benachrichtigung)

```text
+------------------------------------------------+
| [BGT] [Spiel-Capsule]                     1:37 |
|       Gruppenname                              |
| [                    Pause                   ] |
+------------------------------------------------+
```

Der Kopfbereich zeigt das BGT-Logo, die Spielkontext-Capsule mit `Game.BadgeText` statt des ausgeschriebenen Spielnamens, Gruppenname und Netto-Spielzeit. Der vollständige Spielname bleibt für Accessibility verfügbar. Die bestehende Logo-, Hintergrund- und Funktionsleistengestaltung bleibt erhalten.
Der Kopfbereich öffnet die zugehörige laufende Partie. Bei aktiver Zeitpause
steht die Dauer fest und **Fortsetzen** ersetzt **Pause**.
Ohne Zusatzinformationen werden Capsule und Gruppenname vertikal zum Logo
zentriert, sofern die native Darstellung dies erlaubt. Nicht benötigte
Informationszeilen beanspruchen keinen Platz.

### Erweiterte Standarddarstellung

Der gemeinsame Renderer unterstützt einen kurzen Hauptstatus mit Modulfarbe,
einen Detailtext und eine zweite Aktion neben Pause/Fortsetzen. Weitere
Bausteine der folgenden Maximalvariante sind Gestaltungsmöglichkeiten für
künftigen Bedarf. Der aktuelle [Erweiterungsvertrag](ARCHITECTURE.md#live-spielanzeige)
setzt sie nicht voraus.

```text
+------------------------------------------------+
| [BGT] [Spiel-Capsule]          4/8        1:37 |
|       Gruppenname             Runde            |
|                                                |
| Aktionsphase                  [Naechste Phase] |
| Gemeinsames Ziel                           3/5 |
| [##################------------]               |
|                                                |
| Am Zug                  +--------------------+ |
| o Michael               | Als Naechstes      | |
|                         | o Thomas         > | |
|                         +--------------------+ |
| [       Pause       ] [     Naechste Runde   ] |
+------------------------------------------------+
```

Schematische Maximalvariante, keine Vorgabe zur tatsächlichen Höhe.
Der zentrale Hauptstatus zwischen Spiel-/Gruppenname und Zeit ist optional
und auf einen kurzen Wert bzw. Status mit optionaler Beschriftung, Symbol
und kompakter Kurzform beschränkt. Pro Spiel höchstens ein Hauptstatus.

Die Standarddarstellung enthält höchstens zwei kompakte zusätzliche
Informationszeilen (bei einem Fortschrittsbaustein einschließlich zugehöriger
Visualisierung). Die erste Zusatzinformation kann platzsparend neben dem Logo
unterhalb des Gruppennamens stehen. Capsule und Gruppenname rücken dabei nach
oben, die Spielzeit wird rechts oben ausgerichtet. Weitere Zusatzinhalte können
unterhalb des Kopfbereichs über die verfügbare Breite folgen. Die Logogröße
bleibt möglichst unverändert. Lesbarkeit und Aktionsflächen haben Vorrang.
Danach folgen optional der Spielerbereich und zuletzt die Funktionsleiste.
Nicht benötigte Bereiche entfallen ohne reservierten Leerraum. Das Spiel
wählt die tatsächlich relevanten Inhalte, ihre Reihenfolge und Priorität.
Die flexible Anordnung wird erst bei tatsächlichem Bedarf an spielspezifischen
Zusatzinformationen umgesetzt und anhand realer Inhalte optimiert.

Vorgesehene wiederverwendbare Darstellungsbausteine:

- Status: kurzer Text, optional Symbol;
- Kennzahl: Wert, optional Beschriftung, Symbol und Einheit;
- Fortschritt: tatsächlicher aktueller Wert und Zielwert mit Beschriftung;
- Spielerinformation: Name, optionale Farbe und Rolle;
- zusätzliche Zeitinformation: Dauer oder Countdown bei entsprechendem
  Spielbedarf (kein allgemeiner Zugtimer);
- Aktion: Beschriftung, optional Symbol, Priorität und Verfügbarkeit.

Im Spielerbereich steht der aktuelle Spieler links und (falls eindeutig
bekannt) der nächste Spieler rechts. Wenn das Spiel den Wechsel als Aktion
anbietet, ist der gesamte Bereich **Als Nächstes** anklickbar und zeigt einen
Aktionsindikator. Ohne Aktion bleibt er eine reine Anzeige. Keine Ermittlung
der Zugreihenfolge aus dem Wireframe oder der Anzeige selbst.

Die Funktionsleiste enthält höchstens zwei Aktionen einschließlich
Pause/Fortsetzen; zusätzlich höchstens zwei kontextbezogene Aktionen im
jeweils zugehörigen Darstellungsbaustein. Eine kontextbezogene Aktion
beansprucht keinen eigenen Platz in der Funktionsleiste. Wenn die native
Plattform sie dort nicht unterstützt, darf sie stattdessen den optionalen
Aktionsplatz in der Funktionsleiste nutzen.

Diese Begrenzungen sind der Gestaltungsrahmen der Standarddarstellung, keine
garantierten nativen Kapazitäten. Bei Platzmangel können Hauptstatus und
Zusatzinhalte anders angeordnet bzw. nach Priorität reduziert werden.
Allgemeine Inhalte und Pause/Fortsetzen haben Vorrang. Individuelle Renderer
dürfen den Rahmen bei begründetem Spielbedarf anders nutzen, bleiben aber
kompakte Live-Spielanzeigen. Bedienelemente und Größen orientieren sich an
den nativen Möglichkeiten und den Regeln in [UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md).

### Dynamic Island (iOS)

```text
Kompakt (links / Sensorbereich / rechts):
+----------------------------------+
| BGT     [##############]    1:37 |
+----------------------------------+
oder
+----------------------------------+
| R 4/8   [##############]    1:37 |
+----------------------------------+

Minimal:
+-----+
| BGT |
+-----+

Erweitert (schematisch):
+----------------------------------------------+
|              [##############]                |
| [BGT]           (Capsule)               1:37 |
|                Gruppenname                  |
|          Hauptstatus / Zusatzinhalt         |
| [      Pause      ] [   weitere Aktion    ] |
+----------------------------------------------+
```

Kompakt steht links das BGT-Logo oder die Kurzform des priorisierten
Hauptstatus und rechts die Gesamtspielzeit; minimal das BGT-Logo.
Die erweiterte Variante nutzt dieselben Bausteine und Aktionen wie die
Standarddarstellung, platzabhängig reduziert. Die vorhandene
Spielkontext-Capsule kann dort zentral im freien Anzeigebereich verwendet
werden, nicht im physischen Sensorbereich. Ein Tap auf die Anzeige öffnet die
zugehörige Partie. Die native Erweiterung per langem Drücken eröffnet die
größere Darstellung. Android nutzt seine nativen Anordnungen; eine
pixelgenaue Nachbildung der Dynamic Island ist nicht gefordert.

## 9. Quellen

Produktverhalten: `docs/PRODUCT_SPEC.md` · UI-Regeln: `docs/UI_DESIGN_GUIDE.md` · Spielscreens: `docs/Games/<GameName>/UI_WIREFRAME.md` · Import/Export: `docs/IMPORT_EXPORT.md`.
