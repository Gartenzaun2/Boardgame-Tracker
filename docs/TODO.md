# Boardgame Tracker – Offene technische Schulden

Diese Datei ist die **technische Aufgabenliste** für Soll-/Ist-Abweichungen
bestehender Features, Fehler, technische Schulden, technische Nacharbeiten und
offene technische Nachweise. Sie umfasst auch technische Verbesserungen ohne
neues Produktverhalten.

Zukünftige Produktfeatures und funktionale Erweiterungen gehören ausschließlich
in [ROADMAP.md](ROADMAP.md). Die Abgrenzung steht in [README.md](README.md).
Diese Datei wird nicht bei normalen Aufgaben vorsorglich gelesen. Neue Einträge
nur aufnehmen, wenn ein konkreter technischer Punkt bewusst offen bleibt.
Erledigte Einträge entfernen; relevante Historie gehört in Git/CHANGELOG.

## Live-Spielanzeige – ausstehende Plattformnachweise

Der separate iOS-Spike hat Sperrbildschirmanzeige, Minutenwechsel und Fortsetzen
nach Prozessende auf dem iPhone nachgewiesen ([0.25.5.1](../CHANGELOG.md#02551--2026-12-23)).
Die folgenden Prüfungen betreffen die reguläre App-Integration.

- Mit neuen Testpartien in Arche Nova und ManualGames auf dem iPhone die
  Sperrbildschirmanzeige, Nettozeit, Pause und Fortsetzen in beiden Richtungen,
  den Intent nach bestätigtem Prozessende, Direkteinstieg bei warmem und kaltem
  Start, Partiewechsel, Freigaben, Entfernen und Reaktivieren, Theme-Wechsel
  sowie das Ende bei Scoring und Verwerfen abnehmen.
- Die drei Dynamic-Island-Varianten auf geeigneter Hardware oder im Simulator
  prüfen. Das iPhone 12 Pro besitzt keine Dynamic Island.
- Unter Windows den verwalteten iOS-Build der regulären App mit
  Live-Activity-Integration ohne lokales Xcode prüfen.

## .NET 11 / MAUI 11: ausstehende Plattformabnahme

Mac-Toolchain, iOS-Builds und der App-Start auf dem iPhone sind belegt. Der
Gerätenachweis zur Fotoanalyse unter .NET 11 ist in
[0.23.2.0](../CHANGELOG.md#02320--2026-11-17) dokumentiert. Die vollständige
Plattformabnahme steht aus. Toolchain-Vorgaben stehen in [SETUP.md](../SETUP.md).

**Gezielte verbleibende Prüfungen:**

1. Nach unmittelbar zuvor erteilter Entwicklerfreigabe auf dem
   [iOS-Abnahmegerät](../SETUP.md#plattformkompatibilität) alle vier
   Haupttabs einschließlich Reselect, Rückkehr aus Unterseiten und Zurücknavigation
   prüfen; dabei das untenstehende M-04-Gate
   einbeziehen. Safe Areas, helles/dunkles Theme und Layout kontrollieren.
2. ManualGames-Punkteeingabe einschließlich negativer Zahlen sowie NumberWheel,
   Kamera, Fotobibliothek und native Ark-Nova-Fotoerkennung prüfen.
3. SQLite-Laden/-Speichern und Updateinstallation über den vorhandenen Datenbestand
   ohne Verlust prüfen; Import-/Exportvertrag unverändert erhalten.
4. iOS-Release-Runtime mit CoreCLR/ReadyToRun und EF-Reflexion/Trimming gezielt
   abnehmen. Erst mit belegtem Ersatz weitere Shell-/Tastatur-/Trimming- oder
   Symbolstrip-Sonderkonfiguration entfernen.

**Abbruchkriterien:** inkompatibler Toolchain-Satz, fehlerhafte native Verlinkung,
Startup-/Release-Fehler, Datenverlust oder fehlerhafte Navigation/Interop.
Das native Android-ARM64-Geräte-Gate bleibt separat bestehen. Umfang und
Freigaben richten sich nach `AGENTS.md` und `SETUP.md`.

## Plattformnachweise

### iOS M-04: Native Haupttabzuordnung zur Laufzeit verifizieren

**Status:** Runtime-Verifikation offen

**Ist:** Der iOS-`ThemeShellRenderer` ordnet einen Tap auf die native `UITabBar` über
direkte `UIControl`-Subviews, deren Positionen (`Frame.X`) und eine RTL-Umkehr den
`ShellSection`-Tabs zu. Diese Zuordnung ist durch die öffentliche UIKit-Schnittstelle
nicht garantiert. Statische Prüfungen und vorhandene Navigationstests bestätigen
keinen konkreten Fehlablauf, können die native Trefferzuordnung aber nicht belegen.

**Ziel:** Sobald das MacBook wieder verfügbar ist, die aktuelle App auf einem
iOS-Simulator oder iPhone gezielt prüfen: aus Unterseiten alle vier Haupttabs
antippen, auch den bereits aktiven Tab erneut wählen; jeweils den richtigen Root,
den gemäß Produktregel verworfenen bzw. bei Hauptbereichswechsel erhaltenen
Vorbereitungs-Unterstack (inklusive Zeitentwurf) und die passende visuelle
Tabmarkierung bestätigen. Zusätzlich
RTL und ein breiteres Layout prüfen, soweit in der Testumgebung möglich. Nur bei
reproduzierbarem Fehler die konkrete Tab-/Gestenzuordnung korrigieren; kein
vorsorglicher Renderer-Umbau.

**Freigabe:** Unmittelbar vor jedem Simulator- oder Gerätelauf die ausdrückliche
Entwicklerfreigabe einholen. Bis dahin M-04 nicht als erledigt betrachten.

### ManualGames: Punkteingabe vor dem manuellen Mobiltest

Auf iOS die Minus-Eingabe über `NumbersAndPunctuation`, auf Android über die
vorzeichenbehaftete Ganzzahltastatur mit der tatsächlich verwendeten Tastatur prüfen.
Offen sind Eingabe von `-`, `-1`, `0`, Löschen zum leeren Zwischenstand, Paste,
Fokus beim Tippen sowie Ablehnung negativer Werte bei deaktivierter Option.
Die `int`-Validierung ist automatisiert prüfbar; die angebotenen Tasten und das
Fokusverhalten sind erst auf dem Gerät nachgewiesen. Kein Gerätelauf für diesen Patch.

### Android ARM64: nativer Gerätelauf

**Status:** offen

**Ist:** Der native Mobile-CV-Pfad ist fachlich freigegeben. Ein tatsächlicher
Android-API-30-x64-App-/Interop-/Review-/Persistenzlauf ist vorhanden. Der
vollständige iOS-Simulator-Build-/Runtime-/CV-Ergebnisnachweis ist ebenfalls
erbracht und fachlich akzeptiert. Ein echter Android-ARM64-Gerätelauf der nativen
Integration fehlt weiterhin.

**Ziel:** Den bestehenden produktiven Android-ARM64-Pfad einmal auf einem echten
geeigneten Gerät technisch ausführen und bestätigen, dass App-/Interop-/native
Engine-Lauf ohne plattformspezifischen technischen Fehler funktioniert. Dies ist
kein neues CV-Forschungs- oder Produktfreigabegate und darf keine Optimierung oder
Parameteränderung auslösen.

## Arche Nova – CV-Datensammlung

### Default vor dem ersten 1.0-Build bewusst umstellen

**Status:** vor 1.0 erforderlich

Der feste Default der lokalen Bilderkennungsdatensammlung ist in der internen
Pre-1.0-Testphase aktiv. Unmittelbar vor dem ersten 1.0-Build und vor regulärer
externer Verteilung muss dieser Default bewusst auf deaktiviert geändert werden.
Keine Laufzeitentscheidung anhand der App-Version einführen; bestehende ausdrücklich
gespeicherte Nutzerauswahlen erhalten.

## Architektur

### Weitere Editierdialoge auf den gemeinsamen Navigationsvertrag umstellen

`INavigationService` mit Shell-Adapter ist vorhanden. `EditGroup` und `EditPlayer`
verwenden XAML-Commands, ViewModel-gesteuertes Speichern und Navigation mit
Inline-Fehlern sowie Navigation-Retry ohne erneuten Write. Die Spielauswahl im
Gruppeneditor aktualisiert ihre gefilterten Ansichten nach erfolgreichen Commands.

Weitere Editierdialoge nur in ausdrücklich beauftragten Folgeschritten auf diesen
Ablauf umstellen. Verbleibende `SavedAsync`-Callbacks und Page-Navigationsabläufe
jeweils anhand ihrer tatsächlichen Verantwortung prüfen; Spielnavigation und
Sonderaktionen dabei erhalten. Die abgeschlossene Pilotumstellung ist keine
Freigabe für ein projektweites Refactoring.

### Verbleibende Stil- und Plattformprüfungen

- In `LiveGameSwitch` und `ArkNovaScoringViewModel.CompleteText` die verschachtelte
  Wertauswahl bei der nächsten Bearbeitung entflechten. Die Priorität von
  globaler Einstellung, Spiel und Partie bzw. abgeschlossenem Speichern und
  historischer Korrektur muss erhalten bleiben.
- In `ManualHistoricalResultTests`, `ManualTransferTests` und
  `PlayerManagementTests` die verbleibenden verschachtelten Fallunterscheidungen
  für Ränge und Testzeitpunkte durch explizite Falldaten ersetzen. Die
  resultierenden Kombinationen einschließlich fehlender Platzierungen erhalten.
- Android `ThemeShellRenderer.MainTabRenderer` (CS9107) prüft den Shell-Kontext
  beim Tab-Tap. Klären, ob der Basistyp den benötigten Kontext bereits zugänglich
  macht. Beim iOS-`NumberWheelHandler` (CS8601) die mögliche Nullrückgabe der
  Farbkonvertierung für wiederverwendete Zeilen prüfen. Die Darstellung und
  Tab-Navigation bei der jeweiligen Plattformabnahme nachweisen.

### Ark-Nova-Buildverdrahtung in der allgemeinen App-Projektdatei

**Status:** beobachten / bei weiterem Wachstum auslagern

`src/BoardgameTracker.App/BoardgameTracker.App.csproj` bindet Ark-Nova-native Assets,
Buildverzeichnisse und native Bibliotheken direkt ein.

**Ziel:** Die App-Projektdatei darf als Hostintegrationspunkt Spielassets paketieren.
Wenn die spielabhängige Buildkonfiguration weiter wächst, soll sie in eine
modul-eigene importierte Builddatei unter `Games/ArkNova/` ausgelagert werden,
damit die allgemeine Projektdatei übersichtlich bleibt.

## Spielereditor: zurückgestellte Prüfungen

### MAUI-System-Zurücknavigation gezielt überprüfen

Bei einer späteren Plattformmodernisierung verifizieren, ob
`OnBackButtonPressed()` unter MAUI 11 auf Android und iOS die gewünschten
System-Zurückaktionen einschließlich Gesten zuverlässig erfasst. Bestehende
Speicher-/Navigationssperren erhalten; keine vorsorgliche Änderung ohne
nachgewiesenes Problem. Geräte- und Simulatorläufe nur mit gesonderter Freigabe.

### AsyncOperationGate: optionaler Lesbarkeitstest (zurückgestellt)

Einen kleinen Gate-Prototyp zuerst nur am Spielereditor erwägen, **nach** der
vereinbarten Codestyle-Überarbeitung. Ziel wäre weniger wiederholte Busy-/
`try/finally`-Verwaltung bei gleicher Nebenläufigkeits- und Fehlersemantik.
Nicht pauschal auf ViewModels mit Autosave, Flush oder eigener Semaphore-Logik
übertragen; nur übernehmen, wenn der Gesamtcode verständlicher wird.
