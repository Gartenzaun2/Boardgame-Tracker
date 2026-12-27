# Terraforming Mars – Import / Export

## 1. Geltungsbereich

Ergänzung zu [IMPORT_EXPORT.md](../../IMPORT_EXPORT.md). TFM verwendet das
allgemeine `.bgt`-Envelope (aktueller Export: FormatVersion 3) mit eigenem,
initialen Spielschema für `terraforming-mars`:

```text
schemaVersion = 1
```

TFM akzeptiert Schema 1; keine anderen TFM-Schemaversionen. Allgemeine
Envelope-Normalisierung älterer Formatversionen erfolgt vor der Spielvalidierung
nach den bestehenden Regeln. Andere Spielschemas bleiben unverändert.

## 2. `Game.data`

```text
plans: [{ id, userName, isArchived }]
corporations: [{ id, userName, isArchived }]
```

Enthält ausschließlich die vom Export tatsächlich ausgewählter Sessions
benötigten eigenen Plan- und Corporation-Referenzen. `id` ist eine nichtleere
GUID, `userName` ein erforderlicher gültiger Nutzername, `isArchived` boolesch.
Beide Arrays sind erforderlich, gegebenenfalls leer. Built-in-Inhalte werden
nicht in diese Arrays kopiert; ihr Katalog wird über feste IDs aufgelöst. Keine
mitgelieferten Sprachnamen/-varianten oder offiziellen Metadaten übertragen.
Ein aktiver Planpool ist eine lokale Preference, kein Game-Payload.

## 3. `GameSession.data`

```text
planId: string | null
captureCorporations: bool | null
captureGenerations: bool | null
drafting: bool | null
generationDurationTicks: [long, ...] | null
players: [{
  playerId,
  color,
  corporationId,
  points
}]
```

Alle Felder erforderlich; nullable Werte werden explizit als JSON `null`
geschrieben. `planId` und `corporationId` referenzieren eine feste offizielle
`kebab-case`-ID oder die GUID eines Nutzerinhalts als String gemäß
[DATA_MODEL.md](DATA_MODEL.md#2-spielmaterial). Exportiert wird die kanonische
Schreibweise der Identität (GUIDs standardmäßig im `D`-Format). Als GUID
verwendete eigene Referenzen werden beim Import als GUID-Identität verglichen,
nicht über abweichende Textschreibweisen. Offizielle IDs müssen dem Katalog
entsprechen und sind keine GUIDs. `playerId` ist die allgemeine Player-GUID.
`points` ist eine erforderliche ganze Zahl; `color` der numerische gemeinsame
`PlayerColor`-Wert oder `null` für unbekannte historische Farbe.

Die drei Flags beschreiben die beim Start wirksame Konfiguration, bei
historischen Daten gegebenenfalls explizit unbekannt. `generationDurationTicks`
listet bei erfassten Generationen in chronologischer Reihenfolge je Generation
100-ns-Ticks; keine zusätzliche Nummer notwendig, der Index bestimmt G1..Gn.
Bei deaktivierter oder unbekannter Generationserfassung ist der Wert `null`
(die Flags unterscheiden beide Fälle). Eine getrackte abgeschlossene Partie hat
mindestens eine Dauer, auch `0` Ticks ist ein legitimer bekannter Wert.

Allgemeine Order, Placement, Zeiten und Stammdaten bleiben im Envelope.
Historische Sessionfarben werden in die gemeinsame historische Farbzuordnung
übernommen, nicht als lokaler Gruppen-/Spieldefault. Materialsprach-Preference,
auswählbarer Planpool, aktuelle Tracking-Settings, Vorbereitungsentwurf,
Live-Anzeige und laufender Fortschrittsschutz werden nicht exportiert.

## 4. Fachvalidierung

Zusätzlich zur allgemeinen Envelope- und Domainvalidierung:

- Schema 1 beschreibt Mehrspielerpartien mit 2–5 menschlichen Spielern,
  keine Solo- oder Automa-Ergebnisform.
- Plan-/Corporation-Identitäten sind typgerecht, gültig und auflösbar: offizielle
  IDs im verifizierten Built-in-Katalog, eigene GUIDs im jeweiligen `Game.data`-Array.
  Eigene Referenzdatensätze je Typ eindeutig, mit gültigem nichtleerem Namen.
  Nicht bekannte offizielle Identitäten werden nicht still entfernt oder in
  Nutzerinhalte umgedeutet; nicht unterstützter oder unauflösbarer Katalogzustand
  führt zur Ablehnung der Datei. Archivierte Referenzen sind historisch zulässig.
- `players` entspricht exakt der allgemeinen Session-Player-Menge und enthält
  die benötigten Punkte. Farben sind bei vorhandenem Wert gültige TFM-Farben,
  innerhalb der Session eindeutig. Fehlende historische Daten nicht ergänzen.
- Erfassungsstatus, Plan-/Corporation-Referenzen und historische Fehlwerte bilden
  eine konsistente Kombination gemäß den
  [Erfassungsinvarianten](DATA_MODEL.md#erfassungsinvarianten). Bei erfassten
  Corporations für jeden Spieler eine ID; bei deaktivierter Erfassung keine.
  Keine unzulässigen Corp-Duplikate zwischen Spielern. Bei unbekannter Erfassung
  bekannte vorhandene Referenzen validieren und erhalten, unbekannte `null` lassen.
- Für `captureGenerations = true`: wirksames Drafting gesetzt, vollständige Order,
  bekannte Verwaltungszeit, mindestens eine abgeschlossene Dauer; alle Dauerwerte
  nichtnegativ und die Summe exakt gleich `(endedAt - startedAt).Ticks - pausedDurationTicks - administrationDurationTicks`.
  Gültigen Integer-/Summenbereich prüfen. Bei `false`: kein Dauerarray, Drafting
  `false`; bei `null`: kein Dauerarray, Drafting `null`.
- Gesamtpunkte und Placements erfüllen den
  [TFM-Abschlussvertrag](DATA_MODEL.md#6-wertung-korrektur-und-referenzschutz)
  einschließlich der zulässigen Platzierung in punktgleichen Blöcken.
  Vollständigkeit historischer Angaben nicht anhand aktueller Settings,
  Planaktivierung oder aktuell zulässiger Gruppen-Spiel-Zuordnung verlangen.

Ungültige Eingaben verändern keine produktiven Daten.

## 5. Referenzexport, Matching, Preview und Commit

Export nur der eigenen Inhalte, die auf die tatsächlich ausgewählten Sessions
referenziert werden. Die eingegebenen eigenen Namen und Archivzustände werden
transportiert. Keine Gruppen-Farbdefaults, nicht benötigten Katalogzeilen
oder Katalogaktivierungsfelder. Historische Built-in-IDs bleiben auch dann gültig,
wenn der betreffende Plan lokal nicht mehr für neue Partien aktiviert ist.

Matching eigener Inhalte **je Referenztyp ausschließlich über GUID**, kein
Namensmatching:

```text
Gleiche GUID und gleicher Typ -> vorhandener lokaler Nutzerinhalt
Sonst                        -> neuer Nutzerinhalt mit importierter GUID
```

Bei vorhandener GUID gewinnen lokale Name-/Archivdaten. Neue Einträge übernehmen
importierte GUID, Namen und Archivstatus. Neu importierte eigene Pläne folgen
der lokalen Standardaktivierung; archivierte Pläne bleiben nicht auswählbar.
Keine Übertragung lokaler Planaktivierungspräferenzen. Ein identischer Name ist kein Matchingmerkmal.

Allgemeines Dependency-Pruning entfernt von bereits lokal vorhandenen Sessions
exklusiv benötigte Modulreferenzen. Preview meldet benötigte eigene Pläne und
Corporations jeweils als vorhanden/neu. Relevanten lokalen Referenzzustand
(Matchingidentität, Nutzername, Archivstatus sowie benötigte Katalogreferenzen)
für den Snapshot berücksichtigen; bei Änderung zwischen Analyze und Commit
muss gemäß allgemeiner Regel erneut analysiert werden. Neue Nutzerinhalte und
Sessions werden innerhalb derselben Importtransaktion persistiert. Keine
überschriebenen bestehenden Sessions, keine implizite Zuordnung bereits lokaler
Gruppen zum Spiel.

## 6. Historische Altpartien

Dieses Schema kann tatsächliche historische TFM-Daten ohne Plan-, Corporation-
oder Generationsinformation aufnehmen. Fehlende Order, Farben und Verwaltungszeit
entsprechen den allgemeinen Unknown-Verträgen; vorhandene Daten bleiben erhalten.
Keine künstliche Plan-/Beginner-Vorbelegung oder Rekonstruktion fehlender Werte.

Der reguläre History-Transfer konvertiert keine bestehenden ManualGames-Sessions.
Bereits bekannte Session-IDs werden spielübergreifend übersprungen; Import
überschreibt oder löscht keine Partien. Eine einmalige Übernahme existierender
manueller TFM-Partien bedarf separater formatkonformer Export-/Importdateien und
bewusster Abstimmung außerhalb des allgemeinen Importablaufs.
