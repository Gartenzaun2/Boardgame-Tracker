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

## Gemeinsame Partieteilnehmer und spielbezogene Gruppenvorgaben

Den Stand 0.28.9.4 auf das [Datenmodell](DATA_MODEL.md) und die
[Vorbereitungsregeln](PRODUCT_SPEC.md) umstellen.

- Spielabhängige Partial-Member von gemeinsamen Entities in die zuständigen
  Module verlagern. Navigationen, EF-Mappings und Ladepfade einschließlich
  Wertung, Zwischenständen, Historie, Korrektur und Transfer anpassen.
- Historische Farben aus `GameSessionPlayerColor` und Einzelpunkte aus
  `ManualGameSessionPlayer` und `TerraformingMarsGameSessionPlayer` anhand
  beider Schlüsselteile übernehmen. `null`, Nullpunkte und negative Werte
  unterscheiden. Die TFM-Zusätze samt Corporation erhalten. Erst nach
  geprüfter Übernahme entfallende Tabellen und Spalten entfernen.
- Übergangsvorschlag für Bestandsdaten vor Umsetzung bestätigen. Die bisherige
  Gruppenreihenfolge als Ausgangsreihenfolge erhalten. Aus ihr lässt sich
  keine verlässliche Reihenfolge je Spiel rekonstruieren. Bestehende Farben
  aus `GroupGamePlayerColor` für gültige Zuordnungen übernehmen. Verwaiste
  Vorgaben vorab erkennen und die Behandlung klären. Bei unklarer Zuordnung
  kontrolliert abbrechen. Keine gelöschten Spielzuordnungen wieder anlegen.
- Den vollständigen Schemavergleich des TFM-Upgrades berücksichtigen. Solange
  der unten genannte Übergang benötigt wird, sowohl den Bestand mit gemeinsamer
  TFM-Materialtabelle als auch den getrennten Stand 0.28.9.4 absichern.
  Sicherung, Wiederherstellung und Gerätefreigabe gemäß [SETUP.md](../SETUP.md).
- Mit SQLite Neuinstallation, unterstützte Upgrades, Fremdschlüssel,
  Rollback und erneuten Start prüfen. Zwei Spiele derselben Gruppe, teilweise
  deaktivierte Erfassung, Positions- und Farbtausch, fehlgeschlagenen Start
  und Entfernen mit erneuter Zuordnung testen. Historische Ergebnisse und
  bestehende v3-Dateien aller Module vor und nach dem Übergang abgleichen.

## Terraforming Mars – temporäres SQLite-Upgrade

Die Entwicklungsinstallationen mit gemeinsamer Materialtabelle benötigen noch
das [Upgrade ab 0.28.9.4](../SETUP.md#temporäres-tfm-upgrade-ab-02894).
Nach separater Gerätefreigabe je Installation den Sicherungszugriff, das Update
über den Bestand und den erneuten Start prüfen. Eigene und archivierte Inhalte,
Planaktivierung, laufende und abgeschlossene Partien samt Zeiten und Ergebnissen
sowie Daten anderer Module abgleichen.

Bei der nächsten Schemaänderung den Restbedarf prüfen. Sobald keine relevante
Installation den Übergang mehr benötigt, `TerraformingMarsMaterialUpgrade`,
Registrierung, spezifische Tests samt altem SQL-Schema und Projektverweisen
sowie die temporären Setup-Hinweise entfernen. Sicherungsdateien erhalten.

## Partieansichten – ausstehende Plattformnachweise

- Auf Android und iOS in allen drei Modulen Titel, Metadaten und Wertung der
  letzten Partie antippen. Den direkten Einstieg in das historische Ergebnis,
  den inaktiven Leerzustand und die Rückkehr über **Spielen** mit unveränderten
  Eingaben, Reihenfolge, Auslosungen und laufender bzw. pausierter Uhr prüfen.
  In hellen und dunklen Themes prüfen, dass die Vorschau beim Antippen flach
  bleibt. Bei großer Schrift lange Ergebniszeilen und die vollständige Ansage
  einschließlich Siegerkennzeichnung mit VoiceOver und TalkBack abnehmen.
- Die laufende Arche-Nova-Partie mit vier Spielern bei Standardschrift prüfen.
  Auf schmalen Geräten und bei großer Systemschrift Zooplangrafiken, Umbrüche
  sowie die Ergebniszeilen mit vollständigem Zooplannamen und optionalem Ruf
  prüfen. Die Ergebnis-Zeitübersicht auf iOS und Android in beiden Layouts mit
  großer Schrift und hellen sowie dunklen Themes abnehmen. Im kompakten Layout
  mit zehn Generationen Spaltenbreite, abgerundete Balken, Klemmbrett und
  Info-Dialog prüfen. VoiceOver und TalkBack sollen die vollständige Bedeutung
  von Symbol und Generationskürzel ansagen.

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
- TFM-Widget mit Xcode bauen und auf dem [Abnahmegerät](../SETUP.md#plattformkompatibilität)
  mit neuen Testpartien prüfen. Geräteläufe jeweils erst nach ausdrücklicher Freigabe.
  - Start und Wiederaufnahme prüfen. Auf dem Sperrbildschirm müssen Nettozeit,
    farbiges G1 und Draftkette mit fünf langen Namen (Vollbreitenzeile unter
    dem Kopfbereich, maximal zwei Zeilen, keine Wiederholung des Startspielers,
    vollständig per VoiceOver) bzw. Startspieler zur App passen. Ohne
    Generationserfassung muss die Standardanzeige erscheinen.
  - Im Widget wechseln, sofort dort und in der App erneut tippen. Nur ein
    Wechsel darf zählen. Nach fünf realen Sekunden muss der nächste Wechsel
    auch ohne Öffnen der App gelingen. Mit vertauschten Rollen wiederholen.
  - In der App pausieren, im Widget fortsetzen und umgekehrt. Bei stehender
    Nettozeit wechseln und sofort in der App zurückkorrigieren. Restfrist und
    Gesamtzeit bleiben erhalten. Auch nach erneutem Wechsel dürfen veraltete
    Aktionen nichts ändern. Vor und nach Fristablauf auch nach Prozessende
    prüfen. Bei Wertung oder Verwerfen muss die Anzeige verschwinden.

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

- Auf iOS und Android die gemeinsamen Einstellungszeilen bei normaler und
  großer Schrift abnehmen. Zentrierung, Umbruch, Touchflächen, Screenreader,
  Info-Aktionen und Sperrhinweise einschließlich Live-Spielanzeige prüfen.
  In den Katalogen für Spezialkarten, Spielpläne und Konzerne die Capsule,
  Archivfilter, Karten, Aktivierung und Bearbeitung sowie das Scrollen bei
  feststehender Anlegen-Aktion und sichtbarer Fehlermeldung prüfen.

- Nach Freigabe auf iOS und Android die unteren Aktionen bei leeren, kurzen
  und langen Listen, sichtbaren Meldungen und geöffneter Tastatur prüfen.
  Insbesondere Abstand zur Tab-Leiste, Safe Areas und Bedienbarkeit auf
  kleinen Displays in allen Hauptreitern und Editoren abnehmen.
- Mit Testpartien aller drei Module Abbruch, Korrektur, Löschen und Rückkehr
  zur gefilterten Historie inklusive aktualisierter Exportauswahl prüfen.
  Nach einem Navigationsfehler bei erfolgreicher Löschung prüfen, dass nur
  die Rückkehr über Header- und System-Zurück möglich bleibt.
  Im Gruppenheader Rückkehr nach Änderung von Name, Tag, Spielergrenzen und
  Sichtbarkeit sowie nach Löschen eines unbenutzten manuellen Spiels prüfen.

- Nach Freigabe auf iOS und Android in allen drei Modulen prüfen, ob der
  Würfelbutton zu den Nachbaraktionen passt, die Dauer erst ab Messbeginn
  erscheint und die laufende Partie keine Lücken für Reihenfolge oder Palette
  lässt. Zeitpunkt und vollständige Touchfläche der letzten Partie, direkte
  Ergebnisnavigation sowie Rückkehr zu unverändertem laufenden/pausierten
  Entwurf über Spielen in allen drei Modulen prüfen. Gemeinsames Zeitformat mit
  kurzen und langen Dauern sowie fehlenden Zeitdaten abnehmen. In Arche Nova vier
  Kacheln, lange Spieler- und Zooplannamen und flächenfüllende Zooplanbilder
  mit vollständigem Motiv auf üblichen Bildschirmgrößen prüfen.
- In durchsuchbaren Auswahldialogen Autofokus, sofortige Eingabe und
  Sichtbarkeit der Treffer bei geöffneter Tastatur auf iOS und Android prüfen.
  In TFM mit englischen Katalognamen `Guild` → Mining Guild und `Cor` → CrediCor
  prüfen. Auswahl, Austausch und Abbruch ohne Übernahme, Info-Icon und
  MegaCredits-Hinweis bei Gleichstand sowie
  Abstände, Trennlinie und konstante Buttonbreite beim Countdown von 5 bis 1
  auch bei Pause und nach erneutem Öffnen abnehmen.
- Bei Wertung und Korrektur geteilte und unbesetzte Ränge, Umbruch der
  Platzchips, optionale Punkte sowie Einzel- und Mehrfachsieger prüfen.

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

### Verbleibende Plattformprüfungen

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
