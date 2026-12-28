# Terraforming Mars – Screens und Navigation

## 1. Geltungsbereich

Ergänzung zum [allgemeinen Wireframe](../../UI_WIREFRAME.md) und zum
[Designsystem](../../UI_DESIGN_GUIDE.md). Gemeinsame Header, Controls, Aktionen,
Zeitformate, Navigation und Rückziele gelten unverändert. Spielspezifische
Darstellung: [UI_DESIGN_GUIDE.md](UI_DESIGN_GUIDE.md). Die Skizzen sind
schematisch; fachliche Regeln stehen in [PRODUCT_SPEC.md](PRODUCT_SPEC.md).

## 2. Partie vorbereiten

- Gemeinsame Aktionszeile: **Plan losen**, **Spieler rotieren**, Würfel.
- Darunter Spielplan-Auswahl aus dem aktiven Katalog; kein Planbild. Ist kein Plan
  verfügbar, Hinweis auf Spieleinstellungen und Start deaktiviert. Auslosung
  nicht anbieten bzw. deaktivieren, wenn die Auswahlmenge leer ist.
- Bei aktiver Corporation-Erfassung je Spielerkarte ein Lookup wie beim
  Spielplan. Die Fläche zeigt **Corporation auswählen** oder den gewählten
  Namen und öffnet in beiden Fällen denselben Auswahldialog. Nur dort stehen
  Suchfeld und scrollbare dynamische Trefferliste. Ein Tap übernimmt den
  Treffer und schließt den Dialog. Zurück bricht ohne Änderung ab.
  Zulässige Treffer gemäß [Produktregel](PRODUCT_SPEC.md#corporation-auswahl).
- Bei deaktivierter Erfassung entfällt das Corporation-Feld ohne Leerraum. Keine
  Erfassungsswitches in der Vorbereitung. Bei Rückkehr aus Settings aktuellen
  Entwurfszustand/Verfügbarkeit aktualisieren, Zeitmessungszustand nicht zurücksetzen.

```text
[Zurück] Partie vorbereiten               [Pause/Play]*
[TFM] Gruppe
Dauer: 0:12*
-------------------------------------------------
Letzte Partie: Datum
1. Anna (95) · 2. Ben (82) · 3. Chris (74)
[ Plan losen ] [ Spieler rotieren ] [Würfel]
Spielplan: [ Elysium                      v ]
[1] Anna (Blau)                     [↑][↓][Palette]
    Corporation: [ Ecoline                v ]
[2] Ben (Rot)                       [↑][↓][Palette]
    Corporation: [ Corporation auswählen  v ]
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
Dauer: 1:32
-------------------------------------------------
Live-Spielanzeige                             [Ein]
Spielplan: Elysium
G3  0:26                 [Korr.-Icon] [Nächste Generation]
Draft: Chris → Ben → Anna → Chris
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

Darunter die geschlossene Draftkette mit Pfeilen oder der Startspielerhinweis
`Start: Name`. Bei ausreichender Breite eine Zeile, andernfalls nach allgemeinen
Namenskettenregeln umbrechen. Keine zusätzlichen Richtungssymbole, keine
zusätzliche Aktionsreihenfolge. Die Spielerkarten ändern ihre ursprüngliche
Sitzposition beim Generationswechsel nicht. Eine dezente Trennlinie schließt
den Generations-/Draftbereich vor den Spielerkarten ab. Ohne Generationen
entfallen Bereich, Linie und Abstände. Ohne Corporation-Erfassung entfällt
der jeweilige Zusatzinhalt auf den Spielerlisten.

## 4. Live-Spielanzeige (iOS)

Erweiterung der [gemeinsamen Standarddarstellung](../../UI_WIREFRAME.md#8-live-spielanzeige)
auf dem Sperrbildschirm:

```text
+------------------------------------------------+
| [BGT] [TFM]                              1:32  |
|       Gruppe                 G3                |
|       Chris → Ben → Anna → Chris               |
| [       Pause       ] [  Nächste Generation  ] |
+------------------------------------------------+
```

BGT-Logo (bestehende Größe 76 pt), Capsule, Gruppennamen und gemeinsame Gesamtzeit
beibehalten. Generationsnummer kleiner als Gesamtzeit, links neben dem Zeitbereich
in etwa auf Gruppenhöhe. Draftkette bzw. Startspieler als dritte Informationszeile
**neben** dem Logo, nicht eine getrennte Vollbreitenzeile unter dem Logo. Bei langen
Spielernamen die Draftkette auf höchstens zwei Zeilen umbrechen, nicht übermäßig
klein skalieren; Namen erst kürzen, wenn auch zwei Zeilen nicht genügen. Vollständige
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

Wertung: gemeinsame Spielerkarten mit je einem Ganzzahl-Punktefeld (kein
Spinner). Beim Auflösen eines Gleichstands öffnet das Info-Icon im Header
den vollständigen Hinweis zu den verbleibenden MegaCredits. Die Platzierung
bleibt frei von dauerhaftem Hilfetext und zusätzlicher Geldeingabe. Historische Bearbeitung und Löschung folgen dem [gemeinsamen Ablauf](../../UI_WIREFRAME.md#historische-bearbeitung-und-löschung); bei Korrekturen gelten die TFM-Wertungsregeln.

```text
[Zurück] Ergebnis                              [Edit]
[TFM] Gruppe
Datum · 1:53
-------------------------------------------------
Start: Anna → Ben → Chris
Spielplan: Elysium
[1] Chris (Grün)                               95
    Corporation
[2] Anna (Blau)                                82
    Ecoline
[3] Ben (Rot)                                  74
    Corporation
Zeiten
Verwaltungszeit  0:15  ######
G1               0:30  ############
G2               0:25  ##########
G3               0:43  #################
```

Gemeinsame historische Startzeile und nach Placement geordnete Ergebniskarten
nutzen. Spielplan zwischen Startzeile und Spielern; Start-Corporation unter dem
jeweiligen Namen. Passende gemeinsame Inhaltskapseln gemäß TFM-Designregeln.

Zeitblock darunter, bekannte positive Verwaltungszeit zuerst, Generationen
chronologisch. Gemeinsame Balkenskala nach längster angezeigter Dauer (einschließlich
angezeigter Verwaltungszeit); bei ausschließlich Nullwerten keine Balkenlänge.
Dauertext bleibt auch bei `0:00` sichtbar, nicht nur durch Balken dargestellt.
Unbekannte oder nicht erfasste Angaben weglassen; ohne Generationsdaten nur
positive bekannte Verwaltungszeit nach allgemeiner Ergebnisregel, kein leerer
Generationenblock.

## 6. Spieleinstellungen und Katalogverwaltung

Gemeinsame Spieleinstellungsseite: nach **Spiel anzeigen** und **Live-Spielanzeige**
TFM-Erfassungsswitches **Corporations erfassen**, **Generationen erfassen** und
**Drafting**, letzterer nur bei aktivierter Generationserfassung. Danach
Materialsprache (anfänglich Englisch) und navigierbare Einträge **Spielpläne
verwalten**, **Corporations verwalten**. Keine zusätzlichen Trackingoptionen
in der Partievorbereitung.

Spielplanverwaltung: offizielle und eigene Einträge mit aktueller Aktivierung;
bei auswählbaren Plänen individuelle Switches. Eigene Pläne über separate
Anlegen-/Bearbeiten-Aktion, nur Name als Eingabe, Archivieren im eigenen Editor.
Corporation-Verwaltung: gesamter Katalog, offizielle Einträge informativ und
nicht editierbar, eigene Einträge anlegen/bearbeiten/archivieren, nur Name.
Keine Filterung nach Erweiterungen oder Eingabe zusätzlicher Metadaten.
Archivierte Nutzerinhalte bei Bedarf einblendbar und als archiviert erkennbar.
Historische Referenzen bleiben davon unabhängig. Gemeinsame Settings-, Listen-,
Editierdialoge und Navigationsmuster verwenden.
