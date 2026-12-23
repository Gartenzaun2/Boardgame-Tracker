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

## .NET 11 / MAUI 11: ausstehende Plattformabnahme

**Status:** Mac-Toolchain und iOS-Builds geprüft; Runtime-/iPhone-Abnahme offen.
SDK-/Workload-/Paketvorgaben stehen ausschließlich in `SETUP.md`.

Die Mac-Toolchain ist eingerichtet; der lokale SDK-/Workload-Pin wurde auch in
MSBuild nachgewiesen. Die nativen ARM64-Archive für Device und Simulator wurden
mit der neuen Apple-Toolchain getrennt gebaut. Simulator-Debug- und signierter
Device-Release-Build einschließlich nativer Verlinkung sind für App-Version
`0.22.8.4` (Build `139`) erfolgreich. Spätere Codeänderungen sind durch diese
Buildnachweise nicht abgedeckt. Die Updateinstallation dieser Version war
erfolgreich; iOS blockierte den anschließenden Start trotz gültiger Signatur und
passendem eingebettetem Profil mit einer Security-/Trust-Meldung.
Simulator-/iPhone-Runtime ist noch nicht abgenommen.

**Gezielte verbleibende Prüfungen:**
1. Nach unmittelbar zuvor erteilter Entwicklerfreigabe auf dem iPhone 12 Pro mit
   iOS 26.2 App-Start, alle vier Haupttabs einschließlich Reselect, Rückkehr aus
   Unterseiten und Zurücknavigation prüfen; dabei das untenstehende M-04-Gate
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
Keine dieser Runtime-Prüfungen ist durch die erfolgreichen Builds erledigt.
Das native Android-ARM64-Geräte-Gate bleibt separat bestehen. Umfang/Freigaben
richten sich nach `AGENTS.md`/`SETUP.md`; erfolgreicher iPhone-App-Start steht noch aus.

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
den verworfenen Unterstack und die passende visuelle Tabmarkierung bestätigen. Zusätzlich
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

### ViewModel- und Dialogkonsolidierung

Verbleibende mechanische Stilabweichungen innerhalb des beauftragten Scopes
gegen die aktuellen Code Guidelines prüfen und beheben, insbesondere wiederholte
Benachrichtigungsattribute, Property-Gruppierung, redundante berechnete Zustände,
XAML-Attributgliederung und Abschnittskommentare.

- Wiederholte `NotifyPropertyChangedFor`-Attribute: 25 Deklarationen in zehn
  Dateien (57 zusätzliche Attributinstanzen): `ArkNovaPreparationViewModel`
  einschließlich Spielermodell, `ArkNovaScoringViewModel` einschließlich
  `.PhotoRecognition.cs`, `ArkNovaSpecialCardEditorViewModel`,
  `ArkNovaTieResolutionViewModel`, `ManualParticipantViewModel`,
  `ManualPreparationViewModel`, `ManualRunningViewModel`,
  `ManualScoringViewModel` und `GroupPlayerItemViewModel`. Vor der Korrektur
  den aktuellen Bestand abgleichen; Benachrichtigungsziele und Semantik erhalten.
- Einzeilige expression-bodied Methodendeklarationen: statische Suche ergab
  61 Prüfkandidaten in App, Application und Core. Methoden von Konstruktoren
  und anderen Deklarationen unterscheiden; nur wirkliche Formatabweichungen
  beheben.
- Reine öffentliche Busy-Negationen `IsIdle` in
  `ArkNovaSpecialCardEditorViewModel`, `ArkNovaSpecialCardsViewModel` und
  `ArkNovaPlayerScoringViewModel` abbauen. Die zusammengesetzte Sperre
  in `ArkNovaScoringViewModel` nicht mechanisch gleich behandeln.
- Eigene Overlays zur Zooplan-, Sonderkarten-, Symbol- und Fotoauswahl/-prüfung
  sowie zur Farbauswahl in `ManualPreparationViewModel` nach der Enum-Regel
  konsolidieren. Lokale Item-Aufklappzustände und technische Modalflags
  getrennt halten.
- Reine Weiterleitungs-Handler in `ManualPreparationPage` (Drehen,
  Zufallsreihenfolge, Farbauswahl) und `ArkNovaPreparationPage` (u. a.
  Zoopläne ziehen) durch direkte Commands ersetzen; Animationen und echte
  Framework-Mechanik bleiben in der Page.
- Nicht offensichtliche gespeicherte Ablaufzustände mit erklärender XML-Summary
  dokumentieren, z. B. `_startedSessionId` in `ManualPreparationViewModel`.
  Bei XAML-Abschnitten und Member-Reihenfolge nur konkreten Lesbarkeitsbedarf
  korrigieren, keine starre Sortierung.

Konkrete Befunde aus der statischen Codeanalyse:

- `ArkNovaScoringViewModel` / `ArkNovaScoringPage`: Abschlusszustand und
  Navigation-Retry nach erfolgreicher Speicherung absichern. Gegenseitig
  ausschließende Unterdialoge über einen gemeinsamen Enum modellieren und
  konkurrierende Sperrzustände prüfen.
- `ArkNovaPreparationViewModel` / `ArkNovaPreparationPage`: Ladekennung erst
  nach vollständig erfolgreichem Laden setzen, damit fehlgeschlagene
  Ladeversuche wiederholt werden können. Reine Weiterleitungs-Handler durch
  direkte Command-Bindings ersetzen; tatsächliche View-Mechanik erhalten.
- `ArkNovaSpecialCardEditorViewModel` / zugehörige Page: Im Rahmen der oben
  vorgesehenen Navigationskonsolidierung Callback-Navigation, konkurrierende
  Sperrzustände und indirekte Command-Ausführung bereinigen. Den technischen
  Speicherzustand `IsSaved` einheitlich als `IsSaveCompleted` benennen.
- `ArkNovaSpecialCardsViewModel`: Während einer laufenden Ladeoperation
  eintreffende Filteränderungen berücksichtigen, damit Filterzustand und
  angezeigte Liste nicht auseinanderlaufen. Die vorhandene Reload-Logik des
  `PlayerListViewModel` als Orientierung prüfen; keine neue Infrastruktur
  allein für diesen Fall einführen.

Die funktionalen Befunde vor Umsetzung gezielt gegen den aktuellen Code bestätigen.
Autosave-, Flush-, Korrektur- und Spielabschlusssemantik erhalten.

### Weitere bereits angesprochene Aufräumarbeiten

- `GamesPage`: `_creation` in einen sprechenden fachlichen Navigationsnamen ändern (Arbeitsvorschlag `_gameCreationNavigation`, `OpenCreateAsync()` → `NavigateToCreationAsync()`), sofern dies nach der Entscheidung zum zentralen Navigationsservice noch fachlich passt. Kein paralleles zweites Navigationsmuster etablieren.
- Bei UI-Taps/Commands vorhandene gebundene Objekte über `{Binding .}` weitergeben statt IDs zu übergeben und später unnötig neu zu suchen; Prüfungen gegen fremde Objekte erhalten. Nur dort nacharbeiten, wo die aktuelle Pilotüberarbeitung es noch nicht abdeckt.
- Kurzkommentare für tatsächlich erklärungsbedürftige Framework-Overrides (z. B. `OnAppearing` mit Modal-Guard) konsistent anwenden, keine trivialen Kommentare einführen.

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
