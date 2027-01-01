# Manuelle Spiele – Import / Export

## 1. Vertrag

Dieser Vertrag ergänzt ausschließlich den [gemeinsamen Transfervertrag](../../IMPORT_EXPORT.md). Sämtliche manuellen Spiele verwenden ein ManualGames-Transferschema mit `schemaVersion = 1`.

Der ManualGames-v1-Vertrag verwendet unmittelbar die neuen **Enums** für Ergebnisart, Punkteart und Wertung aus Punkten. Für frühere ManualGames-Payloadformen ohne diese Enums gibt es **keinen** Legacy-Einlesepfad, keine Migration und keine Kompatibilitäts-Aliase. Dateien mit fehlenden oder veralteten ManualGames-Feldern sind nach der gemeinsamen strikten Validierung ungültig.

Jedes `games[]`-Element eines manuellen Spiels trägt seine **vollständige übertragbare Konfiguration**, damit es bei Bedarf neu angelegt werden kann. Die aktuellen lokalen Einstellungen werden beim Matching nicht ersetzt.

Die lokale Auswahl erlaubter Farben bleibt außerhalb des v1-Formats. Bei
Neuanlage sind alle Farben erlaubt, bei Zuordnung bleibt die lokale Auswahl
erhalten. Historische Farben unterliegen ausschließlich der Sessionvalidierung.

Das manuelle `games[].key` identifiziert den Eintrag **nur innerhalb der Importdatei** (Referenzen der Sessions); es wird **nie** zur geräteübergreifenden Gleichsetzung verwendet. Integrierte Keys und manuelle `manual:<GUID>`-Keys sind getrennte Namensräume; ein manuelles „Arche Nova“ ist nie Kandidat für das integrierte Arche Nova.

## 2. Payloads

```text
games[].data (ManualGames v1):
  name, badgeText, minPlayers, maxPlayers,
  resultMode, pointsMode, allowNegativePoints, allowTies,
  pointsResultMode, capturePlayerOrder, capturePlayerColors

gameSessions[].data (ManualGames v1):
  resultMode: none | cooperative | winner | placements
  pointsMode: none | perPlayer | shared
  cooperativeWon: bool | null
  sharedPoints: int | null
  players: [{ playerId, points, color }]
```

Die drei Enum-Felder in `games[].data` sind **erforderliche Strings** mit genau diesen Werten:

- `resultMode`: `none | cooperative | winner | placements` (`ManualResultMode`).
- `pointsMode`: `none | perPlayer | shared` (`ManualPointsMode`).
- `pointsResultMode`: `manual | highest | lowest` (`ManualPointsResultMode`).

Auch `gameSessions[].data.resultMode` und `gameSessions[].data.pointsMode` sind erforderliche, nicht-nullbare Enum-Strings. Sie bezeichnen die **historisch tatsächlich erfasste** Ergebnis-/Punkteart und dürfen sich von der heutigen Spielkonfiguration unterscheiden.

Für abgeschlossene historische Ergebnisse gilt:

- `resultMode = none`: kein Sieg, keine Platzierung und kein kooperativer Ausgang; alle allgemeinen `placement`-Werte `null`, `cooperativeWon = null`. Punkte können fehlen oder individuell erfasst sein.
- `resultMode = cooperative`: gemeinsamer Ausgang `cooperativeWon = true` (gewonnen) oder `false` (verloren); alle allgemeinen `placement`-Werte `null`. Punkte können fehlen, gemeinsam oder individuell erfasst sein.
- `resultMode = winner`: reine Siegerwertung; mindestens ein allgemeines `placement = 1`, alle übrigen `placement = null` oder `1`; `cooperativeWon = null`.
- `resultMode = placements`: vollständige historische Platzierung; jeder Teilnehmer hat einen gültigen Platz, mindestens einer Platz 1; Gleichstände und Ranglücken sind zulässig; `cooperativeWon = null`.
- `pointsMode = none`: alle Spieler-`points = null` und `sharedPoints = null`.
- `pointsMode = perPlayer`: jeder Teilnehmer hat einen gesetzten ganzzahligen `points`-Wert; `sharedPoints = null`.
- `pointsMode = shared`: `sharedPoints` ist eine gesetzte ganze Zahl; alle Spieler-`points = null`; nur mit `resultMode = cooperative` gültig.

`cooperativeWon`, `sharedPoints`, `points` und `color` sind **erforderliche JSON-Felder mit nullable Werten**. `0` ist ein erfasster Punktwert, `null` bedeutet nicht erfasst. Historisch negative Punkte sind gültig. Die Farben werden als numerische `PlayerColor`-Enumwerte übertragen, ohne gespeicherte Spielvorgaben der Gruppe. Die gemeinsamen `gameSessions[].players[].placement` und `order` transportieren tatsächliche Platzierungen und die optionale historische Reihenfolge; `order` ist `null` bei nicht erfasster Reihenfolge.

Die ursprünglich aus Punkten abgeleiteten Sieger/Plätze stehen bereits in den allgemeinen `placement`-Werten und werden beim Import **nicht neu berechnet**. Die `resultMode`-/`pointsMode`-Felder duplizieren keine Punkt- oder Platzwerte, sondern erhalten deren **historische Art**. Insbesondere unterscheidet `resultMode` bei allen Teilnehmern auf Platz 1 zwischen „Sieger“ und „vollständige Platzierungen“. Ein kooperativer Sieg erhält niemals künstlich `placement = 1`.

Nicht exportiert werden aktuelle Sichtbarkeits-Preferences, `GroupGame`-Zuordnungen, spielbezogene Gruppenvorgaben, laufende Sessions oder der vollständige historische Regel-Snapshot abgeschlossener Sessions.

## 3. Validierung

- `games[].data` ist vollständig, selbst wenn eine einzelne historische Partie andere Ergebnisarten enthält. Name, Tag, Spielergrenzen, Enumwerte und abhängige Einstellungen müssen als **Quellkonfiguration** gültig sein. `shared` ist nur bei `cooperative` zulässig; `highest`/`lowest` nur bei `winner` oder `placements` mit `perPlayer`. Unwirksame Schalter sind normalisiert.
- Die Teilnehmermenge in `gameSessions[].data.players` entspricht exakt der allgemeinen Sessionteilnehmermenge; IDs sind eindeutig.
- `resultMode`, `pointsMode`, `cooperativeWon`, `sharedPoints`, `points` und `color` müssen vorhanden sein; `resultMode`/`pointsMode` dürfen nicht `null` sein. Unbekannte Enumwerte oder veraltete Payloadformen sind ungültig.
- Die vollständige Punkteform entspricht exakt `pointsMode`: keine Punkte, vollständige individuelle Punkte oder ein gemeinsamer Punktwert. Ein gemeinsamer Punktwert ist nur für `cooperative` zulässig. Negative historische Punkte bleiben unabhängig von der aktuellen Quell-/Zielkonfiguration zulässig.
- Die allgemeinen `placement`-Werte müssen zur angegebenen `resultMode`-Art passen: `none`/`cooperative` → alle `null`; `winner` → ausschließlich `null/1` mit mindestens einem `1`; `placements` → jeder Platz gültig, mindestens ein Platz `1`, Gleichstände und Ranglücken zulässig. Insbesondere darf bei **allen Teilnehmern auf Platz 1** sowohl `winner` als auch `placements` übertragen werden; `resultMode` entscheidet eindeutig. Ein anderer Platz als `1` erfordert vollständige Plätze.
- `cooperativeWon` ist genau bei `resultMode = cooperative` gesetzt und dort verpflichtend `true` oder `false`, andernfalls `null`.
- `order`: für alle `null` oder lückenlos `1..n`. Farben: für alle `null` oder eindeutige gültige Werte für alle Teilnehmer. Diese historischen Formen sind **unabhängig von aktuellen Spieloptionen** gültig.
- Ein Verstoß lehnt wie im gemeinsamen Transfervertrag die gesamte Datei ab; es gibt keinen partiellen Import und keine stillschweigende Ableitung aus aktuellen Regeln.

## 4. Historische Ergebnisart beim Import

Beim Import werden `resultMode` und `pointsMode` unverändert als fachliche historische Ergebnis-/Punkteart übernommen. Weder die aktuelle Quellkonfiguration noch die lokale Zielkonfiguration darf die Art überschreiben, vorhandene Platzierungen neu aus Punkten berechnen oder kooperative Ergebnisse in kompetitive Siege umdeuten.

Da das lokale `ManualGameSession`-Modell einen `ScoringRulesSnapshot` besitzt, das Wireformat aber keinen vollständigen historischen Snapshot überträgt, wird für **importierte abgeschlossene Sessions** ein minimaler, in sich gültiger lokaler Snapshot erzeugt, der die übertragene historische Form reproduziert:

- `ResultMode` und `PointsMode` unverändert aus den beiden Session-Enums übernehmen.
- `AllowNegativePoints` bei tatsächlich vorhandenen negativen Einzel- oder gemeinsamen Punkten so setzen, dass diese gültig bleiben.
- `AllowTies` bei historisch vorhandenen kompetitiven Gleichständen passend setzen; kooperative Partien haben keine Platzierungsgleichstände.
- `PointsResultMode = Manual`: Es wird keine ursprüngliche automatische Ableitungsart oder Punkterichtung behauptet oder rekonstruiert.
- `CooperativeWon`, `SharedPoints` und individuelle `Points` unverändert in die vorgesehenen Session-/Teilnehmerfelder übertragen.
- Historische Startreihenfolge und Farben sind keine Felder des `ScoringRulesSnapshot`; sie werden ausschließlich aus den übertragenen Sessiondaten in den gemeinsamen Session-Tabellen wiederhergestellt.

Dieser Snapshot ist ausschließlich ein **lokaler Rekonstruktionswert für bereits abgeschlossene importierte Partien**, nicht der nachgewiesene ursprüngliche Regelsnapshot. Die tatsächlichen Ergebnisse, die ausdrücklich übertragene Ergebnis-/Punkteart, Farben und Reihenfolge bleiben maßgeblich. Er wird nicht verwendet, um Ergebnisse erneut zu berechnen oder gegen heutige Spieleinstellungen einzuschränken. Insbesondere bleibt auch nach erneutem Export und historischer Korrektur die Unterscheidung zwischen `winner` und `placements` bei „alle Platz 1“ erhalten.

Eine zusätzliche persistente Ergebnisart-Spalte oder eine Änderung des allgemeinen `.bgt`-Envelopes ist nicht erforderlich.

## 5. Zuordnung und Konfiguration

Nur **manuelle** Spiele sind Namenskandidaten für manuelle Spiele. Matching erfolgt nach `Trim` + `OrdinalIgnoreCase`, **nicht** über `Game.Id`, `Game.Key` oder gespeicherte Fremd-IDs. Gleichnamige Kandidaten werden vorgeschlagen und vom Benutzer bestätigt; eine Zuordnung gilt nur im aktuellen Importvorgang. Es gibt keine Fuzzy-Namenssuche oder dauerhaft gespeicherte Aliaslisten.

- **Match bestätigt:** lokale `Game.Id`, `Game.Key`, Name, Tag, Min-/Max-Spieler und gesamte ManualGame-Konfiguration bleiben unverändert. Alle in sich gültigen historischen Daten der Quelle werden übernommen.
- **Kein Match / bewusst trennen:** neues manuelles Spiel mit eigener lokaler Identität und vollständiger importierter Konfiguration erzeugen. Bei Namenskollision deterministisch `Name-Importiert1`, `Name-Importiert2`, … verwenden; nötigenfalls Stamm zur zulässigen Länge kürzen.
- Integriertes Spiel mit gleichem Namen: niemals ein Match-Kandidat für ManualGames.
- Für mehrere Quellspiele gelten eindeutige Zuordnungen im Importplan; lokale manuelle Spiele werden nicht implizit miteinander vereinigt.

Das normale Dependency-Pruning nach übersprungenen Sessions, Preview, atomare Commit-Transaktion und die vollständige Erhaltung lokaler Gruppen- und Spieleridentitäten gelten unverändert.

## 6. Spielergrenzen bei neuen Gruppenzuordnungen

Beim Import darf die historische Session mit sämtlichen Spielern erhalten bleiben, selbst wenn die lokale Spielkonfiguration heute weniger oder mehr Spieler verlangt. Bei **neuen** Gruppen wird `GroupGame` nur erzeugt, wenn deren Größe innerhalb des **lokalen** `[MinPlayers, MaxPlayers]` liegt; sonst wird die aktuelle Zuordnung ausgelassen, nicht die Session. Bestehende Gruppen-Zuordnungen werden nicht verändert. Historische Sessions benötigen keine aktuelle `GroupGame`-Zuordnung.
