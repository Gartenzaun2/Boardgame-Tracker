# Boardgame Tracker – Allgemeines Datenmodell

## 1. Geltungsbereich

Diese Datei beschreibt das spielübergreifende Domain- und Persistenzmodell.
Spielspezifische Ergänzungen stehen unter
`docs/Games/<GameName>/DATA_MODEL.md`.

Grundsätze:

- stabile Identitäten statt Anzeigenamen als Referenzen;
- Spielmodule ergänzen allgemeine Aggregate per Composition;
- zuverlässig ableitbare Werte werden nicht redundant gespeichert;
- Datenbank-Constraints ergänzen Domainregeln, ersetzen sie aber nicht.

## 2. Identitäten und Namen

Neue reguläre `Player`, `Group` und `GameSession` erhalten
`Guid.CreateVersion7()`. Import darf gültige nichtleere IDs übernehmen.
Deterministische Referenz-IDs eines Spielmoduls werden dort dokumentiert.

`Player.Name` und `Group.Name`:

```text
Trim()
1..100 Zeichen
OrdinalIgnoreCase
```

Keine Fuzzy-/Akzent-/Satzzeichen- oder innere-Leerzeichen-Normalisierung.

Player-Namen sind unter Playern, Group-Namen unter Groups jeweils einschließlich
archivierter Datensätze eindeutig. Beide Typen teilen keinen Namensraum.
SQLite schützt dies mit eindeutigen Indizes und `BGT_NAME`.

## 3. Player

```text
Player
- Id
- Name
- IsGuest
- IsArchived
- CreatedAt
```

`Player` ist Aggregate Root. Gaststatus und Archivierung ändern seine Identität
nicht. `CreatedAt` ist der unveränderliche UTC-Anlagezeitpunkt.

## 4. Group und Game-Zuordnung

```text
Group
- Id
- Name
- IsArchived
- Players

GroupPlayer
- GroupId
- PlayerId
- DefaultOrder

GroupGame
- GroupId
- GameId
```

Invarianten:

- mindestens ein Spieler;
- jeder Spieler höchstens einmal;
- `DefaultOrder` ist die bearbeitbare Ausgangsreihenfolge der Gruppe, positiv, eindeutig und lückenlos `1..n`;
- Mitgliedermenge einer bestehenden Group bleibt fest;
- je Gruppe null bis beliebig viele explizite Spielzuordnungen;
- jede Gruppe-Spiel-Kombination höchstens einmal;
- neue Zuordnungen nur bei Mitgliederzahl innerhalb `Game.MinPlayers..Game.MaxPlayers`; Prüfung vor dem Speichern anhand der vollständigen Mitgliedschaft; ein historischer Import darf eine unzulässige aktuelle Zuordnung auslassen;
- Archivierung von `Group` nur, wenn in **keinem** Spiel eine `GameSession` dieser Gruppe `Running` oder `Scoring` ist;
- Entfernen von `GroupGame` nur, wenn für genau dieses Paar keine offene `GameSession` existiert.

`GroupPlayer` hat PK `(GroupId, PlayerId)`; `(GroupId, DefaultOrder)` ist eindeutig. `GroupGame` hat PK `(GroupId, GameId)`, verweist auf bestehende `Group` und `Game` und speichert ausschließlich die **aktuelle** Zuordnung zur Spielen-Auswahl. Für eine neue Partie müssen die Zuordnung, eine aktive Gruppe und die zulässige Spielerzahl bei der Vorbereitung und erneut innerhalb der Starttransaktion vorliegen. Eine historische `GameSession` erfordert **keine** gegenwärtige `GroupGame`-Zuordnung; Entfernen ändert ihre Referenzen nicht. Auch Korrektur und Import historischer Partien benötigen diese Zuordnung nicht. Es gibt keinen Fremdschlüssel von `GameSession` auf `GroupGame`.

Bewusst doppelte Gruppen mit identischer Mitgliedermenge sind zulässig. Die Dublettenerkennung beim Anlegen ist daher kein Unique-Constraint für die Spielermenge.

Eine Archivierungs- oder Zuordnungsänderung wird beim Speichern gegen den aktuellen Sessionzustand geprüft. Historische `Completed`-Sessions sperren diese Aktionen nicht.

Löschen der Gruppe entfernt Mitgliedschaften und Zuordnungen, nicht die referenzierten Player oder Games. Historische Session-Restrict-Regeln bleiben vorrangig.

## 5. Game

```text
Game
- Id
- Key
- Name
- BadgeText
- MinPlayers
- MaxPlayers
```

`Key` ist sprachneutral, eindeutig, unveränderlich und maximal 100 Zeichen. Integrierte Spiele besitzen feste registrierte Keys; benutzerdefinierte Spiele einen lokal erzeugten Key im reservierten Format `manual:<GUID>`. Eine zusätzliche persistierte `ModuleKey`-Spalte existiert nicht. `Name` ist ein nichtleerer, getrimmter Anzeigename (`1..100` Zeichen), `BadgeText` eine separat festgelegte nichtleere kompakte Capsule-Bezeichnung. `1 <= MinPlayers <= MaxPlayers`; konkrete Grenzen und Änderbarkeit bestimmt das Spielmodul. Integrierte Spiele schreiben ihre registrierten festen Metadaten bei der Initialisierung in `Game`; manuelle Spiele die Nutzereingaben. Innerhalb manueller Spiele sind Namen (einschließlich verborgener) `OrdinalIgnoreCase` eindeutig; Namensgleichheit mit integrierten Spielen ist erlaubt. Sichtbarkeit bleibt eine Host-Preference und kein Game-Domainfeld.

## 6. GameSession

```text
GameSession
- Id
- GameId
- GroupId
- Status
- StartedAt
- EndedAt?
- ModifiedAt
- PausedAt?
- PausedDuration
- AdministrationDuration?
- Players

GameSessionPlayer
- GameSessionId
- PlayerId
- Order?
- Color?                    PlayerColor
- Points?                   int
- Placement?
```

Invarianten:

- mindestens ein Spieler, jeder höchstens einmal;
- `Order` ist für **alle** Partieteilnehmer `null` (nicht erfasst) oder vollständig positiv, eindeutig und lückenlos `1..n`; nur im zweiten Fall bezeichnet `Order = 1` den Startspieler;
- `Color` hält die tatsächlich verwendete Farbe gemäß Abschnitt 8 fest;
- `Points` enthält direkt erfasste individuelle Punkte. `0` ist ein Ergebnis, `null` bedeutet kein erfasster Wert. Pflicht, zulässige Vorzeichen und Wertungsrichtung bestimmt das Spiel. Aus dem Feld allein folgt keine Platzierung;
- `Placement` ist nullable, gesetzt aber positiv;
- gleiche Placements sind erlaubt;
- `Placement = 1` bedeutet Gewinner.

Lebenszyklus:

```text
Running -> Scoring -> Completed
```

Andere Übergänge sind ungültig. `BeginScoring` setzt `EndedAt`; Zeitänderungen dürfen
nicht vor `StartedAt` bzw. `EndedAt` liegen.

`PausedAt` enthält den Beginn einer aktiven Pause und ist nur während `Running`
gesetzt. `PausedDuration` enthält die Summe abgeschlossener Pausen als
`TimeSpan` und wird in SQLite als ganzzahlige Tick-Anzahl gespeichert. Eine neue laufende
Partie beginnt mit `PausedAt = null`; `PausedDuration` enthält die bereits
während der Vorbereitung abgeschlossenen Pausen oder 0.
Das Setzen des bereits aktuellen Pausenzustands lässt die Zeitdaten
unverändert. Fortsetzen und
`BeginScoring` rechnen eine aktive Pause einmalig ab und leeren `PausedAt`.
`StartedAt` ist der tatsächliche erste Zeitmessungsbeginn (ohne vorgezogene
Messung der eigentliche Partiestart). Die beim Start noch aktive
Vorbereitungspause wird bis zum Partiestart einmalig abgerechnet.

`ModifiedAt` bezeichnet den Zeitpunkt der letzten erfolgreich gespeicherten
fachlichen Änderung der Partie. Bei einer neuen Partie ist das der tatsächliche
Start, auch wenn die Zeitmessung schon in der Vorbereitung begonnen hat.

- Dazu zählen Änderungen an der Partie, ihren Teilnehmern und ihren
  spielspezifischen Daten, etwa eine Pause, ein Generationswechsel, gespeicherte
  Wertungseingaben eines einzelnen Spielers, Abschluss und Ergebniskorrektur.
- Zusammen gespeicherte Änderungen derselben Partie verwenden einen gemeinsamen
  Änderungszeitpunkt. Er darf bei regulären Änderungen weder vor dem bisherigen
  `ModifiedAt` noch vor `StartedAt` oder einem gesetzten `EndedAt` liegen.
  Strengere Prüfungen einzelner Vorgänge bleiben erhalten.
- Lesen, ungespeicherte Eingaben, Speichern ohne fachliche Änderung und Änderungen
  unabhängiger Stammdaten lassen den Wert unverändert. Bei einem Rollback bleibt
  der zuvor gespeicherte Wert bestehen.
- Bei einer historischen Korrektur ändert sich `ModifiedAt`. Beginn, Ende,
  Pausen- und Verwaltungsdauer bleiben erhalten. Aus `ModifiedAt > EndedAt`
  allein folgt keine Korrektur, da schon der ursprüngliche Abschluss der
  Wertung nach dem Ende der Spielzeit liegen kann.

`AdministrationDuration` ist eine nullable `TimeSpan` (SQLite: ganzzahlige
100-ns-Ticks oder NULL). Sie enthält die Netto-Verwaltungszeit, in diesem
Funktionsumfang ausschließlich die Zeit des Vorbereitungsentwurfs bis zum
eigentlichen Partiestart abzüglich seiner Pausen. Bei neuen Sessions ist sie
gesetzt (0 ohne vorgezogene Messung); NULL bezeichnet unbekannte historische
Information bei vorhandenen Alt-Sessions und älteren Importen. Der Wert ist
nichtnegativ und darf die Netto-Spielzeit nicht überschreiten. Er bleibt nach
dem Start unverändert. Die eigentliche Spielzeit ohne Verwaltung ist bei
bekannter Verwaltungsdauer die Differenz zur Netto-Spielzeit; kein zusätzlich
persistierter Wert.

Die Netto-Spielzeit reicht vom Start bis zum Ende, bei laufender Partie bis zum
aktuellen Zeitpunkt oder bei aktiver Pause bis zu deren Beginn. Davon wird
`PausedDuration` abgezogen. Die Netto-Spielzeit und der abgeleitete Pausenzustand
werden nicht zusätzlich gespeichert.

Die Vorbereitung einschließlich ihres Zeitentwurfs ist keine persistierte `GameSession`; es gibt keine Vorbereitungstabelle oder zusätzlichen Sessionstatus. Spielabhängige Ergebnisfelder
dürfen während `Scoring` nullable sein; das Spielmodul definiert Abschlussinvarianten.

Die erfasste Startreihenfolge bleibt als `GameSessionPlayer.Order` historisch erhalten. Bei `null` kann die Anzeige alphabetisch erfolgen. Spätere Änderungen der Vorgaben ändern keine Partie.

`GameSession` referenziert `Game` und `Group` mit Restrict. `GameSessionPlayer`
referenziert `Player` mit Restrict. Session-Kinder werden beim Löschen kaskadierend
entfernt, Stammdaten nicht.

## 7. Referenzen und Composition

Die Identität einer persistierten Entity ist ihr konkreter Typ zusammen mit dem
vollständigen, unveränderlichen Primärschlüssel. `Entity<TKey>` verwendet für
zusammengesetzte Schlüssel benannte Werttupel. Verschiedene Instanzen sind nur bei
vollständig festgelegter, übereinstimmender Identität gleich. Die Gültigkeit
bestimmt der jeweilige Typ.
Ein gültiger Schlüssel darf dem Standardwert seines Typs entsprechen.
Dieselbe Referenz ist immer gleich. `Equals`, `GetHashCode`, `==` und `!=`
bilden dieselbe Identität nullsicher ab. Veränderliche Nichtschlüsselwerte
bleiben unberücksichtigt. Entities erst mit endgültigem Schlüssel als
Dictionary-Schlüssel oder Set-Elemente verwenden. Basisklasse und
Identitätszugriff bleiben EF-frei und außerhalb des relationalen Modells.
Keine zusätzlichen IDs, Spalten oder Vererbungsmappings dafür einführen.

EF-Navigationen benötigen Referenzgleichheit für Relationship Fixup.
Bei HashSets `ReferenceEqualityComparer.Instance` verwenden. Bei Listen
`Contains`, `Remove` und ähnliche Operationen auf die beabsichtigte Gleichheit
prüfen und erforderliche Reihenfolgen erhalten.

Navigationen bevorzugt gerichtet modellieren. Gegenrichtungen nur bei Bedarf.

Erforderliche Referenznavigationen sind nicht nullable, optionale Referenzen
nullable. Collection-Navigationen sind nicht nullable und starten mit einer
leeren Collection.

Ist das Ziel einer Beziehung im maßgeblichen Arbeitsvorgang bereits verfügbar,
bei der regulären Erstellung bevorzugt die Entity übergeben. Navigation und
Fremdschlüssel aus derselben Referenz initialisieren. Das gilt auch für eine
optionale Beziehung mit ausgewähltem und geladenem Ziel. Beispielsweise
übernimmt eine neue `GameSession` die geprüfte `Group` und leitet `GroupId`
aus deren Schlüssel ab. So kann der Aufrufer keine abweichende ID mitgeben.

ID-basierte Erstellungspfade brauchen einen konkreten Grund, etwa
Materialisierung oder den Import historischer Daten. Unvollständige Graphen
nicht als vollständig verwendbar ausgeben. Zur Wahl des maßgeblichen Zustands
siehe [Entity-basierte Datenverträge](ARCHITECTURE.md#entity-basierte-datenverträge).
Keine parallelen öffentlichen Konstruktoren allein zur Kompatibilität.
`null!` ist keine Initialisierung und keine Zusicherung eines geladenen Werts.

Keine Platzhalter-Entities. Eine erforderliche Beziehung bleibt auch dann
erforderlich, wenn sie in einer reduzierten Abfrage fehlt. Eine leere Collection
belegt bei unvollständigem Laden keine leere Beziehung. Nur für den geladenen
Umfang geeignete Operationen ausführen. Maßgeblich ist das EF-Mapping.
AutoIncludes gelten weder für neue Objekte noch uneingeschränkt für abweichende
Abfragen. Die Abfragestrategie steht in [ARCHITECTURE.md](ARCHITECTURE.md#7-application-und-persistenz).

Eine vollständig geladene Session enthält Spiel, Gruppe und Teilnehmer mit
Spieler. Die Gruppenmitgliedschaft wird separat angefordert und lädt
pro Mitglied den Spieler. Historien werden nie automatisch geladen. Die
manuelle Konfiguration lädt das Spiel. Spielbezogene Session-Ergänzungen und
deren Teilnehmerdaten werden gezielt geladen. Sortierung und historische
Wertung richten sich nach den gespeicherten Session-Werten. Aktuelle Spiel-
oder Gruppeneinstellungen dürfen historische Snapshots nicht ersetzen.

`GameSessionTiming` ist ein `readonly record struct` aus gültigem Session-Zustand.
`default` ist keine gültige Momentaufnahme. Der Typ fasst Start, Ende, Pausen und die optionale Verwaltungszeit
zusammen. Die Verwaltungszeit wird nicht zusätzlich von der Nettozeit abgezogen.

Spielabhängige Ergänzungen verwenden denselben Schlüssel als PK/FK und duplizieren
keinen allgemeinen Fachzustand:

```text
Game               1 -> 0..1 <GameName>Game
GameSession        1 -> 0..1 <GameName>GameSession
GameSessionPlayer  1 -> 0..1 <GameName>GameSessionPlayer
```

`GameSession.Players` bestimmt die Teilnehmermenge. Verwendet das Spiel
einen Teilnehmerzusatz, gehört zu **jedem** Teilnehmer genau eine Zusatzzeile,
auch wenn einzelne Werte wie die Corporation unbekannt sind. Eine
modulspezifische `Players`-Collection bildet dieselbe Menge über die Schlüssel
ab. Der FK verhindert verwaiste Zusätze, erzwingt aber keine Zusatzzeile
für jeden Teilnehmer. Beim Start und Import die Mengen innerhalb der
Schreibtransaktion abgleichen.

Architekturdetails: [ARCHITECTURE.md](ARCHITECTURE.md).

## 8. PlayerColor

Gemeinsamer semantischer Enum:

```text
Blue=1 Yellow=2 Red=3 Black=4
Green=5 White=6 Orange=7 Brown=8
Purple=9 Pink=10 Turquoise=11 Gray=12
```

Die Integerwerte sind persistierte Identitäten und bleiben stabil.
`PlayerColor` enthält keine UI-/Kamerawerte und ist kein Feld auf `Player`.

Ein Spiel definiert seine erlaubte Teilmenge. `GameSessionPlayer.Color` ist
der historische Wert. Gesetzte Farben müssen in der Partie eindeutig und
für das Spiel zulässig sein. Ohne Farberfassung bleibt der Wert `null`.
Für historische Anzeigen niemals eine aktuelle Vorgabe einsetzen.

### Spielbezogene Vorgaben je Gruppenmitglied

```text
GroupGamePlayerDefaults
- GroupId
- GameId
- PlayerId
- Order?                    int
- Color?                    PlayerColor
```

Der PK `(GroupId, GameId, PlayerId)` beschreibt Vorgaben eines Mitglieds für
genau eine Spielzuordnung. Die FKs auf `GroupPlayer(GroupId, PlayerId)` und
`GroupGame(GroupId, GameId)` sichern beide Beziehungen. Beim Löschen einer
dieser Zuordnungen entfallen die abhängigen Vorgaben per Cascade. Die
Teilnehmer ergeben sich weiterhin aus der Gruppe, auch ohne Vorgabezeilen.

- Eine Zeile enthält mindestens einen gesetzten Wert. Farbe und Reihenfolge
  können unabhängig voneinander erfasst werden.
- Pro Gruppe und Spiel sind gesetzte Farben eindeutig und beim Schreiben für
  das Spiel gültig. Spätere Einschränkungen der Palette machen bestehende
  Vorgaben nicht ungültig. Bei der Vorbereitung nur noch erlaubte Farben übernehmen.
  Eine gespeicherte Reihenfolge umfasst alle Mitglieder genau einmal mit
  Positionen `1..n`. Fehlende Positionen niemals aus der Gruppenreihenfolge ergänzen.
- Die Schreibtransaktion prüft die vollständige Reihenfolge und die Farbpalette
  des Spiels. Die [Produktregeln](PRODUCT_SPEC.md) bestimmen, wann Vorgaben gelten.

## 9. Historische Identitäten und abgeleitete Werte

Historische Datensätze speichern stabile IDs statt lokalisierter Namenssnapshots.
Built-in-Content wird nicht nur für Anzeige/Lokalisierung in SQLite gespiegelt.

Nicht autoritativ persistieren, wenn zuverlässig ableitbar, z. B.:

- Partiedauer;
- Gewinner;
- Siege/Gewinnquote;
- durchschnittliche Platzierung;
- Startpositionseffekte und daraus abgeleitete Statistiken.

Spielspezifische abgeleitete Werte stehen im Spiel-Datenmodell.

## 10. Historische Korrekturen

Wenn ein Spiel historische Korrekturen unterstützt, bleibt die `GameSession`
durchgehend `Completed`; es gibt keine Rücktransition zu `Scoring`.

Allgemein stabil bleiben dabei:

- `GameSession.Id`;
- `GameId`;
- `GroupId`;
- Teilnehmermenge;
- `StartedAt`;
- `EndedAt`;
- `GameSessionPlayer.Order` und `GameSessionPlayer.Color`.

Nur ausdrücklich korrekturfähige Ergebnisdaten werden atomar ersetzt. Welche das
sind und welche Validierung gilt, definiert das Spielmodul. Aktuelle Player-,
Group- und Contentnamen werden weiter über stabile Identitäten aufgelöst; die
Korrektur erzeugt keine Namenssnapshots.

## 11. Persistenzschutz

Allgemeine relationale Schutzregeln:

- eindeutige `Player.Name`, `Group.Name`, `Game.Key`; manuelle `Game.Name` sind innerhalb ihres Typs eindeutig;
- PK `(GroupId, PlayerId)` und Unique `(GroupId, DefaultOrder)`;
- PK `(GroupId, GameId)` für `GroupGame`;
- PK `(GameSessionId, PlayerId)` und Unique `(GameSessionId, Order)` für gesetzte `Order`-Werte; mehrere `null` sind erlaubt;
- positive Checks für `DefaultOrder`, gesetztes `Order` und gesetztes `Placement`;
- gültige Farbwerte `1..12` und Unique `(GameSessionId, Color)` für gesetzte Farben;
- PK und beide FKs für `GroupGamePlayerDefaults` gemäß Abschnitt 8, Check auf mindestens einen gesetzten Wert, Unique je `(GroupId, GameId)` getrennt für gesetzte Positionen und gesetzte Farben;
- Restrict auf langlebige Stammdaten;
- Cascade nur für echte Aggregate-/Composition-Kinder.

Provider-/DbContext-/Seedingarchitektur: [ARCHITECTURE.md](ARCHITECTURE.md).
Produktverhalten: [PRODUCT_SPEC.md](PRODUCT_SPEC.md).
Importreferenzen: [IMPORT_EXPORT.md](IMPORT_EXPORT.md).
