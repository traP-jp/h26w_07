# 26冬ハッカソン07班 チーム開発の決定事項と事前準備

開発期間を円滑に進めるために、開発が始まる前に決めたこと・準備しておくことを共有する。

> **重要**: アーキテクチャ（機能分割、Package の責務と依存、状態の正本、Scene・Scope 構成、Lifecycle）は [architecture.md](architecture.md)（アーキテクチャ設計書 2.0）を正とする。本書と食い違う場合は architecture.md に従い、本書を直す。本書が扱うのは、開発の進め方・環境・規約である。

---

## 0. 議題（未決）

開発前、または該当する機能に着手する前に決める。

### 0.1 決定済み（architecture.md へ移動）

以前ここで議論していた次の項目は、architecture.md で決定した。

| 旧議題 | 決定 | 参照 |
|---|---|---|
| 一時停止・営業終了・結果の担当 | Flow は作らない。受付は Type I、実行は Type II、営業状態と営業終了の判定は Core、一時停止画面と演出停止は Type III、結果処理・記録更新要求・結果画面は Result | architecture.md 2.1, 7.2, 9, 17 (A-09) |
| 一時停止中の演出停止 | Unity・DOTween 等の標準機能（Time.timeScale 等）を使う。timeScale は Core の営業状態の正本にしない | architecture.md 8.2 (A-11) |
| 一時停止中の入力 | Session が State の最新値を保持し、Delta・Edge は破棄する。再開時は Session の最新 State を最初の InputFrame に反映する | architecture.md 6.2 (A-10) |
| 結果画面の構成 | Start・Game・Result の3シーン構成。Result の Application 側を Root Scope に置き、結果を値で引き継ぐ | architecture.md 12 (A-12, A-13) |

### 0.2 未決

- **設定の変更を各機能に届ける形**: 一時停止中に変えた火力の入力方式・ホイール感度・音量を、Type I と音にすぐ反映する。設定は Common Contracts の契約として受け取る（architecture.md 10）。変更通知の具体的な方法は未定。

:::spoiler 案

----

#### 案：設定を、読み取り用と書き込み用の2つの契約に分ける。
入力の書込契約と取得契約を分けたのと同じ考え方（architecture.md 6.1）。

- 読み取り用：値ごとに R3 の `ReadOnlyReactiveProperty` で公開する。Type I（入力方式、感度）と音（音量）が購読するので、変更がすぐ反映される。
- 書き込み用：Settings の UseCase だけが受け取る。
- PlayerPrefs への保存：設定画面を閉じたときにまとめて行う。スライダーを動かすたびには書き込まない。

草案は [contracts.md](contracts.md) を参照。

----

:::

- **チュートリアルの詳細**: Start から Game Scene へ「チュートリアル」のモードを渡して開始する（architecture.md 12.1 の遷移図）。モードは Common Contracts の開始条件として渡し、Core のルール（制限時間・失敗・妨害）の切り替えに変換する。課題の達成判定と説明文の表示をどこに置くか、チュートリアルの結果を記録対象とするかは未定（architecture.md 17.1）。本編のループが動いてから作る。

- **複数人で触るプレハブの扱い**: 設定画面など、複数人が編集するプレハブの担当とロックのしかた。

:::spoiler 案

----

#### 案：プレハブごとに担当を決める。担当はパッケージの担当と同じにする。担当以外が触るときは、シーンと同じく traQ でロックを取る。

- Type III の View のプレハブは Type III 担当。設定画面は Settings 担当、結果画面は Result 担当。
- 大きなプレハブは入れ子のプレハブに分け、部分ごとに担当を分けると衝突しにくい。

----

:::

---

## 1. 全員が開発前にやること

- GitHub の `traP-jp/h26w_07` にアクセスできることを確認する
- Unity Hub から **6000.3.18f1** を入れる
- **.NET 9 以上の SDK** を入れる（`dotnet test` に使う。テストのプロジェクトは net9.0 向けだが、.NET 10 の SDK・ランタイムでも実行できる）
- UnityYAMLMerge を git に登録する（「6.3 UnityYAMLMerge の設定」）

## 2. 統合担当が開発前にやること

- [x] GitHub にリポジトリ `traP-jp/h26w_07` を作り、メンバーを招待する
- [x] Gitea にリポジトリ `h26w_07/h26w_07` を作る
- [ ] GitHub の設定で、マージ後のブランチを自動で削除する（Automatically delete head branches）
- [ ] GitHub Actions を用意する（「10.7 CI の構成」）
  - Gitea への転送（「3.1」）。Secrets に `GITEA_USERNAME` と `GITEA_TOKEN` を登録する
  - `dotnet test`。`paths` で絞らず、すべての PR で実行する。`setup-dotnet` で .NET 9 SDK を入れる
  - Unity を必要としない P0 の検査（「10.9」）
- [ ] パッケージ・フォルダ・asmdef・シーン・LifetimeScope・設定を入れて push する（「5. Unity プロジェクト」）
- [ ] ProjectSettings と `InputSystem_Actions.inputactions` を設定する（「5.8」）
- [ ] `.gitignore` `.gitattributes` `.editorconfig` を置く（「5.5」「5.6」）
- [ ] `AGENTS.md` と `CLAUDE.md` を置く（「9. AI の使い方」）
- [x] 設計書等を `docs/` に置く
- [ ] 継ぎ目の設計を文章で書く（「8. 継ぎ目の設計」、[contracts.md](contracts.md)）
- [ ] ビルド担当を決める（「5.9 ビルド」）

---

## 3. リポジトリ

### 3.1 GitHub を主、Gitea をバックアップにする

- 普段は **GitHub（`traP-jp/h26w_07`）だけ** を使います。PR と Issue も GitHub に一本化します。
- リポジトリは public です。秘密情報（トークン、個人の設定）をコミットしないでください。
- 人も Claude Code も Codex も GitHub にだけ push します。
- GitHub に push が入るたびに、GitHub Actions が traP の Gitea（`https://git.trap.jp/h26w_07/h26w_07`）へ同じ内容を転送します。Gitea には普段は直接 push しません。
- 転送のしかた
  - main: 強制上書きしない。食い違いがあれば転送がエラーで止まるだけで、変更は消えません。
  - 作業ブランチ: 強制上書きで追従させる。rebase や force push のたびに転送が失敗してエラーメールが届くのを防ぐためです。
  - `actions/checkout` は `fetch-depth: 0` で全履歴を取得します。浅い clone のままでは push に失敗することがあるためです。
  - `concurrency` を設定し、転送を1本ずつ実行します。続けて push したときに転送どうしが競合しないようにするためです。
  - ブランチの削除は転送しません。GitHub で消したブランチは Gitea に残ります。

### 3.2 GitHub が落ちたとき

1. traQ で「Gitea に切り替え」と宣言する。
2. 全員 Gitea に push して作業を続ける。必要なら Gitea で一時的に PR を作る。
3. 復旧したら、1人が Gitea の main を作業ブランチとして GitHub に push し、PR で main にマージする。Gitea にしかない作業ブランチも GitHub に push する。
4. 統合担当が Gitea の main を GitHub の main で強制上書きする。手順3の squash merge で GitHub の main に新しいコミットができ、Gitea の main と食い違うためです。この上書きは Actions の転送では行わず、このときだけ統合担当が手で1回行います。
5. traQ で「GitHub に戻した」と宣言する。

Gitea が落ちたときは、そのまま GitHub で作業を続けます。復旧後に、失敗した Actions を再実行すれば追いつきます。

切り替えは必ず全員に宣言してください。一部の人だけが GitHub に push し続けると、両側に別々の変更ができて、手で統合することになります。

---

## 4. 開発の流れ

### 4.1 タスク管理と連絡

| 何を | どこで |
|---|---|
| やること（タスク） | GitHub Issues と Projects のボード |
| コードの変更 | GitHub の PR（説明に `Closes #番号` を書いて Issue と紐づける） |
| シーンのロック、障害時の切り替え、素材の追加連絡、相談 | traQ の班チャンネル |

### 4.2 ブランチと PR

- GitHub Flow で進めます。main から作業ブランチを切り、PR で main に戻します。
- ブランチ名は `traQID/内容` とします。
- ブランチは **1日以内** に main へマージします。長く持つほど衝突しやすくなります。
- マージは squash merge にします。
- マージしたブランチは自動で削除されます。続きの作業は main から新しいブランチを切って行います。
- **PR は、人間または AI によるコードレビューを必須とします。** 他のプログラマー1人の承認を推奨します。素材だけの PR も同じ扱いです。
- `dotnet test`（Core のテスト）と P0 の検査（「10.9」）が通らない PR はマージしません。
- PR はその日のうちに見たい。人に回す前に AI レビューを通し、指摘を直しておきます。

### 4.3 コミットメッセージと PR

- 日本語で書きます。
- コミットメッセージは「1行目に要約（50字程度）、空行、本文」の形を推奨します。
- squash merge では PR のタイトルが main のコミットメッセージの1行目になります。PR のタイトルも要約（50字程度）にします。

---

## 5. Unity プロジェクト

### 5.1 バージョン

- **6000.3.18f1** で固定し、期間中はパッチ版も上げません。
- C# は **LangVersion 9.0** に揃えます（Unity 6000.3 と同じ）。`dotnet test` などの csproj も 9.0 にします。
  - `readonly record struct` などの C# 10 以降の書き方は使えません。
  - `record` や `init` を使うときは、`System.Runtime.CompilerServices.IsExternalInit` の定義が要ります。

### 5.2 フォルダ構成

```
h26w_07/
├── docs/            設計書・規約（architecture.md が正）
├── AGENTS.md        AI 向けのチーム共通規約（正）
├── CLAUDE.md        AGENTS.md を参照するだけ。他の AI サービスでも同様とする
├── Tests/           dotnet test 用のプロジェクト（Core のテスト）
├── Tools/           検査スクリプト（「10」）
└── Assets/
    ├── Program/     コード。architecture.md 15 の構成（「5.7」）
    ├── Content/
    │   └── Resources/   balance.json / visuals.json / text.json、art/（画像）
    ├── Audio/       音
    ├── Prefabs/
    ├── Scenes/      Start / Game / Result
    ├── Resources/   DOTweenSettings.asset だけ（制作データは Content/Resources/）
    ├── Plugins/     DOTween など外部のもの（Demigiant/DOTween/ は公式配布物を改変せずに置く）
    ├── firmware/    デバイス用（仮置き。デバイスと対応づけるときに決める）
    └── _Sandbox/    各自の試し置き場（git に入れない）
```

- 設計書を `Assets/` の中に置くと、Unity が `.meta` を作ってしまうので、リポジトリ直下の `docs/` に置きます。
- 制作データの JSON と画像は `Assets/Content/Resources/` に置き、Infrastructure の制作データ読込（`Infrastructure.Content`）が `Resources.Load` で読みます。
- 名前空間は `Hackathon26Win07` から始め、アセンブリ名と一致させます（例: `Hackathon26Win07.Game.Core`）。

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

### 5.4 タグ・レイヤー・Sorting Layer

- 当たり判定は Core（純粋な C#）が持つので、Unity のタグと物理レイヤーは追加しません。
- 描画の前後関係のために、Sorting Layer だけ `Field / Entity / Effect / UI` を事前に定義します。

### 5.5 改行コードと文字コード

Mac と Windows が混在するため、改行コードの違いだけでファイル全体が差分にならないようにします。

- `.gitattributes`: `* text=auto eol=lf`。画像・音声は binary 扱い。
- `.editorconfig`: `charset = utf-8`、`end_of_line = lf`。

### 5.6 .gitignore

Unity 用の標準の `.gitignore` をもとに、次を変えます。

- `*.csproj` `*.sln` `*.slnx` は、リポジトリ直下だけを無視します（`/*.csproj` のように書く）。`Tests/` と `Tools/` の csproj は無視しません。CI の `dotnet test` が使うためです。
- `bin/` と `obj/` を無視します。
- `Assets/_Sandbox/` と `Assets/_Sandbox.meta` の両方を無視します。`.meta` だけがコミットされると、ほかの人の環境で Unity がそれを消し、毎回削除の差分が出るためです。
- `CLAUDE.local.md` を無視します。

### 5.7 asmdef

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

- アセンブリ名は `Hackathon26Win07.` + 上表の名前です（例: `Hackathon26Win07.Game.TypeII`）。
- Type I・II・III・Session は互いに参照しません。Start・Result・Settings も互いに参照しません。
- 外部のライブラリ（VContainer、R3、UniTask、DOTween）は、`Game.Core` 以外で必要に応じて参照します。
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

### 5.8 ProjectSettings と入力の設定

- ProjectSettings と `InputSystem_Actions.inputactions` は、統合担当が開発前に設定します。
- 以降は無断で変更しません。変更が必要なときは、traQ で統合担当に相談してから行います。

Action Map の構成（architecture.md 6.1・6.2・7.2・8.2）

| Action Map | 中身 | 一時停止中 |
|---|---|---|
| `Player1` / `Player2` | 移動（State）、火力のつまみ（State）、ホイール（Delta）、受け取り・納品（Edge） | 有効のまま。State は Session が最新値を保持し、Delta・Edge は Session が破棄する |
| `Control` | Pause / Resume（Esc）。InputFrame には入れない | 有効。一時停止中も再開要求を受け付ける |
| `UI` | Unity 標準の UI 操作（`InputSystemUIInputModule` が使う） | 有効。一時停止メニュー・設定画面を操作する |

- 一時停止のために Action Map を無効にしません（architecture.md 6.2「State の観測は停止させないことを原則とする」）。
- Input System の Update Mode は **Process Events In Dynamic Update** にします。Fixed Update にすると、`Time.timeScale = 0` の間は入力が処理されなくなるためです。
- キーボードの割り当ては仮です。つまみのデバイスとの対応づけは、デバイスが決まってから行います（`Assets/firmware/`）。

### 5.9 ビルド

- ビルド担当が Mac と Windows の両方のビルドを作ります。ビルド担当は Mac を使う人から決めます。
- ビルド担当は **Windows Build Support (Mono)** と **Mac Build Support (Mono)** のモジュールを入れます。
- Mac 版は Mac でビルドします。Windows でビルドすると、実行権限の付与などの追加作業が要るためです。

---

## 6. シーンとプレハブ

### 6.1 基本の考え方

- シーンは **Start・Game・Result の3つ** です（architecture.md 12.1）。一時停止メニューと設定画面は、シーンに重ねて表示するプレハブにします。設定画面は独立したシーンにしません。
- 本物のシーンに置くのは、起動に必要なもの（LifetimeScope など）とプレハブのインスタンスだけにします。**作業の中身はプレハブ側で行います。**
- 本物のシーンを編集するのは、プレハブを置く・外す・参照をつなぐときだけです。traQ でそのシーンを編集する旨を宣言してから行います。

### 6.2 試し置き場（`Assets/_Sandbox/traQID/`）

- 各自ここで、本物のシーンを複製したり、プレハブを作ったり、画像などをいれたりして自由に試してかまいません。
- 試してうまくいったものは **プレハブに保存** します。統合するのはプレハブだけです。
- Sandbox の中のものを、コミットするアセットから参照してはいけません。ほかの人の環境では Missing になります。
- このフォルダは gitignore で除外するので、コミットされません（「5.6」）。

### 6.3 UnityYAMLMerge の設定（プログラマー）

Unity に同梱されている、シーン・プレハブ専用のマージツールです。オブジェクト単位で比べるので、別の人が別のオブジェクトを触った変更なら自動で統合できることが多くなります。各自の `~/.gitconfig` に次を追加してください。

```ini
[merge]
    tool = unityyamlmerge
[mergetool "unityyamlmerge"]
    trustExitCode = false
    cmd = '<UnityYAMLMerge のパス>' merge -p "$BASE" "$REMOTE" "$LOCAL" "$MERGED"
```

| OS | パス |
|---|---|
| Mac | `/Applications/Unity/Hub/Editor/6000.3.18f1/Unity.app/Contents/Helpers/UnityYAMLMerge` |
| Windows | `C:/Program Files/Unity/Hub/Editor/6000.3.18f1/Editor/Data/Tools/UnityYAMLMerge.exe` |

Windows でも、パスの区切りは `/` で書きます。`.gitconfig` では `\` がエスケープ文字として扱われ、設定が読めなくなるためです。

衝突したら `git mergetool` で起動します。

---

## 7. 素材（画像・音）の受け渡し

イラスト担当とサウンド担当は git を使いません。共有 Drive に置き、プログラマーがリポジトリに取り込みます。

### 7.1 Drive への置き方

- フォルダは `art/カテゴリ/` と `audio/カテゴリ/` に分けます。
- Drive に置くのは書き出し済みのファイルだけにします。PSD や Aseprite などの元データは別のフォルダに置きます。

### 7.2 形式

| 種類 | 形式 | 理由 |
|---|---|---|
| 画像 | PNG または JPG | |
| 効果音 | WAV または MP3 | |
| BGM | WAV | MP3 は形式の仕様上、先頭と末尾に無音が入り、ループさせると継ぎ目で途切れるため |

- BGM の差し替えはなるべく確定版だけにしてください。WAV は1分で約10MBあり、差し替えるたびに履歴に残ります。
- Git LFS は使いません。

### 7.3 取り込みの流れ

1. イラスト・サウンド担当: Drive に置いたら、traQ で「〇〇を追加・差し替えた」と知らせる。
2. プログラマーの誰か: 取り込み用の Issue を立てる。
3. Issue を拾った人: 取り込んで PR を出す。

取り込み担当は固定しません。

---

## 8. コードの分担と継ぎ目の設計

### 8.1 継ぎ目を先に決める

Package 間の受け渡し（継ぎ目）を最初に決めておけば、各担当はほかの担当の進み具合を待たずに作業できます。

- 開発前（文章で）: Contracts の項目名と意味を [contracts.md](contracts.md) に書きます（草案）。
- 開発初日の朝: 統合担当がこれをコードにし、何もしない仮の実装（スタブ）も一緒に用意します。たとえば、固定の入力を返す入力取得契約の実装や、ログを出すだけの出力の受信側です。
- 初日のうち: 中身はダミーのまま、Start → Game → Result → Start の遷移と、起動から描画まで一通りつなげます。

#### 型を置く場所

- `InputFrame`、公開状態、営業結果などの Core が受け取る・返す不変なデータ型は Core に置きます（architecture.md 3.1「Game Contracts は Core が公開する不変なデータ型を参照してよい」）。
- アプリケーションレベルの開始条件（モード等）は、Core の型に依存しない形で Contracts.Common に置きます（architecture.md 3.1）。
- Contracts には契約（インターフェースと、それに必要な受け渡し用の型）を置きます。Core は Contracts を参照しません。

### 8.2 継ぎ目を変えるときのルール

- 項目の追加: 自由です。各自の PR で足してかまいません。
- 名前の変更・削除・意味の変更: 統合担当と、影響を受ける担当の承認が必要です。PR のタイトルに【契約変更】と付け、traQ でも知らせます。
- 公開状態の型は「足すだけ」を原則にします。使わなくなった項目は週の最後にまとめて消します。

### 8.3 Scope の構成（architecture.md 12.2）

VContainer の LifetimeScope を、起動中ずっと残る Root（親）と、シーンごとの子に分けます。

```mermaid
flowchart TD
    subgraph ROOT["Root Scope：起動中ずっと残る"]
        RLS["RootLifetimeScope"]
        I["Infrastructure：設定・記録・音声・制作データ・遷移"]
        RA["Result：Application 側の結果処理・一時保持"]
    end
    subgraph SS["Start Scope：Start Scene の寿命"]
        S["Start"]
        SU["Settings UI"]
    end
    subgraph GS["Game Scope：1回の営業の寿命"]
        G["Type I・Session・Type II・Core・Type III"]
        GU["Settings UI・一時停止 UI"]
    end
    subgraph RS["Result Scope：Result Scene の寿命"]
        RP["Result：Presentation・画面操作受付"]
    end
    ROOT --> SS
    ROOT --> GS
    ROOT --> RS
```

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
| 設定の取得・変更・通知 | Contracts.Common | Type I（火力の入力方式、ホイール感度）、音、Settings |
| 音 | Contracts.Common | Type III（効果音）、Start |
| 制作データ | Contracts.Game | Type II（ゲームルール）、Type III（表示用データ） |
| 結果の受け渡し・取得 | Contracts.Game | Type II（受け渡し）、Result Presentation（取得） |

### 8.4 Game Scene の中の構成

Type I〜III と Session は、1つの LifetimeScope（`GameLifetimeScope`）を共有します。ただし asmdef で互いを参照できないので（「5.7」）、ほかのパッケージのクラスはコードに型名を書けません。パッケージの間の受け渡しは、Contracts のインターフェースだけで行います。

```csharp
public class GameLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        builder.RegisterSession();
        builder.RegisterTypeI();
        builder.RegisterTypeII();
        builder.RegisterTypeIII();
        builder.RegisterSettingsUI();
    }
}
```

| メソッド | 編集する人 | 登録するもの | 役割 |
|---|---|---|---|
| `RegisterSession()` | 統合担当 | OfflineInputSession（入力の書込契約と取得契約の両方として） | 2人分の入力を保持し、Type II に1 Tick 分ずつ取り出させる |
| `RegisterTypeI()` | Type I 担当 | View、Presenter、Handler、UseCase | キーボードとつまみの入力、一時停止・再開の操作を受け付ける |
| `RegisterTypeII()` | Type II 担当 | FixedTickDriver、UseCase、Core | 一定の周期で入力を取り出して Core を進め、制御要求を直列化し、結果を出力契約に渡す |
| `RegisterTypeIII()` | Type III 担当 | UseCase、Handler、Presenter、View | 公開状態を受け取り、表示・演出・一時停止画面を扱う |
| `RegisterSettingsUI()` | Settings 担当 | 設定画面のプレハブ | Start Scene と共通 |

#### ルール

- 自分のパッケージのクラスは、自分のパッケージの `Register〜()` で登録します。Core は Type II の一部として `RegisterTypeII()` で登録します。
- 同じパッケージの中のクラスは、具象型のまま Inject してかまいません。
- パッケージをまたぐときは、契約のインターフェースをコンストラクタで Inject して受け取ります。実装クラスを `new`、static、`Find` で取りに行きません。Root の部品も同じです。
- 契約の実装クラスは、`.As<I〜>()` でインターフェースとして登録します。
- `InputFrame` と公開状態は、引数と戻り値（または配信）で受け渡すデータの型です。Inject はしません。
- Core の状態を変更するのは Type II だけです（architecture.md 5.2, 13）。
- `GameLifetimeScope` を編集するのは統合担当だけです。
- シーンに置いた View は、1つのシーンに1つしか置かない型に限り、`builder.RegisterComponentInHierarchy<T>()` で登録します。LifetimeScope の `[SerializeField]` で受け渡さないので、View を増やすたびにシーンを編集せずに済みます。
  - 探すのは、LifetimeScope と同じシーンの中だけです。Root や別のシーンにあるものは見つかりません。
  - 同じ型が複数あると、最初に見つかった1つが警告なしに使われます。そのため、同じ型を複数置く View には使いません。
  - 見つからないときは、Play を押してコンテナを組み立てた時点でエラーになります。
  - 非表示の GameObject も見つかります。
  - ゲーム中に生成・破棄する View は、Play を押した時点でシーンに無いので見つかりません。これらは Type III がプレハブから生成します（architecture.md 8.1）。

---

## 9. AI（Claude Code / Codex）の使い方

- チーム共通の規約（アーキテクチャ、命名、git のルール）は **`AGENTS.md` を正** とします。Codex は `AGENTS.md` を読みます。
- `CLAUDE.md` には `AGENTS.md` を参照する指示だけを書きます。
- 口調などの個人的な設定は各自の `CLAUDE.local.md` に書きます。このファイルは gitignore します。
- AI に main への直接 push とマージはさせません。
- 設計書と食い違う指示があった場合は、設計書（`docs/architecture.md`）を優先します。

---

## 10. 静的検査・統合検査

### 10.1 基本方針

AIによる実装を前提とし、実装の正当性を可能な限り機械的に検証する。

ただし、検査のためにプロダクト側のコードを複雑化することは避ける。
検査器が既存のコードに適応するのであって、コードが検査器に適応するのではない。

以下を原則とする。

- C#、Unity、R3、VContainer等の標準的なAPI・記法を使用する。
- 静的検査のためだけに独自のAPI、属性、DSL、ラッパークラスを導入しない。
- 既存の静的解析ツールを優先して利用する。
- 既存のツールで検査できない項目については、必要に応じて検査スクリプトやAnalyzerを作成する。
- Unityのシリアライズ処理やVContainerの依存解決処理を独自に再実装しない。
- 静的検査で保証できない性質については、動作検証によって確認する。

AIによって実装コストが低下しても、人間によるコードの読解・保守・レビューのコストは残る。

検査基盤の導入にあたっては、実装コストだけでなく、読解・検証・保守・障害対応を含めた総合的なコストを考慮する。

### 10.2 検査対象

| 検査対象 | 検査方法 |
|---|---|
| Coreの計算結果 | dotnet test |
| C#の構文・コード品質 | コンパイラ・Roslyn Analyzer |
| Package間の依存関係 | asmdefの静的検査 |
| Prefab・Sceneの参照切れ | GUID・fileID・YAMLの静的検査 |
| R3の購読解除漏れ | IDisposableに関する静的解析 |
| シーンの存在・登録漏れ | Build Settings等の静的検査 |
| VContainerの登録漏れ | 実際のコンテナ構築による検証 |
| VContainerの循環依存 | 実際のコンテナ構築・依存解決による検証 |
| Viewの登録漏れ | Unity上での動作検証 |
| シーン遷移後の起動失敗 | PlayModeテスト |
| LifetimeScopeの破棄 | PlayModeテスト |

静的検査のみで、ゲーム全体の動作の正当性を保証することは目的としない。

### 10.3 Prefab・Sceneの参照整合性

Unityが生成する.metaファイルおよびYAML形式のシリアライズデータを利用し、アセット間の参照整合性を静的に検査する。

Unity Editorを起動せずに実行できる検査スクリプトを用意する。

#### 検査項目

- GUIDの重複
- 必要な.metaファイルの欠落
- 参照先GUIDの消失
- 静的に解決可能なfileIDの消失
- 静的に検出可能なMissing Script
- マージコンフリクトの残存
- Assets/_Sandbox/内のアセットへの参照
- Gitで管理されていないアセットへの参照

#### 検査結果

| 結果 | 意味 | CIでの扱い |
|---|---|---|
| Valid | 参照先の存在を確認できた | 成功 |
| Invalid | 参照が破損していると確認できた | 失敗 |
| Unverifiable | 静的検査では参照先を確定できない | 警告 |

Unityの組み込みアセット、外部Package、インポート時に生成されるSubAsset等については、静的に解決できない参照が存在する。

これらを一律に参照切れとして扱ってはならない。

#### 検査対象外

以下については、Unityを起動しない静的検査では原則として対象外とする。

- 必須フィールドかどうかの意味的な判定
- 意図的なnullと設定漏れの区別
- Nested Prefab・Prefab Variantの完全な展開
- Unityのインポート処理によって決定される参照の完全な解決

必要に応じてUnity標準のEditor APIを利用した検査を行う。

検査のためだけに独自の必須参照属性等を導入しない。

### 10.4 R3の購読解除漏れ

R3の購読については、購読の所有者および寿命を明確にする。

購読解除にはR3が標準で提供する機能を利用し、独自の購読管理APIは導入しない。

#### 実装規約

- Subscribeによって取得したIDisposableを放置しない。
- 購読の所有者を明確にする。
- CompositeDisposable、DisposableBag、AddTo等の標準的な機能を利用する。
- 購読の寿命を所有者のLifecycleと一致させる。
- 不要になった購読は解除する。
- Rootの寿命を持つ購読と、Sceneの寿命を持つ購読を区別する。
- Game Sceneの再生成によって購読が重複しないようにする。

例えば、Presenterが購読を所有する場合は以下のように実装する。

```csharp
public sealed class WorldPresenter : IDisposable
{
    private readonly CompositeDisposable _subscriptions
        = new CompositeDisposable();

    public WorldPresenter(WorldHandler handler)
    {
        handler.WorldState
            .Subscribe(Render)
            .AddTo(_subscriptions);
    }

    public void Dispose()
    {
        _subscriptions.Dispose();
    }

    private void Render(WorldState state)
    {
        // 表示処理
    }
}
```

VContainerによって生成・管理されるPresenterについては、適切なLifetimeを指定し、Scopeの破棄に伴ってDisposeされるようにする。

MonoBehaviourの破棄と購読の寿命が一致する場合は、R3標準のAddTo(this)等を利用してもよい。

ただし、GameObjectの非表示・無効化と破棄は区別する。

#### 静的解析

既存のRoslyn AnalyzerであるIDisposableAnalyzersを導入候補とする。

https://github.com/DotNetAnalyzers/IDisposableAnalyzers

| 診断ID | 検査内容 |
|---|---|
| IDISP001 | 生成したIDisposableの破棄漏れ |
| IDISP002 | メンバが所有するIDisposableの破棄漏れ |
| IDISP003 | 再代入前の破棄漏れ |
| IDISP004 | 生成したIDisposableの戻り値の無視 |
| IDISP006 | IDisposableの実装不足 |

R3およびVContainerを利用した実装に対して、適切に検査できるかを導入時に確認する。

既存のAnalyzerでは検出できない問題がある場合に限り、R3の標準APIを対象とする独自Analyzerの追加を検討する。

独自Analyzerの導入によって、プロダクト側に独自の記法を要求しない。

#### 動作検証

以下については静的検査だけで完全に保証することが難しいため、必要に応じて動作検証を行う。

- 購読の寿命が適切であること
- 営業終了時に購読が解除されること
- シーン遷移後に古い購読が残っていないこと
- 営業を繰り返した際に購読が重複しないこと

必要に応じてR3のObservableTrackerを利用する。

### 10.5 Package間の依存関係

asmdefを解析し、architecture.md と「5.7」で定めたPackage間の依存関係に違反していないことを検査する。

#### 検査項目

- Type I・II・III・Session間の直接参照
- Start・Result・Settings間の直接参照
- CoreからUnityへの依存
- Coreから許可されていない外部ライブラリへの依存
- Contracts.CommonからContracts.Game・Coreへの依存
- Infrastructure（共通サービス）からContracts.Game・Coreへの依存
- Package間の循環依存
- 「5.7」で許可されていないAssembly参照

参照先は名前による指定とGUIDによる指定の双方を考慮する。

なお、asmdefによる参照制限だけでは、同一Assembly内の特定の公開型やメソッドへのアクセスは制限できない。

Coreの状態変更権限については、C#標準のアクセス修飾子、インターフェース、依存関係の設計等によって制限する。

### 10.6 シーン遷移および起動処理

シーン遷移後の起動失敗については、静的検査と実際の動作検証を組み合わせる。

#### 静的検査

Unity標準のBuild Settings、Build Profile、Sceneのシリアライズ情報等を利用して検査する。

- 遷移先シーン（Start・Game・Result）が存在すること
- 必要なシーンがビルド対象に登録されていること
- Scene内のアセット参照が破損していないこと
- asmdefの依存関係に違反していないこと

シーン遷移はRootのシーン遷移機能を通じて行う。

検査のためだけに独自のシーン定義ファイル等を追加しない。

#### VContainerの検証

VContainerの登録および依存解決については、VContainerが標準で提供する機能を利用する。

以下を検証対象とする。

- 必要な依存関係が登録されていること
- 循環依存が存在しないこと
- 必要なViewが解決できること
- RootLifetimeScopeと各SceneのLifetimeScopeが正しく構築されること
- 同一インスタンスを共有すべきインターフェース（入力の書込契約と取得契約等）が、同一インスタンスに解決されること
- LifetimeScopeの破棄時に、管理対象のリソースが適切に解放されること

コンテナを構築するだけでなく、実際に必要となるEntryPointやサービスの依存解決まで行う。

VContainerの依存解決アルゴリズムを独自の静的解析器として再実装しない。

#### PlayModeテスト

最低限、architecture.md 16.3 の遷移を検証する。

```mermaid
flowchart LR
    S1["Start"] --> G1["Game"]
    G1 --> R1["Result"]
    R1 --> G2["Game（再プレイ）"]
    G2 --> S2["Start（途中退出）"]
    S2 --> G3["Game"]
    G3 --> R2["Result"]
    R2 --> S3["Start"]
```

以下を確認する。

- 各シーンが正常に起動する。
- 初期化処理において例外が発生しない。
- Coreが正常に進行する。
- 必要なViewが生成・更新される。
- RootLifetimeScopeが重複して生成されない。
- 営業終了時・途中退出時にFixedTickDriverが停止する。
- 前回の営業に関する購読や非同期処理が残存しない。
- Game Scope破棄後もResultから営業結果を参照できる。
- 2回目の営業でも初回と同様に動作する。
- Scene退出時にtimeScale等が復元される。

### 10.7 CIの構成

CIを、Unityを必要としない検査と、Unityを必要とする統合検査に分ける。

#### Unityを必要としない検査

原則としてすべてのPRで実行する。

- dotnet test
- C#の静的解析
- GUID・meta・YAMLの参照整合性検査
- asmdefの依存関係検査
- シーンファイルおよびビルド対象への登録検査

C#の静的解析については、Coreだけでなく、必要な参照Assemblyを解決できる範囲でType I・II・III等も対象とする。

Unity以外の環境で解析できないコードについては、Unity側のコンパイル・静的解析によって検証する。

#### Unityを必要とする統合検査

CIの実行環境、ライセンス、実行時間等を考慮して、実行頻度を決定する。

- Unity上でのコンパイル
- EditModeテスト
- PlayModeテスト
- Prefab・Sceneの参照検査
- VContainerの依存解決
- シーン遷移およびLifecycleの検証

自動化が困難な場合は、担当者による動作確認および定期的な統合ビルドによって代替する。

### 10.8 独自実装の採用基準

| 検査・実装 | 方針 |
|---|---|
| GUID・meta・YAMLの検査スクリプト | 採用 |
| asmdefの依存関係検査スクリプト | 採用 |
| シーン登録の検査スクリプト | 採用 |
| 既存のRoslyn Analyzer | 優先的に採用を検討 |
| 標準APIを対象とする独自Analyzer | 必要に応じて採用 |
| 独自のR3ラッパー | 不採用 |
| 独自のDI登録API・DSL | 不採用 |
| 検査専用の独自属性 | 原則不採用 |
| Unityのシリアライズ処理の再実装 | 不採用 |
| VContainerの依存解決処理の再実装 | 不採用 |

独自実装は、検査基盤としてプロダクトから分離する（`Tools/`）。

検査スクリプトや独自Analyzerのために、ゲーム本体のコードが独自の構文やAPIに依存してはならない。

### 10.9 導入の優先順位

開発期間が限られていることから、すべての検査を開発開始前に実装する必要はない。

| 優先度 | 内容 |
|---|---|
| P0 | Coreのテスト |
| P0 | GUID・metaの整合性検査 |
| P0 | asmdefの依存関係検査 |
| P0 | シーンの存在・登録検査 |
| P1 | IDisposableAnalyzersの導入・互換性検証 |
| P1 | Unity上でのコンパイル・統合検査 |
| P1 | シーン遷移のPlayModeテスト |
| P2 | fileIDの詳細な整合性検査 |
| P2 | 既存Analyzerで検出できない問題への追加検査 |

P0を開発開始前に導入し、それ以外は開発状況に応じて追加する。

検査基盤自体の開発が、ゲーム本体の開発を阻害してはならない。

---

## 11. 営業の進行制御とResultのアーキテクチャ

この章の内容（Flow を作らないこと、営業状態、一時停止・再開、Result の責務と永続化、Online との整合）は、architecture.md に統合した。architecture.md 5〜9・12〜14・17 を参照すること。

---

## 12. TODO

- [ ] ゲームシーンを見て、人間が Unity 上でどうなっているか確認できる状態が望ましい。（元のメモが途中で切れている。意図を確認して追記する）
