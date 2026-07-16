# CommandBattleKit

CommandBattleKitは、コマンド式バトルの進行を組み立てるためのPure C#ライブラリです。

プレイヤーやAIの入力を`CommandEnvelope`として受け取り、合法性を確認し、戦闘状態を更新して、結果をイベントと表示用データで返します。ゲームごとのスキル、対象選択、計算式などは`IBattleRules`へ分けて実装します。

[English README](./README.md)

> v0.1.0は実験版です。APIと保存形式は今後変わる可能性があります。同梱ルールは完成したゲームではなく、Kernelの使い方を示すサンプルです。詳しくは[実装状況](#status)を参照してください。

## 目次

- [1. まず動かす](#quick-start)
- [2. 最小のコード例](#minimal-example)
- [3. 1コマンドが処理されるまで](#command-flow)
- [4. ルールを差し替える](#custom-rules)
- [5. データの持ち方](#data-model)
- [6. UnityとGodotから使う](#engine-adapters)
- [7. オフライン、AI、オンライン、リプレイ](#execution-modes)
- [8. リポジトリ構成](#repository-layout)
- [9. v0.1.0の実装状況](#status)
- [10. ローカルでパッケージを作る](#local-packages)
- [11. コントリビューションとライセンス](#contributing)

読み方の目安:

- とりあえず動かしたい: 1、2
- 独自ルールを作りたい: 3、4、5
- UnityまたはGodotへ組み込みたい: 5、6
- オンライン対戦やリプレイを検討したい: 5、7、9

<a id="quick-start"></a>
## 1. まず動かす

.NET 8 SDKを使用します。

```powershell
dotnet restore CommandBattleKit.sln
dotnet build CommandBattleKit.sln --configuration Release --no-restore
dotnet test CommandBattleKit.sln --configuration Release --no-build
```

同梱サンプルをデモモードで自動実行します。

```powershell
dotnet run --project src/Samples/CommandBattle.Cli -- --scenario classic --demo
```

シナリオ名は`classic`、`monster`、`row`の3つです。`--demo`を外すと、味方側のコマンドをターミナルから選べます。

通信を使わずにOnline層を試す場合:

```powershell
dotnet run --project src/Samples/CommandBattle.Cli -- --scenario monster --online-demo
```

JSONで定義したサンプルを使う場合:

```powershell
dotnet run --project src/Samples/CommandBattle.Cli -- --scenario-json src/Samples/CommandBattle.Scenarios/Examples/monster-json-demo.json --demo
```

<a id="minimal-example"></a>
## 2. 最小のコード例

基本的な利用手順は次の4段階です。

1. `IBattleRules`と`BattleSetup`を用意する。
2. `BattleEngine.Initialize`で`BattleState`を作る。
3. `GetLegalCommands`から選んだ内容を`CommandEnvelope`として`ApplyCommand`へ渡す。
4. `PlayerView`を画面に表示し、`EventLogBatch`をログや演出に使う。

次のコードは、Classic RPGのサンプルルールを使ってこの流れを実行し、合法なコマンドを1つ適用します。

```csharp
using CommandBattle.Kernel;
using CommandBattle.Rules.ClassicRpg;

var rules = new ClassicRpgRules();
var engine = new BattleEngine(rules);
var setup = ClassicRpgScenario.CreateDemoBattle();
var state = engine.Initialize(setup);

var selected = engine.GetLegalCommands(state)[0];
var command = new CommandEnvelope(
    new CommandId("example-0001"),
    selected.ActorId,
    new CommandIntent(selected.Type, selected.SkillId, selected.TargetActorId));

var result = engine.ApplyCommand(state, command);
if (!result.Accepted)
{
    throw new InvalidOperationException(result.RejectionReason);
}

var view = engine.CreatePlayerView(state);
foreach (var battleEvent in result.Events)
{
    Console.WriteLine(battleEvent.Message);
}
```

<a id="command-flow"></a>
## 3. 1コマンドが処理されるまで

```text
BattleSetup
    |
    | BattleEngine.Initialize
    v
BattleState
    |
    | GetLegalCommands  <--- IBattleRules
    v
LegalCommandを1つ選ぶ
    |
    v
CommandEnvelope
    |
    | ValidateCommand   <--- IBattleRules
    | PlanEffects       <--- IBattleRules
    v
EffectPlan
    |
    | Kernelが順番に適用
    v
更新済みBattleState + EventLogBatch
    |
    | CreatePlayerView
    v
PlayerView
```

主要な型の役割:

| 型 | 役割 |
| --- | --- |
| `BattleSetup` | 戦闘開始前のキャラクター、能力値、スキル、初期リソースを定義する |
| `BattleState` | HP、MP、手番、状態異常など、実行中の状態を保持する |
| `LegalCommand` | 現在の状態で実行できるコマンド候補。UIやAIがここから選ぶ |
| `CommandEnvelope` | Command ID、実行者、コマンド内容をまとめた入力 |
| `EffectPlan` | ダメージ、回復、移動など、Kernelに適用してほしい効果の列 |
| `EventLogBatch` | 1回の入力で起きた事実。ログ、演出、同期に使う |
| `PlayerView` | ローカル画面へ渡す表示用データ |

`ApplyCommand`は、送信者が現在の行動者であること、ルール検証を通過すること、内容が合法であることを確認してからコマンドを受理します。受理したコマンドは履歴へ残り、ルールが返した`EffectPlan`をKernelが適用します。

ルールは`BattleState`を読んで判断しますが、直接書き換えません。状態変更を`EffectNode`として返すことで、イベント記録、リプレイ、ハッシュ計算が同じ経路を通ります。

<a id="custom-rules"></a>
## 4. ルールを差し替える

ゲーム固有の処理は`IBattleRules`へ実装します。ただし、v0.1.0ではすべての進行規則を差し替えられるわけではありません。

### 4.1 差し替えられるものとKernel固定のもの

ルール側で変更できるもの:

- 画面やAIへ提示するコマンドと対象
- 受信したコマンドの再検証
- MP消費、ダメージ、回復、状態異常などの計算式と効果の組み合わせ
- ターン開始時に発生する追加効果
- サンプルAIがどの合法コマンドを選ぶか
- 同時入力を処理するときのコマンド優先度
- リプレイ互換性に使うルールバージョン

現在Kernel側に固定されているもの:

| 項目 | v0.1.0の動作 |
| --- | --- |
| 初期行動順 | ActiveなActorを`Speed`降順に並べ、同値なら`ActorId`順 |
| 通常の手番進行 | `TurnOrder`を順番に進め、戦闘不能Actorを飛ばす |
| 勝敗 | `Heroes`または`Enemies`の生存Actorが0になった時点で終了 |
| 陣営 | `Heroes`と`Enemies`の2種類 |
| コマンド種別 | `Attack`、`Skill`、`Defend`、`Switch`、`Move`、`Ultimate` |
| スキル種別 | `Damage`と`Heal` |
| 組み込み状態異常 | `Poison` |

`GetCommandPriority`は初期行動順を変更するものではありません。`ApplySimultaneousCommands`へ複数コマンドを渡したとき、どれを先に解決するかを決めるための値です。

独自の勝敗条件、完全に異なるターン制、任意のコマンド／状態異常種別を必要とする場合は、現在の`IBattleRules`だけでは足りません。これらはv0.1.0の制限です。

### 4.2 `IBattleRules`のメンバー

| メンバー | 必須 | 役割 |
| --- | --- | --- |
| `GetLegalCommands` | 必須 | 現在のActorが選べるコマンドを生成する |
| `ValidateCommand` | 必須 | 外部から届いたコマンドを現在の状態でもう一度検証する |
| `PlanEffects` | 必須 | 受理したコマンドを`EffectPlan`へ変換する |
| `ChooseAiCommand` | 必須 | 合法コマンドからAI用の入力を1つ選ぶ |
| `RulesVersion` | 既定値あり | リプレイや保存データとルール実装の互換性を識別する |
| `OnTurnStart` | 既定値あり | ターン開始時の追加効果を返す |
| `GetCommandPriority` | 既定値あり | 同時入力時の解決優先度を返す |
| `GetLegalCommandCapacityHint` | 既定値あり | 合法コマンド用バッファの初期容量を調整する。ゲーム内容には影響しない |

最小の独自実装は次の形です。

```csharp
public sealed class MyBattleRules : IBattleRules
{
    public string RulesVersion => "0.1.0";

    public IReadOnlyList<LegalCommand> GetLegalCommands(
        BattleState state,
        ActorId actorId)
    {
        // 現在選べる攻撃、スキル、対象などを返す。
        throw new NotImplementedException();
    }

    public CommandValidationResult ValidateCommand(
        BattleState state,
        CommandEnvelope command)
    {
        // UIから送られた内容を信用せず、現在の状態で再検証する。
        throw new NotImplementedException();
    }

    public EffectPlan PlanEffects(
        BattleState state,
        CommandEnvelope command)
    {
        // 検証済みコマンドをKernelが扱える効果へ変換する。
        throw new NotImplementedException();
    }

    public CommandEnvelope ChooseAiCommand(
        BattleState state,
        ActorId actorId,
        CommandId commandId)
    {
        // GetLegalCommandsの結果から1つ選ぶ。
        throw new NotImplementedException();
    }
}
```

### 4.3 効果を組み立てる

次は、スキルのMP消費、ダメージ、状態異常を1つの計画にまとめる例です。これは`PlanEffects`内の一部分を想定しています。

```csharp
var actor = state.GetActor(command.ActorId);
var target = state.GetActor(command.Intent.TargetActorId!.Value);
var skillId = command.Intent.SkillId!.Value;
var skill = actor.Skills.First(value => value.SkillId == skillId);

var damage = Math.Max(1, actor.Attack + skill.Power - target.Defense / 2);
var effects = new EffectPlanBuilder(state);
effects.Add(EffectNode.SpendMp(actor.ActorId, skill.MpCost));
effects.Add(EffectNode.Damage(actor.ActorId, target.ActorId, damage));

if (skill.AppliedStatus is { } status)
{
    effects.Add(EffectNode.ApplyStatus(actor.ActorId, target.ActorId, status));
}

return effects.ToPlan();
```

Kernelが扱える効果は次のとおりです。

| 分類 | 効果 |
| --- | --- |
| 基本 | MP消費、ダメージ、回復、防御 |
| 配置 | Active/Reserveの交代、row/slotの移動 |
| 追加パラメーター | Toughness減少、Energy変化、追撃ダメージ |
| 汎用リソース | Actor単位、Team単位の名前付きリソース変化 |
| 状態異常 | `StatusDefinition`の付与 |

Kernelはこれらを適用し、HP／MPなどの更新、戦闘不能、勝敗確認、イベント生成を行います。

### 4.4 3つのサンプルルール

| サンプル | 主に示すもの | 関連するルール処理 |
| --- | --- | --- |
| [Classic RPG](./src/Samples/Rules/CommandBattle.Rules.ClassicRpg/ClassicRpgRules.cs) | 複数Actor、攻撃、防御、単体／全体スキル、回復、毒 | 対象生成、MP消費、ダメージ／回復、状態異常、簡単な回復AI |
| [Monster Duel](./src/Samples/Rules/CommandBattle.Rules.MonsterDuel/MonsterDuelRules.cs) | Active/Reserve、交代、同時コマンド | `Switch`、交代優先度、Active Actorだけを対象にする検証 |
| [Row Battle](./src/Samples/Rules/CommandBattle.Rules.RowBattle/RowBattleRules.cs) | 前列／後列、移動、前列による対象制限 | `Move`、列を使った合法対象、位置に応じたダメージ |

サンプルルールは完成度やバランスを保証するものではありません。独自ルールを書くときの比較対象として使います。

<a id="data-model"></a>
## 5. データの持ち方

CommandBattleKitでは、初期定義、実行中状態、外部へ渡すデータ、保存用データを分けています。

```text
初期定義
BattleSetup / ActorSetup / SkillDefinition / StatusDefinition
    |
    | Initialize
    v
実行中状態（Kernel所有）
BattleState / ActorState
    |
    +--> 表示: PlayerView + EventLogBatch
    |
    +--> 保存・検証: BattleSnapshotView / ReplayPackageView
    |
    +--> Online: OnlinePlayerView / VisibleLegalCommand
```

### 5.1 初期定義

| 型 | 主な内容 |
| --- | --- |
| `BattleSetup` | Battle ID、参加Actor、チームの初期リソース |
| `ActorSetup` | Actor ID、名前、陣営、HP/MP、Attack/Defense/Speed、スキル、位置、固有リソース |
| `SkillDefinition` | Skill ID、対象、MP cost、power、全体対象、追加効果、付与する状態異常 |
| `StatusDefinition` | Status ID、種類、強さ、継続ターン |
| `ResourceState` | `ResourceId`で識別するActor固有の汎用ゲージ |
| `TeamRuleResourceState` | `ResourceId`で識別するチーム共有の汎用ゲージ |

初期データはC#で直接組み立てられます。

```csharp
var strike = new SkillDefinition(
    new SkillId("strike"),
    "Strike",
    SkillKind.Damage,
    TargetSide.Enemy,
    MpCost: 0,
    Power: 8,
    Description: "A basic strike.");

var setup = new BattleSetup(
    "readme-battle",
    new ActorSetup[]
    {
        new(
            new ActorId("hero"),
            "Hero",
            TeamSide.Heroes,
            MaxHp: 40,
            MaxMp: 10,
            Attack: 12,
            Defense: 6,
            Speed: 10,
            Skills: new[] { strike }),
        new(
            new ActorId("enemy"),
            "Enemy",
            TeamSide.Enemies,
            MaxHp: 30,
            MaxMp: 0,
            Attack: 9,
            Defense: 4,
            Speed: 8,
            Skills: Array.Empty<SkillDefinition>())
    });
```

`ActorId`、`SkillId`、`CommandId`、`ResourceId`は、文字列をそのまま扱うことによる取り違えを防ぐための専用ID型です。

### 5.2 実行中状態

`BattleState`と`ActorState`には、現在HP、MP、手番、勝者、位置、状態異常、リソース、受理済みコマンド、イベント履歴が入ります。

これらはKernelが所有する実行中データです。ルールは判断のために読み取りますが、UI、AI、通信コード、ルールのいずれからも直接変更しないでください。状態を変える経路は`ApplyCommand`とKernelによる効果の適用に限定します。

`BattleState`をそのままUIへ結び付けたり、汎用JSONとして保存したりするのではなく、用途に合う表示用型またはリプレイ型へ変換してください。

### 5.3 画面、ログ、通信へ渡すデータ

| 型 | 主な受け手 | 内容 |
| --- | --- | --- |
| `PlayerView` | ローカルUI | Actor表示、現在の手番、合法コマンド、timeline、公開リソース |
| `EventLogBatch` | UI、演出、ログ | 1コマンドで起きたdamage、heal、defeatなどの事実 |
| `BattleSnapshotView` | 保存、検証、デバッグ | ある時点の状態、スキーマ／ルールバージョン、状態フィンガープリント |
| `ReplayPackageView` | 保存、再生 | 初期設定、受理済みコマンド、最終スナップショット、イベントログ |
| `OnlinePlayerView` | オンラインクライアント | 閲覧者向けActor情報、公開コマンド、入力トークン、カーソル |
| `VisibleLegalCommand` | オンラインクライアント | 内部の合法コマンドを直接公開しないためのトークン付き候補 |

`PlayerView`はローカル用途の表示データです。秘匿情報を扱うオンラインクライアントには、`CommandBattle.Online`が作る`OnlinePlayerView`を使います。

### 5.4 スナップショット、ハッシュ、リプレイ

```csharp
var snapshot = engine.CreateSnapshotView(state);
var stateHash = engine.ComputeStateHash(state);
var replay = engine.CreateReplayPackageView(setup, state);
```

- スナップショットは、その時点の状態を検査・保存するためのデータです。
- 状態ハッシュ／フィンガープリントは、2つの状態が一致するかを比較するために使います。
- リプレイは`BattleSetup + AcceptedCommandRecordの履歴`から戦闘を再実行します。
- `RulesVersion`、Kernelバージョン、スキーマバージョンが一致しないリプレイは拒否されます。

`BattleSnapshotView`と`ReplayPackageView`にはMessagePackフォーマッターがあります。ただし、v0.1.0ではスナップショットから実行中の`BattleState`を直接復元するAPIはありません。復元にはリプレイを使います。

同梱シナリオは戦闘用乱数を使わないため、同じ入力から同じ結果を再現できます。現在のリプレイには乱数状態が含まれないため、乱数を使う独自ルールでは再現性を利用側で管理する必要があります。

### 5.5 JSONシナリオ

[monster-json-demo.json](./src/Samples/CommandBattle.Scenarios/Examples/monster-json-demo.json)は、Actor、能力値、Skill、PositionなどをJSONで渡す例です。

```json
{
  "name": "monster-json-demo",
  "ruleset": "monster",
  "battleId": "monster-json-demo",
  "actors": [
    {
      "actorId": "fox",
      "name": "Foxling",
      "side": "Heroes",
      "maxHp": 32,
      "attack": 10,
      "defense": 4,
      "speed": 12,
      "skills": []
    }
  ]
}
```

このJSONローダーは`CommandBattle.Scenarios`のサンプル機能です。`ruleset`には`classic`、`monster`、`row`だけを指定できます。Kernelに組み込まれた汎用データ駆動ルールシステムではありません。

<a id="engine-adapters"></a>
## 6. UnityとGodotから使う

画面側で必要な処理は、`PlayerView`を描画し、選ばれたコマンドを渡し、返されたイベントを演出することです。ゲームエンジン固有の型はアダプター内に閉じ込めます。

```text
Unity MonoBehaviour / Godot Node
          |
          | ボタン、アニメーション、エンジン固有アセット
          v
アプリ側アダプター / ViewModel
          |
          | BattleSetup、CommandEnvelope、PlayerView、EventLogBatch
          v
CommandBattle.Kernel + 独自IBattleRules
```

### 6.1 共通のローカルアダプター

次のクラスはゲームエンジンに依存せず、UnityとGodotの両方から呼び出せます。

```csharp
using CommandBattle.Kernel;

public sealed class LocalBattleSession
{
    private readonly BattleEngine _engine;
    private readonly BattleState _state;
    private int _sequence = 1;

    public LocalBattleSession(IBattleRules rules, BattleSetup setup)
    {
        _engine = new BattleEngine(rules);
        _state = _engine.Initialize(setup);
    }

    public PlayerView View => _engine.CreatePlayerView(_state);

    public ApplyCommandResult Submit(int legalCommandIndex)
    {
        var legalCommands = _engine.GetLegalCommands(_state);
        if ((uint)legalCommandIndex >= (uint)legalCommands.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(legalCommandIndex));
        }

        var selected = legalCommands[legalCommandIndex];
        var command = new CommandEnvelope(
            new CommandId($"ui-{_sequence++:0000}"),
            selected.ActorId,
            new CommandIntent(
                selected.Type,
                selected.SkillId,
                selected.TargetActorId));

        return _engine.ApplyCommand(_state, command);
    }
}
```

UIは`View.LegalCommands`からボタンを作り、押されたボタンのインデックスを`Submit`へ渡します。受理後に新しい`View`で表示を更新し、`result.Events`をアニメーションやメッセージ表示へ使います。

### 6.2 Unity側

```csharp
using CommandBattle.Kernel;
using UnityEngine;

public sealed class BattleScreen : MonoBehaviour
{
    private LocalBattleSession _session = null!;

    private void Start()
    {
        _session = new LocalBattleSession(
            new MyBattleRules(),
            MyBattleSetup.Create());

        Render(_session.View);
    }

    public void OnCommandPressed(int commandIndex)
    {
        var result = _session.Submit(commandIndex);
        if (!result.Accepted)
        {
            Debug.LogWarning(result.RejectionReason);
            return;
        }

        Render(_session.View);
        Play(result.Events);
    }

    private void Render(PlayerView view)
    {
        // view.Actorsとview.LegalCommandsをUIへ反映する。
    }

    private void Play(EventLogBatch events)
    {
        // eventsをダメージ表示やアニメーションへ変換する。
    }
}
```

Unity側の`ScriptableObject`を使う場合は、アダプターで`BattleSetup`、`ActorSetup`、`SkillDefinition`へ変換します。ルールやKernelの型に`ScriptableObject`を継承させる必要はありません。

`CommandBattle.Kernel`は`netstandard2.1`も対象にしています。利用するUnityのバージョンが.NET Standard 2.1に対応している場合は、Kernelと独自ルールを同じ対象フレームワークでビルドし、生成されたDLLとNuGet依存DLLを、たとえばUnityプロジェクトの`Assets/Plugins`へ配置して参照します。v0.1.0にはUnity向けパッケージや自動インストーラーはありません。

### 6.3 Godot側

```csharp
using CommandBattle.Kernel;
using Godot;

public partial class BattleScreen : Control
{
    private LocalBattleSession _session = null!;

    public override void _Ready()
    {
        _session = new LocalBattleSession(
            new MyBattleRules(),
            MyBattleSetup.Create());

        Render(_session.View);
    }

    public void OnCommandPressed(int commandIndex)
    {
        var result = _session.Submit(commandIndex);
        if (!result.Accepted)
        {
            GD.PushWarning(result.RejectionReason);
            return;
        }

        Render(_session.View);
        Play(result.Events);
    }

    private void Render(PlayerView view)
    {
        // view.Actorsとview.LegalCommandsをControlへ反映する。
    }

    private void Play(EventLogBatch events)
    {
        // eventsをアニメーションやメッセージ表示へ変換する。
    }
}
```

GodotのC#プロジェクトからは、互換性のある対象フレームワークを選び、Kernelまたは独自バトルライブラリを`ProjectReference`かローカルパッケージで参照します。Godotの`Resource`を初期データに使う場合も、アダプターで`BattleSetup`へ変換します。

### 6.4 ローカルとオンラインクライアントの違い

上の`LocalBattleSession`は、同じプロセス内のUIとKernelをつなぐ例なので、生の`LegalCommand`を使います。

オンラインクライアントには生の`LegalCommand`を送りません。クライアントは`OnlinePlayerView.LegalCommands`に含まれる`VisibleLegalCommand.Token`と`InputToken`をサーバーへ返します。サーバー側でトークンを元のコマンドへ解決して再検証するため、非公開情報を含む合法手をクライアントへ渡さずに済みます。

<a id="execution-modes"></a>
## 7. オフライン、AI、オンライン、リプレイ

いずれも最終的にはKernelのコマンド適用を使います。コマンドの入力元とKernelを置く場所が異なります。

| 用途 | 入力元 | 主に使うAPI |
| --- | --- | --- |
| オフライン | ローカルUI | `GetLegalCommands`、`ApplyCommand`、`PlayerView` |
| AI | `IBattleRules.ChooseAiCommand` | `ChooseAiCommand`、`ApplyCommand` |
| 同時入力 | 複数プレイヤー／AI | `ApplySimultaneousCommands`、`GetCommandPriority` |
| オンライン | クライアントから届く公開トークン | `CommandBattle.Online`の`OnlinePlayerView`、`SubmitCommand` |
| リプレイ | 保存済み`AcceptedCommandRecord` | `CreateReplayPackageView`、`Replay`、`ReplayTo` |

オンラインの基本的な流れ:

```text
サーバー上のKernel
    |
    | 閲覧者ごとに秘匿情報を除き、トークン化
    v
OnlinePlayerView + VisibleLegalCommand
    |
    | クライアントがトークンを選んで返す
    v
オンラインアプリケーション層
    |
    | トークン、入力カーソル、プレイヤーを検証
    v
サーバー上のKernelへコマンドを適用
```

`CommandBattle.Online`は、トークン、冪等性、プレイヤー別の表示／更新、再接続用スナップショット、簡易ログイン、ロビー、マッチメイキングなど、通信方式に依存しない部品を提供します。このライブラリ自体はHTTP、WebSocket、RPCなどの通信処理を持ちません。

### 7.1 MagicOnionアダプター（ソースのみ）

`src/Adapters/MagicOnion`には、Online層をMagicOnionへ接続する実験的な実装例があります。

| プロジェクト | 役割 |
| --- | --- |
| `CommandBattle.Transport.MagicOnion` | Unary ServiceとStreamingHubの共有契約を定義する |
| `CommandBattle.Server.MagicOnion` | 契約を実装するASP.NET Coreサーバー例。サンプルシナリオから対戦を作成できる |

どちらもソースコードとビルドに必要なプロジェクト設定だけを収録しています。ビルド済みDLL、`bin`、`obj`、サーバー設定、MagicOnionクライアント実装は含めず、パッケージ化もしません。依存ライブラリは`dotnet restore`で取得します。

サーバー例は次のコマンドで起動できます。

```powershell
dotnet run --project src/Adapters/MagicOnion/CommandBattle.Server.MagicOnion -- --urls http://127.0.0.1:5057
```

クライアントを作る場合は、`CommandBattle.Transport.MagicOnion`を参照し、`IBattleService`または`IBattleHub`をMagicOnionクライアントから利用します。v0.1.0のサーバーにはデモ用の未認証APIも残っているため、外部公開せず、認証・認可・永続化・運用設計を利用側で追加してください。

<a id="repository-layout"></a>
## 8. リポジトリ構成

| 場所 | 役割 | 対象フレームワーク | パッケージ化 |
| --- | --- | --- | --- |
| `src/Libraries/CommandBattle.Kernel` | コマンド処理と戦闘状態の中核 | `net8.0`、`netstandard2.1` | する |
| `src/Libraries/CommandBattle.Online` | 通信方式に依存しないオンラインアプリケーション部品 | `net8.0` | する |
| `src/Adapters/MagicOnion/CommandBattle.Transport.MagicOnion` | MagicOnionの共有通信契約 | `net8.0` | しない |
| `src/Adapters/MagicOnion/CommandBattle.Server.MagicOnion` | MagicOnionサーバーの実装例 | `net8.0` | しない |
| `src/Samples/Rules`（3プロジェクト） | Classic RPG、Monster Duel、Row Battleのサンプルルール | `net8.0` | しない |
| `src/Samples/CommandBattle.Scenarios` | 組み込みシナリオ、JSONローダー、JSON例 | `net8.0` | しない |
| `src/Samples/CommandBattle.Cli` | 対話・自動実行用CLI | `net8.0` | しない |
| `tests/CommandBattle.Tests` | Kernel、シナリオ、リソース、リプレイのテスト | `net8.0` | しない |

アセンブリ名と名前空間には`CommandBattle.*`を使い、プロジェクト全体をCommandBattleKitと呼びます。

<a id="status"></a>
## 9. v0.1.0の実装状況

実装済み:

- 戦闘初期化、合法コマンド生成、検証、拒否、Kernelによる状態変更
- ダメージ、回復、リソース、状態異常、位置に対する効果の適用
- イベントログ、プレイヤー表示、スナップショット、状態ハッシュ、バージョン付きシリアライズ契約、受理済みコマンドのリプレイ
- 3つのサンプルルール、組み込み／JSONシナリオ、CLI、xUnitテスト
- オンライン用トークン、冪等性、プレイヤー別更新、再接続用スナップショット、セッションログイン、永続化の試作、ロビー、マッチメイキング部品
- ソースのみで提供するMagicOnion通信契約とサーバー実装例

実験段階または未完成:

- サンプルルールは拡張点を確認するための内容で、完成・調整済みのゲームではない
- AIは合法コマンドから単純に選ぶだけ
- 情報公開範囲、認証、永続化、ロビー、マッチメイキングは本番運用向けに強化されていない
- MagicOnionサーバーにはデモ用の未認証APIがあり、そのまま外部公開できる完成品ではない
- `BattleState`には実装寄りの公開コレクションが残っているため、利用側はKernel所有として扱う必要がある
- 公開APIとシリアライズ形式は1.0.0までに変更する可能性がある

未実装または対象外:

- 任意の行動順／勝利条件を差し替える汎用ルールフック
- 汎用割り込み、トリガー、ロールバック、スナップショットからの完全な状態復元
- リプレイへの乱数状態の統合
- グラフィックス、UI、MagicOnion以外の通信アダプター、本番用サーバーホストと運用機能

<a id="local-packages"></a>
## 10. ローカルでパッケージを作る

公開せずにパッケージ内容を確認できます。

```powershell
dotnet pack CommandBattleKit.Packages.slnf --configuration Release --output artifacts/packages
```

生成されるのは、バージョン`0.1.0`の`CommandBattle.Kernel`と`CommandBattle.Online`です。MagicOnionアダプター／サーバー、ルール、シナリオ、CLI、テストはパッケージ化の対象外で、リポジトリのソースコードとして提供します。

nuget.orgやGitHub Packagesへの公開は行いません。

<a id="contributing"></a>
## 11. コントリビューションとライセンス

変更を提案する前に[CONTRIBUTING.md](./CONTRIBUTING.md)を確認してください。特にKernelとルールの境界、公開API、シリアライズ契約に関わる変更は影響を明記してください。

CommandBattleKitは[MIT License](./LICENSE)で公開します。依存ライブラリのライセンスは[THIRD-PARTY-NOTICES.md](./THIRD-PARTY-NOTICES.md)にまとめています。
