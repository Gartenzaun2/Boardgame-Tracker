# Boardgame Tracker – Produkt-Roadmap

## Zweck und Pflege

Diese Datei ist die **Produkt-Roadmap** für zukünftige Features, funktionale
Erweiterungen, neue Spielmodule und offene produktfachliche Entscheidungen.
Maßgeblich ist der zusätzliche Nutzen für Anwender, nicht die technische
Umsetzung. Sie ist keine aktuelle Produktspezifikation und keine
Implementierungsfreigabe. Soll-/Ist-Abweichungen bestehender Features, Fehler,
technische Schulden, technische Nacharbeiten und offene technische Nachweise
bleiben ausschließlich in [TODO.md](TODO.md). Die Abgrenzung steht in [README.md](README.md).

Die nächsten Arbeitspakete bilden die derzeit gewünschte Reihenfolge ab.
Der übrige Backlog ist bewusst nicht priorisiert. Vor der jeweiligen Umsetzung
werden Umfang und offene Entscheidungen geklärt und die zuständigen kanonischen
Spezifikationen aktualisiert. Erledigte Einträge werden entfernt; die Historie
liegt in Git und gegebenenfalls im CHANGELOG.

Aufwandsschätzungen sind grobe Entwicklungstage einschließlich Konzeption,
Umsetzung und angemessener Verifikation, keine Zusagen.
Größen: XS = sehr klein, S = klein, M = mittel, L = groß, XL = sehr groß.

## Nächste Arbeitspakete (priorisiert)

### 1. Terraforming Mars (L, grob 4–8 Entwicklungstage; vor Umsetzung neu bewerten)

- [ ] Eigenständiges integriertes Spiel mit Vorbereitung, laufender Partie,
  Wertung, Ergebnis, Historie, Einstellungen und Transfer.
- Konsolidierter Zielumfang: [Produkt](Games/TerraformingMars/PRODUCT_SPEC.md),
  [Datenmodell](Games/TerraformingMars/DATA_MODEL.md),
  [Architektur](Games/TerraformingMars/ARCHITECTURE.md),
  [Gestaltung](Games/TerraformingMars/UI_DESIGN_GUIDE.md),
  [Wireframes](Games/TerraformingMars/UI_WIREFRAME.md) und
  [Transfer](Games/TerraformingMars/IMPORT_EXPORT.md).
- Vor produktiver Content-Übernahme vollständigen offiziellen Corporation-Katalog
  einschließlich Erweiterungen/Promos, sieben Spielpläne, endgültige Schreibweisen,
  stabile IDs, Herkunft und Nutzungsrechte gemäß
  [Lizenzpolicy](THIRD_PARTY_LICENSE_POLICY.md) verifizieren. Die recherchierten
  48 Corporations (Recherche vom 27.12.2026) sind ein Arbeitsbestand, kein
  freigegebener Seed. Grundspiel/Venus-Namen und Setzugehörigkeit noch pro Karte
  verifizieren; außerdem Schreibweisen Septem Tribus und Utopia Invest, neuere/
  regionale Veröffentlichungen sowie Ozeanziele anhand der Originalquellen
  abschließend prüfen. Nutzungsrechte sind nicht geklärt. Planungs- und
  Recherchematerial
  (`tfm-corporations-research.json` und Planrecherche mit Quellenlinks) gemäß
  [SETUP.md](../SETUP.md#entwicklungs--und-arbeitsmaterial) als externes
  Arbeitsmaterial behandeln, nicht als produktiven Katalog. Rechteklärung ist
  nicht in der Aufwandsschätzung enthalten.
- Die konkrete Darstellung der iOS-Live-Erweiterung bei Platzmangel (auch fünf
  Spieler) auf dem realen iPhone abnehmen; Gerätelauf nur nach gesonderter
  Freigabe. Die Android-Erweiterung verbleibt in Arbeitspaket 3.
- Nach Fertigstellung des TFM-Transferschemas die zwei vorhandenen manuellen
  TFM-Partien einmalig anhand ihrer tatsächlichen Exporte übernehmen.
  Gesicherte Originale, formatkonforme Transferdatei, Testimport und bestätigte
  ID-/Lösch-/Importreihenfolge sind Voraussetzung. Vorhandene Punkte,
  Platzierungen, Zeiten, Gruppe/Spieler und ggf. historisch erfasste Reihenfolge
  und Farben unverändert übernehmen; fehlende Angaben unbekannt lassen.
  Gleiche Session-IDs werden beim normalen Import übersprungen; keine
  automatische Konvertierung oder ungefragte Löschung. Am Ende exakt zwei
  integrierte TFM-Partien ohne manuellen Doppelbestand, bereits bestehende
  Gruppe gegebenenfalls manuell dem integrierten TFM zuordnen. Die konkrete ID-Strategie
  und produktive Übernahme sind erst mit Originalexporten abzustimmen und
  nicht Bestandteil der Modulimplementierung.

### 2. Kleinere Verbesserungen

#### Partienotizen (S, 0,5–1 Tag)

- [ ] Optionalen freien Kommentar zu einer Partie erfassen und in deren Ergebnis
  bzw. Historie anzeigen.
- Auch abgeschlossene Partien sollen Notizen ergänzen oder ändern können.
- Historientransfer berücksichtigen. Fotos sind ein separates optionales Feature.

### 3. Live-Spielanzeige / Sperrbildschirm (M–L, 2–5 Tage)

- [x] Gemeinsame Auswahl, Freigaben, Präsentation und Erweiterungspunkte für alle Spiele.
- [x] iOS-Standardanzeige für Sperrbildschirm und Dynamic Island mit Pause,
  Fortsetzen, Direkteinstieg und den drei Aktivierungsebenen implementiert.
  Offene technische Nachweise stehen in [TODO.md](TODO.md).
- [ ] Natives Android-Pendant an dieselben Verträge und Bedienelemente anbinden.
- [ ] Weitere Bausteine und individuelle Renderer bei konkretem Spielbedarf
  ergänzen; die iOS-TFM-Erweiterung gehört zum TFM-Arbeitspaket, das entsprechende
  Android-Pendant zur separaten Android-Live-Spielanzeige.
- Beschlossenes Soll: [Produktverhalten](PRODUCT_SPEC.md#live-spielanzeige),
  [Architektur](ARCHITECTURE.md#live-spielanzeige),
  [Gestaltung](UI_DESIGN_GUIDE.md#live-spielanzeige) und
  [Wireframes](UI_WIREFRAME.md#8-live-spielanzeige).
- Unter Android insbesondere Minutenanzeige, Aktionen, Theme-Übernahme,
  lange Partien und manuelles Entfernen prüfen.

## Backlog (noch nicht priorisiert)

### Automatisches Cloud-Backup (M, 1–3 Tage)

- [ ] Automatische vollständige Datensicherung, bevorzugt über iCloud auf iOS,
  mit Wiederherstellung nach Neuinstallation oder Gerätewechsel.
- Ziel: keine regelmäßigen manuellen History-Exporte zur Datensicherung mehr.
- Laufende und abgeschlossene Partien, Stammdaten, Spielkonfigurationen und
  relevante Einstellungen berücksichtigen; letzter Sicherungsstand erkennbar.
- Offen: reguläre Gerätesicherung vs. eigene Backup-/Restore-Funktion,
  Sicherungsumfang, Restore-Verhalten und Android-Lösung.
- Keine geräteübergreifende Live-Synchronisation oder Mehrbenutzerfreigabe
  im aktuellen Umfang.

### Rundenbasierte manuelle Spiele (M, 2–4 Tage)

- [ ] Optionaler rundenbasierter Erfassungsmodus für ManualGames (z. B. Rommé).
- Während der Partie Rundenergebnisse erfassen, summieren und Zwischenstand
  anzeigen; Runden korrigieren können. Historischen Rundenverlauf und Transfer
  berücksichtigen.
- Bei Partiestart ein Ende-Kriterium wählen: Open End, feste Rundenzahl oder
  Punktelimit. Bei erreichtem Ziel ein reguläres Beenden anbieten; genaue
  Zielsemantik und Korrekturverhalten vor Umsetzung klären.
- Bestehende Regeln für Punkte, negative Werte, Gewinnerermittlung und
  Gleichstände gelten auch für Rundenpartien.

### Partien nachträglich erfassen (M, 2–4 Tage)

- [ ] Abgeschlossene Partien nachträglich über die Historie anlegen können.
- Gemeinsamer Einstieg (Spiel, Gruppe, Datum, gegebenenfalls Zeitangaben),
  danach spielabhängige Vorbereitungs-/Wertungsdaten und Abschlussvalidierung.
- Fehlende historische Informationen nicht erfinden; die jeweils erforderlichen
  Daten, Zeitsemantik und Import-/Exportregeln pro Modul prüfen.

### Allgemeine Statistik (M, 2–4 Tage)

- [ ] Erste Auswertungen pro Spiel und Spielgruppe, optional mit Zeitraumfilter.
- Partienanzahl, Gesamt-/Durchschnittsdauer, Siege, Gewinnquote, durchschnittliche
  Platzierungen und vergleichbare Punkte.
- Kooperative und kompetitive Ergebnisse getrennt auswerten; fehlende historische
  Informationen nicht als Nullwerte, Niederlagen oder Plätze interpretieren.
- Spielspezifische Auswertungen (z. B. Zoopläne, Start-Corporations,
  Spielpläne, Generationen, Rundenverläufe) erst in späteren Ausbaustufen.
  Für TFM insbesondere Generationenanzahl/-dauer, Plan, Start-Corporation,
  Spielerzahl und Ergebnisse auswerten, soweit historisch erfasst.

### Arche Nova – bessere Fotoerkennung (zwei Ausbaustufen)

Produktziel: weniger falsche Vorschläge und weniger manuelle Korrekturen bei der
Ergebniserfassung. Die bestehende assistierte Bestätigung bleibt erhalten.

#### Phase 1: Vergleich auf neuen echten Partien (M, 1–3 Tage)

- [ ] Die beiden noch konkret festzulegenden Erkennungsverfahren auf den rund
  zehn neu gesammelten Beispielpartien mit 2–4 Spielern unverändert vergleichen.
- Ground Truth prüfen; Genauigkeit nach Farbe und Wertungsleiste, falsche
  High-Confidence-Werte und notwendige Korrekturen pro Partie vergleichen.
- Unabhängige neue Daten nach Möglichkeit für eine faire Bewertung zurückhalten.
- Erst anhand der gemessenen Verbesserung entscheiden, ob die bisherige
  freigegebene Erkennung durch ein anderes Verfahren ersetzt werden soll.

#### Phase 2: KI-gestützte Erkennung (L–XL, 3–10+ Tage; experimentell)

- [ ] Nach Phase 1 untersuchen, ob KI-gestützte Erkennung die Ergebnisse
  weiter verbessert und die Anzahl notwendiger Korrekturen verringert.
- Erfolg anhand unabhängiger Testdaten und tatsächlicher Nutzervorteile bewerten.
- Kein festgelegtes Erkennungsverfahren; Produktentscheidung erst nach dem Vergleich.

### Slay the Spire – The Board Game (L–XL, 5–10 Tage)

- [ ] Integriertes kooperatives Spielmodul mit Charakteren, Akt-/Run-Fortschritt,
  Schwierigkeitsgrad, Partieausgang und Spieldauer.
- [ ] Langfristigen Fortschritt, Achievements und Freischaltungen gemäß Regelheft
  erfassen und auswerten.
- Offen: Fortschritt pro Gruppe oder spielweit; gegebenenfalls konfigurierbar.
  Regelheft und tatsächliche Fortschrittsregeln vor Modellentscheidung prüfen.
- Keine vollständige digitale Umsetzung der Spielmechaniken.

### Partienfotos (M, 1–2 Tage; optional)

- [ ] Erinnerungsfoto optional an eine Partie anhängen und in der Historie anzeigen.
- Getrennt von Arche-Nova-CV-Samples verwalten.
- Vor Umsetzung Bildanzahl, Speicherbedarf, Löschung sowie Backup-/Transferumfang
  klären.

### Umgang mit entfernten Spielmodulen (Größe offen)

- [ ] Produktverhalten für lokal vorhandene Daten eines später entfernten
  Spielmoduls festlegen, insbesondere wie Nutzer deren Historie erreichen,
  navigieren und welche Aktionen weiterhin verfügbar sind.
- Separates zukünftiges Produktvorhaben; keine Umsetzung im laufenden
  Refactoring vorwegnehmen. Umfang und Priorität sind noch offen.

### Spielerzeit und laufende Verwaltungsphasen (Größe offen)

- [ ] Allgemeine optionale Spielerzeitmessung: nächster Spieler und gemeinsame
  Verwaltungszeit ohne Spielerzuordnung; tatsächliche Pausen zählen weiterhin
  nicht zur Netto-Spielzeit.
- Vorhandene vorbereitende Verwaltungszeit nutzen und um laufende Phasen
  ergänzen. Allgemeines Zeit-/Persistenz- und Transfermodell sowie gemeinsame
  Darstellung und Spielerzeitstatistik bei Beauftragung bedarfsgerecht erweitern.
  Automatische Spielerwechsel nur bei konkretem Spielbedarf. Fachliche Regeln
  für unterschiedliche Spielmechaniken und unvollständig erfasste Zeiten
  vorab klären.

## Bewusst nicht eingeplant
- Echte Cloud-Synchronisation zwischen Geräten oder Benutzern.
- Weitere Nice-to-haves bleiben bis zu einer ausdrücklichen Priorisierung Ideen.
