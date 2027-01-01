# Repository Guidelines

## Arbeitsbeginn und Git

Vor jedem neuen lokalen Auftrag, auch einer reinen Analyse, den Arbeitsstand
mit GitHub abgleichen:

1. `git status` prüfen und den Stand des zugehörigen Upstreams mit `git fetch` abrufen.
2. Ist der saubere Arbeitsbaum nur hinter dem Upstream, ohne Rückfrage per
   Fast-Forward aktualisieren (`git merge --ff-only @{upstream}` in Git Bash,
   in PowerShell `git merge --ff-only "@{upstream}"`).
3. Bei fehlgeschlagenem Fetch, fehlendem Upstream, divergierenden Branches oder
   lokalen Änderungen bei neuerem Remote-Stand vor Arbeitsbeginn Rücksprache halten.
   Lokale Änderungen und Commits bei nicht neuerem Upstream erhalten.
4. Danach die aktuelle `AGENTS.md` und die auftragsrelevanten Quellen beachten.

Bei direktem GitHub-Zugriff ohne lokalen Arbeitsbaum gilt der aktuelle gepushte
Stand als Grundlage. Nach einem mitgeteilten Push die relevanten Quellen neu lesen.

Keine automatischen Branchwechsel, Stashes, Resets oder Rebases. Vorhandene lokale
Änderungen niemals verwerfen, überschreiben oder ungefragt bereinigen. Staging,
Commits, Push, Branchlöschung oder Umschreiben der Git-Historie nur auf ausdrückliche
neue Anweisung des Entwicklers.

## Scope und Entscheidungen

Nur den beauftragten Scope bearbeiten; die kleinste fachlich und technisch
tragfähige Lösung wählen. Bestehende Strukturen nutzen und zusätzliche Abstraktionen
nur bei konkretem Mehrwert einführen. Unbetroffene Funktionen nicht refactoren,
modernisieren oder bereinigen. Auftragsfremde Befunde höchstens kurz nennen.

Vor Empfehlungen das Problem, Verantwortlichkeiten und relevante Fakten klären;
fachlichen Zustand, Anwendungs- und Präsentationslogik unterscheiden, wo relevant.
Vorschläge des Entwicklers eigenständig bewerten, relevante Risiken, Alternativen
und Gegenargumente nennen und bei ausreichenden Fakten eine klare Empfehlung geben.
Bewertungen nur bei sachlichen Gründen oder geänderten Anforderungen ändern und
dies kurz begründen. Bewusste Entwicklerentscheidungen gelten als Sollzustand.

Auch abgestimmte Aufträge am Ziel, an den kanonischen Vorgaben und am tatsächlichen
Code prüfen. Auf fehlerhafte Annahmen, fehlende Fälle, Widersprüche und
unbeabsichtigte Folgen achten. Stellen neue Erkenntnisse eine wesentliche
Entscheidung infrage, den Konflikt und seine Folgen benennen und die betroffene
Entscheidung vor der Umsetzung mit dem Entwickler klären.

Zustimmung nur auf den konkret besprochenen Vorschlag beziehen. Beispiele und
Aufzählungen nur bei klarer Absicht als abschließend behandeln. Aus erkannten
Lücken keine zusätzlichen Anforderungen oder eigenmächtigen Erweiterungen des
Auftrags ableiten.

Technische Details innerhalb der bestehenden Vorgaben selbst entscheiden und
lösbare Hindernisse eigenständig beheben. Bei offenen relevanten Produkt-, UX-,
Architektur- oder Persistenzentscheidungen, notwendigen Regel-/Scope-Änderungen,
Freigaben oder tatsächlichen Blockern den Entwickler einbeziehen.
Keine Anforderungen erfinden.

## Zugriffsgrenzen und Sicherheit

Dateizugriffe und Suchen auf dieses Repository beschränken. Externe Pfade nur
auf ausdrücklichen Auftrag für den konkreten Pfad nutzen. Eine Ausnahme ist
aufgabenbezogener Lesezugriff auf das Materialarchiv gemäß
[SETUP.md](SETUP.md#entwicklungs--und-arbeitsmaterial); Änderungen, Verschieben,
Löschen oder Ausführen von Archivdateien bedürfen ausdrücklicher Freigabe.
Fehlende externe Dateien oder Abhängigkeiten melden statt systemweit zu suchen.

Die benötigte installierte Toolchain (z. B. Git, .NET SDK, NuGet, Compiler und
Test-Runner) darf regulär verwendet werden; dies erlaubt keine Durchsuchung
ihrer Installationsverzeichnisse.

Keine Secrets, Zugangsdaten oder privaten Kennungen in versionierten Dateien,
Patches, Commits oder bereitgestellten Diagnoseausgaben. Logs und Diagnosen vor
Weitergabe gemäß [SETUP.md](SETUP.md#repository--und-log-sicherheit) redigieren.

## Arbeitsweise und Kontext

Den geeignetsten verfügbaren Arbeitsweg wählen. Analyse, Review, Recherche und
Dokumentationsänderungen ohne lokalen Ausführungsbedarf direkt erledigen;
aktualisierte Dateien oder Patches bereitstellen. Lokale Coding-Werkzeuge nutzen,
wenn Arbeitsbaumzugriff, Codeänderungen, Builds, Tests oder lokale Ausführung
erforderlich sind. Keine automatische Delegation oder doppelte Analyse.

Genau einen Agenten einsetzen; Subagenten, parallele Agenten und Best-of-N nur
auf ausdrücklichen Benutzerauftrag. Bei Codex-Aufträgen Modell, Denkaufwand, Agentenzahl, gegebenenfalls Versionsart
und Verifikationsumfang aufgabenbezogen empfehlen. Qualität, Unsicherheit, Risiken,
Bearbeitungszeit und Ressourcenverbrauch einschließlich Nacharbeit abwägen.
Keine festen Modellzuordnungen. Erforderliche Sorgfalt und Prüfungen nicht allein
zur Tokenersparnis einschränken.

Zusammengehörige Aufgaben mit gemeinsamer Analyse, Umsetzung oder Verifikation
bündeln, auch featureübergreifend. Nur bei konkretem Vorteil trennen, etwa bei
unterschiedlichen Risiken, offenen Grundsatzentscheidungen oder Freigaben.
Arbeitspakete erhalten einen klaren Scope, Teilziele und überprüfbare Erfolgskriterien.

Nur die konkret relevanten Dateien und Abschnitte lesen. Vorhandene gültige
Erkenntnisse wiederverwenden. Weitere Quellen, Git-Historie, Issues, Logs,
Inventuren, Benchmarks oder Recherchen bei konkretem Bedarf heranziehen.
Bei Fehlschlägen zunächst Ursache und Evidenz prüfen, statt den Kontext
vorsorglich auszuweiten.

Passende externe Skills (z. B. https://github.com/dotnet/skills für .NET, C# und MAUI)
bei konkretem Bedarf ergänzend nutzen. Projektvorgaben und explizite Aufträge
haben Vorrang vor Skill-Empfehlungen.

## Kanonische Dokumentation

Fachliche und technische Detailregeln stehen ausschließlich in ihren jeweils
zuständigen Dokumenten. Bei relevanten Widersprüchen zwischen Code und Sollzustand
oder zwischen Quellen zuerst klären, nicht stillschweigend eine Seite wählen.
Bei einer konkreten Spielaufgabe die allgemeine kanonische Quelle und die
passende gleichnamige Ergänzung unter `docs/Games/<GameName>/` lesen, sofern sie
existiert. Spezialdokumente nur bei entsprechendem Aufgabenbezug.

| Thema | Quelle |
|---|---|
| Produktverhalten | `docs/PRODUCT_SPEC.md` |
| Architektur, Schichten, Module | `docs/ARCHITECTURE.md` |
| Domain und Persistenz | `docs/DATA_MODEL.md` |
| Code, C#, XAML, Async, Naming | `docs/CODE_GUIDELINES.md` |
| Testauswahl, Testcode, Doubles, DI- und Persistenztests | [docs/TEST_GUIDELINES.md](docs/TEST_GUIDELINES.md) |
| Designsystem und Interaktion | `docs/UI_DESIGN_GUIDE.md` |
| Screens und Navigation | `docs/UI_WIREFRAME.md` |
| Import/Export | `docs/IMPORT_EXPORT.md` |
| Drittanbieter und Lizenzen | `docs/THIRD_PARTY_LICENSE_POLICY.md` |
| Umgebung, Build, Tests, DB, Versionierung, Lieferung, Arbeitsmaterial | `SETUP.md` |
| Technische Aufgaben und Soll-/Ist-Abweichungen | `docs/TODO.md` |
| Zukünftige Produktfeatures und offene Produktentscheidungen dazu | `docs/ROADMAP.md` |
| Dokumentzuständigkeiten und Generalisierungstest | `docs/README.md` |
| Projektüberblick / Historie | `README.md` / `CHANGELOG.md` |

Die Tabelle dient der gezielten Auswahl, nicht als Pflichtlektüre. Bei neuen,
verschobenen oder unklar zugeordneten Dokumenten gilt `docs/README.md`.
Soll-Dokumente enthalten keine offenen technischen Statusnotizen. Roadmap-Einträge
sind keine Implementierungsfreigabe. README und Changelog nur bei tatsächlichem
Orientierungs- bzw. Historienbedarf lesen.

## Umsetzung und Verifikation

Beauftragte Änderungen vollständig umsetzen, die für den Scope notwendige
Verifikation durchführen und verursachte Fehler beheben. Sichere lokale
Builds und automatisierte Tests gemäß `SETUP.md` sind ohne zusätzliche Rückfrage
erlaubt, soweit sie keine produktiven Nutzerdaten berühren. Tests nicht entfernen, abschwächen oder umgehen,
nur um einen grünen Lauf zu erreichen.

- Reine Markdown-Änderungen: Inhalt, Konsistenz und Diff prüfen; kein Build/Test.
- Code-/Projektänderungen: kleinste aussagekräftige Prüfmenge wählen. Normale
  Obergrenze ohne besondere Freigabe: ein Solution-Build, je ein Lauf der Core-
  und Application-Tests; kein Pflichtprogramm. Nur gescheiterte notwendige
  Prüfungen nach Ursachenbehebung wiederholen, unabhängig erfolgreiche nicht
  ohne konkreten Grund erneut ausführen.
- Zusätzliche Plattform-/Release-/Trimming-Matrizen, ABI-/Paketanalysen,
  Screenshots, manuelle UI-Prüfungen oder alternative Prüfverfahren nur auf
  ausdrücklichen Auftrag. Simulator-/Emulator-/Geräteläufe nie standardmäßig
  durchführen; unmittelbar vor Ausführung jeweils ausdrückliche Bestätigung
  einholen. Umfang und Abbruchkriterien aus `SETUP.md` beachten.
- In der Pre-Alpha Entwicklung und aktive Verifikation auf tatsächlich genutzte
  Geräte und OS-Stände gemäß [SETUP.md](SETUP.md#plattformkompatibilität)
  konzentrieren. Moderne unterstützte APIs mit angemessenen Verfügbarkeitsprüfungen
  bevorzugen; keine vorsorgliche Legacy-Unterstützung. Optionale Funktionen
  dürfen auf älteren Systemen entfallen; Mindestplattformen, Kernfunktionen und
  bestehende Kompatibilitätsmaßnahmen nicht eigenständig ändern. Konkrete
  Kompatibilitätsprobleme dokumentieren und notwendige Produktentscheidungen klären.
- Bei beauftragten Konsolidierungen oder Regelreviews den ganzen beauftragten
  Scope in einem eigenen abschließenden Review-Schritt gegen die relevanten
  kanonischen Regeln prüfen. Bei sonstigen Codeänderungen den Änderungsumfang
  entsprechend prüfen. Naming, Lesbarkeit und Formatierung direkt am Code
  beurteilen; grüne Builds/Tests und Formatter ersetzen diese Prüfung nicht.
  Regelabweichungen im Scope beheben oder notwendige Ausnahmen nach den
  zuständigen Regeln klären. Verbleibende Abweichungen und begründete Ausnahmen
  im Abschlussbericht konkret benennen.

Sind Zielzustand und erforderliche Verifikation erreicht, die Aufgabe beenden.
Keine zusätzlichen Prüfungen allein zur Sicherheit.

## Abschluss und Versionierung

Versionswerte und `CHANGELOG.md` ausschließlich nach `SETUP.md` behandeln.
Nach Änderungen `git diff` und `git status` prüfen, neue unversionierte Dateien
direkt kontrollieren.

Kurz berichten: Ergebnis, tatsächlich ausgeführte Verifikation, relevante
Abweichungen und Ausnahmen, offene Prüfungen/Risiken, Git-Status und gegebenenfalls
Commitvorschlag gemäß `SETUP.md`. Keine Tätigkeitschronik.
