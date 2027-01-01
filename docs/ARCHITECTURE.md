# Boardgame Tracker – Architektur

## 1. Zielbild

Boardgame Tracker ist ein **modularer Monolith mit pragmatischen Vertical Slices**.

Als Lernprojekt hält es Fachgrenzen, Abhängigkeiten und Ordnerstruktur sichtbar.
Verständlichkeit vor cleveren Abstraktionen; keine zusätzlichen Schichten oder
vorsorgliche Generalisierung allein für Lernzwecke.

> Allgemeiner Fach-/Presentation-Code kennt keine konkreten Spiele. Spielmodule
> binden sich über kleine allgemeine Erweiterungspunkte ein (Abschnitte 3 und 8).

## 2. Schichten

```text
App -> Application
App -> Core
Application -> Core
Application -> EF Core
App -> EF Core SQLite
```

- **Core:** Domain-Entities, Value Objects und fachliche Regeln; kein MAUI, EF Core
  oder SQLite.
- **Application:** Use Cases, Queries, Read Models, gemeinsamer DbContext,
  EF-Konfiguration und Initialisierung. EF Core ist erlaubt, SQLite-spezifische APIs
  nicht.
- **App:** MAUI/XAML, ViewModels, Navigation, Presentation, Plattformadapter,
  Composition Root und SQLite-Provider.

App darf Core-Domain-Typen direkt verwenden; keine künstliche DTO-/Wrapper-Schicht.
Pages/ViewModels erhalten Use Cases oder Queries, niemals einen DbContext.

Eine Query liefert den benötigten Lesestand. Bei einer Änderung führt der
Use Case die fachliche Operation aus und verantwortet die Persistenz.
Die Aufgabenverteilung im Feature beschreibt [Abschnitt 5](#5-vertical-slices-und-ordner).

## 3. Spielmodule als harte Grenze

Spielabhängiger Produktionscode liegt auf allen Schichten unter:

```text
src/BoardgameTracker.Core/Games/<GameName>/
src/BoardgameTracker.Application/Games/<GameName>/
src/BoardgameTracker.App/Games/<GameName>/
```

Spieltests spiegeln diese Struktur; Spielwerkzeuge dürfen unter `tools/Games/<GameName>/`
liegen. Plattformspezifische Spielimplementierungen bleiben im Modul; Dateien wie
`Page.Android.cs` und `Page.iOS.cs` in der App-Projektdatei ausdrücklich auf die
jeweilige Zielplattform beschränken.

Regeln:

- Ein Entwickler soll am Pfad erkennen, ob Code allgemein oder spielabhängig ist.
- Ein Spielmodul darf allgemeinen Code verwenden, aber kein anderes Spielmodul.
- Allgemeiner Code enthält keine konkreten Spieltypen, Spiel-Namespaces oder
  `GameKey`-Switches.
- Modul-Erweiterungspunkte und Registrierung gemäß Abschnitt 8 umsetzen; der
  Composition Root kennt nur die öffentliche Modulregistrierung, keine einzelnen
  Featuretypen.
- Leere Spiegelordner werden nicht nur für Symmetrie angelegt.

### Vergleichbare Abläufe in Spielmodulen

Vor einer neuen Implementierung gezielt nach vergleichbaren Abläufen in anderen
Modulen suchen. Beim Ändern eines solchen Ablaufs prüfen, ob der Änderungsgrund
auch dort zutrifft. Betroffene Stellen außerhalb des Auftrags kurz benennen.
Der Vergleich erweitert den Änderungsumfang nicht.

Gemeinsamen Code erst aus nachgewiesener Gemeinsamkeit ableiten. Dafür
Verantwortung, Zustandsübergänge, Lebensdauer und Fehlerfälle vergleichen.
Gemeinsame Schritte auslagern, wenn das die Umsetzung vereinfacht und die
Modulgrenzen wahrt. Hypothetische Spiele rechtfertigen keine Abstraktion.

Bleiben gleichartige Abläufe lokal, für gleiche Aufgaben möglichst denselben
Aufbau, dieselben Begriffe und denselben Kontrollfluss verwenden. Unterschiede
im Zustandsmodell oder Ablauf sollen sich aus den Anforderungen ergeben.
Projektweit relevante Entscheidungen mit ihrer Begründung beim zuständigen
Architekturthema festhalten. Verweise auf konkreten Code dienen der Orientierung.

### Partial-Type-Ausnahme

Moduldateien des gemeinsamen `partial BoardgameTrackerDbContext` verwenden
dessen Namespace. Die Verantwortung für das Mapping bleibt im Spielmodul.
Ein `partial`-Typ ist zur Laufzeit ein einziger Typ. Eine im Spielordner
ergänzte Navigation wäre daher für alle Nutzer der gemeinsamen Entity sichtbar.
Gemeinsame Domänentypen erhalten keine spielspezifischen Partial-Erweiterungen.

## 4. Domänenvokabular

Verbindliche allgemeine Begriffe:

```text
Game
GameSession
Group
Player
GroupPlayer
GroupGame
GameSessionPlayer
```

Diese Begriffe gelten auch innerhalb der Spielmodule. Eine Partie ist eine
`GameSession`, eine Gruppe eine `Group` (keine Synonyme `Session` oder `Team`).
`Player` bezeichnet den Spieler, `GroupPlayer` seine Gruppenzugehörigkeit und
`GameSessionPlayer` seinen Stand in einer konkreten Partie. `Person`, `Member`
und `Participant` ersetzen diese Begriffe nicht. Eigenständige Konzepte wie
ein tatsächliches Team im Spiel bleiben davon unberührt.

Die Navigationen `GameSession` und `SessionPlayer` der Spielzusätze benennen
den Bezug zur gemeinsamen Entity. Für Kurzformen in Bezeichnern gelten die
[Namensregeln](CODE_GUIDELINES.md). Jedes Spielmodul legt in seiner
`docs/Games/<GameName>/ARCHITECTURE.md` genau ein eindeutiges Kürzel für
die Verwendung innerhalb des Moduls fest. Es gilt für das gesamte Modul,
auch wenn dieses mehrere Spiele verwaltet.

Konkrete Felder und Invarianten: [DATA_MODEL.md](DATA_MODEL.md).

## 5. Vertical Slices und Ordner

Application und UI primär nach Fachfeature und Anwendungsfall organisieren.
Die Projektgrenzen aus Abschnitt 2 bestimmen, wo diese Teile liegen und
wovon sie abhängen dürfen. Ein einfacher Ablauf darf direkt und sequenziell
im Use Case stehen.

| Frage beim Implementieren | Verantwortung | Beispiel |
|---|---|---|
| Was muss bei jeder Änderung dieses Objekts gelten? | Das Domainobjekt schützt seinen gültigen Zustand. | Beim Wechsel in die Wertung eine laufende Pause abschließen und die Endzeit festhalten. |
| Was muss für diesen Auftrag aktuell zutreffen? | Der Use Case lädt und prüft die benötigten Daten, koordiniert Änderungen und speichert sie. | Beim Start prüfen, ob für Gruppe und Spiel bereits eine offene Partie besteht. |
| Was braucht die Ansicht zum Lesen? | Die Query bestimmt Ladeumfang und Ergebnisform. | Für die Historienübersicht nur die benötigten Ergebnisdaten laden. |
| Was kann der Benutzer gerade tun? | Das ViewModel verbindet fachliche Ergebnisse mit Eingaben und UI-Zustand. | Während des Speicherns eine weitere Ausführung sperren. |

Anwendungsfallspezifische Fachlogik darf im Use Case liegen. Vorhandene
Fachregeln auch im ViewModel wiederverwenden. Beispielsweise prüft
`Game.SupportsPlayerCount(count)` die Spielerzahl. Das ViewModel kann das
Ergebnis mit der aktuellen Auswahl und `IsBusy` kombinieren. Die Freigabe
einer UI-Aktion ersetzt keine verbindliche Prüfung beim Schreiben.

Direkte Parameter genügen etwa zum Archivieren per ID. Ein eigenes Command
lohnt sich, wenn mehrere Eingaben gemeinsam einen verständlichen Auftrag
bilden, etwa Gruppe, Teilnehmer, Reihenfolge und Farben beim Partiestart.

Eng verbundene Operationen eines Features bündeln. Eigenständige Leseangebote
gehören in Queries. Schreibende Use Cases laden die für ihre Entscheidungen
benötigten Daten selbst und müssen dafür keine öffentliche Query aufrufen.
Keine eigene Klasse pro Methode. Eigene Ordner nur bei eigenständigem Fachbegriff,
echter Wiederverwendung, relevanter Logik oder unabhängigen Änderungsgründen.
Für Klassen, Begleittypen und Dateien gilt [Abschnitt 4 der Code Guidelines](CODE_GUIDELINES.md#4-dateien-klassen-und-methoden-gliedern).

Keine Standardhierarchie aus `Commands/`, `Queries/`, `Services/`, `Validators/`
oder `DTOs/` nur um einer Schablone zu folgen.

## 6. Domainmodellierung und Composition

Eine **Entity** behält ihre fachliche Identität bei Zustandsänderungen.
Ein **Value Object** ist durch seine Werte bestimmt. Ein **Aggregate** umfasst
den gemeinsam konsistent zu haltenden Zustand. Seine **Aggregate Root** ist
die Entity, über die Änderungen am Aggregat erfolgen und die dessen Invarianten
schützt (etwa `GameSession` mit ihren `GameSessionPlayer`-Einträgen).
Navigation Properties dürfen Aggregatgrenzen überschreiten. Fremdschlüssel bleiben
direkt zugänglich. Die Navigation verschiebt keine Änderungsverantwortung.
Spielabhängige Navigationen führen vom Modul zur gemeinsamen Entity.

Eine Domainmethode bündelt Änderungen, die fachlich zusammengehören und
gemeinsam gültig bleiben müssen. Die zuständige Entity prüft die Voraussetzungen
am geladenen Zustand, zieht bei Bedarf fachliche Rules heran und ändert den
Zustand im Speicher. Spielabhängige Regeln bleiben beim jeweiligen Modul.
Wenn geänderte Punkte etwa eine bisherige Platzierung ungültig machen, gehört
das Zurücksetzen zur Übernahme des Wertungsentwurfs.

Der Use Case koordiniert Laden, Prüfung des aktuellen Schreibstands, Transaktion
und Speichern. Entities greifen selbst weder lesend noch schreibend auf die
Datenbank zu. So rechnet `GameSession.BeginScoring` eine offene Pause ab und
setzt Status und Endzeit. Erst der Use Case speichert diese Änderungen.

Für einen einfachen Sessionzusatz genügt
ein Konstruktor im Spielmodul. Der Use Case kann ihn mit der neuen Partie
und der geprüften Konfiguration aufrufen, wie in
`StartManualGameSessionUseCase`.
Eine Methode an der allgemeinen Partie allein zum Weiterreichen dieser
Argumente würde deren API für jedes Spiel erweitern.

Ob zwei Dinge denselben Entity-Typ benötigen, hängt von ihrer Identität,
ihren Beziehungen und Regeln ab. Übereinstimmende Felder oder ein gemeinsamer
Auswahldialog allein rechtfertigen keine gemeinsame Tabelle.

Spielabhängige Ergänzungen verwenden Composition statt Duplikation:

```text
Game              1 -> 0..1 <GameName>Game
GameSession       1 -> 0..1 <GameName>GameSession
GameSessionPlayer 1 -> 0..1 <GameName>GameSessionPlayer
```

Die Pfeile zeigen die Kardinalität. Die Navigation im Code verläuft vom
Zusatz zum gemeinsamen Objekt. Der Zusatz hat eine eigene Tabelle und nutzt
dessen Schlüssel zugleich als PK und FK. Gemeinsame Entities kennen ihre
Spielzusätze nicht. Spielmodule verwenden dafür weder Vererbung noch
Rücknavigationen.

- Ein Partiezusatz verweist über `GameSession` auf die gemeinsame Partie, ein
  Teilnehmerzusatz über `SessionPlayer` auf den gemeinsamen Teilnehmer.
- Wer nur Name und Platzierung benötigt, arbeitet mit `GameSessionPlayer`.
  Wer auch die Corporation benötigt, verwendet `TerraformingMarsGameSessionPlayer`
  und erreicht den Namen über `terraformingMarsSessionPlayer.SessionPlayer.Player.Name`. Die Prüfung der
  Corporation bleibt im Modul.

Partie und Teilnehmer unabhängig beurteilen. Ohne eigenen Zustand entfällt
der jeweilige Zusatz samt Tabelle. Für ein neues Spiel helfen diese Beispiele.

| Modul | Eigene Daten der Partie | Eigene Daten je Teilnehmer |
|---|---|---|
| Manuelle Spiele | Wertungsregeln, kooperativer Ausgang, gemeinsame Punkte | Keine |
| Arche Nova | Keine | Zooplan und Rohwerte der Wertung |
| Terraforming Mars | Unter anderem Spielplan und Generationen | Gewählte Corporation |

Gemeinsame Werte mit gleicher Bedeutung wie Reihenfolge, Farbe, direkt erfasste
Einzelpunkte und Platzierung liegen einmal am gemeinsamen Teilnehmer. Ein
optionaler Wert allein erfordert keine eigene Entity. Eine eigene Beziehung
ist sinnvoll, wenn der Wert von weiteren Identitäten abhängt, etwa die
Farbvorgabe für einen Spieler in einer bestimmten Gruppe und einem bestimmten Spiel.

Gemeinsame `Game`-Stammdaten und die Invarianten von `GroupGame` sind in
[DATA_MODEL.md](DATA_MODEL.md) definiert. Integrierte Module seeden ihre festen Metadaten; manuelle Spiele
speichern ihre Konfiguration.

`GroupGame` prüft bei neuen Zuordnungen die Mitgliedermenge anhand
`Game.MinPlayers..Game.MaxPlayers`; Application lädt dafür die vollständige
Mitgliedschaft und benötigten Stammdaten.
Keine spieltypabhängigen Limit-Abfragen. `GroupGame` ist die allgemeine aktuelle
Gruppe↔Spiel-Zuordnung, keine Voraussetzung für historische Sessions und kein
Teil ihres Zustands. Spielmodule führen keine parallele Zuordnung. Die fachlichen
Regeln für ungültige neue Zuordnungen und History-Import stehen in
[PRODUCT_SPEC.md](PRODUCT_SPEC.md) und [DATA_MODEL.md](DATA_MODEL.md).

Persistierte Vererbung wird nur für eine echte stabile is-a-Beziehung mit
polymorphem Verhalten eingesetzt. Value Objects werden für echte fachliche
Werteblöcke eingeführt, nicht als technische Pflicht.

### Kompetitive Wertung

Das Spielmodul bestimmt Ergebnisart, Punkterichtung, Teilnehmer und zulässige
Gleichstände. `PlacementRules` bildet aus Punkten Rangbereiche oder prüft
Sieger und vollständige Ergebnisse nach den Modulvorgaben. Bei freier manueller
Platzierung gilt ein gemeinsamer Bereich für alle Teilnehmer. Ein `TieBlock`
behält beim Umverteilen die ursprünglichen Plätze der punktgleichen Spieler.
Das Modul entscheidet, welche Blöcke bei einer Korrektur neu zu bearbeiten sind.
Unbesetzte Ränge, fehlende Eingaben und nicht platzierte Teilnehmer einer
reinen Siegerwahl bleiben unterscheidbar.

Die gemeinsame `PlacementSelection` zeigt die vom Modul angebotenen Gruppen,
Spieler, optionalen Punkte und wählbaren Plätze oder Siegermarkierungen.
Das Modul validiert Entwurf und Abschluss getrennt und verantwortet die
Persistenz. Kooperative und reine Erfassungsergebnisse bleiben eigenständig.

## 7. Application und Persistenz

Application verwendet EF Core direkt.

- Keine Repository-, Unit-of-Work- oder DbContext-Abstraktion allein zum
  Verstecken von EF. Schnittstellen folgen Abschnitt 8.
- Pro zusammengehöriger Operation einen kurzlebigen DbContext über
  `IDbContextFactory` erzeugen und zuverlässig freigeben. Nie parallel, als
  Singleton oder über die Lebensdauer einer Seite verwenden.
- Standard ist `NoTrackingWithIdentityResolution`. Gleiche Schlüssel desselben
  Typs ergeben innerhalb eines Abfrageergebnisses dieselbe Instanz, über
  Abfragen hinweg besteht keine solche Zusage. Maßgeblich ist der gemappte
  Schlüssel. `AsNoTracking()` nur bei bewusstem Verzicht auf Identitätsauflösung.
- Kein Lazy Loading. Kleine regelmäßig benötigte Strukturen per `AutoInclude`
  laden. Transitive Joins, Zyklen und Umfang von Collections berücksichtigen.
  Für Übersichten gezielt projizieren oder aggregieren. Bei Bedarf Split Queries
  nach Prüfung der konkreten Abfrage einsetzen.
- Beim Öffnen einer vollständigen Partie lädt der zuständige Slice die
  benötigten Modulzusätze zusammen mit dem gemeinsamen Partiegraphen.
  Dafür regelmäßig benötigte Referenzen wie `SessionPlayer` am Zusatz
  konfigurieren. Collections gezielt einbeziehen. Mehrere Ladepfade zu
  denselben Teilnehmern und das Kreuzprodukt paralleler Collections vermeiden.
  Eine Status- oder Zeitabfrage braucht dafür keinen vollständigen Partiegraphen.
- `IgnoreAutoIncludes()` schaltet alle benutzerdefinierten AutoIncludes der
  Abfrage ab. Owned-Navigationen bleiben davon ausgenommen. Benötigte Pfade per
  `Include`/`ThenInclude` ergänzen. Der Aufrufer verantwortet den Ladeumfang
  gemäß [Datenmodell](DATA_MODEL.md#7-referenzen-und-composition).
- Ungetrackte Objekte sind veränderbar. Für Änderungen über Domainlogik und
  `SaveChangesAsync` bestehende Entities im Schreibkontext mit `AsTracking()`
  laden. Keine UI- oder Lesegraphen ungeprüft anbinden. Bei `FindAsync`/`Find`
  sowie Add, Attach, Update und Remove die jeweilige Tracking- und Graphwirkung
  auch in Import, Initialisierung und Upgrades beachten. Beim Hinzufügen
  eines neuen Objektgraphen sicherstellen, dass bereits gespeicherte
  Referenzen wie Spieler im Schreibkontext als bestehend bekannt sind,
  damit EF sie nicht ebenfalls zum Einfügen vormerkt.
- Lesen, Prüfen und Schreiben konsistent zusammenhalten. Ein einzelnes
  `SaveChangesAsync` genügt üblicherweise für seine atomaren Änderungen.
  Zusammengehörige Mehrfachschreibvorgänge und atomar erforderliche
  Lese-Prüf-Schreibfolgen explizit in einer Transaktion sichern.
  `ExecuteUpdate`/`ExecuteDelete` und direktes SQL wirken sofort und
  aktualisieren den Change Tracker nicht. Veralteten Zustand nicht zurückschreiben.

- Allgemeine EF-Konfiguration: `Application/Persistence`.
- Spielkonfiguration: `Application/Games/<GameName>/Persistence`.

### Entity-basierte Datenverträge

Queries geben standardmäßig die benötigten Entities mit ihren Navigationen zurück.
Ist der gesamte benötigte fachliche Zustand über eine Entity erreichbar, wird diese
Entity direkt zurückgegeben. Mehrere unabhängige Ergebnisse dürfen gemeinsam
zurückgegeben werden, ohne deren vorhandene Eigenschaften zu kopieren.

Zusätzliche Read Models benötigen einen konkreten eigenständigen Nutzen, etwa
SQL-seitige Aggregation, bewusst reduzierte Datenmengen, berechnete Ergebnisse
oder einen eigenständigen fachlichen Vertrag. Das bloße Kopieren, Abflachen oder
Umbenennen vorhandener Entity-Eigenschaften, eine andere Sortierung oder ein
bisheriger interner DTO-Vertrag rechtfertigen kein zusätzliches Read Model.
Auch Wrapper um einen einzelnen bereits vollständigen Entity-Graphen sind unnötig.
Bei einer Umstellung werden Aufrufer entsprechend angepasst; alte interne
Verträge werden nicht allein zur Kompatibilität parallel erhalten.

### Entity, ID oder Einzelwert übergeben?

Entscheidend ist, welchen Zustand der Empfänger braucht und wer ihn ermittelt.

| Bedarf | Übergabe | Beispiel |
|---|---|---|
| Mit dem vorhandenen fachlichen Zustand arbeiten | Passende, ausreichend geladene Entity | `Player` für die Spielerauswahl, `GameSessionPlayer` für eine Ergebniszeile mit Platzierung und Spielername |
| Identität, Zuordnung oder Reihenfolge ausdrücken | ID oder geordnete IDs | Partie öffnen, Farben zuordnen oder Startreihenfolge festlegen |
| Den aktuellen Zustand für eine Entscheidung selbst ermitteln | ID und fachliche Eingaben | Startauftrag nach einer längeren Vorbereitung |
| Einen einzelnen Wert verarbeiten | Einzelwert | Eine `TimeSpan` formatieren |
| Änderungen verwerfen oder frühere Werte bewahren können | Eigenständiger Entwurf oder Snapshot | Bearbeitbaren Namen bis zum Speichern getrennt halten |

Eine vorhandene Entity nicht allein für den nächsten Methodenaufruf in ID
und Stammdaten zerlegen oder über ihren Schlüssel erneut laden. Umgekehrt
keine Entity laden, wenn der Schlüssel ausreicht. Für neue Beziehungen gilt
[Abschnitt 7 des Datenmodells](DATA_MODEL.md#7-referenzen-und-composition).

Eine Spielerzeile der Vorbereitung erhält bevorzugt den bereits geladenen
`Player` und hält ihn intern. Sie stellt etwa `PlayerId => player.Id` und
`Name => player.Name` bereit. Den `GroupPlayer` nur übergeben, wenn die Zeile
auch Daten der Mitgliedschaft benötigt. Vorläufige Position, Farbe und
Materialauswahl gehören zum Entwurf. Die Zeile darf dafür keine Stammdaten
ändern.
XAML bindet an die ViewModel-Eigenschaften. Eine weiterleitende Property
meldet Änderungen am Model nicht automatisch an die Ansicht. Bei veränderlichen
Werten die benötigte Benachrichtigung oder Aktualisierung sicherstellen.
Eigenständige Benachrichtigungs-, Statistik- und Transferverträge bleiben zulässig.

**Beispiel für die erneute Prüfung beim Partiestart**

1. Die Vorbereitung prüft die [Startvoraussetzungen](DATA_MODEL.md). Die
   Teilnehmerzeilen verwenden die bereits geladenen Spieler.
2. Die Mitgliedschaft bleibt fest. Während der Auswahl kann aber die Gruppe
   archiviert, die Spielzuordnung entfernt oder eine andere Partie derselben
   Gruppe für dieses Spiel gestartet werden.
3. Der Startauftrag übergibt die Gruppen-ID und die fachlichen Eingaben.
   Innerhalb der Schreibtransaktion lädt der Use Case den maßgeblichen Stand
   im eigenen Kontext. Er prüft Gruppe, Zuordnung, Spielerzahl, offene Partien
   und die Voraussetzungen des Spielmoduls, bevor er Vorgaben oder Partiedaten
   schreibt. Die gemeinsame Prüfung verwendet denselben Kontext.

Selbst bei unveränderten Werten der Gruppe kann inzwischen eine offene Partie
existieren. `Entry(group).ReloadAsync()` würde nur die Werte dieser Entity
erneut laden. Es prüft weder die Spielzuordnung noch andere Partien. Auch
`AsTracking()` dient der Änderungsverfolgung im jeweiligen Kontext und
aktualisiert keine Objekte aus der Vorbereitung.

### Konfiguration und Initialisierung

Ein gemeinsamer `sealed partial BoardgameTrackerDbContext` wird durch modul-eigene
Partial-Dateien/Konfigurationen ergänzt.

`DatabaseInitializer` bleibt allgemein und führt registrierte
`IDatabaseInitializationStep`-Implementierungen **sequenziell** aus; konkrete Spiele
registrieren ihre eigenen Schritte. Bei Installation, Start oder Update gleichen
Seeder app-eigene Referenzdaten anhand stabiler Schlüssel idempotent ab. Sie ergänzen fehlende Zeilen
und korrigieren feste Metadaten. Benutzerinhalte, veränderlicher Fachzustand und
historische Snapshots bleiben erhalten. Schemaänderungen und daran gebundene
Datentransformationen gehören zum Schema-Upgrade bzw. zur Migration.

SQLite-Providerwahl, Registrierung und SQLite-spezifische Konfiguration nur am
App-/Host-Rand (Schichtgrenzen siehe Abschnitt 2).

DB-/Build-/Migrationsregeln: [`SETUP.md`](../SETUP.md).

## 8. Modulregistrierung und Host-Integration

Jedes integrierte Spielmodul hat einen öffentlichen Registrierungseinstieg,
bevorzugt `Add<GameName>()`. `ManualGames` registriert ein Modul für beliebig viele
lokal angelegte Spiele.

Allgemeiner Code nutzt Spielmodule nur über kleine fachliche Verträge außerhalb
konkreter Module; Implementierungen bleiben im jeweiligen `Games/<GameName>/`-Baum.
Beispiele:

- registrierte feste Identität und Seeding gemeinsamer `Game`-Metadaten bei integrierten Spielen; dynamische Auflösung des reservierten `manual:<GUID>`-Schlüsselraums durch `ManualGames`;
- Session-Navigation/Resume;
- optionale `IHistoryDetailsQuery` je Modul für gespeicherte Ergebnismerkmale,
  berechnete Anzeigepunkte und bis zu zwei Zusatzangaben. Die Historie lädt
  diese gebündelt für die gefilterten Partien. Kartenlayout und kompakte
  Ergebnisdarstellung bleiben gemeinsam;
- optionale PlayerColor-Regeln über die gemeinsame Farb-/Default-Persistenz;
- optionale Spiel-Einstellungsnavigation;
- Initialisierungsschritte;
- Import-/Export-Schema und -Persistenz.

Spielrouten im Modul registrieren; allgemeine Shell-/History-/Gruppenfeatures
kennen keine konkreten Spielseiten.

Composition Root und Host-Projektdatei dürfen Module registrieren, paketieren und
modul-eigene Buildassets einbinden. Fachliche Spielentscheidungen gehören dort nicht
hin. Wächst spielabhängige Buildlogik, soll sie in eine modul-eigene importierte
Builddatei ausgelagert werden.

Ein neuer Erweiterungspunkt entsteht erst, wenn allgemeiner Code tatsächlich eine
austauschbare oder spielabhängige Implementierung benötigt.

### Abhängigkeiten und Lebensdauer

Die App verbindet im Composition Root die produktiven Implementierungen und
Plattformadapter. MAUI-Registrierungen bleiben im Host. Komponenten zuerst nach
Verantwortung schneiden, dann Abhängigkeiten bestimmen. Konkrete Typen direkt
injizieren, sofern kein eigenständiger Vertrag benötigt wird. Interfaces dienen
realen Schicht-, Modul- und Plattformgrenzen, gemeinsamen Verträgen, tatsächlich
austauschbaren Implementierungen oder dem gezielten Ersatz externer Abhängigkeiten
in Tests. DI oder hypothetische Testbarkeit allein rechtfertigen kein Interface.

- Für zustandslose Application-Operationen wie Queries und Use Cases bevorzugt
  Transient verwenden. Bei bewusst gemeinsam genutzten Diensten, Inhalten oder
  Ressourcen kommen Singletons infrage, sofern Abhängigkeiten und parallele
  Nutzung das erlauben. Die EF-Factory behält ihre eigene Lebensdauer (Abschnitt 7).
- Scopes brauchen eine definierte Grenze und Freigabe. Eine Seite, Partie oder
  Transaktion bildet nicht automatisch einen DI-Scope. Kurzlebige Abhängigkeiten
  nicht unbeabsichtigt festhalten. Ressourcen entsprechend ihrer Lebensdauer freigeben.
- Wenn Vertrag und konkreter Typ dieselbe gemeinsame Instanz liefern müssen,
  die zweite Auflösung an die erste binden. Zwei unabhängige Singleton-
  Registrierungen können zwei Instanzen erzeugen.

## 9. Gemeinsame Querschnittskonzepte

### Gemeinsame Zeitmessung und Partiepräsentation

Zeitberechnung, Vorbereitungszeitentwurf und Zeitübernahme beim Partiestart sind
spielneutral. Der Vorbereitungsentwurf bleibt im Spielkontext-Speicher, nicht in
SQLite oder Host-Preferences; Host-Navigation wahrt ihn beim Hauptbereichswechsel
gemäß Produktregel. Spielmodule behalten Startvalidierung und Transaktion;
Zeitübernahme gehört zur selben Sessionanlage.

Page und ViewModel bleiben für konkrete Spielabläufe zuständig. Gemeinsame
Spieler-/Farbwahl-, Namensketten-, Zeit-, Vorschau- und Aktionsdarstellungen nutzen
gemeinsame Styles und bei realer Wiederverwendung komponierbare Controls.
Spielmodule liefern die fachlich ermittelten Werte. Keine allgemeine Basisseite
oder generische Spiel-ViewModel-Hierarchie allein für ähnliche Layouts; gemeinsame
UI bleibt frei von konkreten Spielmodulabhängigkeiten.

Zeitänderungen und Widget-Synchronisation aktualisieren nur betroffene Zeit-/
Aktionszustände; keine vollständige Neuinitialisierung der Spielerlisten oder
Rücksetzung gültigen Header-Timings. Veraltete/asynchrone Callbacks dürfen
aktuellen Zustand nicht überschreiben; Konkurrenzschutz und atomare Persistenz erhalten. Initiales Laden
und strukturelle Änderungen dürfen ihre tatsächlich benötigten Daten neu laden.

### PlayerColor

`Core/Players/PlayerColor` ist der gemeinsame semantische Farbtyp für Spiele, die
Spielerfarben verwenden. Er enthält keine UI- oder Kamerawerte.

Spielmodule definieren erlaubte Teilmengen und Validierung. Die gemeinsame
[Farbspeicherung](DATA_MODEL.md#8-playercolor) trennt Vorgaben von historischen
Werten. Andere Marker-Konzepte erhalten eigene Fachbegriffe.

Datenwerte: [DATA_MODEL.md](DATA_MODEL.md). Darstellung:
[UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md).

### Game Content

App-Lokalisierung und Spielmaterial sind getrennt.

- Built-in-Content liegt im Spielmodul.
- Identitäten/Keys bleiben sprachneutral.
- Built-in-Namen werden nicht allein für Lokalisierung in SQLite gespiegelt.
- Nutzerinhalt darf persistent sein.
- Materialsprache ist Preference pro `Game.Key`, kein Sessionfeld.
- Ein allgemeiner Preference-Port kennt keine konkreten Spieltypen.
- Für diese Preference wird keine eigene Content-Sprach-Entity eingeführt.
- Historie speichert IDs, keine lokalisierten Namenssnapshots.
- Gemeinsame Content-Verarbeitung aus real nachgewiesenen Gemeinsamkeiten mehrerer
  Spiele ableiten: insbesondere Sprach-/Namensauflösung, Sprachfallback, lokale
  Preferences und tatsächlich gleichartige Nutzercontent-/Transfermechanismen.
  Spielabhängige Kataloge, Identitäts- und Fachregeln bleiben in den Modulen.
  Kein universelles Content-System oder gemeinsames Persistenzmodell allein aus
  Symmetrie; neue gemeinsame Infrastruktur muss real genutzt werden.

Die verbindliche Content-Fallbackkette steht in
[PRODUCT_SPEC.md](PRODUCT_SPEC.md); Persistenzidentitäten in
[DATA_MODEL.md](DATA_MODEL.md).

### Navigation und lokale Settings

Spielziele über registrierte Handler auflösen (Modulgrenzen: Abschnitt 8).
Shell-Parameter verwenden zentrale Konstanten in
`App/Navigation/NavigationParameters.cs`.

Bei Gruppenauswahl und nach abgeschlossener Gruppenanlage einschließlich
Übernahme und Reaktivierung prüft der gemeinsame Navigationsdienst über
`GroupsQuery.FindLatestOpenGameSessionForAssignedGroupAsync` die aktuelle Zuordnung und ermittelt
die offene Partie für Spiel und Gruppe. Er übergibt dem zuständigen Modul
entweder das Ziel Vorbereitung oder die ID und den Status der offenen Partie.
Das Modul wählt die konkrete Seite und gegebenenfalls den Wertungsschritt.
Ein erneuter Navigationsversuch ermittelt das Ziel neu und wiederholt keinen Write.

#### ViewModel-Navigation über einen gemeinsamen Vertrag

ViewModel-Navigation erfolgt über den gemeinsamen `INavigationService` im
App-/Presentation-Bereich. Der Vertrag beschreibt Navigationsabsichten; der
einmalig per DI registrierte MAUI-Adapter `ShellNavigationService` führt sie aus.
Der Vertrag beginnt mit den tatsächlich benötigten Operationen:

```csharp
public interface INavigationService {
    Task GoBackAsync();
    Task NavigateToMainSectionAsync(AppMainSection section);
}
```

ViewModels dürfen zusammenhängende Abläufe koordinieren, aber weder
`Shell.Current` direkt aufrufen noch auf konkrete Pages/Controls zugreifen.
`.xaml`/`.xaml.cs` verantworten MAUI-Darstellung, Lifecycle, System-Zurück und
echte Framework-Mechanik; Handler dürfen ViewModel-Commands auslösen.
Core und Application kennen diese App-Navigationsschnittstelle nicht.

**Entscheidungsgrund:** Direkte Shell-Aufrufe wären kürzer, koppeln ViewModels aber
an eine laufende MAUI-Shell und erschweren isolierte Tests. Navigation nur im
Code-behind ist legitim, teilt jedoch zusammenhängende Speicher-/Navigationsabläufe
auf Page und ViewModel auf. Der gemeinsame Vertrag ermöglicht einheitliche
Commands und Fake-Navigationsservice-Tests. Der Preis (Schnittstelle, Adapter,
DI-Registrierung) ist wegen wiederkehrender Dialogabläufe bewusst akzeptiert.

Absichtsorientierte Operationen (`GoBackAsync`, `NavigateToMainSectionAsync`)
bevorzugen statt generischer Shell-Routen. Keine Services pro Dialog oder
universelle Navigationsengine ohne Bedarf. Den Vertrag direkt im Code mit einer
anfängerfreundlichen XML-Erklärung samt Grund und Verwendungs-/Testbeispiel gemäß
`CODE_GUIDELINES.md` dokumentieren.

**Framework-Grenze:** `CommunityToolkit.Mvvm`-Attribute sind nicht MAUI-spezifisch.
ViewModel-Navigation soll unabhängig von MAUI-APIs sein, auch im App-Projekt;
das garantiert keine vollständige Frameworkunabhängigkeit anderer Abhängigkeiten.

Vergleichbare Editierdialoge: Save-Command validiert und speichert im ViewModel,
fordert anschließend Navigation über den Vertrag an. Navigationsfehler ändern
den abgeschlossenen Write nicht; Retry darf keinen zweiten Write auslösen.

Kleine lokale Einstellungen bevorzugt über MAUI Preferences speichern.
Fachspezifische Stores kapseln stabile Schlüssel, Serialisierung und Standardwerte
am Host-Rand. Keine generische Kopie der Framework-API. Sensible Daten geschützt
speichern. Umfangreiche, relationale oder gemeinsam transaktionale Daten gehören
nicht in den Key-Value-Speicher.

Navigation, Theme, aktivierte Spiele und andere nicht-historische Preferences
sind Hostzustand, keine GameSession-Daten.

Unterstützte Spiele sind ohne ausdrückliche gespeicherte Abwahl standardmäßig
aktiviert (`IsEnabled`). Diese persönliche Präferenz wird anhand der lokal
stabilen `Game.Key`-Werte als Host-/MAUI-Preference gespeichert – nicht als
persistierte Eigenschaft der `Game`-Entity und nicht in historischen Sessions.
Allgemeine Features verwenden dafür keine GameKey-Switches. Integrierte Spiele
besitzen feste Keys; von ManualGames lokal erzeugte Keys `manual:<GUID>` werden
nicht zum Geräte-Matching verwendet. Die frühere Standardspiel-Preference entfällt.

Fachlich gehören die allgemeine Spieleabfrage und das Aktivieren/Deaktivieren
zum **Games-Feature**, auch wenn der UI-Einstieg in den Einstellungen liegt.
Lesende Funktionen werden in einer `GamesQuery`, das Setzen von Enabled in einem
separaten Games-Use-Case zusammengefasst. Die konkreten Methodennamen und
Read Models richten sich nach den realen Aufrufern. Für dieselbe Eigenschaft
intern konsistent `Game`/`Games` und `Enabled`/`IsEnabled` statt konkurrierender
Begriffe wie `Activation`, `Visible`, `Active` oder `GameCatalog` verwenden.
Der Schutz vor Deaktivierung bei offenen Sessions und die bisherige effektive
Enabled-Berücksichtigung offener Sessions bleiben erhalten.

Der Host löst Spieleinstellungen über den zuständigen Spieladapter anhand der
Schlüsselregeln aus Abschnitt 8 auf; konkrete Zielseiten bleiben im Modul.
Der Capsule-Tag ist `Game.BadgeText` (Abschnitt 6), kein historisches Sessionfeld.

### Live-Spielanzeige

Der Host koordiniert den Lebenszyklus und die Auswahl der angezeigten
GameSession nach [PRODUCT_SPEC.md](PRODUCT_SPEC.md). Globale, spiel- und
partiebezogene Anzeigefreigaben sowie die Auswahl der Anzeige sind lokale
Host-Preferences, keine fachlichen Game-/GameSession-Felder oder
History-Transfer-Daten. Die spielbezogene Einstellung wird über `Game.Key`,
die partiebezogene Einstellung über die Sessionidentität zugeordnet und nach
Ende/Verwerfen nicht für andere Partien weiterverwendet.

Die gemeinsame Infrastruktur bereitet aus dem kanonischen Partiezustand eine
kompakte Präsentation für die nativen Adapter auf. Die Standarddarstellung
steht jedem Spiel zur Verfügung. Eine für den Spielschlüssel registrierte
`ILiveGameExtension` liefert optional `LiveGameContent` mit Status, Farbtoken,
Detailtext und einer beschrifteten Modulaktion samt Revision und optionalem
frühestem Ausführungszeitpunkt. Ohne Inhalt bleibt die Standardansicht.
Der Host löst das Farbtoken im aktuellen Theme auf. Ein gemeinsamer Renderer
zeigt die gelieferten Texte und zusätzlich zur Pause-/Fortsetzen-Aktion
höchstens eine Modulaktion. Damit entfällt eine Priorisierung oder Auswahl
über Aktionsschlüssel.

Die native Seite gibt die unveränderte Referenz mit Sitzungs- und Anzeige-ID,
Änderungszeitpunkt, Zeitstatus und optionaler Revision zurück. Der Host prüft
die Zuordnung zur aktiven Anzeige und leitet Modulaktionen anhand des Spiels
an die zuständige Erweiterung weiter. Das Modul prüft die fachlichen
Voraussetzungen erneut am persistenten Zustand, auch nach Prozessende.

- Native Adapter für iOS und Android verantworten Darstellung, System-Lifecycle
  und Aktionsweiterleitung. Der gemeinsame Teil enthält keine nativen
  UI-Typen; Core und Application kennen keine Widget- oder Plattform-APIs.
- Die Anzeige besitzt keine eigene fachliche Zeitmessung oder Spielzustandsquelle.
  Native Zeitdarstellung verwendet die bestehende Zeitsemantik und geeignete
  Zeitreferenzen anstelle sekündlicher Hintergrundarbeit oder DB-Writes.
  Die Anzeige wird bei relevanten Zustands- und Einstellungsänderungen aus dem
  tatsächlichen Partiezustand aktualisiert.
- Widget-Aktionen werden der betroffenen GameSession und dem registrierten
  Modul zugeordnet und über dieselben fachlichen Use Cases wie in der App
  verarbeitet, unabhängig von einer geöffneten MAUI-Seite. Veraltete, ungültige
  oder doppelt ausgelöste Aktionen dürfen keine unbeabsichtigten Zustandswechsel
  auslösen; fachliche Voraussetzungen werden bei Ausführung erneut geprüft.
- Native Zustandskopien sind ausschließlich abgeleitete Präsentationsdaten,
  keine zweite Persistenzquelle für fachliche Daten. Die eigentliche Partie
  bleibt bei Ausfall der Anzeige vollständig nutzbar.
- Erweiterungspunkte und Darstellungsbausteine nur für vereinbarten Umfang oder
  tatsächlichen Spielbedarf implementieren. Keine allgemeine Layout-Engine oder
  separate fachliche Widget-Logik pro Spiel und Plattform.

**Beispiel für vergleichbare Abläufe:** Bei einer Live-Meldung während eines
laufenden Zugriffs merken beide folgenden ViewModels eine Aktualisierung vor.
Trifft während des Nachladens eine weitere Meldung ein, überspringen sie das
überholte Ergebnis. Der benötigte Datenumfang unterscheidet sich.
[ArkNovaRunningViewModel](../src/BoardgameTracker.App/Games/ArkNova/Features/GameSessions/Running/ArkNovaRunningViewModel.cs)
liest die Zeitdaten nach.
[TerraformingMarsRunningViewModel](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Running/TerraformingMarsRunningViewModel.cs)
lädt die Partie einschließlich des Generationsstands. Die Beispiele legen
keinen bestimmten Lademechanismus für andere Module fest.

Darstellung und Interaktion:
[UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md) und [UI_WIREFRAME.md](UI_WIREFRAME.md).

### History-Transfer

Import/Export ist ein allgemeiner Application-Slice. Spielmodule liefern nur ihre
spielabhängigen Schema-/Persistenzteile. Native Picker, Speichern und Teilen sind
App-Adapter und enthalten keine Format-/Matchinglogik.

Details: [IMPORT_EXPORT.md](IMPORT_EXPORT.md).

## 10. Rollen

Entscheidend ist die Verantwortung. Eine Rolle erfordert weder einen eigenen
Typ noch eine zusätzliche Schicht. **Model** allein unterscheidet keine Rollen.
Ein **Vertrag** legt die Zusagen an Aufrufer fest. Ein Interface ist eine
mögliche Darstellung (Abschnitt 8). Auch Record und Enum sind Sprachmittel.

### Core und Application

- **Rules** bündeln fachliche Regeln des Core, etwa zur Wertung (Domain-Typen
  siehe Abschnitt 6). Eine **Domain Exception** signalisiert eine fachliche
  Verletzung. Eine **Policy** entscheidet nach Kriterien in einem bestimmten
  Kontext, etwa über die Verlässlichkeit einer Erkennung in Application.
  Sie ersetzt keine Invariante des Aggregats.
- **Query** liest Daten ohne Zustandsänderung. **UseCase** orchestriert
  einen fachlichen Anwendungsfall einschließlich der nötigen Lese- und
  Schreibschritte. Ein technischer Dienst ist kein eigener Anwendungsfall.
- **Read Model** ist das auf einen Lesebedarf zugeschnittene Ergebnis.
  **DTO** bezeichnet Daten zur Übergabe über eine Vertragsgrenze. Ein Read Model
  kann beides leisten. Ein **Draft** hält einen noch nicht abgeschlossenen
  Bearbeitungsstand, auch wenn dieser zwischengespeichert wird.
- **Planner** ermittelt vorgesehene Schritte, **Plan** hält das Ergebnis vor
  der Ausführung fest. **Schema** beschreibt Struktur und zulässige Inhalte
  eines Formats, etwa beim History-Transfer.
- Ein **Catalog** beschreibt einen definierten Bestand, etwa verfügbare
  Zoopläne. Ein **Provider** stellt eine Ressource oder Implementierung für
  einen Verbraucher bereit. Die Schicht richtet sich nach dem Gegenstand.

### Persistenz

- **DbContext** ist die EF-Arbeitseinheit, **Configuration** definiert das
  Mapping. **Persistence** bezeichnet eine zusammenhängende EF-Aufgabe oder
  einen Modul-Persistenzadapter. Kein allgemeines `DataAccess` oder zusätzliches
  Repository über EF Core (Abschnitt 7).
- **Initializer** steuert die Initialisierung, **Initialization Step** ist ein
  registrierter Teilschritt, **Seeder** gleicht Referenzdaten ab. Ein **Schema
  Upgrade** passt eine bestehende Datenbank an. Eine **EF-Migration** ist
  ein vom EF-Migrationssystem verwalteter Änderungsschritt. Ein **Interceptor**
  greift an einem EF-Ereignis ein, etwa beim Öffnen einer SQLite-Verbindung.

### Präsentation und Host

- **Page** ist ein Bildschirm, **View** eine visuelle Darstellung, etwa ein
  eingebetteter Abschnitt. **Control** kapselt ein Bedienelement mit eigener
  Darstellung oder Interaktion. **Layout** ordnet Elemente an, **Geometry**
  beschreibt Formen und Koordinaten. **Theme** bestimmt das Erscheinungsbild,
  **Palette** stellt Farben zusammen.
- **ViewModel** hält bindbaren Zustand und bietet Aktionen als **Commands**
  an. Ein **Presentation Model** bereitet Daten für die Anzeige auf, etwa
  eine Listenzeile mit lokalisiertem Text. Ein **Formatter** erzeugt die
  Darstellung eines Werts, ein **Converter** übersetzt Werte am Binding.
- **Service** bietet eine klar umrissene technische Fähigkeit wie Navigation.
  Ein **Coordinator** stimmt mehrere Beteiligte über Ereignisse hinweg ab,
  etwa bei der Live-Anzeige. Ein **Flow** führt durch einen begrenzten
  Bedienablauf, etwa Export mit Zielauswahl.
- **Navigation** öffnet ein Ziel, **Routing** ordnet einer Route ein Ziel zu.
  Ein **Handler** übernimmt einen passenden Aufruf oder entscheidet über
  dessen Weiterleitung. Ein **Adapter** übersetzt zwischen Verträgen, etwa
  von Navigationsabsicht zu Shell-Aufruf. MAUI-Handler behalten ihre
  Framework-Bedeutung als Bindeglied zum nativen Control.
- Ein **Store** kapselt den Zugriff auf lokalen Hostzustand und ist kein
  EF-Wrapper. **Preferences** bezeichnen die Einstellungen bzw. den verwendeten
  Speichermechanismus. Für die Zugriffskomponente gilt die Rolle **Store**.
- Plattformadapter kapseln native APIs und Interop. Lifecycle-Komponenten
  reagieren auf Hostereignisse. **Callback** bezeichnet den Rückruf,
  **Payload** die übertragenen Nutzdaten. Verdrahtung und Modulregistrierung
  gehören zum Composition Root (Abschnitt 8).

C#-/Async-/Naming-Regeln: [CODE_GUIDELINES.md](CODE_GUIDELINES.md).

## 11. Tests und Architekturschutz

Core-Tests bleiben ohne EF/SQLite. Relationale Application-Tests verwenden
den echten SQLite-Provider. Für Testgestaltung, Isolation und Testhilfen
gelten die [Test Guidelines](TEST_GUIDELINES.md).

Architekturtests sollen schützen:

- erlaubte Schichtabhängigkeiten;
- Providergrenze;
- EF-freie ViewModels;
- `Games/<GameName>/`-Ownership;
- keine konkrete Spielabhängigkeit im allgemeinen Code;
- Unabhängigkeit der Spielmodule.

Entwicklungswerkzeuge und Builddateien dienen der Entwicklung bzw. Paketierung
und begründen keine weiteren Anwendungsschichten.

## 12. Nicht gewünschte Muster

Ohne konkreten Bedarf nicht einführen:

- generische Repositories;
- MediatR nur als Dispatch-Schicht;
- `Common`-/`Utils`-Sammelordner;
- bedeutungslose Ein-Methoden-Interfaces;
- Wrapper-Services ohne eigene Semantik;
- Navigationswrapper, die nur generische Shell-Routen durchreichen, ohne
  erkennbare Entkopplung oder testbare Navigationsabsicht; der begründete
  `INavigationService` aus Abschnitt 9 ist ausdrücklich ausgenommen;
- generische Game Engine;
- technische Ordnerhierarchien, die ein Feature zerreißen;
- leere Modulordner;
- Compatibility-Aliase für alte interne Begriffe.

## 13. Bewusste technische Entscheidungen

SQLite kann bestimmte `DateTimeOffset`-Sortierungen nicht zuverlässig übersetzen.
Betroffene kleine lokale Listen dürfen deshalb nur benötigte Daten projizieren und
anschließend im Speicher sortieren. Eine Schemaänderung braucht einen realen Bedarf.

`AppShell` darf beim Bootstrap über `IServiceProvider` aufgelöst werden, wenn dies
für den Lebenszyklus nach `InitializeComponent`/Theme-Anwendung erforderlich ist.
Dafür wird keine zusätzliche Startup-Schicht eingeführt.

Drittanbieter-Lizenzinformationen werden offline paketiert; Regeln stehen in
[THIRD_PARTY_LICENSE_POLICY.md](THIRD_PARTY_LICENSE_POLICY.md).
