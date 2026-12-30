# Arche Nova – Architektur

## 1. Geltungsbereich

Diese Datei ergänzt [docs/ARCHITECTURE.md](../../ARCHITECTURE.md) nur um
Arche-Nova-spezifische Architekturentscheidungen. Allgemeine Modul-, Composition-,
Persistenz-, Content-, UI- und Transferregeln werden nicht wiederholt.

## 2. Modul und Composition

[Modulkürzel](../../CODE_GUIDELINES.md) `an`, etwa `anSessionPlayer` für
`ArkNovaGameSessionPlayer`.

Arche Nova liegt vollständig unter `Games/ArkNova/` in Core, Application und App.

Arche Nova ergänzt nur den Teilnehmer. `ArkNovaGameSessionPlayer.SessionPlayer`
verweist auf den allgemeinen Teilnehmer mit demselben Schlüssel. Für die
gesamte Partie genügt `GameSession`.

`Application/Games/ArkNova/Persistence/BoardgameTrackerDbContext.ArkNova.cs`
erweitert den gemeinsamen partial DbContext. Wegen des Partial-Typs verwendet die
Datei technisch den allgemeinen Persistence-Namespace; Ownership bleibt durch den
Pfad im Ark-Nova-Modul bestimmt.

Felder und Constraints: [DATA_MODEL.md](DATA_MODEL.md).

## 3. Registrierung und Navigation

`AddArkNova()` ist der öffentliche Modul-Einstieg für den App-Composition-Root.

Das Modul registriert intern unter anderem:

- `ArkNovaReferenceDataSeeder` als `IDatabaseInitializationStep`;
- `ArkNovaRoutes`;
- `ArkNovaGameSessionNavigationHandler` für Navigation/Resume;
- seine spielabhängigen Application-/UI-Komponenten.

Beim Resume stellt der Navigation-Handler zusätzlich den Arche-Nova-Spiel- und
Gruppenkontext der Zielseite wieder her.

Der allgemeine Host kennt diese internen Typen nicht einzeln.

## 4. Fachliche Slices

Arche Nova trennt insbesondere:

```text
Preparation
Scoring
Results
History
SpecialCards
Settings
Content
PhotoRecognition
```

Live-Scoring und historische Completed-Korrektur bleiben getrennte Schreibpfade.
Gemeinsam nutzbare Ergebnisprojektionen liegen im Results-Bereich und bleiben
lesend.

Produktregeln: [PRODUCT_SPEC.md](PRODUCT_SPEC.md).

## 5. Game Content

Arche Nova implementiert Game Content mit:

```text
Application/Games/ArkNova/Content/content.json
ArkNovaContentCatalog
ArkNovaContent
ArkNovaUserContent
```

Stabile Contentidentitäten sind Spezialkarten-GUID und Zooplannummer.
`ArkNovaUserContent` speichert veränderliche Nutzernamen; fachlicher Kartenzustand
bleibt im Domainmodell.

Datenmodell: [DATA_MODEL.md](DATA_MODEL.md).

## 6. History-Transfer

Arche Nova implementiert die allgemeinen Transfer-Erweiterungspunkte innerhalb
`Application/Games/ArkNova/`.

Allgemeines Format, Matching und Commit:
[../../IMPORT_EXPORT.md](../../IMPORT_EXPORT.md).

Arche-Nova-Schema, Validierung und Spezialkartenreferenzen:
[IMPORT_EXPORT.md](IMPORT_EXPORT.md).

## 7. Fotoerkennung

Fotoerkennung ist ein Arche-Nova-Modul.

Produktionspfad:

```text
MAUI/App
-> IArkNovaVisionEngine in Application
-> stabile C-ABI
-> gemeinsamer nativer C++/OpenCV-Kern
```

Produktiver nativer Code liegt unter
`App/Games/ArkNova/PhotoRecognition/Native`; Windows/OpenCvSharp bleibt
Referenz-/Regressionstool unter `tools/Games/ArkNova/`.

Der CV-Pfad besitzt keinen eigenen Persistenzweg. Vom in
[PRODUCT_SPEC.md](PRODUCT_SPEC.md) definierten Review-Flow übergebene Werte laufen
über den normalen Application-Speicherpfad. Bilder und Confidence-Werte werden nicht
als historische Partiedaten persistiert.

Forschungs-/Integrationsstatus: [CV_STATUS.md](CV_STATUS.md). Native Technik:
`tools/Games/ArkNova/NativeVisionSpike/README.md`.

## 8. Lokaler Bilderkennungsdatensatz

`Application/Games/ArkNova/PhotoDataset` verantwortet lokale Dataset-Persistenz,
Deduplizierung, Snapshot-/Ground-Truth-Invarianten und Export. Der App-Adapter
übernimmt Bildnormalisierung und das vom Systembackup ausgeschlossene Verzeichnis;
eine spielübergreifende Dataset-Infrastruktur gibt es nicht.

Der Review-Flow sammelt erst nach der Recognition, der reguläre Scoring-Abschluss
friert Ground Truth erst nach erfolgreichem Datenbank-Commit ein. Dataset-Fehler
werden isoliert geloggt und blockieren den produktiven Ablauf nicht; Dataset-Daten
gehören weder zu historischen Partiedaten noch zum History-Transfer.

## 9. Bekannte Abweichungen

Bekannte Abweichungen vom gewünschten Architekturzustand stehen ausschließlich in
[`docs/TODO.md`](../../TODO.md) und gelten nicht als Architektur-Ausnahmen.
