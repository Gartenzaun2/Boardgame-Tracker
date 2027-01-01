# Terraforming Mars – Screens und Navigation

## 1. Geltungsbereich

Ergänzung zum [allgemeinen Wireframe](../../UI_WIREFRAME.md) und zum
[Designsystem](../../UI_DESIGN_GUIDE.md). Gemeinsame Header, Controls, Aktionen,
Zeitformate, Navigation und Rückziele gelten unverändert. Spielspezifische
Darstellung: [UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md). Die Skizzen sind
schematisch; fachliche Regeln stehen in [PRODUCT_SPEC.md](PRODUCT_SPEC.md).

## 2. Partie vorbereiten

- Gemeinsame Aktionszeile: **Spielplan losen**, **Spieler rotieren**, Würfel.
- Darunter Spielplan-Auswahl aus dem aktiven Katalog; kein Planbild. Ist kein Plan
  verfügbar, Hinweis auf Spieleinstellungen und Start deaktiviert. Auslosung
  nicht anbieten bzw. deaktivieren, wenn die Auswahlmenge leer ist.
- Bei aktiver Konzernerfassung je Spielerkarte ein Lookup wie beim
  Spielplan. Die Fläche zeigt **Konzern auswählen** oder den gewählten
  Namen und öffnet in beiden Fällen denselben Auswahldialog. Nur dort stehen
  Suchfeld und scrollbare dynamische Trefferliste. Ein Tap übernimmt den
  Treffer und schließt den Dialog. Zurück bricht ohne Änderung ab.
  Zulässige Treffer gemäß [Produktregel](PRODUCT_SPEC.md#konzernauswahl).
- Bei deaktivierter Erfassung entfällt das Konzernfeld ohne Leerraum. Keine
  Erfassungsswitches in der Vorbereitung. Bei Rückkehr aus Settings aktuellen
  Entwurfszustand/Verfügbarkeit aktualisieren, Zeitmessungszustand nicht zurücksetzen.

```text
[Zurück] Partie vorbereiten               [Pause/Play]*
[TFM] Gruppe
Dauer: 0:12 h*
-------------------------------------------------
Letzte Partie: 28.12.2026 18:30                >
1. Anna (95) · 2. Ben (82) · 3. Chris (74)
[ Spielplan losen ] [ Spieler rotieren ] [Würfel]
Spielplan: [ Elysium                      v ]
[1] Anna (Blau)                     [↑][↓][Palette]
    Konzern: [ Ecoline                v ]
[2] Ben (Rot)                       [↑][↓][Palette]
    Konzern: [ Konzern auswählen      v ]
...
[Zeit/Reset] [        Partie starten        ]
```

Stern markiert die allgemeinen optionalen Timingelemente. Die Startreihenfolgen-
und Farbcontrols entsprechen der gemeinsamen Partievorbereitung; die Palette
enthält nur die TFM-zulässigen Farben.

## 3. Laufende Partie

```text
[Zurück] Laufende Partie                    [Pause]
[TFM] Gruppe
Dauer: 1:32 h
-------------------------------------------------
Live-Spielanzeige                             [Ein]
Spielplan: Elysium
G3  0:26 h                 [Korr.-Icon] [Nächste Generation]
Draft: Chris → Ben → Anna
-------------------------------------------------
[1] Anna (Blau)
    Ecoline
[2] Ben (Rot)
    ...
[3] Chris (Grün)
    ...
[ Verwerfen ] [           Partie beenden       ]
```

Der Generationsstatus enthält `G` und Generationsnummer, daneben die kleinere
aktuelle Generationsdauer. Rechts kompakter destruktiv gestalteter
Korrektur-IconButton (**Vorherige Generation**) und **Nächste Generation**.
Die begrenzte Buttonbreite lässt Platz für deutliche Abstände zwischen
Nummer, Zeit und Rückkorrektur. Auf schmalen Geräten darf der Text umbrechen.
Korrektur-Icon und Accessibility-Name unterscheiden sich von der allgemeinen
Header-Zurück-Navigation. Der Korrekturbutton ist in G1 deaktiviert, sonst nach
fachlicher Verfügbarkeit unmittelbar nutzbar; keine Sicherheitsabfrage. Während der
Sperre bleibt **Nächste Generation** deaktiviert und zeigt bei gleicher Breite
**Nächste Generation (5)** bis **Nächste Generation (1)**, danach wieder den
Text ohne Zusatz.
Beide Controls bleiben bei Zeitpause nach fachlichen Regeln verfügbar.

Darunter die Draftkette mit Pfeilen oder der Startspielerhinweis
`Start: Name`. Bei ausreichender Breite eine Zeile, andernfalls nach allgemeinen
Namenskettenregeln umbrechen. Keine zusätzlichen Richtungssymbole, keine
zusätzliche Aktionsreihenfolge. Die Spielerkarten ändern ihre ursprüngliche
Sitzposition beim Generationswechsel nicht. Eine dezente Trennlinie schließt
den Generations-/Draftbereich vor den Spielerkarten ab. Ohne Generationen
entfallen Bereich, Linie und Abstände. Ohne Konzernerfassung entfällt
der jeweilige Zusatzinhalt auf den Spielerlisten.

## 4. Live-Spielanzeige (iOS)

Erweiterung der [gemeinsamen Standarddarstellung](../../UI_WIREFRAME.md#8-live-spielanzeige)
auf dem Sperrbildschirm:

<table>
<tr><td rowspan="3">BGT-Logo</td><td>[TFM]</td><td rowspan="2">G3</td><td rowspan="2">1:32</td></tr>
<tr><td>Gruppe</td></tr>
<tr><td colspan="3">Chris → Ben → Anna</td></tr>
<tr><td colspan="2">Pause</td><td colspan="2">Nächste Generation</td></tr>
</table>

Das BGT-Logo (76 pt) steht links neben allen drei Informationszeilen.
Rechts davon stehen die Spiel-Capsule und darunter der Gruppenname.
Generation und Gesamtzeit teilen sich daneben die Höhe der ersten beiden
Zeilen. Die Generationsnummer bleibt kleiner als die Gesamtzeit und steht
links von ihr.

Die dritte Zeile für Draftkette bzw. Startspieler beginnt bündig mit dem
Gruppennamen und reicht bis zum rechten Rand unter der Gesamtzeit. Auch
eine Fortsetzungszeile bleibt rechts vom Logo. Die Funktionsleiste nutzt
darunter die gesamte Breite. Bei langen Spielernamen die Draftkette auf höchstens zwei
Zeilen umbrechen, nicht übermäßig klein skalieren; Namen erst kürzen, wenn auch zwei Zeilen nicht genügen. Vollständige
Namen bzw. Kette bleiben als Accessibility-Information verfügbar. Allgemeine Zeit,
Lesbarkeit und Funktionsflächen haben Vorrang. Keine Scrollbereiche.

Die zweite Aktion in der Funktionsleiste wechselt die Generation. Sie zeigt
keinen Countdown. Ein Tap während der Sperrfrist bleibt wirkungslos. Keine Rückkorrektur und keine
laufende Generationsdauer in der Live-Anzeige. Ohne Generationserfassung
unveränderte gemeinsame Standarddarstellung.

Dynamic Island:

- **Erweitert:** aktuelle Generation zusätzlich, wenn genügend Platz besteht;
  vorhandene gemeinsame Inhalte und Aktionen gemäß verfügbarem Platz.
- **Kompakt:** nur bei sinnvoller Unterbringung Generation ergänzen, sonst unveränderte
  gemeinsame Anzeige. **Minimal:** unveränderter gemeinsamer Fallback.

## 5. Wertung und Ergebnis

**Zusatzzeile** der [Historie](../../UI_WIREFRAME.md#4-historie)

Generationszahl und Spielplan in dieser Reihenfolge ohne Icons zeigen,
z. B. **12 Generationen · Hellas**. Beide Angaben sind unabhängig optional.

Wertung: gemeinsame Spielerkarten mit je einem Ganzzahl-Punktefeld (kein
Spinner). Beim Auflösen eines Gleichstands öffnet das Info-Icon im Header
den vollständigen Hinweis zu den verbleibenden MegaCredits. Die Platzierung
bleibt frei von dauerhaftem Hilfetext und zusätzlicher Geldeingabe. Historische Bearbeitung und Löschung folgen dem [gemeinsamen Ablauf](../../UI_WIREFRAME.md#historische-bearbeitung-und-löschung); bei Korrekturen gelten die TFM-Wertungsregeln.

```text
[Zurück] Ergebnis                              [Edit]
[TFM] Gruppe
Datum mit Uhrzeit · 2:40 h
-------------------------------------------------
Start: Anna → Ben → Chris
Spielplan: Elysium
[1] Chris (Grün)                               95
    Konzern
[2] Anna (Blau)                                82
    Ecoline
[3] Ben (Rot)                                  74
    Konzern

Dauer: 2 Stunden 40 Minuten  ⓘ

▤    ━━━━━━━━━─────────────   0:10 h
G1   ━━━━━━━───────────────   0:08 h
G2   ━━━━━━━━━━━───────────   0:12 h
G3   ━━━━━━━━━━━━━─────────   0:15 h
G4   ━━━━━━━━━━━━━━━━──────   0:18 h
G5   ━━━━━━━━━━━━━━━━━━━───   0:22 h
G6   ━━━━━━━━━━━━━━━━━━━━━━   0:25 h
G7   ━━━━━━━━━━━━━━━━━━────   0:20 h
G8   ━━━━━━━━━━━━──────────   0:14 h
G9   ━━━━━━━━━─────────────   0:10 h
G10  ━━━━━─────────────────   0:06 h
```

Gemeinsame historische Startzeile und nach Placement geordnete Ergebniskarten
nutzen. Spielplan zwischen Startzeile und Spielern; Startkonzern unter dem
jeweiligen Namen. Passende gemeinsame Inhaltskapseln gemäß TFM-Designregeln.

Die gemeinsame Zeitübersicht darunter erhält die Abschnitte gemäß
[Produktregel](PRODUCT_SPEC.md). Das Beispiel zeigt das kompakte Layout mit
Klemmbrett (`▤`) und den Kürzeln `G1` bis `G10`. Im Layout für zwei bis
drei Abschnitte stehen ausgeschriebene Namen wie **Verwaltungszeit** und
**Generation 1** oberhalb der jeweiligen Balken. Im kompakten Layout erklärt
die Info-Aktion die angezeigten Symbole und Kürzel. Ohne Generationsdaten
bleibt die Gesamtdauer im Header.

## 6. Spieleinstellungen und Katalogverwaltung

1. **Allgemein** – **Spiel anzeigen**, **Live-Spielanzeige**
2. **Partieerfassung** – **Konzerne erfassen**, **Generationen erfassen**,
   **Drafting** (nur bei aktiver Generationserfassung)
3. **Spielmaterial** – **Sprache**, **Spielpläne verwalten**, **Konzerne verwalten**

Beide Listen folgen der [gemeinsamen Katalogverwaltung](../../UI_WIREFRAME.md#material--und-katalogverwaltung).

Spielplanverwaltung: offizielle und eigene Einträge mit aktueller Aktivierung;
bei auswählbaren Plänen individuelle Switches. Eigene Pläne über separate
Anlegen-/Bearbeiten-Aktion, nur Name als Eingabe, Archivieren im eigenen Editor.
Konzernverwaltung: gesamter Katalog, offizielle Einträge informativ und
nicht editierbar, eigene Einträge anlegen/bearbeiten/archivieren, nur Name.
Keine Filterung nach Erweiterungen oder Eingabe zusätzlicher Metadaten.
Archivierte Nutzerinhalte bei Bedarf einblendbar und als archiviert erkennbar.
Historische Referenzen bleiben davon unabhängig. Gemeinsame Settings-, Listen-,
Editierdialoge und Navigationsmuster verwenden.
