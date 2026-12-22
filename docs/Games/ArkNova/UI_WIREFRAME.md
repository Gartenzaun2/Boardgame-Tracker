# Arche Nova – Screens und Navigation

## 1. Dokumentgrenze

Diese Datei ergänzt `docs/UI_WIREFRAME.md` nur um **Arche-Nova-spezifische Screenstruktur und Navigation**. Scoring-/Speicherregeln stehen in `PRODUCT_SPEC.md` und `DATA_MODEL.md`, Darstellung in `UI_DESIGN_GUIDE.md`, CV-Forschungsstatus in `CV_STATUS.md`.

## 2. Partie vorbereiten

Gemeinsamer Spielkontext-Header: Zurück · **Partie vorbereiten** · rechts Würfelbutton; darunter **[Arche Nova] Gruppenname** und Divider.

Danach in dieser Reihenfolge:
1. **Letzte Partie** mit Datum/Placements oder Leerzustand, ohne Karte;
2. Secondary-Aktionen **Zoopläne auslosen** und **Reihenfolge rotieren**;
3. Spielerkacheln in aktueller Partiereihenfolge;
4. unten **Starten** als Primary.

Spielerkachel: Positionsnummer, Name, Palette/Farbstatus, ein variabler Zooplanbereich sowie Hoch/Runter. Hoch/Runter verschiebt eine Position; die unmögliche Richtung am Listenende ist deaktiviert.

Initial ist kein Zooplan vergeben. Vor der ersten Auslosung zeigt jede Spielerkachel ohne Plan im Zooplanbereich **Zooplan auswählen** als Secondary-Aktion. Tap öffnet den bestehenden `SelectionDialog` mit Zurück-Pfeil oben links. Der Dialog enthält nur Textzeilen **Kennzeichnung – lokalisierter Name** in der Reihenfolge `1..14`, `Turnier`, `0`, `A`; keine Grafiken und keine zusätzliche Gruppentrennung. Bereits anderen Spielern zugewiesene Pläne sind erkennbar markiert, aber anwählbar. Ein Tap übernimmt den Plan und schließt den Dialog; Zurück schließt ihn ohne Änderung.

Nach manueller Zuordnung steht anstelle des Buttons eine mittig ausgerichtete Zooplankachel mit derselben flexiblen Breite und Höhe wie eine der ausgelosten Optionen. Ein Tap auf die Grafik öffnet erneut den manuellen Textdialog zum Ersetzen. Eine Aktion zum Leeren der Auswahl existiert nicht.

**Zoopläne auslosen** ersetzt alle bisherigen manuellen Pläne bzw. zuvor ausgelosten Optionen. Danach zeigt jede Spielerkachel ausschließlich zwei ausgeloste Zooplankacheln nebeneinander. Beide füllen bei unveränderter Höhe je eine Hälfte des verfügbaren Zooplanbereichs; ihre Breite ist nicht fest vorgegeben. Ein Tap markiert die ganze gewählte Kachel; anstelle der manuellen Auswahl ist nur die Wahl zwischen diesen Optionen möglich. Der Button **Zooplan auswählen** und der manuelle Textdialog sind für den Rest dieser Vorbereitung nicht mehr erreichbar, auch wenn noch keine der ausgelosten Optionen gewählt wurde. Erneutes **Zoopläne auslosen** ersetzt die komplette Auslosung. Verlassen und erneutes Öffnen der Vorbereitung setzt ihren unpersistierten Zooplanzustand zurück.

Zooplankacheln verwenden die Skizze mit `Fill`, zeigen die Nummer bzw. Kennzeichnung und keinen zusätzlichen Namen. Die Auswahlmarkierung sowie die Button- und Dialogfarben folgen `UI_DESIGN_GUIDE.md`.

Die Partiefarbauswahl öffnet sich über Palette; die aktuell gesetzte Farbe wird
darin nicht erneut angeboten. Die aktuelle globale Gruppenreihenfolge ist der Ausgangspunkt; aus der vorherigen Partie wird kein neuer Startspieler automatisch bestimmt. Vorbereitungsänderungen verändern die Gruppen-/Farbdefaults erst beim erfolgreichen Start. Ob **Starten** verfügbar ist, folgt den
Vorbereitungsregeln aus `PRODUCT_SPEC.md`.

## 3. Laufende Partie

Gemeinsamer Spielkontext-Header mit Funktion **Partie**, Capsule **Arche Nova**, Gruppenname und bisheriger Dauer. Darunter Spieler in Startreihenfolge mit Name, Farbe und gewähltem Zooplan. Unten nebeneinander **Partie verwerfen** (links, destruktive Nebenaktion) und **Partie beenden** (rechts, Primary) gemäß gemeinsamem UI-Vertrag.

## 4. Wertungsübersicht

Gemeinsamer Spielkontext-Header mit Funktion **Wertung**, Capsule **Arche Nova**
und Gruppenname. Der obere Informationsblock jeder Spielerkarte zeigt
**Name/Punkte**, **Farbe/Zooplan** und eine gemeinsame Rohwertzeile in der
Reihenfolge **Attraktivität · Artenschutz · Ruf**. Ruf erscheint nur bei aktivem
**Ruf erfassen**. Bei wenig Platz, etwa auf schmalen Displays oder bei größerer
Systemschrift, darf die Rohwertzeile umbrechen.

Darunter erscheinen die zugeordneten Spezialkarten direkt in der Spielerkarte
als Kacheln gemäß [UI Design Guide](UI_DESIGN_GUIDE.md). Hinzufügen und Entfernen
aktualisieren die Anzeige unmittelbar. Ohne zugeordnete Spezialkarten entfällt
der Kachelbereich. Dieselbe Darstellung gilt für die historische Korrektur.

Navigation: Die Informationsfläche mit rechtem Chevron → Spielereingabe; die räumlich getrennte Spezialkarten-Touchfläche mit weißem Dreierfächer/Stern → Kartenwahl, ohne Auslösen der Spielereingabe; Kamera → Fotoquelle/Review während `Scoring`; Info → Vorschlagsstatus; Einstellungen → Arche-Nova-Einstellungen.

## 5. Spielereingabe

Unter dem gemeinsamen Unterseitenheader mit **Arche Nova**-Badge und Spielername als Funktions-/Kontextinformation liegen **Attraktivität** und **Artenschutz** in zwei gleich breiten Spalten.

Verbindliche Maße:
| Element | Maß |
|---|---:|
| Abstand der Spalten | 32 dp |
| Zahlenrad-Höhe | 176 dp |
| Zahlenfeld-Höhe | 48 dp |
| Rundung Rad/Feld | 16 dp |
| Rad → Zahlenfeld | 16 dp |
| Eingabeblock → Punkte | 32 dp |

Rad und Zahlenfeld einer Spalte sind gleich breit; Bezeichnungen, Wert und
Vorschlagsstatus stehen zentriert. Außenkanten fluchten mit Punktefläche und
**Fertig**. Bei aktivem **Ruf erfassen** folgt unter den Punkten ein horizontaler
Ruf-Slider mit editierbarem Zahlenfeld, ohne zusätzlichen Erfassungsschalter. Bei
Tastatur/großer Schrift bleibt der Inhalt scrollbar und **Fertig** unten erreichbar.
Historische Korrektur verwendet denselben Aufbau. Sichtbarkeit und Erhalt eines
vorhandenen Rufwerts folgen `PRODUCT_SPEC.md`.

## 6. Spezialkartenwahl

Page-interner `SelectionDialog`; jeder Eintrag zeigt `Symbol1 → Symbol2 → Symbol3 → Name`.
Zuordnungen zum Zielspieler und zu anderen Spielern besitzen getrennt sichtbare
Zustände gemäß `UI_DESIGN_GUIDE.md`.

Archivierte Karten erscheinen nur, wenn sie für den Zielspieler bereits relevant
sind. Ein Tap führt die zugehörige Zuordnungsaktion aus und schließt; nötige
Bestätigung liegt darüber als App-Dialog.

## 7. Gleichstände bearbeiten

Header Zurück · **Gleichstände bearbeiten** · Info; darunter **[Arche Nova] Gruppenname** und Divider.

Jeder Platz `1..n` besitzt eine neutrale Überschrift; auch leere zulässige Zielgruppen bleiben sichtbar. Darunter Spielerzeilen mit Name, erlaubten Platz-Chips und rechtsbündigen Punkten. Die Platznummer wird nicht nochmals am Namen angezeigt.

Platz-Chips sind ca. **32 dp**, zeigen nur die Zahl und markieren den eigenen Zustand sichtbar. Tap verschiebt nur diese Spielerzeile in die gewählte Platzgruppe. Keine Pfeile, kein Drag & Drop.

## 8. Ergebnis und historische Wertung

Ergebnis-Header: Zurück · **Ergebnis** · optional Edit-Icon; darunter **[Arche Nova] Gruppenname** und in der zweiten Unterüberschrift **Datum · Dauer**, anschließend Divider. **Direkt unter dem Divider** steht die tatsächliche historische Startreihenfolge als knappe Metainformation, etwa `Start: Anna → Ben → Chris`. Namen und Pfeile sind separate, vertikal zentrierte Präsentationselemente mit gleichmäßigem Abstand von 5 dp. Die dekorativen Pfeile sind geometrisch zentrierte SVG-Grafiken (14 × 12 dp) in der semantischen Farbe `TextPrimary`; `Start:` bleibt Text. Bei schmalem Platz bricht die Folge um; ein Pfeil bleibt mit seinem nachfolgenden Namen zusammen, lange Namen dürfen vollständig umbrechen. Die Textdarstellung bleibt für Accessibility verfügbar. Die Namen werden ausschließlich nach historischem `GameSessionPlayer.Order` sortiert; aktuelle Gruppendefaults und Platzierungen ändern diese Zeile nicht. Die Ergebnisliste bleibt nach Platzierung sortiert. Es gibt keinen zusätzlichen großen Gewinnerblock.

Ergebnis zeigt je Spieler **Placement/Name/Punkte**, Zooplan, Rohwerte und Spezialkarten. Nach regulärem Abschluss bleibt der Screen bis **Fertig** geöffnet; **Fertig** führt zu Gruppen.

Historisch geöffnet ist dieselbe Ergebnisansicht read-only. Das Edit-Icon ist semantisch **Ergebnis bearbeiten**, kein Bearbeiten-Textbutton. Header-/System-Zurück führt zum ursprünglichen aufrufenden Screen, insbesondere der Historie.

Edit öffnet die bestehende historische Wertung mit **Korrektur speichern** und **Partie löschen**. Spieler-Tap öffnet die Spielereingabe; Zurück verwirft ungespeicherte Korrekturen und zeigt wieder das Ergebnis. **Korrektur speichern** führt zum aktualisierten Ergebnis derselben Partie zurück, bei nötiger Gleichstandsauflösung über denselben Gleichstandsscreen. Das ursprüngliche Rückziel des Ergebnisses bleibt dabei erhalten.

## 9. Arche-Nova-Einstellungen

Gemeinsamer Unterseitenheader mit Titel **Einstellungen** und Capsule **Arche Nova**; kein zusätzlicher Spielname im Titel.

Erreichbar über **Einstellungen → Spiele verwalten → Arche Nova**, auch bei verborgenem Spiel. Die Seite ist flach und scrollt, mit den gemeinsamen Einstellungsstyles und folgenden Gruppen:

1. **Allgemein**: **Spiel anzeigen**, mit sichtbarer Sperrbegründung ausschließlich bei offener Partie/Wertung; beim normal bedienbaren Switch erscheint kein Untertext.
2. **Wertung**: **Ruf erfassen** und **Alte Punkteanzeige**, jeweils mit Info-Icon zwischen Beschriftung und Switch. Das Info-Icon öffnet den bisherigen Erklärungstext im App-Informationsdialog; kein dauerhafter Untertext. Info und Switch besitzen getrennte Touchbereiche.
3. **Spielmaterial**: bestehendes Info-Icon an der Gruppenüberschrift; darunter **Sprache** als gemeinsamer Lookup mit Chevron nach unten und die navigierbare **Spezialkartenverwaltung** mit rechtem Chevron.
4. **Debug-Einstellungen**: bestehender Einstieg in die **CV-Datensammlung** mit rechtem Chevron.

Es entstehen keine zusätzlichen Navigationsseiten; Werte, Auswahldialoge und Speicherverhalten bleiben erhalten. Der Sprachdialog zeigt aktuell nur **Deutsch**; `Nutzer` ist keine Sprachoption.

Info bei Spielmaterial: „Betrifft nur sprachabhängiges Spielmaterial. Die App-Sprache bleibt unverändert.“

## 10. Spezialkartenverwaltung

Sowohl Spezialkartenübersicht als auch Spezialkarteneditor verwenden den gemeinsamen Unterseitenheader mit **Arche Nova**-Badge.

Liste: Header Zurück · **Spezialkarten** · Info; darunter **Archivierte anzeigen**, scrollbare Kartenliste und unten **Spezialkarte anlegen**. Eintrag zeigt 0–3 Symbole in Reihenfolge, Name, optional **Archiviert** und direkt das Bearbeiten-Icon. Keine Lösch-/Archivaktion in der Liste.

Create/Edit: Header **Spezialkarte anlegen** bzw. **Spezialkarte bearbeiten** mit **Arche Nova**-Badge; darunter Name, Vorschau `Symbol1 → Symbol2 → Symbol3 → Name`, drei nummerierte Symbolpositionen, bei Edit zusätzlich Archiv-Switch, unten **Speichern**. Symbolwahl öffnet `SelectionDialog` mit Grafik, Name und sichtbarer aktueller Auswahl; Wiederholungen sind möglich. Nach Leeren einer Position schließen sichtbare Folgepositionen lückenlos auf.

## 11. Fotoquelle und Review

Kamera-Aktion öffnet **Foto aufnehmen** oder **Vorhandenes Foto auswählen**. Danach liegt ein isolierter Review über der deaktivierten Wertung.

Der Review-Header zeigt Zurück · **Fotowerte prüfen** mit dem gemeinsamen **Arche Nova**-Badge. Direkt darunter steht nur das gemeinsame Info-/Hinweis-Icon. Der zugehörige Erklärungstext wird erst nach Tap auf dieses Icon in einem App-Informationsdialog angezeigt und steht nicht dauerhaft im Review.

Pro Spieler stehen die erkannten Werte in kompakten Zeilen. Jede Wertzeile zeigt das Label, direkt daneben den Sicherheitsstatus `✓ Sicher`, `! Prüfen` oder `? Unsicher` und rechts den editierbaren Wert. Der Sicherheitsstatus erhält keine eigene Zeile. Bei aktivem **Ruf erfassen** gilt derselbe Aufbau für Ruf.

Unten steht nur **Bestätigen/Speichern**. Header-Zurück oder System-Zurück beendet den Review ohne Bestätigung, verwirft die unbestätigten Fotovorschläge und zeigt wieder die Wertung. Im Review gibt es keinen unteren **Abbrechen**-Button.

## 12. Back-Navigation

System-/Android-Zurück schließt zuerst die oberste modale Ebene. Bei Spezialkarten also: Bestätigungs-/Fehlerdialog → Spezialkartenwahl → Wertungsseite. Beim Foto-Review entspricht Zurück der Header-Zurück-Aktion aus Abschnitt 11. Zurück bestätigt keine Auswahl oder destruktive Aktion.

## 13. Quellen

Allgemeine Screens: `docs/UI_WIREFRAME.md` · Produkt: `docs/Games/ArkNova/PRODUCT_SPEC.md` · UI: `docs/Games/ArkNova/UI_DESIGN_GUIDE.md` · Datenmodell: `docs/Games/ArkNova/DATA_MODEL.md` · CV: `docs/Games/ArkNova/CV_STATUS.md`.

## 14. Debug → Bilderkennungsdaten

Unter Arche-Nova-Einstellungen steht ein Abschnitt **Debug** mit dem Einstieg
**Bilderkennungsdaten**. Der Screen besitzt den gemeinsamen Unterseitenheader mit Zurück, Titel **Bilderkennungsdaten**, **Arche Nova**-Badge und Divider sowie
scrollbaren Inhalt: lokaler Datenschutzhinweis, **Sammlung aktiv** als Switch,
Anzahl gespeicherter Aufnahmen und Speicher in MB, **Dataset als ZIP exportieren**
und die getrennte Danger-Aktion **Aufnahmen löschen**. Bei leerer Sammlung sind
Export und Löschen deaktiviert. Laufende Operationen sperren die Aktionen;
Fehler bleiben als verständliche Meldung auf dem Screen.

Beim Deaktivieren mit Daten öffnet eine App-Auswahl **Sammlung deaktivieren** mit
**Aufnahmen behalten** und **Aufnahmen löschen**. Header-Zurück bricht die Änderung
ab; es gibt keinen unteren Abbrechen-Button. Separates Löschen benötigt einen
Bestätigungsdialog. Export öffnet den System-Share-Sheet für das ZIP.
