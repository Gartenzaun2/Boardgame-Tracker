# Manuelle Spiele – Datenmodell

## 1. Ownership

Jedes manuell angelegte Spiel ist ein reguläres `Game`; Name, Capsule-Tag und Spielergrenzen liegen im **allgemeinen** Game-Modell. `ManualGames` ergänzt nur Konfiguration und Wertung. Gemeinsame `GameSession`, `GameSessionPlayer.Order?`, `Placement?` und Farbzuordnungen stehen in [../../DATA_MODEL.md](../../DATA_MODEL.md).

## 2. Konfiguration

```text
ManualResultMode
- None                      Nur erfassen
- Cooperative               Gemeinsam gewonnen/verloren
- Winner                    Sieger ohne vollständige Plätze
- Placements                Vollständige Platzierungen

ManualPointsMode
- None                      Keine Punkte
- PerPlayer                 Punkte je Teilnehmer
- Shared                    Gemeinsame Punkte der Partie

ManualPointsResultMode
- Manual                    Keine Ableitung aus Punkten
- Highest                   Höchste Punktzahl gewinnt
- Lowest                    Niedrigste Punktzahl gewinnt

ManualGame
- GameId                    PK/FK -> Game
- ResultMode                ManualResultMode
- PointsMode                ManualPointsMode
- AllowNegativePoints       bool
- AllowTies                 bool
- PointsResultMode          ManualPointsResultMode
- CapturePlayerOrder        bool
- CapturePlayerColors       bool
- Erlaubte Farben           Menge von PlayerColor
```

Invarianten:

- `PointsMode = Shared` ist nur mit `ResultMode = Cooperative` gültig. `None`, `Winner` und `Placements` erlauben `PointsMode = None | PerPlayer`.
- `AllowNegativePoints` wirkt nur bei `PointsMode != None`; `AllowTies` nur bei `ResultMode = Winner | Placements`.
- `PointsResultMode = Highest | Lowest` erfordert `ResultMode = Winner | Placements` **und** `PointsMode = PerPlayer`. Andernfalls ist nur `Manual` wirksam.
- `Cooperative` erfasst ausschließlich einen gemeinschaftlichen Ausgang, keine individuellen Sieger oder Plätze; auch bei gemeinsamen/individuellen Punkten findet keine automatische Siegermittlung statt.
- Fachlich nicht wirksame abhängige Konfigurationswerte werden beim Speichern normalisiert; Änderungen des noch ungespeicherten UI-Entwurfs können vorübergehend erhalten bleiben.

Die lokale Farbmenge gehört zum manuellen Spiel und bleibt auch bei deaktivierter
Erfassung gespeichert. Sie umfasst mindestens `MaxPlayers` verschiedene gültige
Katalogwerte. Neue Spiele und Altbestände ohne Auswahl erhalten den gesamten
Katalog. Die Menge gehört weder zum Wertungssnapshot noch zur Partie.
`ManualGames.AllowedColorMask` speichert die Auswahl als Ganzzahl.
Bitposition `(int)PlayerColor - 1` entspricht dem stabilen Katalogwert.

Standardwerte für ein **neu angelegtes** `ManualGame`: `ResultMode = Placements`, `PointsMode = PerPlayer`, `AllowNegativePoints = true`, `AllowTies = true`, `PointsResultMode = Highest`. Die unabhängigen Einstellungen für Spielerreihenfolge und Farben behalten ihre bestehenden Standardwerte.

`Game.Key` hat bei manuellen Spielen den reservierten lokalen Schlüsselraum `manual:<GUID>`; der Schlüssel ist unveränderlich und **kein** geräteübergreifendes Matchingmerkmal. Integrierte Spielschlüssel liegen außerhalb dieses Namensraums. Manuelle Spielnamen sind innerhalb dieses Typs (auch für ausgeblendete Spiele) nach `Trim` und `OrdinalIgnoreCase` eindeutig; gleiche Namen integrierter Spiele sind zulässig.

## 3. Session und Wertung

```text
ManualGameSession
- GameSessionId             PK/FK -> GameSession
- ScoringRulesSnapshot     zum Partiestart gültige Wertungseinstellungen
- CooperativeWon?           bool; nur bei Cooperative abgeschlossen gesetzt
- SharedPoints?             int; nur bei PointsMode = Shared abgeschlossen gesetzt
```

Individuell erfasste Punkte stehen in `GameSessionPlayer.Points`. Für manuelle
Spiele genügt der allgemeine Teilnehmer.

`ScoringRulesSnapshot` hält den für diese laufende Partie relevanten **unveränderlichen** Erfassungsvertrag (`ResultMode`, `PointsMode`, negative Punkte, Gleichstände, `PointsResultMode`). Er verhindert, dass spätere Änderungen von `ManualGame` einen bereits begonnenen `Running`-/`Scoring`-Ablauf umstellen. Der Snapshot legt bei abgeschlossenen Partien außerdem die **historische Ergebnis- und Punkteart** eindeutig fest. Für abgeschlossene historische Korrekturen entscheidet die tatsächlich gespeicherte Ergebnisform, nicht die aktuelle `ManualGame`-Konfiguration.

`Placement?` bleibt ausschließlich auf dem allgemeinen `GameSessionPlayer`; es gibt weder ein doppeltes Siegerfeld noch eine zweite Platzierung. `Placement = 1` bedeutet bei kompetitiven Ergebnissen Sieg. Ein kooperativer Sieg ist **kein** `Placement = 1`: Der gemeinsam gewonnene/verlorene Ausgang wird ausschließlich als `ManualGameSession.CooperativeWon` gespeichert. `SharedPoints` gehört zur Partie, nicht zu einem Teilnehmer. Punktwerte sind **gespeicherte** ganze Zahlen, nicht aus einer spielspezifischen Formel abgeleitet. Keine frei konfigurierbare Punkteformel.

### Gültige abgeschlossene historische Ergebnisformen

- **Punkteart `None`:** `SharedPoints = null` und alle `GameSessionPlayer.Points = null`.
- **Punkteart `PerPlayer`:** alle Sessionteilnehmer haben gesetzte `Points`; `SharedPoints = null`. Auch `0` ist ein erfasster Punktwert; negative ganze Zahlen sind historisch zulässig.
- **Punkteart `Shared`:** genau ein gesetzter `SharedPoints`-Wert, alle Spielerpunkte `null`; nur für `ResultMode = Cooperative`. Auch ein gemeinsamer Wert `0` ist erfasst; negative Werte können historisch vorkommen.
- **Ergebnisart `None`:** keine Platzierungen (`Placement = null` für alle), kein kooperativer Ausgang (`CooperativeWon = null`). Individuelle Punkte oder keine Punkte sind möglich.
- **Ergebnisart `Cooperative`:** `CooperativeWon` ist `true` oder `false`; alle `Placement = null`. Der Ausgang kann ohne Punkte, mit gemeinsamen Punkten oder mit individuellen Punkten vorliegen.
- **Ergebnisart `Winner`:** `CooperativeWon = null`; alle `Placement` sind `null` oder `1`, mindestens ein `1`. Mehrere `1` sind zulässig.
- **Ergebnisart `Placements`:** `CooperativeWon = null`; alle `Placement` sind in `1..n`, mindestens ein `1`; geteilte Plätze und Lücken sind zulässig.
- Haben alle Teilnehmer Platz 1, unterscheidet ausschließlich der historische `ScoringRulesSnapshot.ResultMode` zwischen vollständigen Platzierungen (`Placements`) und reiner Siegerwertung (`Winner`). Diese historische Ergebnisart bleibt bei Korrekturen erhalten.
- Jede kompetitive Ergebnisart darf mit vollständigen individuellen Punkten oder ohne Punkte vorkommen; gemeinsame Punkte bleiben kooperativen Partien vorbehalten.
- Eine erfasste Startreihenfolge ist vollständig `1..n`; eine nicht erfasste besteht ausschließlich aus `Order = null`. Es gibt keine Mischformen.
- Farben sind optionale allgemeine Session-Daten; bei einer farblich erfassten manuellen Partie besitzt jeder Spieler eine eindeutige Farbe. Ohne Farberfassung bleibt `GameSessionPlayer.Color` für alle Teilnehmer `null`.

Für einen **neuen Abschluss** gelten zusätzlich die `ScoringRulesSnapshot`-Pflichtfelder und die damalige Gleichstands-/Negativpunkteinstellung. Während `Scoring` dürfen `CooperativeWon`, `SharedPoints`, individuelle Punkte und Platzierungen als unvollständige Zwischenstände `null` sein. Importierte `Completed`-Partien werden anhand ihrer **eigenen vollständigen Ergebnisform** und nicht gegen die heutige lokale Konfiguration validiert.

## 4. Persistenz und Historie

`ManualGame` referenziert `Game` eins-zu-eins. `ManualGameSession.GameSession` verweist auf die gemeinsame Partie mit demselben Schlüssel. Das Löschen eines manuellen Spiels ist nur ohne irgendeine Session zulässig und entfernt seine Konfiguration sowie aktuelle Gruppenzuordnungen und deren Spielvorgaben. Spiel- und Spieler-Referenzen historischer Sessions bleiben durch die allgemeinen Restrict-Regeln geschützt.
