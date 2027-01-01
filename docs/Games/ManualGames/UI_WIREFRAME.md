# Manuelle Spiele – Screens und Navigation

Gemeinsame Header, Capsule-Geometrie, Themes, PlayerColor-Flächen, Textkontraste, Touchflächen, Buttons, `SelectionDialog`, Sicherheitsdialoge und Zurück-Navigation gelten unverändert gemäß [../../UI_WIREFRAME.md](../../UI_WIREFRAME.md) und [../../UI_DESIGN_GUIDE.md](../../UI_DESIGN_GUIDE.md). Keine eigenen Theme-Tokens. Wertungsregeln stehen in [PRODUCT_SPEC.md](PRODUCT_SPEC.md), nicht hier.

## 1. Spiel anlegen / Einstellungen

**Spiel anlegen** öffnet den ManualGames-Editor; Bearbeiten folgt den gemeinsamen Zugängen zu den Spieleinstellungen im [allgemeinen Wireframe](../../UI_WIREFRAME.md). Alle Einstellungen stehen auf derselben scrollbaren Spielanlage-/Bearbeitungsseite. **Allgemein**, **Wertung** und **Partievorbereitung** sind gleichwertige, rein strukturelle Abschnittsüberschriften mit dem gemeinsamen Stil `SettingsSectionTitle`:

- **Allgemein:** Spielname, kurzer Capsule-Tag, Min-/Max-Spielerzahl. Beim Bearbeiten steht **Spiel anzeigen** zuerst.
- **Wertung:** Abschnitt mit Ergebnisart, Punkteart und den gerade relevanten Folgeoptionen.
- **Partievorbereitung:** Abschnitt mit den unabhängigen Schaltern **Spielerreihenfolge erfassen** und **Spielerfarben erfassen**.

Die Abschnittsüberschriften besitzen keine Navigation, Chevrons oder eigenen Unterseiten. Alle Werte gehören zum selben Entwurf und werden mit dessen abschließendem **Speichern** übernommen. **Spiel löschen** ist beim Bearbeiten nur ohne Partien verfügbar, andernfalls gesperrt. Die Spieleübersicht erhält keinen Bearbeiten-Stift.

### Erlaubte Farben

Nur bei aktiver Farberfassung folgt unter dem Schalter die Zeile
**Erlaubte Farben** mit Auswahlstand (z. B. **6 von 12**) und Chevron.
Sie öffnet einen Mehrfachauswahldialog mit dem gemeinsamen Farbkatalog,
Farbnamen, eindeutiger Auswahlmarkierung, Auswahlstand und Hinweis auf die
Mindestanzahl. Am Minimum ist nur das Abwählen gesperrt. Weitere Farben
und **Alle auswählen** bleiben verfügbar. Bei zu kleiner Auswahl nach
Änderung der Spielerzahl den Grund anzeigen und Ergänzen ermöglichen.
Bei ausgeschalteter Farberfassung entfallen Zeile und Mindestanzahlhinweis.
Die [Speicherregel](PRODUCT_SPEC.md) ergänzt eine zu kleine ausgeblendete Auswahl.

**Übernehmen** überträgt die gültige Auswahl in den Editorentwurf.
**Abbrechen** und Zurück verwerfen nur die Dialogänderungen.

### Abschnitt Wertung

Der Abschnitt nutzt die gemeinsamen Einstellungszeilen, Lookups und Switches ohne zusätzliche dekorative Karten. Jede `SettingsRow` zeigt ihre Beschriftung links und den Lookup bzw. Switch rechts in derselben Zeile. Die drei Lookups bleiben rechtsbündig, auch bei langen Texten oder großer Systemschrift. Beschriftungen und Auswahlwerte dürfen umbrechen und die Zeilenhöhe vergrößern; der Lookup wechselt dabei nie unter die Beschriftung. Das Info-Icon steht direkt hinter der Beschriftung „Ergebnisart“ im linken Zeilenbereich:

1. **Ergebnisart**: stets sichtbarer Lookup mit **Nur erfassen**, **Kooperativ**, **Sieger** und **Platzierungen**. **Unmittelbar hinter der Beschriftung „Ergebnisart“** steht ein bedienbares Info-Icon. Dessen Popup erklärt **alle vier** Optionen kurz und unabhängig von der aktuellen Auswahl.
2. **Punkte**: stets sichtbarer Lookup mit **Keine**, **Pro Spieler** und bei Ergebnisart **Kooperativ** zusätzlich **Gemeinsam**. Bei anderen Ergebnisarten wird „Gemeinsam“ nicht angeboten.
3. **Negative Punkte erlauben**: Switch **nur** bei Punkteart „Pro Spieler“ oder „Gemeinsam“ sichtbar.
4. **Gleichstände erlauben**: Switch **nur** bei Ergebnisart „Sieger“ oder „Platzierungen“ sichtbar.
5. **Wertung aus Punkten**: Lookup mit **Manuell**, **Höchste gewinnt**, **Niedrigste gewinnt**, **nur** bei Sieger/Platzierungen **und** Punkten „Pro Spieler“ sichtbar.

Die Standardauswahl beim Neuanlegen ist **Platzierungen + Pro Spieler + negative Punkte erlaubt + Gleichstände erlaubt + Höchste gewinnt**. Alle anderen abhängigen Zeilen werden **ausgeblendet statt deaktiviert**. Die beiden immer sichtbaren Lookups behalten ihre feste Position; Änderungen der Ergebnisart erfolgen über den gemeinsamen `SelectionDialog`, sodass die darunterliegenden Zeilen erst nach Schließen der Auswahl angepasst werden. Der Editor führt beim Speichern keine ungültigen, durch die Auswahl verdeckten Kombinationen weiter.

Info-Icons müssen auch bei schmalen Geräten und großer Systemschrift bedienbar sein. Lookup-Beschriftungen dürfen umbrechen; der ausgewählte Wert bleibt als eigene Auswahlfläche gut erkennbar. Die gemeinsamen Touchflächen- und Accessibility-Regeln gelten unverändert.

## 2. Partie vorbereiten

Gemeinsame Partievorbereitung ohne spielspezifische Auslosungsaktion. Bei nicht erfasster Reihenfolge alphabetische Spieleranzeige ohne Positionsnummer oder Reihenfolgeaktionen; bei nicht erfassten Farben neutrale Karten ohne Palette. Inline-Farbwahl gemäß gemeinsamem Muster und konfigurierter Teilmenge des 12er-Katalogs einschließlich Farbtausch.

## 3. Laufende Partie

Gemeinsame laufende Partie mit optional erfassten Farben und Reihenfolgenummern; keine spielspezifischen Zusatzinformationen.

## 4. Wertung: Punkte und kooperativer Ausgang

Unterseitenheader **Wertung**, Capsule, Gruppe. Bei individueller Punkteerfassung: Spieler-Karten mit Name und direktem numerischem Ganzzahlfeld je Teilnehmer, **ohne** Hoch/Runter, Spinner oder Reihenfolgekreise. Optional vollflächige PlayerColor-Flächen. Bei gemeinsamen Punkten: **ein** entsprechend beschriftetes Ganzzahlfeld für die gesamte Partie, keine individuellen Punktfelder.

Für **Kooperativ** steht oberhalb der gegebenenfalls benötigten Punktefelder der Switch **Gewonnen**: eingeschaltet = gemeinsam gewonnen, ausgeschaltet = gemeinsam verloren. Switch und Punkte gehören **zu derselben Wertungsseite**; es gibt keine weitere Auswahlseite und keinen gesonderten Bestätigungsdialog. Ohne Punkte erscheint nur der Switch. Die Primäraktion lautet **Wertung abschließen** und führt direkt zum Ergebnis. Bei konfigurierter Punkteerfassung ist sie deaktiviert, solange das gemeinsame Feld oder ein Spielerfeld leer bzw. ungültig ist.

Für **Nur erfassen** erscheint nur bei individueller Punkteerfassung die Punkteingabe mit **Wertung abschließen**. Ohne Punkte folgt direkt das Ergebnis.

Für **Sieger** oder **Platzierungen** zeigt die Punkteingabe die Primäraktion **Weiter**, falls ein weiterer Schritt benötigt wird, sonst **Wertung abschließen**. Die Aktion ist deaktiviert, bis alle konfigurierten Punkte gültig eingegeben sind.

## 5. Genau eine bedingte Auswahlseite für kompetitive Ergebnisse

- **Sieger auswählen:** Nur bei manueller Siegerermittlung ohne Platzierung. Alle Spieler mit markierbarer **Sieger**-Fläche der gemeinsamen Platzierungsauswahl, kein Reihenfolgekreis, kein zusätzlicher Platz-Dialog. Genau ein markierter Sieger, bei erlaubtem Gleichstand mehrere.
- **Plätze zuordnen:** Nur bei manueller vollständiger Platzierung. Alle Spieler und wählbare Platz-Chips `1..n`, keine Reihenfolgekreise. Alle Spieler benötigen einen Platz; Gleichstände nur falls erlaubt.
- **Sieger-Gleichstand auflösen:** Nur bei automatisch ermitteltem Sieger und punktgleicher bester Punktzahl. Eine oder – falls erlaubt – mehrere Personen **nur aus diesem Kandidatenkreis** wählen. Andere Spieler sind nicht bearbeitbar; keine allgemeine Rangmaske.
- **Platz-Gleichstände auflösen:** Nur bei automatisch vollständiger Platzierung und Punktgleichstand. Gemeinsame Platzierungsauswahl mit Platzgruppen und ca. 32-dp-Chips; je Scoreblock nur seine ursprünglichen Platzpositionen verfügbar, Punkte rechts, keine Pfeile/Drag-and-drop/Reihenfolgekreise. Andere Scoreblöcke unverändert.

Die letzte Auswahl bietet **Wertung abschließen** und führt unmittelbar zum Ergebnis. Ohne benötigten Wertungsschritt folgt direkt das Ergebnis. Eine offene Wertung kann sicher verworfen oder später fortgesetzt werden.

## 6. Ergebnis und Korrektur

Gemeinsame Ergebnisansicht einschließlich optionaler Startreihenfolge.
Bei bekannter positiver Verwaltungsdauer folgt unter den Spielergebnissen die
gemeinsame Zeitübersicht mit ausgeschriebener **Dauer** und zwei Balken für
**Verwaltungszeit** und **Spielzeit**. Bei null oder unbekannter
Verwaltungsdauer bleibt die Gesamtdauer allein im Header.

Ergebnisliste zeigt alle tatsächlich gespeicherten Punkte und volle Plätze oder eine reine Siegerkennzeichnung mit Pokal. Bei kooperativer Wertung zeigt sie **Gemeinsam gewonnen** oder **Gemeinsam verloren** und, wenn vorhanden, **eine gemeinsame Punktzahl** oder **individuelle Punktzahlen**; keine Pokalmarkierung für individuelle Sieger und keine Plätze. Ohne Werte nur Teilnehmer. Keine Reihenfolgekreise in der Wertung oder Ergebnisliste. Optional eingefärbte Spielerflächen.

**Fertig** verlässt das Ergebnis; historische Bearbeitung und Löschung folgen dem [gemeinsamen Ablauf](../../UI_WIREFRAME.md#historische-bearbeitung-und-löschung). Historische Korrektur verwendet denselben Wertungsablauf für die vorhandenen Ergebnisarten; insbesondere bleibt bei kooperativen Partien der **Gewonnen**-Switch samt ursprünglich vorhandener Punkteart bearbeitbar. Danach **Korrektur speichern**.
