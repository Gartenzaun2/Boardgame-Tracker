# Terraforming Mars – Produktspezifikation

## 1. Umfang

Ergänzung zur [allgemeinen Produktspezifikation](../../PRODUCT_SPEC.md).
Terraforming Mars (ursprüngliches Brettspiel, Capsule-Tag **TFM**) ist ein
eigenständiges integriertes Spiel für **2–5 menschliche Spieler**, kein manuelles
Spiel. Kein Solo- oder Automa-Modus; keine spielplanabhängigen Spielergrenzen.

Die App dokumentiert die physische Partie mit geringer Bedienlast: Vorbereitung,
normalerweise ein Tap pro Generationswechsel, Gesamtpunkte bei der Wertung,
Ergebnis, Resume, Historie, Einstellungen und History-Transfer. Sie ersetzt oder
überwacht das Spiel nicht. Kein Ressourcen-, Produktions-, TR-, Projektkarten-
oder Prelude-Tracking, kein digitaler Spielplan, keine Phasensteuerung, keine
individuelle Spieler-/Zugzeit und keine vollständige Regelvalidierung.

## 2. Einstellungen und Spielmaterial

Die deutsche Oberfläche verwendet **Konzern** und **Konzerne**. Eigennamen
wie **Beginner Corporation** folgen der Spielmaterialsprache.

Die folgenden Optionen stehen ausschließlich in den TFM-Spieleinstellungen:

| Option | Standard |
|---|---|
| Konzerne erfassen | Ein |
| Generationen erfassen | Ein |
| Drafting | Ein; nur bei Generationserfassung wirksam |
| Spielmaterialsprache | Englisch (einzige initial unterstützte Sprache) |

Die drei Erfassungsoptionen werden nicht zusätzlich im Vorbereitungsentwurf
angeboten. Ohne Generationserfassung ist Drafting unwirksam und ausgeblendet;
die gespeicherte Drafting-Präferenz bleibt erhalten. Die beim tatsächlichen
Partiestart wirksamen Optionen gelten unverändert für diese Partie. Spätere
Einstellungsänderungen ändern weder offene Partien noch historische Ergebnisse.

Der Built-in-Katalog umfasst Grundspiel einschließlich Corporate Era und
Beginner Corporation, offizielle Konzerne der Erweiterungen und Promos
des ursprünglichen Terraforming Mars sowie die sieben Spielpläne unten.
Der initiale Bestand ist mit 48 Konzernen im Datenmodell festgelegt. Keine unveröffentlichten Karten, Fan-Inhalte, Ares Expedition,
Dice Game oder Automa-Inhalte im offiziellen Katalog. Keine Konzernfilter
nach Erweiterungen; die Suche umfasst den gesamten auswählbaren Bestand.

Spielmaterial- und App-Sprache sind unabhängig. Weitere Materialsprachen können
ohne Änderung historischer Referenzen ergänzt werden. Namen sind keine IDs;
Identitäten und Katalogmetadaten stehen in [DATA_MODEL.md](DATA_MODEL.md#2-spielmaterial).

### Spielpläne und Nutzerinhalte

Spielpläne sind einzeln für die Auswahl neuer Partien aktivierbar.
Standardmäßig aktiv sind reguläre Pläne für vier Spieler mit neun Ozeanen:

| Spielplan | Standard aktiv |
|---|---|
| Tharsis | Ja |
| Hellas | Ja |
| Elysium | Ja |
| Utopia Planitia | Ja |
| Terra Cimmeria | Ja |
| Vastitas Borealis | Ja |
| Amazonis Planitia (11 Ozeane) | Nein |

Die Ozeanzahl bezeichnet das Terraforming-Ziel, nicht alle möglichen
Ozeanfelder. Eine andere Größe oder ein anderes Material desselben Plans allein
begründet keine neue Planidentität.

Nutzer können eigene Pläne (auch Fan-Varianten) und Konzerne anlegen,
umbenennen und archivieren. Bei Anlage genügt der Name; keine Ozeanzahl,
Erweiterungsangabe, Beschreibung oder Übersetzung. Ein neu angelegter eigener
Plan ist automatisch aktiv. Archivierte Nutzerinhalte bleiben für bereits
bestehende Partien auflösbar, werden aber nicht neu ausgewählt. Built-in-Inhalte
werden nicht durch Namensänderungen überschrieben. Aktivierung ist nur eine
lokale Auswahlpräferenz, keine Eigenschaft historischer Partien.

## 3. Vorbereitung und Start

Allgemeine Entwurfs-, Startreihenfolgen-, Farb-, Vorschau- und Zeitregeln gelten.
Startreihenfolge und eindeutige Spielerfarben werden unabhängig von den
Erfassungsoptionen erfasst. TFM verwendet ausschließlich Rot, Grün, Blau, Gelb
und Schwarz aus dem gemeinsamen Farbmodell.

### Spielplanauswahl

| Situation | Verhalten |
|---|---|
| Mehrere aktive Pläne bei Entwurfsbeginn | Keine Vorwahl |
| Genau ein aktiver Plan bei Entwurfsbeginn | Automatisch vorgewählt |
| Kein aktiver Plan | Hinweis auf Einstellungen; Start gesperrt |
| Neuer eigener Plan | Aktiv |
| Plan losen | Alle aktiven auswählbaren Pläne gleichwahrscheinlich, einschließlich des aktuell ausgewählten Plans |

Eine gültige Planauswahl ist bei jeder neuen Partie verpflichtend. Der Plan der
letzten Partie wird nicht automatisch übernommen. Wiederholungen beim Losen
sind ausdrücklich zulässig.

### Konzernauswahl

Bei aktiver Erfassung wählt jeder Spieler **genau einen Startkonzern**.
Es wird ausschließlich der Hauptkonzern beim Start erfasst. Zusätzliche
Konzerne durch Karten, Preludes oder Erweiterungseffekte werden weder bei
der Vorbereitung zusätzlich zugeordnet noch während der Partie nachgetragen.
Konzerne werden einer Partie nicht mehrfach zugeordnet, außer ein offizieller
Katalogeintrag ist fachlich mehrfach spielbar (insbesondere Beginner Corporation).
Eigene Konzerne dürfen immer nur einem Spieler derselben Partie zugeordnet
werden. Ohne Konzernerfassung bestehen keine Auswahlpflichten und es werden
keine Konzern-IDs gespeichert.

Die lokale Suche folgt der [gemeinsamen Auswahlsuche](../../UI_DESIGN_GUIDE.md#appdialogpage).
Die zulässigen Einträge werden in Namensreihenfolge angeboten. Vorschläge verwenden die aufgelösten
Materialnamen, sind direkt antippbar und erfordern keine zusätzliche
Bestätigung. Freitext ist keine gültige Konzernauswahl. Abbrechen der Suche
erhält die bisherige Auswahl.

### Änderungen während der Vorbereitung

Beim Rückwechsel aus den Einstellungen passt sich derselbe noch nicht gestartete
Entwurf den aktuellen Einstellungen an:

- Konzernerfassung aus: Felder ausblenden, bisherige Entwurfsauswahl im
  Speicher behalten; bei Wiederaktivierung die bisherigen Auswahlen wieder anzeigen.
- Generationserfassung aus: Drafting unwirksam und ausgeblendet; bei erneuter
  Aktivierung den bestehenden Drafting-Wunsch wiederherstellen.
- Ausgewählter Plan deaktiviert oder archiviert: Auswahl zurücksetzen. Auswahlliste
  und Konzernvorschläge an aktuellen zulässigen Katalogbestand anpassen;
  die Partie kann erst starten, wenn alle gewählten Konzerne zulässig sind.
- Die laufende oder pausierte Vorbereitungszeit bleibt unverändert erhalten.

Der tatsächliche Start setzt gültigen Plan, vollständige Reihenfolge/Farben und
bei aktiver Erfassung genau einen gültigen Konzern je Spieler voraus. Die
allgemeinen Startbedingungen werden erneut geprüft. Bei deaktivierter Erfassung
werden etwaige ausgeblendete Corp-Entwurfsauswahlen nicht in die Session übernommen.

## 4. Laufende Partie und Generationen

Spielplan und gegebenenfalls erfasste Startkonzerne sind sichtbar. Die
Spielerkarten behalten die ursprüngliche Sitzreihenfolge. Ohne Generationserfassung
entfallen Nummer, Generationsdauer, Fortschrittsaktionen und Draft-/Startanzeige
vollständig; die sonstigen Partiefunktionen bleiben erhalten.

### Startspieler und Draft

Die Partie beginnt bei Erfassung mit G1 und dem historischen Startspieler, ohne
Initial-Draft. Startspieler rotiert zyklisch im Uhrzeigersinn entlang der
historischen Sitzreihenfolge. Bei aktivem Drafting zeigt die App ab G2 den
Kartenübergabeweg: in geraden Generationen im Uhrzeigersinn, in ungeraden gegen
den Uhrzeigersinn. Die angezeigte Namenskette beginnt beim aktuellen
Startspieler und enthält alle Spieler genau einmal in Übergabereihenfolge.
Der Startspieler wird am Ende nicht wiederholt; der zyklische Übergabeweg
bleibt fachlich unverändert. Bei G1 oder
Drafting aus steht ausschließlich der Startspieler (`Start: Name`). Keine
zusätzlichen Richtungssymbole und keine separate Aktionsreihenfolge.

### Zeitliche Abgrenzung

| Spielabschnitt | Zuordnung zur erfassten Zeit |
|---|---|
| Vorbereitung einschließlich Konzernauswahl | Netto-Verwaltungszeit nach gemeinsamer Zeitregel |
| Tatsächlicher Partiestart | Beginn G1 |
| Produktion zum Generationsende | Bisherige Generation |
| Startspielerwechsel, Drafting, Research | Neue Generation |
| Letzte Produktion und abschließende Pflanzenumwandlung | Letzte Generation |
| Abschließende Punkteberechnung | Nach Spielende; keine weitere Spielzeit |

**Nächste Generation** wird nach der Produktion und vor Startspielerwechsel,
Draft/Research der neuen Generation ausgelöst. **Partie beenden** wird nach der
letzten spielrelevanten Aktion, vor der Punkteberechnung ausgelöst. Die gesamte
Generation einschließlich Drafting, Research und Produktion zählt zur
Generationszeit, nicht zur Verwaltungszeit. Keine weitere Verwaltungsphase oder
Wertungszeit nach Partiestart erfassen. Phasen sind zeitliche Orientierung für den
Nutzer, keine zusätzlichen App-Zustände. Pausen folgen der gemeinsamen Zeitregel.

### Wechsel und Rückkorrektur

- **Nächste Generation** schließt die bisherige Generation mit ihrer Netto-Dauer ab
  und beginnt die nächste. Nach erfolgreichem Wechsel ist die Aktion fünf reale
  Sekunden lang gesperrt, gemeinsam für App und Live-Spielanzeige. Die Sperre gilt
  unabhängig von der Nettozeit auch nach App-Neustart. Die App zeigt die
  verbleibenden Sekunden der Sperre auch bei pausierter Spielzeit an.
- **Vorherige Generation** (Korrektur) ist unmittelbar und nur in der App möglich,
  bis G1 erreicht ist. Mehrere Rückschritte sind erlaubt; keine Sicherheitsabfrage.
  Die Nettozeit der irrtümlich begonnenen Generation zählt zur vorherigen, die
  Gesamtspielzeit bleibt unverändert. Eine noch bestehende Advance-Sperre wird
  durch Korrektur weder aufgehoben noch neu gestartet.
- Beide Aktionen sind auch bei pausierter Zeitmessung möglich. Pause/Fortsetzen
  allein ist kein Generationswechsel. Keine manuelle Änderung einzelner Dauern.
- Beim Partiende wird die letzte Generation mit ihrer Netto-Dauer abgeschlossen.

## 5. Live-Spielanzeige

[Gemeinsame Produktregeln](../../PRODUCT_SPEC.md#live-spielanzeige) gelten.
Die iOS-Live-Anzeige bietet bei Generationserfassung zusätzlich aktuelle
Generation, Draftkette bzw. Startspieler und **Nächste Generation** mit demselben
Prellschutz wie in der App. Keine Generationsdauer, keine Korrektur. Ohne
Generationserfassung unveränderte Standarddarstellung. Die Erweiterung der
Android-Live-Spielanzeige gehört nicht zum TFM-Arbeitspaket; vorhandene
allgemeine Plattformfunktion bleibt unberührt. Darstellungsvarianten siehe
[UI_WIREFRAME.md](UI_WIREFRAME.md#4-live-spielanzeige-ios).

## 6. Wertung, Ergebnis und Historie

Nur die ganzzahligen Gesamtpunkte je Spieler erfassen. `0` ist ein erfasster Wert,
ein leeres Feld nicht. Höhere Punktzahl ergibt bessere Platzierung. Bestehenden
Gleichstandsablauf nutzen: innerhalb jedes punktgleichen Blocks manuell die
Platzierung auflösen oder Plätze teilen. TFM-spezifischer Hinweis: bei gleichen
Punkten entscheiden verbleibende MegaCredits, bei gleichem Betrag bleibt ein
Gleichstand. Kein Geldfeld, keine Speicherung von MegaCredits; keine detaillierten
Wertungskategorien. Unvollständige Wertungen bleiben in Scoring.

Im Ergebnis stehen Plan, erfasste Startkonzerne, historische Startreihenfolge
und Farben soweit vorhanden, Gesamtpunkte und Platzierungen. Die Abschnitte
für die Zeitübersicht sind bekannte positive Verwaltungsdauer und danach
chronologische Generationsdauern. Unbekannte oder nicht erfasste Angaben werden
ausgeblendet, niemals durch heutige Standards ersetzt. Bekannte Generationen
mit der Dauer 0 zählen als Abschnitt.

Die historische Korrektur betrifft ausschließlich Gesamtpunkte und daraus folgende
Platzierungen/Gleichstände. Nur betroffene Gleichstandsblöcke werden neu aufgelöst;
Zeit, Plan, Konzerne, Teilnehmer und historische Reihenfolge/Farben bleiben
erhalten. Bestehende Löschmechanismen gelten.

Die Daten ermöglichen spätere Auswertungen nach Punkten, Platzierungen, Konzern,
Plan, Spielerzahl sowie Anzahl und Dauer der Generationen; keine neue Statistikseite
in diesem Umfang.

## 7. Transfer und historische Daten

Der History-Transfer folgt [IMPORT_EXPORT.md](IMPORT_EXPORT.md). Eigene
Katalogreferenzen bleiben beim Austausch erhalten. Historische Partien können
unbekannte Pläne, Konzerne, Startreihenfolgen, Farben und Generationsdaten
enthalten. Keine allgemeine Konvertierung manueller Spiele oder Nacherfassung.
