# Boardgame Tracker – Code Guidelines

## 1. Geltungsbereich und Priorität

Kanonische Quelle für C#- und XAML-Stil, Benennung, Lesbarkeit, ViewModels,
Async, Kommentare und Fehlerbehandlung. Keine Freigabe zur Änderung unberührter
Dateien (Scope und Verifikation: `../AGENTS.md`).

- `.editorconfig`: maschinenprüfbare Formatierungs- und Naming-Regeln; hier
  stehen ihre Anwendung und nicht zuverlässig maschinell prüfbare Regeln.
- `ARCHITECTURE.md`: Schichten, Abhängigkeiten, Rollen und Navigationsverträge.
- [TEST_GUIDELINES.md](TEST_GUIDELINES.md) ergänzt diese Regeln für Tests.
- `UI_DESIGN_GUIDE.md` / `UI_WIREFRAME.md`: Design/Interaktion bzw. konkrete Screens.

Zuerst die kanonische Regel anwenden, dann regelkonforme Stellen mit gleicher
Verantwortung als Orientierung nutzen. Gleichartige Probleme gleich lösen,
unterschiedliche Anforderungen nicht künstlich vereinheitlichen.

### Leseschlüssel: verbindliche Regeln und illustrative Beispiele

- Die Guidelines sind verbindliche Projektvorgaben. Gebote und Verbote (auch
  ohne ausdrückliches „muss“) einhalten; notwendige Abweichungen mit dem
  Entwickler klären.
- **Bevorzugt/grundsätzlich** bezeichnet den Standard für neuen oder ohnehin
  überarbeiteten Code. Technische, semantische oder Lesbarkeitsgründe können
  Abweichungen rechtfertigen. **Darf** kennzeichnet eine zulässige Alternative.
- Auch bei Konsolidierungen gut lesbaren, zulässigen Bestand nicht allein
  zugunsten einer bevorzugten Schreibweise ändern. Änderungen sollen eine
  verbindliche Vorgabe erfüllen oder Lesbarkeit, Wartbarkeit oder fachliche
  Konsistenz nachvollziehbar verbessern. Eine verbreitete Abweichung oder
  grüne Tests allein rechtfertigen keine Ausnahme von verbindlichen Regeln.
- Codebeispiele erläutern das jeweilige Muster, nicht den verbindlichen
  Fach-/Architekturvertrag. Sie sind keine Implementierungsaufträge oder
  Kopiervorlagen, keine Vorgabe für Typen/Membernamen und kein Beleg vorhandener APIs.
  Nicht dargestellte Varianten und Randfälle im tatsächlichen Code prüfen.
- Beispielnamen nur passend zur tatsächlichen Verantwortung, den Aufrufern
  und Verträgen verwenden. Bei scheinbaren Widersprüchen gilt die formulierte
  Regel bzw. die zuständige kanonische Fach-/Architekturquelle.

## 2. Namen und Verantwortlichkeiten

Namen sollen erkennen lassen, **was** ein Zustand beschreibt oder **welche** Aktion
ausgeführt wird – möglichst ohne die Implementierung öffnen zu müssen.

- Typen nach Gegenstand und Aufgabe benennen. Rollen aus
  [ARCHITECTURE.md](ARCHITECTURE.md#10-rollen) als Suffix verwenden, wenn sie
  die Aufgabe verdeutlichen (z. B. `RunningGameSessionQuery`). Kein Pflichtsuffix
  für jede Rolle. `Helper`, `Manager`, `Service`, `Data` oder `Model` allein
  erklären keine Aufgabe. `Data` kann etwa das Ergebnis einer konkret
  benannten Abfrage von deren ausführendem Typ unterscheiden. Records und
  Projektionen nach fachlicher Bedeutung und Verwendung ihres Inhalts benennen.
  Zusätze wie `Projection`, `Result`, `Data`, `Item`, `Info` oder `Details`
  dürfen eine verständliche Bezeichnung ergänzen, aber nicht ersetzen.
- Vergleichbare Typen und Methoden über Spielmodule hinweg nach demselben
  Muster benennen. Zuerst Gegenstand, Vertrag und Ergebnis vergleichen.
  Für das Laden einer laufenden Partie nach ID genügt z. B. einheitlich
  `GetAsync` an einer eindeutig benannten Query. Eine Suche nach einer
  offenen Partie für Spiel und Gruppe wie `FindOpenAsync` bleibt unterscheidbar.
- Methoden bevorzugen **Verb + Gegenstand**, etwa `LoadCorrectionDraftAsync()` oder
  `RefreshPositionsAndMoveAvailability()`. Kurze Namen wie `SaveAsync()` sind in
  einem eindeutig benannten Editor sinnvoll. Typ- und Methodenname müssen
  gemeinsam Zweck, wesentliches Ergebnis und fachlich relevante Auswahlkriterien
  erkennen lassen. Generische Query-Namen wie `GetAsync`, `ListAsync` oder
  `FindAsync` nur bei eindeutigem und mit vergleichbaren Queries konsistentem
  Vertrag verwenden. Abweichende Ergebnisformen und fachliche Auswahlkriterien
  im Namen ausdrücken (z. B. `ListByGameAsync` oder `GetEditDetailsAsync`),
  ohne den im Typ bereits eindeutigen Gegenstand redundant zu wiederholen.
  Verständlichkeit und semantische Genauigkeit haben Vorrang vor Namenslänge.
  Keine Namen allein zur Verkürzung abkürzen oder verallgemeinern; längere
  Namen sind bei entsprechendem Informationsgehalt ausdrücklich erwünscht.
  Asynchrone Methoden enden auf `Async`.
- Domainmethoden nach ihrer fachlichen Wirkung benennen. `SetPaused(bool, …)`
  setzt den gewünschten Zustand, `BeginScoring(…)` und `Complete(…)` bezeichnen
  Übergänge mit Voraussetzungen. `CaptureColors(…)` erfasst erstmals Werte,
  `RecordHistoricalCorrection(…)` vermerkt eine Korrektur. Ein allgemeines
  `Set`-Präfix ist für Zustandsänderungen nicht erforderlich.
- Fachliche IDs eindeutig benennen (`groupId`, `playerId`, `gameSessionId`), keine
  unnötigen Abkürzungen oder konkurrierenden Begriffe für denselben Sachverhalt.
  Das [Domänenvokabular](ARCHITECTURE.md#4-domänenvokabular) gilt auch für
  Parameter, lokale Variablen, Records, Projektionen und LINQ-Ausdrücke.
  Mengen von IDs als solche benennen, etwa `playerIds` gegenüber `players`.
- Für `Player`, `GroupPlayer` und `GameSession` die Namen `player`, `groupPlayer`
  und `gameSession` verwenden. Für `GameSessionPlayer` bevorzugt `sessionPlayer`,
  alternativ `gameSessionPlayer`. Im Plural entsprechend `sessionPlayers`.
  Der Partiebezug bleibt auch bei Spielzusätzen erkennbar. Für einen
  spielspezifischen `GameSessionPlayer` den Spielnamen oder das zulässige
  Modulkürzel vor `SessionPlayer` setzen. `player`, `participant`, `gsp` oder
  der Spielname mit bloßem `Player` verlieren diese Unterscheidung.
  Für Spieler im Vorbereitungsentwurf die Rolle vor Partiestart benennen,
  etwa `<GameName>PreparationPlayerViewModel`.
- Das im Spielmodul festgelegte Kürzel darf nur dessen eigenen Spielnamen
  in Dateien dieses Moduls ersetzen. Bei langen Namen die Kurzform für
  lokale Variablen (auch in Schleifen und LINQ), private Felder und Parameter
  privater Methoden bevorzugen. Ausgeschriebene Namen bleiben zulässig.
  Keine weiteren Kurzformen erfinden oder jedem Namen ein Kürzel voranstellen.
- Im allgemeinen Code, in anderen Modulen und in nach außen sichtbaren
  Bezeichnern keine Modulkürzel verwenden. Dazu zählen auch Parameternamen für
  benannte Aufrufe und die Namen zurückgegebener Tupelelemente.
  `internal` allein begrenzt die Sichtbarkeit
  in einer gemeinsamen Assembly nicht auf das Modul. Typen, Namespaces und
  Dateinamen ausschreiben. Für Methoden und Properties fachliche Namen wie
  `FindSessionPlayerAsync` und `SessionPlayer` verwenden.
- Bei mehreren DI-Abhängigkeiten Rolle und Typ erkennen lassen, z. B.
  `_editGroupUseCase`, `_gamesQuery`, `_navigationService`, nicht `_activation`
  oder ein mehrdeutiges `_useCase`.
- Technische Dialog- und Formularzustände (`IsBusy`, `IsSaveCompleted`,
  `IsCreateMode`) klar von fachlichen Daten (`PlayerId`, `PlayerName`,
  `IsPlayerGuest`, `IsPlayerArchived`, `GroupName`, `IsGroupArchived`)
  unterscheiden. `IsNew` ist beispielsweise unklar, wenn eigentlich der
  **Erstellmodus des Editors** gemeint ist, nicht eine Eigenschaft des Spielers.
- Fachliche Properties benennen ihren Gegenstand, wenn sie sonst mehrdeutig
  wären; dies **konsistent in vergleichbaren Dialogen** anwenden. `IsArchived`
  lässt offen, *was* archiviert ist; `IsPlayerArchived` bzw.
  `IsGroupArchived` machen es deutlich. Das `Is`-Präfix allein ist keine
  fachliche Gruppierung. Nicht blind jedem Member ein Präfix geben, sondern
  dessen Verantwortung erkennbar machen.
- `IsBusy` bezeichnet allgemein einen gerade laufenden Vorgang; keine
  künstlichen tätigkeitsbezogenen Busy-Namen pro Dialog verlangen.
  `IsSaveCompleted` bezeichnet dagegen einen erfolgreich abgeschlossenen Write,
  unabhängig vom Ergebnis der anschließenden Navigation. Für diesen technischen
  Zustand in vergleichbaren Editoren einheitlich `IsSaveCompleted` verwenden;
  fachlich andere Speicherzustände davon unterscheiden.
- Interne Umbenennungen vollständig in Aufrufern und Bindings nachziehen; keine
  Compatibility-Aliase allein für alte interne Namen.
- Bei Feldern, Properties, Variablen und Parametern einschließlich Lambdas
  Inhalt und relevante Bedeutung ausdrücken. Name und Typ ergänzen sich.
  Namen müssen dem tatsächlichen Inhalt und Verhalten entsprechen. Adjektive
  und Zustandsbezeichnungen nur für tatsächlich definierte Eigenschaften nutzen
  (z. B. `archivedGroups` statt eines nicht definierten `managedGroups`).
  Zeitangaben nach dem tatsächlich erfassten Ereignis benennen, etwa
  `lastStartedAt` statt `lastPlayedAt`, wenn der Partiestart ermittelt wird.
  Bei Zuordnungen auch den Schlüssel benennen, etwa `playerNamesByGroupId`
  oder `scoresByPlayerId`. Ein Typzusatz wie `Lookup` allein erklärt ihn nicht.
- Spezifische Rollen wie Reader, Loader, Provider, Resolver, Factory oder Store
  bevorzugen, wenn sie die Aufgabe genauer als Service beschreiben.
- `Is`, `Has`, `Can` und `Allows` stellen Fragen mit regulärem negativem Ergebnis.
  `Validate` prüft Eingaben, `Ensure` sichert konkrete Voraussetzungen.
  Beide werfen bei Verletzung eine Exception. Gemeinsame Prüflogik nur einmal
  implementieren und keine parallelen APIs auf Vorrat anbieten.
- Fachlich verschiedene Aktionen eigenständig benennen, etwa `Pause`
  und `Resume`. Beide dürfen dieselbe Methode mit unterschiedlichem Ziel
  aufrufen. `SetPaused(bool paused, …)` stellt bei einer laufenden Partie
  den gewünschten Zustand her. Ist er bereits erreicht, ändert sich nichts.
  `ToggleX` kehrt dagegen den Zustand bei jedem Aufruf um.
  Bool-Parameter passen für Zielzustände und Optionen wie `SetEnabled`.
  Bei mehreren fachlichen Modi ein Enum prüfen.
- Bei einem Zustandsübergang den fachlichen Wechsel ausdrücken. Beispielsweise
  kann `BeginScoringAsync` am Use Case die Wertung einleiten und speichern,
  während `EnterScoring` an der Partie den Wechsel aus `Running` nach
  `Scoring` vollzieht. Ein zweiter Übergang ist hier unzulässig. `Set` ist
  kein allgemeines Präfix für Methoden, die Felder ändern. Die Beispiele
  begründen keine pauschale Umbenennung verständlicher Methoden.

**Beispiele zur Benennung** (jeweils unter der genannten Voraussetzung):

| Weniger geeignet | Bevorzugt | Voraussetzung / Grund |
|---|---|---|
| `GroupsQuery.GetGroupByIdAsync` | `GroupsQuery.GetAsync` | Einheitlicher Entity-Ladevertrag nach ID; Typ benennt Gegenstand. |
| `GroupsQuery.GetAsync` | `GroupsQuery.GetEditDetailsAsync` | Liefert Bearbeitungsdaten einschließlich weiterer Informationen statt nur der Gruppe. |
| `GroupsQuery.ListGroupsAsync` | `GroupsQuery.ListAssignedByGameAsync` | Liefert einem Spiel zugeordnete Gruppen. |
| `GetPresenceAsync` | `GetPlayerAndGroupAvailabilityAsync` | Prüft das Vorhandensein sowohl von Spielern als auch Gruppen. |
| `GroupPresence` | `PlayerAndGroupAvailability` | Ergebnis enthält beide Verfügbarkeitsangaben. |
| `GroupGameSessionDateProjection` | `GroupGameSessionStart` | Enthält Gruppen-ID und Partiestart; technische Projektionsform ist nicht die Bedeutung. |
| `managedGroups` | `groups` | Keine besondere fachliche Eigenschaft der geladenen Gruppen. |
| `lastPlayedByGroup` | `lastStartedAtByGroupId` | Schlüssel ist Gruppen-ID, Wert ist letzter Partiestart. |

Die Beispiele zeigen, dass sowohl kurze als auch lange Namen richtig sein können.
Bei temporären Projektionen zuerst prüfen, ob überhaupt ein eigener Typ nötig ist
(siehe Abschnitt 5, Werte und Verträge).

Verbindliche Domänenbegriffe und Rollen stehen in `ARCHITECTURE.md`. Die formale
Groß-/Kleinschreibung und Feldpräfixe stehen in `.editorconfig`.

## 3. Lernorientierter Code und Kommentare

Das Projekt soll modernen, idiomatischen und praxistauglichen C#- und .NET-Code
vermitteln. Passende Standardmittel gegenüber eigenen Sonderlösungen bevorzugen.
Bei gleichwertigen Lösungen diejenige wählen, deren Absicht, Ablauf und
Auswirkungen leichter nachvollziehbar sind. Verständlichkeit hat Vorrang vor Kürze.

Grundlegende Programmier- und C#-Kenntnisse dürfen vorausgesetzt werden.
Geeignete fortgeschrittene Sprachmittel, Framework-Mechanismen und Entwurfsmuster
auch in lernorientiertem Code einsetzen. Ihren konkreten Einsatz bei Bedarf so
erklären, dass er auch ohne Vorerfahrung mit dem Mechanismus verständlich ist.

Wenn sich ein Ablauf für Entwickler ohne Kenntnis des Features schwer erschließt,
zuerst Bezeichner, fachliche Zwischenschritte, Kontrollfluss und Aufgabenteilung
prüfen. Vermeidbare Komplexität im beauftragten Umfang abbauen. Verbleibende
Zusammenhänge gemäß Abschnitt 3.1 bis 3.4 erklären.

XML-Dokumentation erklärt Deklarationen aus Sicht ihrer Benutzer.
Implementierungskommentare erklären nicht offensichtliche Zusammenhänge und
Entscheidungen innerhalb der Implementierung.

### 3.1 Kommentierungsbedarf

XML-Dokumentation ist erforderlich für:

- Zentrale Klassen, Interfaces und Architekturverträge.
- Member, Parameter, Rückgabewerte und Zustände mit nicht unmittelbar
  verständlicher fachlicher oder technischer Bedeutung.
- Framework-Overrides, deren Aufrufgrund oder Zweck nicht offensichtlich ist.
- Nicht offensichtliche private Ablaufzustände, insbesondere bei Lifecycle,
  Entwürfen, Fehlerbehandlung und Retry.

Nicht offensichtliche fachliche Regeln, Algorithmen, Guards, Early Returns,
Reihenfolgen, Transaktionsgrenzen, Seiteneffekte und Framework-/Provider-
Einschränkungen müssen an der zuständigen Stelle erläutert werden, soweit sie
nicht bereits durch verständlichen Code oder den dokumentierten Vertrag erklärt sind.

Besonderen Erklärungsbedarf prüfen, wenn

- mehrere Zustände gemeinsam einen Ablauf steuern oder die Reihenfolge
  überlappender Aufrufe das Ergebnis beeinflusst,
- Anforderungen vorgemerkt, zusammengefasst, verworfen, abgebrochen oder
  wiederholt werden,
- Entwürfe, bereits gespeicherte Änderungen und noch ausstehende Schritte
  auseinandergehalten werden müssen, insbesondere bei Fehlern nach Teilerfolgen,
- die Korrektheit von einer bestimmten Reihenfolge oder Bedingung abhängt, deren
  Zweck im Code schwer erkennbar ist, oder
- ein technischer Mechanismus oder fachlicher Algorithmus erst mit zusätzlichem
  Hintergrundwissen verständlich wird.

Diese Merkmale sind Prüfanlässe. Weder ein bestimmtes Sprachkonstrukt noch die
Sichtbarkeit einer Deklaration begründet allein eine Kommentarpflicht.
Triviale Getter und selbsterklärender Code benötigen keine Kommentare.

### 3.2 Inhalt und Informationsgehalt

Die Summary erklärt zuerst die konkrete Aufgabe oder Bedeutung der Deklaration.
Technische Details, Invarianten und Begründungen ergänzen diese Beschreibung,
ersetzen sie aber nicht. Projektspezifische Begriffe bei Bedarf erläutern.

Je nach Deklaration die nicht offensichtlichen Informationen dokumentieren:

- **Klassen und Interfaces:** Verantwortung, Verwendung und relevante Verträge.
  Bei bewussten Schicht- und Framework-Abstraktionen zusätzlich erklären, warum
  die Trennung existiert, wer die technische Umsetzung übernimmt und welchen
  konkreten Nutzen sie hat. Bei Kapselung vorhandener Framework-, Plattform-
  oder Bibliotheksfunktionen den konkreten Zusammenhang zwischen Abstraktion,
  Implementierung und gekapselter Technologie erklären. Die bloße Aussage,
  welche Abhängigkeit vermieden wird, reicht nicht. Ein konkretes
  Implementierungsbeispiel verwenden, wenn es das Verständnis verbessert.
- **Methoden:** Zweck, Voraussetzungen, Ergebnis, Seiteneffekte und Sonderfälle.
- **Properties, Felder und Enum-Werte:** fachliche oder technische Bedeutung,
  relevante Zustandsübergänge sowie Bedeutung von Standard- und Sonderwerten.
- **Parameter und Rückgabewerte:** Bedeutung, Einschränkungen und besondere
  Ergebnisfälle.
- **Implementierungsabschnitte:** nicht offensichtliche Funktionsweise und
  Gründe für Entscheidungen; insbesondere welches Problem verhindert oder
  welche Invariante geschützt wird.

Wenn sich ein Konzept erst aus dem Zusammenspiel mehrerer Zustände, Variablen, Anweisungen
oder Methoden ergibt, den Ablauf zusammenhängend an der verantwortlichen Methode
oder Klasse erklären. Vom konkreten Problem ausgehen und zeigen, wie der
Mechanismus es löst. Dabei erläutern, welche Aufgabe die einzelnen Zustände haben,
wie sie zusammenwirken und welche Bedingung auch in relevanten Sonderfällen
erhalten bleiben muss.
Wenn der Grund für eine Maßnahme schwer erkennbar ist, beschreiben, was ohne
sie passieren könnte und wie sie das verhindert.

Wirkt eine erneute Abfrage nach einer Benutzereingabe redundant, an der
verantwortlichen Stelle erklären, welche Annahme inzwischen veraltet sein
kann und weshalb die Prüfung in die Schreibtransaktion gehört. Beispiel
ist der [Partiestart](ARCHITECTURE.md#entity-id-oder-einzelwert-übergeben).

Bei zeitabhängigen Abläufen, Nebenläufigkeit, Zustandsübergängen oder
vergleichbar schwer nachvollziehbaren Mechanismen ein konkretes Ablaufbeispiel
verwenden, wenn dieses das Verständnis wesentlich verbessert. Der Umfang richtet
sich nach dem Erklärungsbedarf, nicht nach der Anzahl der Codezeilen.

Bei komplexen ViewModels darf die Typ-Summary den tatsächlichen fachlichen Ablauf
mit Schritten und wichtigen Zustands- oder Persistenzgrenzen erläutern.
Im Gruppeneditor können nummerierte Schritte etwa Entwurf, Mitgliederauswahl,
Spielzuordnung, Duplikatentscheidung und tatsächliches Speichern unterscheiden.
Bei einfachen Typen ist keine Ablaufbeschreibung erforderlich.

Die grundlegende Aufgabe und Bedeutung müssen ohne Untersuchung der Implementierung
oder mehrerer Aufrufstellen verständlich sein. Kommentare dürfen nicht lediglich
Bezeichner, Typen oder offensichtlichen Code umformulieren. Missverständliche
Bezeichner und unnötig komplizierten Code bevorzugt verbessern, soweit dies zum
Auftrag gehört. Informationsgehalt hat Vorrang vor Kürze; unnötige Wiederholungen
vermeiden.

### 3.3 Form und Platzierung

C#-Bezeichner und Code-/XML-Kommentare sind **Englisch**; Projektdokumentation ist
**Deutsch**. Kommentare in verständlicher Sprache und vollständigen Sätzen schreiben.

XML-Dokumentation (`///`) steht unmittelbar vor der Deklaration einschließlich
ihrer Attribute. Kurze Summaries dürfen einzeilig, umfangreichere mehrzeilig sein.
XML-Tags gezielt nach ihrem Zweck verwenden:

- `<summary>`: eigenständig verständliche grundlegende Aufgabe, Bedeutung und relevantes Verhalten
  (auch in der IntelliSense-Kurzinformation verständlich).
- `<remarks>`: ergänzende technische Zusammenhänge, Hintergründe, Einschränkungen und Invarianten.
- `<param>`, `<typeparam>`, `<returns>`, `<value>`: relevante Parameter- und
  Wertbeschreibungen, insbesondere nicht offensichtliche Ergebnisfälle und die konkrete
  Bedeutung optionaler Standardwerte (z. B. null bedeutet Erzeugung einer neuen ID bzw.
  Verwendung der aktuellen UTC-Zeit). Selektive Param-Dokumentation auch ohne Summary
  zulässig, wenn keine weiteren Informationen benötigt werden; Compilerwarnungen wie CS1573
  gezielt prüfen und nicht durch redundante Dokumentation beseitigen.
- `<exception>`: relevante Ausnahmebedingungen des Vertrags.
- `<example>`: bei Bedarf einen konkreten Anwendungs- oder Implementierungsfall zeigen.
- `<see cref="..."/>`, `<seealso cref="..."/>`: hilfreiche Verweise auf auflösbare Typen und Member.
- `<paramref name="..."/>`, `<typeparamref name="..."/>`: Verweise auf Parameter und Typparameter.
- `<c>`: kurze Codeausdrücke und nicht auflösbare Codebezeichner.
- `<code>`: mehrzeilige Quellcodebeispiele, auch innerhalb von `<example>`.
- `<para>`: Absätze in längeren Erläuterungen. Bei komplexeren Kommentaren strukturierte, unterstützte XML-Dokumentationstags verwenden, z. B. `<para><b>Heading</b></para>`, `<b>`, `<i>` sowie `<list type="bullet">`, `<list type="number">` oder `<list type="table">` mit passenden `<item>`, `<term>` und `<description>`-Elementen. Nur gültige und vom relevanten Dokumentationswerkzeug unterstützte Formatierung verwenden, keine beliebigen HTML-Strukturen. Dies gilt für alle XML-Kommentare einschließlich Tests.
- `<inheritdoc/>`: geeignete bestehende Vertragsdokumentation übernehmen.

Informationen nicht zwischen XML-Elementen wiederholen. Keine zusätzlichen Projekt- oder Bibliotheksreferenzen nur zur Auflösung von cref einführen. Keine IDE-spezifischen Formatierungstricks oder künstlichen Längenlimits; die Hover-Darstellung bestimmt die IDE.

Bei einem Rückgabewert wie `bool` erläutern, wie sich ein blockierter Aufruf,
ein fehlgeschlagener und ein bereits abgeschlossener Schreibvorgang auf das
Ergebnis auswirken, sofern das zum Vertrag gehört. Bei Overrides wie
`OnBackButtonPressed()` gegebenenfalls System-Zurück vom Header-Button abgrenzen.

Gemeinsame Verträge an ihrer maßgeblichen Deklaration dokumentieren.
Implementierungen ergänzen nur relevante Besonderheiten. Begründungen nicht an
jeder Aufrufstelle wiederholen. Eine Notiz an der DI-Registrierung darf eine
nicht offensichtliche Adapterwahl erklären.

Die Bedeutung einzelner privater Ablaufzustände direkt am Feld mit XML-Summary
dokumentieren. Diese Angaben ergänzen die zusammenhängende Prozessbeschreibung
und ersetzen sie nicht. Lokale Implementierungskommentare (`//`) unmittelbar am
betreffenden Abschnitt platzieren, wenn dort eine zusätzliche Erklärung nötig ist.

Ausführliche Architekturentscheidungen, Alternativen und Kosten gehören in
`ARCHITECTURE.md`; fachliche Detailregeln in die zuständigen kanonischen Dokumente.

### 3.4 Pflege und Beispiele

Betroffene Dokumentation auf Korrektheit und Informationsgehalt prüfen.
Hilfreiche Kommentare erhalten und bei Bedarf an das tatsächliche Verhalten
anpassen. Redundante Kommentare zusammenführen oder entfernen, ohne relevante
Informationen zu verlieren.

Bei der Abschlussprüfung erklärungsbedürftiger Änderungen die Perspektive eines
Entwicklers einnehmen, der den Bereich noch nicht kennt. Kann er anhand von Code
und Kommentaren das Problem und den Lösungsweg erklären, das Verhalten in
relevanten Sonderfällen vorhersagen und einschätzen, welche Zustände bei einer
Änderung geschützt bleiben müssen? Muss er dafür wesentliche Zusammenhänge
erst aus verstreuten Einzelstellen rekonstruieren, die Erklärung an der
verantwortlichen Stelle verbessern.

Keine nicht beauftragte flächendeckende Kommentarüberarbeitung durchführen.

**Beispiel: Architekturvertrag.** Die Summary erklärt Aufgabe, Zuständigkeit
und Nutzen der Trennung. Die wesentlichen Gründe gehören in die Summary, da das Example je nach Editor
fehlen kann. Die Trennung betrifft nur die Navigation. Das Example zeigt die Verwendung.

```csharp
/// <summary>
/// Lets ViewModels request navigation without depending on MAUI Shell.
/// A Shell adapter performs the navigation, while tests can replace
/// this interface with a fake to verify navigation without a running UI.
/// </summary>
/// <example>
/// After a successful save: <c>await _navigationService.GoBackAsync();</c>
/// </example>
public interface INavigationService {
    Task GoBackAsync();
    Task NavigateToMainSectionAsync(AppMainSection section);
}
```

**Beispiel: Nicht offensichtliche Property.** Der Kommentar erklärt die Bedeutung
und den Sonderwert statt lediglich den Property-Namen zu wiederholen.

```csharp
/// <summary>
/// Optional localized label identifying the type of game in the My Games overview.
/// Returns null when no additional label is needed.
/// </summary>
string? KindText => null;
```

**Beispiel: Ablaufzustand bei Save-/Navigations-Retry.** Die Summary erklärt
Zustand und geschützte Invariante.

```csharp
/// <summary>
/// Set to true after a successful save to preserve the completed state if navigation fails.
/// This prevents further editing or saving while the dialog remains open,
/// allowing the user to retry leaving without modifying the saved player.
/// </summary>
[ObservableProperty]
public partial bool IsSaveCompleted { get; private set; }
```

**Beispiel: Lifecycle-Override bei entsprechender Gefahr.** Der Kommentar erklärt
Aufrufgrund und die Notwendigkeit des Guards.

```csharp
/// <summary>
/// MAUI calls this when the page appears or resumes; dialog transitions may
/// also trigger it. Skip loading while a dialog is open, or unsaved form
/// changes could be overwritten.
/// </summary>
protected override async void OnAppearing() {
    base.OnAppearing();
    if (AppDialogPage.IsOpen(this))
        return;

    if (_groupId != Guid.Empty)
        await _viewModel.LoadAsync(_groupId);
}
```


**Beispiel: technischer Speichervertrag.**

```csharp
/// <summary>
/// Reads and persists local game activation settings.
/// Games are enabled by default unless explicitly disabled.
/// </summary>
/// <remarks>
/// Implementations wrap the platform's preference API, keeping storage
/// keys and storage-specific logic outside Application.
/// </remarks>
/// <example>
/// In .NET MAUI, <c>MauiGameEnabledStore</c> wraps <c>IPreferences</c>,
/// which uses <c>SharedPreferences</c> on Android and
/// <c>NSUserDefaults</c> on iOS.
/// </example>
public interface IGameEnabledStore {
    bool IsEnabled(string gameKey);
    void SetEnabled(string gameKey, bool enabled);
}
```

Da Application MAUI nicht referenziert, steht hier `<c>` für den Typnamen.
In der MAUI-Implementierung ist `<see cref="IPreferences"/>` geeignet.

**Beispiel: Zusammenspiel asynchroner Ladevorgänge.** Die Methodendokumentation
erklärt den gemeinsamen Ablauf und die Koordination der Zustände. Das Example
zeigt den zeitlichen Ablauf anhand mehrerer überlappender Anfragen. Die
individuelle Bedeutung privater Ablaufzustände weiterhin an den Feldern
dokumentieren, ohne die Erklärung des Zusammenspiels dort zu wiederholen.

```csharp
/// <summary>
/// Refreshes the groups for the current game without losing
/// overlapping load requests.
/// </summary>
/// <remarks>
/// <para>
/// Only one load runs at a time. <c>_loading</c> provides a shared completion
/// signal, while <c>_pendingLoad</c> stores the latest requested refresh.
/// A null value means no additional refresh is pending.
/// </para>
/// <para>
/// <c>_contextVersion</c> invalidates results when the game changes
/// or the page is left.
/// </para>
/// <para>
/// <c>TaskCompletionSource</c> allows overlapping callers to await the
/// same loading sequence. <c>RunContinuationsAsynchronously</c> prevents
/// their continuations from executing inline during completion.
/// </para>
/// </remarks>
/// <example>
/// <para>Three overlapping refresh requests in the same game context:</para>
/// <list type="number">
///   <item><description>Request A starts loading.</description></item>
///   <item><description>Requests B and C arrive during A's database query.</description></item>
///   <item><description>A discards its obsolete results.</description></item>
///   <item><description>One additional load processes the latest request (C).</description></item>
///   <item><description>All waiting callers complete once no refresh remains.</description></item>
/// </list>
/// </example>
public async Task LoadAsync(CancellationToken cancellationToken = default) {
    // Implementation omitted.
}
```

## 4. Dateien, Klassen und Methoden gliedern

**ViewModels** bevorzugt gliedern in Konstanten/statische Felder,
explizite `readonly`-DI-Felder, Konstruktor, eigenen Zustand (private Felder und
Properties), Lifecycle-/Load-Methoden und weitere Methoden entlang des Ablaufs.
Hilfsmethoden beim zugehörigen Ablauf halten.

Properties, Collections und abgeleitete Bedingungen nach Verantwortung und
zusammengehörigen Teilabläufen gruppieren, etwa Mitgliederauswahl, Entwurf neuer
Mitglieder, Spielzuordnung und Duplikatentscheidung. Technische Dialog-/Formular-
und übergreifende Prozesszustände als eigenen Bereich von fachlichen Daten
trennen (siehe auch Abschnitt 2). Berechnete Properties bei ihrer Datenquelle halten, insbesondere
`IsNotBusy` direkt unter `IsBusy` ohne Leerzeile (Abschnitt 6).
`CanEdit` oder fachlich eigenständiges `CanSave` beim verwandten Prozesszustand
halten. Keine starre Gruppierung nach Sichtbarkeit, Typ oder Alphabet.
Abschnitte bevorzugt durch Leerzeilen, längere Blöcke hilfreich gliedern; keine
zusätzlichen Klassen, Regionen oder Wrapper ohne eigenen Nutzen.

**Lebensdauer von Zuständen:** Werte im kleinsten fachlich sinnvollen Bereich
halten. Wird ein Wert nur innerhalb eines Aufrufs benötigt, eine lokale
Variable verwenden. Ein `await` allein erfordert kein Feld. Bei Änderungen am
Ablauf prüfen, welche Felder, Zwischenspeicher und Flags noch über Aufrufe hinweg
benötigt werden und wer ihren Wert später liest.

**Methoden:** Auch **innerhalb** einer Methode die Schritte in logischer,
fachlicher und zeitlicher Reihenfolge anordnen: Vorbedingungen → Daten laden →
Ergebnis prüfen → zusammengehörige Eigenschaften übernehmen → Collections
aufbauen → erfolgreich abschließen. Unabhängige Phasen mit Leerzeilen trennen,
ohne Überschriftenkommentare für Selbstverständliches. Die Reihenfolge niemals
allein kosmetisch ändern, wenn Fehler-, Nebenläufigkeits- oder Zustandssemantik
betroffen ist. Beispielsweise eine Kennung, die "bereits geladen" signalisiert,
erst nach **vollständig erfolgreichem** Laden setzen. Bei Lademethoden
beispielsweise `IsBusy = true;` und `ErrorMessage = null;` als Prozessbeginn
zusammenhalten, dann eine Leerzeile vor dem **zusammenhängenden** Laden und
Übernehmen der fachlichen Werte. Zwischen der geladenen `Player`-Variablen
und der anschließenden Zuweisung von `PlayerName` ohne sachlichen Grund
keine Leerzeile setzen.

Methoden mit mehreren zusammengehörigen Nebenwirkungen entsprechend benennen
(z. B. `RefreshPositionsAndMoveAvailability()` statt `UpdatePositions()`).

### Komponenten und Dateien

- Fachlich zusammengehörige Operationen mit gemeinsamen Abhängigkeiten und
  Lebenszyklen bündeln, z. B. mehrere Gruppenabfragen. Innerhalb einer Klasse
  direkt zusammenarbeiten. Keine künstliche Aufteilung mit anschließender
  DI-Verdrahtung. Fachlich getrennte Verantwortungen, stark abweichende
  Abhängigkeiten oder Lebensdauern sprechen für eigene Klassen. Query-Klassen
  nach fachlicher Verantwortung zuschneiden, nicht allein nach aufrufendem
  Screen, ViewModel oder Ergebnisform. Nutzt eine Query überwiegend Operationen
  einer anderen Query, die Verantwortungsgrenze prüfen; eine Trennung braucht
  einen konkreten fachlichen oder technischen Nutzen. Beispiel: Eine Übersicht
  aktivierter Spiele mit letztem Partiestart und offenen Partien gehört in die
  zuständige `GamesQuery`, wenn sie dieselbe fachliche Verantwortung und
  Datenbasis nutzt; keine zusätzliche `PlayOverviewQuery` allein für den Screen.
  Eine eigenständige spielübergreifende Auswertung mit eigener Verantwortung
  kann dagegen eine eigene Query rechtfertigen.
- Eigenständige Klassen jeweils in `<Typname>.cs` ablegen. Das gilt auch für
  eigenständige Queries und Use Cases desselben Slices. Keine Klasse pro
  aufrufbarer Methode und keine Sammelklassen. Die fachliche Ordnerstruktur
  folgt [ARCHITECTURE.md](ARCHITECTURE.md#5-vertical-slices-und-ordner).
- Bei rein organisatorischem Bedarf durch den Umfang einer Klasse sind
  fachlich gegliederte Partials wie `GroupQueries.Search.cs` zulässig.
  Sie ändern keine Verantwortungsgrenze. Keine künstliche Aufteilung nach
  Zeilen-, Methoden- oder Typenzahl. XAML- und Plattformkonventionen erhalten.
- Reine Ein-/Ausgaberecords einer Komponente grundsätzlich beim Haupttyp
  belassen, auch mehrere kurze öffentliche Records mit mehreren Aufrufern.
  Dasselbe bevorzugt für kleine sliceeigene Commands, Inputs und Hilfstypen.
  Eigenständige öffentliche Verträge und Extension Points separat halten.
  Unabhängige Verwendung, Verhalten, Komplexität oder ein eigener Änderungsgrund
  können eine eigene Datei rechtfertigen.
- Reine Implementierungsdetails einer Klasse als private verschachtelte Typen
  abbilden. Öffentlich nur mit konkretem Nutzen der expliziten Zuordnung.
  Häufig genügt schon der fachliche Namespace.
- Methoden bei eigenständiger Verantwortung, Komplexität oder echter
  Wiederverwendung auslagern. Bei verschiedenen Abläufen nur die gemeinsamen
  Schritte teilen. Weiterleitungen dürfen die öffentliche Absicht verdeutlichen.
- Zustandslose Regeln bevorzugt statisch implementieren, auch umfangreiche
  Berechnungen. Bei Zustand, gemeinsamer Konfiguration, Abhängigkeiten oder
  eigenem Lebenszyklus Instanzen nutzen. Konfiguration nicht allein für eine
  statische Implementierung immer wieder durchreichen.

### Regionen

`#region` ist zur Navigation erlaubt, aber ersetzt keine klare Verantwortung.
Für lokalisierte Titel und Buttontexte z. B. `#region Localized UI Text` mit
`SaveText`; diese Region darf dort stehen, wo sie den Lesefluss am besten
unterstützt, nicht zwingend am Dateiende. Keine künstlichen `partial`-Dateien
oder verschachtelten Typen nur für einfache UI-Texte anlegen.

## 5. C#-Stil und Kontrollfluss

Die maschinenprüfbaren Formatierungs- und Naming-Optionen stehen in
`.editorconfig`. Es gelten **vier Leerzeichen**, keine Tab-Zeichen, und
öffnende geschweifte Klammern bei Typen, Methoden und Kontrollstrukturen auf
derselben Zeile (**K&R**). Schließende Klammern stehen normalerweise allein;
Ausnahmen sind direkt zusammengehörige Fortsetzungen (siehe unten) und kompakte
Property-Accessors. Beispiele verdeutlichen auch nicht maschinell prüfbare Regeln.

- Typen überwiegend **explizit** schreiben (`string`, `bool`, `Guid`, Enums,
  übersichtliche Modelltypen); `var` nur, wenn es für komplexe Typen lesbarer oder
  erforderlich ist. Keine rein mechanische `var`-Umstellung.
  Bei eindeutigem Zieltyp target-typed `new()` verwenden.
- Bei `if`, `foreach` und vergleichbaren Kontrollstrukturen mit **genau einer
  einfachen Anweisung** gewöhnlich **keine** Klammern; die Anweisung steht
  eingerückt auf einer eigenen Zeile. Bei **mehreren Anweisungen** einen
  mehrzeiligen Klammerblock verwenden. Bei verschachtelten Kontrollstrukturen
  dürfen Klammern die Zuordnung von `else` und den Ablauf verdeutlichen.
- **Eine Anweisung je Zeile.**
- Einfache, seiteneffektfreie Voraussetzungen derselben Aktion mit gleicher
  Abbruchreaktion bevorzugt in einem Guard zusammenfassen, auch wenn sie
  unterschiedliche Gründe für den Abbruch ausdrücken. Guards trennen, wenn
  die Reaktionen verschieden sind, eigenständige Verarbeitungsschritte sichtbar
  werden oder die Kombination schwer lesbar wird. Die Zahl der Bedingungen
  allein entscheidet nicht.
  Zustandsändernde Aufrufe wie `TryBeginNavigation()` als eigenen Schritt nach
  den unabhängigen Vorprüfungen darstellen. So bleibt sichtbar, wann die Sperre
  gesetzt wird und ab wann sie wieder freigegeben werden muss. Beim Aufteilen
  Auswertungsreihenfolge und Kurzschlussverhalten erhalten. Ein übersichtliches
  `TryParse` mit lokalem Ergebnis darf direkt in der Bedingung stehen.
- **Early Returns** für erwartete Abbruchbedingungen bevorzugen, wenn sie den
  Ablauf abflachen. Unabhängige Validierungs-Guards mit Rückgabe nicht künstlich
  zu `else if`-Ketten verbinden; `if`/`else` ist für echte gegenseitig
  ausschließende Alternativen (etwa Erstellen oder Aktualisieren) sinnvoll.
  Nach abschließendem `return` oder `throw` kein überflüssiges `else`.
  Unerwartete Fehler nicht stillschweigend als erfolgreichen No-op behandeln.
  Ein lesbares einzeiliges `?? throw` ist für einen unerwarteten fehlenden
  Pflichtwert erlaubt; keine Pflicht, dafür einen künstlichen Mehrzeilenblock
  zu bauen. Eine existierende Vertrags-/Fehlergrenze nutzen, statt Validierung
  in jeder Schicht zu duplizieren.
- `else`, `catch` und `finally` folgen direkt der schließenden Klammer des
  vorherigen Blocks (`} else`, `} catch`, `} finally`). Bei je **einer einfachen
  Anweisung** im `if`- und `else`-Zweig bleiben beide Zweige dagegen ohne
  Klammern; `try`, `catch` und `finally` benötigen immer ihre Blöcke.
- Gemeinsame Abschlussschritte nicht unnötig in mehreren Branches duplizieren.
  Beispiel: Bei bereits erfolgreichem Save nur den Write überspringen, danach
  denselben Navigationsaufruf verwenden.
- Ternäre Ausdrücke nur für offensichtliche **Wertauswahl**; keine komplexen
  `if`-Bedingungen, verschachtelten ternären Ausdrücke oder Auswahl unterschiedlicher (insbesondere asynchroner)
  Methodenaufrufe per `?:`.
- Fachliche Zwischenergebnisse benennen, wenn sie eine eigenständige Teilfrage
  oder einen schwer erkennbaren Verarbeitungsschritt sichtbar machen. Bei einer
  Gruppenzuordnung kann etwa `remainingPlayerIds` die Mengendifferenz von der
  Prüfung trennen, ob diese Spieler noch verfügbar sind. Einfache Teilbedingungen
  dürfen zusammenbleiben. Nicht jeden Vergleich einzeln benennen.
- Boolesche Parameter, die wesentlich unterschiedliche Abläufe steuern,
  kritisch prüfen; keine zusätzlichen Methoden/Delegates ohne Lesbarkeitsgewinn.
- Switch Expressions bei mehreren gleichrangigen Wertzuordnungen bevorzugen,
  wenn übersichtlicher. Für umfangreiche Zweige eignen sich Switch Statements.
  Einfache Entscheidungen nicht künstlich umformen.
- Pattern Matching für Typ-, Struktur- und Wertemuster einsetzen. Für reine
  Nullprüfungen sind `== null`, `!= null`, `is null` und `is not null` zulässig,
  bei nullable Werttypen auch `HasValue`. Innerhalb eines Ablaufs möglichst
  konsistent bleiben. Vor einem Wechsel die Semantik prüfen. Anders als
  `==` und `!=` rufen die Nullmuster keine überladenen Gleichheitsoperatoren auf.
- Null-Forgiving nur bei gesicherter Voraussetzung
  verwenden und eine nicht offensichtliche Garantie erklären. Die besondere
  EF-Initialisierung ist unten beschrieben.

**Beispiele (nur C#-Form und Kontrollfluss):** Sie zeigen zulässige
Klammerformen und einen verschachtelten Fall, in dem Klammern die Lesbarkeit
verbessern. Die genannten Methoden, Zustände und Abläufe sind keine
Implementierungsvorgaben:

```csharp
// One simple statement: no braces.
foreach (Player player in Players)
    player.RefreshScore();

// Multiple statements: braces required.
foreach (Player player in Players) {
    player.RefreshScore();
    player.RefreshRank();
}

// One statement per branch: no braces for if/else.
if (IsCreateMode)
    await CreatePlayerAsync();
else
    await UpdatePlayerAsync();

// Multiple statements per branch: else follows the closing brace.
if (IsCreateMode) {
    ResetDraft();
    ShowCreateFields();
} else {
    LoadExistingData();
    ShowEditFields();
}

// try/catch/finally always use blocks, with adjacent keywords on the same line.
try {
    await SavePlayerAsync();
} catch (Exception exception) {
    _logger.LogError(exception, "Could not save player.");
} finally {
    IsBusy = false;
}

// Braces also clarify a nested if/else structure.
if (IsHistorical) {
    if (CanSave)
        await SaveCorrectionAsync();
    else
        ShowValidationError();
}
```

Die erläuternden Zeilenkommentare in diesem **Guideline-Beispiel** dienen dem
Lernen; solche Kommentare sind im selbsterklärenden Produktionscode nicht nötig.

### Attribute, Properties und Konstruktoren

Für Navigationen gilt [DATA_MODEL.md](DATA_MODEL.md#7-referenzen-und-composition).
Bei erst durch EF gesetzten erforderlichen Referenzen ist `= null!;` zulässig.
Den regulären Ladeumfang direkt an der Navigation knapp dokumentieren und mit
dem Mapping synchron halten. Keine pauschalen Ladeprüfungen in Gettern.

Attribute stehen **oberhalb** der Deklaration, ohne Leerzeile dazwischen.
Parameterlose Attribute mit identischem Attributziel bevorzugt in einer
gemeinsamen Attributliste gruppieren; parametrisierte Attribute bevorzugt
einzeln und mit ihren Parametern in derselben Zeile schreiben.
Mehrfach verwendete Attribute desselben Typs an derselben Deklaration müssen
bei identischem Attributziel zusammengefasst werden, sofern der Attributtyp
dies unterstützt und die Zusammenfassung semantisch gleichwertig ist.
Insbesondere `NotifyPropertyChangedFor` und `NotifyCanExecuteChangedFor`
jeweils einmal mit allen betroffenen Property- bzw. Command-Namen angeben.
XML-Summary gemäß Abschnitt 3 vor den Attributen.

```csharp
[ObservableProperty, JsonIgnore]
[NotifyPropertyChangedFor(nameof(IsHistorical), nameof(IsLiveScoring))]
public partial ScoringMode Mode { get; private set; }
```

Zwischen eigenständigen Properties und Methoden eine Leerzeile lassen;
zusammengehörige kompakte, nicht annotierte Hilfsproperties dürfen direkt
beieinander stehen. Triviale Getter und Methoden, deren Implementierung aus
einem übersichtlichen Ausdruck besteht, bevorzugt expression-bodied schreiben.
Komplexe Ausdrücke nicht künstlich verdichten. Berechnete Properties können
einzeilig sein.
**Expression-bodied Methoden** setzen `=>` eingerückt an den Anfang der
nächsten Zeile. Blockmethoden folgen dem Klammerstil.

```csharp
public bool IsHistorical => Mode == ScoringMode.Historical;
public bool IsLiveScoring => Mode == ScoringMode.Live;

private bool HasValidScore(PlayerScore player)
    => player.Score >= 0;

private void ResetScores()
    => Players.Clear();

private void RefreshScores() {
    foreach (PlayerScore player in Players)
        player.RefreshScore();
}
```

Parameter- und Argumentlisten von Methoden, Aufrufen, Konstruktoren
(einschließlich DI und Primary Constructors) und positionalen Records
grundsätzlich auf einer Zeile schreiben. Anzahl der Parameter, Generics oder
optionale Parameter allein begründen keinen Umbruch. Nur umbrechen, wenn ein
Umbruch die Lesbarkeit tatsächlich verbessert;
**keine starre oder versteckte maximale Zeilenlänge**, kein willkürlicher
Umbruch nach dem zweiten Parameter und keine Pflicht "ein Parameter pro Zeile".
Ein längerer, aber noch übersichtlicher Konstruktor darf vollständig auf einer
Zeile stehen. Projekt-Typen über `using` einbinden, außer bei Namenskonflikten.

**Beispiel: kompakte Deklarationen.** Ohne konkreten Lesbarkeitsgewinn nicht
allein wegen mehrerer Parameter umbrechen:

```csharp
// Not preferred: unnecessary line breaks.
public Task<Group?> GetAsync(
    Guid groupId,
    CancellationToken cancellationToken = default);

public sealed record GroupGameSessionStart(
    Guid GroupId,
    DateTime StartedAt);

// Preferred: related parameters on one line.
public Task<Group?> GetAsync(Guid groupId, CancellationToken cancellationToken = default);

public sealed record GroupGameSessionStart(Guid GroupId, DateTime StartedAt);
```

Die Methodensignaturen stehen beispielhaft für einen Interface-Vertrag.

Auto-Properties verwenden, wenn kein explizites Backing-Field nötig ist,
z. B. `public Guid PlayerId { get; private set; }` statt einer privaten
Variablen mit bloß weiterleitendem Getter. Zwischen Auto-Property,
`[ObservableProperty]`, `field` und explizitem Backing-Field entsprechend dem
tatsächlichen Benachrichtigungs- und Kapselungsbedarf entscheiden; nicht
pauschal umstellen. Für injizierte Abhängigkeiten insbesondere in Application und
ViewModels klassische Konstruktoren mit expliziten `readonly`-Feldern bevorzugen.
Primary Constructors können kleine Typen vereinfachen, etwa zur einfachen
Property-Initialisierung ohne DI. Positionale Records ersetzen nicht jedes ViewModel.

Einfache Auto-Properties und leere Konstruktoren wie `private Group() { }`
kompakt schreiben. Bei längerem Setter ein einfaches `get;` direkt nach der
öffnenden Klammer bevorzugen, sofern der Formatter dies unterstützt.
Ein komplexes Argument erfordert keine Umbrüche bei allen
übrigen Argumenten. Keine isolierten Klammerzeilen in Parameterlisten oder
Block-Lambdas allein für die Formatierung. Einfache zusammengehörige Bedingungen
in einer Zeile halten, mehrzeilige gleichrangige Teilausdrücke horizontal ausrichten.

Moderne C#-Features verwenden, wenn sie Absicht und Lesbarkeit verbessern;
keine Modernisierung unberührter Stellen allein wegen neuer Syntax.

### Eigenschaften, Erzeugung und Validierung

- Gespeicherten und einfach abgeleiteten Zustand als Property ausdrücken,
  auch kleine zusammengesetzte Werte. Methoden für eigenständige Operationen,
  aufwendige Berechnungen, Nebenwirkungen und I/O verwenden.
- Sichtbarkeit nach Verantwortung wählen. `private` begrenzt auf den Typ,
  `internal` auf die Assembly (mit möglichen Freund-Assemblies), nicht auf
  das Aggregat. `public` für projektübergreifend vorgesehenen Zugriff.
  Getter und Setter dürfen unterschiedliche Sichtbarkeiten haben.
- Bei einer einfachen zulässigen Änderung einen öffentlichen Setter einer
  bloß zuweisenden Methode vorziehen. Im Setter validieren und normalisieren,
  dafür bei Bedarf bevorzugt `field` verwenden. Im Konstruktor dieselbe
  Property zuweisen. Keine Datenbankabfrage im Setter. Objektübergreifende
  Invarianten an der zuständigen Grenze schützen.
- Für einen eindeutigen Erzeugungsfall Konstruktoren und passende Überladungen
  verwenden. Verschiedene fachliche Ausgangszustände über benannte Factories
  anbieten, auch bei Records und DTOs. Kein öffentlicher Konstruktor darf die
  Szenarioauswahl umgehen. Gemeinsame Initialisierung darf privat bleiben.
  Factories auch bei echtem technischem Nutzen wie asynchroner Erzeugung nutzen.
  Neue Instanzen mit `CreateX` oder `TryCreateX` nach Szenario benennen.
  Etablierte Semantik wie `Parse` oder `GetOrCreate` bleibt zulässig.
- Sinnvolle Defaults wie neue UUID v7 oder aktuelle UTC-Zeit zulassen.
  Externen Kontext verlangen, wo Konsistenz, Reproduzierbarkeit oder Technik
  dies erfordern. Kein Zeitprovider allein für einfache Standardwerte.
- Vor der ersten zusammengehörigen Änderung alle vorab prüfbaren
  Voraussetzungen validieren. Ein Datenbank-Rollback setzt veränderte
  Objekte nicht zurück. Strukturelle und fachliche Prüfungen gruppieren,
  unterschiedliche Ursachen mit präzisen Fehlern trennen. Beispielsweise
  bei einer Reihenfolge erst Anzahl, Duplikate und unbekannte Spieler prüfen,
  dann Positionen ändern. Standard-Guards wie `ArgumentNullException.ThrowIfNull`
  verwenden. Nur sinnvoll wiederkehrende Prüfungen bündeln.

### Werte und Verträge

- Standardtypen für einfache Werte verwenden. Eigene Werttypen brauchen
  eigenständige Bedeutung, Validierung oder zusammengehörige Regeln.
  Keine Strongly Typed IDs oder Wrapper allein für ein Muster.
- Kleine temporäre Strukturen bevorzugt als benannte Tupel ausdrücken.
  Anonyme Typen sind bei technischen Grenzen oder besserer Lesbarkeit zulässig.
  Keine Records allein zur Vermeidung von `var`. Eigenen Typ bei eigenständigem
  Vertrag, Verhalten, Invarianten oder klarerem Verständnis wählen.
- Für kleine Werte mit Kopiersemantik bevorzugt `readonly record struct`,
  normalen `struct` bei unpassender Record-Semantik verwenden. `default(T)`
  umgeht Konstruktoren. Bei zwingend gültigen Zuständen Referenztyp prüfen,
  keine künstlichen Default-Zustände oder Prüfflags. Kopierkosten bei Bedarf
  berücksichtigen, keine festen Größenlimits oder vorsorglichen `in`/`ref`.
- `sealed record` eignet sich für Datenverträge mit Wertgleichheit, eine
  Klasse für Identität, Lebenszyklus oder entsprechendes Verhalten.
  Positionale Records bevorzugen, wenn Initialisierung und Gleichheit passen.
  Unabhängige Werte können über `init` initialisiert werden, veränderliche
  über `set`. Übergreifende Invarianten mit Konstruktor oder Factory und
  passenden Gettern sichern. Struct-Kopien und reguläre `with`-Kopien teilen
  enthaltene Referenzen. Record-Gleichheit vergleicht Collections nicht
  automatisch elementweise. Nur bei Bedarf eigene Kopier- oder Gleichheitslogik.
- Eingaben nur so weit einschränken, wie benötigte Operationen erfordern.
  Rückgaben konkret typisieren, sofern die Struktur feststeht und keine
  bewusst eingeschränkte Schnittstelle benötigt wird. `IReadOnlyList<T>` bietet
  Index und Count, garantiert aber weder unveränderliche Elemente noch einen
  unveränderlichen Bestand. Array-Elemente sind ersetzbar. Übergebene Collections
  direkt übernehmen, sofern keine unabhängige Momentaufnahme oder tatsächliche
  Unveränderlichkeit nötig ist. Keine Kopien allein zum Schutz vor bewussten Casts.

### Fachliche Werte und Tabellen

- Gegenseitig ausschließende Zustände als Enum modellieren. Flags nur für
  unabhängig kombinierbare Optionen. Wiederkehrende fachliche Gruppen in
  einer statischen Klasse `<EnumName>Sets` in der Enum-Datei bündeln und vor
  Änderung schützen. Keine Sets für einmalige Kombinationen. Bei EF-Nutzung
  SQL-Übersetzung prüfen.
- Fachliche Tabellen als Daten erhalten, selbst bei erkennbarem mathematischem
  Muster. Fortlaufende Indizes passen zu Arrays, unabhängige Schlüssel zu
  Dictionaries. Herkunft, Bedeutung und unklare Indexzuordnung erläutern,
  gültigen Bereich sichern. Vorgegebene Berechnungsregeln als Berechnung umsetzen.
- Verständliche Literale sind zulässig. Konstanten bei echtem Gewinn für
  Verständnis, Pflege oder Wiederverwendung einsetzen. Dieselbe fachliche
  Grenze an einer abhängigkeitsgerechten Stelle definieren und in Validierung,
  Mapping, UI und Meldungen konsistent nutzen. Bloß gleiche Zahlenwerte trennen.

### LINQ und Datenorganisation

Standardmethoden für Filtern, Suchen, Sortieren, Transformieren und Mengen
bevorzugen. Für Aktionen und fortlaufenden Berechnungszustand ist häufig
`foreach` klarer. Beides kombinieren, etwa beim Gruppieren und Vergeben von
Plätzen. Tupel und Schlüssel-Wert-Paare bei Gewinn an Klarheit dekonstruieren
und ungenutzte Bestandteile mit `_` verwerfen.

- Daten in der benötigten Form bereitstellen. Array für materialisierte Folgen,
  List für veränderbare Folgen, HashSet für Mengen und wiederholte Mitgliedstests,
  Dictionary für eindeutige Schlüssel und ILookup für 1:n. Wiederholtes Filtern
  in Projektionen durch passende Zuordnung vereinfachen. Ein Lookup liefert bei
  fehlendem Schlüssel eine leere Folge.
- Collection Expressions für Erzeugen, Zusammenführen und einfache Umwandlungen
  verwenden. Bei mehrstufiger Verarbeitung die passende Materialisierung
  bevorzugen. Kein pauschaler Geschwindigkeitsvorteil.
- Methodensyntax als Standard. Kurze Ketten kompakt halten, mehrstufige nach
  Verarbeitungsschritten umbrechen und verschachtelte Ketten entsprechend
  einrücken. Bei verständlicheren Joins oder mehreren Quellen Query-Syntax
  bevorzugen, je Klausel eine Zeile, `join` und `on` zusammen.
- Prädikate möglichst direkt an `Any`, `Count`, `FirstOrDefault` usw. übergeben.
  Bei Extremwerten `MaxBy`/`MinBy` erwägen. Sortieren und erstes Element wählen
  bleibt zulässig. Leere Folgen und Nullability berücksichtigen.
  `Except`, `Intersect`, `Overlaps` und `SetEquals` bei klarerer Absicht nutzen.
  Mengenvergleiche sichern keine Häufigkeiten.
- Eigene Extensions nur für verständliche, wiederverwendbare Operationen ohne
  passende Standardlösung. `OfType<T>` bevorzugt für echte Typfilter verwenden.
  Keine zusätzlichen `WhereHasValue`- oder `IsNotNull(out ...)`-Helfer.
  Statusgruppen direkt verwenden, keine speziellen Query-Wrapper dafür.

```csharp
Group[] allGroups = [.. activeGroups, .. archivedGroups];
Guid[] groupIds = [.. allGroups.Select(group => group.Id)];

Guid[] activePlayerIds = players
    .Where(player => !player.IsArchived)
    .OrderBy(player => player.Name)
    .Select(player => player.Id)
    .ToArray();
```

### Queries, Persistenz und Registrierung

- Abfragen nach Zweck und Auswahl benennen. Nur bei sonst gleicher Abfrage und
  echtem Bedarf ist ein benanntes `includeNavigations: false` mit Standard
  `true` sinnvoll. Für fachlich andere Auswahl oder Projektion eigene Methoden.
  Keine vorsorglichen Optionen. Datenverträge und Tracking gemäß
  [ARCHITECTURE.md](ARCHITECTURE.md#7-application-und-persistenz).
- Zusammengehörige Transformationen auch nach `await` direkt verketten, wenn
  verständlich. Zwischenwerte für Klarheit, Wiederverwendung und getrennte
  Verantwortung benennen. Mehrstufige Beschaffung, Berechnung, Filterung und
  Ergebniszusammenstellung durch fachlich benannte Zwischenwerte trennen, wenn
  verschachtelte Ausdrücke sonst den Ablauf verdecken. Unabhängige asynchrone
  Datenabfragen vor der Ergebniszusammenstellung als eigene Schritte ausdrücken,
  nicht als mehrere `await`-Argumente im Rückgabeausdruck verschachteln.
  Einfache Ergebnisse direkt zurückgeben; keine künstlichen Zwischenvariablen
  allein für Debugging-Komfort. Komplexe Beschaffung von der Entscheidung
  trennen und bedingte Abfragen bedingt lassen.

```csharp
// Not preferred: independent I/O hidden in the return expression.
return new(await db.Players.AnyAsync(cancellationToken), await db.Groups.AnyAsync(cancellationToken));

// Preferred: independent queries followed by result construction.
bool hasPlayers = await db.Players.AnyAsync(cancellationToken);
bool hasGroups = await db.Groups.AnyAsync(cancellationToken);

return new(hasPlayers, hasGroups);
```

- In SQL-Prädikaten explizite Schlüsselvergleiche verwenden. In-Memory dürfen
  identifizierte Entities direkt Schlüssel sein. EF-Übersetzung eigener
  Operatoren und Methoden nicht voraussetzen. Abweichendes Tracking und Laden
  sichtbar ausdrücken. Keine Aufrufe, die nur den Default wiederholen.
- Fluent-Konfiguration getrennt von Fachlogik nach Tabelle und Schlüssel,
  Properties, Indizes, Beziehungen und Ladeverhalten gliedern. Einstellungen
  einer Property verketten. Eindeutige Konventionen wie Required aus Nullability
  nutzen. Schlüssel, Beziehungen, Löschverhalten, Indizes, Constraints und
  Ladepolitik explizit abbilden. Bestehende Mappings vor Vereinfachung prüfen.
  Keine zusätzlichen Mapping-Wrapper oder Attribute ohne Nutzen.
- `PropertyAccessMode` gezielt bei relevantem Feld- oder Property-Zugriff
  konfigurieren. Setter-Ausführung und Backing Field bei Bedarf tatsächlich
  verifizieren. Besondere Collation-, Lade- oder Zugriffseffekte erklären.
  Seeder nach zusammengehörigen Stammdaten mit erkennbaren Schlüsseln gliedern.
- Registrierungen nach Verantwortung am zuständigen Einstieg gruppieren.
  Nur tatsächlich aufgelöste Dienste und benötigte Erweiterungspunkte
  registrieren. Kleine Gruppen direkt belassen, bei Wachstum sinnvoll
  auslagern. Keine Registrierungshelfer nur für Symmetrie.

## 6. ViewModels, Commands und Collections

### Zustände, CanExecute und Bindings

`IsBusy` bezeichnet einen laufenden Vorgang, während dessen keine konkurrierende
Aktion beginnen soll (Benennung siehe Abschnitt 2). Guards und `finally` müssen
alle tatsächlich geschützten Schritte abdecken.

Brauchen mehrere Commands dieselbe Voraussetzung `!IsBusy`, reicht **eine**
private berechnete Property `IsNotBusy`, unmittelbar unter `IsBusy` **ohne
Leerzeile**. Nicht für jeden Command bedeutungsgleiche Aliase (`CanSave`,
`CanGoBack`) schaffen. Es entsteht keine zweite Zustandsquelle. Fachlich
zusätzliche Voraussetzungen erhalten eine eigenständige berechnete Bedingung,
z. B. `CanEdit => IsNotBusy && !IsSaveCompleted` oder
`CanSaveAndAddAnother => IsNotBusy && IsCreateMode`.

Die in `CanExecute` angegebene Ausführungsbedingung im **internen Guard desselben
Commands** direkt wiederverwenden, damit die Freigabe auch bei direktem Aufruf
gilt. Sie darf gemäß Abschnitt 5 mit weiteren Voraussetzungen kombiniert werden.
Bei `nameof(CanEdit)` genügt beispielsweise ein gemeinsamer Guard für die
Bearbeitungsfreigabe und den Parameter. Die Änderung der Collection folgt
als eigener Schritt.

```csharp
if (!CanEdit || player == null)
    return;

if (!Players.Remove(player))
    return;
```

`CanExecute` ist **nicht für jeden** `[RelayCommand]` verpflichtend. Ist eine
Aktion ausschließlich in einem bereits durch `CanEdit` gesperrten XAML-Bereich
verfügbar, können zusätzliche Command-Bedingungen dieselbe UI-Sperre nur
duplizieren. Item-spezifische Bedingungen wie `CanMoveUp`, `CanMoveDown` oder
`CanChange` dürfen am jeweiligen Steuerelement gebunden sein. Mutierende
Commands behalten ihre erforderlichen internen Guards, weil ein XAML-`IsEnabled`
keine programmgesteuerten Aufrufe absichert. Ein harmloser Schließen-Command,
der keine Fachdaten ändert, braucht nicht allein aus Symmetrie einen Busy-Guard.
`CanExecute` verwenden, wenn der Command selbst unabhängig von seiner
aktuellen View-Verwendung deaktivierbar sein muss.

```csharp
[ObservableProperty]
[NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(GoBackCommand), nameof(SaveAndAddAnotherCommand))]
[NotifyPropertyChangedFor(nameof(CanEdit))]
public partial bool IsBusy { get; private set; }
private bool IsNotBusy => !IsBusy;

public bool CanEdit => IsNotBusy && !IsSaveCompleted;

[RelayCommand(CanExecute = nameof(IsNotBusy))]
private async Task GoBackAsync() {
    if (!IsNotBusy)
        return;

    await _navigationService.GoBackAsync();
}
```

Beispiel für gemeinsame Command-Sperre und Guard; konkrete Zurück-Navigation
kann fachlich abweichen (z. B. nach abgeschlossenem Anlegen).

Für einfache Negationen in **XAML** weiterhin `IsBusy` mit dem vorhandenen
`BoolNegationConverter` binden, keine öffentliche `IsNotBusy`-Property samt
zusätzlicher PropertyChanged-Benachrichtigung schaffen. Fachlich eigenständige
Zustände wie `CanEdit` bleiben separat gebunden.

`[RelayCommand(CanExecute = nameof(IsNotBusy))]` ruft die Bedingung ab,
**beobachtet ihre Abhängigkeiten aber nicht automatisch**. Die verursachenden
Observable-Properties müssen den Command mittels
`[NotifyCanExecuteChangedFor(nameof(SaveCommand))]` benachrichtigen;
`[NotifyPropertyChangedFor(nameof(CanEdit))]` allein ist **kein Ersatz**.
Zusätzliche Abhängigkeiten ebenfalls melden: `IsCreateMode` muss bei Änderungen
`SaveAndAddAnotherCommand` benachrichtigen, `IsSaveCompleted` die berechnete
Property `CanEdit`. Bei Collection-basierten Bedingungen Benachrichtigungen
nur für **tatsächlich mögliche und relevante** Collection-Änderungen einrichten.
Manuelle `SaveCommand.NotifyCanExecuteChanged()`-Aufrufe nicht duplizieren,
wenn ein garantierter `IsBusy`-Wechsel die Prüfung bereits anstößt.

Bei abgeschlossenen Writes muss der Command die **Navigation erneut versuchen
können**, auch wenn ursprüngliche Formularbedingungen nicht mehr erfüllt sind.
Eine berechnete `CanSave`-Bedingung kann das ausdrücklich abbilden, ohne eine
zweite Speicherung zu erlauben.

### Einheitliche Modellierung von Unterdialogen

Selbst implementierte Unterdialoge und Overlays müssen über **einen expliziten
Enum-Zustand mit `None`** modelliert werden – auch wenn derzeit nur ein einziger
Unterdialog existiert. Damit ist das Unterdialogkonzept im ViewModel erkennbar,
jeder Unterdialog eindeutig benannt und eine spätere Erweiterung ohne Wechsel
des Zustandsmodells möglich. Bei mehreren Unterdialogen verhindert der Enum
zusätzlich, dass versehentlich mehrere gegenseitig ausschließende Overlays
gleichzeitig aktiv sind.

Der Enum beschreibt ausschließlich, **welcher eigene Unterdialog aktiv ist**;
unabhängige Bedingungen wie `IsBusy`, `CanEdit`, Validierungsfehler oder
abgeschlossene Speicherung bleiben getrennt. Kein universelles Zustands-Enum
für den gesamten Dialog und kein State-Machine-Framework für einfache Overlays
einführen.

**Beispiel mit mehreren Unterdialogen (`GroupCreationSubdialog`):**

```csharp
public enum GroupCreationSubdialog {
    None,
    SelectExistingPlayer,
    CreatePlayer,
    SelectGame
}

[ObservableProperty]
public partial GroupCreationSubdialog ActiveSubdialog { get; private set; }
```

**Beispiel mit nur einem Unterdialog (`EditGroupSubdialog`, illustrativ):**

```csharp
public enum EditGroupSubdialog {
    None,
    SelectGame
}

[ObservableProperty]
public partial EditGroupSubdialog ActiveSubdialog { get; private set; }
```

`GroupCreationSubdialog` ist ein bestehendes Projektbeispiel;
`EditGroupSubdialog` zeigt illustrativ die Form bei einem einzigen Unterdialog.

Beim Öffnen den passenden Enum-Wert setzen, beim Schließen auf `None`
zurücksetzen und beim System-Zurück zuerst den aktiven Unterdialog behandeln.
Für XAML-Sichtbarkeit den vorhandenen `EnumEqualsConverter` verwenden, der
den Enum-Wert **gegen den als Parameter übergebenen Enum-Member** prüft;
die fachliche Zustandsquelle bleibt `ActiveSubdialog`. Keine zusätzlichen
Boolean-Proxies für dieselben Unterdialogzustände einführen.

**Abgrenzung:** Ein reines technisches Sperrflag, das lediglich die laufende
Präsentation eines nativen oder über `AppDialogPage` angezeigten modalen Dialogs
markiert, benötigt keinen Enum, wenn die konkrete Dialogidentität für die
Zustandssteuerung unerheblich ist. Dafür genügt ein klar benanntes Boolean wie
`IsModalDialogOpen`. Nicht jeden Modalaufruf zu einem eigenen Unterdialog machen.

Lokale aufklappbare Bereiche einzelner Controls oder Collection-Items sowie
unabhängige Präsentationszustände gehören nicht in den gemeinsamen
Unterdialog-Enum. Der Enum bildet die eigenen Unterdialoge einer Ansicht ab,
nicht sämtliche Sichtbarkeitszustände ihrer Steuerelemente.

**XAML-Beispiel (Bindung an den vorhandenen `EnumEquals`-Ressourcenschlüssel):**

```xml
<Grid IsVisible="{Binding ActiveSubdialog, Converter={StaticResource EnumEquals}, ConverterParameter={x:Static local:GroupCreationSubdialog.SelectGame}}" />
```

### Ein Konzept für gleichartige Dialoge

Vergleichbare Editierdialoge verwenden einen verständlichen Ablauf:
**XAML-Command → ViewModel validiert und speichert → ViewModel fordert Navigation
über `INavigationService` an**. Der Vertrag, seine Begründung und die
Shell-Implementierung gehören zur Architektur (`ARCHITECTURE.md`). Keine
`SavedAsync`-Rückrufkette Page → ViewModel → Page nur zur Navigation.

`IsSaveCompleted` wird **nach erfolgreichem Schreiben** gesetzt. Schlägt danach
Navigation fehl, bleibt der Write abgeschlossen und ein erneuter Navigationsversuch
führt **keinen** weiteren Write aus. Busy-/CanExecute-Schutz, Fehlerbehandlung
und `finally` decken den gesamten jeweiligen Ablauf ab; keinen zweiten
konkurrierenden Sperrzustand in der Page einführen, wenn er sich vermeiden lässt.

**Methodenname und tatsächliche Aufgabe müssen zusammenpassen:** Ein
`GoBackAsync()` sollte nicht `SaveAsync()` erneut aufrufen, **nur** um dessen
Navigationsanteil wiederzuverwenden. Den gemeinsamen Navigations-/Abschlussweg
bei Bedarf klar benennen und auslagern, ohne doppelte Navigation oder künstliche
Hilfsmethoden zu erzeugen. Ein Save-Retry darf weiterhin keinen weiteren Write
verursachen.

MAUI-Lifecycle, systemseitiges Zurück sowie konkrete Dialog- und View-Mechanik
bleiben in `.xaml.cs`. Benutzeraktionen, deren Ausführung ausschließlich
ViewModel-Zustand oder Anwendungslogik betrifft, direkt aus XAML an
ViewModel-Commands binden.

Code-behind-Handler sind gerechtfertigt, wenn sie tatsächliche View- oder
Framework-Verantwortung übernehmen, beispielsweise Animationen,
Fokussteuerung oder Lifecycle-Ereignisse. Dabei dürfen sie ViewModel-Commands
auslösen. Keine Handler anlegen, die lediglich einen vorhandenen Command
oder eine ViewModel-Methode weiterleiten.

Für `OnBackButtonPressed()` die synchrone Rückgabe und den sicheren
asynchronen Folgeablauf beachten.

### Collection-Änderungen und abgeleitete Ansichten

`ObservableCollection<T>.CollectionChanged` meldet Änderungen an der **Liste**,
nicht automatisch Änderungen der **Eigenschaften ihrer Elemente**.
`INotifyPropertyChanged` eines Items signalisiert nur dessen Zustand; gefilterte
`IReadOnlyList`-Projections aktualisieren sich nicht selbst.

**Regel:** Collection-Abonnements und Count-abhängige `CanExecute`-
Prüfungen nur einrichten, wenn sich die betreffende Collection im tatsächlichen
Ablauf auf relevante Weise verändern kann. Bereits an einer verantwortlichen
Fach- oder Vertragsgrenze garantierte Invarianten nicht vorsorglich als
veränderbaren Formularzustand modellieren. Einen unerwartet ungültigen
Ladezustand gegebenenfalls **an der Ladegrenze** sichtbar behandeln.

**Beispiel (nur ein Editor mit feststehenden Gruppenmitgliedern):** Werden
vorhandene Mitglieder ausschließlich umsortiert und garantiert die Domain
mindestens ein Mitglied, braucht `SaveCommand` kein
`Players.CollectionChanged`-Abonnement für Hinzufügen/Entfernen und `CanSave`
keine Prüfung `Players.Count > 0`. Bei einem Editor, der Mitglieder tatsächlich
hinzufügt oder entfernt, ist die Lage anders; dort können beide Mechanismen
nötig sein. Fachliche Spielerzahlgrenzen, etwa bei der Spielzuordnung,
bleiben unabhängig davon bestehen.

Vollständig aus vorhandenem Zustand berechenbare Properties bevorzugt als
**Getter ohne eigenen veränderlichen Backing-State** modellieren. Separaten
Zustand nur bei eigenständiger Semantik oder konkretem technischem Bedarf
vorhalten; seine Konsistenz dann ausdrücklich sicherstellen. Dies gilt auch
für Collection-basierte UI-Zustände (`HasNoPlayers`, `HasAvailablePlayers`).
Bei tatsächlich möglichen Änderungen an der Collection die betroffenen
berechneten Properties gezielt per
`OnPropertyChanged(nameof(...))` benachrichtigen. `CollectionChanged`
nicht für unbeeinflusste Werte auswerten: Ein `Move` ändert z. B. keine
Anzahl; ein `Reset` dagegen kann sie ändern. Relevante `CanExecute`-
Abhängigkeiten ebenfalls benachrichtigen. Werden bei einer Benutzeraktion
mehrere Collections nacheinander geändert, fachliche Folgeprüfungen erst
**nach Abschluss der zusammengehörigen Mutation** ausführen, nicht blind
bei jedem Zwischenereignis.

Wenn Änderungen ausschließlich durch bekannte Commands erfolgen, die
abgeleiteten Ansichten **direkt nach einer tatsächlich erfolgreichen Mutation**
benachrichtigen. Ein Item-`PropertyChanged`-Abonnement ist sinnvoll, wenn Items
auch außerhalb dieser kontrollierten Aufrufe ihren relevanten Zustand ändern.
Dann An-/Abmeldung, Reset und Lebensdauer bewusst regeln; nicht jedes
irrelevante PropertyChanged zum Neuaufbau sämtlicher Ansichten nutzen.
Nach initialem Laden die Ansichten einmal aktualisieren. Wiederkehrende
Filteranforderungen dürfen Anlass für eine reaktive Lösung sein; keine eigene
Attribut-Infrastruktur oder zusätzliche Bibliothek nur für einen Einzelfall.

Eine persistierte Gruppenzuordnung und ein **bearbeitbarer Entwurf** sind
unterschiedliche Zustände. Namen dafür dürfen sich unterscheiden, müssen aber
den Unterschied ausdrücken; nicht `Selected`, `Assigned`, `Visible` und `Enabled`
unbemerkt als Synonyme mischen. Fachvokabular und Persistenz liegen in
`ARCHITECTURE.md` bzw. `DATA_MODEL.md`.

## 7. XAML und compiled Bindings

### Attributreihenfolge und Zeilenumbrüche

**Regel:** XAML-Elemente mit übersichtlichen Attributen bevorzugt vollständig
auf **einer Zeile** lassen. Es gibt **keine feste oder versteckte Obergrenze
für die Zeilenlänge** – auch nicht 120, 160 oder 200 Zeichen. Erst umbrechen,
wenn das Element durch Zahl oder Zusammenspiel seiner Attribute tatsächlich
schlechter lesbar wird; Editorbreite und automatische Anzeigeumbrüche sind
keine Begründung für feste Quelltextumbrüche.

Bei Bedarf in **wenige semantische Gruppen** gliedern: Grundkonfiguration
und Zustand (`x:Name`, `Grid.Row`, `IsEnabled`, `Style`), Inhalt (`Text`,
`Title`, `Source`), Interaktion (`Command` und `CommandParameter` oder
`Clicked`) sowie zusammengehörige Hilfetexte (`ToolTipProperties.Text`
und `SemanticProperties.Description`). Zusammengehörige Attribute müssen
semantisch gruppiert bleiben, auch bei einzeiligen Elementen. Bei Umbrüchen
zusammengehörige Attribute bevorzugt auf derselben Zeile halten; insbesondere
`Command` und `CommandParameter` nicht ohne Lesbarkeitsgrund trennen.
Es gibt keine starre Gruppenreihenfolge oder Pflicht zum Umbruch.
Kein Formatierer nur zur Erzwingung kosmetischer Zeilenlängen.

**Beispiele (nur Attributgliederung, keine vorgegebenen Controls/Commands):**

```xml
<header:AppPageHeader x:Name="PageHeader" Title="{x:Static res:AppResources.EditGroup}" Variant="Subpage" BackCommand="{Binding GoBackCommand}" />

<ImageButton Style="{StaticResource HeaderIconButton}" WidthRequest="48" HeightRequest="48" Source="icon_info.png"
    Clicked="OnInfoClicked"
    ToolTipProperties.Text="{x:Static res:AppResources.EditGroupHint}" SemanticProperties.Description="{x:Static res:AppResources.EditGroupHint}" />

<TapGestureRecognizer Command="{Binding Source={x:Reference Page}, Path=ViewModel.AddGameCommand, x:DataType=local:EditGroupPage}" CommandParameter="{Binding .}" />
```

### XAML-Abschnitte als Navigationshilfe gliedern

**Regel:** Größere verschachtelte XAML-Ansichten durch **aussagekräftige
Abschnittskommentare** gliedern. Anders als C#-Methoden lässt sich diese
Struktur nicht einfach in kleine benannte Funktionen zerlegen. Kommentare
dürfen ausreichend ausführlich sein, um Zweck und Inhalt des Bereichs
auf einen Blick zu erklären. Über- und Unterbereiche sollen in Anordnung
und Einrückung als Hierarchie erkennbar sein. Nicht jedes Grid oder Control
kommentieren und keine technisch nicht vorhandene Hierarchie suggerieren.

**Beispiel (schematische Gliederung, kein vollständiges Seitenlayout; Unterdialogzustand gemäß Abschnitt 6):**

```xml
<Grid>
    <!-- Page header: navigation, information and save action -->
    <header:AppPageHeader Title="{x:Static res:AppResources.EditGroup}" BackCommand="{Binding GoBackCommand}" />

    <!-- Editable group content: metadata, player order and game assignments -->
    <VerticalStackLayout>
        <!-- Group settings: edit name and archive state -->
        <Entry Text="{Binding GroupName}" />

        <!-- Players: display fixed members and adjust their default order -->
        <VerticalStackLayout BindableLayout.ItemsSource="{Binding Players}" />

        <!-- Games: review assignments and choose additional games -->
        <Button Command="{Binding ChooseGameCommand}" />
    </VerticalStackLayout>

    <!-- Game selection overlay: choose an additional game -->
    <Grid IsVisible="{Binding ActiveSubdialog, Converter={StaticResource EnumEquals}, ConverterParameter={x:Static local:EditGroupSubdialog.SelectGame}}" />

    <!-- Busy overlay: block interaction during an operation -->
    <Grid IsVisible="{Binding IsBusy}" />
</Grid>
```

**Strukturkommentare** dienen als Navigationshilfe und müssen kein besonderes
Warum erklären. Kommentare zu ungewöhnlichen Framework-Grenzen, Guards oder
anderen nicht offensichtlichen Entscheidungen erläutern weiterhin die
Begründung. Gezeigte Abschnittsnamen sind Beispiele, keine verpflichtenden
Bezeichner oder Layoutvorgaben.

Den **tatsächlichen BindingContext** beachten:

- **Außerhalb** eines `DataTemplate` ist auf dieser Page das ViewModel der
  BindingContext. Dort reicht `Command="{Binding OpenGameSelectionCommand}"`.
- **Innerhalb** eines `DataTemplate` ist der BindingContext das **einzelne Item**
  (`GroupGameSelection`), nicht das übergeordnete ViewModel. Item-Properties
  nutzen `{Binding Name}`; für einen ViewModel-Command explizit über die
  typisierte Page-Property auf das ViewModel zugreifen.
- Das bereits gebundene Item als Parameter bevorzugt mittels
  `CommandParameter="{Binding .}"` übergeben. Keine ID weiterreichen, um
  dasselbe Objekt unnötig erneut zu suchen. Nullbarkeit an der `ICommand`-Grenze,
  Collection-Mitgliedschaft, Zugriffsrechte und Nebenläufigkeit prüfen.
  IDs bleiben an Navigations- und Persistenzgrenzen sinnvoll.

**Beispiel (nur BindingContext-Wechsel):** Die hier illustrative Page
besitzt `x:Name="Page"` und eine öffentliche, typisierte `ViewModel`-
Property. Namen sind weder vorgegeben noch als bereits implementiert anzusehen:

```xml
<!-- Outside an item template: EditGroupViewModel is the BindingContext. -->
<Button Command="{Binding OpenGameSelectionCommand}" />

<!-- Inside the list: the GameSelection item is the BindingContext. -->
<CollectionView ItemsSource="{Binding GamesAvailableToAdd}">
    <CollectionView.ItemTemplate>
        <DataTemplate x:DataType="models:GroupGameSelection">
            <Border>
                <Border.GestureRecognizers>
                    <TapGestureRecognizer Command="{Binding Source={x:Reference Page}, Path=ViewModel.AddGameCommand, x:DataType=local:EditGroupPage}" CommandParameter="{Binding .}" />
                </Border.GestureRecognizers>
                <Label Text="{Binding Name}" />
            </Border>
        </DataTemplate>
    </CollectionView.ItemTemplate>
</CollectionView>
```

Eine korrekt an `Command` gebundene MAUI-Schaltfläche übernimmt dessen
`CanExecute`-Zustand und wird bei `false` deaktiviert. Die gemeinsamen
Button-Styles stellen den Disabled-Zustand dar; eine zusätzliche `IsEnabled`-
Bindung nur zur Wiederholung derselben Command-Bedingung ist unnötig.
Für übergeordnete Busy-Sperren gilt die XAML-Regel aus Abschnitt 6.

Neue/geänderte Bindings als **compiled bindings** mit passendem `x:DataType`
für Page, Template und jeden BindingContext-Wechsel schreiben. `x:Reference`
über typisierte Page-/ViewModel-Properties auflösen. String-Bindings nur, wo
technisch nötig; keine EF-Entities/EF-Navigation-Properties direkt an XAML.
Projektweit aktiv sind `MauiStrictXamlCompilation`,
`MauiEnableXamlCBindingWithSourceCompilation` und `XC0022`–`XC0025` als
Buildfehler. Diese Prüfungen nicht durch `x:Object`, `x:Null`, `NoWarn` oder
deaktivierte Compileroptionen umgehen.

Gemeinsame semantische Styles aus `UI_DESIGN_GUIDE.md` verwenden; keine Layout- oder
Designwerte in diesen Guidelines festlegen.

## 8. Async, Fehler und Tests

ViewModel-Konstruktoren beschränken sich auf DI und einfachen synchronen Zustand;
keine Datenbankzugriffe, Navigation oder asynchrones Laden daraus. Laden über
Lifecycle-/Load-Methoden gegen unbeabsichtigte Mehrfachausführung schützen.
Asynchrone Commands, Use Cases, Persistenz und I/O vollständig `await`en;
`async void` ausschließlich für echte UI-/Framework-Eventhandler. Keine
Fire-and-forget-Tasks aus ViewModels oder Application-Use-Cases ohne ausdrücklich
definierte Lebensdauer und Fehlerbehandlung. Sequenzielle Abläufe nicht künstlich
parallelisieren; einen EF-`DbContext` niemals parallel verwenden. Vorhandene
`CancellationToken` bis zu EF-/I/O-Aufrufen durchreichen, nicht grundlos durch
`CancellationToken.None` ersetzen.

Beim Schutz vor mehrfachen Ladeaufrufen zwischen einmaliger Initialisierung,
bewusstem Aktualisieren und filterabhängigem Laden unterscheiden.

Ein Lade-Guard darf eine relevante neuere Ladeanforderung nicht stillschweigend
verwerfen. Bei veränderlichen Eingaben muss nach erfolgreichem Abschluss der
Ladeoperationen der zuletzt angeforderte Zustand angezeigt werden. Je nach
tatsächlichem Ablauf genügt eine vorgemerkte Wiederholung oder eine gezielte
Ablösung der vorherigen Anfrage. Keine allgemeine Lade-Infrastruktur ohne konkreten Bedarf.

Exceptions nur an einer Stelle abfangen, die sie **sinnvoll behandeln, loggen
oder in eine verständliche UI-Meldung übersetzen** kann. Keine leeren `catch`-
Blöcke oder stillen Abbrüche bei unerwarteten Fehlern. Erwartete Zustände dürfen
Early Returns verwenden; ungültige Aufrufargumente schützen ihre
Vertragsgrenzen. Eine UI-Load-Methode kann Fehler im bestehenden `catch` loggen
und als `ErrorMessage` darstellen, statt dieselbe Prüfung mehrfach zu ergänzen.

Core und Application sind von MAUI `MainThread`, `Dispatcher` und anderen
UI-Thread-APIs unabhängig. UI-Marshalling nur im App-/Presentation-Layer und
nur bei echtem Bedarf, nicht zum Verbergen von Nebenläufigkeitsfehlern.

Die [Test Guidelines](TEST_GUIDELINES.md) nennen die bei Dialogänderungen
zu prüfenden Abläufe einschließlich Fehlern und Retry.

## 9. Performance und Änderungsdisziplin

Keine Optimierung auf Verdacht. Bestehende strukturelle Regeln einhalten:
Entity-basierte Datenverträge gemäß `ARCHITECTURE.md`, kurze DbContext-Lebensdauer, compiled XAML bindings,
keine unnötigen Materialisierungen. Größere Optimierungen nur bei gemessenem
Problem oder ausdrücklichem Auftrag.

Refactorings innerhalb des beauftragten Scopes auf tatsächlich vergleichbare
Stellen übertragen. Neue Dateien an diesen Regeln und regelkonformen Stellen
mit gleicher Verantwortung ausrichten (Abschnitt 1).

Nach dem Verschieben, Zusammenführen oder Kapseln von Verantwortlichkeiten den
gesamten betroffenen Aufrufpfad prüfen. Überflüssige Parameter, doppelte Prüfungen,
redundante Umwandlungen, Zwischenzustände und entfallene Abhängigkeiten entfernen.
Methoden und Typen auf die verbleibende Aufgabe zuschneiden, Pflichtwerte von
optionalen Werten unterscheiden und ungültige Kombinationen möglichst ausschließen.
Informationen aus der maßgeblichen Quelle verwenden und Bestandteile eines
übergebenen Objekts nicht zusätzlich einzeln weiterreichen.

Ähnliche Prüfungen nach ihrem Zweck beurteilen. Unabhängige Schutzprüfungen an
Vertrauensgrenzen, für fachliche Invarianten, bei Nebenläufigkeit und beim erneuten
Laden des Schreibzustands erhalten. Keine gemeinsame Abstraktion erzwingen.
