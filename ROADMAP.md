# Roadmap

The public version and internal development milestone numbers are separate. Plans may change after testing and community feedback.

## Current milestone

- Internal V17.1.1 / public 0.2.0-alpha: character management, MAG tools and build optimizer; published.

## Next internal milestones

| Milestone | Goal |
|---|---|
| V17.2.1 | Local backup and restore — validated locally |
| V17.2.2 | Bilingual contextual help — awaiting Windows validation |
| V17.2.3 | Offline diagnostic reports |
| V17.3 | Shared encyclopedia architecture, stable GameCube item IDs and data validation |
| V18 | Item and equipment encyclopedia |
| V19 | Drop tables |
| V20 | Bestiary |
| V21 | Technique encyclopedia |
| V22 | Shops and Tekker |
| V23 | Cross-links between tools and encyclopedias |
| V24 | Personal inventory and collection tracking |
| V25 | Farming objectives and drop-table collection tracking |
| V26 | UI harmonization and final audit |

## Collection and farming tracker

- Track obtained items by stable item ID, independently of their drop source or translated name. Start with a shared collection, with optional character-specific tracking to evaluate later.
- Grey out obtained items in drop tables, with a visible obtained indicator; allow users to show all, missing only, or obtained only and reverse a mark. Never hide drop rates or prevent farming additional copies.
- Link inventory and farming goals; optionally support target quantities and completion counters. Keep owned items distinct from planned items. Save locally and include tracking data in future backup schemas.
- Plan stable IDs during V17.3, implement the tracker after the encyclopedias. Confirm the detailed UX during V24–V25.

No character duplication or in-app update checks are planned. PioneerPlanner remains offline, without telemetry or automatic data transmission.

Deferred: SCHTserv The Mag Farm option (prefer premium feeds when available), cell-based MAG route planning, further console verification and improvements to bounded search. Normal gameplay remains the default; no additional feeding-mode selector planned for now.
