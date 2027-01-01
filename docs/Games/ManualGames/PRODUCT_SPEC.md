# Manuelle Spiele – Produktspezifikation

## 1. Geltungsbereich

`ManualGames` verwaltet beliebig viele vom Benutzer angelegte Spiele. Jedes hat eine eigene Konfiguration, aber alle verwenden denselben ManualGames-Erfassungs- und Ergebnisablauf. Es ist **kein** vereinfachter Modus eines integrierten Spiels und keine generische Spielregeln-Engine.

Gemeinsame Identitäten, Gruppen, Sessions, Farben, Historie, Navigation und Sichtbarkeit: [../../PRODUCT_SPEC.md](../../PRODUCT_SPEC.md). Fachliche Werte: [DATA_MODEL.md](DATA_MODEL.md).

## 2. Anlegen und Verwalten

- **Spiel anlegen** ist über die Spieleübersicht erreichbar; dort gibt es keine Bearbeiten-Aktion an Spielkacheln.
- Bearbeiten erfolgt über **Einstellungen → Spiele verwalten → [Spiel]**, wie bei integrierten Spielen. Dort steht **Spiel anzeigen** zuerst. Liste: Name, Kennzeichnung „Manuelles Spiel“ und bei ausgeblendeten Spielen „Deaktiviert“.
- Spielname und kurzer Capsule-Tag sind beim Anlegen verpflichtend und später änderbar; der Name ist unter manuellen Spielen nach `Trim` und `OrdinalIgnoreCase` eindeutig. Ein gleichnamiges integriertes Spiel ist zulässig. Für den Capsule-Tag gilt nach `Trim` die bestehende Transfer-Stringgrenze von höchstens 1.000 Zeichen. Bereits gespeicherte längere Inhalte werden nicht gekürzt; ihr Export wird mit einem Fehler abgelehnt.
- `MinPlayers` ist zunächst 1, `MaxPlayers` frei wählbar bis 12. Das Maximum bleibt nach Anlage unveränderlich. Eine Änderung des Minimums darf bestehende Gruppenzuordnungen nicht ungültig machen.
- Ein manuelles Spiel darf ausschließlich gelöscht werden, wenn keine Session irgendeines Status existiert. Zugehörige `GroupGame`-Zuordnungen, Konfigurationen, spielbezogene Gruppenvorgaben und Sichtbarkeits-Preferences werden entfernt, nie aber die referenzierten Gruppen oder Spieler. Andernfalls ist die Löschaktion gesperrt; **Spiel anzeigen** kann stattdessen deaktiviert werden. Löschen benötigt eine Sicherheitsabfrage.

## 3. Konfigurierbare Erfassung

Die Wertung wird über höchstens drei Lookups und zwei kontextabhängige Schalter konfiguriert:

- **Ergebnisart** (`ManualResultMode`):
  - **Nur erfassen** (`None`): Partie ohne Sieger, Platzierungen oder kooperatives Ergebnis dokumentieren; individuelle Punkte sind optional.
  - **Kooperativ** (`Cooperative`): ein gemeinsames Partieergebnis **gewonnen/verloren** für alle Teilnehmer, ohne Einzelgewinner oder Platzierungen.
  - **Sieger** (`Winner`): einen Sieger oder bei erlaubten Gleichständen mehrere Sieger erfassen, ohne vollständige Platzierungen.
  - **Platzierungen** (`Placements`): jedem Teilnehmer einen vollständigen Platz zuweisen; Gleichstände sind je nach Einstellung möglich.
- **Punkte** (`ManualPointsMode`): **Keine** (`None`), **Pro Spieler** (`PerPlayer`) oder **Gemeinsam** (`Shared`). Gemeinsame Punkte sind ausschließlich bei `Cooperative` zulässig; in allen anderen Ergebnisarten stehen nur „Keine“ und „Pro Spieler“ zur Auswahl. Erfasste Punkte sind ganze Zahlen, einschließlich `0`.
- **Negative Punkte erlauben** ist nur bei `PointsMode != None` wirksam, unabhängig davon, ob Punkte gemeinsam oder pro Spieler erfasst werden.
- **Gleichstände erlauben** ist nur bei `Winner` und `Placements` relevant. Für `Cooperative` und `None` existieren keine Platzierungsgleichstände.
- **Wertung aus Punkten** (`ManualPointsResultMode`): **Manuell**, **Höchste gewinnt** oder **Niedrigste gewinnt**. Diese Auswahl ist ausschließlich bei `Winner` oder `Placements` zusammen mit `PerPlayer` verfügbar. Bei automatischer Ermittlung bestimmt die Ergebnisart, ob nur Sieger oder vollständige Platzierungen abgeleitet werden. Kooperative Ergebnisse werden niemals aus Punkten abgeleitet.

Beim Anlegen eines manuellen Spiels gelten diese **Standardwerte**: Ergebnisart **Platzierungen**, Punkte **Pro Spieler**, **Negative Punkte erlauben** aktiviert, **Gleichstände erlauben** aktiviert und **Wertung aus Punkten** **Höchste gewinnt**. In der Wertung bleiben **Ergebnisart** und **Punkte** immer sichtbar; alle übrigen Optionen erscheinen nur, wenn sie fachlich relevant sind. Die Auswahl einer anderen Ergebnisart verändert die im Punkte-Lookup angebotenen Werte; ungültige Kombinationen können nicht gespeichert werden. Vorübergehend ausgeblendete Eingaben können im noch nicht gespeicherten Editorentwurf erhalten bleiben, sind jedoch fachlich unwirksam und werden beim Speichern normalisiert.

**Spielerreihenfolge erfassen** und **Spielerfarben erfassen** sind zwei unabhängige Schalter im Abschnitt **Partievorbereitung** derselben Spielanlage-/Bearbeitungsseite, nicht Teil der Wertung. Bei aktiver Farberfassung benötigt jeder Teilnehmer eine eindeutige Farbe aus dem gemeinsamen 12er-Katalog; die erlaubte Teilmenge wird pro Spiel festgelegt.

Anfangs sind alle Farben erlaubt. Die gespeicherte Auswahl umfasst mindestens
`MaxPlayers` Farben. Abschalten der Erfassung erhält die Auswahl. Erhöht sich
die maximale Spielerzahl im Anlageentwurf über die Zahl der gewählten Farben,
gilt beim Speichern:

- Bei aktiver Erfassung muss der Benutzer die Auswahl vorher ergänzen.
- Bei ausgeschalteter Erfassung ergänzt die App nur die fehlende Anzahl aus
  den freien Katalogfarben in Enum-Reihenfolge. Alle gewählten Farben bleiben
  erhalten. Bis zum Speichern bleibt der Entwurf unverändert.

Änderungen betreffen nur neue Vorbereitungen, weder laufende noch historische
Partien oder deren Korrektur.

Änderungen der Erfassungsregeln gelten nur für neue Partien. Laufende Partien behalten die für ihren Start gültigen Regeln. Historische Ergebnisse, Wertungsarten und Farben werden weder gelöscht noch automatisch umgerechnet. Beim Bearbeiten historischer Partien bleiben die vorhandenen Ergebnisarten bearbeitbar, unabhängig von der aktuellen Konfiguration; nicht historisch vorhandene Ergebnisarten werden dadurch nicht nachträglich angelegt.

## 4. Partievorbereitung und Laufzeit

Die Vorbereitung startet mit den Teilnehmern der gewählten Gruppe und nutzt die gemeinsame Vorschau der letzten Partie sowie die gemeinsame vorbereitende Zeitmessung.

Bei aktivierter Reihenfolge gelten die allgemeinen Reihenfolgeaktionen. Ohne Erfassung erscheinen die Spieler alphabetisch ohne Positionsnummern und Reihenfolgeaktionen. Die Partie erhält keine Startreihenfolge. Eine bestehende Vorgabe für dieses Spiel bleibt erhalten.

Bei aktiven Farben: vollflächig eingefärbte Spielerkacheln, Palette und eindeutige Farbvergabe. Zuerst alle weiterhin erlaubten Gruppenfarben reservieren. Nur erlaubte Farben anbieten und fehlende oder ausgeschlossene Vorgaben aus freien erlaubten Farben in der Enum-Reihenfolge (`Blue`, `Yellow`, `Red`, …) ergänzen; Farbwechsel bei bereits belegter Farbe tauscht die Zuordnung. Defaults ändern sich erst beim erfolgreichen Partiestart. Ohne Farbunterstützung bleiben Kacheln neutral.

Die laufende Partie zeigt nur die Spieler, ihre gegebenenfalls erfassten Farben und Reihenfolge sowie die kompakte Spieldauer im gemeinsamen Header. Kein Spieler-Timer, keine Punkte-, Runden- oder Zug-Eingabe. **Partie beenden** fixiert die Endzeit; **Partie verwerfen** erfordert eine Sicherheitsabfrage. Beide Aktionen stehen nebeneinander gemäß gemeinsamem UI-Vertrag.

## 5. Wertungsabläufe

Nach dem Beenden erscheinen **nur** benötigte Schritte, ohne zusätzliche Prüfseite:

1. **Nur erfassen:** Bei `PerPlayer` ein einfaches Ganzzahl-Eingabefeld je Spielerkarte; ohne Punkte folgt direkt das Ergebnis.
2. **Kooperativ:** Ein einziger Wertungsscreen mit Switch **Gewonnen** (`an` = gewonnen, `aus` = verloren). Je nach `PointsMode` zusätzlich **kein** Punktfeld, **ein gemeinsames** Ganzzahlfeld oder **ein Ganzzahlfeld je Spielerkarte**. Es gibt weder Einzelgewinner-/Platz-Auswahl noch eine automatische Wertung aus Punkten. Die Seite schließt direkt mit **Wertung abschließen** ab.
3. **Sieger/Platzierungen:** Zuerst bei `PerPlayer` die individuellen Ganzzahlfelder; danach höchstens **eine** der Alternativen:
   - **Sieger auswählen** bei manueller Siegerwertung: genau ein Sieger, bei erlaubten Gleichständen auch mehrere.
   - **Plätze zuordnen** bei manueller vollständiger Platzierung: jeder Teilnehmer bekommt einen Platz; Gleichstände nur bei entsprechender Einstellung.
   - **Gleichstand auflösen** bei automatischer Ableitung und tatsächlich relevanten Punktgleichständen.
4. Die letzte benötigte Eingabe endet mit **Wertung abschließen** und öffnet unmittelbar **Ergebnis**. Fehlt jeder Wertungsschritt, erscheint direkt das Ergebnis; der technische Statusweg `Running → Scoring → Completed` bleibt erhalten.

Punktefelder sind einfache Ganzzahl-Eingaben ohne Spinner; für einen Abschluss müssen **alle** konfigurierten Punkte gesetzt sein (bei gemeinsamer Punktzahl genau ein Wert, sonst sämtliche Spielerwerte). `0` ist gesetzt, ein leeres Feld nicht. Negative Werte sind nur bei der für die Partie gültigen Einstellung erlaubt.

Bei automatisch **nur** ermittelten Siegern ist ausschließlich ein Gleichstand um die beste Punktzahl relevant. Der Nutzer wählt einen Gewinner oder – falls erlaubt – mehrere Gewinner aus den punktgleichen Kandidaten. Bei automatisch **vollständig** ermittelten Platzierungen wird jeder Gleichstandsblock nur innerhalb seines eigenen aus den Scores bestimmten Platzbereichs aufgelöst, wie bei Arche Nova; unbeteiligte Spieler und Punkte bleiben unverändert. Geteilte Plätze und Ranglücken sind möglich.

Unvollständige Eingaben dürfen während `Scoring` zwischengespeichert und fortgesetzt werden; sie gelten noch nicht als abgeschlossene Wertung. Vor `Completed` müssen alle für **diese Partie** konfigurierten Angaben vollständig und gültig sein. Auch eine begonnene Wertung kann nach Sicherheitsabfrage verworfen werden.

## 6. Ergebnis, Historie und Statistik

Das Ergebnis zeigt ausschließlich die tatsächlich vorhandenen Daten: Datum, Dauer, optionale historische Reihenfolge, optionale Farben, gegebenenfalls individuelle oder gemeinsame Punkte und entweder vollständige Plätze, Sieger mit Pokal oder den **kooperativen Partieausgang** („Gemeinsam gewonnen“/„Gemeinsam verloren“). Für kooperative Partien werden keine Sieger oder Plätze einzelner Teilnehmer erzeugt. Kein nachgeschalteter Prüfschritt. Historische Korrekturen folgen dem gemeinsamen Ergebnis-/Bearbeitungsmuster: Kooperatives Gewonnen/Verloren und die jeweils historisch vorhandene Punkteart sind korrigierbar.

Auswertungen berücksichtigen nur Partien mit den jeweils benötigten historischen Informationen: Teilnahme benötigt nur `Completed`; kompetitive Siegerstatistiken benötigen tatsächlich erfasste Sieger; durchschnittliche Platzierung benötigt vollständige Platzierung; individuelle Punktauswertungen benötigen vollständige Spielerpunkte. Kooperative Siege/Niederlagen und gemeinsame Punkte sind getrennte Auswertungsdimensionen und werden **nicht** als kompetitive Einzelsiege, Einzelplatzierungen oder individuelle Punkte umgedeutet. Fehlende Werte sind **nicht** als Niederlage, Platz oder null Punkte zu interpretieren.

Import und Export: [IMPORT_EXPORT.md](IMPORT_EXPORT.md). Die aktuelle Spielkonfiguration darf historisch gültige importierte Ergebnisse nicht einschränken.
