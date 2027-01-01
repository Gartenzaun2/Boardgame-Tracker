# Boardgame Tracker – Produktspezifikation

## 1. Ziel

Boardgame Tracker erfasst, setzt fort und wertet Brettspielpartien aus. Spieler, Gruppen, Spielkontext, Partielebenszyklus und Historie sind spielübergreifend; Vorbereitung, Wertung und weitere Fachfunktionen werden von Spielmodulen ergänzt.

Integrierte Spiele sind [Arche Nova](Games/ArkNova/PRODUCT_SPEC.md) und
[Terraforming Mars](Games/TerraformingMars/PRODUCT_SPEC.md).

Diese Datei beschreibt Produktverhalten. Datenstrukturen, UI-Details, Architektur sowie Import-/Lizenzdetails stehen in ihren eigenen kanonischen Dokumenten.

## 2. Spieler

Spieler sind appweit wiederverwendbar und können regulär oder Gast sein. Umbenennen und Archivieren erhalten die Identität und Historie; Archivierung löscht keine Gruppen oder Partien.

Unter **Mitspieler → Spieler** werden Spieler angelegt und verwaltet. Standardmäßig erscheinen aktive Nicht-Gäste; **Gäste anzeigen** und **Archivierte anzeigen** sind unabhängige Screenfilter. Der Gaststatus wird beim Anlegen festgelegt und im regulären Spielereditor nicht verändert.

Spielerverwaltung ist keine Spielnavigation. Es gibt dort weder „Zuletzt gespielt“ noch Start-/Fortsetzen-Aktionen.

Bei appweit **null Spielern** startet die App ohne Onboarding-Wizard in **Mitspieler → Spieler** mit einem kurzen sichtbaren Hilfetext. Das Segment **Gruppen** ist zunächst deaktiviert. Historie und Einstellungen bleiben erreichbar, damit insbesondere ein History-Import auf einer frischen Installation möglich bleibt. Auch nach Anlage des ersten Spielers bleibt die App unter **Mitspieler → Spieler**. In der eigenständigen Spieleranlage speichert **Weiteren hinzufügen** den Spieler und öffnet einen leeren Entwurf mit zurückgesetztem Gaststatus. **Fertig** speichert und kehrt zur Spielerübersicht zurück. Zurück verwirft nur den aktuellen ungespeicherten Entwurf; bei Speicherfehler bleiben die Eingaben erhalten.

## 3. Gruppen

Eine Gruppe ist eine appweit wiederverwendbare Identität mit festem Mitgliedersatz, einer Ausgangsreihenfolge, Namen und Archivstatus. Sie kann mit **null bis beliebig vielen** Spielen verknüpft sein. Ein temporärer Gruppenstatus entfällt.

Eine Gruppe darf einem Spiel nur zugeordnet werden, wenn ihre Mitgliederzahl zwischen dessen `MinPlayers` und `MaxPlayers` liegt. Die Prüfung gilt zentral für jede neue Zuordnung, einschließlich Übernahme, Reaktivierung und Import. Historische Partien dürfen trotz abweichendem heutigem Limit bestehen; beim Import wird in solchen Fällen keine ungültige aktuelle Zuordnung angelegt. Integrierte Spiele haben feste registrierte Grenzen, manuelle Spiele konfigurierbare Grenzen (Details unter `Games/ManualGames/`).

Eine andere Spielerzusammensetzung benötigt eine neue Gruppe. Spielmodule dürfen optional spielabhängige Gruppendefaults ergänzen, ohne allgemeine Gruppendaten zu duplizieren.

**Eine Gruppe mit mindestens einer offenen Partie oder Wertung (Running/Scoring) in irgendeinem Spiel darf nicht archiviert werden.** Abgeschlossene Partien verhindern eine Archivierung nicht. Spielzuordnungen dürfen entfernt werden, solange für die konkrete Gruppe-Spiel-Kombination keine offene Partie/Wertung besteht; die Historie bleibt erhalten.

Beim Anlegen prüft die App, ob bereits eine Gruppe mit exakt der gleichen Menge an Spieler-IDs existiert; deren Reihenfolge und Name zählen dabei nicht. Die bestehende Gruppe darf übernommen, im archivierten Fall reaktiviert oder bewusst eine zweite Gruppe mit gleicher Mitgliedermenge angelegt werden. Bei Übernehmen/Reaktivieren bleiben Identität, Name, Mitglieder, Ausgangsreihenfolge und Spieldefaults erhalten. Die im Entwurf gewählten Spielzuordnungen werden vereinigt, bereits bestehende Zuordnungen nicht entfernt.

## 4. Spielkontext und Navigation

Die Hauptbereiche sind:

```text
Spielen · Historie · Mitspieler · Einstellungen
```

Ein expliziter Tap auf einen Tab öffnet dessen Root und verwirft tiefere Navigationsstacks. Ausnahme beim Wechsel zwischen Hauptbereichen: Eine noch geöffnete Partievorbereitung bleibt im Spielen-Bereich als unpersistierter Entwurf erhalten und wird bei der Rückkehr zu Spielen direkt wieder angezeigt. Ein erneuter Tap auf den bereits aktiven Spielen-Tab verwirft den Entwurf gemäß Root-Regel.

Der Spielfluss lautet **Spieleübersicht → Gruppenübersicht im Spielkontext → Vorbereitung oder offene Partie/Wertung**. Zurück aus der Gruppenübersicht führt immer zur Spieleübersicht, auch beim Direkteinstieg über den Spielen-Tab.

Bei explizitem Tap auf **Spielen** ohne die vorgenannte Vorbereitungsausnahme gilt:
1. Existieren offene Sessions (Running/Scoring) ausschließlich für **ein** Spiel, wird dessen Gruppenübersicht geöffnet – auch wenn mehrere Gruppen dieses Spiels offene Sessions besitzen.
2. Bei keinen oder bei auf mehrere Spiele verteilten offenen Sessions wird die Spieleübersicht geöffnet.

Eine bestehende Partie behält den konkret aufrufenden Screen (Gruppenübersicht oder Historie) als Rückziel. Die Ergebnisvorschau in der Partievorbereitung öffnet die historische Ergebnisansicht im Historie-Bereich; der unpersistierte Vorbereitungsentwurf bleibt gemäß der Tabwechsel-Ausnahme erhalten. Dieses Rückziel bleibt beim Wechsel zwischen Running, Scoring, Ergebnis und historischer Korrektur sowie bei erfolgreichem Verwerfen erhalten. Ein expliziter Haupttab-Tap überschreibt den Rückkontext.

Der lokale Navigationszustand darf zuletzt ausgewähltes Spiel, letzten Hauptbereich und die zuletzt explizit geöffnete offene Partie/Wertung merken. Beim App-Start wird eine weiterhin gültige gemerkte offene Partie/Wertung zuerst wiederaufgenommen, andernfalls der letzte Hauptbereich geöffnet. Für dessen Spielen-Root gilt die obige Auflösung. Ohne vorherigen Kontext startet **Spielen**, vorbehaltlich des Erststarts ohne Spieler.

Mehrere Gruppen und Spiele dürfen gleichzeitig offene Sessions besitzen, pro Gruppe-Spiel-Kombination höchstens eine. Es gibt **kein Standardspiel**.

## 5. App- und Spielmaterialsprache

App-Sprache und Spielmaterialsprache sind getrennt. App-Sprache steuert allgemeine UI-Texte; ein Spiel kann eine eigene Materialsprache anbieten.

Ohne gespeicherte Materialsprache wird die App-Sprache verwendet, wenn unterstützt, sonst die Defaultsprache des Spiels. Die Auswahl wird pro Spiel gespeichert und durch spätere App-Sprachwechsel nicht automatisch überschrieben.

Materialsprache verändert weder App-Kultur noch historische Partiedaten und wird nicht mit Partien exportiert. Namensauflösung: vorhandener Nutzername, sonst die vorhandene Übersetzung in gewählter Materialsprache, danach in unterstützter App-Sprache und zuletzt in der Default-Materialsprache des Spiels. Fehlende Übersetzungen ändern keine Contentidentitäten. Weitere Contentregeln stehen in Architektur und Datenmodell.

## 6. Spielen: Spiele- und Gruppenübersicht

Die Spieleübersicht zeigt alle sichtbaren unterstützten Spiele mit ihrem gespeicherten vollständigen Namen; der separat festgelegte Capsule-Tag wird im gemeinsamen Spielkontext verwendet. Eine offene Session/Wertung wird mit dem bestehenden nicht-interaktiven Aktiv-Symbol am Spielnamen gekennzeichnet. Unten steht **Spiel anlegen** zum Erstellen eines manuellen Spiels; vorhandene Spiele werden hier nicht bearbeitet.

Die Spieleübersicht sortiert zunächst Spiele mit offener Session/Wertung, dann nach der **zuletzt gestarteten** Partie und schließlich Spiele ohne Partien. Verborgene Spiele erscheinen in keiner regulären spielbezogenen Liste oder Auswahl. Die administrative Gesamtliste unter Einstellungen bleibt zur Reaktivierung erreichbar.

Die Gruppenübersicht eines Spiels zeigt nur **aktive und diesem Spiel zugeordnete** Gruppen. Sie sortiert zuerst Gruppen mit offener Session/Wertung dieser Spiel-Gruppe-Kombination, dann nach der zuletzt gestarteten Partie in diesem Spiel; Gruppen ohne entsprechende Partie folgen zuletzt. Tap auf eine Gruppe setzt die offene Partie/Wertung fort oder öffnet die Vorbereitung.

Unten stehen **Neue Gruppe** (links, Secondary) und **Vorhandene auswählen** (rechts, Primary). Die zweite Aktion öffnet eine Auswahl aktiver, dem Spiel noch nicht zugeordneter Gruppen innerhalb seines Spielerlimits. Tap speichert die Zuordnung und folgt ohne weitere Bestätigung demselben Ziel wie die Auswahl einer zugeordneten Gruppe. Ein Abbruch der Vorbereitung entfernt die bereits gespeicherte Zuordnung nicht. Sind keine geeigneten Gruppen vorhanden, ist diese Aktion deaktiviert.

Echte globale Leerzustände dürfen einen kurzen sichtbaren Einstiegshinweis haben:
- bei null Spielern verweist er auf die Spieleranlage; Gruppenaktionen bleiben deaktiviert;
- bei mindestens einem Spieler, aber null Gruppen verweist er auf **Neue Gruppe**; **Vorhandene auswählen** ist deaktiviert.

Existieren bereits Gruppen, aber keine für dieses Spiel zugeordnete, erscheint nur ein neutraler Leerzustand ohne Onboarding-Hilfetext. Ein allgemeiner Gruppendetail-Screen ist nicht erforderlich.

## 7. Gruppen anlegen und verwalten

Unter **Mitspieler** werden die beiden Segmente **Spieler** und **Gruppen** verwaltet; es gibt dort keine Spielstartaktionen. Gruppen werden nur über die separate Bearbeiten-Aktion editiert. In der Gruppenverwaltung werden archivierte Gruppen optional angezeigt.

Das Gruppenformular enthält in dieser Reihenfolge: **Name → feste Mitglieder mit Reihenfolge → vorhandene/neue Spieler hinzufügen → Spielezuordnungen**. Neue Spieler können im selben Entwurf mit Name und Gaststatus ergänzt werden. Bereits enthaltene Spieler werden nicht erneut angeboten. Spielauswahlen bieten nur Spiele für die aktuelle Mitgliederzahl an. Wird ein bereits gewähltes Spiel durch zusätzliche Mitglieder ungeeignet, bleibt die Auswahl sichtbar und der ungültige Entwurf wird mit lokalisierter Fehlermeldung vom Speichern ausgeschlossen.

Aus **Spielen → Spiel → Neue Gruppe** bleibt das aufrufende Spiel bis zum Abschluss der Anlage verbindlich ausgewählt. Weitere Spiele sind frei wählbar. Bei unpassender Mitgliederzahl bleibt die Auswahl erhalten und der Entwurf muss vor dem Speichern korrigiert werden. Spätere Änderungen an einer bestehenden Gruppe folgen den üblichen Zuordnungsregeln. Aus **Mitspieler → Gruppen** ist keine Zuordnung vorgegeben oder erforderlich. Nach dem Speichern, Übernehmen oder Reaktivieren geht es dort zurück zur Gruppenverwaltung.

Im Spielkontext gilt für Auswahl, Neuanlage, zusätzliche Gruppe, Übernahme und Reaktivierung dasselbe Ziel. Für genau dieses Spiel und diese Gruppe wird eine laufende Partie (Running) fortgesetzt oder die offene Wertung (Scoring) geöffnet. Nur ohne offene Partie folgt die Vorbereitung. Bei einem Fehler nach dem Speichern wird nur der Übergang mit aktuellem Ziel wiederholt.

Bei Dublette gibt es eine eigene, abbrechbare Auswahl: **Gruppe übernehmen**, bei archivierter Gruppe **Gruppe reaktivieren**, jeweils als gleichwertige Secondary-Aktion, oder **Neue Gruppe anlegen** als Secondary. Die Übernahme verwirft den neuen Entwurfsnamen und behält die bereits gespeicherte Ausgangsreihenfolge.

Bei bestehenden Gruppen sind **Name, Archivstatus, Ausgangsreihenfolge und Spielzuordnungen** bearbeitbar. Die Mitgliedermenge bleibt fest. Eine geänderte Ausgangsreihenfolge gilt überall dort, wo noch keine eigene Spielreihenfolge vorliegt. Die gespeicherten Reihenfolgen und Farben einzelner Spiele werden hier nicht bearbeitet.

Bei Archivierung und beim Entfernen einer Spielzuordnung werden die jeweiligen offenen Sessions **beim tatsächlichen Speichern erneut geprüft**; zwischenzeitlich gestartete Partien dürfen nicht durch einen veralteten Editorzustand umgangen werden.

Wird eine Spielzuordnung entfernt, entfallen nur die Vorgaben dieser Gruppe für dieses Spiel. Nach erneutem Zuordnen beginnt die Vorbereitung mit der Ausgangsreihenfolge und ohne gespeicherte Farben. Archivieren der Gruppe oder Ausblenden des Spiels erhält die Vorgaben.

Neue Spieler, Gruppe und Spielzuordnungen werden beim Speichern atomar angelegt. Abbruch hinterlässt keine neuen Spieler.

## 8. Spielerfarben als optionales Spielkonzept

Verwendet ein Spiel die gemeinsame `PlayerColor`-Semantik, definiert es seine erlaubte Teilmenge. Gruppen können optionale spielabhängige Defaultfarben halten; ohne Farbunterstützung gibt es keine Farbauswahl.

Die Vorbereitung übernimmt die für dieses Spiel zulässigen Farbvorgaben der Gruppe. Das Spiel darf fehlende Farben eindeutig vorbelegen. Die Auswahl bleibt bis zum Start im Entwurf.

Farben gehören nicht zum allgemeinen Spielerprofil und werden nicht in **Mitspieler** bearbeitet.

UI-Verhalten: [UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md). Datenmodell: [DATA_MODEL.md](DATA_MODEL.md).

## 9. Partielebenszyklus

Eine neue Partie setzt bei der Vorbereitung und erneut beim Start eine aktive, dem Spiel aktuell zugeordnete Gruppe innerhalb der Spielergrenzen voraus. Historische Partien bleiben unabhängig von heutigen Zuordnungen lesbar, korrigierbar und importierbar.

Eine neue Partie beginnt als nicht persistierter spielabhängiger Entwurf. Erst beim Start entsteht die `GameSession`. Der Entwurf enthält optional eine gemeinsame Zeitmessung; er ist keine offene Session.

Die zuletzt abgeschlossene Partie derselben Spiel-Gruppe-Kombination wird mit lokalem Datum und Uhrzeit ihres gespeicherten Zeitbeginns und, sofern vorhanden, vollständigen Platzierungen in Ergebnisreihenfolge samt vorhandenen Punkten angezeigt. Ohne vollständige Plätze gelten die tatsächlich erfassten Ergebnisarten (Sieger, kooperativer Ausgang oder individuelle/gemeinsame Punkte); ohne Ergebnisdaten bleiben Datum und Uhrzeit. Gleichstände bleiben sichtbar. Die historische Startreihenfolge ist für diese Vorschau nicht maßgeblich; die Vorschau verändert weder den Entwurf noch die Vorgaben. Die gesamte Vorschau öffnet bei vorhandener letzter Partie deren historische Ergebnisansicht. Über **Spielen** kehrt der Nutzer zur unveränderten Vorbereitung einschließlich Zeitmessung zurück. Keine Historie ergibt einen kompakten, nicht navigierbaren Leerzustand.

```text
Vorbereitung → Running → Scoring → Completed
```

Bei aktiver Reihenfolgeerfassung beginnt die Vorbereitung mit der zuletzt beim Start **für diese Gruppe und dieses Spiel** erfassten Reihenfolge. Fehlt sie, gilt die vollständige Ausgangsreihenfolge der Gruppe. Die Vorschau der letzten abgeschlossenen Partie ist davon unabhängig.

Beim erfolgreichen Start speichert die App die tatsächlich erfasste Reihenfolge und die Farben mit der Partie und aktualisiert im selben Schreibvorgang die entsprechenden Vorgaben für die nächste Vorbereitung. Für jede deaktivierte Erfassung bleiben die Partiewerte leer und die bisherigen Vorgaben erhalten. Ein Partiestart ändert niemals die Ausgangsreihenfolge der Gruppe.

Abbruch der Vorbereitung oder fehlgeschlagene Speicherung ändern keine Vorgaben. Nach erfolgreichem Start bleiben sie auch beim späteren Verwerfen, Löschen oder Korrigieren einer Partie erhalten. Ein Historienimport leitet keine Vorgaben aus Partien ab.

Beispiel für dieselbe Gruppe mit der Ausgangsreihenfolge Anna, Ben, Chris:

1. In Arche Nova startet Ben vor Chris und Anna.
2. Die erste Partie Terraforming Mars beginnt im Entwurf weiterhin mit Anna, Ben, Chris.
3. Die nächste Vorbereitung von Arche Nova schlägt wieder Ben, Chris, Anna vor.

Bei erfasster Startreihenfolge stehen zyklische Rotation um eine Position, zufällige Startspielerwahl durch zyklische Rotation (kein Durchmischen der Sitzreihenfolge) und manuelles Verschieben um eine Position zur Verfügung. Die Aktionen verändern den Entwurf, nicht die letzte Partie.

### Vorbereitende Zeitmessung und Verwaltungszeit

Die Netto-Spielzeit kann bereits vor dem eigentlichen Partiestart unabhängig von der Vollständigkeit des Entwurfs gestartet, pausiert, fortgesetzt und zurückgesetzt werden. Zurücksetzen beendet die Messung und stellt den Zustand vor dem Zeitstart wieder her, ohne andere Entwurfsdaten zu ändern. Während des Vorbereitungsentwurfs gemessene Netto-Zeit ist **Verwaltungszeit**: gemeinsame Spielzeit, die keinem Spieler zugeordnet wird. Tatsächliche Pausen zählen nicht dazu. Verwaltungszeit ist Bestandteil der Netto-Spielzeit, keine zusätzliche Dauer.

Der Zeitmessungsentwurf lebt ausschließlich so lange wie der Vorbereitungsentwurf im Speicher. Tabwechsel, Hintergrund und vorübergehende Unterdialoge erhalten ihn ohne automatische Pause; Rückkehr zeigt den laufenden oder pausierten Zustand. Wird die Vorbereitung tatsächlich verworfen (einschließlich vollständigem Prozessende), entfällt auch der Zeitentwurf. Keine separate Persistenz oder Wiederherstellung nach Prozessende.

Beim erfolgreichen Partiestart werden Zeitbeginn, Pausendaten und Verwaltungsdauer atomar mit der Session übernommen. Eine aktive Vorbereitungspause wird dabei abgeschlossen und die Uhr fortgesetzt. Ohne vorherigen Zeitstart beginnen Zeitmessung und eigentliche Partie gleichzeitig, mit Verwaltungsdauer 0. Scheitert die Startvalidierung oder das Speichern, bleibt der Entwurf unverändert und die Zeitmessung läuft nach ihrem bisherigen Zustand weiter. Ein nach dem Speichern fehlgeschlagener Navigationswechsel darf keine zweite Session oder erneute Zeitübernahme auslösen.

Bekannte positive Verwaltungsdauer zählt in der Zeitaufschlüsselung als eigener
Abschnitt. Bei manuellen Spielen ergibt sich die reine Spielzeit aus der
Netto-Gesamtdauer abzüglich dieser Verwaltungszeit. Verwaltungsdauer 0 oder unbekannt trägt keinen
Abschnitt bei. Die Verwaltungsdauer umfasst die Vorbereitung und Organisation
vor dem eigentlichen Spielbeginn und ist Bestandteil der Netto-Gesamtdauer.
Eine laufende Verwaltungsphase nach dem eigentlichen Partiestart und
Spielerzeitmessung sind nicht Teil dieses Funktionsumfangs.

Eine laufende Partie kann fortgesetzt, regulär beendet oder nach Sicherheitsabfrage verworfen werden. Beim Übergang zu `Scoring` wird die Spielendzeit festgehalten.

Laufende Partien aller Spiele können beliebig oft pausiert und fortgesetzt
werden. Die Pause hält ausschließlich die Spielzeit an. Auch pausierte Partien
können regulär beendet oder verworfen werden. Der Pausenzustand bleibt beim
Verlassen der Seite und über App-Neustarts erhalten. Ein Seiten- oder
Partiewechsel und das Schließen der App lösen keine Pause aus.
Alle Anzeigen der Gesamtspieldauer zeigen die Netto-Spielzeit einschließlich Verwaltungszeit.

Während `Scoring` dürfen unvollständige spielabhängige Zwischenstände gespeichert werden; sie zählen noch nicht als abgeschlossene Historie oder Statistik. Erst `Completed` ist das fertige Ergebnis.

Welche Daten beim Start und Abschluss erforderlich sind, bestimmt das Spielmodul.

### Live-Spielanzeige

Die Live-Spielanzeige stellt laufende Partien aller integrierten und manuellen
Spiele außerhalb der App dar: unter iOS auf dem Sperrbildschirm und in der
Dynamic Island, unter Android in einer geeigneten nativen Benachrichtigung.
Sie bietet einen direkten Einstieg in die zugehörige Partie sowie die
allgemeinen Aktionen Pause/Fortsetzen. Auf iOS und Android wird die laufende
Netto-Spielzeit bevorzugt auf volle Minuten abgeschnitten dargestellt. Wenn die
Plattform oder die Darstellungsvariante keine zuverlässige Minutenanzeige bietet,
ist ihr natives Sekundenformat zulässig. Bei diesem Fallback zeigt iOS die
laufende und pausierte Zeit im selben Format ohne Präfix und Einheit. Unter
einer Stunde erscheinen Minuten und Sekunden, danach zusätzlich die Stunden.
Pausiert bleibt der Wert stehen.
Unter Android gilt pausiert das Minutenformat der App. Die Daueranzeige
innerhalb der App bleibt minutenbasiert.

- Es wird höchstens **eine Partie** gleichzeitig angezeigt. Die zuletzt
  ausdrücklich gestartete oder fortgesetzte laufende Partie übernimmt die
  Auswahl (einschließlich expliziter Wiederaufnahme über die Spielnavigation
  und Fortsetzen der Zeitmessung). Eine nicht freigegebene Partie wird nicht
  angezeigt. Es gibt keine automatische Ersatzanzeige einer anderen offenen
  Partie und keine Auswirkung auf deren Zeitmessung oder Zustand.
- Die Anzeige wird bei Partiestart bzw. entsprechender Wiederaufnahme
  automatisch aktiviert, soweit die Einstellungen und die Plattform es erlauben. Die vorbereitende Zeitmessung aktiviert keine Live-Spielanzeige und verändert keine bestehende Anzeige.
  Verlassen der App, Sperren des Geräts und eine Zeitpause beenden sie nicht.
  Beim Übergang zu Scoring oder Verwerfen der angezeigten Partie endet sie.
- Spielmodule dürfen relevante zusätzliche Informationen und fachliche Aktionen
  im Standard anbieten oder bei Bedarf eine individuelle Darstellung verwenden.
  Manuelle Spiele leiten ihre Erweiterungen aus den vorhandenen konfigurierten
  Spielfunktionen ab, ohne eine separate Widget-Konfiguration.
- Die Anzeige nutzt nur tatsächlich erfasste Spielinformationen. Andere
  Spielaktionen bleiben bei einer Zeitpause nach denselben fachlichen Regeln wie
  in der App verfügbar. Beenden, Verwerfen und Wertung erfolgen ausschließlich
  in der App, auch bei individuellen Darstellungen.
- Wegwischen bzw. Entfernen über die Systemoberfläche blendet ausschließlich
  die Anzeige aus. Es löst weder Pause noch Spielaktionen aus. Soweit erkennbar,
  wird die Anzeige nicht unmittelbar automatisch wiederhergestellt; die
  partiebezogene Aktivierung ermöglicht eine bewusste Wiederherstellung.
- Fehlende Berechtigungen, nicht unterstützte Plattformvarianten und ein
  plattformbedingtes Auslaufen der Anzeige beeinträchtigen die Partie nicht.
  Normale Spielzustandsänderungen erfolgen lautlos; geheime Spielinformationen
  werden nicht auf dem Sperrbildschirm dargestellt.

Aktivierung: siehe Einstellungen in Abschnitt 12. Aufbau und Darstellungsvarianten:
[UI_WIREFRAME.md](UI_WIREFRAME.md).

## 10. Historie und Korrektur

Die Historie zeigt ausschließlich `Completed`-Partien, neueste zuerst, mit Filtern
nach Spiel und Gruppe. Ein sinnvoll vorhandener Spielkontext darf vorausgewählt
sein; sonst gilt zunächst „alle Spiele“. Namen werden aktuell aus Player/Group
aufgelöst; gespeicherte Placements bleiben maßgeblich.

Die Historie verdichtet die tatsächlich gespeicherte Ergebnisart wie die Vorschau
der letzten Partie. Bei reiner Siegerwertung ohne Punkte genügen alle Sieger.
Bei individuellen Punkten bleiben alle Teilnehmer sichtbar. Ohne Ergebnisdaten
zeigt die Historie die Teilnehmer, die Vorbereitung weiterhin nur den Zeitpunkt.
Keine Plätze oder Sieger aus heutigen Regeln oder bloßen Punktwerten ableiten.

In der Historie stehen gesetzte Plätze aufsteigend vor Teilnehmern ohne Platz.
Innerhalb desselben Platzes und unter Teilnehmern ohne Platz gilt die gespeicherte
Startreihenfolge, soweit vorhanden, sonst der aktuelle Name in alphabetischer
Reihenfolge. Die Vorschau verwendet für diese Gruppen immer den Namen.

Spielmodule können bis zu zwei kurze Angaben zur abgeschlossenen Partie liefern.
Nur vorhandene historische Werte verwenden. Nach einer Korrektur müssen Ergebnis
und Zusatzangaben wieder zusammenpassen.

Ein Tap öffnet die spielabhängige Ergebnisansicht. Unterstützt das Spiel historische Korrekturen, bleibt die Partie dabei `Completed`; das Spielmodul definiert die korrekturfähigen Ergebnisdaten.

Partien können nach Sicherheitsabfrage gelöscht werden. Spieler und Gruppe bleiben erhalten.

## 11. Statistik – Zielbild

Statistik ist ein späterer, von der Partienliste unabhängiger Slice. Allgemeine Zielmetriken sind Anzahl Partien, Siege, Gewinnquote und durchschnittliche Platzierung. Filter können Spiel, Gruppe, Spieler und Zeitraum umfassen. Die jeweilige Auswertung berücksichtigt nur Partien mit dafür tatsächlich vorhandenen historischen Informationen: Sieger für Siegstatistiken, vollständige Plätze für Platzierungsdurchschnitte, erfasste `Order` für Startposition/Startspieler. Fehlende Werte sind keine Niederlagen oder Nullwerte. Stichprobengrößen bleiben erkennbar; Spielmodule dürfen Dimensionen ergänzen.

## 12. Einstellungen

Allgemeine Einstellungen enthalten die App-Sprache (derzeit nur Deutsch), die Auswahl bestehender Themes, **Spiele verwalten**, die installierte Version/Build und Open-Source-Lizenzen. Spieler und Gruppen werden unter **Mitspieler** verwaltet. Ein Standardspiel gibt es nicht. Die App-Sprache und die Sprache des Spielmaterials sind getrennte Einstellungen.

Unter **Spiele verwalten** sind alle unterstützten integrierten und manuellen Spiele unabhängig von ihrer Sichtbarkeit erreichbar und standardmäßig sichtbar. Die Liste kennzeichnet manuelle und ausgeblendete Spiele. Der Eintrag öffnet die Spieleinstellungen mit **Spiel anzeigen** an erster Stelle. Verbergen ist bei einer offenen Partie/Wertung (Running/Scoring) dieses Spiels gesperrt und wird beim Speichern erneut validiert. Verborgene Spiele verschwinden aus Spielen, den Spiel-Gruppenansichten, regulären Gruppen-Spielauswahlen sowie der Historienliste und ihrem Spiel-Filter. Sessions, Ergebnisse, Zuordnungen und Defaults bleiben unverändert gespeichert; Reaktivierung macht sie wieder sichtbar. Import und Export bleiben unabhängig von dieser UI-Sichtbarkeit vollständig; die administrative Gesamtliste bleibt die Ausnahme der regulären Ausblendung.

Die Live-Spielanzeige ist global und pro Spiel standardmäßig aktiviert; beide
Einstellungen sind unabhängig speicherbar. Für eine laufende Partie gibt es
zusätzlich einen eigenen Ein-/Aus-Schalter, standardmäßig aktiv und nur
verfügbar, wenn die globale und die Spieleinstellung die Anzeige erlauben.
Die Partieeinstellung bleibt beim Verlassen der Partie und bei App-Neustart
erhalten. Keine untergeordnete Einstellung kann eine übergeordnete Deaktivierung
überschreiben. Globales Abschalten bewahrt die Spieleinstellungen; Änderungen
wirken unmittelbar auf die Anzeige der ausgewählten Partie. Aus- oder Einschalten
verändert weder die Spielzeit noch den fachlichen Zustand; erneutes Aktivieren
in der laufenden Partie wählt diese für die Anzeige aus.

Verfügbare Themes, Default, visuelle Tokens und Wechselverhalten stehen ausschließlich in [UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md).
Drittanbieter-Lizenzanforderungen stehen ausschließlich in [THIRD_PARTY_LICENSE_POLICY.md](THIRD_PARTY_LICENSE_POLICY.md).

## 13. Import und Export

Die Historie kann abgeschlossene Partien importieren und exportieren. Analyse/Vorschau schreibt nichts; erst die ausdrückliche Importbestätigung persistiert atomar. Abbruch oder Fehler hinterlassen keine Teildaten. Spielmodule liefern ihre zusätzlichen Daten über allgemeine Transfer-Erweiterungspunkte.

Historische Sessions bleiben auch dann erreichbar, wenn ihre Gruppe dem Spiel aktuell nicht mehr zugeordnet ist. Der Transfer importiert aktuelle Spielzuordnungen nur für **neu angelegte Gruppen**; Zuordnungen bereits vorhandener Gruppen bleiben unverändert.

Format, Matching, Konfliktauflösung und Transportdetails: [IMPORT_EXPORT.md](IMPORT_EXPORT.md).

## 14. Spielarten

Integrierte Spiele haben feste Modulregeln; benutzerdefinierte Spiele gehören zum eigenständigen Modul [ManualGames](Games/ManualGames/PRODUCT_SPEC.md). Alle verwenden die gemeinsamen Spiel-, Gruppen-, Session- und Historienverträge. Integrierte Spiele erhalten keinen vereinfachten manuellen Erfassungsmodus.

Dokumentationszuständigkeiten und Generalisierungstest: [README.md](README.md).
