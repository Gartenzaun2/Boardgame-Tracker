# Ein eigenes Spielmodul in Boardgame Tracker implementieren

Diese Anleitung hilft dir, ein neues Spiel in Boardgame Tracker einzubinden
oder ein bestehendes Spielmodul zu erweitern. Sie zeigt, wie du aus den
Spielregeln ableitest, welche Daten du brauchst, welche Klassen du selbst
implementierst und welche Aufgaben die App bereits übernimmt.

Für ein neues Modul folgst du dem Weg von der Wertung bis zum Datentransfer.
Bei einer Erweiterung kannst du über die [Übersicht](#den-passenden-einstieg-wählen)
direkt zur passenden Aufgabe springen. Die [Klassenübersicht](#welche-klassen-brauche-ich)
zeigt dir, wo du im Code ansetzt.

**So liest du die Beispiele.** Die Klassen mit `Catan` im Namen sind
Entwurfsbeispiele für ein mögliches Modul. Die verlinkten Dateien aus
Arche Nova, Terraforming Mars und ManualGames zeigen, wie vergleichbare
Aufgaben im Projekt bereits gelöst sind.

## Den passenden Einstieg wählen

| Was du gerade implementierst | Vorgehen |
|---|---|
| Die Zuständigkeiten und Dateien finden | [Aufbau und Ordner](#wie-ein-spielmodul-aufgebaut-ist) und [gemeinsame Bausteine](#gemeinsame-bausteine-wiederverwenden) nachschlagen. |
| Ein neues Spiel von Grund auf | [Ergebnis und Eingaben festlegen](#ergebnis-und-eingaben-festlegen), anschließend die erste fachliche Regel umsetzen. |
| Eine eigene Punkteformel | [Wertung im Core implementieren](#wertung-im-core-implementieren). Bei direkt eingegebenen Summen entfällt die Formel. |
| Zusätzliche Daten pro Spieler oder Partie | [Datenmodell und EF Core](#datenmodell-und-ef-core). Hier entscheidest du, welche Zusätze du brauchst. |
| Das Spiel in der Auswahl und die erste Seite | [Registrierung und Stammdaten](#registrierung-und-stammdaten) mit [Navigation und Routen](#navigation-und-routen-einrichten) verbinden. |
| Besetzung, Reihenfolge, Farben oder Material | [Vorbereitung und Partiestart](#vorbereitung-und-partiestart) vom Entwurf bis zur Transaktion umsetzen. |
| Pause, Fortschritt oder Rückkehr in die App | [Zeit und Wiederaufnahme](#zeit-und-wiederaufnahme) an den gespeicherten Status anbinden. |
| Ein Eingabefeld mit Vorschau und Speicherung | [XAML, Zeilen-ViewModel und Schreibvorgang](#eine-eingabe-von-der-seite-bis-zur-datenbank-umsetzen) verbinden. |
| Veraltete Eingaben verhindern | [Zeitquelle und Konkurrenzschutz](#zeitquelle-und-konkurrenzschutz-auswählen) passend zur Operation auswählen. |
| Speichern, Platzierungen oder Siegerwahl | [Wertung und Abschluss](#wertung-und-abschluss) für die ganze Partie absichern. |
| Alte Ergebnisse und Datenaustausch | [Korrektur und Transfer](#korrektur-und-transfer) auf die historisch gültigen Werte stützen. |
| Ein bestehendes Modul ergänzen | In der [Klassenübersicht](#welche-klassen-brauche-ich) die betroffene Aktion suchen und die [Prüfungen](#tests-und-abschluss) auswählen. |

**Empfohlene Reihenfolge bei einem neuen Modul.** Beginne mit der Regel,
die dein Spiel besonders macht. Verbinde dann Gruppenauswahl, Vorbereitung
und Start zu einem ersten nutzbaren Ablauf. Ergänze Wertung, Ergebnis,
Korrektur und Transfer. Entwickle und prüfe jeden Ablauf über die beteiligten
Projekte hinweg.

Für die Entwicklungsumgebung gilt [SETUP.md](../SETUP.md). Die
[Dokumentationslandkarte](README.md) führt zu den verbindlichen Vorgaben.
Entscheidungen im Beispiel gelten nur für das dort beschriebene Modul.

## Wie ein Spielmodul aufgebaut ist

Schneide die Arbeit nach der Aktion zu, die du ermöglichen willst. „Eine
Wertung speichern“ umfasst die Eingabe, die Regeln für gültige Werte und
die Speicherung. Diese zusammengehörige Funktion heißt hier **Vertical
Slice**. Ihre Dateien liegen je nach Aufgabe in drei Projekten. Du findest
sie über den gemeinsamen Spielnamen und die konkrete Aktion wieder.

| Wenn du … | beginne in … | dort entscheidest du … |
|---|---|---|
| eine Regel änderst | `BoardgameTracker.Core` | welche Werte zulässig sind und wie sich das Ergebnis berechnet. |
| Daten lädst oder speicherst | `BoardgameTracker.Application` | welche Datensätze du brauchst, wann du den aktuellen Stand prüfst und was gemeinsam gespeichert wird. |
| eine Eingabe oder Seite änderst | `BoardgameTracker.App` | wie die Eingabe dargestellt wird, welche Vorschau erscheint und wann der Benutzer speichern kann. |

### Lesen und Schreiben auseinanderhalten

Beim Öffnen einer Wertung brauchst du den zuletzt gespeicherten Stand.
Beim Speichern musst du wissen, ob er immer noch aktuell ist. Zwischen
beiden Vorgängen kann die Seite minutenlang offen sein.

```mermaid
flowchart TD
    Page["Page und XAML"] -->|Eingabe| VM["ViewModel mit Entwurf"]
    VM -->|Öffnen| Query["Query"]
    Query --> Read["DbContext zum Lesen"]
    Read --> DB[(SQLite)]
    VM -->|Speichern| UseCase["Schreibender Use Case"]
    UseCase --> Write["DbContext der Transaktion"]
    Write --> DB
    UseCase -->|Änderung prüfen und anwenden| Domain["Domain im Core"]
    VM -->|Vorschau berechnen| Formula["Punkteformel im Core"]
    Domain --> Formula
```

Die Pfeile zeigen, wer wen verwendet. Das Ergebnis der Query geht zurück
an das ViewModel. Die Page bindet an dessen Zustand. Der Schreibvorgang
lädt die erforderlichen Entities erneut, lässt die Domain ihre Werte ändern
und speichert über seinen eigenen Kontext. Darum findest du in einer
Entity weder den Aufruf von `SaveChangesAsync` noch eine Referenz auf die
Page. Eine reine Vorschau kommt ganz ohne Datenbankzugriff aus.

### Wo die Dateien liegen

Der folgende Ausschnitt zeigt eine mögliche Ablage für das CATAN-Beispiel.
Die Ordner sind relativ zum jeweiligen Projekt unter `src/` angegeben.
Die Namensbestandteile `Catan` und `Scoring` helfen beim Wechsel zwischen
den Projekten. Übernimm sie sinngemäß für dein Spiel.

```text
BoardgameTracker.Core/Games/Catan/
    CatanGame.cs
    CatanScoring.cs
    GameSessions/
        CatanGameSessionPlayer.cs

BoardgameTracker.Application/Games/Catan/
    GameSessions/
        CatanPreparationQuery.cs
        StartCatanGameSessionUseCase.cs
        CatanSessionQuery.cs
        CatanScoringUseCase.cs
    Persistence/
        CatanConfiguration.cs
        CatanReferenceDataSeeder.cs
    History/Transfer/
        CatanTransferSchema.cs
        CatanTransferPersistence.cs

BoardgameTracker.App/Games/Catan/
    CatanServiceCollectionExtensions.cs
    CatanGameSessionNavigationHandler.cs
    CatanRoutes.cs
    Features/GameSessions/
        Preparation/
        Running/
        Scoring/
            CatanScoringPage.xaml
            CatanScoringPage.xaml.cs
            CatanScoringViewModel.cs
            CatanScoringPlayerViewModel.cs
        Result/
```

`CatanScoringPage.xaml` und `CatanScoringPage.xaml.cs` beschreiben zusammen
eine Page. `CatanScoringViewModel` koordiniert alle Personen der Partie.
`CatanScoringPlayerViewModel` beschreibt eine einzelne bearbeitbare Zeile.
`CatanGameSessionPlayer` ist dagegen der gespeicherte Fachzustand einer
Person in einer konkreten Partie. Diese drei Objekte können gleichzeitig
existieren und zu unterschiedlichen Zeitpunkten verschiedene Werte enthalten.

Für ein einfacheres Spiel können ganze Teile entfallen. Ohne eigene
persistente Daten brauchst du beispielsweise keine eigene Mappingklasse wie
`CatanConfiguration`. Lege neue Dateien zusammen mit dem Ablauf an,
der sie verwendet. Die [Klassenübersicht](#welche-klassen-brauche-ich)
ordnet die Aufgaben den Typen zu.

## Ergebnis und Eingaben festlegen

**Prüfe zuerst, ob ein eigenes Modul nötig ist.** Reichen die bestehenden
Wertungsarten für den Sieg, direkt eingegebene Punkte oder ein gemeinsames
Ergebnis, nutze ein [manuelles Spiel](Games/ManualGames/ARCHITECTURE.md).
Ein eigenes Modul lohnt sich beispielsweise für eine besondere Berechnung,
Materialauswahl oder einen spielabhängigen Ablauf während der Partie.

Lege für dein Spiel fest, was die Gruppe am Ende eingibt, was die App
berechnet und was eine spätere Korrektur noch erklären muss. Nimm eine
typische abgeschlossene Partie als gemeinsamen Bezugspunkt für Datenmodell,
Oberfläche und Tests. Kläre vor allem die folgenden Unterschiede.

| Entscheidung | Auswirkung auf dein Modul | Beispiel CATAN |
|---|---|---|
| Wer hat ein Ergebnis? | Einzelwerte gehören zum Teilnehmer, ein gemeinsames Ergebnis zur Partie. | Jede Person hat eigene Gebäude, Karten und Tafeln. |
| Woher kommen die Punkte? | Speichere direkt erfasste Punkte oder die Rohwerte, aus denen sie sich reproduzieren lassen. | Die App berechnet die Summe aus fünf Angaben. |
| Was entscheidet über den Sieg? | Leite den Sieg nur dann automatisch ab, wenn die erfassten Daten ausreichen. | Wer am Zug war, ist aus den Summen nicht ersichtlich. Die Gruppe bestätigt den Sieg. |
| Was darf vorläufig fehlen? | Entwurf und Abschluss brauchen gegebenenfalls unterschiedliche Prüfungen. | Eine fehlende Kartenzahl ist etwas anderes als null Karten. |
| Was kann sich nach der Partie ändern? | Bewahre die für alte Ergebnisse maßgeblichen Regeln und Auswahlwerte. | Beim Basisspiel ist das Ziel fest. Bei Varianten kann es je Partie abweichen. |

### Beispiel für eine Ergebnisansicht

Wir verwenden [CATAN – Das Spiel](https://www.catan.de/catan-das-spiel)
für drei oder vier Personen ohne Erweiterungen. In der
[deutschen Spielanleitung](https://www.catan.de/sites/default/files/2025-03/4002051684655_CAT_NE_Basis34_Manual_DE_web.pdf)
findest du das Material auf Seite 3 und die Wertung auf den Seiten 9 bis 11.
Die Tafel „Längste Handelsroute“ kennst du vielleicht als „Längste
Handelsstraße“. Im Code heißt sie hier `HasLongestRoad`.

Anna ist am Zug und gewinnt. Zähle für jede Person nur die Gebäude, die
jetzt auf dem Brett stehen. Die Kartenspalte enthält ausschließlich
Siegpunktkarten. Die Gruppe gibt deren Anzahl nach Spielende an.

| Person | Siedlungen | Städte | Siegpunktkarten | Längste Handelsstraße | Größte Rittermacht | Rechnung | Ergebnis |
|---|---:|---:|---:|---|---|---|---|
| Anna | 2 | 3 | 0 | ja | nein | 2 + 6 + 0 + 2 | 10 · Sieg |
| Ben | 3 | 1 | 1 | nein | ja | 3 + 2 + 1 + 2 | 8 |
| Chris | 2 | 2 | 2 | nein | nein | 2 + 4 + 2 | 8 |

Eine Siedlung zählt einen Punkt, eine Stadt zwei, jede Siegpunktkarte einen.
Jede der beiden Tafeln bringt zwei Punkte. Die Gruppe liest die Tafeln am
Tisch ab. Aus der Anzahl gebauter Straßen allein könntest du gar nicht
ermitteln, ob sie eine zusammenhängende Strecke bilden.

**Spielregel und Entscheidung für den Tracker.** Wer im eigenen Zug mindestens
zehn Punkte hat, gewinnt. Die Endstände allein verraten dir nicht, wer gerade
am Zug war. Deshalb bestätigt die Gruppe im Beispiel genau eine siegreiche
Person. Wir speichern nur für sie `Placement = 1`. Die übrigen Plätze bleiben
leer. Ben und Chris benötigen keine erfundene Entscheidung über Platz zwei.
Diese Erfassungsart ist eine Annahme für das CATAN-Modul. Sie legt keine neue
allgemeine Produktregel fest.

### Welche Vorlage passt?

| Aufgabe | Schau hier nach | Was daran für dich interessant ist |
|---|---|---|
| Direkt eingegebene Punkte und spätere Korrektur | [TFM-Wertung](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsScoringUseCase.cs) | Entwurf mit offenen Werten, vollständige Punkte beim Abschluss und eigener Korrekturweg. |
| Kooperatives Ergebnis | [ManualGameSession.cs](../src/BoardgameTracker.Core/Games/ManualGames/ManualGameSession.cs) | Ein gemeinsamer Ausgang kann auf Partieebene gespeichert werden. |
| Eigene Materialauswahl | [TFM-Vorbereitung](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Preparation/TerraformingMarsPreparationViewModel.cs) | Auswahl für die ganze Partie und Auswahl pro Person bleiben getrennt. |
| Laufende Aktionen und Live-Anzeige | [TFM-Architektur](Games/TerraformingMars/ARCHITECTURE.md) | Ein Generationswechsel aus der App oder der Live-Anzeige muss dieselbe fachliche Aktion auslösen. |
| Rohwerte pro Person aufheben | [ArkNovaGameSessionPlayer.cs](../src/BoardgameTracker.Core/Games/ArkNova/GameSessions/ArkNovaGameSessionPlayer.cs) | Der Zusatz kennt den allgemeinen Teilnehmer. Ein eigener Partiezusatz ist dafür entbehrlich. |
| Regeln für die laufende Partie festhalten | [ManualGameSession.cs](../src/BoardgameTracker.Core/Games/ManualGames/ManualGameSession.cs) | Der Snapshot bewahrt den bei Spielbeginn gültigen Wertungsvertrag auch nach einer Einstellungsänderung. |
| Gemeinsamen Fortschritt und individuelle Auswahl kombinieren | [TerraformingMarsGameSession.cs](../src/BoardgameTracker.Core/Games/TerraformingMars/TerraformingMarsGameSession.cs) und [TerraformingMarsGameSessionPlayer.cs](../src/BoardgameTracker.Core/Games/TerraformingMars/TerraformingMarsGameSessionPlayer.cs) | Generationen gehören zur Partie, die Corporation zur jeweiligen Person. |

Wähle die Vorlage pro Aufgabe. Bei CATAN passt für die Rohwerte Arche Nova. Für die Starttransaktion
lohnt sich ein Blick auf Terraforming Mars. Planpool, Corporations und Generationen
spielen bei CATAN keine Rolle.

Halte für dein Modul vor der Umsetzung die offenen Produktentscheidungen fest. Was ist
beim Start Pflicht? Was darf im Entwurf fehlen? Was muss eine alte Partie auch
nach einer Regeländerung noch erklären können? Nutze die [allgemeine Produktspezifikation](PRODUCT_SPEC.md)
und lege die nötigen Ergänzungen unter `docs/Games/<GameName>/` ab.
Die [Coding Guidelines](CODE_GUIDELINES.md) erklären die Namenswahl. Lege in
der Modularchitektur auch das lokale Kürzel fest, für das Beispiel etwa `cat`.

## Gemeinsame Bausteine wiederverwenden

Suche zuerst nach der konkreten Aufgabe. Die Tabelle nennt den Einstieg
in den gemeinsamen Code und die Entscheidung, die bei deinem Spiel bleibt.

| Aufgabe | Vorhandener Baustein | Was dein Modul ergänzt |
|---|---|---|
| Partie beginnen, pausieren oder in die Wertung wechseln | [GameSession.cs](../src/BoardgameTracker.Core/GameSessions/GameSession.cs) und [RunningGameSessionUseCase.cs](../src/BoardgameTracker.Application/GameSessions/RunningGameSessionUseCase.cs) | Eigene Aktionen während der Partie nur bei zusätzlichem Fachzustand, etwa Generationen. |
| Historische Teilnehmerdaten halten | [GameSessionPlayer.cs](../src/BoardgameTracker.Core/GameSessions/GameSessionPlayer.cs) | Nur spielspezifische Eingaben wie die Gebäudezahlen in einen Zusatz auslagern. |
| Farbe und Position je Spiel vorschlagen | [GroupGameDefaults.cs](../src/BoardgameTracker.Application/Groups/GroupGameDefaults.cs) | Festlegen, welche Farben und Reihenfolgen im Spiel zulässig sind. |
| Zeit bereits vor dem Start messen | [PreparationClock.cs](../src/BoardgameTracker.App/Presentation/GameSessions/PreparationClock.cs) | Verfügbarkeit an die Vorbereitung binden, `Draft` beim Start übergeben und nach Erfolg `Complete()` aufrufen. |
| Name und Farbe gemeinsam darstellen | [IPlayerHeader.cs](../src/BoardgameTracker.App/Presentation/GameSessions/IPlayerHeader.cs) | Die Zeile implementiert `IPlayerHeader`. Für die Vorbereitung kann sie über `PreparationActions` die passenden Commands für Verschieben und Farbwahl anbieten. In der laufenden Partie entfallen diese Aktionen. |
| Rangbereiche bilden und Ergebnisse prüfen | [PlacementRules.cs](../src/BoardgameTracker.Core/GameSessions/PlacementRules.cs) | Bei Punkten `CreateScoreBlocks` mit passender Wertungsrichtung verwenden. Bei reiner Siegerwahl passt `ValidateWinners`. Zusätzliche Siegbedingungen prüft das Modul. |
| Zulässige Plätze oder Sieger anbieten | [PlacementSelection.xaml.cs](../src/BoardgameTracker.App/Presentation/Controls/PlacementSelection.xaml.cs) | Die wählbaren Gruppen, Personen und Optionen bereitstellen. Die View übernimmt die Anzeige, der Schreibvorgang die verbindliche Prüfung. |
| Bestätigung oder Auswahl anzeigen | [AppDialogPage.cs](../src/BoardgameTracker.App/Presentation/Controls/AppDialogPage.cs) | Bei `ShowAsync` oder `ChooseAsync` den Besitzer, lokalisierte Beschriftungen und die Konsequenz eines Abbruchs festlegen. |
| Änderungszeit bestimmen | `TimeProvider` in [MauiProgram.cs](../src/BoardgameTracker.App/MauiProgram.cs) | Dem schreibenden Use Case die Zeitquelle über den Konstruktor geben. Historische Zeitpunkte beim Import übernehmen. |

**Beispiel für die Grenze der Wiederverwendung.** `ValidateWinners` kann
die Form einer Siegerwahl prüfen. Ob die markierte Person im CATAN-Beispiel
mindestens zehn Punkte hat, weiß nur das Modul. Deshalb bleibt die allgemeine
Prüfung für alle Spiele nutzbar. Eine neue Punktegrenze erfordert keine
Änderung an `PlacementRules`.

## Wertung im Core implementieren

Wenn dein Spiel Punkte aus Eingaben berechnet, implementiere zuerst diese
Berechnung unter `src/BoardgameTracker.Core/Games/<GameName>/`. Die
Vorschau, der Abschluss und die spätere Ergebnisanzeige sollen dieselbe
Formel verwenden. Halte die Methode unabhängig von MAUI, EF Core und der
aktuellen Auswahl auf dem Bildschirm.

Wähle die Eingaben nach der Spielregel.

- **Unabhängige Einzelwertung.** Übergib nur die Werte einer Person.
  So lässt sich die Vorschau bei der Änderung eines Felds neu berechnen.
- **Vergleich zwischen Personen.** Benötigt ein Bonus etwa die meisten
  erfüllten Aufträge, ermittle ihn aus allen relevanten Zeilen. Eine
  Änderung kann dann auch die Vorschau anderer Personen betreffen.
- **Direkte Punkte oder reine Siegerwahl.** Verwende die entsprechenden
  Ergebnisfelder und prüfe die zulässigen Eingaben. Eine zusätzliche
  Berechnungsklasse entfällt. Gehe direkt zum [Datenmodell](#datenmodell-und-ef-core).
- **Gemeinsames Ergebnis.** Verarbeite Erfolg oder Niederlage einmal für
  die Partie. Das Modul ManualGames zeigt die Trennung von individueller
  und kooperativer Wertung.

### Beispiel für eine Berechnung pro Person

Bei CATAN liest die Gruppe die beiden Tafeln am Tisch ab. Dadurch genügt
für die Vorschau eine einzelne Spielerzeile. Ob zwei Personen dieselbe
Tafel beanspruchen, prüft das Modul [für die ganze Partie](#wertung-und-abschluss).
Die folgende Methode setzt bereits geprüfte Wertebereiche voraus.

```csharp
namespace BoardgameTracker.Core.Games.Catan;

public static class CatanScoring {
    /// <summary>Returns the score once all five entries have been confirmed.</summary>
    public static int? CalculatePoints(int? settlements, int? cities, int? victoryPointCards,
        bool? hasLongestRoad, bool? hasLargestArmy) {
        if (settlements == null || cities == null || victoryPointCards == null ||
            hasLongestRoad == null || hasLargestArmy == null)
            return null;

        int buildingPoints = settlements.Value + 2 * cities.Value;
        int roadPoints = hasLongestRoad.Value ? 2 : 0;
        int armyPoints = hasLargestArmy.Value ? 2 : 0;
        return buildingPoints + victoryPointCards.Value + roadPoints + armyPoints;
    }
}
```

Warum `bool?` bei einer Tafel, die Anna entweder hat oder nicht hat?
Beim Öffnen des Entwurfs steht noch keine Antwort fest. `false` ist die
bestätigte Antwort „nein“. `null` bedeutet „noch nicht geprüft“. Die
frühe Rückgabe verhindert, dass aus einer unvollständigen Eingabe eine
scheinbar fertige Punktzahl wird. Erst dahinter haben alle fünf Werte ein
`.Value`. Der Ausdruck `bedingung ? 2 : 0` wählt den passenden Bonus.

### Die Formel mit Beispieldaten absichern

Lege die Tests für deine Regeln unter
`tests/BoardgameTracker.Core.Tests/Games/<GameName>/` ab. Verwende von Hand
berechnete Erwartungen. Decke mindestens die für dein Spiel relevanten
Unterschiede zwischen vollständiger Eingabe, fehlender Angabe und echtem
Nullwert ab. Ein CATAN-Test für die oben gezeigten Zeilen könnte so aussehen.

```csharp
using BoardgameTracker.Core.Games.Catan;
using Xunit;

namespace BoardgameTracker.Core.Tests.Games.Catan;

public sealed class CatanScoringTests {
    [Theory(DisplayName = "Counts buildings, victory point cards and awards")]
    [InlineData(2, 3, 0, true, false, 10)]
    [InlineData(3, 1, 1, false, true, 8)]
    [InlineData(2, 2, 2, false, false, 8)]
    public void CountPoints(int settlements, int cities, int cards, bool road, bool army, int expected) {
        int? points = CatanScoring.CalculatePoints(settlements, cities, cards, road, army);

        Assert.Equal<int?>(expected, points);
    }

    [Fact(DisplayName = "An unanswered award keeps the score incomplete")]
    public void LeaveScoreOpen() {
        int? points = CatanScoring.CalculatePoints(2, 3, 0, true, null);

        Assert.Null(points);
    }
}
```

Wähle weitere Fälle nach den Fehlern, die bei deiner Eingabe tatsächlich
möglich sind. Bei CATAN dürfen beide Tafeln derselben Person gehören. Ein
Fall mit beiden Boni würde ein versehentliches `else if` aufdecken.

**Die richtige Stelle für den Test.** Beim Ausbau einer Siedlung zur Stadt
steigt die Summe nur um einen Punkt. Aus drei Siedlungen und zwei Städten
werden zwei Siedlungen und drei Städte, also acht statt sieben Punkte.
Erfasst dein Modul nur Endbestände, genügen diese Zahlen als Fälle für die
Formel. Bietest du einen Ausbau-Button an, prüfe zusätzlich dessen Aktion.
Wenn sie nur die Stadtzahl erhöht, erhält die Formel drei Siedlungen und
drei Städte und berechnet dafür korrekterweise neun Punkte. Die Korrektur
gehört dann in die Übernahme der Eingaben.

Nach der Einrichtung gemäß [SETUP.md](../SETUP.md) startest du die Core-Tests deines Spiels zusammen mit den übrigen Core-Tests im Repository-Stamm.

```shell
dotnet test --project tests/BoardgameTracker.Core.Tests --no-restore
```

## Datenmodell und EF Core

Lege für jede dauerhaft benötigte Angabe genau einen Speicherort fest.
Entscheide separat, ob dein Modul einen Zusatz für die Partie und ob es
einen Zusatz pro Teilnehmer benötigt. Beides kann unabhängig voneinander
vorkommen.

| Was über die allgemeinen Felder hinaus verbleibt | Welche Typen du ergänzt |
|---|---|
| Keine weiteren Daten | Verwende die gemeinsamen Entities. Für das bloße Vorhandensein eines Moduls brauchst du keine leere Tabelle. |
| Individuelle Auswahl oder Rohwerte | `<GameName>GameSessionPlayer` mit Navigation `SessionPlayer`. So würde CATAN Gebäude und Tafeln speichern. |
| Gemeinsamer Regelstand oder Fortschritt | `<GameName>GameSession` mit Navigation `GameSession`. Ein Punktelimit für die ganze Partie gehört hierher. |
| Beide Arten | Kombiniere beide Zusätze wie bei Terraforming Mars. Verknüpfe die Teilnehmerdaten weiterhin mit dem allgemeinen Teilnehmer. |

### Wo gehört der Wert hin?

Frage bei jedem Wert, **für welche Kombination von Identitäten er gilt und wie
lange er erhalten bleiben muss**.

| Wert | Ort | Warum? |
|---|---|---|
| Name | `Player` | Dieselbe Person kann in mehreren Gruppen spielen. |
| Bearbeitbare Ausgangsposition | `GroupPlayer.DefaultOrder` | Die Gruppe kann eine Grundreihenfolge festlegen. |
| Vorgeschlagene Farbe und Reihenfolge | `GroupGamePlayerDefaults` | Dieselbe Gruppe kann pro Spiel andere Vorgaben verwenden. |
| Gerade in der Vorbereitung gewählte Farbe | Spielerzeile des Entwurfs | Abbrechen soll die gespeicherte Vorgabe unberührt lassen. |
| Tatsächliche Farbe, Startposition und Platz | `GameSessionPlayer` | Sie gehören zu dieser konkreten Partie. |
| Gebäude, Siegpunktkarten und Tafeln | `CatanGameSessionPlayer` | Sie erklären das Ergebnis dieser Person und können korrigiert werden. |

`GameSessionPlayer.Points` enthält **direkt erfasste** Einzelpunkte. Bei
CATAN bleibt es leer. Die Anzeige berechnet Annas zehn Punkte mit der
Methode `CatanScoring.CalculatePoints`. Ein zweiter gespeicherter Punktestand könnte nach einer
Korrektur von den Rohwerten abweichen.

### Variable Regeln historisch erhalten

Bei einem wählbaren Punkteziel liegt die Auswahl zunächst im Entwurf.
Übernimm den gültigen Wert beim Start in den Partiezusatz. Die Punktesumme
pro Person wird weiterhin gleich berechnet. Nur die Siegprüfung muss das
gespeicherte Ziel berücksichtigen. Verwende es auch bei einer Korrektur,
selbst wenn die Voreinstellung inzwischen geändert wurde. Kläre vor einer
solchen Erweiterung, wie der bisherige Regelstand für vorhandene Partien
und ältere Transferdateien ermittelt werden kann.

### Was braucht eine eigene Identität?

Eine Anzahl ist ein Wert. Ein auswählbarer Spielplan, der umbenannt oder
archiviert werden kann und in der Historie referenziert bleibt, hat eine eigene
Identität. Vergleiche die typisierten Plan- und Corporation-IDs im
[TFM-Datenmodell](Games/TerraformingMars/DATA_MODEL.md). Der Teilnehmerzusatz
selbst ist bereits durch `(GameSessionId, PlayerId)` eindeutig bestimmt.

### Wie kommt die Beziehung in die Datenbank?

1. Konfiguriere die Beziehung vom Zusatz zur allgemeinen Entity. Die Navigation `SessionPlayer` führt zum
   allgemeinen Teilnehmer. Bei einem Partiezusatz hieße die entsprechende
   Navigation `GameSession`. Der allgemeine Typ kennt die Spielmodule nicht.
2. Verfolge in [TerraformingMarsConfiguration.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/Persistence/TerraformingMarsConfiguration.cs) das Mapping vom Zusatz zum
   Teilnehmer. Der zusammengesetzte Primärschlüssel ist zugleich Fremdschlüssel.
   Ein zweiter Zusatz für denselben Teilnehmer scheitert am Primärschlüssel.
   Der Fremdschlüssel verhindert einen Zusatz ohne Teilnehmer. **Ein Teilnehmer
   ohne Zusatz wäre trotzdem möglich.** Wenn dein Modul pro Teilnehmer einen Zusatz braucht,
   prüfe beim Start und beim Import, ob beide Mengen übereinstimmen.
3. Sieh in [BoardgameTrackerDbContext.cs](../src/BoardgameTracker.Application/Persistence/BoardgameTrackerDbContext.cs) nach, wie `ApplyConfigurationsFromAssembly` die Konfigurationen
   findet. Ein Beispiel für modulinterne DbSets liefert [BoardgameTrackerDbContext.ArkNova.cs](../src/BoardgameTracker.Application/Games/ArkNova/Persistence/BoardgameTrackerDbContext.ArkNova.cs). Die technische
   Aufteilung des DbContext per `partial` ist in der [Architektur](ARCHITECTURE.md#partial-type-ausnahme)
   erklärt.
4. Kläre vor einer Schemaänderung den Umgang mit vorhandenen Installationen
   gemäß [SETUP.md](../SETUP.md#verbindliche-entscheidung-bei-jeder-schemaänderung).
   Ein Seeder kann feste Spielmetadaten ergänzen. Die Übernahme vorhandener
   Tabellen und Werte ist eine eigene Aufgabe.

**Prüfung der Zuordnung.** Lade eine gespeicherte Partie in einem frischen
DbContext. Vergleiche die erwarteten IDs und Zusatzdaten pro Person. Eine
korrekte Anzahl von Datensätzen allein belegt noch keine korrekte Zuordnung.

### Ein Teilnehmer vom Konstruktor bis zur SQL-Beziehung

Öffne [ArkNovaGameSessionPlayer.cs](../src/BoardgameTracker.Core/Games/ArkNova/GameSessions/ArkNovaGameSessionPlayer.cs) und suche `Identity`, die Konstruktoren und die Eigenschaft
`SessionPlayer`. Anna kann in zwei Partien mitspielen. Ihre `PlayerId` ist
beide Male gleich. Erst die Kombination mit der `GameSessionId` sagt, welche
Gebäudezahlen du ändern willst. Die überschriebene `Identity` liefert diesen
zusammengesetzten Wert für die Objektgleichheit, sobald beide IDs vorliegen.
Welche Spalten die Datenbank als Schlüssel verwendet, legst du zusätzlich
im EF-Mapping fest.

Beim normalen Start hast du bereits einen `GameSessionPlayer`. Der Konstruktor
des Zusatzes kann die beiden IDs übernehmen und die Navigation auf genau
dieses Objekt setzen. So lässt sich `catanSessionPlayer.SessionPlayer.Color`
bereits vor dem Speichern lesen. Beim Materialisieren aus der Datenbank baut
EF die Beziehung anhand der gemappten Schlüssel und des geladenen Graphen auf.
Ein `= null!;` an einer Navigation unterdrückt lediglich die Compilerwarnung
über die fehlende Initialisierung. Es löst keine Abfrage aus.

Das Mapping aus [TerraformingMarsConfiguration.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/Persistence/TerraformingMarsConfiguration.cs) lässt sich für den CATAN-Zusatz so übertragen.

```csharp
public void Configure(EntityTypeBuilder<CatanGameSessionPlayer> builder) {
    builder.ToTable("CatanGameSessionPlayers");
    builder.HasKey(catanSessionPlayer => new {
        catanSessionPlayer.GameSessionId,
        catanSessionPlayer.PlayerId
    });
    builder.HasOne(catanSessionPlayer => catanSessionPlayer.SessionPlayer).WithOne()
        .HasForeignKey<CatanGameSessionPlayer>(catanSessionPlayer => new {
            catanSessionPlayer.GameSessionId,
            catanSessionPlayer.PlayerId
        })
        .OnDelete(DeleteBehavior.Cascade);
    builder.Navigation(catanSessionPlayer => catanSessionPlayer.SessionPlayer).AutoInclude();
}
```

Lies `HasOne` vom Zusatz aus. Er verweist auf einen allgemeinen Teilnehmer.
`WithOne()` ohne Argument lässt die Rücknavigation am allgemeinen Teilnehmer
weg. Der Typparameter von `HasForeignKey` gibt an, auf welcher Seite die
Fremdschlüsselspalten stehen. Bei `Cascade` folgt der Zusatz dem Löschen des
Teilnehmers. Löscht man nur den Zusatz, wird dadurch kein Teilnehmer gelöscht.

Genau diese Richtung ist auch beim Laden wichtig. Eine normale Abfrage der
CATAN-Zusätze lädt durch `AutoInclude` den jeweils zugehörigen
`SessionPlayer` mit. Eine Abfrage aller allgemeinen `GameSessionPlayer` kennt
den Weg zu den Siedlungszahlen weiterhin nicht. Würde der gemeinsame Typ für jedes
Spiel eine eigene Rücknavigation erhalten, sähe auch die TFM-Wertung beim
Programmieren die Eigenschaften aller anderen Spiele.

### Was muss die Query wirklich laden?

Definiere die Rückgabe für jeden Leseweg. Eine Statusabfrage braucht
keine Spielerliste. Für ein Ergebnis müssen dagegen alle Daten vorliegen,
die zur Berechnung und Anzeige verwendet werden. Die private Methode
`LoadAsync` in [ArkNovaSessionQuery.cs](../src/BoardgameTracker.Application/Games/ArkNova/GameSessions/ArkNovaSessionQuery.cs) zeigt das für ein Spiel ohne eigenen Partiezusatz.

1. Die äußere Abfrage grenzt die Partie über ID und Spielschlüssel ein.
   Wenn der Aufrufer einen Status verlangt, wird auch dieser gefiltert.
   Nach `IgnoreAutoIncludes()` werden Gruppe und Spiel gezielt einbezogen.
2. `Count` zählt die allgemeinen Teilnehmer. `Players` holt die
   spielspezifischen Zusätze zur selben Partie. Über `SessionPlayer` und
   anschließend `Player` stehen Startposition und Name zur Verfügung.
   `ThenInclude` geht dabei von der zuletzt eingebundenen Navigation weiter.
3. Wurde keine passende Partie gefunden, kann der Aufrufer auf `null`
   reagieren. Bei drei allgemeinen Teilnehmern und zwei Zusätzen liegt
   dagegen eine unvollständige Partie vor. Die Methode bricht ab. Eine
   verkürzte Liste würde beim Werten womöglich einen Sieger ohne Chris
   ermitteln.

Unterscheide in deinen Tests eine fremde Partie-ID von einer passenden
Partie mit fehlenden Pflichtdaten. Verwende einen frischen Kontext.
Bereits verfolgte Objekte könnten sonst durch die automatische Verknüpfung
von EF eine fehlende Ladeanweisung verdecken.

## Registrierung und Stammdaten

Lege einen öffentlichen Registrierungseinstieg für dein Spiel an.
Er verbindet die Modulklassen mit den gemeinsamen Diensten. Das Anlegen
der Spielzeile, die Auflösung des Handlers und die Registrierung der
Routen sind drei verschiedene Aufgaben.

1. Wähle eine stabile technische Identität, im Beispiel `Game.Key = "catan"`.
   Anzeigename, kompaktes `BadgeText`, Spielergrenzen und das lokale Kürzel
   haben andere Aufgaben. Eine Übersetzung darf den gespeicherten Key nicht ändern.
2. Ergänze in [MauiProgram.cs](../src/BoardgameTracker.App/MauiProgram.cs) den Aufruf für dein Modul neben `AddTerraformingMars()`. Als Vorlage dient
   [TerraformingMarsServiceCollectionExtensions.cs](../src/BoardgameTracker.App/Games/TerraformingMars/TerraformingMarsServiceCollectionExtensions.cs). Registriere die Bausteine, sobald
   dein jeweiliger Ablauf sie benötigt.
3. Implementiere `IDatabaseInitializationStep` wie in [TerraformingMarsReferenceDataSeeder.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/Persistence/TerraformingMarsReferenceDataSeeder.cs).
   Suche über den Key, lege fehlende Stammdaten an und gleiche bestehende
   Metadaten ab. Die `Game.Id` bleibt über mehrere Starts hinweg stabil.
4. Registriere Handler und Seiten des Moduls zusammen mit den benötigten
   Queries und Use Cases. Der Abschnitt [Navigation](#navigation-und-routen-einrichten)
   beschreibt den Weg vom gewählten Spiel bis zur Page.

Ordne jede Klasse dem Projekt zu, das ihre Aufgabe übernimmt.

| Ort unter `src/` | Beispiel für CATAN |
|---|---|
| `BoardgameTracker.Core/Games/Catan/` | Gebäudezahlen prüfen und Gesamtpunkte berechnen |
| `BoardgameTracker.Application/Games/Catan/` | Die Partie mit ihren Wertungsdaten laden und einen Entwurf speichern |
| `BoardgameTracker.App/Games/Catan/` | Eingabefelder, Punktvorschau, Navigation und Registrierung |

Die [Modulgrenzen](ARCHITECTURE.md#3-spielmodule-als-harte-grenze) erklären,
warum der Host `AddCatan()` kennen darf, die allgemeine Gruppenverwaltung
aber keinen Sonderfall für Siedlungen benötigt. Direkte Abhängigkeiten zwischen Spielen würden ihre unabhängige
Weiterentwicklung erschweren.

### Was bei der Registrierung tatsächlich passiert

In [TerraformingMarsServiceCollectionExtensions.cs](../src/BoardgameTracker.App/Games/TerraformingMars/TerraformingMarsServiceCollectionExtensions.cs) gibt es drei Registrierungen des Handlers. Jede
beschreibt, **unter welchem Typ** ein Aufrufer den Dienst anfordern kann.
Hier ein Ausschnitt für CATAN mit der Kette von der
Vorbereitungsseite bis zu ihren Anwendungsdiensten.

```csharp
public static IServiceCollection AddCatan(this IServiceCollection services) {
    services.AddSingleton<IDatabaseInitializationStep, CatanReferenceDataSeeder>();

    services.AddTransient<IGameSessionNavigationHandler, CatanGameSessionNavigationHandler>();
    services.AddTransient<IGameSessionResumeHandler, CatanGameSessionNavigationHandler>();

    services.AddTransient<CatanSessionQuery>();
    services.AddTransient<CatanPreparationQuery>();
    services.AddTransient<StartCatanGameSessionUseCase>();
    services.AddTransient<CatanPreparationViewModel>();
    services.AddTransient<CatanPreparationPage>();

    CatanRoutes.Register();
    return services;
}
```

`this IServiceCollection services` macht die statische Methode zur
Erweiterungsmethode. In `MauiProgram` liest sich der Aufruf daher wie
`builder.Services.AddCatan()`. Der Ausschnitt setzt die gemeinsamen
Dienste des Hosts voraus. Ergänze für den vollständigen Ablauf die übrigen
Page/ViewModel-Paare, die Wertungsdienste, gegebenenfalls Farbregeln und beide Transferverträge
aus der Klassenübersicht.

Welche Registrierung du brauchst, hängt vom jeweiligen Aufrufer ab.

1. Beim App-Start braucht die Initialisierung die registrierten
   `IDatabaseInitializationStep`-Implementierungen. Ein Singleton wird vom
   Dienstanbieter wiederverwendet. Der Seeder erhält den jeweiligen DbContext
   beim Aufruf von `ExecuteAsync`. Er hält keinen Kontext für die Lebensdauer
   der App fest.
2. Wenn die Spielauswahl ihre Handler anfordert, zählt die Registrierung
   unter `IGameSessionNavigationHandler`. Die zweite Registrierung macht
   denselben Klassentyp für den Wiederaufnahmeweg auffindbar. `AddTransient`
   erzeugt bei jeder Auflösung eine neue Instanz. Ein Feld im ersten Handler
   wäre daher kein verlässlicher Ort, um Daten für den zweiten zu speichern.
3. Fordert eine Modulseite den konkreten Handler für `OpenCorrectionAsync`
   an, ergänze wie bei TFM
   `services.AddTransient<CatanGameSessionNavigationHandler>();`.
   Wer ausschließlich die Interfaces anfordert, braucht diese zusätzliche
   Zeile nicht. Umgekehrt macht die Registrierung nur unter dem Klassennamen
   den Handler für die beiden Sammlungen unsichtbar.
4. Bei einer Page mit Konstruktorparameter `CatanPreparationViewModel`
   muss auch dessen Konstruktor auflösbar sein. Verfolge beispielsweise
   die Abhängigkeit von der Query bis zur gemeinsamen DbContext-Factory.
   Ein Fehler beim Erstellen der Page kann also durch einen fehlenden Dienst
   mehrere Konstruktoren tiefer entstehen.

`Routing.RegisterRoute` beantwortet die Frage „Welcher Seitentyp gehört zu
diesem Namen?“. Die Dienstregistrierung beantwortet „Wie bekomme ich die
Objekte für seine Konstruktorparameter?“. Prüfe beide getrennt. Im Beispiel
wird die Route schon beim Einrichten des Moduls angemeldet. Die Vorbereitung
einer konkreten Gruppe zu laden wäre dort viel zu früh.

### Stammdaten bei vorhandenen Installationen erhalten

In [TerraformingMarsReferenceDataSeeder.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/Persistence/TerraformingMarsReferenceDataSeeder.cs) entsteht beim ersten Durchlauf ein
`Game`. Beim zweiten Durchlauf lädt die Query den Datensatz mit `AsTracking`.
EF erfasst dadurch Änderungen über `SetMetadata`. Teste in einer Testdatenbank einen
abweichenden Anzeigenamen bei gleichem Key. Nach dem Abgleich muss die alte
Gruppenzuordnung weiter auf dieselbe Spiel-ID zeigen. Eine Suche nach dem
Anzeigenamen hätte hier leicht ein zweites Spiel erzeugt.

Die anschließenden Listen von Plan- und Corporation-IDs erklären den Rest
dieses konkreten Seeders. Er ermittelt fehlendes Material, bevor er es
hinzufügt. Für CATAN endet die Arbeit nach dem Abgleich der Spielmetadaten
und deren Speicherung. Teste den ersten Einstieg mit einer zugeordneten Gruppe.
Das Vorhandensein eines Spiels und seine Zuordnung zu einer Gruppe sind zwei
getrennte Voraussetzungen.

## Navigation und Routen einrichten

Implementiere im App-Modul den Handler für dein Spiel. Registriere ihn
sowohl für das normale Öffnen als auch für die Wiederaufnahme. Lege für
jedes Ziel fest, welche ID die Seite braucht und wohin „Zurück“ führen
soll. Die gemeinsame Shell kann damit auch ein neues Spiel öffnen, ohne
dessen Seiten oder Regeln zu kennen.

### Was ist ein GameSessionNavigationHandler?

Beim Antippen der „Freitagsrunde“ in Terraforming Mars kennt die
Gruppenliste die ausgewählte Gruppe. Sie kann aber auch eine Gruppe für
Arche Nova öffnen. Woher soll sie wissen, welche Vorbereitungsseite passt?
Der Handler ist das Objekt des jeweiligen Spielmoduls, das diese Entscheidung
übernimmt und die Navigation anstößt. Die Gruppenliste kennt nur den gemeinsamen
Vertrag [IGameSessionNavigationHandler.cs](../src/BoardgameTracker.App/Navigation/IGameSessionNavigationHandler.cs).

Drei Fragen helfen beim Lesen von [TerraformingMarsGameSessionNavigationHandler.cs](../src/BoardgameTracker.App/Games/TerraformingMars/TerraformingMarsGameSessionNavigationHandler.cs).

| Frage | Methode | Welche Information liegt bereits vor? |
|---|---|---|
| Ist dieses Modul zuständig? | `CanHandle(gameKey)` | Technischer Spielschlüssel. Bei TFM genügt der Vergleich mit dem festen Key. |
| Was öffne ich für diese Gruppe? | `OpenGroupAsync(gameKey, groupId, openGameSession)` | Gruppe und eventuell eine bereits gefundene offene Partie mit Status. |
| Was öffne ich für diese konkrete Partie? | `OpenGameSessionAsync(gameSessionId, fromPreparation)` | Die Partie ist bekannt. Den aktuellen Status holt der Handler per Query. |

`CanHandle` wird schon bei der Spielauswahl gebraucht. [GamesViewModel.cs](../src/BoardgameTracker.App/Features/Games/ListGames/GamesViewModel.cs) sucht für
jede Zeile mit `SingleOrDefault` den passenden Handler. Kein Treffer ergibt
eine Zeile mit `CanOpen == false`. Zwei Treffer sind ebenfalls ein Fehler,
denn `SingleOrDefault` erlaubt höchstens einen Treffer. Prüfe deshalb zuerst
den gespeicherten Key und die Registrierungen, wenn dein Spiel zwar vorhanden
ist, sich aber nicht öffnen lässt.

### Vom Gruppentipp zur richtigen Seite

1. In [GroupListViewModel.cs](../src/BoardgameTracker.App/Features/Groups/ListGroups/GroupListViewModel.cs) übergibt `OpenGroupAsync`
   `SelectedGameKey` und `group.Id`. Die Zeile kann eine offene Partie
   anzeigen. Ihre Anzeige könnte seit dem Laden bereits veraltet sein.
2. `OpenGroupAsync` in [ShellNavigationService.cs](../src/BoardgameTracker.App/Navigation/ShellNavigationService.cs) wählt den Handler. Der Dienst bekommt über den
   Konstruktor ein `IEnumerable<IGameSessionNavigationHandler>`. Das ist die
   Menge der für diesen Vertrag registrierten Implementierungen. `Single`
   sucht genau einen Treffer. Der Dienst fragt anschließend über
   `FindLatestOpenGameSessionForAssignedGroupAsync` noch einmal nach.
3. Ohne offene Partie kommt im Modul `openGameSession == null` an. Der TFM-Handler
   prüft den Spielschlüssel und übergibt der Shell das Ziel
   `TerraformingMarsPreparationPage` sowie Spielschlüssel und Gruppen-ID.
   Zu diesem Zeitpunkt existiert noch keine neue Partie. Es gibt also auch
   keine neue `GameSessionId`, die du übergeben könntest.
4. In [TerraformingMarsPreparationPage.xaml.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Preparation/TerraformingMarsPreparationPage.xaml.cs) nimmt `ApplyQueryAttributes` die
   beiden Parameter entgegen. `OnAppearing` übergibt sie anschließend an
   `LoadAsync` des ViewModels.

Existiert bereits eine offene Partie, erhält dein Handler deren ID und
Status. Prüfe, ob sie zum Spiel gehört und ihr Status zulässig ist. Entscheide
anschließend über das Ziel. Bei mehrstufiger Wertung kann dein Modul im
Status `Scoring` zusätzlich den zuletzt gespeicherten Schritt ermitteln.

| Letzte Aktion | Offene Partie beim Gruppentipp | Ziel |
|---|---|---|
| Gestartet | ID mit `Running` | Laufende Partie |
| Wertung begonnen | Dieselbe ID mit `Scoring` | Wertung fortsetzen |
| Abgeschlossen, seither keine neue Partie | `null` | Neue Vorbereitung mit Zugriff auf das letzte Ergebnis |

Rufe dieselbe abgeschlossene Partie
über ihre ID in der Historie auf. Jetzt ist das Ziel die Ergebnisansicht.
Der Unterschied liegt in der Frage des Aufrufers. „Was spiele ich mit dieser
Gruppe?“ und „Wie ist diese konkrete Partie ausgegangen?“ brauchen selbst
bei identischer Datenbank unterschiedliche Antworten.

### Wie eine Route zu einer Page wird

Eine Route ist der Name, unter dem die Shell ein Ziel findet. Ein Spielschlüssel
identifiziert dagegen ein Spiel in den gespeicherten Daten. Eine Partie-ID
bezeichnet genau eine Partie. Zwei CATAN-Partien mit verschiedenen IDs
können dieselbe Route verwenden. Erst der Parameter bestimmt, welche Runde
auf der Seite erscheint.

Das Vorbild ist [TerraformingMarsRoutes.cs](../src/BoardgameTracker.App/Games/TerraformingMars/TerraformingMarsRoutes.cs). `Register` legt die Zuordnung zwischen Namen und Seitentypen
beim Einrichten des Moduls an. Für CATAN sähe der Kern so aus. Registriere in deinem Modul nur Ziele, die es dort tatsächlich gibt.

```csharp
public static class CatanRoutes {
    public static void Register() {
        Routing.RegisterRoute(nameof(CatanPreparationPage), typeof(CatanPreparationPage));
        Routing.RegisterRoute(nameof(CatanRunningPage), typeof(CatanRunningPage));
        Routing.RegisterRoute(nameof(CatanScoringPage), typeof(CatanScoringPage));
        Routing.RegisterRoute(nameof(CatanResultPage), typeof(CatanResultPage));
    }
}
```

`nameof(CatanRunningPage)` ergibt die Zeichenfolge
`"CatanRunningPage"`. `typeof(CatanRunningPage)` liefert den Typ,
aus dem die Seite erstellt werden kann. Beide Ausdrücke beziehen sich auf
dieselbe C#-Deklaration. Bei einer Umbenennung findet die IDE die Verwendungen.
`nameof` enthält keinen Namespace. Zwei Klassen namens `RunningPage` in
unterschiedlichen Modulen würden also denselben Routennamen liefern.

Die Registrierung geschieht einmal. Welche Route zu einem Zeitpunkt passt,
entscheidet das Modul bei jedem Öffnen neu. Vergleiche `GetSessionRoute` im
TFM-Handler mit dieser Übertragung.

```csharp
private static string GetSessionRoute(GameSessionStatus status)
    => status switch {
        GameSessionStatus.Running => nameof(CatanRunningPage),
        GameSessionStatus.Scoring => nameof(CatanScoringPage),
        GameSessionStatus.Completed => nameof(CatanResultPage),
        _ => throw new InvalidOperationException($"Unsupported game session status '{status}'.")
    };
```

Warum fehlt die Vorbereitung im `switch`? Sie liegt vor dem Anlegen der Partie.
Warum fehlt die Korrektur? Eine abgeschlossene Partie bleibt bei der Bearbeitung
abgeschlossen. Der Benutzer entscheidet in der Ergebnisansicht ausdrücklich,
ob er sie ändern will. Ein normaler Aufruf mit `Completed` muss zunächst das
Ergebnis zeigen.

### Welche Daten gehen über die Route?

Vergleiche [NavigationParameters.cs](../src/BoardgameTracker.App/Navigation/NavigationParameters.cs) und den Empfänger im Code-Behind. So sieht der Zweig für
eine neue Vorbereitung im Beispiel aus.

```csharp
await Shell.Current.GoToAsync(nameof(CatanPreparationPage), false,
    new ShellNavigationQueryParameters {
        [NavigationParameters.GameKey] = gameKey,
        [NavigationParameters.GroupId] = groupId
    });
```

`false` schaltet bei diesem Aufruf die Navigationsanimation aus. Die Werte im
Parameterobjekt werden typisiert übergeben. `GroupId` bleibt ein `Guid`.
Würdest du hier `groupId.ToString()` einsetzen, träfe die Typprüfung
`group is Guid id` beim Empfänger nicht mehr zu. Der Routenname könnte
trotzdem völlig korrekt sein.

| Aufruf im TFM-Beispiel | Was die Zielseite erfährt | Was du beim Nachbauen beachten solltest |
|---|---|---|
| Neue Vorbereitung | `GameKey` und `GroupId` | Die Seite implementiert `IQueryAttributable`. Der Konstruktor erhält die Dienste, die Parameter kommen separat. |
| Laufende Partie oder Wertung | `GameSessionId` | Lade den zugehörigen Stand. Die Seite muss auch nach einem Neustart ohne vorheriges ViewModel funktionieren. |
| Bestehende Partie über `NavigateToGameSessionAsync` | `GameSessionId` und `ResultIsHistorical` | Der Handler setzt das Kennzeichen anhand von `Completed`. Prüfe bei weiteren Einstiegspunkten, welche Parameter dort tatsächlich gesetzt werden. |
| `OpenCorrectionAsync` | `GameSessionId` und das modulinterne `CorrectionParameter` mit Wert `true` | Die Wertungsseite bekommt einen Bearbeitungsmodus. Die normale Wertung darf keine abgeschlossene Partie versehentlich überschreiben. |

Achte auf den Unterschied zwischen `ApplyQueryAttributes` und `OnAppearing`.
Ersteres nimmt die Parameter an. Letzteres kann für dieselbe Seite mehrfach
laufen. In der TFM-Vorbereitung verhindert `AppDialogPage.IsOpen(this)`
beim Schließen des eigenen Dialogs ein Neuladen, das bisherige Eingaben
ersetzen könnte. Schütze den lokalen Entwurf deiner Seite an derselben
Stelle, wenn sie nach der Rückkehr aus einer Auswahl erneut erscheint.

### Rückweg und Wiederaufnahme pro Einstieg festlegen

**Neue Partie starten.** In TFM übernimmt `OnStartClicked` den Übergang.
Das ViewModel liefert nach dem Speichern die ID. Erst dann wählt die Page
die Live-Partie, merkt sich über `CaptureGameSessionCaller(useRoot: true)`
den Rückweg und über `RememberGameSession` das Wiederaufnahmeziel. Sie öffnet
die Running-Route direkt. Dieser Übergang läuft also außerhalb von `OpenGroupAsync`.

**Letztes Ergebnis aus der Vorbereitung ansehen.** `OpenLastGameSessionAsync` reicht
`fromPreparation: true` weiter. Damit ist dieser besondere Leseweg gemeint.
Der TFM-Handler verlangt `Completed`. [AppShell.xaml.cs](../src/BoardgameTracker.App/AppShell.xaml.cs) prüft in
`OpenGameSessionPageAsync` unter anderem, ob die aktuelle Seite eine
`IPreparationPage` mit `HasDraft` ist. Die Shell öffnet das Ergebnis im
Historienbereich. Im inaktiven Spielbereich bleibt die Vorbereitung erhalten.
Wenn der Benutzer zum Spielen zurückkehrt, müssen seine gewählten Farben,
die Reihenfolge und der laufende Zeitentwurf erhalten sein.

**App neu starten.** [App.xaml.cs](../src/BoardgameTracker.App/App.xaml.cs) prüft das Ergebnis der Startabfrage. Enthält
`startup.Resume` eine offene Partie, sucht die App über den zweiten Vertrag
[IGameSessionResumeHandler.cs](../src/BoardgameTracker.App/Navigation/IGameSessionResumeHandler.cs) einen zuständigen Handler. `ResumeAsync` erhält die konkrete `AppShell`.
TFM ruft `NavigateToGroupsForGameAsync` mit Spielschlüssel, Zielroute, Parametern
und Wiederaufnahme-ID auf. Damit wird auch der umgebende Gruppenbereich
aufgebaut. Prüfe neben der sichtbaren Wertungsseite, wohin „Zurück“ führt.
Ein Wechsel der laufenden App aus dem Hintergrund löst einen anderen Ablauf
aus. Er ersetzt diesen Test mit neuem Prozess nicht.

**Ergebnis korrigieren.** `OpenCorrectionAsync` und `ReturnFromCorrectionAsync`
gehören zur konkreten TFM-Klasse. Die Rückkehr über `..` führt zur
aufrufenden Seite. Auch `ContinueAsync` ist ein Modulhelfer. Er bestimmt
das Ziel anhand des aktuell gespeicherten Status. Solche Methoden erscheinen
nicht automatisch im gemeinsamen Interface. Prüfe vor einer Erweiterung,
welcher Aufrufer außerhalb deines Spiels diese Funktion tatsächlich benötigt.

**Integrationsprüfung.** Zwei zugeordnete Gruppen ohne offene Partie
führen zur selben Vorbereitungsroute mit unterschiedlichen Gruppen-IDs.
Eine Gruppe mit offener Partie führt zur passenden Partieseite. Wenn eine
Seite fehlt oder der Status unbekannt ist, darf dein Handler keinen neuen
Start anbieten, der eine vorhandene Partie verdeckt.

## Vorbereitung und Partiestart

Lade über eine Preparation-Query die aktuelle Spielzuordnung, die
Gruppenmitglieder und die für dein Spiel benötigten Vorgaben. Übernimm
nur veränderliche Eingaben in den lokalen Entwurf. Definiere dann einen
Startauftrag, der genau die gewählten Werte in den Schreibvorgang übergibt.

### Geladene Personen und bearbeitbare Eingaben trennen

Ein Beispiel für diese Aufteilung liefern [TerraformingMarsPreparationQuery.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsPreparationQuery.cs),
[TerraformingMarsPreparationViewModel.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Preparation/TerraformingMarsPreparationViewModel.cs) und [TerraformingMarsPreparationPlayerViewModel.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/TerraformingMarsPreparationPlayerViewModel.cs).
Aus `OrderedPlayers` entstehen die Zeilen mit `new(groupPlayer.Player)`.
Dass hier eine Entity und später wieder IDs auftauchen, ergibt sich aus der
Aufgabe des jeweiligen Empfängers.

| Der Empfänger … | Gib ihm … | Beispiel |
|---|---|---|
| zeigt vorhandene Stammdaten an | den geladenen `Player` | Name und ID der Zeile |
| braucht die Mitgliedschaft | den `GroupPlayer` | Ausgangsposition in der Gruppe |
| darf einen Wert vorläufig ändern | eigenen Entwurfszustand | gewählte Farbe oder neue Position |
| muss nach einer Benutzeraktion den aktuellen Stand prüfen | Identität und Eingaben | Gruppen-ID und geordnete Spieler-IDs beim Start |
| formatiert nur eine Dauer | den Einzelwert | `TimeSpan` |

Die Spielerzeile kann die Referenz über den primären Konstruktor halten.
Ein gekürzter Ausschnitt aus dem TFM-Muster zeigt die Trennung.

```csharp
public Guid PlayerId => player.Id;
public string Name => player.Name;

[ObservableProperty]
public partial PlayerColor? Color { get; set; }
```

`Name` wird beim Lesen aus dem Spieler ermittelt. Ändert sich der Spieler
während der Anzeige, braucht die Oberfläche weiterhin eine Benachrichtigung
oder ein erneutes Laden. `Color` gehört bis zum bestätigten Start zur Zeile.

Lies [GroupGameDefaults.cs](../src/BoardgameTracker.Application/Groups/GroupGameDefaults.cs) für den Unterschied zwischen der Ausgangsreihenfolge
der Gruppe und den Vorgaben je Spiel. Die Vorschau der letzten abgeschlossenen
Partie holt die Query separat über `CompletedGameSessionsQuery.FindLatestStartAsync`.
Teste mit derselben Gruppe in zwei Spielen. Ein Farbwechsel im Entwurf
darf weder die andere Vorbereitung noch die alte Partie umfärben.

### Ansicht und Lokalisierung

Verbinde die Seite wie in [TerraformingMarsPreparationPage.xaml](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Preparation/TerraformingMarsPreparationPage.xaml) mit dem ViewModel. Binde
die Aktionen der Buttons an die passenden Commands. Prüfe bei einem `DataTemplate` den
Bindungstyp der Zeile und bei der Seite den Typ des ViewModels. Nutze das
vorhandene Muster für `IPlayerHeader` und `PreparationActions`, soweit die
Aktionen passen. [ArkNovaPreparationViewModel.cs](../src/BoardgameTracker.App/Games/ArkNova/Features/GameSessions/Preparation/ArkNovaPreparationViewModel.cs) zeigt eine zusätzliche
spielabhängige Auswahl neben den gemeinsamen Spieleraktionen.

Beschriftungen und Fehlermeldungen gehören zur App-Lokalisierung. Bei Karten
oder Spielplänen kann die Materialsprache von der App-Sprache abweichen.
Halte die Materialidentität beim Sprachwechsel stabil. Die [UI-Entwurfsregeln](UI_DESIGN_GUIDE.md),
[Wireframes](UI_WIREFRAME.md) und [Content-Regeln](ARCHITECTURE.md#game-content)
helfen bei unterschiedlichen Fragen zu Darstellung, Ablauf und Namen.

### Warum wird die Gruppe beim Start noch einmal geladen?

Lade die für den Start maßgeblichen Daten innerhalb der Schreibtransaktion
erneut. [StartTerraformingMarsGameSessionUseCase.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/StartTerraformingMarsGameSessionUseCase.cs) zeigt das Zusammenspiel von Prüfung und Speicherung.

1. Anna öffnet die Vorbereitung. Die Query lädt die Gruppe und die Ansicht
   zeigt deren Mitglieder. Der Lesekontext kann danach freigegeben werden.
2. Anna ändert die geplante Startreihenfolge. In der Zwischenzeit wird die Spielzuordnung
   entfernt. Die geladenen Spielernamen sind noch korrekt.
3. Der Startauftrag transportiert Gruppen-ID, Spieler-IDs und Eingaben.
   Die neue Abfrage im Schreibkontext prüft auch die Zuordnung und offene
   Partien. Ein erneutes Laden nur der Gruppenfelder würde den Konflikt übersehen.
4. Bei einer gültigen Zuordnung erstellt der Use Case die [GameSession.cs](../src/BoardgameTracker.Core/GameSessions/GameSession.cs)
   aus geprüften Entities und der gewählten Reihenfolge. Die reguläre Erstellung
   prüft die vollständige Besetzung. Ergänze bei CATAN pro Teilnehmer
   einen Zusatz mit anfangs leeren Rohwerten.
5. Übernimm die erfassten Vorgaben und Partiedaten atomar. Schlägt die
   Speicherung fehl, bleiben die alten Vorgaben erhalten. Scheitert erst die
   Navigation nach dem Commit, verwende beim erneuten Öffnen die bereits
   erzeugte Partie-ID.
Eine zwischenzeitlich entfernte Zuordnung muss den Vorgang beenden, bevor
neue Vorgaben oder eine Partie dauerhaft geschrieben werden.

### Den Startauftrag und die Transaktion implementieren

Übertrage die Auswahl je Person mit ihrer Spieler-ID. Die Position beschreibt
die Reihenfolge und kann sich ändern. [TerraformingMarsPreparationViewModel.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Preparation/TerraformingMarsPreparationViewModel.cs) erzeugt diesen Auftrag
aus dem aktuellen Entwurf. Für CATAN könnte der Vertrag so aussehen.

```csharp
public sealed record CatanStartingPlayer(Guid PlayerId, int? Order, PlayerColor? Color);

public sealed record StartCatanGameSessionCommand(
    string GameKey,
    Guid GroupId,
    DateTimeOffset StartedAt,
    IReadOnlyList<CatanStartingPlayer> Players,
    PreparationTiming? Preparation = null);
```

Ein `record` fasst die Daten für diesen Aufruf zusammen. Die Liste enthält
die für den Start relevanten Werte jeder Zeile. `IReadOnlyList` schränkt
ein, was der Empfänger über diese Schnittstelle tun kann. Die Quelle könnte
eine zugrunde liegende Liste weiterhin verändern. TFM erzeugt beim Bestätigen
mit `Select(...).ToArray()` neue Einträge und ein eigenes Array. Eine spätere
Bearbeitung der UI-Zeile ändert damit den bereits erzeugten Auftrag nicht.

Die folgende Zuordnung zeigt, welche Prüfungen in [StartTerraformingMarsGameSessionUseCase.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/StartTerraformingMarsGameSessionUseCase.cs)
beim Übertragen auf dein Spiel relevant sind. Übernimm die Materialprüfung
nur, wenn dein Spiel tatsächlich Material referenziert.

| Stelle im Startvorgang | Was du sicherstellst | Warum gerade dort? |
|---|---|---|
| `LoadEligibleGameAndGroupAsync` | Gehören Spiel und Gruppe noch zusammen? Ist `trackChanges` für den Schreibweg gesetzt? | Der Use Case hat jetzt seinen eigenen Kontext und seine Transaktion. |
| `new GameSession(...)` | Vergleiche die nach Position sortierten IDs mit der Besetzung der Gruppe. | Eine Person doppelt anzugeben und dafür eine andere wegzulassen kann trotz richtiger Anzahl falsch sein. |
| `ValidateStartingOrder` und Farbprüfung | Doppelte Positionen werden abgewiesen. | Sortieren allein würde daraus immer noch eine Liste machen. Die Reihenfolge wäre fachlich ungültig. |
| `choicesByPlayerId` | Ordne jede Auswahl nach Spieler-ID zu. | Zusatzdaten müssen auch dann bei Ben bleiben, wenn die Reihenfolge der Zeilen und die der geladenen Objekte voneinander abweichen. |
| `db.Add(tfmSession)` | Betrachte die Einträge im ChangeTracker. | Die Partie und ihre Zusätze sind neu. Bereits vorhandene Spieler und Katalogeinträge dürfen nicht erneut eingefügt werden. |
| `GroupGameDefaults.SaveAsync` und `CommitAsync` | Vergleiche Vorgaben und Partiedaten nach einem Erfolg und nach einem erzwungenen Fehler im Test. | Der Nutzer soll nach einem fehlgeschlagenen Start auch seine bisherigen Vorgaben behalten. |

**Wenn dein Modul nur Teilnehmerzusätze hat.** TFM hängt seine
Teilnehmerzusätze an eine eigene Partie-Entity. Dadurch erreicht `Add` sie
über deren Objektgraph. Bei CATAN hast du nur Navigationen **vom Zusatz
zum Teilnehmer**. Wenn du allein `db.Add(gameSession)` aufrufst, kann EF deine
neu erzeugten Zusätze über diese Richtung gar nicht finden. Melde auch die
Zusätze im selben Kontext an. Bei CATAN sieht das nach der Prüfung und
Erzeugung der Partie beispielsweise so aus.

```csharp
db.Add(gameSession);
foreach (GameSessionPlayer sessionPlayer in gameSession.Players) {
    CatanGameSessionPlayer catanSessionPlayer = new(sessionPlayer);
    db.Add(catanSessionPlayer);
}
```

Das Beispiel setzt einen Konstruktor mit leeren Rohwerten voraus. Bei
drei Personen entstehen drei allgemeine Teilnehmer und drei Zusätze. Bereits
vorhandene Personen und Materialien bleiben dieselben Datensätze.

### Wenn Speichern gelingt und die Navigation scheitert

Trenne einen fehlgeschlagenen Schreibvorgang von einem Fehler beim Öffnen
der gespeicherten Partie. Im TFM-Beispiel koordinieren
`_startedSessionId`, `CanEdit`, `CanStart` und `StartAsync` im ViewModel
und `_isNavigating` auf der Page den erneuten Versuch.

1. Beim ersten Tippen gibt es noch keine ID. Der Use Case speichert die
   Partie. Das ViewModel merkt sich die ID und schließt die Vorbereitungsuhr ab.
2. Die Page versucht, die laufende Partie zu öffnen. Schlägt das fehl,
   gibt `finally` die Navigationssperre wieder frei. Die gespeicherte ID bleibt
   im ViewModel. Die Auswahl ist jetzt gegen Bearbeitung gesperrt.
3. Beim erneuten Startversuch liefert `StartAsync` die bekannte ID zurück.
   Der Schreibvorgang wird übersprungen. Teste daher getrennt, wie oft der
   Use Case aufgerufen und wie oft eine Navigation versucht wurde.

Ein Fehler **vor** dem Commit hat ein anderes Ergebnis. In diesem Fall gibt
es keine erfolgreich zurückgegebene ID. Prüfe, dass der Benutzer seine
Eingaben berichtigen kann. Nach einem Prozessneustart gibt es auch das
alte ViewModel nicht mehr. Jetzt ist die gespeicherte offene Partie der
Anknüpfungspunkt für die Navigation.

## Zeit und Wiederaufnahme

Für Spielzeit und Pausen genügt wie bei CATAN die gemeinsame Uhr. Verwende [RunningGameSessionUseCase.cs](../src/BoardgameTracker.Application/GameSessions/RunningGameSessionUseCase.cs)
zusammen mit `GameSession.SetPaused` und `BeginScoring`. Während der Use Case
die Transaktion hält, rechnet die Entity eine laufende Pause ab und setzt
die Endzeit. Dauert die Partie bis dahin 25 Minuten einschließlich fünf
Minuten Pause, bleiben 20 Minuten netto. Weitere zehn Minuten für die
Wertung verlängern diese Spielzeit nicht.

### Welche Daten braucht die Zielseite?

Beim Neustart kann die App eine gemerkte **offene** Partie wiederaufnehmen.
Für die Zielseite ist entscheidend, dass sie den gespeicherten Stand allein
anhand der Partie-ID laden kann. Ein vorheriges ViewModel steht nach einem
Prozessneustart nicht mehr zur Verfügung.

In [ArkNovaGameSessionNavigationHandler.cs](../src/BoardgameTracker.App/Games/ArkNova/Navigation/ArkNovaGameSessionNavigationHandler.cs) übernehmen `OpenGroupAsync`
und `OpenGameSessionAsync` verschiedene Aufgaben. Beim Öffnen einer Gruppe
kann eine neue Vorbereitung nötig sein. Bei einer bekannten Partie entscheidet
der gespeicherte Status, welche Ansicht passt.

| Einstieg | Ziel | Benötigte Daten im CATAN-Beispiel |
|---|---|---|
| Gruppe ohne offene Partie auswählen | Vorbereitung | Letzte Vorgaben oder Ausgangsreihenfolge |
| Laufende Partie öffnen oder wiederaufnehmen | Laufende Partie | Besetzung, Farben, Pause und Zeit |
| Partie im Status `Scoring` öffnen oder wiederaufnehmen | Wertung | Gespeicherte Eingaben zu Gebäuden, Karten und Tafeln, auch leere Felder |
| Abgeschlossene Partie aus der Historie oder der Vorbereitung öffnen | Ergebnis | Berechnete Punkte und bestätigter Sieg |

Für die Statusabfrage genügt ein einzelner Wert. Für die Ergebnisansicht
brauchst du dagegen alle Spieler und ihre Rohwerte. Vergleiche
`GetStatusAsync`, `GetRunningAsync` und `GetResultAsync` in [ArkNovaSessionQuery.cs](../src/BoardgameTracker.Application/Games/ArkNova/GameSessions/ArkNovaSessionQuery.cs).
[TerraformingMarsSessionQuery.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsSessionQuery.cs) zeigt den Fall mit zusätzlicher Partie-Entity
und mehreren Collections. Prüfe, welche Beziehungen eine Abfrage tatsächlich
lädt, insbesondere nach `IgnoreAutoIncludes()`.

Eigene Runden oder eine Live-Aktion erst ergänzen, wenn die Spielregel sie
verlangt. [TerraformingMarsRunningGameSessionUseCase.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsRunningGameSessionUseCase.cs) zeigt am Generationswechsel,
warum zwei Aktionen auf demselben alten Stand nur einmal wirksam werden dürfen.
Die [TFM-Architektur](Games/TerraformingMars/ARCHITECTURE.md) beschreibt den
Zusammenhang mit der Live-Anzeige.

## Eine Eingabe von der Seite bis zur Datenbank umsetzen

Baue die Eingabe am Beispiel eines Felds durch alle beteiligten Klassen
hindurch. Sobald eine Zeile funktioniert, lässt sich entscheiden, welche
Teile die übrigen Felder gemeinsam verwenden können.

Im CATAN-Beispiel korrigiert Anna die Zahl ihrer bereits gebauten
Städte von zwei auf drei. Die Anzahl ihrer Siedlungen stimmt bereits. Es
geht um die Korrektur eines Zählfehlers beim Erfassen des Brettzustands.
Der [Ausbau einer Siedlung](#die-formel-mit-beispieldaten-absichern) wäre
eine andere Aktion, weil sich dabei zwei Gebäudezahlen ändern.

### Eingabe und Rückmeldung auf der Seite anordnen

Diese Skizze zeigt eine aufgeklappte Zeile und zwei zusammengefasste
Zeilen. Sie verdeutlicht die Datenbindung. Abstände, Farben, Controls und
Interaktionsregeln richten sich nach dem [UI-Design](UI_DESIGN_GUIDE.md)
und den [Wireframes](UI_WIREFRAME.md).

```text
+----------------------------------------+
| CATAN                       Wertung    |
| Freitagsrunde                          |
+----------------------------------------+
| Anna                        10 Punkte  |
| Siedlungen                          2  |
| Städte                  [ - ] 3 [ + ]  |
| Siegpunktkarten                     0  |
| Längste Handelsstraße              Ja  |
| Größte Rittermacht               Nein  |
|                              [x] Sieg  |
+----------------------------------------+
| Ben                          8 Punkte  |
| Chris                        8 Punkte  |
+----------------------------------------+
| [ Entwurf speichern ]  [ Abschließen ] |
+----------------------------------------+
```

Der Plus-Button gehört zu Annas Zeile. Die Entscheidung, ob die Partie
abgeschlossen werden darf, gehört zur gesamten Seite. Genau diese Trennung
bestimmt, in welchem ViewModel du den jeweiligen Command suchst.

### BindingContext und Datentyp richtig zuordnen

Im Konstruktor der Page setzt du nach `InitializeComponent()` den
`BindingContext` auf das per DI übergebene Seiten-ViewModel. Das ist das
konkrete Objekt, von dem MAUI Werte liest. `x:DataType` beschreibt für
die XAML-Kompilierung, welchen Typ das Objekt an dieser Stelle hat.
Die Angabe erzeugt kein ViewModel.

Der Ausschnitt zeigt nur die Bindungen für Name, Stadtzahl, Erhöhen und
Vorschau. `local` steht für den Namespace der ViewModels. `res` steht für
die App-Ressourcen. `CatanAddCity` wäre ein neu anzulegender lokalisierter
Text. Styles und die übrigen Felder sind ausgelassen.

```xml
<VerticalStackLayout x:DataType="local:CatanScoringViewModel"
    BindableLayout.ItemsSource="{Binding Players}">
    <BindableLayout.ItemTemplate>
        <DataTemplate x:DataType="local:CatanScoringPlayerViewModel">
            <Grid ColumnDefinitions="*,Auto,Auto,Auto">
                <Label Text="{Binding Name}" />
                <Label Grid.Column="1" Text="{Binding Cities}" />
                <Button Grid.Column="2" Text="+" Command="{Binding AddCityCommand}"
                    SemanticProperties.Description="{x:Static res:AppResources.CatanAddCity}" />
                <Label Grid.Column="3" Text="{Binding Points}" />
            </Grid>
        </DataTemplate>
    </BindableLayout.ItemTemplate>
</VerticalStackLayout>
```

Außerhalb des Templates sucht MAUI `Players` am Seiten-ViewModel. Innerhalb
des Templates ist jeweils ein einzelnes Element dieser Liste der Kontext.
Für Anna wird also ihr eigener `AddCityCommand` aufgerufen. Ein Button für
den Abschluss außerhalb der Liste bindet dagegen an die Seite. Wenn eine
Aktion innerhalb der Zeile die gesamte Aufstellung verändern muss, kann die
Zeile die Entscheidung an das Seiten-ViewModel weitergeben. Ein Beispiel
dafür ist die Auswahl genau einer siegreichen Person.

### Die Vorschau aus dem Entwurf aktualisieren

Lege die veränderlichen Eingaben in einem Zeilen-ViewModel ab. Für ein
numerisches Feld mit festen Grenzen kann ein Command den nächsten Wert
setzen. Das folgende Fragment setzt die übrigen Eingabeproperties auf
derselben Zeile voraus. Der Ausschnitt gehört in eine von
`ObservableObject` abgeleitete `partial`-Klasse mit den Namespaces
`CommunityToolkit.Mvvm.ComponentModel` und `CommunityToolkit.Mvvm.Input`.

```csharp
[ObservableProperty]
[NotifyCanExecuteChangedFor(nameof(AddCityCommand))]
public partial bool CanEdit { get; set; }

[ObservableProperty]
[NotifyPropertyChangedFor(nameof(Points))]
[NotifyCanExecuteChangedFor(nameof(AddCityCommand))]
public partial int? Cities { get; set; }

public int? Points => CatanScoring.CalculatePoints(
    Settlements, Cities, VictoryPointCards, HasLongestRoad, HasLargestArmy);

public bool CanAddCity => CanEdit && Cities is >= 0 and < 4;

[RelayCommand(CanExecute = nameof(CanAddCity))]
private void AddCity() {
    if (!CanAddCity)
        return;

    Cities++;
}
```

- **`ObservableProperty`** erzeugt die Implementierung der Property mit
  Änderungsbenachrichtigung. Bei `Cities++` aktualisiert sich die gebundene Zahl.
- **`NotifyPropertyChangedFor`** meldet zusätzlich, dass die Oberfläche
  `Points` erneut lesen soll. Die Formel liefert zuerst acht, anschließend
  zehn Punkte. Ergänze die Benachrichtigung an allen fünf Eingaben, von
  denen `Points` abhängt.
- **`RelayCommand`** erzeugt aus `AddCity()` das bindbare `AddCityCommand`.
  Die Freigabe stammt aus `CanAddCity`. Derselbe Guard schützt den direkten
  Methodenaufruf. Bei vier Städten ist die Obergrenze erreicht.
- **`NotifyCanExecuteChangedFor`** fordert eine erneute Prüfung an, sobald
  sich `Cities` ändert. Dasselbe Attribut steht deshalb auch an `CanEdit`.
  Initialisiere die Freigabe mit dem Bearbeitungszustand der Seite und gib
  spätere Änderungen an die Zeile weiter. Berücksichtige die
  [Bindingregeln](CODE_GUIDELINES.md) für übergeordnete Sperren.

Der Ausschnitt zeigt das Erhöhen eines **bereits erfassten** Werts. Bei
`null` bleibt der Button gesperrt. Biete für die erste Eingabe eine
explizite Auswahl von null bis vier an, beispielsweise über einen Dialog.
So bleiben „noch offen“ und eine bestätigte 0 unterscheidbar. Bei einem
Textfeld muss zusätzlich der eingegebene Text in einen gültigen Wert
überführt werden. Eine numerische Tastatur allein garantiert das nicht.

### Die Freigabe der ganzen Seite aktualisieren

Ändert sich Annas Zeile, kennt die Seite nicht automatisch alle Folgen.
`ObservableCollection` meldet das Einfügen und Entfernen von Zeilen.
Bei einer Änderung von `Cities` bleibt die Collection selbst unverändert.

Wenn `CanSubmit` von den Zeilen abhängt, aktualisiere es beim Übernehmen
einer Eingabe. Dafür kann das Seiten-ViewModel die Änderungen der Zeilen
über `PropertyChanged` beobachten. Registriere den Handler beim Einfügen
genau einmal und löse ihn beim Entfernen oder Ersetzen der Zeilen wieder.
Bei einem vollständigen Neuladen löst du die Abonnements vor `Clear()`.
Alternativ kann ein ohnehin vorhandener gemeinsamer Eingabeweg die
Aktualisierung übernehmen. Beide Wege gleichzeitig würden dieselbe Änderung
doppelt verarbeiten.

Ist der Abschlussbutton über `IsEnabled="{Binding CanSubmit}"` gebunden,
genügt für die UI `OnPropertyChanged(nameof(CanSubmit))`. Verwendet die
Seite stattdessen `CanExecute` eines Commands, muss sie dessen
`NotifyCanExecuteChanged()` auslösen. Ein erneutes Lesen von `Points` in
einer Zeile ersetzt keine dieser beiden Benachrichtigungen.

### Entscheiden, wann die Eingabe gespeichert wird

Die Skizze verwendet einen ausdrücklichen Speicherbutton. Die Änderung von
zwei auf drei Städten bleibt zunächst im Entwurf. Die Anzeige der zehn
Punkte ist noch keine Bestätigung der Speicherung.

| Schritt | Zuständiger Code | Stand von Annas Städten |
|---|---|---|
| 1. Wertung öffnen | `CatanSessionQuery` liefert die geladenen Rohwerte. Das ViewModel merkt sich den ursprünglichen Stand und befüllt die Zeilen. | Datenbank 2, Entwurf 2 |
| 2. Plus antippen | `CatanScoringPlayerViewModel.AddCity` ändert `Cities`. Die Vorschau liest `Points` neu. | Datenbank 2, Entwurf 3 |
| 3. Entwurf speichern | `CatanScoringViewModel` bildet aus den Zeilen einen Auftrag mit Spieler-IDs und Eingaben. | Ursprünglicher Stand 2, gewünschter Stand 3 |
| 4. Aktuellen Stand prüfen | `CatanScoringUseCase` lädt die Partie in der Schreibtransaktion und vergleicht den erwarteten Stand. | Bei einer fremden Änderung abbrechen |
| 5. Änderung anwenden | Die Domain prüft die vorgeschlagene Gesamtwertung und übernimmt die Rohwerte am Zusatz. | Getrackte Entity 3, noch kein Commit |
| 6. Speichern bestätigen | Der Use Case speichert über `SaveChangesAsync` und bestätigt die Transaktion. Erst nach Erfolg ersetzt das ViewModel seinen Vergleichsstand. | Datenbank 3, Entwurf 3 |

Lege die ursprünglichen Werte als eigene Kopie ab. Ein Verweis auf dieselbe
bearbeitbare Zeile würde sich beim Tippen mitändern. Beim späteren Vergleich
stünde dann fälschlich die gewünschte 3 als ursprünglicher Wert im Auftrag.

### Wann ein Event-Handler sinnvoll ist

Für eine Aktion wie `AddCity` genügt ein Command. Benötigt eine Aktion
MAUI-Ereignisdaten, einen Dialog mit einer konkreten Page oder eine Reaktion
auf `OnAppearing`, übernimmt das Code-Behind diesen Teil. Die Fachlogik
bleibt im ViewModel und in den aufgerufenen Anwendungs- und Domainmethoden.

**Vorhandenes Beispiel mit automatischem Speichern.** In [TerraformingMarsScoringPage.xaml](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Scoring/TerraformingMarsScoringPage.xaml) bindet
das `Entry` an `PointsText`. [TerraformingMarsScoringPage.xaml.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Scoring/TerraformingMarsScoringPage.xaml.cs) übernimmt in `OnPointsTextChanged`
den aktuellen Text aus dem Ereignis in die betroffene Zeile und ruft
`SaveDraftAsync` auf. [TerraformingMarsScoringViewModel.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Scoring/TerraformingMarsScoringViewModel.cs) meldet die neue Freigabe von `CanSubmit`.
Während einer historischen Korrektur bleiben die Eingaben lokal. In der
laufenden Wertung wartet der nächste Schreibvorgang, bis der vorherige
fertig ist. Erst danach liest er den aktuellen Entwurf und Vergleichsstand.
Das verhindert, dass der zweite Schreibvorgang den inzwischen veralteten
Stand des ersten verwendet.

Übernimm dieses automatische Speichern nur, wenn der gewählte Vorgang
als eigener Entwurf sinnvoll persistiert werden kann. Ein Tafelwechsel
zwischen zwei Personen braucht gegebenenfalls mehrere Eingaben, bevor
wieder ein gültiger Stand vorliegt.

## Wertung und Abschluss

Lege für jede Eingabe fest, wer Änderungen vornehmen darf und welche anderen
Werte davon abhängen. Wähle danach, ob der Schreibvorgang eine Spielerzeile
oder die ganze Wertung übernehmen muss.

| Regel deines Spiels | Beim Speichern | Beim erneuten Anzeigen |
|---|---|---|
| Nur die Eingaben einer Person ändern sich | Prüfe und übernimm die betroffene Zeile, sofern keine gemeinsame Regel berührt wird. | Berechne die betroffene Vorschau neu. |
| Ein Bonus kann den Besitzer wechseln | Prüfe die vorgeschlagene Verteilung gemeinsam und speichere die betroffenen Zeilen atomar. | Aktualisiere beide Summen und jede davon abhängige Platzierung. |
| Alle Plätze ergeben sich aus Punkten | Ermittle Rangbereiche mit der gemeinsamen Wertungslogik. Fordere nur zulässige Gleichstandsentscheidungen an. | Zeige die bestätigten Platzierungen. |
| Nur der Sieg ist bekannt | Prüfe die Siegerwahl anhand der Spielregel. Lass nicht vergebene Plätze leer. | Zeige keine aus Startreihenfolge oder Namen abgeleiteten Plätze. |

### Einzelwerte und gemeinsame Regeln trennen

Bei CATAN könnte Anna die längste Handelsstraße angegeben haben und Ben
versehentlich dieselbe Tafel beanspruchen. Für sich betrachtet liefern
beide Aufrufe von `CatanScoring.CalculatePoints` korrekte zehn Punkte.
Erst die Prüfung aller Spieler erkennt den Widerspruch. Umgekehrt darf
eine Person beide verschiedenen Tafeln besitzen. Prüfe deshalb jede Tafel
einzeln auf höchstens einen Besitzer. Die Gesamtzahl der Boni genügt nicht.

Im Beispiel gehört `HasLongestRoad` zum Teilnehmer.
Das passt zu den übrigen Rohwerten und erlaubt eine noch unbeantwortete
Frage pro Zeile. Dafür muss die Prüfung über alle Personen ausdrücklich
erfolgen. Ein zweites Feld mit der ID des Inhabers an der Partie wäre eine
weitere Quelle für dieselbe Antwort.

| Stelle | Beispiel für Anna | Wer darf entscheiden? |
|---|---|---|
| Zeile der Wertungsseite | `null` vor der Antwort, danach `true` | Das ViewModel hält die noch nicht gespeicherte Auswahl und zeigt die Vorschau. |
| `CatanScoring.CalculatePoints` | Mit 2 Siedlungen, 3 Städten und 0 Karten steigt die Summe von 8 auf 10, wenn du von nein auf ja wechselst. | Dieselbe reine Methode dient Vorschau, Abschluss und Anzeige. |
| Schreibvorgang | Alle IDs passen zur Partie. Die zu speichernden Werte liegen gemeinsam vor. | Der Use Case lädt den aktuellen Stand und veranlasst die fachliche Prüfung. |
| `CatanGameSessionPlayer` | Die übernommenen Rohwerte der richtigen Person. | Der Zusatz schützt die Werte einer einzelnen Zeile. Die modulinterne Prüfung aller Zeilen schützt die Tafelvergabe. |
| Nach erneutem Laden | Anna hat die Tafel, Ben und Chris haben sie nicht. | Die Ergebnisansicht berechnet die Summe aus den geladenen Feldern. |

Für unabhängig speicherbare Werte zeigen `SetScoreValues` am Arche-Nova-Zusatz
und `SavePlayerScoreAsync` in [ArkNovaScoringUseCase.cs](../src/BoardgameTracker.Application/Games/ArkNova/GameSessions/Scoring/ArkNovaScoringUseCase.cs) die Übernahme einer einzelnen
Zeile. Prüfe bei einer gemeinsamen Regel auch alle unveränderten Zeilen, die
das Ergebnis beeinflussen.

### Festlegen, was ein Entwurf und was ein Abschluss erlaubt

Ein Entwurf darf fachlich unvollständig sein. Prüfe beim Abschluss erneut
anhand des aktuellen Datenbankstands, ob die Eingaben zur Besetzung passen,
vollständig sind und ein zulässiges Ergebnis ergeben. Für CATAN könnte
der Vertrag so aussehen.

1. **Eingabe.** Je Farbe gibt es bis zu fünf Siedlungen und vier Städte.
   Die Zahl der Siegpunktkarten liegt pro Person und für die Partie insgesamt
   zwischen null und fünf. Jeder vorhandene Wert muss in seinem Bereich liegen.
2. **Entwurf.** Fehlt Bens Kartenanzahl, bleibt seine Summe offen. Bei
   ausdrücklich null Karten hat er sieben Punkte, bei einer Karte acht.
   Eine noch nicht vergebene Tafel ist zulässig, zwei Besitzer derselben
   Tafel sind es nicht.
3. **Abschluss.** Alle fünf Angaben je Person liegen vor. Die bestätigte
   siegreiche Person gehört zur Partie und hat mindestens zehn Punkte.
   Anna erhält `Placement = 1`. Ben und Chris behalten `null`. Vergleiche
   das mit der [gemeinsamen Wertungslogik](ARCHITECTURE.md#kompetitive-wertung).
   Ein `TieBlock` für Ben und Chris wäre hier überflüssig.
4. **Korrektur.** Wechselt die Handelsstraße von Anna zu Ben, sinkt Annas
   Summe auf acht und Bens steigt auf zehn. Die alte Siegermarkierung ist
   nicht mehr zulässig. Die Gruppe bestätigt den tatsächlichen Sieger erneut.

**Warum gemeinsam speichern?** Würdest du Bens neue Tafel sofort einzeln
speichern, könnte Anna sie noch besitzen. Würdest du Anna zuerst einzeln
speichern, könnte ein Fehler vor dem zweiten Schreiben zu einem unbeabsichtigten
Zwischenstand führen. Prüfe den gemeinsam vorgeschlagenen Endstand und
übernimm ihn als Ganzes. Beim Entwurf und beim Import können dieselben
fachlichen Prüfungen zum Einsatz kommen, soweit dieselben Angaben vorliegen.

### Wer überprüft was?

In [TerraformingMarsScoringViewModel.cs](../src/BoardgameTracker.App/Games/TerraformingMars/Features/GameSessions/Scoring/TerraformingMarsScoringViewModel.cs)
macht `RequirePoints()` den Übergang sichtbar. Dort wird aus möglicherweise fehlenden
Eingaben eine vollständige Punkteliste für den Abschluss. Bei CATAN ist
der entsprechende Schritt erst möglich, wenn alle fünf Antworten für jede
Person vorliegen. Die Prüfung der Tafeln über alle Personen kommt hinzu.

Lies `SaveDraftAsync` in [TerraformingMarsScoringUseCase.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsScoringUseCase.cs) und folge dem
Lambda bis zu `apply(...)` in `WriteAsync`. Die Übergabe des Lambda führt
die Änderung noch nicht aus. Erst nach Laden und Vergleich des gespeicherten
Stands ruft der Use Case die Domainoperation auf. Diese arbeitet im Speicher.
Der Use Case speichert anschließend und gibt den neuen Snapshot zurück.

| Frage | Wo du im Code nachsiehst |
|---|---|
| Hat jemand seit dem Laden andere Punkte oder Plätze gespeichert? | `TerraformingMarsScoringSnapshot.Matches` im Schreibkontext |
| Darf eine abgeschlossene Partie noch einen Live-Entwurf annehmen? | `TerraformingMarsGameSession.ValidateScoring` |
| Darf der neue Zeitpunkt vor der letzten Änderung liegen? | `GameSession.ValidateResultTime` |
| Was passiert, wenn nach erfolgreichem Abschluss die Navigation scheitert? | `SubmitAsync` und der gespeicherte Abschlusszustand im ViewModel |

Bei gleicher Uhrzeit können sich die Punkte unterscheiden. Umgekehrt können
die Punkte wieder wie anfangs aussehen, während sich `ModifiedAt` geändert
hat. Spiele beide Fälle im Test durch. Die allgemeine Bedeutung von
[ModifiedAt](DATA_MODEL.md#6-gamesession) gilt auch für gespeicherte
Einzeleingaben. Ein unveränderter Entwurf verschiebt den Zeitpunkt nicht.

### Zeitquelle und Konkurrenzschutz auswählen

Unterscheide beim Schreiben drei Zeitangaben. **Wann wurde gespielt?**
kommt aus der Partie. **Welchen Stand hat der Benutzer geöffnet?** ergibt
sich aus den beim Laden gespeicherten Vergleichswerten. **Wann wird die
Änderung übernommen?** beantwortet die Zeitquelle des Schreibvorgangs.

| Anwendungsfall | Geeigneter Wert | Beispiel |
|---|---|---|
| Ein bekanntes Ereignis übernehmen | Expliziter fachlicher Zeitpunkt | `StartedAt` im Startauftrag. Der Start bleibt derselbe, auch wenn das Speichern etwas dauert. |
| Einen neuen Änderungszeitpunkt ermitteln | Über DI bereitgestellter `TimeProvider` | Im schreibenden Use Case `GetUtcNow()` aufrufen und der Domain den Zeitpunkt übergeben. Im Test kann die Uhr fest vorgegeben werden. |
| Eine historische Partie importieren | Übertragene Spiel- und Änderungszeiten | Bei einem Import heute wird eine ältere Wertung nicht zu einer heute gespielten Partie. |
| Einen veralteten Bearbeitungsstand erkennen | Den beim Laden festgehaltenen Stand mit der aktuellen Partie vergleichen | Der bisherige Wert von `ModifiedAt` ist ein Vergleichswert. Die aktuelle Uhrzeit sagt nichts darüber aus, ob jemand anderes gespeichert hat. |

**Welche Änderung könnte verloren gehen?** Wähle die Prüfung nach der
Wirkung des Auftrags. Mehrere Mechanismen können sich ergänzen.

- **Status prüfen.** Ein Entwurf für eine laufende Wertung darf keine
  inzwischen abgeschlossene Partie verändern. Der erlaubte Status folgt
  aus der aufgerufenen Operation.
- **Ursprüngliche Werte vergleichen.** Wenn ein Formular eine ganze
  Wertung ersetzt, müssen auch Änderungen anderer Personen erkannt werden.
  In [TerraformingMarsScoringUseCase.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsScoringUseCase.cs) vergleicht `Matches` ID, `ModifiedAt`, die Anzahl und IDs der
  Teilnehmer sowie Punkte und Plätze. So bleibt ein Konflikt auch bei
  identischen Zeitstempeln sichtbar.
- **Revision beachten.** Muss eine zwischenzeitliche Aktion selbst nach
  ihrer Rücknahme erkennbar bleiben, können die sichtbaren Werte allein
  nicht ausreichen. Beim Verwerfen prüft der
  [TFM-Use-Case](../src/BoardgameTracker.Application/Games/TerraformingMars/GameSessions/TerraformingMarsRunningGameSessionUseCase.cs)
  zusätzlich die Revision der Generationen. Ein Wechsel und seine Rücknahme
  können wieder dieselbe Generationsnummer ergeben. Das begründet die
  Revision für diesen Ablauf. Ein neues Spiel braucht sie nicht automatisch.

**Übertragung auf CATAN.** Im Beispiel bleibt `GameSessionPlayer.Points`
leer. Ein unverändert kopierter TFM-Vergleich würde Änderungen an den
Gebäuden bei gleichem Zeitstempel übersehen. Selbst die berechnete Summe
reicht nicht aus. Drei Siedlungen und eine Stadt ergeben ebenso fünf
Gebäudepunkte wie eine Siedlung und zwei Städte. Vergleiche deshalb die
relevanten Rohwerte und die Siegermarkierung pro Spieler-ID.

Der folgende Ausschnitt zeigt, wie das ViewModel die beiden Stände beim
Speichern trennt. `_savedScores` ist die beim Laden oder letzten erfolgreichen
Speichern erhaltene Kopie. `CatanScoreInput` ist ein unveränderlicher
Eingabedatensatz des Beispielmoduls. Der Use Case erhält keine UI-Objekte.

```csharp
public sealed record CatanScoreInput(
    int? Settlements, int? Cities, int? VictoryPointCards,
    bool? HasLongestRoad, bool? HasLargestArmy);
```

```csharp
Dictionary<Guid, CatanScoreInput> proposedScores = Players.ToDictionary(
    player => player.PlayerId,
    player => new CatanScoreInput(player.Settlements, player.Cities,
        player.VictoryPointCards, player.HasLongestRoad, player.HasLargestArmy));

_savedScores = await _scoringUseCase.SaveDraftAsync(
    _savedScores, proposedScores, cancellationToken);
```

Dieser Entwurfsauftrag übernimmt nur die fünf Rohwerte. Die Bestätigung
des Siegers gehört hier zum Abschluss. Das Beispiel setzt voraus, dass
die Speichervorgänge dieser Ansicht bereits gegen parallele Ausführung
geschützt sind. Tritt beim `await` ein Fehler auf, wird der Rückgabewert
nicht zugewiesen. Behalte den Entwurf zur Klärung und melde den Konflikt.
Ein automatischer zweiter Versuch mit einem frisch geladenen Vergleichsstand
könnte die Änderung der anderen Ansicht überschreiben.

Ein kurzer Testfall für dein Modul besteht aus zwei unabhängigen Ansichten
A und B. Beide laden denselben Stand. A speichert eine Änderung. B versucht
danach, mit den alten Vergleichswerten zu speichern. Prüfe mit einem neuen
Kontext, dass die Änderung von A erhalten bleibt. Wiederhole diesen Fall mit
feststehender Uhr, wenn deine Prüfung auch gleichzeitige Änderungen erkennen
muss. Eine lokale Schreibsperre wie `_writes` in TFM koordiniert nur die
Aufrufe innerhalb ihres Gültigkeitsbereichs.

## Historienkarten ergänzen

Prüfe zuerst, ob Namen, gespeicherte Plätze und Einzelpunkte für die
[gemeinsame Karte](UI_WIREFRAME.md#4-historie) genügen. Dann braucht das Modul
keine zusätzliche Abfrage. Ist etwa ein reiner Sieg von geteilten ersten
Plätzen zu unterscheiden, lies die gespeicherte Ergebnisart wie in
[ManualHistoryDetailsQuery](../src/BoardgameTracker.Application/Games/ManualGames/History/ManualHistoryDetailsQuery.cs).

1. Implementiere [`IHistoryDetailsQuery`](../src/BoardgameTracker.Application/History/CompletedGameSessionsQuery.cs)
   im Application-Modul und registriere die Implementierung in `Add<GameName>()`.
   `Supports` ordnet die Spielschlüssel zu.
2. `LoadAsync` erhält die gefilterten IDs abgeschlossener Partien aller beteiligten
   Module. Filtere die eigenen Tabellen mit dieser Unterabfrage. Lade die Angaben
   gesammelt und gib pro Partie mit Zusatzdaten einen `HistoryDetails`-Eintrag
   zurück. Öffne dafür keine einzelne Ergebnisansicht pro Partie.
3. Verwende für bis zu zwei kurze Angaben `PrimaryInformation` und
   `SecondaryInformation`. Lass unbekannte Angaben weg. Wenn ein Pokal eine
   Angabe erläutert, liefere mit `TrophyDescription` ihre lokalisierte Bedeutung.
   Die gemeinsame Karte übernimmt Reihenfolge, Trennzeichen und Navigation.
4. Teste auch alte Partien ohne Zusatzangaben und lade nach einer Korrektur
   erneut. Ändert sich etwa der Sieger, muss der angezeigte Siegerplan dazu passen.

## Korrektur und Transfer

### Eine abgeschlossene Partie ändern

Öffne historische Ergebnisse mit einem eigenen Bearbeitungsentwurf. Die
Wertungsseite kann dieselben Felder und die Berechnung wiederverwenden.
Leite die Bestätigung an den Schreibvorgang für historische Korrekturen.
Er prüft den geladenen Stand, wendet die damals gültigen Regeln an und
speichert die geänderten Werte und die daraus folgenden Ergebnisse gemeinsam.

Bei CATAN würde eine Korrektur von einer auf null Siegpunktkarten Bens
Ergebnis von acht auf sieben Punkte ändern. Ein Abbruch lässt die acht
Punkte bestehen. Nach dem Speichern bleibt der Status `Completed`,
`ModifiedAt` bildet die Änderung ab und die Spielzeiten bleiben erhalten.
Vergleiche [ManualHistoryCorrectionUseCase.cs](../src/BoardgameTracker.Application/Games/ManualGames/GameSessions/ManualHistoryCorrectionUseCase.cs) mit `ManualGameSession.CorrectResult`.
Die heute gewählten Einstellungen für neue Partien können von den damals
gespeicherten Regeln abweichen.

### Das Modul an Import und Export anbinden

Definiere zunächst die Daten, die eine zweite Installation braucht, um
eine Partie anzuzeigen und zu korrigieren. Übertrage bei einer berechneten
Wertung die dafür erforderlichen Rohwerte. Bei CATAN gehören dazu auch
Annas ausdrücklich erfasste null Siegpunktkarten und das Nein bei der
Rittermacht. Beide Werte wären nach einer Umwandlung in `null` unvollständig.

1. Verfolge `ExportAsync`, `PreviewAsync` und `CommitAsync` in
   [HistoryTransferPersistence.cs](../src/BoardgameTracker.Application/History/Transfer/HistoryTransferPersistence.cs). Der allgemeine Ablauf koordiniert das
   Dateiformat, die Zuordnungen und den gemeinsamen Schreibvorgang.
2. Prüfe in der Modulregistrierung `IGameTransferSchema` und
   `IGameTransferPersistence`. Beschreibe im Spielschema, welche Rohwerte
   gültig sind. Ordne im Persistenzteil die Werte den richtigen Teilnehmern zu.
   Vergleiche `ExportGameSessionsAsync` und `ImportAsync` in
   [ArkNovaTransferPersistence.cs](../src/BoardgameTracker.Application/Games/ArkNova/History/Transfer/ArkNovaTransferPersistence.cs) mit dem [Arche-Nova-Format](Games/ArkNova/IMPORT_EXPORT.md).
3. Für ein Spiel mit Materialkatalog zeigt [TerraformingMarsTransferPersistence.cs](../src/BoardgameTracker.Application/Games/TerraformingMars/History/Transfer/TerraformingMarsTransferPersistence.cs)
   die zusätzliche Aufgabe, Referenzen aufzulösen. Prüfe im
   [TFM-Format](Games/TerraformingMars/IMPORT_EXPORT.md), welche historischen
   Angaben fehlen dürfen. Übernimm diese Ausnahmen nur bei eigener fachlicher
   Begründung.
4. Übertrage die historische Farbe und Startposition. Vergleiche nach dem Import
   die lokalen Spielvorgaben mit ihrem Stand vor dem Import. Sie dürfen sich
   durch die Partie nicht ändern. Erhalte den übermittelten Änderungszeitpunkt.

Das [Transferdokument](IMPORT_EXPORT.md) trennt Dateiversion und Spielschema.
Teste eine handgeschriebene gültige Eingabe zusätzlich zum Export mit
anschließendem Import. Ein Fehler im eigenen Export und der passende
Gegenfehler im Import können sonst unentdeckt bleiben.

### Ein Spieler hat nach dem Import eine andere ID

Öffne [ArkNovaTransferSchema.cs](../src/BoardgameTracker.Application/Games/ArkNova/History/Transfer/ArkNovaTransferSchema.cs) zusammen mit [IGameTransferPersistence.cs](../src/BoardgameTracker.Application/History/Transfer/IGameTransferPersistence.cs). Das Schema beantwortet,
wie die Datei gelesen werden darf. Die Persistenz kennt die Zielinstallation.
Die folgende Zuordnung zeigt den Wechsel zwischen zwei Datenbanken.

| Person | ID in der Datei, verkürzt | Bereits lokal vorhanden | Eingabe in der Datei |
|---|---|---|---|
| Anna | A1 | A9 | 2 Siedlungen, 3 Städte, 0 Karten, Handelsstraße |
| Ben | B1 | B1 | 3 Siedlungen, 1 Stadt, 1 Karte, Rittermacht |

In der Tabelle sind nur zwei Zuordnungen gezeigt. Chris gehört weiterhin
zur vollständigen Beispielpartie.

Anna wurde beim Import der vorhandenen lokalen Person A9 zugeordnet. Ein
Zusatz für A1 würde jetzt auf den falschen oder einen fehlenden Teilnehmer
zeigen. Auch ein Vergleich der Namen wäre unzuverlässig. Verfolge deshalb
die Aufgaben der beiden registrierten Dienste.

1. **Datei lesen.** Sieh bei Arche Nova nach, wie `SupportsVersion`,
   `NormalizeGameSessionData` und `Validate` zusammenarbeiten. Eine ältere
   unterstützte Darstellung kann in die aktuelle Form überführt werden.
   Für CATAN prüfst du beispielsweise Wertebereiche und ob zu jeder
   Person genau ein gültiger Datensatz gehört. Eine unbekannte Version
   darf nicht versehentlich als aktuelle Version interpretiert werden.
2. **Datei schreiben.** `ExportGameSessionsAsync` liefert pro Partie-ID
   deren Moduldaten. `ExportReferencesAsync` ist für gesondert referenziertes
   Material vorgesehen. Gebäude, Siegpunktkarten und Tafeln sind Werte der Spielerzeile.
   Die Methode des Vertrags bleibt auch bei einem Spiel ohne eigenen
   Materialkatalog zu bedienen. Lege die leere Form im Spielschema fest.
3. **Vorschau vorbereiten.** `PreviewAsync` liefert die Angaben zu den
   betroffenen Referenzen. `ReadSnapshotAsync` hält den für die
   Importentscheidung relevanten lokalen Modulstand fest. Achte auf eine
   stabile Reihenfolge. Andernfalls kann derselbe Inhalt beim Vergleich
   fälschlich wie eine zwischenzeitliche Änderung aussehen.
4. **Übernehmen.** Suche in `ImportAsync` die Parameter `sessionsById` und
   `localPlayerIdsByImportedPlayerId`. Verwende die zugeordnete Partie und
   für A1 die lokale ID A9. Ergänze die Rohwerte am zugehörigen Zusatz im
   übergebenen DbContext. Ein eigener Kontext mit eigenem Commit könnte
   Daten zurücklassen, wenn später ein anderes Modul scheitert.

Prüfe anschließend, dass Anna lokal A9 ist und den Sieg behält. Vergleiche
auch Ben und Chris. Beide hatten ursprünglich acht Punkte. Wenn du ihre
Rohwerte vertauschst, bleiben die Summen gleich. Nur der Vergleich von
Gebäuden, Karten und Tafeln pro Person deckt diesen Fehler auf.

## Tests und Abschluss

Schreibe den jeweils kleinsten passenden Test schon beim Implementieren.
Als Orientierung dienen die [Testregeln](TEST_GUIDELINES.md) und diese
konkreten Einstiege.

| Was möchtest du nachweisen? | Wo anfangen? |
|---|---|
| Die Ergebnisform überlebt spätere Einstellungsänderungen. | [ManualGameSessionTests.cs](../tests/BoardgameTracker.Core.Tests/Games/ManualGames/ManualGameSessionTests.cs) |
| Der Entwurf akzeptiert fehlende Punkte, der Abschluss braucht alle Personen. | [TerraformingMarsGameSessionTests.cs](../tests/BoardgameTracker.Core.Tests/Games/TerraformingMars/TerraformingMarsGameSessionTests.cs) |
| Nur eine offene Partie derselben Gruppe und desselben Spiels blockiert den Start. | [StartArkNovaOpenSessionTests.cs](../tests/BoardgameTracker.Application.Tests/Games/ArkNova/GameSessions/StartGameSession/StartArkNovaOpenSessionTests.cs) |
| Ein veralteter Stand kann weder neuere Ergebnisse ersetzen noch die Partie verwerfen. | [TerraformingMarsSessionTests.cs](../tests/BoardgameTracker.Application.Tests/Games/TerraformingMars/TerraformingMarsSessionTests.cs), insbesondere `RejectsEarlierDraftAsync` |
| Alte Dateien bleiben lesbar und ungültige Daten werden abgelehnt. | [TransferTests.cs](../tests/BoardgameTracker.Application.Tests/History/Transfer/TransferTests.cs) |
| Spielmodule bleiben voneinander unabhängig und die Oberfläche greift nicht direkt auf EF zu. | [GameModuleBoundaryTests.cs](../tests/BoardgameTracker.Application.Tests/Architecture/GameModuleBoundaryTests.cs) und [GameSessionSliceBoundaryTests.cs](../tests/BoardgameTracker.Application.Tests/Architecture/GameSessionSliceBoundaryTests.cs) |

### Die Integration deines Spiels prüfen

- [ ] Der Seeder erhält bei wiederholter Ausführung die vorhandene Identität. Der Spielschlüssel hat genau einen zuständigen Navigationshandler.
- [ ] Eine neue Partie verwendet die richtige Besetzung. Eine offene Partie wird fortgesetzt. Nach einem Navigationsfehler entsteht keine zweite Partie.
- [ ] Ein frischer DbContext lädt die benötigten Zusatzdaten für genau dieses Spiel. Ein gültiger leerer Entwurf bleibt von einer bestätigten Null unterscheidbar.
- [ ] Der Wiedereinstieg aus der Gruppenliste und nach einem Neustart berücksichtigt den Status. Pausen und die Zeit für die Wertung verfälschen die Nettozeit nicht.
- [ ] Abschluss und Korrektur beachten die Ergebnisart des Spiels. Abbrechen erhält das vorhandene Ergebnis. Veraltete Eingaben überschreiben keine neueren Änderungen.
- [ ] Der Transfer erhält historische Daten und lokale Zuordnungen. Vergleiche Rohwerte pro Person auch bei gleichen Summen. Lokale Vorgaben bleiben unverändert.

Für Build, Testausführung, Gerätefreigaben und Versionierung gilt [SETUP.md](../SETUP.md).
Halte beim Abschluss fest, welche Fälle automatisiert nachgewiesen wurden
und welche noch eine Geräteprüfung brauchen.

### Fehler anhand des Symptoms eingrenzen

| Beobachtung | Prüfe zuerst |
|---|---|
| Das Spiel taucht in der Liste auf, lässt sich aber nicht öffnen. | Vergleiche `Game.Key`, `CanHandle` und den Treffer in `GamesViewModel`. Der Seeder hat seinen Teil bereits erledigt. |
| Der Gruppentipp funktioniert. Nach einem Kaltstart fehlt die laufende Partie. | Ist `startup.Resume` gefüllt? Falls ja, prüfe die Registrierung unter `IGameSessionResumeHandler`. |
| Die richtige Page erscheint mit leerer Gruppe. | Vergleiche beim Sender und in `ApplyQueryAttributes` den Namen und den Laufzeittyp des Parameters. |
| Vor dem Speichern sind drei Zusätze sichtbar. Nach dem Neustart fehlen alle. | Prüfe zuerst die Zeilen in der Testdatenbank. Fehlen sie dort, untersuche `Add`. Existieren sie, untersuche den Ladepfad. |
| Nach dem Import stimmen die Punkte, aber Rohwerte sind vertauscht. | Vergleiche die lokale ID-Zuordnung und jede Eingabe pro Person. Bei CATAN haben Ben und Chris beide acht Punkte. |

## Welche Klassen brauche ich?

[Zurück zur Übersicht](#den-passenden-einstieg-wählen)

Unterscheide den Vertrag mit der gemeinsamen App von der konkreten Aufteilung
deines Moduls. Beispielsweise erwartet die App eine Implementierung von
`IGameSessionNavigationHandler`. In welcher Datei dein Modul die Routen
bündelt, ist dagegen eine Frage der Organisation. Die Tabellen nennen die
Klassen so, wie sie im CATAN-Beispiel heißen würden.

### Klassen nach dem Bedarf deines Spiels auswählen

| Wann? | Was dein Modul bereitstellt |
|---|---|
| Fest integriertes Spiel | Stabile Spielidentität, Registrierungseinstieg, Initialisierung der Stammdaten, Navigation und Wiederaufnahme sowie Schema und Persistenz für den Transfer. |
| Eigene Benutzeraktionen | Passende Seiten, ViewModels, Queries und schreibende Use Cases. Prüfe zuerst, welche Aktionen die gemeinsame Infrastruktur bereits abdeckt. |
| Zusätzliche persistente Felder | Passende Partiezusätze oder Teilnehmerzusätze und deren Mapping. |
| Eigene Berechnung | Eine gemeinsame fachliche Methode für alle Verwendungen. Eine eigene Klasse lohnt sich bei eigenständiger Logik. |
| Farben, Material, Einstellungen, Live-Inhalte | Nur die für dein Spiel tatsächlich verwendeten Erweiterungspunkte. |

### Konkrete Klassen am Beispiel CATAN

| Einbindung | Aufgabe der Klasse | Wer verwendet sie? |
|---|---|---|
| `CatanGame` | Fester Key, Name, Badge und Grenzen für drei bis vier Personen. | Seeder und Handler müssen sich auf dasselbe Spiel beziehen. |
| `CatanServiceCollectionExtensions` | Öffentlicher Einstieg `AddCatan()` zum Anmelden der Dienste und Routen. | `MauiProgram` beim Aufbau der App. |
| `CatanReferenceDataSeeder` | Implementiert `IDatabaseInitializationStep`. Legt den Spielstammsatz an oder gleicht seine Metadaten ab. | Die gemeinsame Datenbankinitialisierung, auch bei einer vorhandenen Installation. |
| `CatanGameSessionNavigationHandler` | Implementiert `IGameSessionNavigationHandler` und `IGameSessionResumeHandler`. | Spielauswahl, gemeinsame Navigation und App-Start. |
| `CatanRoutes` | Ordnet jedem Shell-Ziel einen konkreten Page-Typ zu. | `AddCatan()` ruft `Register()` auf. |
| `CatanPlayerColors` | Stellt die im Beispiel benötigten Farbregeln bereit. | Registrierung, Vorbereitung und Startprüfung. |

| Daten und Berechnung | Aufgabe der Klasse | Was sie nicht wissen muss |
|---|---|---|
| `CatanGameSessionPlayer` | Hält die Eingaben eines Teilnehmers und prüft beim Übernehmen deren Wertebereiche. | Welche Page die Eingaben geliefert hat. |
| `CatanConfiguration` | Implementiert `IEntityTypeConfiguration<CatanGameSessionPlayer>` und bildet Schlüssel und Beziehungen ab. | Wie viele Punkte eine Stadt einbringt. |
| `CatanScoring` | Berechnet Punkte für Vorschau und gespeicherte Ergebnisse. Die [Beispielformel](#beispiel-für-eine-berechnung-pro-person) verwendet nur die fünf Eingaben. | Ob gerade ein Dialog offen ist oder EF Änderungen verfolgt. |
| `CatanTransferSchema` | Implementiert `IGameTransferSchema`. Beschreibt und prüft den spielspezifischen Teil der Datei. | Welche lokale Spieler-ID beim Import zugeordnet wird. |
| `CatanTransferPersistence` | Implementiert `IGameTransferPersistence`. Liest und schreibt die Modulwerte im übergebenen Kontext. | Wie der Benutzer die Datei ausgewählt hat. |

### Welche Klassen an einer Benutzeraktion beteiligt sind

Die folgende Tabelle ist auch ein Bauplan für die Ordner unter
`App/Games/Catan/Features/GameSessions/`. Zu einer Page gehören hier
die XAML-Datei und ihr Code-Behind. Beides sind Teile derselben Klasse.
Das ViewModel hält den Zustand, an den XAML bindet. In der rechten Spalte
stehen die dazugehörigen Anwendungsfälle im Application-Projekt.

| Ordner und Aktion | App | Application |
|---|---|---|
| `Preparation` – Gruppe öffnen | `CatanPreparationPage` und `CatanPreparationViewModel` bauen aus den Daten pro Person ein `CatanPreparationPlayerViewModel` auf. | `CatanPreparationQuery` lädt Spiel, Gruppe, Besetzung und Vorgaben. |
| `Preparation` – Start bestätigen | Dasselbe ViewModel erzeugt aus den Zeilen einen `StartCatanGameSessionCommand`. | `StartCatanGameSessionUseCase` prüft und speichert. Das Ergebnis ist die neue ID. |
| `Running` – Zeit anzeigen und pausieren | `CatanRunningPage` und `CatanRunningViewModel` zeigen die laufende Partie. | `CatanSessionQuery` lädt den Stand. Für die gemeinsame Uhr reicht `RunningGameSessionUseCase`. |
| `Scoring` – Eingaben speichern und abschließen | `CatanScoringPage` und `CatanScoringViewModel` verwalten Eingaben, Vorschau und Siegermarkierung. | `CatanScoringUseCase` übernimmt Entwürfe und prüft beim Abschluss die endgültige Wertung. |
| `Result` – Ergebnis öffnen | `CatanResultPage` und `CatanResultViewModel` zeigen gespeicherte Rohwerte, berechnete Punkte und den bestätigten Sieg. | `CatanSessionQuery.GetResultAsync` liefert dafür die benötigten Daten. |
| Historie – Ergebnis korrigieren | Für dieselben Felder kann die Wertungsseite einen Korrekturmodus anbieten. | Orientiere dich für einen eigenen `CatanHistoryCorrectionUseCase` an Arche Nova. Der Auftrag bezieht sich auf ein abgeschlossenes Ergebnis. |

Beachte die beiden letzten Zeilen. Eine Page kann zwei Aktionen anbieten und
eine Query kann Daten für mehrere Seiten liefern. Entscheidend für die
Aufteilung ist, welche Daten und Regeln zusammengehören. Eine zweite
Lademethode in `CatanSessionQuery` erfordert weder eine zweite
Query-Klasse noch eine weitere DI-Registrierung.

### Welche vorhandenen Stellen du anfasst

| Stelle | Entscheidung für CATAN |
|---|---|
| `MauiProgram.cs` | Den öffentlichen Moduleinstieg bei den anderen Spielen aufrufen. Dort bleibt die Liste der eingebundenen Module nachvollziehbar. |
| App-Ressourcen | Neue sichtbare Texte wie „Anzahl der Siedlungen“ ergänzen. Vorhandene allgemeine Beschriftungen wiederverwenden. |
| `BoardgameTrackerDbContext` | Die Konfiguration im erkannten Assembly ablegen. Falls ein benanntes DbSet sinnvoll ist, einen modulbezogenen Teil wie `BoardgameTrackerDbContext.ArkNova.cs` anlegen. |
| `GameSession` und `GameSessionPlayer` | Für CATAN unverändert nutzen. Die existierenden Eigenschaften decken den gemeinsamen Teil ab. Gebäude, Siegpunktkarten und Tafeln kennt nur der Zusatz. |
| `GamesViewModel`, `GroupListViewModel`, `ShellNavigationService` und `AppShell` | Keine Liste mit CATAN-Seiten ergänzen. Prüfe den Handler und seine Registrierung, wenn der allgemeine Weg das Modul nicht findet. |
| `HistoryTransferPersistence` | Über die beiden Transferverträge anbinden. Die Zuordnung der Wertungsdaten zur Person ist Modulwissen. |
| Tests mit expliziten Typenlisten | In [GameSessionSliceBoundaryTests.cs](../tests/BoardgameTracker.Application.Tests/Architecture/GameSessionSliceBoundaryTests.cs) nach `InlineData` suchen. Prüfen, für welche gleichartigen neuen Use Cases dieselbe Prüfung gelten soll. Daneben gibt es Tests, die den Quellbaum selbst durchsuchen. |

### Welche Klassen du erst bei einer zusätzlichen Spielregel brauchst

- **Regelstand pro Partie.** Für [variable Regeln](#variable-regeln-historisch-erhalten)
  kann ein Partiezusatz sinnvoll sein. Für das CATAN-Basisspiel reichen
  der allgemeine Partiekopf und die Teilnehmerzusätze.
- **Material.** TFM verwaltet auswählbare Pläne mit eigener Identität.
  Die Anzahl der Siedlungen braucht weder eine Materialseite noch eine
  eigene ID pro Spielfigur.
- **Einstellungen.** Eine eigene Einstellungsseite braucht eine Route und
  für den Einstieg über die gemeinsamen Einstellungen eine Implementierung
  von `IGameSettingsNavigation`. Eine feste Spielregel allein bietet dem
  Benutzer dort noch keine Auswahl.
- **Live-Anzeige.** Ein eigener Fortschritt mit einer Aktion wie „Nächste
  Generation“ kann `ILiveGameExtension` und einen spielspezifischen
  Schreibvorgang erfordern. Prüfe zuerst, was die gemeinsame Zeitanzeige
  bereits leistet. Eine zusätzliche Plattformansicht ist eine eigene Aufgabe.
