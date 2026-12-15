# Reference

`street-and-map-prototype.dc.html` is the "Street and map view" artboard from the designer's design canvas (https://claude.ai/artifact/HU2hdrja97xxPvpvPYFfSx), copied on 2026-12-15. It is a Design Component page that only runs inside that canvas; read it as source.

What it settles for the build:
- **Camera:** street view pitched 46° and turned −20°, following the van; map view top-down. Scrolling switches between them, and the buildings flatten into map footprints on the way up.
- **Tilt-shift:** blurred bands at the top and bottom of the street view.
- **Live label:** a card above the van with driver, status chip (on time / tight / late, with minutes spare), "Left 07:52 · 13 min + 9 min delay" (the numbers update live), the arrival time against the slot's end, and the driver's note in italics. Green with 10 or more minutes spare, orange below that, red when late.
- **Other vans:** small chips with name and status.
- **Map layer:** congestion colours (green free flow, orange busy, red jam), the planned route dashed, store cards with their slot or next delivery. Its Centrum slot is 07:00–08:35 for the demo; the brief follows the GDD's 07:00–11:00.
- **HUD:** brand card with the day and clock, speed controls (pause, 1×, 2×, 4×), the Street/Map toggle, a selected-van card.
- **Look:** Inter and Space Grotesk; GemberMarket green `#1F5C4A` with an orange accent `#E8772E` (alternatives `#D94F30` and `#2F7DBF` were offered as a setting).
- **Pace:** 1× is 1.5 game minutes per real second.
