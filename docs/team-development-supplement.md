# チーム開発の決定事項と事前準備 補足

**v1.1 追補**　Start・Game・Resultの3シーン構成を維持する。練習対象外の記述はv1.0に適用する。v1.1で追加するTutorialの範囲は [仕様](design/tutorial/README.md) と [参照方向・登録方法](design/tutorial/contracts.md) に従う。現行版の凍結・承認条件は変えない。


[チーム開発の決定事項](<26冬ハッカソン07班 チーム開発の決定事項と事前準備.md>)を、実リポジトリ（traP-jp/h26w_07）の実際の構成に合わせて具体化したもの。節番号はチーム開発の決定事項に揃える。

- チーム開発の決定事項・[アーキテクチャ設計書 2.0](<26冬ハッカソン07班 アーキテクチャ設計書 2.0.md>)・[仕様書](<26冬ハッカソン07班 仕様書（要件定義）.md>)と食い違う場合はそちらが正。食い違いに気づいたら、独断で直さず統合担当に知らせる。
- 文中のファイル名は実リポジトリの `docs/` での名前（`team-development.md` はチーム開発の決定事項、`architecture.md` はアーキテクチャ設計書 2.0、`spec.md` は仕様書、`graphics-order.md` はグラフィック発注書）。

---

## 1〜3. リポジトリの事実

実装リポジトリの運用は開発規約 4.2 節に従う。リポジトリとバックアップ先は次のとおり。

| 項目 | 実際 |
|---|---|
| GitHub | `traP-jp/h26w_07`。**public** なので、秘密情報（トークン、個人の設定）をコミットしない |
| Gitea（バックアップ） | `https://git.trap.jp/h26w_07/h26w_07`。転送には Secrets の `GITEA_USERNAME` と `GITEA_TOKEN` を使う |
| マージ方法とブランチ | 通常の Merge Commit を使用する。後続 PR が参照中のブランチは残す。設定変更が必要な場合は管理権限のある担当者が行う |
| .NET SDK | 9 以上。テストのプロジェクトは net9.0 向けだが、.NET 10 の SDK・ランタイムでも実行できる |

## 4.2 PR の統合前に確認すること

- [main の保護ルール](https://github.com/traP-jp/h26w_07/rules/29408548) は main への PR、Approve 1人以上、変更時の古い承認の失効、10章の通常 CI 4 項目を要求し、強制 push と削除を禁止する。許可された方式が複数あっても標準は Merge Commit とする。
- 作業・統合用ブランチへの PR でも通常 CI を通す。正式な Approve が不要でも、担当範囲・個別承認・セルフレビュー・テスト・依存関係・統合制約の確認は省略しない。
- 先行 PR の統合後は、後続 PR の base と先端を取得し直す。依存関係は Issues の Dependencies で確認する。ブランチの祖先関係だけで Issue の完了や承認の有効性を判定しない。
- main に入れるときは、変更全体の独立レビューと、実装者以外の班員による最新の差分への有効な GitHub Approve を開発規約 4.2 節に従って確認する。GitHub のマージ可否表示だけでは判断しない。

### 親 PR の統合後に子 PR を main と比較する

最新の main と親・子の SHA を取得し、以下の順に照合する。過去の Squash Merge では、親の SHA が main の祖先になくても、同じ変更が既に main に入っている場合がある。

| 確認するもの | コマンド |
|---|---|
| 親の統合時の head が main の祖先か | `git merge-base --is-ancestor <親SHA> origin/main` |
| 元の親との差分と、main を base にした PR の表示差分 | `git diff <親SHA>...<子SHA>` と `git diff origin/main...<子SHA>` |
| main に入る変更（作業ツリーを変更しない） | `git merge-tree --write-tree origin/main <子SHA>` の成功時に限り、出力されたツリーと `git diff origin/main <ツリーSHA>` で照合する |

競合時は実装担当が既存の変更を保って解消し、影響範囲を再検証する。表示差分に既存の変更が含まれる場合は、実際に入る変更との違いとその根拠を PR に記載する。

---

## 5. Unity プロジェクト

### 5.2 フォルダ構成

team-development.md 5.2 に加えて、次がある。

```
Assets/
├── Resources/   DOTweenSettings.asset だけ（制作データは Content/Resources/）
├── Plugins/     Demigiant/DOTween/ は公式配布物を改変せずに置く（「5.3」）
└── firmware/    デバイス用（仮置き。つまみとの対応づけは D08 で決める）
```

- `Program/` の論理構成のうち、Result の Application と Presentation は asmdef を分けず、`Program/Result/` の中のフォルダで分ける。
- 制作データの JSON と画像は、Infrastructure の制作データ読込（`Infrastructure.Content`）が `Resources.Load` で読む。
- `Content/Schema/` は、制作データの構造（D05）が決まってから作る。

### 5.3 パッケージ

| 入れる | 入れ方 | 用途 |
|---|---|---|
| VContainer | `manifest.json` に git URL（タグ固定） | 依存性の注入、LifetimeScope |
| R3 | NuGetForUnity で R3 本体、R3.Unity は git URL | Handler から Presenter への伝達、出力の配信 |
| UniTask | `manifest.json` に git URL（タグ固定） | 非同期処理（シーン遷移、フェードなど） |
| DOTween 1.3.045（無料版） | 公式サイトの zip（https://dotween.demigiant.com/download.php）の中身を `Assets/Plugins/Demigiant/DOTween/` にコミット済み | 表示上のアニメーション |

- DOTween はリポジトリに含まれているので、各自の導入は不要です。
  - ライセンス（http://dotween.demigiant.com/license.php ）は、改変していない版を `readme.txt` と著作権表示をつけて再配布することを認めています。**DOTween のファイルは改変しません。**
  - Asset Store 版は利用規約で再配布が制限されるため、使いません。更新するときも公式サイトの zip を使います。
  - モジュールは配布物の既定（標準モジュールはすべて有効）のまま使います。`DOTween.Modules.asmdef` は DOTween の「Create ASMDEF」と同じ内容です。
  - Modules の拡張メソッド（UI・SpriteRenderer 等）を使う asmdef は、参照に `DOTween.Modules` を名前で追加します。DOTween 本体（`DOTween.dll`）は自動で参照されます。
  - `DOTweenUpgradeManager` は、初回起動時に DOTween 自身が削除します。削除した状態でコミットしています。
  - DOTween の設定は `Assets/Resources/DOTweenSettings.asset`（コミット済み）です。チームで共有する設定なので、Utility Panel で変えるときは統合担当に相談します。
    - `createASMDEF` は `1` のままにします。`0` にすると、DOTween が `DOTween.Modules.asmdef` を削除します。

### 5.7 asmdef

`Tools/check_asmdef.py` はこの表を検査する。表を変えるときは、スクリプトの表も同じ PR で変える。

- architecture.md 3.2・5.3 の静的依存を、asmdef の参照で強制します。パッケージ間の依存の向きと循環を、コンパイルの時点で検出するためです。
- Application と Presentation（architecture.md 15）は asmdef を分けず、フォルダで分けます。
- `Core` の asmdef は `noEngineReferences: true` にし、Unity に依存できないようにします。

| asmdef（フォルダ） | 参照してよい自作アセンブリ | 根拠 |
|---|---|---|
| `Game.Core`（`Program/Game/Core/`） | なし | architecture.md 3.2「Core は他の機能および Contracts に依存しない」 |
| `Contracts.Common`（`Program/Contracts/Common/`） | なし | 3.1「Common Contracts は Game Contracts および Core を参照しない」 |
| `Contracts.Game`（`Program/Contracts/Game/`） | `Game.Core`、`Contracts.Common` | 3.1・3.2。Common の参照は循環しない範囲で必要な場合のみ |
| `Game.TypeI` / `Game.TypeII` / `Game.TypeIII` | `Contracts.Game`、`Game.Core`、`Contracts.Common` | 5.3。Common は実際に必要なものに限定 |
| `Game.Session` | `Contracts.Game`、`Game.Core` | 5.3 |
| `Start` | `Contracts.Common` | 3.2・4 |
| `Settings` | `Contracts.Common` | 3.2・10 |
| `Result` | `Contracts.Common`、`Contracts.Game`、`Game.Core` | 3.2。Core は公開結果型の利用に限る |
| `Infrastructure`（Persistence、Configuration、SceneNavigation、Audio） | `Contracts.Common` | 3.2「共通サービスは Game に依存しない」 |
| `Infrastructure.Content`（制作データの読込） | `Contracts.Common`、`Contracts.Game`、`Game.Core` | 3.2「Game 固有の制作データ等を扱う実装だけは許可」 |
| `CompositionRoot` | すべて | 3.2。構築・接続のためだけに参照する |
| `EditorTools`（`Program/EditorTools/`） | すべて | Editor 専用（`includePlatforms: ["Editor"]`）。ビルドに入らず、実行時のアセンブリからは参照しないので、実行時の依存の向きは変わらない（content-editor.md 議題1） |

- アセンブリ名は `Hackathon26Win07.` + 上表の名前です（例: `Hackathon26Win07.Game.TypeII`）。
- Type I・II・III・Session は互いに参照しません。Start・Result・Settings も互いに参照しません。
- 外部のライブラリ（VContainer、R3、UniTask、DOTween）は、`Game.Core` 以外で必要に応じて参照します。
- 文字の表示に使う `Unity.TextMeshPro` は、画面を持つアセンブリ（`Game.TypeIII`・`Start`・`Settings`・`Result`）が参照してよい（W47 の共通フォント。v0.9 後の凍結の例外として 2026-12-19 に moppu599 が承認。#253・#299 など）。
- asmdef の参照だけでは、同一アセンブリ内の型やメソッドへのアクセスは制限できません。Core の状態変更権限は、C# のアクセス修飾子とインターフェースで制限します（architecture.md 3.2, 5.3）。

```mermaid
flowchart TD
    CR["CompositionRoot"]
    S["Start"]
    G["Game.TypeI / TypeII / TypeIII / Session"]
    R["Result"]
    ST["Settings"]
    I["Infrastructure"]
    IC["Infrastructure.Content"]
    CC["Contracts.Common"]
    GC["Contracts.Game"]
    C["Game.Core"]

    CR --> S & G & R & ST & I & IC
    S --> CC
    G --> CC
    R --> CC
    ST --> CC
    I --> CC
    IC --> CC
    G --> GC
    R --> GC
    IC --> GC
    GC --> C
    G --> C
    R -. 公開結果型のみ .-> C
    IC --> C
```

矢印は asmdef の参照です（矢印の元が先を参照する）。矢印でつながっていないパッケージのクラスは、コードに型名を書けません。

### 5.8 Action Map

> [D02 #9](https://github.com/traP-jp/h26w_07/issues/9) の入力契約を [D08 #15](https://github.com/traP-jp/h26w_07/issues/15) に合わせて改訂した。Type Iは有効なつまみ位置を優先し、位置を取得できないときだけホイールの差分を使う。実機の軸パスは [H01 #81](https://github.com/traP-jp/h26w_07/issues/81) で確認する。

Action Map の構成（architecture.md 6.1・6.2・7.2・8.2）

| Action Map | 中身 | 一時停止中 |
|---|---|---|
| `Pot`（鍋） | `Move` はWASDで移動、`Interact` は左Shiftで受け取り・納品 | 移動の最新値を保持し、押下は破棄する |
| `Fire`（火） | `Move` は方向キーで移動、`Knob` はつまみの絶対値（未割り当て）、`Wheel` はマウスホイールの差分 | 移動とつまみの最新値を保持し、ホイールの差分は破棄する |
| `Control` | `TogglePause` はEscで一時停止・再開。InputFrameには入れない | 再開要求を受け付ける |
| `UI` | Unity 標準の UI 操作（`InputSystemUIInputModule` が使う） | 有効。一時停止メニュー・設定画面を操作する |

- 一時停止のために Action Map を無効にしません（architecture.md 6.2「State の観測は停止させないことを原則とする」）。
- Input System の Update Mode は **Process Events In Dynamic Update** にします。Fixed Update にすると、`Time.timeScale = 0` の間は入力が処理されなくなるためです。
- [入力設定](https://github.com/traP-jp/h26w_07/blob/main/Assets/InputSystem_Actions.inputactions) は1台のキーボードを2人で共有します。

---

## 6. シーンとプレハブ

### 6.4 画面の比率と Canvas

- ウィンドウは起動時 1600×900、大きさは自由に変えられる（spec.md 2）。比率が 16:9 からずれたときは、Infrastructure の `Letterbox`（Root に登録）が各シーンの Main Camera の表示範囲を狭めて、上下か左右に黒帯を入れる。
- 各シーンのカメラには `MainCamera` タグを付ける。`Letterbox` は `Camera.main` だけを調整する。
- **UI の Canvas は Screen Space - Camera にし、Render Camera にシーンの Main Camera を指定する。** Screen Space - Overlay は黒帯を無視して画面全体に描かれる。
- Canvas Scaler は Scale With Screen Size、Reference Resolution 3840×2160（graphics-order.md 1.1 のキャンバス）、Match 0.5 にする。
- 一度起動したことのある PC では、前回のウィンドウの大きさを Unity が PlayerPrefs に覚えている。初期の大きさを確かめるときは、起動引数 `-screen-width 1600 -screen-height 900` を付けるか、PlayerPrefs を消す。

---

## 8. コードの分担と継ぎ目の設計

### 8.3 Scope の構成の具体形

team-development.md 8.3 を、登録メソッドの名前と契約の置き場所まで具体化したもの。

- `RootLifetimeScope` は VContainer の Project Root に指定し、起動時に1回だけ作ります。
- LifetimeScope のクラスは `CompositionRoot` に置きます。LifetimeScope は各パッケージの登録メソッドを呼ぶだけにし、ゲームルール・画面ロジック・永続化処理を書きません（architecture.md 11）。
- 各パッケージは、自分の登録メソッド（`IContainerBuilder` の拡張メソッド `Register〜()`）を自分のパッケージに持ちます。

| LifetimeScope | 残る期間 | 呼ぶ登録メソッド（例） |
|---|---|---|
| `RootLifetimeScope` | 起動中ずっと | `RegisterInfrastructure()`、`RegisterContent()`、`RegisterResultApplication()` |
| `StartLifetimeScope` | Start Scene にいる間 | `RegisterStart()`、`RegisterSettingsUI()` |
| `GameLifetimeScope` | 1回の営業の間 | `RegisterSession()`、`RegisterTypeI()`〜`RegisterTypeIII()`、`RegisterSettingsUI()` |
| `ResultLifetimeScope` | Result Scene にいる間 | `RegisterResultPresentation()` |

#### ルール

- シーンをまたいで残したいものは Root に置き、それ以外は各シーンに置きます。
- 子のシーンは Root の部品を、Contracts のインターフェースとして Inject で受け取ります。Root の部品の実装クラスは直接参照しません。
- Root は Scene Scope 固有のインスタンスに依存しません（architecture.md 12.2）。Game Scope から Root への結果の引継ぎは値で行い、Core・View・購読への参照を Root に残しません（architecture.md 12.3）。
- Result の Application 側（結果処理・記録更新要求・一時保持）は Root に、Presentation 側（結果画面）は Result Scope に置きます。記録更新を表示処理の成功に依存させません（architecture.md 9.2）。

Root の部品と、主に Inject される側

| Root の部品 | 契約の場所 | 主に Inject される側 |
|---|---|---|
| シーン遷移 | Contracts.Common | Start、Game（途中退出）、Result |
| ハイスコアの参照・更新 | Contracts.Common | Start（参照）、Result（更新要求） |
| 設定の取得・変更・通知 | Contracts.Common | Type I（ホイール感度）、音、Settings |
| 音 | Contracts.Common | Type III（効果音）、Start |
| 画像・UI文言 | Contracts.Common | Start・Type III（画像と文言）、Settings・Result（文言）。Infrastructure.Contentが実装しRootで共有 |
| 制作データ | Contracts.Game | Type II（ゲームルール）、Type III（表示用データ） |
| 結果の受け渡し・取得 | Contracts.Game | Type II（受け渡し）、Result Presentation（取得） |

### 8.4 Game Scene の中の構成の具体形

Type I〜III と Session は、1つの LifetimeScope（`GameLifetimeScope`）を共有します。ただし asmdef で互いを参照できないので（「5.7」）、ほかのパッケージのクラスはコードに型名を書けません。パッケージの間の受け渡しは、Contracts のインターフェースだけで行います。

```csharp
public class GameLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        builder.RegisterSession();
        builder.RegisterTypeI();
        // 営業 ID（sessionId）と乱数の種（seed）は GameLifetimeScope が渡す。ここでは両者の準備を省略する。
        // 営業 ID の発行と Root への登録は W33（#73）
        builder.RegisterTypeII(sessionId, seed);
        builder.RegisterTypeIII(seed);   // 客の並びも同じ営業の Seed で決める（仕様書 12.1、W98）
        builder.RegisterSettingsUI();
    }
}
```

| メソッド | 編集する人 | 登録するもの | 役割 |
|---|---|---|---|
| `RegisterSession()` | 統合担当 | OfflineInputSession（入力の書込契約と取得契約の両方として） | 2人分の入力を保持し、Type II に1 Tick 分ずつ取り出させる |
| `RegisterTypeI()` | 該当する実装タスクの作業者 | View、Presenter、Handler、UseCase | キーボードとつまみの入力、一時停止・再開の操作を受け付ける |
| `RegisterTypeII(sessionId, seed)` | 該当する実装タスクの作業者 | FixedTickDriver、UseCase、Core | 一定の周期で入力を取り出して Core を進め、制御要求を直列化し、結果を出力契約に渡す |
| `RegisterTypeIII(seed)` | 該当する実装タスクの作業者・View の担当 | UseCase、Handler、Presenter、View | 公開状態を受け取り、表示・演出・一時停止画面を扱う。営業の Seed で客の並びを決める |
| `RegisterSettingsUI()` | Settings の View の担当（決まるまでは統合担当が調整） | 設定画面のプレハブ | Start Scene と共通 |

#### ルール

- 自分のパッケージのクラスは、自分のパッケージの `Register〜()` で登録します。Core は Type II の一部として `RegisterTypeII(sessionId, seed)` で登録します。
- 同じパッケージの中のクラスは、具象型のまま Inject してかまいません。
- パッケージをまたぐときは、契約のインターフェースをコンストラクタで Inject して受け取ります。実装クラスを `new`、static、`Find` で取りに行きません。Root の部品も同じです。
- 契約の実装クラスは、`.As<I〜>()` でインターフェースとして登録します。
- `InputFrame` と公開状態は、引数と戻り値（または配信）で受け渡すデータの型です。Inject はしません。
- Core の状態を変更するのは Type II だけです（architecture.md 5.2, 13）。
- `GameLifetimeScope` のコードを編集するのは統合担当だけです。シーンに置いた `GameLifetimeScope` の部品は Game のシーン所有者のものですが、`[SerializeField]` を持たせないので、シーン側で設定する値はありません。
- シーンに置いた View は、1つのシーンに1つしか置かない型に限り、`builder.RegisterComponentInHierarchy<T>()` で登録します。LifetimeScope の `[SerializeField]` で受け渡さないので、View を増やすたびにシーンを編集せずに済みます。
  - 探すのは、LifetimeScope と同じシーンの中だけです。Root や別のシーンにあるものは見つかりません。
  - 同じ型が複数あると、最初に見つかった1つが警告なしに使われます。そのため、同じ型を複数置く View には使いません。
  - 見つからないときは、Play を押してコンテナを組み立てた時点でエラーになります。
  - 非表示の GameObject も見つかります。
  - ゲーム中に生成・破棄する View は、Play を押した時点でシーンに無いので見つかりません。これらは Type III がプレハブから生成します（architecture.md 8.1）。

## 10. CI

[通常のCI](https://github.com/traP-jp/h26w_07/actions/workflows/ci.yml) はすべてのPRとmainへのpushで、Coreのテスト、静的検査、制作データの検証、独自Analyzerのテストを実行します。

- 制作データは `dotnet test Tests/Content.Tests` と `dotnet run --project Tools/ContentTool -- validate` で確認します。現在はUTF-8とJSON構文を検査し、未配置のファイルは警告にします（[B06 #23](https://github.com/traP-jp/h26w_07/issues/23)）。
- UnityでR3の購読を捨てると `H26W001` でコンパイルが止まります。購読を `AddTo` などで所有者の寿命に合わせて破棄します。意図して捨てる場合だけ `_ =` で明示し、レビューで理由を確認します。
- 独自Analyzerのソースを変更したら `dotnet build Tools/Analyzers -c Release` でDLLを更新し、`dotnet test Tests/Analyzers.Tests` で確認します。`Assets/Analyzers/` のDLLも同じPRに含めます（[B07 #29](https://github.com/traP-jp/h26w_07/issues/29)）。

[Unity CI](https://github.com/traP-jp/h26w_07/actions/workflows/unity-ci.yml) は次の場合にUnityでコンパイルし、EditModeとPlayModeのテストを実行します。

- mainにpushしたとき（PRのマージを含む）
- PRに `unity-ci` ラベルを付けたとき、またはそのラベルのあるPRを作成・再開・更新したとき
- GitHubの「Actions → Unity CI → Run workflow」から手動実行したとき

### テストの場所

- `Assets/Tests/EditMode/` ではRootとStart・Game・Resultの各LifetimeScopeを組み立てます。
- `Assets/Tests/PlayMode/` ではStart → Game → Result → Start → Gameを往復します。[B10](https://github.com/traP-jp/h26w_07/issues/82) で配線が整ったら、[B09](https://github.com/traP-jp/h26w_07/issues/31) で `SceneManager` の直接呼び出しを本番の遷移処理に置き換えます。

失敗したら実行ページの概要と注釈を確認します。テスト結果のXMLとログは、実行ページの「Artifacts」にある `unity-test-results` から取得できます。

### Windows版の起動確認

手動実行で対象ブランチを選び、「Windows 版もビルドする」にチェックを入れます。テスト成功後に生成される `windows-build-<コミットSHA>` をWindowsで展開し、同梱ファイルを移動せずに実行ファイルを起動します。成果物の保存期間はテスト結果・Windows版ともに7日間です。

### ライセンスとSecrets

CI用Unityアカウントの管理者がUnity HubでPersonalライセンスを有効にし、開発リポジトリの「Settings → Secrets and variables → Actions」に `UNITY_LICENSE`、`UNITY_EMAIL`、`UNITY_PASSWORD` を登録します。値は管理者だけが扱い、ログ・Issue・チャットに貼り付けません。ハッカソン終了後に管理者がパスワードを変更し、3つのSecretsを削除します。
