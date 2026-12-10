# 継ぎ目（Contracts）の設計 草案

> **草案**。フィールドとメソッドはチームで確定する。確定後の名前の変更・削除・意味の変更は [team-development.md](team-development.md) 8.2 の【契約変更】ルールに従う。
>
> 責務・依存方向・状態の正本は [architecture.md](architecture.md) が正。本書はそれを満たす具体形の案であり、architecture.md と食い違う場合は本書を直す。

## 0. 前提

| 項目 | 決定 | 理由 |
|---|---|---|
| Tick の周期 | **60Hz**（`GameRules.TicksPerSecond = 60`） | 通常営業の 180 秒 = 10,800 Tick |
| ゲーム内時間 | 整数の Tick 数（`long`）で持つ。秒への換算は表示側で行う | 実時間から独立させる（architecture.md 1, 7.2） |
| Core の数値型 | `float` | Offline の完成を優先。異なる実行環境での決定性は保証しない。**Online に進むときに固定小数点等への変更を検討する**（architecture.md 7.4, 14.2） |
| 2人の入力 | 同じ構成の `PlayerInput` を2つ並べる | 役割の違いは Core が解釈する。役割を変えても継ぎ目は変わらない |
| C# | 9.0。`record struct` は使わない | team-development.md 5.1 |

以下のコードは形を示すための擬似コードで、コンストラクタ等は省略する。

## 1. 型と契約の置き場所

| 置き場所 | 置くもの |
|---|---|
| `Game.Core` | Core が受け取る・返す不変なデータ型（`InputFrame`、`WorldState`、`GameEvent`、`GameResult`、`GameRules` 等）と、Type II が使う Core の入口 |
| `Contracts.Common` | アプリケーション共通の契約と、Core に依存しない受け渡し型（モード、開始条件、記録、設定、音、遷移） |
| `Contracts.Game` | Game 固有の契約（入力の書込・取得、営業制御、出力、結果の伝達、制作データ） |
| `Result` | Result 内部の取得契約（Application と Presentation の間） |

```mermaid
flowchart LR
    T1["Type I"] -->|IInputSessionWriter| SE["Session"]
    SE -->|IInputSessionReader| T2["Type II"]
    T1 -->|IGameControl| T2
    T2 -->|Step / Apply| C["Core"]
    T2 -->|IGameOutput| T3["Type III"]
    T2 -->|IGameOutput（Status）| T1
    T2 -->|IGameResultSink| RA["Result Application（Root）"]
    RA -->|IHighScoreWriter| I["Infrastructure"]
    RA -->|IResultQuery| RP["Result Presentation"]
    IC["Infrastructure.Content"] -->|IGameRulesProvider| T2
```

矢印は情報の流れ。ラベルは使う契約。

## 2. Contracts.Common

### 2.1 モードと開始条件

```csharp
public enum GameMode { Normal, Tutorial }

public sealed class GameStartRequest
{
    public GameMode Mode { get; }
}
```

- architecture.md 3.1「営業開始時のモード等は Game 内部の Domain 型に依存しない形で定義する」に従う。
- `GameMode` から Core の `GameRules` への変換は、`IGameRulesProvider`（3.5）が行う。

### 2.2 シーン遷移

```csharp
public interface ISceneNavigator
{
    UniTask GoToStartAsync(CancellationToken ct);
    UniTask GoToGameAsync(GameStartRequest request, CancellationToken ct);
    UniTask GoToResultAsync(CancellationToken ct);
}

// Game Scope が開始条件を受け取るための読み取り専用の契約
public interface IGameStartRequestSource
{
    GameStartRequest Current { get; }
}
```

- 実装は `Infrastructure`（SceneNavigation）、Root。
- Result の再プレイは、直前の `GameStartRequest` で `GoToGameAsync` を呼ぶ。

### 2.3 ハイスコア

```csharp
public interface IHighScoreReader
{
    int Get(GameMode mode);
}

public interface IHighScoreWriter
{
    // H_new = max(H_old, score)。更新がなければ書き込まない
    HighScoreUpdate Submit(GameMode mode, int score);
}

public sealed class HighScoreUpdate
{
    public int Previous { get; }
    public int Current { get; }
    public bool IsNewRecord { get; }
    public bool SaveFailed { get; }   // 失敗しても結果は失わない（architecture.md 9.2）
}
```

- 実装は `Infrastructure`（Persistence、PlayerPrefs）、Root。
- `IHighScoreReader` は Start、`IHighScoreWriter` は Result Application だけが受け取る。
- 記録対象のモード（チュートリアルを記録するか）は未決（team-development.md 0.2）。

### 2.4 設定

```csharp
public enum HeatInputMethod { Knob, Wheel }

public interface ISettingsReader
{
    ReadOnlyReactiveProperty<HeatInputMethod> HeatInputMethod { get; }
    ReadOnlyReactiveProperty<float> WheelSensitivity { get; }
    ReadOnlyReactiveProperty<float> BgmVolume { get; }   // 0..1
    ReadOnlyReactiveProperty<float> SeVolume { get; }    // 0..1
}

public interface ISettingsWriter
{
    void SetHeatInputMethod(HeatInputMethod value);
    void SetWheelSensitivity(float value);
    void SetBgmVolume(float value);
    void SetSeVolume(float value);
    void Save();   // 設定画面を閉じたときに呼ぶ
}

public interface ISettingsScreen
{
    void Open();
    ReadOnlyReactiveProperty<bool> IsOpen { get; }
}
```

- 値の保持と永続化は `Infrastructure`（Configuration）、Root。設定値はシーンをまたいで保持される（architecture.md 10）。
- `ISettingsWriter` は Settings だけが受け取る。`ISettingsScreen` は Start・Game（一時停止メニュー）が受け取る。
- いずれもクライアント設定であり、Core の状態を直接変更しない（architecture.md 10）。
- 変更通知を R3 で行うかどうかは未決（team-development.md 0.2）。本草案は R3 案。

### 2.5 音

```csharp
public interface IAudioPlayer
{
    void PlayBgm(string id);
    void StopBgm();
    void PlaySe(string id);
}
```

- 実装は `Infrastructure`（Audio）、Root。BGM はシーンをまたいで途切れずに鳴らす。音量は `ISettingsReader` を購読して反映する。

## 3. Contracts.Game と Core の型

### 3.1 入力（architecture.md 6）

Core の型：

```csharp
public enum PlayerSlot { Player1, Player2 }

public readonly struct Vector2F { public float X { get; } public float Y { get; } }

public readonly struct PlayerInput
{
    public Vector2F Move { get; }        // State。各成分 -1..1
    public bool HasKnob { get; }         // State。つまみが有効か
    public float Knob { get; }           // State。つまみの絶対位置 0..1
    public float WheelDelta { get; }     // Delta。前回の消費からの累積。感度は Type I で掛ける
    public bool Receive { get; }         // Edge。受け取りの押下
    public bool Deliver { get; }         // Edge。納品の押下
}

public readonly struct InputFrame
{
    public PlayerInput Player1 { get; }
    public PlayerInput Player2 { get; }
}
```

Contracts.Game の契約：

```csharp
// Type I だけが受け取る（書込権限）
public interface IInputSessionWriter
{
    void SetMove(PlayerSlot slot, Vector2F value);
    void SetKnob(PlayerSlot slot, float value);
    void ClearKnob(PlayerSlot slot);           // つまみの切断・入力方式の変更時
    void AddWheel(PlayerSlot slot, float delta);
    void PressReceive(PlayerSlot slot);
    void PressDeliver(PlayerSlot slot);
}

// Type II だけが受け取る（取得・消費権限）
public interface IInputSessionReader
{
    // 2人分を不可分に取得し、Delta・Edge を消費する。取得できなければ false で、Core を進めない
    bool TryTake(out InputFrame frame);

    // 一時停止の境界（architecture.md 6.2）
    void Suspend();   // Delta・Edge を破棄し、以後は蓄積しない。State は更新を続ける
    void Resume();    // 再開境界を確定。以後の Delta・Edge を受け付ける
}
```

- Offline では `OfflineInputSession` が両方を実装し、同一インスタンスとして登録する（architecture.md 6.1）。
- 火力の入力方式（つまみ・ホイール）の切り替えと感度は Type I が `ISettingsReader` を見て反映する。Core は `HasKnob` と `WheelDelta` のどちらが来ても解釈できるようにする。
- 一時停止中に押し続けているボタンを、再開時の新しい押下として扱わない（architecture.md 6.2）。

### 3.2 営業制御（architecture.md 7.1, 7.2）

```csharp
// Core
public enum ControlRequest { Pause, Resume }
public enum GameStatus { Running, Paused, Finished }

// Contracts.Game。Type I が受け取り、Type II が実装する
public interface IGameControl
{
    void Request(ControlRequest request);
}
```

- Type II は要求をキューに入れ、通常 Tick と直列化して Core に適用する。同時に実行しない。
- 制御だけでは Tick とゲーム内時間を進めない。
- 途中退出は営業制御ではなく、`ISceneNavigator.GoToStartAsync` で行う。Game Scope の破棄で Driver が止まる（architecture.md 12.4）。

### 3.3 Core の入口（Type II だけが使う）

```csharp
public sealed class GameSimulation
{
    public GameSimulation(GameRules rules, int seed);

    public WorldState Current { get; }                 // 初期公開状態の配信に使う
    public StepResult Step(InputFrame input);          // S_{t+1} = F(S_t, I_t)
    public StepResult Apply(ControlRequest request);   // S'_t = G(S_t, C)
}

public sealed class StepResult
{
    public WorldState State { get; }
    public IReadOnlyList<GameEvent> Events { get; }    // この遷移で発生した一過性の事象（発生順）
    public GameResult Result { get; }                  // Finished に遷移したときだけ非 null
}
```

- `GameSimulation` は `RegisterTypeII()` でだけ登録し、ほかのパッケージには Inject しない（team-development.md 8.4）。
- Paused の間は `Step` を呼ばない。Finished の後は `Step` も `Resume` も受け付けない。

### 3.4 公開状態と出力（architecture.md 7.3, 8）

Core の型（すべて不変。仮の項目はゲーム内容に合わせて足す）：

```csharp
public sealed class WorldState
{
    public long Tick { get; }
    public long RemainingTicks { get; }         // 制限時間なしは -1
    public GameStatus Status { get; }
    public int Score { get; }
    public IReadOnlyList<PlayerState> Players { get; }
    public IReadOnlyList<EntityState> Entities { get; }
    public IReadOnlyList<StationState> Stations { get; }
}

public sealed class PlayerState
{
    public PlayerSlot Slot { get; }
    public int EntityId { get; }
    public int HeldEntityId { get; }            // 何も持っていなければ -1
}

public sealed class EntityState
{
    public int Id { get; }                      // Type III は Id 集合の差分で View を生成・更新・破棄する
    public EntityKind Kind { get; }
    public Vector2F Position { get; }
    public Vector2F Velocity { get; }
}

public enum EntityKind { Player, Ingredient, Dish, Bug, FallingObject }   // 仮

public sealed class StationState                // コンロ等。仮
{
    public int Id { get; }
    public float Heat { get; }                  // 火力 0..1
    public float Temperature { get; }
    public CookStage Stage { get; }
    public float Progress { get; }              // 0..1
    public float Quality { get; }               // 0..1
}

public enum CookStage { Empty, Raw, Cooking, Done, Burnt }   // 仮

public readonly struct GameEvent
{
    public long Tick { get; }
    public GameEventKind Kind { get; }
    public int EntityId { get; }                // 対象がなければ -1
    public int Value { get; }                   // 得点の増減等
}

public enum GameEventKind { DeliverySucceeded, DeliveryFailed, Collision, Burnt, RandomEventStarted, RandomEventEnded }   // 仮
```

Contracts.Game の契約：

```csharp
// Type II が実装し、Type III と Type I が購読する
public interface IGameOutput
{
    ReadOnlyReactiveProperty<WorldState> World { get; }    // 持続的な状態。最新値で置き換える
    ReadOnlyReactiveProperty<GameStatus> Status { get; }   // Tick が進まなくても変化を配信する
    Observable<GameEvent> Events { get; }                  // 一過性の事象。発生順に、取りこぼしなく配信する
}
```

- 配信順は「`World` を更新 → その遷移の `Events` を発生順に → `Status` が変わっていれば `Status`」とする。
- Type III は購読を Driver の開始前に済ませる（architecture.md 12.4）。`World` は初期公開状態を持つ。
- Core は R3 を使わない。R3 で配信するのは Type II（architecture.md 5.2）。
- 表示用の `WorldState` と、将来の完全復元用の Checkpoint は別物とする（architecture.md 7.3）。

### 3.5 制作データ

```csharp
// Core
public sealed class GameRules
{
    public const int TicksPerSecond = 60;
    public long DurationTicks { get; }          // 通常営業 10,800。チュートリアルは -1（制限なし）
    public bool FailuresEnabled { get; }
    public string RandomEventPolicyId { get; }  // 妨害の出し方。チュートリアル用に差し替える
    // 以降、balance.json の項目を足す
}

// Contracts.Game。Infrastructure.Content が実装し、Type II が受け取る
public interface IGameRulesProvider
{
    GameRules GetRules(GameMode mode);
}
```

- 乱数の Seed は Type II が営業開始時に決め、`GameSimulation` に渡す。演出用の乱数は Type III が別に持つ（architecture.md 7.4）。
- Type III が使う表示用データ（visuals.json）の契約は未定。Unity の型を含むため、置き場所（Contracts.Game か Type III 内か）を詳細設計で決める。

### 3.6 営業結果の伝達（architecture.md 9, 12.3）

```csharp
// Core。Core が確定した不変の結果
public sealed class GameResult
{
    public int Score { get; }
    public int SuccessCount { get; }
    public int FailureCount { get; }
    public float AverageQuality { get; }
    public long PlayedTicks { get; }
}

// Contracts.Game。Type II が組み立てて渡す
public sealed class GameOutcome
{
    public Guid SessionId { get; }     // 1回の営業ごとに Type II が採番。重複受信の判定に使う
    public GameMode Mode { get; }      // Contracts.Common の型
    public GameResult Result { get; }
}

// Contracts.Game。Result Application（Root）が実装し、Type II が受け取る
public interface IGameResultSink
{
    void Submit(GameOutcome outcome);  // 同じ SessionId を2回受けても記録を二重に更新しない
}
```

Result 内部の取得契約（`Result` アセンブリ内）：

```csharp
public interface IResultQuery
{
    bool TryGetLatest(out ResultSnapshot snapshot);
}

public sealed class ResultSnapshot
{
    public GameOutcome Outcome { get; }
    public HighScoreUpdate HighScore { get; }   // 保存失敗時も Outcome は残る
}
```

- Type II は Finished を受け取ったら通常 Tick を止め、`IGameResultSink.Submit` を呼ぶ。
- Result Application は記録の更新を要求し、`ISceneNavigator.GoToResultAsync` を呼ぶ。保存の成否は Result 画面の表示を妨げない。
- Root には値（`GameOutcome`）だけを残す。Core・View・購読への参照は残さない（architecture.md 12.3）。
- 途中退出時は `Submit` を呼ばない（記録しない）。古い結果の有効期限・消去条件は詳細設計で決める。

## 4. 主な流れ

### 4.1 通常の Tick

```mermaid
sequenceDiagram
    participant D as Type II: Driver
    participant S as Session
    participant C as Core
    participant O as IGameOutput
    D->>D: 制御要求のキューを適用（あれば）
    D->>S: TryTake
    S-->>D: InputFrame
    D->>C: Step(frame)
    C-->>D: StepResult
    D->>O: World → Events → Status
```

### 4.2 一時停止と再開

architecture.md 6.2 の順序に従う。

1. Type I が `Control` の Esc を受けて `IGameControl.Request(Pause)` を呼ぶ。
2. Type II が `Apply(Pause)` で Paused を確定し、`IInputSessionReader.Suspend()` を呼ぶ。
3. Type II が `Status = Paused` を配信する。Type III が一時停止画面を出し、演出を止める（timeScale 等。変更箇所は一か所）。
4. 再開は逆順。Type II は `Resume()` を呼んでから `Apply(Resume)` を行い、次の Tick で最新の State を含む InputFrame を取得する。

### 4.3 営業終了

1. Core が終了条件の成立で Finished に遷移し、`StepResult.Result` を返す。
2. Type II が Driver を止め、`World`・`Events`・`Status` を配信し、`IGameResultSink.Submit` を呼ぶ。
3. Result Application が記録を更新し、Result Scene へ遷移する。Game Scope は破棄される。
4. Result Presentation が `IResultQuery` で結果を取得して表示する。
