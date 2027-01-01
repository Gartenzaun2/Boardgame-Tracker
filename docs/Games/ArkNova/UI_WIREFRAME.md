# Arche Nova – Screens und Navigation

## 1. Dokumentgrenze

Diese Datei ergänzt `docs/UI_WIREFRAME.md` nur um **Arche-Nova-spezifische Screenstruktur und Navigation**. Scoring-/Speicherregeln stehen in `PRODUCT_SPEC.md` und `DATA_MODEL.md`, Darstellung in `UI_DESIGN_GUIDE.md`, CV-Forschungsstatus in `CV_STATUS.md`.

## 2. Partie vorbereiten

Gemeinsame Partievorbereitung gemäß allgemeinem Wireframe. In der Aktionszeile steht **Zoopläne losen** links vor den allgemeinen Reihenfolgeaktionen. Der variable Zooplanbereich liegt unterhalb des gemeinsamen Spielerkopfs.

Initial ist kein Zooplan vergeben. Vor der ersten Auslosung zeigt jede Spielerkachel ohne Plan im Zooplanbereich **Zooplan auswählen** als Secondary-Aktion. Tap öffnet den bestehenden `SelectionDialog` mit Zurück-Pfeil oben links. Der Dialog enthält nur Textzeilen **Kennzeichnung – lokalisierter Name** in der Reihenfolge `1..14`, `Turnier`, `0`, `A`; keine Grafiken und keine zusätzliche Gruppentrennung. Bereits anderen Spielern zugewiesene Pläne sind erkennbar markiert, aber anwählbar. Ein Tap übernimmt den Plan und schließt den Dialog; Zurück schließt ihn ohne Änderung.

Nach manueller Zuordnung steht anstelle des Buttons eine mittig ausgerichtete Zooplankachel mit derselben flexiblen Breite und Höhe wie eine der ausgelosten Optionen. Ein Tap auf die Grafik öffnet erneut den manuellen Textdialog zum Ersetzen. Eine Aktion zum Leeren der Auswahl existiert nicht.

**Zoopläne losen** ersetzt alle bisherigen manuellen Pläne bzw. zuvor ausgelosten Optionen. Danach zeigt jede Spielerkachel ausschließlich zwei ausgeloste Zooplankacheln nebeneinander. Beide füllen bei unveränderter Höhe je eine Hälfte des verfügbaren Zooplanbereichs; ihre Breite ist nicht fest vorgegeben. Ein Tap markiert die ganze gewählte Kachel; anstelle der manuellen Auswahl ist nur die Wahl zwischen diesen Optionen möglich. Der Button **Zooplan auswählen** und der manuelle Textdialog sind für den Rest dieser Vorbereitung nicht mehr erreichbar, auch wenn noch keine der ausgelosten Optionen gewählt wurde. Erneutes **Zoopläne losen** ersetzt die komplette Auslosung. Erst tatsächliches Verwerfen des Entwurfs und erneutes Öffnen setzt den unpersistierten Zooplanzustand zurück; ein vorübergehender Hauptbereichswechsel nicht.

Zooplankacheln verwenden die Skizze mit `Fill`, zeigen die Nummer bzw. Kennzeichnung und keinen zusätzlichen Namen. Die Auswahlmarkierung sowie die Button- und Dialogfarben folgen `UI_DESIGN_GUIDE.md`.

Die allgemeine Inline-Farbauswahl verwendet die für Arche Nova erlaubte Palette. Ob **Partie starten** verfügbar ist, folgt den Vorbereitungsregeln aus `PRODUCT_SPEC.md`.

## 3. Laufende Partie

Die Spielerkachel zeigt links oben Positionskreis, Name und Farbe im
gemeinsamen Spielerkopf, darunter den ausgeschriebenen Zooplannamen in
kleinerer Schrift. Lange Namen dürfen umbrechen. Rechts steht die
Zooplangrafik mit Kennzeichnung vertikal mittig neben dem gesamten Textblock.
Sie füllt die rechteckige Bildfläche gemäß [UI Design Guide](UI_DESIGN_GUIDE.md#3-zoopläne).
Der Grafikbereich ist
gegenüber 90 × 60 dp etwa 25 % größer (Richtwert 112 × 75 dp). Die Kachel darf
entsprechend höher werden; vier sichtbare Kacheln bleiben ein Ziel, kein
Zwang bei langen Namen, großer Schrift oder geringem Platz.

## 4. Wertungsübersicht

Gemeinsamer Spielkontext-Header mit Funktion **Wertung**, Capsule **Arche Nova**
und Gruppenname. Der obere Informationsblock jeder Spielerkarte zeigt
**Name (Farbname)/Punkte**, **Zooplan** und eine gemeinsame Rohwertzeile in der
Reihenfolge **Attraktivität · Artenschutz · Ruf**. Ruf erscheint nur bei aktivem
**Ruf erfassen**. Bei wenig Platz, etwa auf schmalen Displays oder bei größerer
Systemschrift, darf die Rohwertzeile umbrechen.

Darunter erscheinen die zugeordneten Spezialkarten direkt in der Spielerkarte
als Kacheln gemäß [UI Design Guide](UI_DESIGN_GUIDE.md). Hinzufügen und Entfernen
aktualisieren die Anzeige unmittelbar. Ohne zugeordnete Spezialkarten entfällt
der Kachelbereich. Dieselbe Darstellung gilt für die historische Korrektur.

Navigation: Die Informationsfläche mit rechtem Chevron → Spielereingabe; die räumlich getrennte Spezialkarten-Touchfläche mit weißem Dreierfächer/Stern → Kartenwahl, ohne Auslösen der Spielereingabe; Kamera → Fotoquelle/Review während `Scoring`; Info → Vorschlagsstatus; Einstellungen → Arche-Nova-Einstellungen.

## 5. Spielereingabe

Der gemeinsame Wertungsheader zeigt **Arche Nova**-Badge, Gruppe und Dauer.
Darunter steht der Spielername. Anschließend liegen **Attraktivität** und **Artenschutz** in zwei gleich breiten Spalten.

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

**Zusatzzeile** der [Historie](../../UI_WIREFRAME.md#4-historie)

Ein Pokalsymbol kennzeichnet den Zooplan des Siegers, z. B. 🏆 Silbersee.
Die zugängliche Beschreibung des Symbols lautet **Zooplan des Siegers**.
Bei geteiltem Sieg die bekannten Siegerpläne gemeinsam als eine Angabe
aufführen. Ohne bekannten Siegerplan entfällt die Angabe.

Gemeinsame Ergebnisansicht einschließlich Startreihenfolge. Je Spieler
unterhalb des Namens eine eigene Zeile mit Kennzeichnung und vollständigem
lokalisiertem Zooplannamen in bisheriger Detail-Schriftgröße, fett. Darunter
eine gemeinsame Rohwertzeile in der Reihenfolge **Attraktivität · Artenschutz ·
Ruf**; historisch nicht erfasster Ruf entfällt. Spezialkarten folgen darunter
nach den bestehenden Regeln. Kein zusätzlicher großer Gewinnerblock.

Unter den Spielern steht die gemeinsame Zeitübersicht im Layout für zwei
Abschnitte, wenn eine positive Verwaltungszeit bekannt ist. Die reine
Spielzeit folgt der [Produktregel](PRODUCT_SPEC.md#10-historische-ergebnisse-und-korrektur).
Bei Verwaltungszeit 0 oder unbekannt steht die Gesamtdauer im Header.

```text
[1] Anna (Blau)                           42
    Zooplan 4 – [Planname]
    Attraktivität 85 · Artenschutz 24 · Ruf 8
    [Spezialkarten, falls vorhanden]
[2] Ben (Rot)                             28
    Zooplan 2 – [Planname]
    Attraktivität 72 · Artenschutz 20

Dauer: 1 Stunde 20 Minuten

Verwaltungszeit                  0:10 h
━━━━━─────────────────────────────────

Spielzeit                        1:10 h
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
```

Schematische Beispielwerte. Typografie, Farben und Balkenskalierung gemäß
gemeinsamem Designsystem. Nach regulärem Abschluss bleibt der Screen bis
**Fertig** geöffnet; **Fertig** führt zu Gruppen.

Historische Bearbeitung und Löschung folgen dem [gemeinsamen Ablauf](../../UI_WIREFRAME.md#historische-bearbeitung-und-löschung). Spieler-Tap öffnet die Spielereingabe; bei nötiger Gleichstandsauflösung wird derselbe Gleichstandsscreen verwendet.

## 9. Arche-Nova-Einstellungen

Gemeinsamer Unterseitenheader mit Titel **Einstellungen** und Capsule **Arche Nova**; kein zusätzlicher Spielname im Titel.

Erreichbar über **Einstellungen → Spiele verwalten → Arche Nova**, auch bei verborgenem Spiel. Die Seite ist flach und scrollt, mit den gemeinsamen Einstellungsstyles und folgenden Gruppen:

1. **Allgemein** mit **Spiel anzeigen** und **Live-Spielanzeige** gemäß den [gemeinsamen Einstellungen](../../UI_WIREFRAME.md#6-einstellungen).
2. **Wertung**: **Ruf erfassen** und **Alte Punkteanzeige**, jeweils mit Info-Icon zwischen Beschriftung und Switch. Das Info-Icon öffnet den bisherigen Erklärungstext im App-Informationsdialog; kein dauerhafter Untertext. Info und Switch besitzen getrennte Touchbereiche.
3. **Spielmaterial**: bestehendes Info-Icon an der Gruppenüberschrift; darunter **Sprache** als gemeinsamer Lookup mit Chevron nach unten und die navigierbare **Spezialkartenverwaltung** mit rechtem Chevron.
4. **Debug-Einstellungen**: bestehender Einstieg in die **CV-Datensammlung** mit rechtem Chevron.

Es entstehen keine zusätzlichen Navigationsseiten; Werte, Auswahldialoge und Speicherverhalten bleiben erhalten. Der Sprachdialog zeigt aktuell nur **Deutsch**; `Nutzer` ist keine Sprachoption.

Info bei Spielmaterial: „Betrifft nur sprachabhängiges Spielmaterial. Die App-Sprache bleibt unverändert.“

## 10. Spezialkartenverwaltung

Der Spezialkarteneditor gibt Eingaben und Speichern erst nach vollständiger Initialisierung frei. Bei einem Ladefehler zeigt er einen Hinweis. Zurück und ein erneuter Ladeversuch bleiben möglich. Ein fehlender Datensatz öffnet keine Neuanlage. Erneutes Anzeigen erhält ungespeicherte Eingaben und nach einem Navigationsfehler die bereits gespeicherte Karte.

Sowohl Spezialkartenübersicht als auch Spezialkarteneditor verwenden den gemeinsamen Unterseitenheader mit **Arche Nova**-Badge.

[Katalogverwaltung](../../UI_WIREFRAME.md#material--und-katalogverwaltung) mit Titel **Spezialkarten**, Info im Header und **Spezialkarte anlegen**. Vor dem Namen stehen 0–3 Symbole in Reihenfolge. Direktes Bearbeiten-Icon, keine Lösch- oder Archivaktion in der Liste.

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
