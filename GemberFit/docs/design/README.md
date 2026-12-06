# GemberFit design package

Design input for building GemberFit, a personal adaptive fitness app (Kotlin Android app + ASP.NET Core backend on the gembernodes k3s cluster).

- `docs/brief.md` — the build brief: principles, scope, architecture, Health Connect ingestion, data model, load/buffer/readiness formulas, planner and exercise library, session player, daily message, deployment, milestones with acceptance criteria, open questions. Start here.
- `docs/architecture.png` — architecture diagram referenced from the brief.
- `docs/mockups/` — source of the seven mockup screens (Dutch UI). These are design-canvas files: HTML with template placeholders (`{{ }}`, `sc-for`, `sc-if`) and a small script per screen, so they don't render standalone. Read them for exact copy, colours, sizes, layout and exercise texts. `canvas.json` lists the screens and their titles.

Build in the milestone order from the brief, and check each milestone's "Done when" before moving on. Resolve the open questions at the end of the brief first, or ask.
