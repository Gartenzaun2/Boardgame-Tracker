# Terraforming Mars – UI Design Guide

Ergänzung zum [allgemeinen Designsystem](../../UI_DESIGN_GUIDE.md). Konkrete
Anordnung und Screenzustände: [UI_WIREFRAME.md](UI_WIREFRAME.md).

- Generation als fachlichen Hauptstatus (z. B. `G3`) fett und marsrot darstellen,
  in App und iOS-Live-Anzeige semantisch gleich. Kontrastreiche Theme-Rolle für
  den tatsächlichen Status zentral definieren; keine festen ad-hoc-Farben,
  keine Danger-Semantik allein für den Generationsstatus und kein separates
  Widget-Theme. Die Generationsnummer bleibt stets auch als Text erkennbar.
- Korrektur des Generationswechsels ist eine kompakte destruktiv gestaltete
  Iconaktion; Advance nutzt die gemeinsame Hauptaktionsdarstellung. Gemeinsame
  Icon-, Disabled- und Accessibility-Regeln gelten.
- Spielplan und Start-Corporation als reine Materialinformation darstellen,
  im Ergebnis passende gemeinsame Inhaltskapseln nutzen. Nicht die
  Spielkontext-Capsule oder ihre exklusiven Farbrollen als Inhalts-/Statusbadge
  wiederverwenden. Keine Spiellogos, Plan- oder Kartenbilder erforderlich.
- Zeitbalken im Ergebnis sind eine einfache quantitative Darstellung, keine
  eigenen Zustandsfarben pro Generation oder dekorative Diagramme. Dauer und Beschriftung unabhängig
  von Farbwahrnehmung/Balkenlänge lesbar halten. Zeitformat aus dem allgemeinen
  Designsystem verwenden.
