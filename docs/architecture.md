## 26冬ハッカソン　アーキテクチャ v2

# 26冬ハッカソン07班 アーキテクチャ設計書 2.0

- Version: 2.0
- 対象: 2人協力型料理ゲーム（Offline版および将来的なOnline版）
- 審査状況: 基本アーキテクチャ承認済み。今回追加した3シーン構成および結果引継ぎの具体方針は採用案。
- 設計範囲: 機能分割、Packageの責務、依存関係、情報伝達、状態管理、実行モデルおよびLifecycle。具体的なクラス・メソッド・データ型の設計は対象外。

本書は従来のアーキテクチャ設計書と、開発体制文書および以降の設計審査を統合する。従来の設計と異なる方針を採用した箇所については、本書を新しい基本設計とする。ゲーム仕様、開発規約、クラス設計等は別途管理する。v1.0では練習を対象外とする。v1.1の追加範囲は仕様書15.2と本書12章末を参照。

## 1. 設計目的・基本原則

- Gameの世界状態および営業状態はCoreを唯一の正本とする。
- 2人分の入力をTick単位で統合し、入力イベントの頻度や描画周期によってゲーム世界の更新回数が変化しないようにする。
- CoreはUnity、描画、通信方式、DIコンテナ、リアクティブライブラリおよび外部の実時間に依存しない。
- アプリケーション全体を機能単位で分割し、各機能の性質に適した内部アーキテクチャを採用する。
- Package間の依存方向を明示し、可能な範囲でasmdefおよびC#標準のアクセス制御によって強制する。
- OfflineからOnlineへの拡張時に、Gameの基本的な責務分担およびCoreを維持できるようにする。
- AIによる実装を前提としつつ、人間が標準的なAPIと既存の設計知識によって読解・保守・レビューできる構造を優先する。
- 検査や可読性のためだけに独自のDSL、汎用APIのラッパー、独自のLifecycle管理基盤等を導入しない。

## 2. アプリケーション全体のアーキテクチャ

### 2.1 機能分割

| 機能・領域 | 責務 | 基本実行モデル |
|---|---|---|
| Start | タイトル、モード選択、営業開始要求、ハイスコア参照 | イベント駆動 |
| Game | 入力受付、入力統合、ゲーム世界の更新、営業制御、可視化 | イベント駆動・固定周期・リアクティブの複合 |
| Result | 確定した営業結果の処理、ハイスコア更新要求、結果表示、再プレイ等 | 営業終了を契機とする処理・イベント駆動 |
| Settings | 設定画面、設定値の取得・変更 | イベント駆動・必要に応じたリアクティブ処理 |
| Common Contracts | アプリケーション共通の接続契約 | 実行機構を持たない |
| Game Contracts | Game固有の入力・制御・出力・結果伝達の契約 | 実行機構を持たない |
| Infrastructure | 永続化、設定保持、音声、シーン遷移、制作データ読込等の具体的実装 | 外部機構に依存 |
| Composition Root | 各機能の構築、DI、依存関係の接続、インスタンスの寿命管理 | 起動・終了・シーン切替時 |

Type I・II・IIIはGameの内部アーキテクチャであり、Start・Result・Settingsに適用することを要求しない。

Flowを独立したPackageとして新設しない。従来Flowに割り当てることを検討していた責務はGameの営業制御、Result、Settings、Infrastructureに分配する。必要な場合は既存Package内に制御要求を扱うHandler等を配置する。

### 2.2 全体の実行・情報伝達経路

```mermaid
flowchart TD
    CR["Composition Root<br/>依存構築・寿命管理"]
    S["Start<br/>開始要求・記録参照"]
    G["Game<br/>入力・Simulation・可視化"]
    R["Result<br/>結果処理・記録更新・表示"]
    ST["Settings<br/>設定の取得・変更"]
    CC["Common Contracts"]
    GC["Game Contracts"]
    I["Infrastructure<br/>永続化・設定保持・音声・シーン遷移"]

    CR -. 構築 .-> S
    CR -. 構築 .-> G
    CR -. 構築 .-> R
    CR -. 構築 .-> ST
    CR -. 構築 .-> I

    S -->|開始要求| CC
    G -->|確定した営業結果| GC
    GC -->|結果を受け渡す| R
    R -->|記録更新・画面遷移要求| CC
    S -->|設定画面の利用| ST
    G -->|設定画面の利用| ST
    ST -->|設定の取得・変更| CC
    CC <-->|契約を介した処理| I
```

本図は論理的な実行・情報伝達を示す。機能間の直接参照を許可する図ではない。例えばSettingsの利用要求は共通契約を介する。

## 3. 静的な依存関係

### 3.1 Common ContractsとGame Contracts

Common ContractsはGameの実装に依存しないアプリケーション共通の契約を定義する。シーン遷移、ハイスコアの読み取り・更新、設定の読み書き・通知、音声等を含む。営業開始時のモード等、アプリケーションレベルの開始条件が必要な場合も、Game内部のDomain型に依存しない形で定義する。

Game Contractsは入力の書き込み・取得、営業制御、公開状態の配信、確定した営業結果の伝達等、Gameに固有の契約を定義する。Coreが公開する不変なデータ型を参照してよい。

Common ContractsはGame ContractsおよびCoreを参照しない。Game ContractsがCommon Contractsを参照する必要がある場合も循環依存を発生させない。原則として独立したasmdefによって両者を分離する。

### 3.2 Package間の参照図

矢印は参照する側から参照される側への静的依存を表す。Gameは複数のAssemblyの総称であり、単一のAssemblyを要求するものではない。

```mermaid
flowchart TD
    CR["Composition Root"]
    S["Start"]
    G["Gameの各Package"]
    R["Result"]
    ST["Settings"]
    I["Infrastructure"]
    CC["Common Contracts"]
    GC["Game Contracts"]
    C["Core"]

    CR --> S
    CR --> G
    CR --> R
    CR --> ST
    CR --> I
    S --> CC
    G --> CC
    R --> CC
    ST --> CC
    I --> CC
    G --> GC
    R --> GC
    GC --> C
    G --> C
    R -. 必要な公開結果型のみ .-> C
    I -. Game固有の実装に限る .-> GC
```

- StartはGameおよびResultの実装を参照しない。
- GameはStart・Result・Settingsの具象実装を参照しない。
- ResultはCore内部の可変状態やGameの実行機構を参照しない。公開された結果データのみを利用する。
- 各機能はInfrastructureの具象実装を直接参照しない。
- Infrastructureの共通サービスはGameに依存しない。Game固有の制作データ等を扱う実装だけは、必要なGame Contractsまたは公開データ型への依存を許可する。
- Coreは他の機能およびContractsに依存しない。
- Composition Rootは各機能の実装を構築・接続するために必要な参照を持つ。ただしゲームルール・画面ロジック・永続化処理自体は持たない。

共有契約を利用する際にCore型への直接のAssembly参照が必要な場合は、公開データ型の利用に限定する。参照許可と状態変更権限は区別する。

## 4. Startの内部アーキテクチャ

StartはGameとは独立した機能とする。UIを介して営業開始を要求し、営業開始に必要な条件だけを渡す。Game世界の生成・初期化方法やGame内部のPackageを認識しない。

```mermaid
flowchart TD
    subgraph Start
        V["View"] -->|操作イベント| P["Presenter"]
        P --> H["Handler"]
        H --> U["UseCase"]
        U -->|処理結果| H
        H -->|表示情報| P
        P -->|表示操作| V
    end
    U --> CC["Common Contracts"]
    CC --> N["Infrastructure: シーン遷移"]
    CC --> R["Infrastructure: ハイスコア参照"]
    CC --> ST["Settingsの利用"]
```

上記は論理的な責務を示す。各責務に必ず1個ずつクラスを用意することを要求しない。画面の初期表示時に最新のハイスコアを取得し、営業開始要求に応じてシーン遷移を要求する。Startはハイスコアの更新を担当しない。

## 5. Gameの内部アーキテクチャ

### 5.1 実行モデル

| Package | 責務 | 実行モデル |
|---|---|---|
| Type I | プレイヤー操作および営業制御要求の受付 | イベント駆動 |
| Session | 入力の保持、集約、取得・消費 | 入力受付とTick取得の境界 |
| Type II | 入力取得、Coreの実行、営業制御、更新結果の伝達 | 固定周期・同期的な制御 |
| Core | ゲーム世界・営業状態・状態遷移の管理 | 明示的なメソッド呼び出しによる状態遷移 |
| Type III | 公開状態の解釈、表示・演出、ViewのLifecycle管理 | リアクティブ |

### 5.2 実行・情報伝達経路

```mermaid
flowchart TD
    subgraph T1["Type I: イベント駆動"]
        IV["View"] --> IP["Presenter"] --> IH["Handler"] --> IU["UseCase"]
        CV["営業制御操作"] --> CH["営業制御の受付・伝達"]
    end
    IU --> IW["Game Contracts: 入力書込"]
    IW --> S["Session"]
    S --> IR["Game Contracts: 入力取得"]
    CH --> CT["Game Contracts: 営業制御要求"]
    subgraph T2["Type II: 同期的実行"]
        D["固定周期Driver"] --> U["Simulationの実行統括"]
        CU["営業制御の実行統括"]
        U --> X["状態変更の直列化"]
        CU --> X
        X --> C["Core"]
        C -->|公開状態・事象・結果| O["更新結果の伝達"]
    end
    U -->|Tickの入力を要求| IR
    IR -->|InputFrame| U
    CT --> CU
    O --> B["Game Contracts: 出力契約"]
    B --> OU
    B -->|確定した営業結果| R["Resultの結果処理"]
    B -->|営業状態の通知| T1
    subgraph T3["Type III: リアクティブ"]
        OU["UseCase"] --> OH["Handler"]
        OH -->|R3| OP["Presenter"] --> OV["View"]
    end
```

通常の入力イベントによってCoreを直接実行しない。Type IIはCoreの状態変更を一元的に統括し、通常更新と制御要求を並行して適用しない。Core自身はR3、Unityイベント等を発行しない。状態遷移の結果を返し、Type IIが契約を介して必要な受信先へ伝達する。

例外として、操作の案内（W87）のために、Type I が `Game Contracts: 入力の様子の読み取り`（`IInputActivityReader`：鍋・火を動かしているか、つまみが効いているか、火力を操作したか）を公開し、Type III が読む。読むだけの値で、Session・Core・営業の状態を変えない。現在の State 入力の正本は引き続き Session とし（13章）、この値は表示のためだけに使う。（moppu599 の決定 2026-12-23、事後審査 M11）

### 5.3 Game内部の静的な依存関係

```mermaid
flowchart TD
    CR["Composition Root"]
    T1["Type I"]
    T2["Type II"]
    T3["Type III"]
    S["Session"]
    GC["Game Contracts"]
    CC["Common Contracts"]
    C["Core"]
    CR --> T1
    CR --> T2
    CR --> T3
    CR --> S
    T1 --> GC
    T2 --> GC
    T3 --> GC
    S --> GC
    GC --> C
    T1 --> C
    T2 --> C
    T3 --> C
    S --> C
    T1 --> CC
    T2 --> CC
    T3 --> CC
```

Type I・II・III・Sessionは互いの具象実装を直接参照しない。Common Contractsへの参照は実際に必要なものに限定する。Coreへの参照を必要とする場合も、Type II以外はCoreの状態変更を行わない。必要なアクセス制御は詳細設計で具体化する。

## 6. Sessionと入力同期

[D02 #9](https://github.com/traP-jp/h26w_07/issues/9) の入力契約を2026-12-11に [D08](design/D08_自作つまみと火力入力.md) に合わせて改訂した。自作つまみは設定火力の絶対値を指定し、市販マウスは相対変化量を送る。入力元の選択はType Iで完結し、Coreの公開型は操作の意味だけを表す。D08の機器側の送信方法と実機検証はレビュー対象とする。

### 6.1 入力の分類

| 種類 | 例 | 保持規則 |
|---|---|---|
| State | 移動方向、設定火力の指定（PowerTarget） | 最新値を保持。設定火力の指定がなければ `null` |
| Delta | 設定火力の変化要求（PowerDelta） | 絶対値指定がない間だけ、次回消費まで加算・累積 |
| Edge | 受取・納品操作（Interact） | 次回消費までboolで記録。複数押下は1回にまとめる |

Sessionの入力書込契約と入力取得契約を分離する。Type Iには書込権限を、Type IIには取得・消費権限を与える。Offlineでは両契約が同一のSession実体に接続されることを保証する。

2人分の入力を不可分なInputFrameとして扱い、Tickごとの取得および消費を原子的に実行する。無操作も有効な入力である。入力が取得できなければCoreを更新しない。

#### 6.1.1 入力の意味論と公開型（D02-1・D02-6）

Coreの公開型として、不変な値であるInputFrameをPotInputとFireInputの直積として定義する。人間、NPC、ネットワークなどの入力主体は型に含めない。役割は意味論的に分離するが、時間的には同一Tickの不可分な値として扱う。

| 型 | フィールド | 型・分類 |
|---|---|---|
| PotInput | Move | Vector2F / State |
| PotInput | Interact | bool / Edge |
| FireInput | Move | Vector2F / State |
| FireInput | PowerTarget | float? / State。0〜1の設定火力を指定し、指定なしは `null` |
| FireInput | PowerDelta | float / Delta。指定があるときは0 |
| InputFrame | Pot, Fire | PotInput, FireInput |

Vector2FはUnity非依存の2次元ベクトル型。フィールド名と型は契約の具体形を示し、構築・等価性等の実装詳細は実装時に定める。

Interactは前回の消費以降に新しい押下が1回以上あったことを示す。長押しは新たなEdgeではない。同一Tickまでに複数回押下してもtrueの1回分として扱う。受取と納品の区別はCoreが現在の鍋の位置・料理保持状態から決める。料理を保持しているかどうか（例：HasOrder）はCoreの世界状態であり、入力のInteractとは別の意味を持つ。

#### 6.1.2 火力変更の責務（D02-2）

- **Type I** は起動時・再接続時を含め、自作つまみの有効な位置を取得したら、全可動域を0〜1に正規化して `SetPowerTarget` に渡す。つまみが静止していても優先し、その間の火力用ホイール入力は捨てる。感度設定は絶対値には適用しない。
- **Type I** は有効なつまみ位置がない間だけ、マウスホイールの変化量を正規化し、感度を適用して `AddPowerDelta` に渡す。正負の変化量はイベントごとに丸めたり上限で切ったりしない。
- **Session** は最新の指定値と消費前の変化量を6.1.3節の規則で管理する。**Type II** は確定した `InputFrame` を取得してCoreに渡す。入力元は両者の契約に含めない。
- **Core** は通常Tickで設定火力を一度だけ更新する。次に、氷による弱体化を反映して実効火力を求める。設定火力を実効火力で上書きしない。D03の `FireState` には両方を公開する。

```csharp
float requested = input.PowerTarget ?? (currentPower + input.PowerDelta);
float nextPower = Math.Clamp(requested, 0f, 1f);
```

`input` は `FireInput`、`currentPower` は更新前の設定火力。絶対値と差分は同時に適用しない。相対入力は1Tick分を合計してから一度だけ0〜1に収め、超過分を次のTickに持ち越さない。

| 更新前 | PowerTarget | PowerDelta | 更新後の設定火力 |
|---|---|---|---|
| 0.80 | 0.30 | 0 | 0.30 |
| 0.80 | 0.00 | 0 | 0.00 |
| 0.80 | `null` | 0 | 0.80 |
| 0.95 | `null` | +0.20 と −0.10 の合計 +0.10 | 1.00 |
| 1.00 | `null` | −0.10（次のTick） | 0.90 |
| 0.00 | `null` | −0.30 | 0.00 |
| 0.00 | `null` | +0.10（次のTick） | 0.10 |

#### 6.1.3 Session契約（D02-3）

以下のインターフェースはGame Contractsに置く。InputFrame・PotInput・FireInput・Vector2FはCoreの公開型とする。Type Iは書込契約のみ、Type IIは取得・消費および停止・再開の契約を利用する。Offlineでは同一Session実体に両契約を接続する。

```csharp
public interface IInputSessionWriter
{
    void SetPotMove(Vector2F move);
    void PressInteract();
    void SetFireMove(Vector2F move);
    void SetPowerTarget(float? target);
    void AddPowerDelta(float delta);
}

public interface IInputSessionReader
{
    bool TryTake(out InputFrame frame);
    void Suspend();
    void Resume();
}
```

- 初期状態は `PowerTarget = null`、`PowerDelta = 0`。有効な0は最小火力の指定を意味する。
- `SetPowerTarget(value)` で有効な指定を受け取ったら、未消費の火力差分を破棄する。指定中は `AddPowerDelta` を蓄積しない。これにより、同じTick内でマウス操作の後につまみが有効になっても、古い差分が後から適用されない。
- `SetPowerTarget(null)` は指定を解除する。その後に受け付けた新しい差分だけを使う。指定の解除自体は設定火力を変えない。
- `TryTake` 成功時は移動方向と `PowerTarget` を保持し、Delta・Edgeだけを消費する。失敗時は消費しない。取得・停止・再開を扱うReaderの契約は従来どおりとする。

| 状況 | TryTake | Pot.Move / Interact | Fire.Move / PowerTarget / PowerDelta |
|---|---|---|---|
| つまみなし、無操作 | true | (0,0) / false | (0,0) / null / 0 |
| 鍋を右、火を奥へ動かし、受取・納品を押す | true | (1,0) / true | (0,1) / null / 0 |
| 同じ移動を維持し、ホイールで+0.02、−0.01変更 | true | (1,0) / false | (0,1) / null / +0.01 |
| 移動を止め、つまみを70%に合わせる | true | (0,0) / false | (0,0) / 0.70 / 0 |
| つまみを70%で保持し、ホイールを回す | true | (0,0) / false | (0,0) / 0.70 / 0 |
| 取得失敗 | false | 使用不可 | 使用不可 |

座標成分の例は右・奥を正とする表記例であり、正式な座標系の詳細はD09に従う。取得失敗はゼロ入力とは異なり、Coreを進めない。

### 6.2 停止・再開時の入力（A-10）

一時停止中もState入力の最新値はSessionが保持する。**再開時の入力状態の正本はSessionに保持されているStateとする。** 停止直前の古いStateを復元する方式は採用しない。

CoreがPausedである間、Stateの変化をゲーム世界に適用しない。これは物理入力の状態とゲーム世界の状態を区別するものである。

| 種類 | 停止中 | 再開時 |
|---|---|---|
| State | 移動方向とPowerTargetの最新値を保持する。切断による指定解除も反映する | 再開後の最初の通常Tickで最新Stateを反映する |
| Delta | 蓄積しない。停止時の未消費分も破棄 | 再開後に発生した入力のみ受付 |
| Edge | 蓄積しない。停止時の未消費分も破棄 | 再開後に発生した新しい押下のみ受付 |

```mermaid
sequenceDiagram
    participant I as Type I
    participant S as Session
    participant T as Type II
    participant C as Core
    I->>T: Pause要求
    T->>C: 営業状態をPausedへ変更
    C-->>T: 確定したPaused状態
    T->>S: 通常入力の消費を停止・Delta/Edge破棄
    Note over T,C: 通常Tickを進めない
    loop 一時停止中
        I->>S: Stateの最新値を更新
        I->>S: Delta/Edge（破棄）
    end
    I->>T: Resume要求
    T->>S: Stateの有効性・再開境界を確定
    T->>C: 営業状態をRunningへ変更
    C-->>T: 確定したRunning状態
    T->>S: 最初のInputFrameを取得
    S-->>T: 最新Stateと再開後の入力
    T->>C: 通常Tickを実行
```

停止・再開境界で入力の受付、破棄、取得が競合しないようにする。Stateの観測は停止させないことを原則とし、Unity Input Systemの標準API等を利用する。

#### デバイス切断・再接続（D02-5）

デバイスの接続状態はType Iが管理する。Session・Type II・Coreにはデバイス切断通知を送らない。切断による営業の自動停止は行わない。

- 移動キーを押したまま切断した場合は該当入力元のStateを無効化し、残る有効な入力を反映する。再接続時は現在のStateを再取得し、古い押下を新しいEdgeとして扱わない。停止中に押したままのボタンも再開時の新しいEdgeにしない。WindowsでPicoとPCの矢印入力を区別できない場合に限り、[D08第3節](design/D08_自作つまみと火力入力.md)の例外に従う。
- つまみを切断したらType Iが `SetPowerTarget(null)` を呼ぶ。切断時の設定火力を維持し、以降はマウスの新しい差分を受け付ける。
- 起動時・再接続時は最初の有効値を得るまで指定なしとする。接続通知だけで0や過去の値を設定しない。値が得られたらつまみを優先し、次の通常Tickでその位置に合わせる。停止中に取得した場合は再開後の最初の通常Tickまでゲーム世界に適用しない。

## 7. Type IIとCoreの状態遷移

### 7.1 Coreの責務と正本

Coreはゲーム世界の唯一の正本であり、以下を保持する。

- Entityの位置・移動・衝突・生成・消滅
- 火力・温度・調理状態・品質・スコア
- ゲーム内時間・Tick・営業状態
- ゲームに影響する疑似乱数生成器の状態・イベント予約状態
- 営業終了時に確定する結果

CoreはDomain Objectの内部状態をカプセル化し、外部には不変な公開状態のみを返す。公開状態を通じてCoreの可変状態を変更できてはならない。

Core内部は[D10　Coreのパッケージ分割と状態管理](design/D10_Coreのパッケージ分割と状態管理.md)に従い、`GameSimulation`、機能群ごとのDispatcher、個々の規則の3階層に分ける。`GameSimulation` が営業・盤面・注文の状態を保持する。各機能は必要な値だけを受け取り、次の値を返す。乱数状態は `BusinessState` に置き、生成処理は `Random` に分ける。公開契約はD02〜D05を維持する。

通常の状態遷移を次式で表す。

$$
S_{t+1}=F(S_t,I_t)
$$

$S_t$はTick $t$における世界の状態、$I_t$は2人分の確定入力である。乱数の内部状態およびイベント予約状態も$S_t$に含める。

営業制御による状態遷移は次式で表す。

$$
S'_t=G(S_t,C)
$$

$C$はPause・Resume等の制御要求である。営業制御だけではTickおよびゲーム内時間を進めない。同一Tickで複数の制御遷移が発生しても、確定した結果の伝達順序を維持する。

### 7.2 営業状態

```mermaid
stateDiagram-v2
    [*] --> Running: 初期化完了
    Running --> Paused: Pause
    Paused --> Running: Resume
    Running --> Finished: 営業終了条件成立
    Finished --> [*]
```

- Paused中は通常の世界更新を実行しない。
- Finishedに到達した後は通常更新および再開を行わない。
- 営業終了条件（通常営業では180秒経過）はCoreが判定する。
- 一時停止・再開等は通常のInputFrameとは別の制御経路で受け付ける。一時停止中も再開要求を処理できなければならない。
- 通常更新と制御要求はType IIが直列化する。別スレッドからCoreを同時に実行しない。
- D02-4：営業制御要求を通常Tickより優先する。既に実行中のTickは中断せず完了させる。次のTickの開始前に制御要求を処理し、CoreがRunningの場合のみInputFrameを取得して通常Tickを実行し、出力を配信する。Paused中は通常Tickを実行しない。制御による状態変更は通常Tickがなくても配信する。
- 一時停止中の実時間をDriverの未実行Tickとして積算しない。再開後に停止時間分をまとめて処理しない。
- FixedTickDriverの発火とゲーム内時間の進行を区別する。Coreの通常更新が実行された場合にのみゲーム内時間が進行する。

### 7.3 出力契約

Coreは公開状態および必要な一過性の事象を値として返す。Type IIが出力契約を介してType III等へ配信する。営業終了時には確定した営業結果をResultへの受け渡し契約に渡す。

持続的な公開状態は最新値によって置き換えてよい。一過性の事象（納品成功、衝突、焦げ等）は必要に応じて取りこぼしや重複を防ぎ、伝達順序を保証する。営業状態の変更は通常Tickが進まなくても配信する。

Coreは表示命令、Prefab、保存先、Scene名等を認識しない。表示用WorldStateと、将来的な完全復元用Checkpointは区別する。

### 7.4 ランダムイベント・決定性

ランダムイベントはCore内部の同期的な状態遷移の一部として処理する。発生時刻・条件・適用順序を明示し、外部タイマーや独立したイベント発行によって世界を更新しない。演出用乱数と世界に影響する乱数は分離する。

Coreの初期状態、ゲームルール、InputFrame列、制御要求の適用順序、乱数Seed・アルゴリズム・消費順序、Entityの処理順序、数値演算規則が一致する場合に同一の状態遷移を得られることを目指す。異なる実行環境での決定性は実装時に検証する。

## 8. Type III・可視化・演出停止

### 8.1 表示とViewのLifecycle

Type IIIは公開状態を解釈し、Unity上での表示を行う。Coreの状態変更権限は持たない。

Core上のEntityId集合を$E$、現在管理しているViewのEntityId集合を$V$とする。

| 操作 | 対象 |
|---|---|
| 生成 | $E\setminus V$ |
| 更新 | $E\cap V$ |
| 破棄 | $V\setminus E$ |

CoreからViewの生成・破棄を直接命令しない。最新の公開状態からViewを再構築できるようにする。消滅演出を行う場合も論理的な管理対象から先に除外する。

HUD等のStatic View、Entity View、Effect Viewの寿命を区別する。描画用の補間、アニメーション等は世界状態を変更しない。Unity上のView操作はメインスレッドで実行する。

### 8.2 演出の停止（A-11）

一時停止・再開の演出制御にはUnity・DOTween等の標準機能を使用する。独自の時間管理基盤は導入しない。

```mermaid
flowchart TD
    C["Core: Paused / Running"] -->|確定した状態| T["Type II"]
    T -->|実行停止・再開| D["通常Tickの制御"]
    T --> B["Game Contracts: 出力契約"]
    B --> T3["Type III"]
    T3 --> V["ゲーム演出の停止・再開"]
    T3 --> M["一時停止メニューの表示・操作"]
    V --> U["Unity標準の時間制御等"]
    M --> UI["スケールされない時間等"]
```

Coreの停止はType IIが保証する。UnityのtimeScale等をCoreの営業状態の正本としない。

具体的にはTime.timeScale、DOTweenの更新モード、Animator・ParticleSystem等の標準機能を利用することを有力案とする。一時停止中も制御入力・設定画面・必要なUIは動作可能にする。timeScaleを利用する場合は変更箇所を一箇所に限定し、Game Scene退出時に復元する。音声や実時間ベースの非同期処理については停止対象を仕様に従って決定する。

## 9. Resultの内部アーキテクチャ

### 9.1 Gameとの責務分離

Gameは営業終了を判定して結果を確定する。Resultは確定した営業結果を受け取り、記録更新を要求し、結果画面を提供する。CoreおよびType IIはハイスコアの保存方法やResult画面の実装を認識しない。

ResultはGameの公開結果データのみを利用する。結果データにはスコア、成功数、失敗数、平均品質、営業モード等、結果処理に必要な情報を含めることを想定する。具体的な項目はゲーム仕様に従う。

### 9.2 結果処理と画面表示

```mermaid
flowchart TD
    subgraph Game
        C["Core"] -->|確定結果| T["Type II"]
    end
    T --> GC["Game Contracts: 結果伝達"]
    subgraph RA["Result: Application（シーン表示から独立）"]
        U["UseCase: 結果処理"]
        K["確定結果・処理結果の一時保持"]
        U --> K
    end
    GC --> U
    U --> CC["Common Contracts: 記録更新・遷移"]
    CC --> I["Infrastructure: 永続化・シーン遷移"]
    K -->|結果の取得契約| H
    subgraph RP["Result: Presentation"]
        H["Handler"] --> P["Presenter"] --> V["View"]
        V -->|操作| P
    end
    P -->|再プレイ・タイトルへ戻る要求| H
    H -->|操作要求| U
```

ResultのApplication部分は営業結果の確定を契機に実行する。Presenter・Viewの生成や表示成功を保存処理の前提としない。

ハイスコア更新を要求する主体はResultのUseCaseであり、永続化の具体的な処理はInfrastructureが担当する。更新規則は原則として次式で表す。

$$
H_{\mathrm{new}}=\max(H_{\mathrm{old}},S)
$$

同一結果を複数回受け取っても不正な記録更新を起こさないようにする。記録更新がない場合は不要な書き込みを行わない。保存に失敗しても確定結果を失わない。保存の再試行方法や失敗表示、記録対象となるモードは詳細設計で決定する。

## 10. Settingsの内部アーキテクチャ

SettingsはStart・Gameから共通利用できる独立した機能とする。設定画面と設定値の保持を分離する。Resultからの利用が必要になった場合も同じ契約を用いる。

```mermaid
flowchart TD
    S["Start"] --> A["Common Contracts: 設定画面の利用"]
    G["Game"] --> A
    A --> V
    subgraph Settings
        V["View"] --> P["Presenter"] --> H["Handler"] --> U["UseCase"]
        U -->|設定・処理結果| H
        H -->|表示情報| P
        P -->|表示操作| V
    end
    U --> CC["Common Contracts: 設定の取得・変更・通知"]
    CC --> I["Infrastructure: 設定保持・永続化"]
    I -->|契約を介した通知| T["Game Type I・音声等の利用側"]
```

設定値はSceneをまたいで保持され、設定画面を破棄しても失われない。設定項目、初期値、保存・適用タイミング、具体的な変更通知方法は別途定義する。

音量や入力感度等のクライアント設定とゲームルールに影響する設定は区別する。SettingsまたはInfrastructureがCore内部の状態を直接変更することは認めない。

## 11. InfrastructureとComposition Root

Infrastructureは外部機構への具体的な接続を担当する。PlayerPrefs等による永続化、設定値の保持、Unityのシーンロード、音声、制作データの取得等を含む。各機能の業務的判断やCoreのゲームルールをInfrastructureに置かない。

Composition Rootは実装と契約の接続、インスタンスの寿命、起動・終了プロトコルを担当する。VContainerのLifetimeScope等を利用する。Infrastructureの具体的な処理をComposition Rootに直接記述しない。

Root Scopeはインスタンスの寿命を表すものであり、Infrastructureという論理的な層と同義ではない。Root Scopeにアプリケーション全体のサービスや結果引継ぎ用の状態を置く場合も、各機能・サービスの責務は維持する。

## 12. Scene構成とLifecycle（3シーン構成案）

### 12.1 Scene構成

Start、Game、Resultをそれぞれ独立したUnity Sceneとする案を採用する。Settingsは独立した機能であるが、現時点では独立Sceneを要求しない。必要なSceneで共通UIを利用する。

```mermaid
stateDiagram-v2
    [*] --> Start
    Start --> Game: 営業開始
    Game --> Result: 営業終了・結果引継ぎ完了
    Game --> Start: 途中退出
    Result --> Start: タイトルへ戻る
    Result --> Game: 再プレイ
```

Sceneの遷移状態と、CoreのRunning・Paused・Finishedは別の状態空間である。CoreはUnity Sceneの存在を認識しない。Settings画面や一時停止画面の表示は、それ自体を独立Sceneへの遷移として扱う必要はない。

### 12.2 Scope構成

```mermaid
flowchart TD
    subgraph ROOT["Root Scope: アプリケーション全体の寿命"]
        CR["Composition Root: 共有依存の構築"]
        I["Infrastructure: 設定・記録・音声・制作データ・遷移"]
        RA["Result: Application側の結果処理・一時保持"]
    end
    ROOT --> SS
    ROOT --> GS
    ROOT --> RS
    subgraph SS["Start Scope: Start Sceneの寿命"]
        S["Start"]
        SU["Settings UI"]
    end
    subgraph GS["Game Scope: 1回の営業の寿命"]
        T1["Type I"]
        SE["Session"]
        T2["Type II"]
        C["Core"]
        T3["Type III"]
        GU["Settings UI・一時停止UI"]
    end
    subgraph RS["Result Scope: Result Sceneの寿命"]
        RP["Result: Presentation・画面操作受付"]
    end
```

矢印はScopeの親子関係を示す。各Scene ScopeはRootを参照できるが、Root側の共有サービスはScene Scope固有のインスタンスに依存しない。上図のScene Scopeが常に同時に存在することを意味しない。

### 12.3 営業結果のシーン間引継ぎ

従来案ではResultがGame Scene上のパネルであった。3シーン構成ではGame Scopeを破棄してからResult画面を構築するため、不変な結果データのシーン間引継ぎが必要となる。

今回の採用案では、ResultのApplication側をRoot Scopeで管理し、営業終了を契機に結果処理を開始する。結果データおよび必要な記録更新結果を一時保持し、Result Sceneはそのデータを契約を介して取得する。Rootの一時保持は営業結果のコピーを受け渡す機構であり、営業結果の計算・改変を行う新たな正本ではない。

```mermaid
sequenceDiagram
    participant C as Core
    participant T as Type II
    participant R as Result Application<br/>Root Scope
    participant I as Infrastructure<br/>永続化・遷移
    participant G as Game Scope
    participant P as Result Presentation<br/>Result Scope
    C-->>T: Finished・確定した営業結果
    Note over T: 通常Tickを停止
    T->>R: 結果伝達契約を介して引継ぎ
    R->>R: 不変な結果を一時保持
    R->>I: ハイスコア更新要求
    I-->>R: 更新結果または失敗
    R->>I: Result Sceneへの遷移要求
    I->>G: Game Sceneを退出
    Note over G: Driver・Session・Core・購読・Viewを解放
    I->>P: Result Sceneをロード・構築
    P->>R: 結果取得契約を介して参照
    R-->>P: 確定結果・記録更新結果
    P->>P: 結果画面を表示
```

この順序は論理的な処理順を示し、Unityの具体的なロード方式を規定しない。保存の失敗が結果表示を永久に妨げないようにする。また、Result Sceneのロードに失敗しても、Rootに引継ぎ済みの結果を失わないようにする。アプリケーションの異常終了に対する結果の完全な耐久性までは保証しない。

Game ScopeからRootへの引継ぎは値によって行い、Core、SceneのView、購読、Scene Scope内のサービス等への参照をRootに保持しない。Resultからの再プレイでは、新しいGame Scopeと新しいCoreを生成する。古い結果の有効期限・消去条件・重複通知対策は詳細設計で決定する。

結果処理の通知先はGame Contractsを介して接続し、GameからResultの具象実装を直接参照しない。既存の出力契約を利用するか、終端結果用の契約を設けるかは詳細設計で決定する。

### 12.4 Gameの起動・終了プロトコル

```mermaid
flowchart TD
    A["Game Scope構築"] --> B["制作データ・Core・Session初期化"]
    B --> C["表示側の購読開始"]
    C --> D["初期公開状態の配信"]
    D --> E["入力受付・通常Tick開始"]
    E --> F["営業終了または途中退出"]
    F --> G["Driver・ゲーム入力停止"]
    G --> H{"営業結果が確定済みか"}
    H -->|はい| I["結果をRoot側へ引継ぎ"]
    H -->|いいえ| J["購読解除・非同期処理の取消・View解放"]
    I --> J
    J --> K["表示時間制御の復元・Game Scope破棄"]
```

上記は順序上の制約を示す。結果処理・保存・Scene遷移の開始後も、Game側の破棄は安全に実行されなければならない。依存関係や購読の準備完了前にDriverを開始しない。Scene退出時には標準のLifecycleを利用してリソースを解放する。途中退出時の保存対象についてはゲーム仕様に従う。

### v1.1の追加　Gameでの通常営業と練習の切り替え

Start・Game・Resultの3シーンを維持する。Startで練習を選んだときだけ、Infrastructure.Contentの検証後に入場要求を予約する。遷移失敗時は予約を取り消す。GameLifetimeScopeで予約を一度だけ消費し、練習用の構成を選ぶ。シナリオ型はContracts.Tutorialに置く。Tutorial.Modelは課題の正本、Coreは盤面の正本。Type IIが入力と更新を仲介し、更新前後の状態と確定イベントを渡す。Modelは固定Tick末尾に遷移を確定し、Presenterは差分のみをViewへ反映する。

練習の完了画面はGame内に置く。途中退出とタイトル選択ではStartに戻る。本番選択では予約せずにGameを読み直す。入場ごとにScope、Core、Sessionを生成し、練習からResultへの遷移や得点保存は行わない。3章・5〜8章・11〜16章へのv1.1追加分は [公開契約・参照方向・検証](design/tutorial/contracts.md) を適用する。

## 13. 状態の正本と変更権限

| 状態・情報 | 正本または管理主体 | 変更の経路 |
|---|---|---|
| ゲーム世界・ゲーム内時間・営業状態 | Core | Type IIを介した状態遷移 |
| 未消費入力・現在のState入力 | Session | Type Iの書込、Type IIの取得・制御 |
| 確定した営業結果 | Coreが確定した不変データ | 確定後は変更しない。Resultへ値を引き渡す |
| 営業結果の一時保持・処理結果 | Result Application | 確定結果の受信・処理 |
| ハイスコア | Infrastructureの記録保持・永続化機能 | Resultの更新要求 |
| 設定値 | Infrastructureの設定保持機能 | Settingsの変更要求 |
| Scene遷移の状態 | シーン遷移機構・各機能のUseCase | 開始・終了・再プレイ等の要求 |
| 表示状態 | 各機能のPresentation | 公開情報・UI操作への反応 |
| インスタンスの寿命 | Composition Root | アプリケーション・SceneのLifecycle |

ここでいう正本は対象とする状態の範囲ごとに区別する。Coreはゲーム世界の正本であって、全アプリケーションの設定、物理入力、Scene、永続化データまでを管理するものではない。

## 14. Offline / Onlineへの拡張

### 14.1 Offline

```mermaid
flowchart LR
    P1["Player 1"] --> T1["Type I"]
    P2["Player 2"] --> T1
    T1 --> S["Offline Session"]
    S -->|InputFrame| T2["Type II"]
    T2 <-->|状態遷移・結果| C["Core"]
    T2 --> B["出力契約"]
    B --> T3["Type III"]
    B -->|確定結果| R["Result"]
```

Offlineでは単一の実行環境で2人分の入力を統合する。通常のInputFrameは原則として毎Tick取得できる。Pause・ResumeはType IIを介して確定し、Coreの状態へ反映する。

### 14.2 Online（決定的ロックステップを基本候補とする）

```mermaid
flowchart TD
    A["Client A: Type I"] --> SA["Online Session A"]
    B["Client B: Type I"] --> SB["Online Session B"]
    SA --> SV["Server: 入力・制御要求の確定"]
    SB --> SV
    SV -->|確定InputFrame・制御順序| SA
    SV -->|確定InputFrame・制御順序| SB
    SA --> TA["Type II A"]
    SB --> TB["Type II B"]
    TA <-->|更新| CA["Core A"]
    TB <-->|更新| CB["Core B"]
    TA --> OA["Type III / Result A"]
    TB --> OB["Type III / Result B"]
```

ServerがTick単位の唯一の確定済みInputFrameを生成し、各Clientは必要な入力を取得できた場合のみCoreを実行する。制御要求についてもServerが適用順序・境界を確定し、各Clientで同一の状態遷移を実行できるようにする。各Clientが独断でCoreをPause・Resumeしてはならない。

OnlineではSessionのローカルStateを直接Coreの入力にせず、Serverによって確定された入力を適用する。一時停止前後にバッファ済みの入力をどう処理するかもServerとClientの間で整合させる。通信障害による入力未到着・Sessionの中断と、CoreのPaused状態は区別する。

```mermaid
stateDiagram-v2
    [*] --> Connecting
    Connecting --> Running
    Running --> Suspended: 通信障害
    Suspended --> Running: 再接続・同期完了
    Suspended --> Terminated: 復旧不能
    Running --> Terminated: ゲーム終了
```

同一TickでのCore状態の一致を目指すが、各Clientが実時間上で同時に同じTickを実行する必要はない。通信障害時は確定入力がない状態で無制限に進行しないようにする。再接続には確定済み入力履歴、必要に応じてCheckpointを利用する。

決定性、許容遅延、バッファリング、再接続・制御要求の同期についてはOnline実装時に実証する。入力予測およびRollbackは必須要件とせず、採用時には追加設計審査を行う。

### 14.3 サーバー権威型への拡張候補

```mermaid
flowchart LR
    I["Client: Type I"] --> S["Server: Session"]
    S --> T["Server: Type II"]
    T <-->|状態遷移・結果| C["Server: Core"]
    T --> N["通信・出力契約"]
    N --> V["Client: Type III"]
    N -->|確定結果| R["Client: Result"]
```

Coreの決定性等の事情からロックステップが適さない場合、サーバー権威型への移行も候補とする。ローカルのハイスコア永続化をGameから分離しているため、Coreの実行位置変更による影響を抑えられる。ただし、通信、同期、配置、クライアント側の表示・入力制御の追加設計は必要となる。オンラインランキングはローカル保存と別要件として扱う。

## 15. 論理的なPackage構成

```text
Program/
├── CompositionRoot/
├── Start/
│   ├── Application/
│   └── Presentation/
├── Game/
│   ├── TypeI/
│   ├── TypeII/
│   ├── TypeIII/
│   ├── Session/
│   └── Core/
│       ├── Domain/
│       ├── World/
│       ├── State/
│       ├── Time/
│       └── Random/
├── Result/
│   ├── Application/
│   └── Presentation/
├── Settings/
│   ├── Application/
│   └── Presentation/
├── Contracts/
│   ├── Common/
│   └── Game/
└── Infrastructure/
    ├── Persistence/
    ├── Configuration/
    ├── SceneNavigation/
    ├── Audio/
    └── Content/
```

上図は責務の論理構成であり、全ディレクトリ・Assemblyをそのまま作成することを要求しない。特にApplicationとPresentationは責務の境界を表すものであり、具体的なクラス数やasmdef数は必要性に応じて決定する。

## 16. アーキテクチャの検証条件

### 16.1 Game・Core

この節と16.2節のうち、Core単独で検証する項目は[D11　Coreのテスト設計](design/D11_Coreのテスト設計.md)に対応付ける。入力の取得・消費と通常Tickの実行判断は、Session・Type I・Type II側で検証する。

- [ ] Unityを起動せずにCoreを単独で実行できる。
- [ ] Coreは通信、R3、VContainer、Unityおよび外部実時間に依存しない。
- [ ] 2人分の入力は不可分なInputFrameとして取得・消費される。
- [ ] 入力イベントの発火頻度・描画周期が通常Tickの更新回数を決定しない。
- [ ] InputFrameが取得できない場合はCoreが進行しない。取得失敗時は入力を消費せず、無操作の有効なInputFrameと区別する。
- [ ] Interactは消費までboolで保持され、同一Tickの複数押下は1回として扱われる。
- [ ] PowerTargetの0は最小火力、nullは指定なしとして区別する。指定中は差分を無視し、指定解除後にも古い差分が残らない。
- [ ] PowerDeltaはマウスの感度適用後に累積され、CoreがTick単位で加算・clampし、超過分を次Tickへ持ち越さない。
- [ ] つまみを固定していても氷による実効火力の低下が維持される。設定火力は変わらない。
- [ ] 同一の初期状態・Seed・入力列・制御要求列で同一の結果が得られる。
- [ ] Coreの状態をType II以外から直接変更できないようにする。
- [ ] 表示側のViewを破棄しても最新公開状態から再構築できる。
- [ ] InputSessionの実装を交換してもCoreを変更する必要がない。

### 16.2 営業制御

- [ ] Pause・Resumeと通常更新が同時に実行されない。
- [ ] Paused中にTickおよびゲーム内時間が進まない。
- [ ] Tick開始前の営業制御要求が通常更新より優先され、実行中のTickは中断されない。
- [ ] 切断時に古い移動Stateとつまみの指定が残らない。新しい入力がなければ設定火力を維持する。再接続後に有効な位置を得たら次の通常Tickでその値に同期する。
- [ ] Paused中も制御要求を処理できる。
- [ ] 停止中に変更された最新のStateが再開後のInputFrameに反映される。
- [ ] 停止前の未消費分および停止中のDelta・Edgeが再開時に適用されない。
- [ ] 停止時間分のTickが再開時にまとめて実行されない。
- [ ] ゲーム演出は停止するが、必要なUI・再開操作は動作する。

### 16.3 Scene・Result・Lifecycle

- [ ] StartからGame、GameからResult、ResultからStart・Gameに正常に遷移できる。
- [ ] 途中退出時にもGame Scopeが適切に破棄される。
- [ ] Game Scope破棄後も不変な営業結果をResultから参照できる。
- [ ] Resultの記録更新要求が表示処理の成功に依存しない。
- [ ] 永続化失敗時に確定結果を失わない。
- [ ] 同一結果の重複受信で不正な記録更新が起こらない。
- [ ] Root Scopeが重複生成されない。
- [ ] 旧Game Scopeの購読、Driver、非同期処理、View等が残存しない。
- [ ] 再プレイ時に古いCoreの世界状態が残らない。
- [ ] Scene退出時にtimeScale等の表示時間制御が適切に復元される。
- [ ] 設定および記録がSceneをまたいで適切に保持される。

静的解析、Coreの単体テスト、Unity標準のEditMode・PlayModeテストを組み合わせて検証する。Unityの実行時挙動を静的検査だけで完全に保証することは目的としない。

## 17. 設計審査結果と後続設計

| ID | 設計事項 | 状況 |
|---|---|---|
| A-01 | Game内部のType I・II・III | Approved |
| A-02 | Coreをゲーム世界・営業状態の正本とする | Approved |
| A-03 | Resultの独立 | Approved |
| A-04 | Resultによる永続化要求 | Approved |
| A-05 | Startの独立 | Approved |
| A-06 | Settingsの独立 | Approved（概形） |
| A-07 | Composition RootとInfrastructureの分離 | Approved |
| A-08 | Common ContractsとGame Contractsの分離 | Approved |
| A-09 | 営業制御経路の追加・Flowの独立Package化を行わない | 基本方針確立 |
| A-10 | Sessionの最新Stateを正本とした再開 | Approved（基本方針） |
| A-11 | Unity等の標準機能による演出停止 | Approved（基本方針） |
| A-12 | Start・Game・Resultの3シーン構成 | 採用案 |
| A-13 | Result Applicationのシーン非依存な実行・結果引継ぎ | A-12に伴う採用案 |
| D02-1 | 操作対象別InputFrame（FireInputにPowerTargetを追加） | 原案承認済み・D08改訂分はレビュー待ち |
| D02-2 | 絶対値優先・相対差分の累積・Tick単位clamp | 原案承認済み・D08改訂分はレビュー待ち |
| D02-3 | Session書込にSetPowerTargetを追加。取得・Suspend・Resumeは維持 | 原案承認済み・D08改訂分はレビュー待ち |
| D02-4 | 営業制御要求の優先 | Approved |
| D02-5 | Type Iで入力元を選択し、切断時に指定解除、再接続後の有効値で同期 | 原案承認済み・D08改訂分はレビュー待ち |
| D02-6 | InteractのboolによるEdge保持 | Approved |
| D10 | Core内部の機能分割・状態の寿命・更新権限・処理順 | レビュー待ち |

### 17.1 後続設計に残す事項

- D10の境界に沿った内部型・メソッド・バッファ再利用の実装、各Packageのasmdef配置と依存方向の検証。
- 通常Tick・制御要求・出力配信の直列化、購読開始・停止等の具体的なLifecycle。
- D08で改訂した入力契約の実装、機器の送信方法の確認、macOS・Windowsでの端点・切断再接続・停止再開の実機検証。
- 演出、音声、非同期処理等の具体的な停止対象と標準APIの利用方法。
- Scene間の営業結果伝達契約、結果一時保持の有効期限、重複処理、遷移・保存失敗時の扱い。
- Settingsの具体的な項目・UI・保存および反映タイミング。
- 途中退出等の記録対象とゲーム仕様。v1.0の対象外規定は仕様書15.1、v1.1の追加規定は15.2に従う。
- Onlineの通信方式・決定性・遅延・再接続・入力および制御の同期、必要に応じたサーバー構成。

本書の承認は基本構造と責務分担に対するものであり、個々の実装の正当性やOnlineの決定性・操作性、3シーン構成の実行時挙動を実証したことを意味しない。
