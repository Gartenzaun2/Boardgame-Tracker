# Boardgame Tracker – Setup und Entwicklung

## 1. Zweck

Kanonische Quelle für Entwicklungsumgebung, Build/Test, Entwicklungsdatenbank,
Versionierung, Lieferung und Arbeitsmaterial. Arbeits- und Verifikationsregeln:
[`AGENTS.md`](AGENTS.md). Produktstatus, Architektur, UI, Forschung und historische
Schemaänderungen stehen in den zuständigen Dokumenten (siehe `docs/README.md`).

### Entwicklungs- und Arbeitsmaterial

Ins Repository gehören alle für Entwicklung, Builds, Tests und Auslieferung
erforderlichen Quellen, Werkzeuge, Daten, Ressourcen und kanonischen Dokumente.
Originale, Scans, Bearbeitungsprojekte, externe Referenzen und abgeschlossene
Forschung samt Spezialwerkzeugen liegen im lokalen, unabhängig von Git gesicherten
Archiv `../Boardgame-Tracker-Materials/` neben dem Git-Stamm.

Regenerierbare Build-/Test-/Cache-Artefakte und entbehrliche temporäre Dateien
weder versionieren noch dauerhaft archivieren; im Repository gezielt per
`.gitignore` ausschließen. Nicht reproduzierbare Ergebnisse und Nutzerdaten
nicht als regenerierbar behandeln.

Das Archiv ist optional: reguläre Builds, Tests und die App müssen allein mit
Repository und dokumentierter Toolchain funktionieren. Nur bei Aufgabenbezug zuerst die Archiv-
`README.md`, dann benötigte Materialien lesen. Fehlendes beim Entwickler anfragen;
Material nur auf ausdrücklichen Auftrag zurück ins Repository übernehmen.

## 2. Voraussetzungen

- .NET SDK `11.0.100` für die `net11.0`-Ziele und passende Plattform-Workloads.
- .NET MAUI `11.0.10` (über `MauiVersion` im App-Projekt gepinnt)
- EF Core / Microsoft.Data.Sqlite und Microsoft.Extensions `11.0.0`
- SQLite
- Visual Studio bzw. passende .NET-MAUI-Toolchain
- Android- und/oder iOS-Toolchain für die jeweilige Zielplattform

### Plattformkompatibilität

Konfigurierte Mindestplattformen des App-Projekts:

```text
Android 11 / API 30
iOS 15
```

Aktive iOS-Entwicklung und Geräteabnahme: iPhone 12 Pro, iOS `27.2.1`.
Deployment-Targets sind keine praktisch nachgewiesene Kompatibilität; diese gilt
nur für tatsächlich geprüfte Geräte, OS-Stände und Funktionen. Optionale Funktionen
dürfen höhere Mindestversionen haben. Langfristig unterstützte OS-Versionen vor
der ersten öffentlichen Veröffentlichung festlegen und gezielt verifizieren.

Paketversionen werden zentral über `Directory.Packages.props` verwaltet.
Der EF-SQLite-Provider löst SQLitePCLRaw `3.0.5` und SQLite `3.53.4` auf.

Der verwendete Windows-Buildsatz besteht aus SDK `11.0.100`, Android-Workload
`37.2.31`, iOS-/MacCatalyst-Workloads `27.2.11039` und MAUI-Windows `11.0.0`
(Manifestmodus `11.0.100-manifests.073a2387`). Die App-Paketversion wird separat
durch `MauiVersion` bestimmt. Ein Windows-iOS-Build prüft verwalteten Code; für
native Verlinkung und Release-Pakete ist weiterhin ein Mac erforderlich.

MAUI 11 verwendet auf mobilen Plattformen standardmäßig CoreCLR. Die bisherige
Mono-Einstellung `MtouchInterpreter` entfällt; CoreCLR verwaltet seinen Interpreter
selbst. Die EF-/Domain-`TrimmerRootAssembly`-Einträge bleiben wegen reflektierter
Mappings/Konstruktoren erhalten, ebenso die native Linkereinbindung und
`MtouchNoSymbolStrip`. Eigene Shell-/NumberWheel-Handler und die iOS-Tastaturanpassung
bleiben bestehen, solange kein gleichwertiger Standardmechanismus nachgewiesen ist.

Referenzen: [MAUI 11](https://learn.microsoft.com/dotnet/maui/whats-new/dotnet-11),
[mobile Codegenerierung](https://learn.microsoft.com/dotnet/core/compatibility/maui/11/mobile-code-generation),
[EF Core 11](https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/breaking-changes).

### Gemeinsame SDK-Konfiguration und macOS/iOS

Die versionierte Root-`global.json` enthält nur die Microsoft.Testing.Platform-
Runner-Konfiguration, keine SDK-/Workload-Pins (auch nicht für Visual Studio).
Kompatibles SDK und erforderliche Workloads auf jedem Entwicklungsrechner installieren.

Mac-Codex verwaltet den eigenen SDK-/Workload-Pin in der nicht versionierten
`.local/ios/global.json` unter dem Repository-Root. `.local/` ist per
`.gitignore` ausgeschlossen; persönliche Signing-/Device-Konfiguration ebenfalls
nicht versionieren. Für .NET 11 gilt folgender lokaler Mac-Pin; tatsächliche
Installation vor dem Build abgleichen:

```json
{
  "sdk": {
    "version": "11.0.100",
    "rollForward": "disable",
    "allowPrerelease": false,
    "workloadVersion": "11.0.100.1"
  },
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

Das [iOS-Workload-Set `11.0.100.1`](https://github.com/dotnet/macios/releases/tag/dotnet-11.0.1xx-xcode27.2.11039)
verwendet iOS `27.2.11039` mit Xcode `27.2` und benötigt gemäß
[Apple-Systemanforderungen](https://developer.apple.com/xcode/system-requirements)
macOS Tahoe `26.6` oder neuer.
SDK-Version und Deployment-Target sind unabhängig; auch MAUI `11.0.10` bleibt
separat im App-Projekt gepinnt. Bei Toolchain-Updates SDK, Workload-Set und
MAUI-Paket gemeinsam prüfen; die Root-`global.json` bleibt ohne Mac-Pin.

**Wichtig:** `.local/ios/global.json` überschreibt Root-Builds nicht automatisch.
Die .NET-CLI sucht ab dem Arbeitsverzeichnis, der MSBuild-SDK-Resolver kann
beim Solution-/Projektverzeichnis beginnen. Deshalb den lokalen Einstieg und
die effektive SDK-/Workload-Auswahl für den konkreten MSBuild-Aufruf prüfen.

Für die SDK-/Workload-Auswahl zunächst aus `.local/ios/` prüfen:

```bash
cd .local/ios
dotnet --version
dotnet workload --version
dotnet workload --info
```

Erwartet: SDK `11.0.100`, Workload-Set `11.0.100.1`. Vor dem iOS-Build auch die
effektive Auswahl von MSBuild wie oben prüfen. Bei Abweichung die lokale
Mac-Build-Aufrufkonfiguration korrigieren, nicht die Root-Datei.

Für einen lokalen Einstieg mit ausschließlich MAUI-/iOS-Workloads grenzt die nicht
versionierte `.local/ios/ios-only.targets` nur das App-Projekt ein:

```xml
<Project>
  <PropertyGroup Condition="'$(MSBuildProjectName)' == 'BoardgameTracker.App'">
    <TargetFrameworks>net11.0-ios</TargetFrameworks>
  </PropertyGroup>
</Project>
```

Vom Verzeichnis `.local/ios/` aus wird diese Datei beim Restore und Build übergeben:

```bash
export NUGET_SCRATCH="$PWD/nuget-scratch"
dotnet restore ../../src/BoardgameTracker.App/BoardgameTracker.App.csproj \
  -p:DirectoryBuildTargetsPath="$PWD/ios-only.targets" -r iossimulator-arm64
dotnet build ../../src/BoardgameTracker.App/BoardgameTracker.App.csproj --no-restore \
  -p:DirectoryBuildTargetsPath="$PWD/ios-only.targets" \
  -f net11.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-arm64 \
  -p:ArkNovaIosBuildDirectory="<Pfad-zum-passenden-Simulator-Archivordner>"
```

Für den Device-Build gelten entsprechend `ios-arm64`, `Release`, das getrennte
Device-Archiv und die lokale Signing-Auswahl. `TargetFramework` oder
`TargetFrameworks` nicht global beim Restore auf iOS setzen: Diese Eigenschaften
würden auch Core/Application überschreiben, deren Restore-Ziel `net11.0` bleibt.
Das lokale NuGet-Scratch-Verzeichnis vermeidet Sperrkonflikte mit einer unter
Administratorrechten ausgeführten Workload-Installation; vorhandene Caches werden
nicht gelöscht.

### Repository- und Log-Sicherheit

Secrets, Zugangsdaten und private/persönliche Kennungen gehören niemals in
versionierte Repository-Dateien, Patches oder Commits. Dazu zählen insbesondere:

- API-Keys und andere Schlüssel, Access-/Refresh-Tokens, Passwörter und Credentials;
- private Schlüssel, Zertifikatsmaterial sowie Provisioning-/Signing-Geheimnisse;
- persönliche E-Mail-Adressen, sofern nicht ausdrücklich als öffentliche
  Projektdaten vorgesehen;
- Apple-/Developer-Team-IDs, persönliche Account-/Benutzerkennungen;
- Geräte-UDIDs, Seriennummern und vergleichbare eindeutige Gerätekennungen;
- lokale Benutzernamen und persönliche Home-Verzeichnispfade, wenn sie für die
  Diagnose nicht erforderlich sind;
- sonstige Secrets oder personenbezogene/private IDs.

Öffentliche technische Projektkennungen wie der normale App-Bundle-Identifier
müssen nicht pauschal entfernt werden, sofern sie keine privaten Daten darstellen.

Alle weitergegebenen Logs, JSON-Diagnosen, Crash-/Device-, Build- und Terminalausgaben
einschließlich Ausschnitten im Abschlussbericht vor Bereitstellung redigieren,
sodass der Entwickler sie an externe Analysewerkzeuge bzw. ChatGPT weitergeben
kann, ohne selbst nach privaten Daten suchen zu müssen.

Eindeutige, diagnostisch brauchbare Platzhalter verwenden, zum Beispiel
`<REDACTED_EMAIL>`, `<REDACTED_TOKEN>`, `<SIGNING_IDENTITY>`, `<TEAM_ID>`,
`<DEVICE_ID>`, `<USER>`, `<HOME>` und `<PRIVATE_ID>`. Die Redaktion darf die
diagnostisch relevante Struktur nicht unnötig zerstören. Zeitstempel, PID,
Fehlermeldungen, Framework-/SDK-Versionen, öffentliche Bundle-Identifier und
technische Stacktraces bleiben erhalten, soweit sie keine privaten Daten enthalten.

Technisch benötigte Rohlogs ausschließlich lokal und unversioniert halten,
niemals als weitergabefähiges Ergebnis präsentieren. Redigierte Kopie möglichst
beim Erfassen erzeugen. Vor Nennung eines Logpfads die redigierte Datei auf
private Daten prüfen und nur diese weitergeben.

## 3. Native Arche-Nova-Abhängigkeit

Die produktive Arche-Nova-Fotoerkennung benötigt vor einem entsprechenden
Android-/iOS-App-Build die lokal gebaute native Bibliothek.

Buildpfade, gepinnte Abhängigkeiten und Plattformbefehle stehen ausschließlich in:

`tools/Games/ArkNova/NativeVisionSpike/README.md`

Die erzeugten nativen Libraries werden nicht versioniert.

Produktstatus der Fotoerkennung:
`docs/Games/ArkNova/CV_STATUS.md`.

## 4. Build und automatisierte Tests

Vom Verzeichnis mit `BoardgameTracker.sln`:

```powershell
dotnet restore BoardgameTracker.sln
dotnet build BoardgameTracker.sln --no-restore
dotnet test --project tests/BoardgameTracker.Core.Tests --no-restore
dotnet test --project tests/BoardgameTracker.Application.Tests --no-restore
```

Die Tests verwenden xUnit v3 mit Microsoft Testing Platform; deshalb wird
`dotnet test --project` verwendet.

Auswahl und Obergrenze der normalen Build-/Code-Tests sowie Freigaben für
Simulator-/Emulator-/Geräte- und manuelle UI-Prüfungen regelt `AGENTS.md`.
Der unten beschriebene iOS-Smoke-Test ist keine automatische Standardprüfung.

### Inkrementelle Builds und Wiederverwendung

Gültige Restore-/Build-Zwischenergebnisse, Caches und native Artefakte wiederverwenden.
Clean/Rebuild, Löschen von `bin`/`obj` oder anderen Caches, erneuter Restore bzw.
Native-Build nur aus konkretem technischem Grund; bei gültigem Restore bevorzugt
`--no-restore`. Kein zweiter Build derselben Konfiguration „zur Sicherheit“.
Für die Übernahme eines Update-ZIPs gilt der besondere Ablauf in Abschnitt 7.

App-, Simulator- und Geräteartefakte müssen den prüfrelevanten Quell-, XAML-,
Ressourcen-, Projekt- und Versionsstand enthalten. Nach relevanten Änderungen vor
Runtime-Tests passend inkrementell neu bauen.

Native Ark-Nova-/OpenCV-Artefakte nur neu bauen, wenn Quellen, Buildparameter,
Toolchain oder Zielplattform/-architektur geändert wurden oder das passende
Artefakt fehlt/ungültig ist. iOS-Device- und Simulator-Artefakte nie gegenseitig
verwenden. Vom Buildsystem als abhängig erkannte Schritte (z. B. AOT, LLVM,
natives Linking nach Managed-Änderungen) nicht künstlich überspringen.

### iOS-Geräte-Deployment und Signing unter macOS

Gewöhnliche Updates ohne konkretes Persistenzrisiko benötigen weder vor noch nach
Installation Containersicherung, -export oder Datenvergleich. Abnahme: bedienbarer
App-Start und die für die Änderung erforderliche Funktionsprüfung.

Bei konkretem Datenverlustrisiko (z. B. Migration, geänderte App-Identität, Eingriff
in bestehende Daten) vorab angemessene Sicherung und Wiederherstellungsmöglichkeit
sicherstellen; Freigabepflichten bleiben bestehen (siehe auch Abschnitt 5).

Für ein angeschlossenes iPhone kann die lokale Deployment-Konfiguration unter
`.local/ios/` verwendet werden. `deploy-iphone.sh`, `signing.py`, `config.sh` und
das bei Bedarf erzeugte Xcode-Hilfsprojekt sind **nicht versioniert** und auf
anderen Rechnern nicht automatisch vorhanden. Die folgenden Befehle setzen diese
lokalen Skripte voraus und werden vom Repository-Root ausgeführt:

```bash
# Nur iOS-Signing prüfen; kein Build, keine Installation und kein App-Start:
bash .local/ios/deploy-iphone.sh --check-signing

# iOS-Provisioning bei Bedarf über Xcode erneuern; ohne App-Installation/-Start:
bash .local/ios/deploy-iphone.sh --repair-signing

# Vollständiges iOS-Deployment: Signing, Release-Build, Installation und Start:
bash .local/ios/deploy-iphone.sh
```

Voraussetzungen sind eine in Xcode angemeldete Apple-ID mit passenden
Signing-Berechtigungen, ein nutzbares Apple-Development-Zertifikat samt privatem
Schlüssel im Schlüsselbund und das verbundene, entsperrte iPhone mit eingerichteter
Entwicklerverbindung. Das Zielgerät wird ausschließlich lokal in `config.sh`
konfiguriert. SDK und Workloads werden gemäß dem Abschnitt
„Gemeinsame SDK-Konfiguration und macOS/iOS“ über `.local/ios/global.json`
ausgewählt; der lokale Skript-Einstieg muss zu diesem Pin passen.

Die lokale Signing-Prüfung berücksichtigt beide macOS-Profilordner
`~/Library/Developer/Xcode/UserData/Provisioning Profiles` und
`~/Library/MobileDevice/Provisioning Profiles`. Sie prüft die Bundle-ID
`de.boardgametracker.app`, das Ablaufdatum, die Aufnahme des Zielgeräts und die
Zuordnung zu einer verfügbaren Signing-Identität. Ein gültiges Zertifikat allein
genügt nicht: Das Entwicklungsprofil kann unabhängig davon ablaufen.

Fehlt ein nutzbares Profil, verwendet die lokale Reparatur Xcode Automatic Signing
mit `-allowProvisioningUpdates` und `-allowProvisioningDeviceRegistration`.
Dafür wird ein kleines Hilfsprojekt unter `.local/ios/SigningHelper/` gebaut,
aber **nicht auf dem iPhone installiert**. Das bisherige Team und die Bundle-ID
bleiben erhalten; bei uneindeutiger Team-Zuordnung wird abgebrochen. Ein separates
Signing-Testprojekt muss nicht manuell geöffnet werden. Nach der Erneuerung wird
das Profil erneut geprüft, bevor das eigentliche iOS-Deployment fortgesetzt wird.

Reine Builds im beauftragten Umfang, auch signierte Gerätebuilds mit vorhandenen
Profilen und notwendige Wiederholungen nach Korrekturen, benötigen keine
gesonderte Freigabe; dafür `--build-only` nutzen.
**Signing-Reparatur** (auch `--repair-signing`), **Installation** und **Start**
jeweils unmittelbar zuvor ausdrücklich freigeben lassen. Bei Apple-ID-Anmeldung oder
Schlüsselbundfreigabe anhalten; bestehenden Account unter **Xcode → Settings →
Accounts** erneut anmelden bzw. die Schlüsselbundfreigabe manuell erteilen lassen.

Nach erfolgreicher Installation kann iOS den Start wegen fehlenden
Entwicklervertrauens blockieren. Bei gültiger Signatur und passendem eingebettetem
Profil auf dem iPhone unter **Einstellungen → Allgemein → VPN und Geräteverwaltung
→ Entwickler-App** dem bisherigen Entwickler vertrauen, sofern iOS diesen Schritt
anbietet. Bleibt die Startsperre bestehen, Signatur und Entitlements gezielt prüfen;
keine automatische Deinstallation oder Datenlöschung als Reparatur durchführen.
Das bestehende App-Datenverzeichnis soll beim Update erhalten bleiben.

Für Signing-Daten und -Diagnosen gilt „Repository- und Log-Sicherheit“:
private Kennungen, Zertifikatsdaten und Rohlogs lokal und unversioniert halten.

#### Live-Spielanzeige im regulären iOS-Gerätebuild

Auf macOS importiert das App-Projekt für `Release` und `ios-arm64` automatisch
`Platforms/iOS/LiveActivity/LiveActivity.targets`. Der verwaltete Windows-Build
benötigt kein lokales Xcode. Die App behält `de.boardgametracker.app` und ihren
Datencontainer. Das Xcode-Projekt erzeugt das Framework `BGTLiveActivity` und die
WidgetKit-Extension `de.boardgametracker.app.widget`. `NativeReference` bindet das
Framework ein, `AdditionalAppExtensions` paketiert die Extension.

Vor dem signierten Gerätebuild beide Entwicklungsprofile für dasselbe Team und
Zielgerät prüfen. Die lokale Host-Prüfung allein deckt das Widget nicht ab.
Bei fehlendem oder abgelaufenem Widget-Profil nach gesonderter Freigabe das
Scheme `BGTLiveWidget` im Projekt `Platforms/iOS/LiveActivity/Native/LiveActivity.xcodeproj`
mit Xcode Automatic Signing für das konfigurierte iPhone bauen. Das lokale
Skript liest das Team aus der geprüften Host-Auswahl und verwendet
`-allowProvisioningUpdates` und `-allowProvisioningDeviceRegistration`.
Es installiert keine App. Vom Repository-Root aus gelten auf dem eingerichteten Mac
folgende getrennte Schritte:

```bash
# Nur bei notwendiger Profilreparatur und nach Freigabe:
bash .local/ios/widget-signing.sh

# Regulärer Gerätebuild mit vorhandenen Profilen ohne Rückfrage:
bash .local/ios/deploy-iphone.sh --build-only
```

Der zweite Befehl führt nur den Build aus. Neben `CodesignKey` und
`CodesignProvision` übergibt das lokale Deployment die Pfade zum
`embedded.mobileprovision` der signierten Widget-Extension als
`LiveActivityExtensionProfile` und zu ihrer passenden
`BGTLiveWidget.appex.xcent` als `LiveActivityExtensionEntitlements`.
Diese Dateien und Hilfsbuilds bleiben lokal; die obigen Freigaberegeln gelten.

Xcode extrahiert die App-Intent-Metadaten beim Framework-Build. MSBuild übernimmt
dessen `Metadata.appintents` vor dem Signieren ins Host-Bundle. Bei der Paketprüfung
neben Bundle-IDs, Signaturen, Profilen, Entitlements und `NSSupportsLiveActivities`
die Einträge `SetBGTLivePauseIntent` und `BGTModuleActionIntent` in
`Metadata.appintents/extract.actionsdata` des Hosts prüfen. Dieser Schritt hängt
vom Xcode-Metadatenformat ab, siehe [dotnet/macios #24863](https://github.com/dotnet/macios/issues/24863).

Die optionale Integration ist für iOS 27 konfiguriert. Das gemeinsam geladene
Swift-Framework verwendet iOS 15 als Deployment-Target, bindet ActivityKit und
App Intents schwach und schützt die Live-Activity-Aufrufe per API-Verfügbarkeit.

Bei einer zeitweise gesperrten Modulaktion bleibt die Schaltfläche auf
Sperrbildschirm und erweiterter Dynamic Island optisch unverändert. Der native
Zeittext läuft unabhängig davon. ActivityKit verwendet [keine Widget-Timeline](https://developer.apple.com/documentation/widgetkit/previewing-widgets-and-live-activities-in-xcode).
[`staleDate`](https://developer.apple.com/documentation/activitykit/activitycontent/staledate)
kennzeichnet den gesamten Inhalt als veraltet und garantiert keine sekundengenaue
Freigabe einer einzelnen Schaltfläche. Der Intent ignoriert vorzeitige Aufrufe
bei seiner Ausführung. Das Modul prüft Revision und gespeicherte Frist erneut.

### iOS-Simulator-Builds

Für normale UI-/Navigationsprüfungen im iOS-Simulator `Debug` mit
`net11.0-ios` und passender Simulator-RID verwenden. Release nur, wenn
Release-, AOT-, Trimming- oder Device-Verhalten geprüft werden soll.

Bei unerwartet langer `AOTCompile`-Phase zuerst Konfiguration, RuntimeIdentifier
und mögliche Single-Core-Schalter (`-m:1`, `MaxCpuCount=1`,
`BuildInParallel=false`) prüfen.

Für die Wiederverwendung von Build-/Restore-/nativen Simulator-Artefakten gelten
die Regeln unter „Inkrementelle Builds und Wiederverwendung“.

### Gezielter iOS-Simulator-Smoke-Test

Ein iOS-Simulator-Smoke-Test ist keine Standardprüfung; sinnvoll nur, wenn die
konkrete Änderung plausibel mindestens einen dieser Bereiche beeinflusst:

- App-Startup oder Initialisierung;
- Dependency Injection / Startup-Registrierung;
- initiale Shell oder Navigation;
- den ersten sichtbaren Hauptscreen;
- iOS-spezifische Renderer, Handler oder Lifecycle-Logik;
- native iOS-Integration, deren Fehler den App-Start verhindern können;
- Startup-Ressourcen, deren Fehler zu Crash, Black Screen oder fehlendem Hauptscreen
  führen können.

Wenn Build/Unit-Tests die geänderte Eigenschaft bereits ausreichend prüfen und kein
plausibles Startup-/Initial-UI-Risiko besteht, keinen Simulatorlauf ergänzen.

Der Smoke-Test bleibt strikt minimal:

1. passenden iOS-Simulator-Build erfolgreich erstellen;
2. nach der gemäß `AGENTS.md` erforderlichen unmittelbaren ausdrücklichen Freigabe
   genau einen geeigneten Simulator starten;
3. App einmal installieren/starten;
4. prüfen, dass Initialisierung/Splash beendet werden;
5. prüfen, dass der erwartete erste Hauptbildschirm sichtbar ist;
6. prüfen, dass kein Crash oder Black Screen vorliegt;
7. direkt sichtbare Hauptnavigation darf mitgeprüft werden;
8. App danach beenden.

Damit ist der Test beendet. Bei fehlgeschlagenem Build, nicht endender
Initialisierung, Crash, Black Screen oder fehlendem Hauptscreen abbrechen und
berichten; den Prüfumfang nicht ausweiten.

Ausdrücklich **nicht** Bestandteil dieses Smoke-Tests:

- Navigation durch weitere Screens;
- vollständige Tab-/Navigationsprüfung;
- UI-Regressionstest;
- Screenshot-Serie;
- systematisches Prüfen sämtlicher Views;
- Kamera-/Fotoerkennungs-Fachtest;
- Datenbankreset;
- echter Gerätetest;
- Signing-/Provisioning-Reparatur;
- weitere Simulatoren oder Gerätematrix „zur Sicherheit“.

Ein einzelner Screenshot des ersten Screens nur bei technisch erforderlicher
visueller Bestätigung; nicht ungefragt als Ergebnis bereitstellen.

### Gesperrte App-Assembly

Ist `BoardgameTracker.App.dll` gesperrt:

1. laufende App bzw. Debug-Sitzung beenden und Build wiederholen;
2. bei fortbestehender Sperre die Solution schließen;
3. keinen Datenbankreset als Buildfix verwenden.

## 5. Entwicklungsdatenbank

Der Runtime-Start verwendet:

```text
Database.EnsureCreatedAsync()
```

Danach werden fehlende Referenzdaten ergänzt und feste app-eigene Metadaten idempotent abgeglichen.

Für die aktuelle Pre-Alpha-Phase gilt:

- keine pauschale EF-Migrationsstrategie und keine Pflicht, sämtliche alten
  Entwicklungsschemata dauerhaft zu unterstützen;
- `EnsureCreated` erstellt fehlende Datenbanken, migriert vorhandene Schemas aber nicht;
- keine Compatibility-Aliase allein zum Erhalt alter Entwicklungsschemata;
- bestehende App-Daten niemals ungefragt löschen, Datenbanken zurücksetzen oder
  Neuinstallationen als stillschweigende Reparatur verwenden;
- vor dem ersten öffentlichen Deployment die langfristige Strategie für Updates
  über mehrere App-Versionen verbindlich festlegen.

### Verbindliche Entscheidung bei jeder Schemaänderung

Bei jeder Änderung des persistierten Schemas ohne gesonderten Auftrag Bestand
und Updatebedarf der relevanten Entwicklungsinstallationen im selben Arbeitspaket
klären, nicht als späteres Follow-up:

1. Prüfen, ob eine bestehende Datenbank bereits kompatibel ist und deshalb
   unverändert weiterverwendet werden kann.
2. Bei inkompatiblem Schema Umfang, tatsächliche Bestandsdaten,
   Migrationsaufwand, Fehlerfolgen und Risiken für andere Spielmodule bewerten.
3. Ein gezieltes, möglichst kleines, **datenbewahrendes Upgrade bevorzugen**,
   wenn es eindeutig, sicher und verhältnismäßig implementiert und mit einem
   realistischen alten SQLite-Schema getestet werden kann. Kein vollständiges
   Migrationsframework allein wegen einer einzelnen Entwicklungsmigration einführen.
4. Ist das Upgrade unverhältnismäßig oder unsicher, den bewussten Neuaufbau samt
   möglichem Datenverlust als Alternative vorschlagen und **vor Ausführung**
   die ausdrückliche Entscheidung des Entwicklers einholen. Keine implizite
   Zustimmung durch den Änderungsauftrag annehmen.
5. Vor jedem Eingriff in eine bestehende Geräte-/Entwicklungsdatenbank eine
   nutzbare, überprüfte Sicherungs- und Wiederherstellungsmöglichkeit verlangen.
   Unbekannte Schemata oder nicht abgesicherte Daten führen zum kontrollierten
   Abbruch, nicht zu einer geratenen Konvertierung.

Unterstützte Upgrades laufen vor Referenzdaten-Seedern über den bestehenden
Initialisierungsschritt-Vertrag, SQLite-spezifisch am App-/Host-Rand und
spielbezogen im zuständigen Spielmodul. Kein allgemeines EF-Migrationsframework.
Ausgangsschema erkennen, idempotent ausführen, andere Daten erhalten und Fehler
sicher behandeln. Gerätefreigaben gemäß `AGENTS.md` und Abschnitt 4.

### Lebenszyklus temporärer Entwicklungsmigrationen

Temporäre Upgradepfade nur behalten, solange relevante Entwicklungsinstallationen
mit unterstütztem altem Schema sie benötigen können. Bei jeder späteren Schemaänderung
**ohne gesonderten Auftrag** ihren Bedarf prüfen:

- Den weiterhin benötigten Ausgangsstand und die bekannten noch nicht
  aktualisierten Installationen gezielt prüfen, ohne eine Repository-Vollanalyse.
- Ist **nachweislich** jede relevante Installation aktualisiert oder auf anderem
  freigegebenem Weg überführt und muss keine unterstützte Installation alte
  Versionsstände überspringen können, den obsoleten Upgradecode **im selben
  Auftrag ohne gesonderte Bereinigungsbitte entfernen**. Betroffene Tests und
  Initialisierungsregistrierung und nur noch dafür nötige Setup-Anweisungen
  passend anpassen; aktuelle Datenbanken dürfen dadurch nicht verändert werden.
- Ist der Bedarf unklar oder eine Altinstallation noch offen, den Upgradepfad
  beibehalten und den konkreten Grund knapp als offenen Follow-up in `docs/TODO.md`
  festhalten. Nicht aufgrund von Alter oder bloßer Testabdeckung löschen.
- Das Entfernen betrifft ausschließlich nicht mehr benötigten **Code**, niemals
  gespeicherte Datenbanken, Migrationsergebnisse oder Sicherungsdateien.
  Sicherungen werden nicht automatisch bereinigt oder gelöscht.

Diese Entwicklungsregel ist keine Zusage auf dauerhafte Abwärtskompatibilität.
Ab der ersten öffentlichen Veröffentlichung darf ein benötigter Updatepfad
nicht allein wegen abgeschlossener eigener Gerätetests entfallen; die dafür
festgelegte Release-Migrationsstrategie hat Vorrang.

### Unterstützter Entwicklungsstand

Bestehende Entwicklungsdatenbanken müssen die Spalte
`GameSessions.AdministrationDuration` und die Tabellen für Terraforming Mars
bereits enthalten. Für ältere Stände vor einem Update den Übernahmeweg gemäß
[Schemaänderungen](#verbindliche-entscheidung-bei-jeder-schemaänderung) klären.

### Temporäres SQLite-Upgrade ab 0.29.0.0

Nach `EnsureCreatedAsync` und vor den Seedern vergleicht `ParticipantUpgrade`
im SQLite-Host die Tabellen, Indizes und Constraints. Eine Neuinstallation
und das aktuelle Schema benötigen keinen Umbau. Unterstützt werden zwei Ausgangsschemata:

- 0.28.9.3 mit gemeinsamer TFM-Materialtabelle und getrennten Tabellen für
  Teilnehmerfarben, manuelle Punkte und Farbvorgaben.
- 0.29.0.0 bis 0.29.2.1 mit bereits zusammengeführten Teilnehmerdaten.
  Hier entfällt der Teilnehmer- und Materialumbau.

Beide Wege ergänzen ab 0.30.0.0 in derselben gesicherten Transaktion
`ManualGames.AllowedColorMask`. Der Standardwert 4095 erlaubt alle zwölf
Farben. Bestehende Gruppenvorgaben und Sessionfarben bleiben erhalten.

Die Spaltenreihenfolge darf abweichen, etwa nach Ergänzung der Verwaltungszeit.
Der Zwischenstand 0.28.9.4 war auf keinem Testgerät installiert. Er führt
wie jedes unbekannte oder gemischte Schema zum Abbruch ohne Zurücksetzen.

Vor dem Umbau prüft die App die Integrität und bei 0.28.9.3 zusätzlich Materialschlüssel,
Teilnehmerzusätze und Spielzuordnungen. Bei verwaisten oder ungültigen
Farbvorgaben oder uneindeutigen Teilnehmerdaten den Bestand unverändert
lassen und die fachliche Behandlung klären. Keine Zuordnungen rekonstruieren.

1. Vor dem Geräteupdate den Zugriff auf das App-Datenverzeichnis und den
   Rückweg mit einer separaten Sicherung prüfen. Platz für die Datenbankkopie,
   die neuen Tabellen und das SQLite-Journal einplanen. Preferences separat
   sichern, falls eine Wiederherstellung des App-Containers nötig werden könnte.
2. Beim Upgrade hält eine Schreibtransaktion andere Schreiber fern. Über eine
   zweite Verbindung erzeugt die SQLite-Backup-API neben `boardgame-tracker.db`
   eine eigene Datei `boardgame-tracker.db.before-0.30.0.0-<GUID>.db`.
   Sie umfasst auch bereits bestätigte WAL-Daten. Die App öffnet die Kopie
   schreibgeschützt, prüft Integrität, Fremdschlüssel und Schema und vergleicht
   die Tabelleninhalte mit der Quelle. Bei Fehlern findet kein Umbau statt.
3. Nur bei 0.28.9.3 trennt der Schritt Pläne und Corporations und übernimmt Farben und
   Einzelpunkte über Partie- und Spieler-ID. Er baut abhängige Tabellen
   einschließlich Generationen, Zooplänen der Teilnehmer und Kartenzuordnungen
   mit aktiven Fremdschlüsseln neu auf. Die Gruppenreihenfolge bleibt erhalten.
   Die bisherigen Farbvorgaben erhalten keine Spielreihenfolge. Diese entsteht
   erst beim nächsten Start mit Reihenfolgeerfassung.
4. Vor dem Entfernen der alten Tabellen vergleicht der Schritt die kopierten
   Werte, vor dem Commit prüft er Zielschema, Integrität und Fremdschlüssel.
   Bei Fehlern bleibt der alte Stand durch Rollback erhalten. Vor einem
   erneuten Start die Ursache klären. Keine Sicherung automatisch entfernen.
   Lokale Einstellungen und Aktivierungsschlüssel bleiben unverändert.

**Wiederherstellung** erfordert einen abgestimmten Geräteeingriff. App und
weitere Zugriffe vollständig stoppen. Aktuellen Stand samt etwaigen `-wal`,
`-shm` und `-journal` separat aufbewahren. Die gewählte Sicherung zuerst unter
einem neuen Pfad isoliert öffnen, `BGT_NAME` wie im Host registrieren und mit
`PRAGMA integrity_check` (genau `ok`), `PRAGMA foreign_key_check` (keine Zeilen)
sowie Stichproben bekannter Partien und Inhalte prüfen. Der Dateiname allein
belegt keine erfolgreiche Sicherung. Erst nach Freigabe eine Kopie als
`boardgame-tracker.db` ohne fremde Begleitdateien bereitstellen. Mit kompatiblem
Altstand öffnen oder nach Fehlerbehebung erneut aktualisieren. Spätere Änderungen
sind in der Vorabkopie nicht enthalten. Ein `.bgt`-Export ersetzt diese Sicherung
nicht, insbesondere für laufende Partien.

Den Schritt nach dem [Lebenszyklus temporärer Entwicklungsmigrationen](#lebenszyklus-temporärer-entwicklungsmigrationen)
entfernen, sobald alle betroffenen Installationen nachweislich umgestellt sind.

Historische einzelne Schemaumbrüche gehören in `CHANGELOG.md`.

Kompatibilität von `.bgt`-Dateien und Spielschemas steht in
`docs/IMPORT_EXPORT.md`.

## 6. Versionsregel

In `src/BoardgameTracker.App/BoardgameTracker.App.csproj`:

```xml
<ApplicationDisplayVersion>x.y.z.r</ApplicationDisplayVersion>
<ApplicationVersion>n</ApplicationVersion>
```

Bedeutung von `ApplicationDisplayVersion`:

- `x` **Major**: inkompatibler großer Wechsel oder bewusst gesetzter stabiler Meilenstein;
- `y` **Minor**: neue abwärtskompatible Nutzerfunktion;
- `z` **Patch**: Fehlerbehebung oder Korrektur bestehenden Nutzerverhaltens;
- `r` **Revision**: interne technische Änderung ohne neue Nutzerfunktion oder Nutzer-Bugfix.

Für Änderungsaufträge gilt:

- Reine Markdown-Änderungen (`*.md`, einschließlich `CHANGELOG.md`) erzeugen keinen Versionsschritt.
- Jeder Auftrag mit mindestens einer versionierten Nicht-Markdown-Änderung erzeugt genau einen Versionsschritt.
- Der Entwickler legt die Versionsart vor der Umsetzung fest; der Agent wählt oder erhöht sie nicht eigenständig. Fehlt sie oder passt sie wegen einer Scope-Änderung nicht mehr, wird sie vor der Versionsänderung geklärt.
- Die gewählte Stelle steigt um eins; alle rechts davon liegenden Stellen werden auf `0` gesetzt. `1.0.0.0` oder andere Release-Meilensteine werden nur ausdrücklich festgelegt.
- `ApplicationVersion` steigt bei jedem versionspflichtigen Auftrag unabhängig davon genau um eins.
- Vor Abschluss werden beide Versionswerte und der zugehörige `CHANGELOG.md`-Eintrag geprüft; bei Auslieferung entspricht `ApplicationDisplayVersion` der ausgelieferten Version.
- Der Abschlussbericht enthält einen Committext-Vorschlag mit ein bis zwei Sätzen, beginnend mit der neuen `ApplicationDisplayVersion`. Kein Commit ohne ausdrücklichen Auftrag.

Versionshistorie steht ausschließlich in `CHANGELOG.md`.

## 7. Entwicklungs-Updatepakete

Standardlieferung ist ein **Delta-Paket**, kein vollständiges Repository.

Ein Delta enthält nur:

- geänderte und neue Dateien;
- `UPDATE_FILES.txt` bzw. kompatibel `DELETE_FILES.txt`, wenn Dateien gelöscht,
  verschoben oder umbenannt werden;
- bei jeder Operationsdatei `APPLY_UPDATE.cmd` und `APPLY_UPDATE.ps1`.

Nicht enthalten werden `bin/`, `obj/` oder andere generierte Build-Artefakte.

Unterstützte Operationen:

```text
DELETE|pfad/zur/datei
MOVE|alter/pfad|neuer/pfad
RENAME|alter/pfad|neuer/pfad
```

Einfache Pfadzeilen in `DELETE_FILES.txt` gelten aus Kompatibilitätsgründen als
`DELETE`.

Die Apply-Skripte bleiben generisch. Sie müssen:

- alle Pfade relativ zum Repository-Root behandeln;
- Pfade außerhalb des Repositorys ablehnen;
- fehlende Dateien bei `DELETE` tolerieren;
- Zielordner für `MOVE`/`RENAME` anlegen;
- bei echten Fehlern mit Fehlercode abbrechen.

### Updatepaket übernehmen

1. Update-ZIP in den Repository-Root entpacken bzw. übernehmen.
2. Falls `UPDATE_FILES.txt` oder `DELETE_FILES.txt` enthalten ist,
   `APPLY_UPDATE.cmd` im Repository-Root ausführen.
3. Als Ausnahme vom normalen inkrementellen Build `bin` und `obj` ausschließlich
   unter dieser Solution bereinigen.
4. NuGet Restore.
5. Solution neu bauen.
6. erforderliche automatisierte Tests ausführen.
7. Geräte-/Installations-/Releaseprüfung nur gemäß `AGENTS.md`.

## 8. Abhängigkeiten und Lizenzen

Bei Änderungen an Drittanbieterabhängigkeiten gelten die Regeln aus
[`docs/THIRD_PARTY_LICENSE_POLICY.md`](docs/THIRD_PARTY_LICENSE_POLICY.md).

Lizenzanzeige, Produktverhalten und konkrete Assetstruktur werden hier nicht
dupliziert.

## 9. Weiterführende Quellen

- Arbeitsweise und Verifikation: `AGENTS.md`
- Dokumentationszuständigkeiten: `docs/README.md`
- Softwarearchitektur: `docs/ARCHITECTURE.md`
- Import/Export: `docs/IMPORT_EXPORT.md`
- Drittanbieter-Lizenzen: `docs/THIRD_PARTY_LICENSE_POLICY.md`
- historische Änderungen: `CHANGELOG.md`
