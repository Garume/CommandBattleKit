# Third-party dependencies

CommandBattleKit does not vendor third-party source code in its public source tree. Dependencies are restored as separate NuGet packages, and generated CommandBattleKit packages declare them as dependencies rather than embedding their assemblies.

The following table records the direct runtime/build/test dependencies used by v0.1.0. License identifiers come from the restored package metadata and were cross-checked against the linked upstream repositories.

| Package family | v0.1.0 version | Declared license | Purpose |
| --- | ---: | --- | --- |
| [MessagePack / MessagePack.Annotations](https://github.com/MessagePack-CSharp/MessagePack-CSharp) | 3.1.7 | MIT; upstream license file also carries notices for included components | Kernel/Online/transport serialization |
| [System.Text.Json](https://github.com/dotnet/runtime) | 10.0.0 | MIT | `netstandard2.1` JSON compatibility dependency |
| [MagicOnion](https://github.com/Cysharp/MagicOnion) | 7.10.2 | MIT | Optional RPC contracts and server example |
| [Multicaster](https://github.com/Cysharp/Multicaster) | 2.1.1 | MIT | StreamingHub group delivery in the server example |
| [coverlet](https://github.com/coverlet-coverage/coverlet) | 6.0.0 | MIT | Test coverage collector |
| [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) | 17.8.0 | MIT | Test runner SDK |
| [xUnit.net v3](https://github.com/xunit/xunit) / [Visual Studio runner](https://github.com/xunit/visualstudio.xunit) | 3.2.2 / 3.1.5 | Apache-2.0 | Tests |

The full transitive graph can be reproduced with:

```powershell
dotnet restore CommandBattleKit.sln
dotnet list CommandBattleKit.sln package --include-transitive
```

The local v0.1.0 audit found no dependency package with missing license metadata. Consumers remain responsible for reviewing the exact dependency graph and license texts applicable to their distribution.

Locally captured references, external repositories, game-engine assets, screenshots, and videos are excluded from the public repository and are not covered by this notice.

CommandBattleKit itself is licensed under the MIT License. This file records third-party declarations and does not replace their license terms.
