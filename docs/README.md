# Boardgame Tracker – Dokumentationslandkarte

## Zweck

Diese Datei definiert nur die Zuständigkeiten der Projektdokumentation.
Sie enthält keine Fachregeln, sondern legt fest, **welches Dokument welche
Information kanonisch besitzt**.

- Jede dauerhafte Regel hat genau eine kanonische Quelle.
- Allgemeine Regeln stehen unter `docs/`, Spielergänzungen unter
  `docs/Games/<GameName>/`.
- Sollzustand, technische Schuld und historische Evidenz bleiben getrennt.
- Neue Markdown-Dateien entstehen nur bei einer echten neuen Verantwortung.

## Ein Spiel implementieren

[Ein eigenes Spielmodul implementieren](GAME_IMPLEMENTATION_GUIDE.md) zeigt,
welche vorhandenen Klassen du verwenden kannst und wann du eigene benötigst.
CATAN veranschaulicht die Entscheidungen von der Wertung bis zum Transfer.
Die verbindlichen Vorgaben bleiben in den jeweiligen Fachdokumenten.

## Generalisierungstest

Vor Inhalt unter `docs/Games/<GameName>/` fragen:

> Würde dieselbe Regel für jedes zukünftige Spiel gelten – oder für jedes Spiel,
> das dieses allgemeine Konzept verwendet?

Wenn ja, gehört sie ins allgemeine Dokument. Spielspezifisch ist Inhalt nur bei
konkreten Spielwerten/-typen/-screens/-abläufen, bewusst abweichbaren
Spielentscheidungen oder Status/Forschung genau dieses Spiels.

Bei relevanter unklarer Zuordnung mit Produkt-, Architektur-, Persistenz- oder
erheblicher UX-Auswirkung wird der Entwickler gefragt.

## Kanonische Dokumente

| Dokument | Zuständigkeit | Nicht zuständig für |
|---|---|---|
| `PRODUCT_SPEC.md` | gewünschtes aktuelles Produktverhalten | Layout, Persistenz, Architektur |
| `ARCHITECTURE.md` | Schichten, Modulgrenzen, Abhängigkeiten, DI, Extension Points und Architekturschutz | Produktabläufe, UI-Layout, Historie |
| `DATA_MODEL.md` | Domain-/Persistenzmodell, Identität, Ladeumfang und Invarianten | UI, Workflows, Setup |
| `CODE_GUIDELINES.md` | Code/XAML/Async/Naming/Kommentare/Fehlerbehandlung | Produkt, Facharchitektur, Screenlayout |
| [TEST_GUIDELINES.md](TEST_GUIDELINES.md) | Testmethodik, Testcode, Daten, Isolation und Integration | allgemeiner Codestil, Schichtgrenzen, Runner und Ausführungsfreigaben |
| `UI_DESIGN_GUIDE.md` | Designsystem, Themes, Tokens, Interaction, Accessibility, visuelle Asset-Aufbereitung | konkrete Screens, Produktlogik |
| `UI_WIREFRAME.md` | Screens, Controls, Maße, Navigation, Screen-/Modalzustände, Wireframes und Pflege visueller Referenzen | Fachvalidierung, Speicherlogik, Styles |
| `IMPORT_EXPORT.md` | Format, Versionierung, Validierung, Matching, Commit/Transfer | Screenlayout, allgemeine UI-Regeln |
| `THIRD_PARTY_LICENSE_POLICY.md` | Dependency- und Lizenz-/NOTICE-Regeln | Inventar, allgemeine Release-Anleitung |
| `TODO.md` | Soll-/Ist-Abweichungen bestehender Features, Fehler, technische Schulden, technische Nacharbeiten und offene technische Nachweise | neue oder erweiterte Produktfeatures, Wunschliste, Historie |
| `ROADMAP.md` | zukünftige Produktfeatures und funktionale Erweiterungen, neue Spielmodule, Prioritäten, grobe Aufwandsschätzungen und offene produktfachliche Entscheidungen | technische Schulden, technische Aufgaben, aktueller Sollzustand, Historie |

## Spielspezifische Ergänzungen

Ein Spiel ergänzt dieselben Dokumentfamilien unter `docs/Games/<GameName>/`,
typischerweise `PRODUCT_SPEC.md`, `ARCHITECTURE.md`, `DATA_MODEL.md`,
`UI_DESIGN_GUIDE.md`, `UI_WIREFRAME.md` und bei eigenem Transferschema
`IMPORT_EXPORT.md`.

Bei einer konkreten Spielaufgabe gilt zuerst die allgemeine Quelle und ergänzend
die gleichnamige Spielergänzung, sofern sie existiert.

Sie ersetzen die allgemeinen Quellen nicht, sondern enthalten nur die konkrete
Spielausprägung. `Games/ManualGames/` beschreibt als ein Modul die gemeinsamen
Regeln aller benutzerdefinierten Spiele, nicht ein technisches Modul pro Spiel.
Spezialdokumente entstehen nur bei einer eigenen dauerhaften Verantwortung,
z. B. Forschungs- oder Integrationsstatus.

Visuelle Referenzen folgen derselben allgemeinen bzw. spielspezifischen
Zuständigkeit wie die zugehörigen Wireframes. Textbasierte Wireframes stehen
direkt in der jeweiligen `UI_WIREFRAME.md`; notwendige ergänzende Mockup-Dateien
liegen relativ dazu unter `mockups/` und werden dort verlinkt. Die Regeln zu
Formatwahl und Pflege stehen in [UI_WIREFRAME.md](UI_WIREFRAME.md). Für
Arbeitsmaterial gelten weiterhin die Archivregeln in [SETUP.md](../SETUP.md).

## Repository-nahe Dokumente

- `../AGENTS.md`: Arbeitsregeln und Routing für Coding Agents.
- `../README.md`: menschlicher Einstieg und kurze Projektorientierung.
- `../SETUP.md`: Setup, Build, Tests, Entwicklungsdatenbank, Versionierung, Lieferung und externes Arbeitsmaterial.
- `../CHANGELOG.md`: historische Änderungen.

Keine dieser Dateien ersetzt eine fachliche kanonische Spezifikation.

## Status, Tools und Historie

Kanonische Spezifikationen beschreiben den **aktuellen gewünschten Zustand**.
Das gilt für Produkt-, Architektur-, Datenmodell-, UI-, Import-/Export- und weitere
Soll-Dokumente einschließlich ihrer Spielergänzungen. Sie enthalten keine offenen
technischen Statusnotizen wie „offen“, „noch nicht umgesetzt“, „Follow-up“ oder
„TODO“.

`docs/TODO.md` ist die **technische Aufgabenliste**. Sie sammelt Abweichungen
bestehender Features vom aktuell geltenden Sollzustand, Fehler, technische
Schulden, technische Nacharbeiten und offene technische Nachweise. Auch rein
technische Verbesserungen ohne neues Produktverhalten gehören ausschließlich
dorthin.

`docs/ROADMAP.md` ist die **Produkt-Roadmap**. Sie sammelt zukünftige Features
und funktionale Erweiterungen, die Nutzern einen neuen oder zusätzlichen Nutzen
bringen, sowie offene produktfachliche Entscheidungen zu diesen Vorhaben.
Dazu gehören auch bereits als späteres Ziel dokumentierte, aber noch nicht
beauftragte Features. Sie enthält keine eigenständigen technischen Aufgaben und
ist keine Implementierungsfreigabe.

**Abgrenzung:** Muss etwas repariert, technisch vervollständigt oder verbessert
werden, damit bestehendes Verhalten seinem Soll entspricht oder technisch
tragfähig bleibt, gehört es in `TODO.md`. Soll die App zukünftig etwas Neues
oder fachlich Zusätzliches können, gehört es in `ROADMAP.md`. Beispielsweise
gehört ein fehlender Plattformnachweis in die TODO-Liste, ein neues Widget in
die Roadmap. Dass ein neues Feature technische Umsetzung benötigt, macht es
nicht zu einem technischen TODO. Technische Arbeiten zu einem neuen Feature
werden bei dessen Beauftragung geplant; nur bewusst zurückgestellte technische
Nacharbeiten kommen in die TODO-Liste.

Vor Umsetzung eines Roadmap-Features werden die offenen Produktentscheidungen
geklärt und die zuständigen kanonischen Spezifikationen aktualisiert. Erledigte
Einträge werden aus beiden Listen entfernt; relevante Historie gehört in
Git/`CHANGELOG.md`.

Dokumentation unter `tools/` beschreibt nur Werkzeug, Bedienung oder Reproduktion.
Reports und Messungen sind Evidenz, keine Quelle für aktuellen Produkt- oder
Architekturzustand.

## Vor neuer oder geänderter Dokumentation

1. Welche Verantwortung beschreibt der Inhalt?
2. Welche bestehende kanonische Datei besitzt sie bereits?
3. Allgemein oder wirklich spielspezifisch?
4. Sollzustand, technisches TODO, zukünftiges Produktfeature, How-to oder historische Evidenz?
5. Braucht es wirklich eine neue Datei?

Eine neue Datei ist nur gerechtfertigt, wenn ihre Verantwortung eigenständig,
dauerhaft wiederkehrend und in keiner bestehenden Quelle sinnvoll aufgehoben ist.
