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

### 1. Kleinere Verbesserungen

#### Arche Nova – Spezialkartenansicht während der Wertung (XS–S, 0,5–1 Tag)

- [ ] Bereits hinzugefügte Spezialkarten während der Ergebniserfassung mit
  derselben Kacheldarstellung (Name und Symbole) wie im Ergebnisscreen anzeigen,
  statt nur deren Anzahl darzustellen.
- Bestehende Hinzufügen-/Entfernen-Aktionen und Wertungslogik erhalten.

#### Partien pausieren (S, 0,5–1,5 Tage)

- [ ] Spielübergreifende Pause-/Fortsetzen-Aktion für laufende Partien.
- Pausen von der tatsächlichen Spielzeit ausschließen; Pause nach App-Neustart
  erhalten, wiederholte Pausen unterstützen.
- Vorerst ausschließlich Zeitmessung pausieren, nicht die Spielbedienung sperren.
- Tatsächliche Spielzeit auch in Historie und Transfer berücksichtigen.

#### Partienotizen (S, 0,5–1 Tag)

- [ ] Optionalen freien Kommentar zu einer Partie erfassen und in deren Ergebnis
  bzw. Historie anzeigen.
- Auch abgeschlossene Partien sollen Notizen ergänzen oder ändern können.
- Historientransfer berücksichtigen. Fotos sind ein separates optionales Feature.

### 2. Sperrbildschirm / Live Activities (M–L, 2–5 Tage)

- [ ] Laufende Partie und Spielzeit außerhalb der App anzeigen.
- [ ] Pause/Fortsetzen und Einstieg in die zugehörige Partie ermöglichen.
- Zunächst allgemeine Funktionen; spielabhängige Inhalte und Aktionen bei Bedarf
  mit dem jeweiligen Spielmodul ergänzen (insbesondere Terraforming Mars).
- Offen: konkrete iOS-Integration, Android-Pendant und Auswahl bei mehreren
  gleichzeitig offenen Partien.
- Abhängigkeit: Pause-Funktion.

### 3. Terraforming Mars (M–L, 3–5 Tage)

- [ ] Terraforming Mars als integriertes Spiel mit Vorbereitung, laufender Partie,
  Wertung, Ergebnis, Historie und Transfer unterstützen.
- In der Vorbereitung verwendeten Spielplan, Konzern pro Spieler, Farben und
  Startreihenfolge erfassen; Drafting berücksichtigen. Preludes und Erweiterungen
  nur bei tatsächlich gewünschtem Umfang ergänzen.
- [ ] Aktuelle Generation, deren Startspieler und Draft-Reihenfolge anzeigen.
  Die Draft-Reihenfolge als einfache zyklische Namenskette darstellen
  (z. B. A → B → C → D → A), geeignet auch für kleine Widget-Ansichten.
- [ ] Mit einem Klick die Generation abschließen, ihre Dauer erfassen und
  die nächste Generation mit korrektem Startspieler und Draft-Richtung anzeigen.
  Regeln anhand des unterstützten Spielumfangs validieren; eine Korrekturmöglichkeit
  für fehlerhafte Generationswechsel prüfen.
- Endwertung: Terraformwert, Meilensteine, Auszeichnungen, Spielplan- und
  Kartenpunkte erfassen; Gesamtpunkte und Platzierungen ermitteln.
- [ ] Live Activity um Generationsanzeige und Generationswechsel ergänzen;
  Startspieler und Draft-Reihenfolge bei geeignetem Platz anzeigen.
- Spätere Auswertungen: Anzahl und Dauer der Generationen, Spielpläne,
  Konzerne, Spielerzahl und Ergebnisse.
- Kein digitaler Spielplan mit einzelnen Plättchen, keine laufende Ressourcen-,
  Produktions- oder Projektkartenerfassung im ersten Umfang.
- Offen: unterstützte Spielpläne/Erweiterungen, Konzern-/Prelude-Katalog und
  konkrete Draft-/Generationsregeln einschließlich Pausenbehandlung.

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
- Spielspezifische Auswertungen (z. B. Zoopläne, Konzerne, Generationen,
  Rundenverläufe) erst in späteren Ausbaustufen.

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

## Bewusst nicht eingeplant

- Allgemeine Zug-/Rundentimer; bei konkretem Spielbedarf gesondert bewerten.
- Echte Cloud-Synchronisation zwischen Geräten oder Benutzern.
- Weitere Nice-to-haves bleiben bis zu einer ausdrücklichen Priorisierung Ideen.
