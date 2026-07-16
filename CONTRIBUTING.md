# Contributing to CommandBattleKit

CommandBattleKit v0.1.x is an experimental public design and implementation snapshot. Keep changes small, explain the boundary they exercise, and assume public APIs may still change.

## Development setup

Install the .NET 8 SDK. The public solution consists of standard .NET projects.

```powershell
dotnet restore CommandBattleKit.sln
dotnet build CommandBattleKit.sln --configuration Release --no-restore
dotnet test CommandBattleKit.sln --configuration Release --no-build
dotnet pack CommandBattleKit.Packages.slnf --configuration Release --no-build --output artifacts/packages
```

## Architecture rules

- All external input enters the engine as a command.
- Only the Kernel applies authoritative `BattleState` changes.
- Rules return validation decisions and effect plans; they do not mutate state directly.
- The Kernel must not reference Sample Rules, Online, network transports, CLI, server, UI, or game-engine assemblies.
- Optional adapters under `src/Adapters` may depend on Kernel/Online, but Kernel/Online must not depend on an adapter.
- UI and transport code consume views/events and never require a complete state transfer.
- Replay-relevant code must remain deterministic for the same concrete setup and accepted command history.

Update `README.md` and `README.ja.md` when a public boundary, implementation status, or compatibility statement changes.

## Sample Rules

Projects under `src/Samples/Rules/CommandBattle.Rules.*` are experimental samples. A change should demonstrate a reusable Kernel boundary or a clearly game-specific rule; it should not imply official support for a commercial game.

Do not contribute copyrighted game assets, captured screenshots/video, reverse-engineered proprietary data, marketplace assets, or source copied from another repository without verified redistribution terms. Pure C# source and original placeholder scenario data are the intended contribution scope.

## Tests and pull requests

- Add focused xUnit coverage for behavior changes.
- Verify accepted commands change state only through the Kernel and rejected commands do not advance authoritative history.
- Verify replay/hash behavior when changing state, events, snapshots, or serialization.
- Verify viewer output when changing online or visibility behavior.
- Describe breaking API or serialization changes explicitly.

CommandBattleKit is licensed under the MIT License. Contributions are accepted under the same license.
