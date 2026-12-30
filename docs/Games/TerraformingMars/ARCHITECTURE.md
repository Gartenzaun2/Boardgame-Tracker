# Terraforming Mars – Architektur

## 1. Modul und Composition

[Modulkürzel](../../CODE_GUIDELINES.md) `tfm`, etwa `tfmSessionPlayer` für
`TerraformingMarsGameSessionPlayer`.

Ergänzung zu [ARCHITECTURE.md](../../ARCHITECTURE.md). TFM liegt in Core,
Application und App unter `Games/TerraformingMars/`. Der Registrierungseinstieg
`AddTerraformingMars()` bindet Spielmetadaten, Initialisierung, Navigation/Resume,
Settings, History-Transfer und Live-Erweiterung an die gemeinsamen Verträge an.
Kein direkter Zugriff auf ein anderes Spielmodul. Das Modul registriert seine
Routen und den Session-Navigationshandler; ViewModels nutzen den gemeinsamen
Navigationsvertrag. Keine konkreten TFM-Typen oder Key-Switches im Host.

Die spielbezogenen Session- und Teilnehmerdaten ergänzen die allgemeinen Entities
per Composition. Modul-Navigationen und EF-Konfiguration liegen im Spielmodul.
Die aktuellen allgemeinen Entity-basierten Datenverträge und gezielten Ladestrategien
(Abschnitte 3, 6 und 7 der allgemeinen Architektur) gelten unverändert, auch bei
Start, Resume, Ergebnissen und Katalogverwaltung. Keine redundanten DTOs/Read Models
oder zusätzliche ID-Auflösung bereits verfügbarer Entities.

## 2. Zusammenhängende Fachoperationen

- **Vorbereitung und Start:** Nicht persistierter Entwurf. Die gültigen, wirksamen
  Tracking-/Katalog-/Order-/Farbvoraussetzungen innerhalb der Starttransaktion
  erneut prüfen und mit gemeinsamem Zeit-/Defaultzustand übernehmen. Der Startauftrag
  enthält die typisierten IDs. Der Use Case lädt den gewählten Plan und bei
  aktiver Erfassung die gewählten Corporations mit Tracking. Der neue Sessionzusatz
  übernimmt Partie und Plan. Jeder Teilnehmer erhält seinen Zusatz mit der gewählten
  Corporation oder ohne Referenz. So bleiben bestehende Katalog- und Nutzerzeilen
  beim Hinzufügen des Graphen erhalten. Nach
  erfolgreichem Write bei Navigationsfehler keine zweite Speicherung oder erneute
  Zeitübernahme; den Navigationsübergang erneut versuchen.
- **Running:** Generation, aktuelle Dauer, Startspieler und Draftkette aus kanonischem
  Zeit- und Fortschrittszustand ableiten. Advance, Korrektur und Partiende prüfen
  den aktuellen Zustand und aktualisieren ihn atomar; Resume rekonstruiert ihn aus
  Datenbank und gemeinsamer Uhr. Kein In-Memory-Zähler als Wahrheit, kein
  Neuaufbau unveränderter Spielerlisten bei Zeit-/Fortschrittsänderungen.
- **Scoring und Ergebnis:** Übergang Running → Scoring einschließlich letzter
  Generationsdauer, Endzeit und Vereinbarung der gemeinsamen Pausensemantik in
  derselben Transaktion. Wiederholte oder veraltete Endaktion schreibt kein weiteres
  Segment. Regulärer Abschluss und Completed-Korrektur sind getrennte Schreibpfade;
  gemeinsam benötigte Ergebnisbereitstellung bleibt lesend. Vorhandene
  Platzierungs-/Gleichstandsmechanismen und UI-Komponenten für den konkreten
  gemeinsamen Fachbedarf wiederverwenden, ohne Abhängigkeit von einem Fremdmodul.
- **Content und Settings:** Katalog, Nutzerinhalte und lokale Auswahlpräferenzen
  vom historischen Partiezustand getrennt halten; Katalog-/Eindeutigkeitsregeln
  im TFM-Modul.

Fach- und Persistenzverträge: [PRODUCT_SPEC.md](PRODUCT_SPEC.md) und
[DATA_MODEL.md](DATA_MODEL.md).
Das Modul ergänzt das gemeinsame EF-Modell um seine Tabellen. Der
`TerraformingMarsReferenceDataSeeder` gleicht die Spielmetadaten ab und
ergänzt fehlende Plan- und Corporation-Schlüssel getrennt. EF verwendet pro
ID-Typ denselben Value Converter für Primär- und Fremdschlüssel. SQLite-Upgrades
sind in [SETUP.md](../../../SETUP.md#unterstützter-entwicklungsstand) beschrieben.

## 3. Game Content

Offizielle Kataloge als eingebettete modul-eigene Ressourcen (`Content/content.json`)
bereitstellen, ohne Laufzeitabhängigkeit von Webseiten oder einer Live-API.
Englisch (`en`) ist die einzige initiale und Default-Materialsprache. Identitätsregeln und benötigte Metadaten
stehen im [Datenmodell](DATA_MODEL.md#2-spielmaterial).

TFM ist der zweite konkrete Content-Anwendungsfall. Gemeinsame, tatsächlich
benötigte Sprach-/Namensauflösung, Katalogmechanismen, Preferences und
Transferbestandteile gemäß [Game Content](../../ARCHITECTURE.md#game-content)
eng begrenzt wiederverwenden. Vorhandene Content-Resolver anhand dieses realen
Bedarfs von konkreten Spieltypen entkoppeln; TFM verwendet keine
Arche-Nova-internen Typen. Keine generische Content-Engine, keine Vereinheitlichung
von Content-Tabellen oder Fremdmodul-Migration allein aus Symmetrie.
Ein gemeinsames Persistenzmodell nur bei konkretem belegbaren Nutzen und sicherem
Erhalt bestehender Daten. Modul-Kataloge, Referenzprüfung, fachliche Metadaten und
Erfassungsregeln bleiben spielabhängig.

Der gemeinsame `GameContentCatalog` prüft die Sprachmetadaten und löst Namen
auf. `TerraformingMarsCatalog` verwaltet die typbezogenen Schlüssel und
Mehrfachvergaben. Die lokalen Einstellungen bleiben getrennt von den
Materialzeilen. TFM nutzt die [gemeinsame kompetitive Wertung](../../ARCHITECTURE.md#kompetitive-wertung)
mit absteigender Punktzahl und frei auflösbaren Gleichstandsblöcken.

Der initiale Namenskatalog ist im [Datenmodell](DATA_MODEL.md#2-spielmaterial)
festgelegt. Er enthält ausschließlich sachliche Identifikationsdaten mit eigenen
IDs und eigener Katalogstruktur. Eine gesonderte Verlagsfreigabe oder erneute
Quellenrecherche ist für diesen festgelegten Umfang nicht erforderlich.
Keine Übernahme fremder Datenbankstrukturen, Spielcodes, Kartenbilder,
Regeltexte oder Spiellogos. Für geschützte Assets und Abhängigkeiten gilt
weiterhin die [Lizenzpolicy](../../THIRD_PARTY_LICENSE_POLICY.md).
Die App darf keine offizielle Autorisierung durch den Verlag suggerieren.

## 4. Live-Spielanzeige und konkurrierende Aktionen

Das TFM-Modul liefert Generation, Statusfarbe, Draftkette bzw. Startspieler,
Aktionsbeschriftung, Fortschrittsrevision und Ende der Realzeit-Sperrfrist.
Native Darstellung und Aktionsweiterleitung erfolgen über die
[gemeinsamen Live-Verträge](../../ARCHITECTURE.md#live-spielanzeige); gemeinsame
Bausteine nur um tatsächlich benötigte Darstellungsvarianten ergänzen. Keine
zusätzliche Android-Implementierung für TFM erforderlich; gemeinsame Plattform-
und Fallback-Verträge bleiben erhalten.

App-Command und native Aktion rufen dieselbe fachliche Advance-Operation auf,
unabhängig von einer geöffneten MAUI-Seite. Prüfung von Sessionidentität,
Running/Tracking, erwartetem Fortschrittszustand und Realzeit-Sperrfrist sowie
Änderung des persistierten Zustands sind atomar gegen konkurrierende Aktionen
zu sichern. Ein Revisionstoken oder gleichwertiger dauerhafter Konkurrenzvertrag
unterscheidet auch den Zustand nach Korrektur und erneutem Wechsel (ABA). Pause,
Fortsetzen, Rückkorrektur, Partieende und Verwerfen folgen den gemeinsamen bzw.
TFM-fachlichen Voraussetzungen. Ungültige, verspätete oder doppelte Aktionen
ändern keine Zeit- oder Fortschrittsdaten.

Anzeige nach akzeptierter Zustandsänderung aus kanonischem Zustand aktualisieren.
Gültige Sperre auch nach Neustart wahren; reine UI-Aktualisierung nach Ablauf der
Sperrfrist ist keine fachliche Aktion. Die laufende Seite berechnet die verbleibenden Sekunden
aus der gespeicherten Frist beim Aktualisieren der Anzeige. Dafür entstehen
keine DB-Schreibvorgänge oder Hintergrundtimer. ActivityKit bietet keine
verlässliche sekundengenaue Aktualisierung der Schaltfläche. Der native Intent
prüft die Frist beim Tap. Der fachliche Schutz bleibt verbindlich. Fehler der nativen Anzeige
dürfen die Bedienbarkeit der Partie nicht beeinträchtigen.

## 5. History-Transfer

Die Modulimplementierungen für Schema und Persistenz nutzen die vorhandene
allgemeine Snapshot-, Preview-, Matching- und Commit-Pipeline. TFM verarbeitet nur
seine Referenzen und Sessionfelder; keine neue globale Matching-Engine.
Die JSON-Verträge behalten ihre Stringreferenzen. Beim Einlesen werden sie vor
Auswahlprüfung und Matching typisiert. Die historischen Factories übernehmen
die bereits zugeordneten Session- und Spieler-IDs und optionale Material-IDs,
ohne dafür vollständige Graphen zu laden. Der konkrete Vertrag steht in [IMPORT_EXPORT.md](IMPORT_EXPORT.md).
