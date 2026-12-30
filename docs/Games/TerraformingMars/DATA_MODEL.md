# Terraforming Mars – Datenmodell

## 1. Ownership und Spielmetadaten

Ergänzung zu [DATA_MODEL.md](../../DATA_MODEL.md). Das Modul verwendet gemeinsame
Game-, GameSession- und GameSessionPlayer-Entitäten, Zeitdaten, Farbe,
Reihenfolge, Einzelpunkte und Platzierung. Composition mit demselben PK/FK;
Entity-Identität, Navigationen, Ladeumfang und Constraints folgen den allgemeinen Regeln.

Feste Metadaten des integrierten Spiels:

```text
Game.Key = terraforming-mars
Name = Terraforming Mars
BadgeText = TFM
MinPlayers = 2
MaxPlayers = 5
```

Für neue Partien ist die historische Startreihenfolge vollständig und jede der
Spielerfarben eindeutig. Erlaubte gemeinsame `PlayerColor`-Werte: `Red`, `Green`,
`Blue`, `Yellow`, `Black`; keine separate Farbdefinition. Bei historischen Importen
können Reihenfolge und Farben unbekannt sein, soweit die allgemeinen Invarianten
und die vorhandenen TFM-Daten dies zulassen.

## 2. Spielmaterial

### Identitäten

Offizielle Spielpläne und Corporations erhalten jeweils eine feste, einmalig aus
dem englischen Namen gebildete normalisierte ID in `kebab-case`, z. B.
`ecoline`, `beginner-corporation`, `terra-cimmeria`. Bei Katalogaufnahme wird die
Zuordnung dauerhaft festgeschrieben. IDs werden weder zur Laufzeit aus dem Namen
berechnet noch bei Namenskorrekturen, Übersetzung oder Umsortierung geändert.
Keine Abhängigkeit von externen Kartennummern oder Datenbank-IDs.

Benutzerdefinierte Pläne und Corporations erhalten GUIDs; ihre Namen sind
veränderliche Nutzerdaten. In einem gemeinsamen Referenzwert bzw. Stringformat
ist der GUID-Bereich für Nutzer-IDs reserviert (offizielle IDs sind keine GUIDs).
Plan- und Corporation-Identitäten sind typbezogen; eine Corp-ID kann nicht als
Planreferenz verwendet werden. Historische Referenzen bleiben bei Umbenennung,
Archivierung und Katalogpflege gültig. Keine lokalisierten Namenssnapshots.

| Plan-ID | Englischer Name |
|---|---|
| `tharsis` | Tharsis |
| `hellas` | Hellas |
| `elysium` | Elysium |
| `utopia-planitia` | Utopia Planitia |
| `terra-cimmeria` | Terra Cimmeria |
| `vastitas-borealis` | Vastitas Borealis |
| `amazonis-planitia` | Amazonis Planitia |

Der Built-in-Katalog definiert Identität, englischen Defaultnamen und bei
Corporations die fachliche Mehrfachvergaberegel. Nur Beginner Corporation ist
mehrfach vergebbar. Keine Kartenregeln oder Spielbilddaten. Die folgenden 48
Corporations bilden den verbindlichen initialen Katalog. IDs bleiben auch bei
späteren Namenskorrekturen unverändert.

| Corporation-ID | Englischer Name |
|---|---|
| `aphrodite` | Aphrodite |
| `arcadian-communities` | Arcadian Communities |
| `aridor` | Aridor |
| `arklight` | Arklight |
| `astrodrill` | AstroDrill |
| `beginner-corporation` | Beginner Corporation |
| `celestic` | Celestic |
| `cheung-shing-mars` | Cheung Shing MARS |
| `credicor` | CrediCor |
| `ecoline` | Ecoline |
| `ecotec` | EcoTec |
| `factorum` | Factorum |
| `helion` | Helion |
| `interplanetary-cinematics` | Interplanetary Cinematics |
| `inventrix` | Inventrix |
| `kuiper-cooperative` | Kuiper Cooperative |
| `lakefront-resorts` | Lakefront Resorts |
| `manutech` | Manutech |
| `mining-guild` | Mining Guild |
| `mons-insurance` | Mons Insurance |
| `morning-star-inc` | Morning Star Inc. |
| `nirgal-enterprises` | Nirgal Enterprises |
| `palladin-shipping` | Palladin Shipping |
| `pharmacy-union` | Pharmacy Union |
| `philares` | Philares |
| `phobolog` | PhoboLog |
| `point-luna` | Point Luna |
| `polyphemos` | Polyphemos |
| `poseidon` | Poseidon |
| `pristar` | Pristar |
| `recyclon` | Recyclon |
| `robinson-industries` | Robinson Industries |
| `sagitta-frontier-services` | Sagitta Frontier Services |
| `saturn-systems` | Saturn Systems |
| `septem-tribus` | Septem Tribus |
| `spire` | Spire |
| `splice` | Splice |
| `stormcraft-incorporated` | Stormcraft Incorporated |
| `teractor` | Teractor |
| `terralabs-research` | TerraLabs Research |
| `tharsis-republic` | Tharsis Republic |
| `thorgate` | ThorGate |
| `tycho-magnetics` | Tycho Magnetics |
| `united-nations-mars-initiative` | United Nations Mars Initiative |
| `utopia-invest` | Utopia Invest |
| `valley-trust` | Valley Trust |
| `viron` | Viron |
| `vitor` | Vitor |

Für die Content-Übernahme gelten die [Architekturvorgaben](ARCHITECTURE.md#3-game-content).

Eigene Inhalte speichern ID, getrimmten Nutzernamen (1–120 Zeichen, wie bei
Arche-Nova-Nutzercontent) und Archivstatus.
Eigene Corporations sind stets eindeutig innerhalb einer Partie. Bei eigenen
Plänen keine Ozeanzahl oder sonstigen Zusatzmetadaten. Namensauflösung und
Referenzvalidierung unterscheiden offizielle und eigene Inhalte. Built-in-Namen
nicht allein für Lokalisierung in SQLite spiegeln; erforderliche Referenz-IDs
dürfen als stabile Schlüssel abgebildet werden. Persistierte eigene Referenzen
und gegebenenfalls app-eigene Referenzzeilen werden durch passende relationale
Constraints geschützt; Katalogreferenzen müssen auch beim Start und Transfer
fachlich validiert werden. Referenzierte Nutzerinhalte nicht physisch entfernen.

| Entity | Primärschlüssel `Id` | Tabelle | Optionale Referenz |
|---|---|---|---|
| `TerraformingMarsPlan` | `TerraformingMarsPlanId` | `TerraformingMarsPlans` | `TerraformingMarsGameSession.PlanId` |
| `TerraformingMarsCorporation` | `TerraformingMarsCorporationId` | `TerraformingMarsCorporations` | `TerraformingMarsGameSessionPlayer.CorporationId` |

Jede Tabelle speichert den Schlüssel als `TEXT`, dazu `UserName` und
`IsArchived`. Offizielle Zeilen haben keinen Nutzernamen und sind nicht
archivierbar. Dieselbe GUID kann unabhängig in beiden Tabellen vorkommen.
Die unveränderlichen ID-Werttypen vergleichen GUIDs in kanonischer
`D`-Schreibweise. Ihr jeweiliger `default` ist kein gültiger Schlüssel.
Eine fehlende historische Referenz wird durch `null` ausgedrückt.

Die Navigationen `Plan` und `Corporation` führen jeweils direkt zur passenden
Entity. Je ein Index unterstützt die einfachen Fremdschlüssel. Beide Beziehungen
verwenden restriktives Löschen. Nur die Composition-Beziehungen kaskadieren.

### Lokale Settings und Aktivierung

Erfassungsvoreinstellungen, gewünschtes Drafting, Materialsprache und Aktivierung
von Plänen sind lokale Einstellungen, keine historischen Contentfelder. Der
Planpool schließt archivierte und nicht aktive Pläne aus. Startdefaults stehen in
[PRODUCT_SPEC.md](PRODUCT_SPEC.md#2-einstellungen-und-spielmaterial). Der für eine
Partie wirksame Erfassungszustand wird beim Start getrennt von diesen Preferences
persistiert.

## 3. Modulspezifischer Sessionzustand

Fachliches Schema (logische Felder und Beziehungen; konkrete Typ-/Tabellennamen
richten sich nach dem bestehenden Projektmodell):

```text
TerraformingMarsGameSession
- GameSessionId             PK/FK -> GameSession
- PlanId?                   Planidentität
- CaptureCorporations?      bool
- CaptureGenerations?       bool
- Drafting?                 bool (wirksames Drafting)
- Generations               geordnete abgeschlossene Dauersegmente
- Revision                  monotoner Fortschrittsstand
- LockedUntil?              Ende der realen Advance-Sperre

TerraformingMarsGameSessionPlayer
- GameSessionId
- PlayerId                  PK/FK -> GameSessionPlayer
- CorporationId?            genau eine optionale Start-Corporation

TerraformingMarsGeneration
- GameSessionId             FK -> TerraformingMarsGameSession
- Number                    positive, fortlaufende Nummer ab 1 (zusammengesetzter PK)
- Duration                  nichtnegative Netto-Tick-Dauer
```

Jeder Teilnehmerzusatz verweist über `SessionPlayer` auf den allgemeinen
Teilnehmer, auch wenn keine Corporation erfasst wurde. Der Partiezusatz
verweist über `GameSession` auf die gemeinsame Partie. Generationen gehören
ausschließlich zu Terraforming Mars. Der Sessionzusatz und seine
Teilnehmerdaten werden nach Bedarf gemeinsam mit den benötigten Referenzen
gezielt geladen, nicht als globale AutoInclude-Erweiterung aller Sessionabfragen.

### Erfassungsinvarianten

Neue Sessions besitzen PlanId, vollständig gesetzte Erfassungsflags, bekannte
`AdministrationDuration` (auch 0), vollständige Order und gültige eindeutige
Farben. Der Snapshot ist vom aktuellen Settingszustand unabhängig.

- `CaptureCorporations = true`: jeder Spieler genau eine gültige Corp-ID;
  Mehrfachvergaberegel pro Session beachten. Bei `false` alle Corp-IDs `null`.
- `CaptureGenerations = true`: `Drafting` ist `true` oder `false`, Generationen
  folgen Abschnitt 4. Bei `false`: keine Generationsdauern, `Drafting = false`.
- Historische Altimporte dürfen PlanId fehlen lassen und die Erfassungsflags
  explizit unbekannt (`null`) halten. Unbekannte Corporation-Erfassung erlaubt
  fehlende IDs; tatsächlich bekannte und gültige Einzelreferenzen werden erhalten.
  Unbekannte Generationserfassung hat keine Dauersegmente und `Drafting = null`.
  Behauptete bekannte Erfassung muss ihren vollständigen entsprechenden Vertrag
  erfüllen; unbekannt ist weder bewusst deaktiviert noch ein bekannter Nullwert.
- `SessionPlayer.Points` ist während Running/Scoring gegebenenfalls `null`, beim Completed für
  jeden Spieler gesetzt. `0` ist gültig. Keine zusätzliche Money- oder Sieger-Spalte.

## 4. Generationsdauer und Ableitungen

Gemeinsame `GameSessionTiming`-Zeitbasis verwenden. Nur Netto-Dauern
abgeschlossener Generationen in voller 100-ns-Tick-Präzision speichern;
keine separaten Starts, Pausenintervalle, Tick-Schreibvorgänge oder laufende Dauer.

```text
NettoSpielzeitOhneVerwaltung = NettoGesamtspielzeit - AdministrationDuration
LaufendeGenerationsdauer = NettoSpielzeitOhneVerwaltung - Summe(abgeschlossene Dauern)
LaufendeGeneration = Anzahl abgeschlossener Dauern + 1
```

Für `Running` mit Generationserfassung gilt `0 <= Summe <= NettoSpielzeitOhneVerwaltung`;
G1 hat zunächst keine abgeschlossenen Segmente. Bei `Scoring` und `Completed`
mit Generationserfassung ist mindestens eine Dauer gespeichert, einschließlich
letzter Generation, und die Summe entspricht exakt der Spielzeit ohne Verwaltung.
Dann ist die Generationszahl die Anzahl gespeicherter Segmente (ohne +1).
0 Ticks ist auch bei aufeinanderfolgenden Aktionen im pausierten Zustand eine
gültige bekannte Dauer. Negative Ergebnisse, Lücken oder unzulässige Summen
sind ungültig. Zeitdarstellung verändert gespeicherte Präzision nicht.

Advance hängt genau die ermittelte laufende Dauer an. Korrektur entfernt die
letzte gespeicherte Dauer, wodurch die laufende Dauer rechnerisch um diesen
Wert wächst; wiederholt bis G1. Die gemeinsame Gesamt- und Verwaltungsdauer
bleiben dadurch unverändert. Beim Übergang zu Scoring wird die letzte Dauer
atomar und genau einmal angehängt. Eine in Scoring fortgesetzte Wertung erzeugt
keine weitere Generation.

Startspieler bei Generation G und n Teilnehmern: Position `1 + ((G - 1) mod n)`
in der historischen Order. Die Draftkette folgt der Fachregel in
[PRODUCT_SPEC.md](PRODUCT_SPEC.md#startspieler-und-draft). Beispiel bei drei
Spielern A, B, C:

| G | Start | Draft (wenn wirksam) |
|---:|---|---|
| 1 | A | – |
| 2 | B | B → C → A → B |
| 3 | C | C → B → A → C |
| 4 | A | A → B → C → A |

Bei zwei Spielern ist die Kette in beiden Richtungen gleich. Aktuelle Generation,
laufende Dauer, Startspieler und Drafttext werden nicht redundant gespeichert.
Ohne erfasste Generationen keine Ableitung solcher Werte aus aktuellen Settings.

## 5. Fortschrittsschutz

Für Running mit Generationserfassung eine persistente Realzeit-Referenz der
Advance-Sperre (letzter akzeptierter Wechsel bzw. Sperrende) und einen monotonen
Fortschritts-Revisionswert oder gleichwertigen dauerhaften Konkurrenzvertrag
halten. Der fachliche Zustand unterscheidet Generation und Revision auch nach
Korrektur, erneutem Wechsel sowie Prozessneustart; eine bloße erwartete
Generationsnummer reicht nicht (ABA). Advance aktualisiert Sperre und Revision,
Korrektur nur die Fortschrittsrevision, nicht die bestehende Sperrreferenz.
Beide Operationen wahren die allgemeinen Session-Zeitinvarianten. Abgelehnte
Aktionen ändern keine Daten. Der Fortschrittsschutz ist kein historisches
Ergebnisfeld und benötigt weder Ereignislog noch periodische DB-Writes.

## 6. Wertung, Korrektur und Referenzschutz

Completed im TFM-Mehrspielervertrag setzt Gesamtpunkte und gültige Placements
je Spieler voraus.
Ausgangsplatzierung aus absteigenden Gesamtpunkten nach Competition Ranking;
manuelle Auflösung nur im jeweiligen ursprünglichen Gleichstandsbereich, geteilte
Plätze und Ranglücken nach dem bestehenden Platzierungsvertrag. Keine Ableitung
von Geldwerten. Korrektur ersetzt nur die in PRODUCT_SPEC freigegebenen Felder.
Andere Zustände, inklusive historischer Reihenfolge und Zeitdaten, bleiben unverändert.

Löschen einer Session entfernt ihre echten Composition-Kinder, nicht das
referenzierte Spielmaterial. Referenzschutz für Katalog und Nutzercontent bleibt
bei Import, Seeding, Archivierung und Namensänderung gewahrt.
