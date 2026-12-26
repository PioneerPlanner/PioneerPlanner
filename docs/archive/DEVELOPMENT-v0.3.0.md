# Development notes / Notes de développement

- Internal milestone V22.4.2 / public target v0.3.0-beta. C# / WPF, `net10.0-windows`.
- The public source-review snapshot excludes the original Data files, binary icon and internal regression suite. It is not a complete runnable build. See [BUILD.md](../BUILD.md) and [DATA-SOURCES.md](../DATA-SOURCES.md).
- The full development project retains all 18 original JSON files and 198 registered regression groups; the reduced candidate uses nine JSON inputs. Previous source snapshots and their test notes remain available in Git history.
- Preserve canonical item IDs, bilingual localization, uncertainty labels, save compatibility and the separation between actual and projected character progress. Validate Windows WPF and data-dependent tests against the full internal project before release.
- Do not commit private saves, exports, build caches or unpublished game resources. A branch of a public repository is public as well. See [LEGAL-FR-EN.md](../LEGAL-FR-EN.md).
- The next milestones are described in [ROADMAP.md](../ROADMAP.md).
