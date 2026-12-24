# Boardgame Tracker – Setup und Entwicklung

## 1. Zweck

Diese Datei ist die kanonische Quelle für **Entwicklungsumgebung, Build/Test,
Entwicklungsdatenbank, Versionierung, Lieferung und Arbeitsmaterial**.

Nicht hierher gehören Produktstatus, Softwarearchitektur, UI-Regeln, Forschungsstände
oder historische Schemaänderungen. Dafür gelten die jeweils zuständigen Dokumente
unter `docs/`.

Arbeits- und Verifikationspolicy: [`AGENTS.md`](AGENTS.md).

### Entwicklungs- und Arbeitsmaterial

Ins Repository gehören die für Entwicklung, Builds, Tests und Auslieferung
erforderlichen Quellen, Werkzeuge, Daten und Ressourcen sowie die kanonische
Dokumentation. Originale, Scans, Bearbeitungsprojekte, externe Referenzen und
abgeschlossene Forschungsarbeiten mit ihren Spezialwerkzeugen liegen im lokalen
Materialarchiv `../Boardgame-Tracker-Materials/` neben dem Git-Stamm.

Regenerierbare Build-, Test- und Cache-Artefakte sowie entbehrliche temporäre
Arbeitsdateien werden weder versioniert noch dauerhaft archiviert. Soweit sie
innerhalb des Repositorys entstehen, sind sie durch gezielte `.gitignore`-Regeln
auszuschließen. Nicht reproduzierbare Arbeitsergebnisse und Nutzerdaten dürfen
nicht als regenerierbare Dateien behandelt werden.

Das Archiv ist optional und wird unabhängig von Git gesichert. Reguläre Builds,
Tests und die App müssen allein mit dem Repository und der dokumentierten
Toolchain funktionieren.

Das Archiv nur bei konkretem Aufgabenbezug konsultieren. Zuerst seine
`README.md` lesen, anschließend nur die benötigten Materialien öffnen. Fehlende
Materialien gezielt beim Entwickler anfragen. Archivmaterial nur auf
ausdrücklichen Auftrag zurück ins Repository übernehmen.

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

Die aktive iOS-Entwicklung und Geräteabnahme verwenden ein iPhone 12 Pro mit
iOS `27.2.1`. Die konfigurierte Mindestplattform beschreibt das Deployment-Target.
Praktisch nachgewiesene Kompatibilität umfasst die jeweils tatsächlich geprüften
Geräte, Betriebssystemstände und Funktionen. Optionale Plattformfunktionen
können eine eigene, höhere Mindestversion haben. Vor der ersten öffentlichen
Veröffentlichung werden die langfristig unterstützten Betriebssystemversionen
gezielt festgelegt und verifiziert.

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

Die **versionierte `global.json` im Repository-Root** enthält nur die
`Microsoft.Testing.Platform`-Runner-Konfiguration. Sie legt weder SDK-Version noch
Workload-Set fest und darf nicht für die lokale Mac-/iOS-Toolchain gepinnt werden.
Insbesondere Windows/Visual Studio wird dadurch nicht auf eine Mac-spezifische
SDK-Version festgelegt. Ein kompatibles SDK und die erforderlichen Workloads müssen
auf jedem Entwicklungsrechner trotzdem installiert sein.

**Mac-Codex verwaltet die eigene, nicht versionierte Konfiguration unter
`.local/ios/global.json` (Repository-Root → `.local` → `ios`).** `.local/` steht in
`.gitignore`; weder diese Datei noch persönliche Signing-/Device-Konfigurationen
werden ins Repository übernommen. Für den .NET-11-Build ist folgender lokaler
Mac-Pin vorgesehen; die tatsächliche Mac-Installation ist vor dem Build abzugleichen:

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
Die Build-SDK-Version und das Deployment-Target der App sind unabhängig.
Die MAUI-Paketversion `11.0.10` bleibt unabhängig davon im App-Projekt gepinnt.
Bei einer Toolchain-Aktualisierung SDK,
Workload-Set und MAUI-Paket gemeinsam prüfen, aber keinen plattformübergreifenden
Pin aus der Mac-Konfiguration in die Root-`global.json` übertragen.

**Wichtig für Mac-Codex:** `.local/ios/global.json` ist kein automatischer Override
für Builds vom Repository-Root. Die .NET-CLI sucht ab ihrem aktuellen
Arbeitsverzeichnis, der MSBuild-SDK-Resolver kann dagegen beim Solution- bzw.
Projektverzeichnis beginnen. Mac-Codex muss deshalb den lokalen Build-Einstieg und
die *tatsächlich verwendete* SDK-/Workload-Version prüfen, statt nur das Vorhandensein
der Datei vorauszusetzen.

Für die SDK-/Workload-Auswahl zunächst aus `.local/ios/` prüfen:

```bash
cd .local/ios
dotnet --version
dotnet workload --version
dotnet workload --info
```

Der erwartete lokale SDK-Wert ist `11.0.100`, die Workload-Set-Version `11.0.100.1`.
Vor einem iOS-Build zusätzlich überprüfen, ob auch der konkrete MSBuild-Aufruf
diese Toolchain verwendet. Stimmt die effektive Auswahl nicht, muss **die lokale
Mac-Build-Aufrufkonfiguration** korrigiert werden, nicht die gemeinsame Root-Datei.
Die allgemeinen Build-/Test- und Freigaberegeln dieses Dokuments gelten weiterhin.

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

Logs, Buildlogs, JSON-Diagnosen, Crash-/Device-Ausgaben und Terminalausgaben, die
ein Agent dem Entwickler bereitstellt, müssen **vor dem Bereitstellen** redigiert
sein. Der Entwickler soll sie direkt an externe Analysewerkzeuge bzw. ChatGPT
weitergeben können, ohne selbst noch nach privaten Daten suchen zu müssen.
Dasselbe gilt für kopierte Ausschnitte im Abschlussbericht: keine privaten Werte
aus Rohlogs in Antworten übernehmen.

Eindeutige, diagnostisch brauchbare Platzhalter verwenden, zum Beispiel
`<REDACTED_EMAIL>`, `<REDACTED_TOKEN>`, `<SIGNING_IDENTITY>`, `<TEAM_ID>`,
`<DEVICE_ID>`, `<USER>`, `<HOME>` und `<PRIVATE_ID>`. Die Redaktion darf die
diagnostisch relevante Struktur nicht unnötig zerstören. Zeitstempel, PID,
Fehlermeldungen, Framework-/SDK-Versionen, öffentliche Bundle-Identifier und
technische Stacktraces bleiben erhalten, soweit sie keine privaten Daten enthalten.

Technisch benötigte Rohlogs ausschließlich lokal und unversioniert behandeln:
niemals committen oder als weitergabefähiges Ergebnis präsentieren. Für die
Weitergabe eine redigierte Kopie erzeugen, möglichst bereits beim Erfassen.
Bevor ein Logpfad als Ergebnis genannt wird, dessen Inhalt auf private Daten
prüfen und sicherstellen, dass die genannte Datei die redigierte,
weitergabefähige Variante ist.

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

Welcher Teil davon für einen konkreten Auftrag tatsächlich ausgeführt werden soll,
richtet sich nach `AGENTS.md`. Für Simulator-/Emulator-/Geräte- und manuelle
UI-Prüfungen gelten die dortigen Freigaberegeln; Umfang und Abbruchkriterien des
gezielten iOS-Simulator-Smoke-Tests stehen im folgenden Unterabschnitt.

### Inkrementelle Builds und Wiederverwendung

Builds sollen vorhandene gültige Zwischenergebnisse, Caches und native Artefakte
wiederverwenden. Standardmäßig keinen `clean` oder vollständigen `rebuild`
ausführen, `bin`/`obj` oder andere Build-Caches nicht vorsorglich löschen und
keinen Restore wiederholen, wenn der vorhandene Restore zur aktuellen
Projektkonfiguration passt; dann bevorzugt mit `--no-restore` bauen und testen.

Ein App-, Simulator- oder Geräte-Artefakt gilt nur dann als gültig, wenn es den für
die Prüfung relevanten aktuellen Quell-, XAML-, Ressourcen-, Projekt- und
Versionsstand enthält. Relevante Änderungen seit seinem Build erfordern vor dem
Runtime-Test einen neuen passenden inkrementellen Build; ein Clean/Rebuild ist dafür
nicht nötig.

Native Ark-Nova-/OpenCV-Artefakte nur erneut bauen, wenn sich ihre Quellen,
Buildparameter, Toolchain oder Zielplattform/-architektur geändert haben, das
passende Artefakt fehlt oder konkret als ungültig erkannt wurde. iOS-Device- und
iOS-Simulator-Artefakte bleiben strikt getrennt und werden nicht gegenseitig
wiederverwendet.

Vom Buildsystem als abhängig erkannte Schritte dürfen normal erneut laufen. Änderungen
an Managed Assemblies können insbesondere erneutes AOT, LLVM oder natives Linking
erforderlich machen; solche notwendigen Schritte nicht künstlich überspringen.

Clean/Rebuild, Cache-Löschung, erneuter Restore oder erneuter Native-Build nur bei
einem konkreten technischen Grund. Keinen zweiten Build derselben Konfiguration
allein „zur Sicherheit“ ausführen.

### iOS-Geräte-Deployment und Signing unter macOS

Bei gewöhnlichen Updates ohne konkretes Persistenzrisiko sind vor und nach der
Installation weder Containersicherungen noch Containerexporte oder Datenvergleiche
erforderlich. Für die Abnahme genügen der erfolgreiche Start der bedienbaren App
und die für die Änderung erforderliche Funktionsprüfung.

Bei konkretem Datenverlustrisiko, insbesondere bei Datenbankmigrationen, einer
Änderung der App-Identität oder Eingriffen in bestehende Daten, vorab eine
angemessene Sicherung und Wiederherstellungsmöglichkeit sicherstellen. Die
Freigabepflichten für Geräteoperationen und destruktive Eingriffe bleiben bestehen.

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

Reine Builds im beauftragten Umfang erfordern keine gesonderte Freigabe.
Das gilt auch für signierte Gerätebuilds mit vorhandenen Profilen und für
notwendige Wiederholungen nach Korrekturen. Dafür `--build-only` verwenden.
Vor einer Signing-Reparatur (einschließlich `--repair-signing`), der Installation
und dem Start jeweils unmittelbar zuvor die ausdrückliche Freigabe einholen.
Bei erforderlicher Apple-ID-Anmeldung oder Schlüsselbundfreigabe anhalten:
den bestehenden Account unter **Xcode → Settings → Accounts** erneut anmelden
beziehungsweise die angeforderte Schlüsselbundfreigabe manuell erteilen.

Nach erfolgreicher Installation kann iOS den Start wegen fehlenden
Entwicklervertrauens blockieren. Bei gültiger Signatur und passendem eingebettetem
Profil auf dem iPhone unter **Einstellungen → Allgemein → VPN und Geräteverwaltung
→ Entwickler-App** dem bisherigen Entwickler vertrauen, sofern iOS diesen Schritt
anbietet. Bleibt die Startsperre bestehen, Signatur und Entitlements gezielt prüfen;
keine automatische Deinstallation oder Datenlöschung als Reparatur durchführen.
Das bestehende App-Datenverzeichnis soll beim Update erhalten bleiben.

Team- und Gerätekennungen, Zertifikatsdaten und Signing-Rohlogs bleiben lokal und
unversioniert. Für weitergegebene Diagnosen gelten die Redaktionsregeln unter
„Repository- und Log-Sicherheit“.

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

Der zweite Befehl baut ohne Installation und Start. Neben `CodesignKey` und
`CodesignProvision` übergibt das lokale Deployment die Pfade zum
`embedded.mobileprovision` der signierten Widget-Extension als
`LiveActivityExtensionProfile` und zu ihrer passenden
`BGTLiveWidget.appex.xcent` als `LiveActivityExtensionEntitlements`.
Diese Dateien und die Hilfsbuilds bleiben lokal. Installation und Start
erfordern jeweils unmittelbar zuvor eine eigene Freigabe.

Xcode extrahiert die App-Intent-Metadaten beim Framework-Build. MSBuild übernimmt
dessen `Metadata.appintents` vor dem Signieren ins Host-Bundle. Bei der Paketprüfung
neben Bundle-IDs, Signaturen, Profilen, Entitlements und `NSSupportsLiveActivities`
den konkreten Eintrag `SetBGTLivePauseIntent` in
`Metadata.appintents/extract.actionsdata` des Hosts prüfen. Dieser Schritt hängt
vom Xcode-Metadatenformat ab, siehe [dotnet/macios #24863](https://github.com/dotnet/macios/issues/24863).

Die optionale Integration ist für iOS 27 konfiguriert. Das gemeinsam geladene
Swift-Framework verwendet iOS 15 als Deployment-Target, bindet ActivityKit und
App Intents schwach und schützt die Live-Activity-Aufrufe per API-Verfügbarkeit.

### iOS-Simulator-Builds

Für normale UI-/Navigationsprüfungen im iOS-Simulator `Debug` mit
`net11.0-ios` und passender Simulator-RID verwenden. Release nur, wenn
Release-, AOT-, Trimming- oder Device-Verhalten geprüft werden soll.

Bei unerwartet langer `AOTCompile`-Phase zuerst Konfiguration, RuntimeIdentifier
und mögliche Single-Core-Schalter (`-m:1`, `MaxCpuCount=1`,
`BuildInParallel=false`) prüfen.

Gültige Restore-/Build-Zwischenergebnisse und passende native
Simulator-Artefakte wiederverwenden; kein Clean/Rebuild oder Native-Neubuild
ohne konkreten Grund.

### Gezielter iOS-Simulator-Smoke-Test

Der iOS-Simulator ist **keine Standardprüfung** und wird nicht nach jeder Änderung
gestartet. Ein Smoke-Test ist sinnvoll, wenn die konkrete Änderung plausibel
mindestens einen dieser Bereiche beeinflussen kann:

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

Damit ist der Smoke-Test beendet. Bei fehlgeschlagenem Build, nicht endender
Initialisierung, Crash, Black Screen oder fehlendem Hauptscreen abbrechen und den
Befund berichten; den Prüfumfang nicht ausweiten.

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

Ein einzelner Screenshot des ersten Screens darf nur verwendet werden, wenn er zur
visuellen Bestätigung technisch erforderlich ist. Keine Screenshot-Serie und den
Screenshot nicht ungefragt als Ergebnis bereitstellen.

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

Danach werden notwendige Referenzdaten idempotent ergänzt.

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

Jeder Auftrag mit einer Änderung des persistierten Schemas muss **ohne gesonderte
Aufforderung** den vorhandenen Schema-/Datenbestand und den Updatebedarf der
relevanten Entwicklungsinstallationen berücksichtigen. Die Entscheidung gehört
zum selben Arbeitspaket wie die Schemaänderung, nicht in ein späteres Follow-up:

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

Ein ausdrücklich unterstütztes Upgrade läuft vor Referenzdaten-Seedern über den bestehenden
Initialisierungsschritt-Vertrag. SQLite-spezifische Umsetzung bleibt am App-/Host-Rand.
Spielbezogene Upgrades liegen im zuständigen Spielmodul.
Es wird kein allgemeines EF-Migrationsframework eingeführt.
Das Upgrade muss den erwarteten Ausgangszustand erkennen, idempotent sein, andere
Daten erhalten und den Fehlerfall sicher behandeln. Geräteoperationen und
Freigaben richten sich weiterhin nach `AGENTS.md` und dem iOS-Abschnitt oben.

### Lebenszyklus temporärer Entwicklungsmigrationen

Einmalige Upgradepfade bleiben nur so lange im Anwendungscode, wie noch eine
relevante Entwicklungsinstallation aus einem unterstützten alten Schema auf
sie angewiesen sein kann. Deshalb ist **bei jeder späteren Schemaänderung ohne gesonderten Auftrag**
zu prüfen, ob vorhandene temporäre Upgradepfade noch benötigt werden:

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

### Upgrade für Verwaltungszeit

Die unterstützte Ausgangsstruktur der relevanten Entwicklungsinstallationen ist
das Schema **mit** Partienpausen (ab 0.25.0.0). Der Entwickler hat die
Aktualisierung aller aktuellen Anwenderinstallationen auf diesen Stand bestätigt.
Ein direkter Upgradepfad aus dem Schema ohne Pausenfelder wird nicht mehr
unterstützt. Der vorherige temporäre Pausen-Upgradepfad einschließlich
Registrierung und ausschließlich dafür benötigter Tests entfällt mit diesem
Schemawechsel; vorhandene Sicherungen bleiben erhalten.

- Neuinstallationen erhalten die aktuelle Struktur über `EnsureCreated`.
- Bestehende unterstützte Datenbanken erhalten ausschließlich die zusätzliche
  nullable Verwaltungsdauer-Spalte in `GameSessions`; vorhandene Zeilen
  behalten unbekannte Verwaltungsdauer (NULL), alle übrigen Daten bleiben
  unverändert, insbesondere vorhandene Pausenfelder.
- Vor der Tabellenänderung unter Schreibsperre eine vollständige SQLite-Online-
  Sicherung neben der Originaldatei erstellen und über eine frische Verbindung
  prüfen (Integrität, Fremdschlüssel, vollständiger Schema-/Datenabgleich).
  Vor Commit die neue Struktur und den Erhalt aller bisherigen Daten und
  übrigen Schemaobjekte prüfen; bei Fehler Rollback. Das aktuelle Schema
  benötigt weder DDL noch weitere Sicherung. Unbekannte Schemata kontrolliert
  ablehnen.
- Vor einem iPhone-Update, das diese Migration ausführt, die vollständige
  bestehende App-Datenablage über den lokalen Mac-/Xcode-Deploymentweg extern
  sichern und an separater Kopie mit SQLite-Integritäts-/Fremdschlüsselprüfung
  und Datensatz-/Beziehungsabgleich verifizieren. Bei einer Rohkopie muss die
  App beendet sein; WAL und SHM gehören gegebenenfalls zur konsistenten
  Sicherung. Ein `.bgt`-Export allein reicht nicht. Ohne verifizierte externe
  Sicherung keine Ausführung der Migration auf dem Gerät. Keine automatische
  Rücksicherung, Deinstallation oder Datenlöschung; Wiederherstellung nur mit
  erneuter ausdrücklicher Freigabe.

Nach Freigabe den bestehenden lokalen Deploymentweg für ein Update mit
identischer Bundle-ID verwenden. Für die Abnahme genügt, wenn die App nach
dem Update startet und bedienbar ist; ein erneuter Containerexport ist nicht
erforderlich. Die Freigaberegeln für Geräteoperationen bleiben unverändert.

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
3. `bin` und `obj` ausschließlich unter dieser Solution bereinigen.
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
