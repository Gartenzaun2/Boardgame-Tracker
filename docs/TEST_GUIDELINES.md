# Boardgame Tracker – Test Guidelines

Für Testcode gelten die [allgemeinen Code- und Kommentarregeln](CODE_GUIDELINES.md)
einschließlich des Leseschlüssels. Hier stehen die testspezifischen Ergänzungen.
[ARCHITECTURE.md](ARCHITECTURE.md#11-tests-und-architekturschutz) regelt
Abhängigkeiten und Architekturverträge, [SETUP.md](../SETUP.md) Umgebung und
Runner, [AGENTS.md](../AGENTS.md) die auftragsbezogene Verifikation und Freigaben.

## 1. Ziel und Testumfang

Tests prüfen das eigene Verhalten und die eigenen Verträge. Konkrete Szenarien, minimale Daten
und verständliche Namen machen die Aussage eines Tests ohne zusätzliche Abstraktionen
erkennbar.

- Fachliche Regeln, Zustandsübergänge, relevante Grenzfälle, erlaubte und unerlaubte
  Operationen sowie Regressionen prüfen. Einen Test nach seiner überprüften fachlichen Aussage
  beurteilen, nicht nach der Anzahl aufgerufener Methoden oder Assertions.
- Keine Tests allein dafür schreiben, dass eine verwendete Standardbibliothek, EF Core, SQLite
  oder das Testframework wie dokumentiert funktioniert. Eigene Konfiguration, Zuordnungen,
  Abfragen, Transaktionen oder tatsächlich relevante Zusammenspiele dagegen testen.
- Möglichst auf der Ebene testen, auf der das eigene Verhalten implementiert ist. Kein
  wiederholtes vollständiges Testen derselben fachlichen Regel in jeder darüberliegenden
  Schicht. Integrationstests prüfen die dort zusätzlich relevanten Verträge und das
  Zusammenspiel.
- Sinnvolle repräsentative Fälle wählen; bei diskreten fachlich vorgeschriebenen Werten kann
  die Prüfung jedes Wertes sinnvoll sein. Keine künstliche Mindestanzahl an Tests, Assertions
  oder Coverage-Prozent. Coverage als Hinweis auf relevante ungetestete Pfade, nicht als
  Selbstzweck.
- Fehler mit einem gezielten Regressionstest absichern, wenn sinnvoll und möglich; keine
  zusätzlichen vollständigen Testläufe allein zum Demonstrieren eines Fehlers verlangen. Die
  auftragsbezogene Verifikation und ihre Grenzen bleiben in AGENTS.md und SETUP.md geregelt.

Bei Refactorings relevanter Dialogabläufe mindestens erfolgreiches Speichern,
Fehler vor dem Schreiben, Navigationsfehler und Retry ohne erneutes Schreiben,
Busy- und Doppelaufrufschutz sowie korrekte Collection- und Command-
Benachrichtigungen prüfen.

## 2. Aufbau, Organisation und Benennung

### Tests im Repository

- Testprojekte und fachliche Ordnerstruktur sollen den produktiven Verantwortlichkeiten
  folgen. Für Spiele die Modulstruktur unter `Games/<GameName>/` spiegeln, für allgemeine
  Partien `GameSessions/` nutzen. Keine parallele künstliche
  Unit-/Integration-Ordnerhierarchie, wenn sie die fachliche Orientierung verschlechtert.
- Testklassen nach dem geprüften Typ, Feature oder klar abgegrenzten Szenario benennen,
  üblicherweise mit Suffix Tests. Bei unterschiedlichen umfangreichen Grundszenarien getrennte
  Klassen verwenden, bei bloßem Dateiumfang sind Partial Classes wie im Produktivcode möglich.
- Kleine nur in einer Klasse benötigte Testhilfen dort belassen, gemeinsam benötigte
  technische Infrastruktur separat organisieren. Kein Zwang zu einer eigenen Datei oder
  Hilfsklasse pro Testmethode.
- Tests dürfen benötigte projektinterne Verträge prüfen, ohne Produktivschnittstellen nur für
  hypothetische Tests zu vergrößern.

### Testname und Dokumentation

- Jeder ausführbare `Fact` bzw. jede `Theory` bekommt einen kurzen, aussagekräftigen
  englischen `DisplayName`. Er benennt das geprüfte Verhalten oder Szenario; bei
  datengetriebenen Tests ergänzt der Runner die jeweiligen Falldaten. Keine langen
  Erläuterungen im Namen.
- Methodennamen in PascalCase, ohne Unterstriche. Kurze konkrete Namen bevorzugen, z. B.
  `RejectEmptyGroupName`. Bei Task-basierten asynchronen Testmethoden Async-Suffix gemäß
  allgemeiner Benennung verwenden.
- Mehrere Tests zum selben Szenario dürfen bei sinnvollen DisplayNames fortlaufend nummerierte
  kurze Methodennamen haben, z. B. `RejectEmptyGroupName1`, `RejectEmptyGroupName2`. Das ist
  besser als künstlich lange Namen. Bei asynchronen Varianten steht die Nummer vor Async.
  Keine Pflicht zur Umnummerierung nach Entfernen eines Tests, kein Nummerieren als Ersatz für
  eine passende `Theory`. Wenn ein eigenständiger kurzer Name die Absicht gut vermittelt,
  diesen verwenden.
- XML-Summary nur, wenn der `DisplayName` die relevante Absicht oder den Kontext des Tests
  nicht ausreichend vermittelt. Bei komplexen Tests erläutern, was überprüft wird, welche
  Ausgangssituation oder Besonderheit wesentlich ist und gegebenenfalls warum. Den
  `DisplayName` nicht wiederholen. Bei zusätzlichen Details gelten die allgemeinen XML-Regeln
  (Remarks, Absätze, Überschriften mittels unterstützter Tags, Listen usw.).
- Kommentare und Testnamen auf Englisch, wie im Produktivcode. Der Test selbst soll ohne
  erklärende Kommentare zu trivialen Anweisungen verständlich sein.

Beispiel für einen konkreten Fall mit dem gemeinsamen Namensvertrag.

```csharp
[Fact(DisplayName = "Removes surrounding spaces from a name")]
public void TrimName() {
    Assert.Equal("Anna", EntityName.Normalize(" Anna "));
}
```

## 3. Fact, Theory und Testdaten

- `Fact` für ein konkretes Szenario, `Theory` für dasselbe Verhalten bei mehreren Eingaben
  bzw. erwarteten Werten. Unterschiedliche fachliche Verhaltensweisen mit unterschiedlichen
  Ablaufpfaden nicht künstlich durch verzweigte Theorys zusammenfassen.
- `InlineData` bei kurzen, direkt verständlichen und vom Attribut unterstützten Daten.
  `MemberData` bei komplexeren Fällen nahe am jeweiligen Test; `ClassData` für tatsächlich
  sinnvoll eigenständige oder wiederverwendete Datensammlungen. Typisierte `TheoryData<T...>`
  bevorzugen, wenn möglich und verständlich.
- Fälle und Erwartungen aus der Testdefinition erkennen können. Kein undurchsichtiger
  Generator, der die fachlich geprüften Werte verbirgt. Relevante Varianten und Randwerte
  bewusst wählen.

```csharp
[Theory(DisplayName = "Rejects empty or blank names")]
[InlineData("")]
[InlineData(" ")]
[InlineData("   ")]
public void RejectBlankName(string name) {
    Assert.Throws<ArgumentException>(() => EntityName.Normalize(name));
}
```

## 4. Minimale und erkennbare Ausgangssituation

- Pro Test nur die tatsächlich benötigten fachlichen Daten erstellen. Direkte, explizite
  Vorbereitung bevorzugen, auch wenn dadurch wenige einfache Zeilen wiederholt werden. Die
  Ausgangsdaten sollen ohne Sprung durch Hilfsmethoden nachvollziehbar sein.
- Klassenkonstruktor für ein vollständiges gemeinsames Grundszenario, wenn **alle** Tests der
  Klasse dieselbe Ausgangssituation benötigen. Das Grundszenario sollte danach ohne Ergänzung
  im einzelnen Test vollständig sein. Die tatsächliche getestete Aktion darf offensichtlich
  Daten hinzufügen oder verändern. Wenn verschiedene Szenarien benötigt werden, explizit
  vorbereiten oder getrennte Szenarioklassen wählen.
- Hilfsmethoden bei nennenswerter technischer Komplexität oder einem tatsächlichen
  Verständlichkeits- und Wiederverwendungsvorteil. Keine Helper oder Builder allein zum
  Verkürzen einer ohnehin klaren Vorbereitung. Keine übergroßen gemeinsamen Standarddatensätze
  für Tests, die nur einen kleinen Teil brauchen. Namen und Parameter von notwendigen Helpers
  machen die erzeugte Situation erkennbar.
- Pro Test isolierter veränderlicher Zustand. Keine Reihenfolgeabhängigkeit, keine implizite
  Übernahme von Änderungen anderer Tests; unabhängige parallele Ausführung muss möglich
  bleiben, soweit die verwendete Ressource dies zulässt.
- Fixtures für tatsächlich gemeinsam nutzbare, aufwendige technische Infrastruktur, nicht als
  Standardort für große fachliche Beispieldaten oder gemeinsam veränderte Testobjekte.
  Lebensdauer, Aufräumen und Veränderbarkeit berücksichtigen. Keine neue
  Fixture-/Builder-Hierarchie allein für Gleichförmigkeit.

## 5. Ablauf und Assertions

- Arrange, Act und Assert als logisch getrennte Verarbeitungsschritte erkennbar machen,
  beispielsweise durch Leerzeilen. Keine obligatorischen AAA-Kommentare, keine künstlichen
  Zwischenvariablen oder Trennungen bei einem trivialen Test.
- Ein Test darf mehrere Assertions enthalten, deren Aussagen gemeinsam zur überprüften
  Funktion oder Zustandsänderung gehören. Ein nachfolgender Test braucht bereits belegte
  Aussagen nicht zu wiederholen. Die für das eigene Szenario wesentlichen Voraussetzungen,
  Ergebnisse und Invarianten dagegen immer prüfen.
- Geeignete spezifische Assertions des Testframeworks gegenüber allgemeinen booleschen
  Ausdrücken bevorzugen, wenn Aussage und Fehlermeldung dadurch klarer werden, etwa `Equal`,
  `Same`, `Single`, `Empty`, `Contains`, `All` oder `Throws`. Bei gleicher Entity-Identität
  genügt `Equal`, für dieselbe Instanz ist `Same` nötig. Anzahl, Inhalt und Reihenfolge nur
  gemäß Vertrag prüfen.
- Bei Fehlerfällen möglichst nur eine ungültige Ursache erzeugen, die übrigen Voraussetzungen
  gültig gestalten. Den tatsächlich erwarteten Ausnahmetyp prüfen (Throws bzw. `ThrowsAsync`);
  abgeleitete Typen bewusst zulassen, wenn das dem Vertrag entspricht. `ParamName` oder
  weitere Eigenschaften prüfen, wenn sie den erwarteten Fehler sinnvoll unterscheiden. Exakten
  Meldungstext nur, wenn er tatsächlich Teil des relevanten Vertrags ist.
- Bei abgelehnter Änderung auch den unveränderten bzw. gültig gebliebenen Zustand prüfen, wenn
  dies Teil der zugesicherten Funktion ist. Keine Exception abfangen, nur damit der Test
  erfolgreich weiterläuft.

## 6. Erwartete Ergebnisse unabhängig vom Produktivcode

Ein Test soll konkrete fachliche Zustände und erwartete Ergebnisse beweisen. Produktive
Algorithmen nicht nochmals als Quelle für das eigene Soll-Ergebnis aufrufen.

- Werte, Zwischenzustände und Endergebnisse explizit angeben. Produktive Methoden dürfen für
  notwendiges Arrange verwendet werden, aber nicht als Orakel für dieselbe zu prüfende
  Berechnung.
- Eine offensichtlich unabhängige einfache Rechnung im Test ist zulässig, wenn sie die
  Erwartung klarer macht; nicht denselben komplexen Algorithmus in Testcode kopieren oder das
  erwartete Ergebnis aus der produktiven Lookup-Tabelle auslesen.
- Spielwertungen, Tabellen und Platzierungen an den gültigen Spielregeln bzw. beschlossenen
  Abweichungen prüfen. Explizite Testwerte für relevante Tabelleneinträge und Grenzfälle; alle
  Werte prüfen, wenn jeder Eintrag eine eigenständige Spielvorgabe ausdrückt und dies sinnvoll
  ist. Unabhängige fachliche Quellen/Begründungen bei nicht offensichtlichen Erwartungen
  dokumentieren. Regeln nicht erneut als kanonischen Fließtext in Testdateien pflegen.

Beispiel für eine Platzierungsregel mit geteilten Rängen und ausgelassenen
Folgerängen. Für die Punktzahlen `12, 9, 9, 4` die Ränge `1, 2, 2, 4` den
jeweiligen Spielern vorab zuordnen. Das prüft zugleich den Gleichstand und
den Rang danach, unabhängig von der Sortierung des Ergebnis-Dictionarys.

## 7. Test-Doubles

Ein Test-Double ersetzt eine Abhängigkeit. Seine Rolle soll am Typnamen erkennbar sein.

| Rolle | Bedeutung |
|---|---|
| Stub | Liefert vorgegebene Antworten oder Fehler |
| Fake | Vereinfachte, funktionsfähige Implementierung eines Vertrags, z. B. In-Memory-Store |
| Spy | Zeichnet beobachtbare Aufrufe oder Argumente zur späteren Überprüfung auf |
| Mock | Prüft ausdrücklich erwartete Interaktionen |
| Dummy | Erfüllt eine Signatur, ohne für dieses Szenario funktional verwendet zu werden |

- Typ nach seiner überwiegenden Rolle benennen, z. B. `GameEnabledStoreFake` oder
  `NavigationSpy`; nicht generisch `TestGameEnabledStore`. Ein Double darf mehrere technische
  Aufgaben erfüllen, ohne alle Rollen im Namen aufzählen zu müssen.
- Einfache konkrete Doubles selbst implementieren, wenn sie übersichtlicher sind. Bibliothek
  für komplexere Mocking-Aufgaben nur bei tatsächlichem Nutzen, keine neue Abhängigkeit oder
  eigene allgemeine Mocking-Infrastruktur allein zur Durchsetzung eines Musters.
- Nicht erwartete Aufrufe nicht unbemerkt als erfolgreiche Operation ausführen. Sinnvoll
  fehlschlagen, wenn eine lediglich für einen Teilvertrag eingerichtete Methode unerwartet
  verwendet wird.
- Verhalten und Ergebnisse bevorzugt direkt prüfen. Interaktionen gezielt prüfen, wenn sie
  selbst Teil des Vertrags sind (z. B. Navigationsziel, kein zweiter Schreibvorgang oder keine
  Navigation bei Fehler). Interne Aufrufreihenfolge und Aufrufanzahl nicht ohne
  fachliche/technische Bedeutung festschreiben.
- Die Abstraktionsgrenzen aus `ARCHITECTURE.md` gelten auch beim Einsatz von Doubles.

## 8. Dependency Injection in Tests

- Bei isolierten Tests den zu prüfenden Typ und seine tatsächlich benötigten Abhängigkeiten
  möglichst direkt instanziieren. Nicht den gesamten Container aufbauen, nur um einen Use
  Case, eine Query oder ein ViewModel zu testen.
- Container verwenden, wenn die zu testende Verantwortung oder der sinnvolle
  Integrationsaufbau ihn benötigt, insbesondere bei tatsächlicher Registrierungs-,
  Lebensdauer- oder Modul-Integrationsprüfung.
- Für solche Tests die produktiven, ohne Plattformlaufzeit nutzbaren Registrierungseinstiege
  wiederverwenden und nur tatsächlich benötigte bzw. nicht verfügbare Abhängigkeiten geeignet
  ersetzen. Keine parallele handgepflegte Kopie des gesamten produktiven DI-Graphen.
- Eigene Modulregistrierungen und Erweiterungspunkte entsprechend ihrer echten Verantwortung
  verifizieren. Notwendige weitere Registrierung passend zum Architektur- und DI-Konzept in
  `ARCHITECTURE.md` ergänzen. Keine zweite App-Composition-Root für Tests aufbauen.
- `ServiceProvider` und gegebenenfalls Scopes den Testressourcen entsprechend freigeben. Keine
  gemeinsame veränderliche Singleton-Testumgebung, durch die Tests voneinander abhängig
  werden.

## 9. Asynchronität, Zeit, Zufall und Isolation

- Asynchrone Tests als Task ausführen und alle relevanten Operationen und asynchronen
  Assertions awaiten. Kein async void, keine blockierenden Wait-/Result-Aufrufe.
- Abbruchtoken an die tatsächlich abbrechbaren Operationen weiterreichen, soweit vorgesehen;
  unter xUnit v3 dafür bei Bedarf `TestContext.Current.CancellationToken` verwenden.
  Abbruchverhalten gesondert testen, wenn es zum Vertrag gehört.
- Keine festen Wartezeiten als Ersatz für Synchronisation. Auf tatsächliche Fertigstellung,
  beobachtbare Signale oder kontrollierbare Test-Tasks warten. Timeouts als Begrenzung gegen
  Hängen, nicht als Ersatz für das Ereignis.
- Feste Zeitpunkte, Dauern und IDs verwenden, wenn sie das erwartete Ergebnis deterministisch
  machen. Automatisch erzeugte IDs/Zeiten nur anhand relevanter Eigenschaften prüfen, nicht an
  zufälligen konkreten Werten. Für einfache UTC-Erzeugung kann ein plausibles Zeitintervall um
  die Ausführung genügen.
- Bereits vorhandene optionale Zeit-/ID-Parameter bewusst nutzen; keine globale
  Clock-/Guid-Abstraktion für triviale Fälle nur zur Testbarkeit. `TimeProvider` bei
  tatsächlich benötigter kontrollierter Zeit oder zeitabhängigen Abläufen.
- Zufall bei tatsächlichem Bedarf reproduzierbar machen oder Invarianten prüfen, nicht
  unbemerkt nicht reproduzierbare Testdaten erzeugen. Keine exakte implementationsabhängige
  Zufallsfolge festschreiben, wenn sie nicht Teil des Vertrags ist.

## 10. Datenbank- und Persistenztests

- Relationale Application-Tests mit dem tatsächlichen EF-/SQLite-Provider. EF InMemory ersetzt
  keine Überprüfung von SQL-Übersetzung, Collation, relationalen Constraints oder
  Transaktionen.
- Für normale isolierte relationale Tests bevorzugt eine eigene SQLite-In-Memory-Datenbank mit
  geeigneter offener Connection-Lebensdauer pro Test. Vorhandene sinnvolle Testinfrastruktur
  wiederverwenden. Datei-Datenbanken dort, wo Dateilebensdauer, Versionswechsel, Migrationen
  oder echte Öffnungs-/Wiederöffnungssemantik relevant sind.
- Tatsächlich persistierte Daten bei Bedarf über einen neuen DbContext erneut laden; nicht
  bloß den bereits veränderten In-Memory-Zustand oder den Change Tracker als Beweis der
  Speicherung ansehen.
- Eigene Mappings, Beziehungen, Ladeverträge, Identitätsauflösung, relevante Constraints,
  Abfragen und atomare Schreiboperationen gezielt testen, soweit sie eigenen Vertrag bilden.
  Bei einem Ladevertrag beispielsweise Standardumfang und gezielte Reduktion vergleichen. Bei
  Seedern die wiederholte Ausführung und den Erhalt benutzereigener Daten prüfen, soweit
  betroffen.
- Rollback um einen Test kann sinnvoll sein, sofern das reale produktive Transaktions- und
  DbContext-Verhalten dabei erhalten bleibt. Keine produktive Transaktionsverwaltung ersetzen,
  unterdrücken oder verschachtelte Transaktionen künstlich erzwingen, nur damit ein
  gemeinsamer Testdatenbestand billig zurückgesetzt werden kann. Eine andere Teststrategie (z.
  B. vorbereitete Datenbankkopie) nur bei konkretem technischem Nutzen prüfen.
- Tests dürfen keine produktiven Nutzerdatenbanken verändern oder voraussetzen.
  Datenbankressourcen, Connections und temporäre Dateien zuverlässig aufräumen.
