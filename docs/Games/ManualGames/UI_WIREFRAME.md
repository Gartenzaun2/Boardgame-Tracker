# Manuelle Spiele – Screens und Navigation

Gemeinsame Header, Capsule-Geometrie, Themes, PlayerColor-Flächen, Textkontraste, Touchflächen, Buttons, `SelectionDialog`, Sicherheitsdialoge und Zurück-Navigation gelten unverändert gemäß [../../UI_WIREFRAME.md](../../UI_WIREFRAME.md) und [../../UI_DESIGN_GUIDE.md](../../UI_DESIGN_GUIDE.md). Keine eigenen Theme-Tokens. Wertungsregeln stehen in [PRODUCT_SPEC.md](PRODUCT_SPEC.md), nicht hier.

## 1. Spiel anlegen / Einstellungen

**Spiel anlegen** öffnet den ManualGames-Editor; Bearbeiten ist nur unter **Einstellungen → Spiele verwalten → [manuelles Spiel]** erreichbar. Alle Eingaben stehen auf derselben scrollbaren Spielanlage-/Bearbeitungsseite. **Allgemein**, **Wertung** und **Partievorbereitung** sind gleichwertige, rein strukturelle Abschnittsüberschriften mit dem gemeinsamen Stil `SettingsSectionTitle`:

- **Allgemein:** Spielname, kurzer Capsule-Tag, Min-/Max-Spielerzahl. Beim Bearbeiten steht **Spiel anzeigen** zuerst.
- **Wertung:** Abschnitt mit Ergebnisart, Punkteart und den gerade relevanten Folgeoptionen.
- **Partievorbereitung:** Abschnitt mit den unabhängigen Schaltern **Spielerreihenfolge erfassen** und **Spielerfarben erfassen**.

Die Abschnitte besitzen keine Navigation, Chevrons oder eigenen Unterseiten. Alle Werte gehören zum selben Entwurf und werden mit dessen abschließendem **Speichern** übernommen. **Spiel löschen** ist beim Bearbeiten nur ohne Partien verfügbar, andernfalls gesperrt. Die Spieleübersicht erhält keinen Bearbeiten-Stift.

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

Unterseitenheader **Partie vorbereiten**, Capsule mit konfiguriertem Tag, Gruppenname, Divider; Würfelicon rechts **nur** bei erfasster Reihenfolge.

1. **Letzte Partie** ohne Ergebniskarte, immer Datum; falls vorhanden vollständige Plätze, sonst Pokal + Gewinner, sonst gemeinsames Gewonnen-/Verloren-Ergebnis, sonst individuelle oder gemeinsame Punkte. Bei kooperativen Partien können vorhandene Punkte zusätzlich zum Ausgang angezeigt werden. Bei vielen Teilnehmern dürfen die Textbestandteile umbrechen. Bei fehlender Historie „Noch keine Partie“.
2. **Reihenfolge rotieren** nur bei aktiver Reihenfolgeerfassung; Würfel rotiert zu einem zufälligen Startspieler.
3. Spieler in Karten: Name, Kreis mit Positionsnummer bzw. leer bei nicht erfasster Reihenfolge, optional Palette und Hoch/Runter (Grenzaktionen deaktiviert). Ohne Reihenfolgeerfassung alphabetisch, keine Änderungsknöpfe. Bei Farboption sind **ganze Karten** mit der jeweiligen `PlayerColor`-Fläche und passendem Kontrasttext eingefärbt; ansonsten neutrale Karten. Farbpalette nach gemeinsamem Muster einschließlich Farbtausch.
4. Unten **Starten** als Primary.

## 3. Laufende Partie

Unterseitenheader **Partie**, Capsule, Gruppe, kompakte Spieldauer im gemeinsamen Header; Startzeit höchstens als kompakte Metainformation. Darunter dieselben Spieler-Karten ohne Aktionen (optionale Farben und Reihenfolgenummern). Unten **Partie verwerfen** (Danger/Secondary) **links neben** **Partie beenden** (Primary) rechts; Verwerfen nur nach Sicherheitsdialog.

## 4. Wertung: Punkte und kooperativer Ausgang

Unterseitenheader **Wertung**, Capsule, Gruppe. Bei individueller Punkteerfassung: Spieler-Karten mit Name und direktem numerischem Ganzzahlfeld je Teilnehmer, **ohne** Hoch/Runter, Spinner oder Reihenfolgekreise. Optional vollflächige PlayerColor-Flächen. Bei gemeinsamen Punkten: **ein** entsprechend beschriftetes Ganzzahlfeld für die gesamte Partie, keine individuellen Punktfelder.

Für **Kooperativ** steht oberhalb der gegebenenfalls benötigten Punktefelder der Switch **Gewonnen**: eingeschaltet = gemeinsam gewonnen, ausgeschaltet = gemeinsam verloren. Switch und Punkte gehören **zu derselben Wertungsseite**; es gibt keine weitere Auswahlseite und keinen gesonderten Bestätigungsdialog. Ohne Punkte erscheint nur der Switch. Die Primäraktion lautet **Wertung abschließen** und führt direkt zum Ergebnis. Bei konfigurierter Punkteerfassung ist sie deaktiviert, solange das gemeinsame Feld oder ein Spielerfeld leer bzw. ungültig ist.

Für **Nur erfassen** erscheint nur bei individueller Punkteerfassung die Punkteingabe mit **Wertung abschließen**. Ohne Punkte folgt direkt das Ergebnis.

Für **Sieger** oder **Platzierungen** zeigt die Punkteingabe die Primäraktion **Weiter**, falls ein weiterer Schritt benötigt wird, sonst **Wertung abschließen**. Die Aktion ist deaktiviert, bis alle konfigurierten Punkte gültig eingegeben sind.

## 5. Genau eine bedingte Auswahlseite für kompetitive Ergebnisse

- **Sieger auswählen:** Nur bei manueller Siegerermittlung ohne Platzierung. Alle Spieler als gemeinsames Mehrfachauswahlmuster (Checkbox/ausgewählte Fläche), kein Reihenfolgekreis, kein zusätzlicher Platz-Dialog. Genau ein markierter Sieger, bei erlaubtem Gleichstand mehrere.
- **Plätze zuordnen:** Nur bei manueller vollständiger Platzierung. Alle Spieler und wählbare Platz-Chips `1..n`, keine Reihenfolgekreise. Alle Spieler benötigen einen Platz; Gleichstände nur falls erlaubt.
- **Sieger-Gleichstand auflösen:** Nur bei automatisch ermitteltem Sieger und punktgleicher bester Punktzahl. Eine oder – falls erlaubt – mehrere Personen **nur aus diesem Kandidatenkreis** wählen. Andere Spieler sind nicht bearbeitbar; keine allgemeine Rangmaske.
- **Platz-Gleichstände auflösen:** Nur bei automatisch vollständiger Platzierung und Punktgleichstand. Arche-Nova-Muster mit Platzgruppen und ca. 32-dp-Chips; je Scoreblock nur seine ursprünglichen Platzpositionen verfügbar, Punkte rechts, keine Pfeile/Drag-and-drop/Reihenfolgekreise. Andere Scoreblöcke unverändert.

Die letzte Auswahl bietet **Wertung abschließen** und führt unmittelbar zum Ergebnis. Ohne benötigten Wertungsschritt folgt direkt das Ergebnis. Eine offene Wertung kann sicher verworfen oder später fortgesetzt werden.

## 6. Ergebnis und Korrektur

Header **Ergebnis**, Capsule, Gruppe, Datum und Dauer; bei historisch erfasster `Order` die gemeinsame Startreihenfolge-Metazeile, sonst keine. Ergebnisliste zeigt alle tatsächlich gespeicherten Punkte und volle Plätze oder eine reine Siegerkennzeichnung mit Pokal. Bei kooperativer Wertung zeigt sie **Gemeinsam gewonnen** oder **Gemeinsam verloren** und, wenn vorhanden, **eine gemeinsame Punktzahl** oder **individuelle Punktzahlen**; keine Pokalmarkierung für individuelle Sieger und keine Plätze. Ohne Werte nur Teilnehmer. Keine Reihenfolgekreise in der Wertung oder Ergebnisliste. Optional eingefärbte Spielerflächen.

**Fertig** verlässt das Ergebnis; historisch geöffnet erscheint dieselbe Seite mit gemeinsamem Edit-Icon. Historische Korrektur verwendet denselben Wertungsablauf für die vorhandenen Ergebnisarten; insbesondere bleibt bei kooperativen Partien der **Gewonnen**-Switch samt ursprünglich vorhandener Punkteart bearbeitbar. Danach **Korrektur speichern**.
