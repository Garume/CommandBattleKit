# Changelog

All notable changes to CommandBattleKit are documented in this file.

The project does not guarantee API or serialization compatibility before 1.0.0.

## [0.1.0] - 2026-07-16

Experimental first public snapshot.

### Added

- Pure C# `CommandBattle.Kernel` targeting .NET 8 and .NET Standard 2.1.
- Command validation/application, Kernel-owned state transitions, effect resolution, event logs, views, snapshots, hashes, and accepted-command replay.
- Named actor/team resources, current serialization contracts, replay compatibility metadata, and deterministic sample scenarios.
- Three experimental Sample Rules demonstrating party, active/reserve, and row battle concepts.
- Sample scenario catalog, JSON scenario, CLI, and xUnit tests.
- Experimental transport-independent Online application layer.
- Source-only experimental MagicOnion transport contracts and ASP.NET Core server example.
- Cross-platform GitHub Actions restore, Release build, test, and local package verification.
- English/Japanese public documentation, contribution guidance, and third-party dependency notices.

### Release boundaries

- Sample Rules are examples, not complete or stable supported rulesets.
- Game-engine integrations, UI code and assets, engine-specific tests, external reference repositories, screenshots, videos, and third-party game assets are excluded.
- Existing `CommandBattle.*` namespaces and assembly names are retained; the product name is CommandBattleKit.
- MagicOnion transport contracts and the server example are included as source only and are not production-ready.
- Only `CommandBattle.Kernel` and `CommandBattle.Online` are packable; adapters, Sample Rules, scenarios, CLI, and tests are source-only.
- No packages are published to nuget.org or GitHub Packages.
- Advanced policy, rollback, trigger, snapshot-restore, and visibility architectures are not implemented.
- API and serialization stability are not guaranteed.

### License

- CommandBattleKit is released under the MIT License.
