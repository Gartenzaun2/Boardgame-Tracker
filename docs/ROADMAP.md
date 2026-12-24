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

### 1. Allgemeine Partievorbereitung und Verwaltungszeit (L, 3–6,5 Tage)

- [ ] Über alle Spiele gleiche kompakte Vorbereitung, startbare Zeitmessung vor
  Partiestart, Verwaltungszeit in Ergebnis und History-Transfer.
- [ ] Gemeinsame Spielerkopf-/Farbwahl-, Reihenfolge-, Aktions- und
  Ergebnisdarstellung; konsistentes Dauerformat und Capsule in der Live-Anzeige.
- Beschlossenes Soll: [Produktverhalten](PRODUCT_SPEC.md),
  [Datenmodell](DATA_MODEL.md), [Architektur](ARCHITECTURE.md),
  [Wireframes](UI_WIREFRAME.md), [Gestaltung](UI_DESIGN_GUIDE.md) und
  [Transfer](IMPORT_EXPORT.md).
- Zunächst mit beiden vorhandenen Spielmodulen umsetzen und verifizieren;
  Voraussetzung für das folgende TFM-Arbeitspaket.

### 2. Terraforming Mars (M–L; Aufwand vor Umsetzung neu bewerten)

- [ ] Eigenständiges integriertes Spiel mit Vorbereitung, laufender Partie,
  Wertung, Ergebnis, Historie und Transfer auf Basis der allgemeinen Erweiterungen.
- Spielplan pro Partie verpflichtend bei neuen Partien; vollständiger offizieller
  englischer Katalog, einzeln aktivierbare Pläne, standardmäßig reguläre für vier
  Spieler geeignete Pläne mit neun Ozeanen. Benutzerdefinierte Fanmade-Pläne
  ergänzbar. Aktivierte Pläne manuell auswählen oder gleichwahrscheinlich losen
  (**Plan losen** in gemeinsamer Aktionszeile; Auswahl darunter).
- Konzerne (Corporations) und Generationserfassung unabhängig konfigurierbar,
  standardmäßig an. Drafting separat aktivierbar bei Generationstracking,
  standardmäßig an. Bei aktivierter Konzernerfassung muss jeder Spieler vor
  Start eine gültige Corporation gewählt haben. Schnelle Suche ab dem ersten
  Zeichen, Namensanfang bevorzugen, Vorschläge antippen; Mehrfachwahl nur bei
  fachlich zulässigen Einträgen. Vollständigen offiziellen Katalog einschließlich
  Erweiterungen/Promos plus benutzerdefinierte Corporations unterstützen.
- Offizielle Kataloge sprachneutral referenzieren (bei Corporations stabile
  TFM-ID); Anzeige/Suche nach Materialsprache, Englisch zunächst als Default.
  Built-in-Namen nicht redundant in SQLite speichern; benutzerdefinierte Namen
  ohne Übersetzungen. Mit dem zweiten konkreten Anwendungsfall die bestehende
  Content-Verarbeitung (Namensauflösung, Sprachfallback, Nutzerinhalte und
  Transfer) prüfen und bedarfsgerecht gemeinsam nutzen, ohne generische Engine
  auf Vorrat. Katalogquelle, stabile IDs, Vollständigkeit und Nutzungsrechte vor
  Übernahme verifizieren.
- Startreihenfolge und Farben gemeinsam erfassen. Generation 1 beginnt mit
  historischem Startspieler ohne Initial-Draft. Startspieler rotiert zyklisch
  entlang der Sitzreihenfolge; gerade Generationen Draft im Uhrzeigersinn,
  ungerade ab G3 gegen Uhrzeigersinn. Aus Generation und Sitzreihenfolge
  berechnete geschlossene Namenskette ab Startspieler; bei G1 oder deaktiviertem
  Draft nur Startspieler. Keine zusätzliche Spielreihenfolgen-Zeile.
- Je Generationswechsel die Netto-Dauer speichern, Verwaltungszeit separat;
  letzte Generation bei Spielende abschließen. Gemeinsamer fünfsekündiger
  Prellschutz für App und Live-Anzeige; sichtbarer Countdown soweit tragfähig.
  App-only Korrektur des letzten Generationswechsels (Dauer der irrtümlich
  begonnenen Generation zur vorigen addieren; Gesamtzeit unverändert), in G1
  deaktiviert. Keine manuelle Bearbeitung einzelner Generationszeiten. Aktionen
  auch bei pausierter Zeitmessung möglich.
- Laufende Partie: Generation fett/marsrot (Theme-konform), daneben kleine
  aktuelle Generationsdauer, rechts kompakter destruktiv gestalteter
  Zurück-IconButton und **Nächste Generation**; darunter Draftkette/Startspieler.
  Spielerkarte mit Corporation; Spielplan als Partieinformation.
- Live-Anzeige: bei Generationstracking G3 o. ä. kleiner als die Gesamtzeit,
  fett/rötlich links daneben; dritte Informationszeile neben dem unveränderten
  Logo für Draftkette/Startspieler; zweite Funktionsleistenaktion für
  Generationswechsel mit gemeinsamem Prellschutz. Keine Korrektur und keine
  Generationsdauer im Widget. Dynamic Island bei geeignetem Platz ergänzen.
- Endwertung ausschließlich Gesamtpunkte pro Spieler; bestehende automatische
  Platzierung und Gleichstandsauflösung, optionaler Hinweis auf Megacredits,
  geteilte Plätze möglich. Keine detaillierten Wertungskategorien.
- Ergebnis: gemeinsame Kapseln mit Corporation, Spielplan; chronologische
  Generationsdauer-Balken in einheitlichem Maßstab, Verwaltungszeit im selben
  Zeitblock, unbekannte historische Angaben ausblenden. Historische Korrektur
  nur Gesamtpunkte und daraus folgende Plätze/Gleichstände.
- Transfer einschließlich eigener Katalogeinträge und Zeitdaten; Archivierung und Umbenennung von Nutzerinhalten wahren historische IDs und Referenzen; bei historischen
  Partien unbekannte Spielpläne, Corporations und Generationsdaten zulassen.
  Bestehende zwei manuelle TFM-Partien einmalig über formatkonforme Importdateien
  übernehmen, ohne Doppelbestand; vorhandene ID- und Gruppenmatchingregeln
  beachten. Keine allgemeine Konvertierungs- oder Nacherfassungsoberfläche.
- Spätere Auswertungen: Anzahl und Dauer der Generationen, Spielpläne,
  Corporations, Spielerzahl und Ergebnisse.
- Kein Ressourcen-/Produktions-/Projektkarten-Tracking, keine Preludes,
  kein digitaler Spielplan. Offen vor Umsetzung: offizieller Katalogumfang
  einschließlich Erweiterungen, konkrete Standardpläne, Solo-Unterstützung
  und endgültige Regelauslegung anhand offizieller Spielregeln.

### 3. Kleinere Verbesserungen

#### Partienotizen (S, 0,5–1 Tag)

- [ ] Optionalen freien Kommentar zu einer Partie erfassen und in deren Ergebnis
  bzw. Historie anzeigen.
- Auch abgeschlossene Partien sollen Notizen ergänzen oder ändern können.
- Historientransfer berücksichtigen. Fotos sind ein separates optionales Feature.

### 4. Live-Spielanzeige / Sperrbildschirm (M–L, 2–5 Tage)

- [x] Gemeinsame Auswahl, Freigaben, Präsentation und Erweiterungspunkte für alle Spiele.
- [x] iOS-Standardanzeige für Sperrbildschirm und Dynamic Island mit Pause,
  Fortsetzen, Direkteinstieg und den drei Aktivierungsebenen implementiert.
  Offene technische Nachweise stehen in [TODO.md](TODO.md).
- [ ] Natives Android-Pendant an dieselben Verträge und Bedienelemente anbinden.
- [ ] Weitere Bausteine und individuelle Renderer bei konkretem Spielbedarf
  ergänzen; die TFM-Erweiterung gehört zum TFM-Arbeitspaket.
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
