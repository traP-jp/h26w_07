# 26冬ハッカソン07班 チーム開発の決定事項と事前準備 2.0

**v1.1 追補**　Start・Game・Resultの3シーン構成を維持する。練習対象外の記述はv1.0に適用する。v1.1で追加するTutorialの範囲は [仕様](design/tutorial/README.md) と [参照方向・登録方法](design/tutorial/contracts.md) に従う。現行版の凍結・承認条件は変えない。


- Version: 2.0
- 対象: 今回のハッカソンの Offline 版
- 参照: 「仕様書（要件定義）」「アーキテクチャ設計書 2.0」「グラフィック発注書」

開発期間を円滑に進めるために、開発前に決めた事項・準備事項・開発規約をまとめる。本書は旧版の開発文書を置き換える。解決済みの議題や旧案を実装指示として残さない。

ゲームの実装範囲・ルールは仕様書、機能分割・依存関係・状態管理・Lifecycle はアーキテクチャ設計書 2.0、開発手順・運用は本書、画像の納品仕様はグラフィック発注書、制作データの形・編集ツール・当たり判定と配置は制作データ管理設計書を正とする。詳細設計・実装指南は、必要な範囲を別途確定する。文書に矛盾がある場合、担当者または AI が独断で仕様を変更せず、影響を受ける担当者と確認する。

---

## 0. 現在の決定事項・議題（未決）

### 0.1 決定事項

- Game の内部アーキテクチャは Type I・II・III、Session、Core とし、Core をゲーム世界・営業状態の唯一の正本とする。
- Start・Game・Result・Settings は独立した機能とする。Type I〜III は Game 固有の分類であり、他機能に強制しない。
- Composition Root と Infrastructure を分離する。Common Contracts と Game Contracts は別 Assembly とする。
- 一時停止・再開は Type I の制御要求を Type II が処理し、Core の状態遷移を各機能に反映する。Esc は通常の InputFrame に含めない。Flow を独立 Package として追加しない。
- 停止中も Session が State の最新値を保持し、再開時の入力状態の正本とする。Delta・Edge は停止前の未消費分と停止中の入力を破棄する。
- 演出の停止には Unity・DOTween 等の標準機能を利用する。独自の時間管理基盤は設けない。
- Result は営業結果の処理とハイスコア更新要求を担当し、Infrastructure が保存する。保存を結果画面の表示成功に依存させない。
- 今回はチュートリアル・練習モードを実装しない。Start から通常営業を開始する（仕様書15章）。
- Online は将来の拡張であり、今回の完成条件に含めない。

### 0.2 開発時の採用案

アーキテクチャ2.0の A-12・A-13 に従い、Start・Game・Result の3シーン構成と、Root Scope における Result の Application 部分・不変な結果の引継ぎを作業上の前提とする。正式な審査状態はアーキテクチャ設計書17章に従う。

### 0.3 開発前または詳細設計時に決めること

| 議題 | 状況・方針 |
|---|---|
| 設定の変更通知・保存タイミング | Settings の独立は承認済み。Common Contracts を介して Type I や音声機能に変更を伝える。R3 の ReadOnlyReactiveProperty、読み取り・書き込み契約の分離、画面を閉じる際のまとめ保存は候補であり、具体的な契約は未決。 |
| 停止・再開時の詳細 | A-10・A-11、D02の営業制御優先を維持する。火力入力の切替と再同期はD08の改訂内容に従う。実機検証、演出・音声の停止対象は後続作業。 |
| Result の引継ぎ | 3シーン構成案に従い、結果通知の具体契約、重複受信、保存・遷移失敗時の処理、古い結果の消去条件を決める。直接再プレイの UI は仕様書で確定するまで必須としない。 |
| 共有プレハブ | D01のPush型方針に従い担当を割り振る。担当外編集は事前連絡で調整する。大きなプレハブは必要に応じて入れ子にする。 |
| 開発・検証環境 | Contracts・スタブ、Unity の統合検査、担当者・ビルド環境を準備する（2・8・10章）。 |

---

## 0.4 D01：開発範囲・開発方式の決定（2026-12-11）

**審査結果：Approved**。開発範囲と Push／Pull のハイブリッド方式を承認する。個別担当・稼働時間の未確認事項は以下に残す。

参照：[D01 #8](https://github.com/traP-jp/h26w_07/issues/8)、[D02 #9](https://github.com/traP-jp/h26w_07/issues/9)、[D06 #13](https://github.com/traP-jp/h26w_07/issues/13)、[D07 #14](https://github.com/traP-jp/h26w_07/issues/14)、[D08 #15](https://github.com/traP-jp/h26w_07/issues/15)、[D09 #21](https://github.com/traP-jp/h26w_07/issues/21)。

### 完成段階の合格条件

| 段階 | 合格条件 |
|---|---|
| 最小ゲーム | 仮素材・仮データ可。2人の入力で鍋・火を動かし、温度・進捗を計算し、受取・調理・納品で得点が入る。 |
| 通常営業の一周 | Start → Game → Result → Start。180秒の営業、注文の更新、成功・失敗、結果集計、途中退出・一時停止／再開を確認する。 |
| v0.9 | 実装リポジトリの #71〜#74 が main に揃い、本番配置で2人の納品、180秒、結果、再入場、途中退出・停止・再開に成功する。仮素材・仮調整値・代替入力を認め、少なくとも1 OSで配布版の復旧を確認する。 |
| v1.0-rc.N | リリース可能な候補を、検証したコミット・タグ・成果物とともに記録する。変更時は前候補を残し、新しい候補で影響範囲と基本動作を確認する。 |
| v1.0（12/18確保） | 通常営業に加え、仕様書の必須範囲（5品・妨害3種・難易度・3列の受け渡し・HUD・設定と保存・音・展示用入力）を満たし、Mac／Windowsのビルドと展示に使う入力での2人の通しプレイを確認する。 |
| 12/19〜20 | v1.0を保持し、完成部分から並行した改良のうち検証済みのものだけを採用する。未検証の改良を理由にv1.0の確保を遅らせない。 |

正式な開発開始日・各人の稼働時間は未確認。日別の具体的な割り振りは必要な範囲で調整し、確認後にProjectsの予定を見直す。12/18のv1.0確保と12/20の発表を基準とする。

### D21　v0.9から発表までの判断と保全

- [M01](https://github.com/traP-jp/h26w_07/issues/215) は基本プレイを阻む不具合がない段階で確定し、全素材・装飾・フォント移行・実機試験の完了は待たない。以降はv1.0までアーキテクチャを凍結する。重大な阻害要因を既存構成で解決できないときだけ、人間の明示承認を得て最小限の変更、正本同期、回帰試験、独立審査を行う。小規模な追加機能は人間が採用を決め、P0や納期を妨げず個別に検証できるものに限る。
- 展示用の自作機は両OSでW30-06を確認する。完成・検証が間に合わなければ、WindowsとmacOSの配布版でキーボードとマウスによる2人操作、納品、180秒、再入場を確認し、fken57 が理由と結果を記録して代替採用を判断する。未実施の自作機試験は [H01](https://github.com/traP-jp/h26w_07/issues/81) に残す。
- 操作・状態認識に必須の素材は機能する代替を認める。重要素材の代替は人間が判断し、装飾は延期できる。生成AI仮素材を正式版に残せるのは、本番素材が間に合わず、イベント規定・利用条件・制作担当者の合意を確認し、人間が採用した場合だけとする。
- 実装担当の試験、独立AIの横断検証、人間の試遊・実機評価を組み合わせる。QAは結果と対応先を記録して完了できる。製品の重大度はIssue優先度やテスト指摘と区別する。S0（進行不能）はリリースを止める。S1（主要機能の障害）も原則停止し、正式版の例外判断には影響・回避策・人間の判断理由を記録する。S2（中程度）は人間が必要性を判断し、S3（軽微）は余力に応じ、S4（改善要望）は原則次期に回す。
- 版の確定は fken57 が判断する。v0.9 と v1.0 は各タグと同じSHAに保全用ブランチを作り、復旧手順と成果物を保存する。RCごとの結果は [M02](https://github.com/traP-jp/h26w_07/issues/219) に集約し、正式版は検証済み候補のコミットと成果物をそのまま使う。確定したタグ・保全用ブランチ・成果物は変更しない。凍結後の修正・素材差し替え・展示対応は検証後に v1.0.x とし、新機能は原則 v1.1 以降とする。

### 開発方式・担当と共有資源

Push型とPull型を組み合わせたハイブリッド方式を採用する。

| 方式 | 対象 | 運用 |
|---|---|---|
| Push | Scene・View・Prefab、Unity上のUI・演出構築、素材の配置・統合 | 事前に担当者を割り振る。 |
| Pull | Core、Session、Handler・Presenter・UseCase、Infrastructure、テスト・検証等の上記以外の実装 | 固定担当者を原則設けず、IssueをTask Poolに積み、優先度・依存関係・作業状況を見てコール等で調整し、空いた人が取得・消化する。 |

Coreも機能単位で分割し、並行開発する。Packageの分割と人員の分割を一対一で対応させない。共有状態の変更権限・入出力は各設計契約に従う。通常Tickのゲームルールの判定順はD06を参照する。

[D10　Coreのパッケージ分割と状態管理](design/D10_Coreのパッケージ分割と状態管理.md)にCoreの状態の寿命と更新権限、C01〜C07の分担範囲を示す。単一のGame.Core内をフォルダと名前空間で分ける。Coreの必須ケースと担当Draftは[D11　Coreのテスト設計](design/D11_Coreのテスト設計.md)にまとめる。

IssueのAssigneeは個別タスクの担当を示し、Package全体の恒久的な所有権を意味しない。Push型領域の具体的な担当者、共有設定・統合およびMac／Windowsビルドの担当は確認後に記録する。

Push型のシーン所有者は、各シーンとそのシーン専用のView・Prefabを担当する。

| Scene | 担当 | GitHub | ViewのIssue |
|---|---|---|---|
| Start | fken_57 | [fken57](https://github.com/fken57) | [タイトル #60](https://github.com/traP-jp/h26w_07/issues/60) |
| Game | moppu | [moppu599](https://github.com/moppu599) | [入力 #49](https://github.com/traP-jp/h26w_07/issues/49)・[盤面 #54](https://github.com/traP-jp/h26w_07/issues/54)・[HUD #56](https://github.com/traP-jp/h26w_07/issues/56)・[演出 #58](https://github.com/traP-jp/h26w_07/issues/58) |
| Result | shinn | [Shhhinn](https://github.com/Shhhinn) | [結果 #63](https://github.com/traP-jp/h26w_07/issues/63) |

複数のシーンで使うPrefabと実行中に生成するPrefab（Settings UI・一時停止メニュー・RootLifetimeScope・虫・落下物等。以下、共有Prefab）は、Prefabごとに担当を割り振る。StartとGameで共用する[設定View #65](https://github.com/traP-jp/h26w_07/issues/65)は未割当。

- Scene・View・Prefabは原則として割り振られた担当者が編集する。
- 担当外の共有資源を編集する場合はtraQ等で事前に連絡し、競合する編集を避ける。専用ロックシステムは導入しない。
- 共有契約の変更は8.2の既存ルールに従う。
- Composition Root・ProjectSettings等の共有設定は既存の統合・変更ルールに従う。

具体的な編集開始・終了の連絡方法は4.1・6.1に従い、必要に応じて班内で調整する。

### 要件の決定・保留

- Start・Game・Resultの3シーン構成を開発方式として採用する。Settingsは独立機能とし、独立Sceneは要求しない。正式タイトル・テーマ解釈は未決、仮称は「竜灯食堂」。
- 受け渡し口は左右各3列。鍋と指定口の境界が触れれば操作できる。表示は台形とし、座標・形状・合成の詳細はD07・D09で決める。
- 自作コントローラは方向キーと絶対位置を送るつまみを使用する。有効なつまみを優先し、未接続・有効値取得前は市販マウスのホイールで代用する。[D08](design/D08_自作つまみと火力入力.md) に判断理由と実機確認手順を記載する。
- チュートリアル・練習は対象外。Online・NPC・ランキングはv1.0必須外。風は採用しない（再検討時もP2以下）、コンボはP2候補。
- [D06（レビュー待ち）](design/D06_受け渡し口と同一Tickの判定順.md) に判定順と集計例を記載した。虫はランダムに動きながら緩やかに鍋へ近づく。氷は火を弱め、鍋を冷やす。同時に命中したら両方の効果を適用する。調整値は `balance.json` に置き、プレイテストで調整する。
- Coreの具体的な内部型・メソッド、キャラクター、火側の表示、虫の具体的な出現条件、音の内容は後続Issueで決める。

---

## 0.5 D02：InputFrameと営業制御の契約（2026-12-11）

D02の原案は承認済み（6/6）。2026-12-11にD08の決定を反映し、D02-1・2・3・5を改訂した。改訂分はD08でレビューする。具体的な契約はアーキテクチャ設計書2.0の6・7章を正とする。

| ID | 決定 |
|---|---|
| D02-1 | PotInputとFireInputを不可分なInputFrameにまとめる。FireInputに設定火力の指定 `PowerTarget`（float?）を追加し、0と指定なしを区別する。 |
| D02-2 | Type Iが入力元を選ぶ。つまみの有効値を優先し、マウスのみに感度を適用する。Coreが指定値または累積差分で設定火力を更新し、氷の影響を実効火力に反映する。 |
| D02-3 | IInputSessionWriterに `SetPowerTarget(float? target)` を追加。Sessionは最新の指定値を保持し、有効な指定を受けたら未消費の火力差分を破棄する。ReaderとSuspend／Resumeの形は維持する。 |
| D02-4 | 営業制御要求を通常Tickより優先。実行中のTickは完了させる。 |
| D02-5 | Type Iは切断時に絶対値指定を解除する。切断だけでは火力を変えず、自動停止しない。再接続後の有効値は次の通常Tickで反映する。 |
| D02-6 | InteractはboolのEdge。複数押下を数えない。料理保持状態はCoreの世界状態として別に扱う。 |

アーキテクチャ設計書16章の検証条件とD08の実機確認表を使用する。機器側の送信方法・実際のバインド、macOS・Windowsでの正規化・端点の実測は未確認。

---

## 1. 全員が開発前にやること

- リポジトリ `hackathon_26win_07` への招待を受け入れる
- Unity Hub から **6000.3.18f1** を入れる
    - 他のバージョンを強く希望するなら教えてください
私がダウンロード済みだからこれで統一しようと言っているだけです
- .NET 9 SDK を入れる（`dotnet test` と制作データの検証に使う）
- UnityYAMLMerge を git に登録する（「6.3 UnityYAMLMerge の設定」）

## 2. 統合担当が開発前にやること

- [x] GitHub の実装リポジトリ `traP-jp/h26w_07` にメンバーを招待する
- [ ] Merge Commit が利用でき、main の保護と依存 PR のブランチ保持が 4.2 節に沿っていることを確認する。使用中のブランチを自動削除しないようにする
- [ ] GitHub Actions を用意する
  - Gitea への転送（「3.1」）。Actions から git.trap.jp に push できることを確かめる
  - `dotnet test`。`paths` で絞らず、すべての PR で実行する。`setup-dotnet` で .NET 9 SDK を入れる
  - 10章の優先順位に従って静的検査・Unity統合検査を追加する
- [ ] 空の Unity プロジェクト（6000.3.18f1）を作り、フォルダ・パッケージ・設定を入れて push する（「5. Unity プロジェクト」）
- [ ] アーキテクチャ2.0に従って asmdef を作る（「5.7」）。Common Contracts と Game Contracts を分離する
- [ ] Start・Game・Result のシーンと Root／各 Scene の LifetimeScope の骨格を準備する（「6」「8.3」）。Result の引継ぎ経路を含む
- [ ] asmdef を持つパッケージから DOTween の Modules を使えるように、DOTween の Utility Panel で「Create ASMDEF」を実行する
- [ ] ProjectSettings と `InputSystem_Actions.inputactions` を設定する（「5.8」）
- [ ] `.gitignore` `.gitattributes` `.editorconfig` を置く（「5.5」「5.6」）
- [ ] `AGENTS.md` と `CLAUDE.md` を置く（「9. AI の使い方」）
- [ ] 現行の仕様書・アーキテクチャ2.0・開発文書2.0・発注書等を `docs/` に置き、旧版を実装指示として混在させない
- [ ] Common Contracts・Game Contracts の継ぎ目と共有データ型を文章で確定する（「8」）。通常入力・営業制御・状態配信・結果引継ぎ・共通サービスを含む
- [ ] ビルド担当を決める（「5.9 ビルド」）

---

## 3. リポジトリ

### 3.1 GitHub を主、Gitea をバックアップにする

- 普段は **GitHub だけ** を使います。PR と Issue も GitHub に一本化します。
- 人も Claude Code も Codex も GitHub にだけ push します。
- GitHub に push が入るたびに、GitHub Actions が traP の Gitea（git.trap.jp）へ同じ内容を転送します。Gitea には普段は直接 push しません。
- 転送のしかた
  - main: 強制上書きしない。食い違いがあれば転送がエラーで止まるだけで、変更は消えません。
  - 作業ブランチのバックアップは、既存の転送用 Actions が GitHub 側の先端に強制同期します。この設定は開発者や AI による共有履歴の書き換えを許可するものではありません。
  - `actions/checkout` は `fetch-depth: 0` で全履歴を取得します。浅い clone のままでは push に失敗することがあるためです。
  - `concurrency` を設定し、転送を1本ずつ実行します。続けて push したときに転送どうしが競合しないようにするためです。
  - ブランチの削除は転送しません。GitHub で消したブランチは Gitea に残ります。
- 実装リポジトリは公開です。秘密情報や個人の設定を含めません。転送先と設定はチーム開発の補足を参照してください。

### 3.2 GitHub が落ちたとき

1. traQ で「Gitea に切り替え」と宣言する。
2. Gitea の作業ブランチで作業を続ける。必要なら 4.2 節に従って一時的な中間 PR を作る。GitHub での承認を確認できない間は main への統合を保留する。
3. 復旧したら Gitea だけにある変更を GitHub の作業ブランチに退避し、既存 PR との重複を確認する。main への反映は 4.2 節の最終統合手順で行う。
4. GitHub の main から Gitea への通常の転送を確認する。履歴が分岐して転送が止まったら、統合担当が未反映の履歴を確認し、手順3の PR で両方の履歴を含む Merge Commit を作ってから転送を再実行する。どちらの main も強制上書きしない。
5. traQ で「GitHub に戻した」と宣言する。

Gitea が落ちたときは、そのまま GitHub で作業を続けます。復旧後に、失敗した Actions を再実行すれば追いつきます。

切り替えは必ず全員に宣言してください。一部の人だけが GitHub に push し続けると、両側に別々の変更ができて、手で統合することになります。

---

## 4. 開発の流れ

### 4.1 タスク管理と連絡

| 何を | どこで |
|---|---|
| やること（タスク） | GitHub Issues と Projects のボード |
| 論理的な依存関係 | GitHub Issues の公式 Dependencies（Blocked by / Blocking） |
| コードの変更 | GitHub の PR（対象 Issue の参照と完了は 4.2 節） |
| Scene・共有Prefabの編集調整、障害時の切り替え、素材の追加連絡、相談 | traQ の班チャンネル |

タスクの割り振りは0.4のD01決定に従う。Push対象は事前に担当を割り振り、それ以外はTask Poolから動的に取得する。取得・中断・完了の状況をProjectsやコールで共有し、重複作業を避ける。

### 4.2 ブランチと PR

**中間統合は柔軟に、main への統合は厳格に。** 実際のマージ先で条件を判定します。作業・統合用ブランチに入れた変更も、main に入るときは全体を審査します。

#### ブランチと統合方法

- ブランチ名は `traQID/内容` とし、原則 main から切ります。依存 PR（Stacked PR）では、必要な先行ブランチの検証済みの先端から分岐できます。保全用の `release/v0.9` と `release/v1.0` は命名の例外です。調整用ブランチから main への反映時期は品質で決めます。それ以外は原則1日以内の統合を目指し、承認待ちや明示的な制約がある場合は理由と残作業を共有します。期限を理由に条件を省略しません。
- 中間・最終とも、PR を通じて通常の **Merge Commit**（例 `gh pr merge <番号> --merge --match-head-commit <確認済みの先端SHA>`）で統合します。履歴の短さより、元のコミットと統合経路をたどれ、後続で同じ差分を処理し直さずに済むことを優先します。
- Squash Merge・Rebase Merge などを例外的に使う場合は、合理的な理由、後続 PR への影響と対処を PR に記録し、事前に統合担当の明示的な承認を得ます。例外の承認で他の条件は免除されません。
- 後続 PR の比較先や作業の基点として使用中のブランチは削除しません。統合後は後続の移行を確認してから不要なブランチを削除し、別の作業には新しいブランチを切ります。

#### 依存関係と完了の扱い

1. **着手**　論理的な依存関係は GitHub Issues の公式 Dependencies を正とします。先行 Issue をたどり、必要な設計判断・入力がそろい、先行実装が利用でき、公開契約が安定し、承認済みの担当・仕様の範囲内なら、先行 PR が main に入る前でも着手できます。明記された着手条件は守り、未決の判断に依存する部分だけを保留します。
2. **比較**　Git の祖先関係は取り込んだコードの履歴です。枝の親子関係や Projects の進捗だけで Dependencies を追加・解除しません。差分の確認用に先行ブランチを比較先（base）にしただけでは、そこにマージする権限も必要性も生じません。複数の先行実装を一緒に検証する場合は、合意した目的・範囲で統合用ブランチを使えます。独立した変更は分け、不要な多段化を避けます。
3. **移行**　先行 PR の統合後は後続の base を確認し、計画に沿って次の先行ブランチまたは main に変更します。統合済みの親の旧ブランチへ子 PR を戻しません。過去の Squash で SHA が異なる場合は、共通祖先、既に main に入った内容、子 PR 固有の差分と統合結果を比較し、漏れや重複を防ぎます。既存の PR と議論を保ち、履歴の書き換えや強制 push を独断で行いません。移植が必要な場合は、元の変更を残し、新旧の PR に対応関係と理由を記録します。
4. **完了**　依存先の条件は実際の成果と統合先で確認します。main への反映が必要な Issue は、中間 PR では `Refs #番号` で参照し、完了条件を満たす最終 PR にだけ `Closes #番号` を記載します。main への反映と完了条件の充足を確認してから完了扱いにします。契約の検証・共有自体が成果の Issue は、その固有の完了条件に従います。

例として、[D20](design/D20_テスト範囲と実装Issueの分け方.md) の W42-A は検証済みの先端を共有し、表示側はそこから分岐できます。W42-A 単独の main 統合は禁止です。C07・W38 の反映後に W42-B で一度だけ契約を統合し、表示側はその後に自分の差分だけを確認します。

#### すべての PR でマージ前に確認すること

- 統合先への作業権限があり、目的・マージ先・差分が担当範囲内であること。他の担当者の作業を無断で変更しません。仕様、公開契約（8.2 節）、共有設定、シーン・担当外の変更などに必要な合意・承認は別途取得します。
- PR が Draft でなく、競合が解消されていること。依存関係、取り込み順、単独マージ禁止・同時統合・凍結等の制約、対象ブランチの保護条件を満たすこと。着手・中間統合・main への統合の各段階で要求される条件を区別し、中間統合で後の条件を免除しません。
- 実装とテストコードを同じ PR に出し、セルフレビューと AI レビューを行います。人に回す前に AI の指摘に対応し、できるだけその日のうちにレビューします。最新の変更で必要な CI・テストに合格し、既知の重大な不具合や修正必須の指摘が残っていないことを確認します。下記の再テスト・再レビューも省略しません。
- 実装リポジトリでは、すべての PR で共通 CI 4 項目（Core の `dotnet test`、静的検査、制作データ検証、独自 Analyzer）を通します。変更に応じて 10.7 節の統合検査も行います。

#### 統合先ごとの追加条件

- **危険度と独立審査**　実装側のAIが実際の影響から区分と理由をPRに示し、独立したAIが全PRをレビューして区分も再判定します。判定が不明・不一致ならAを適用します。人間は判定を変更でき、差分が変われば再判定します。
- **中間統合**　A（重大）は契約、Core、DI、入力、保存、シーン遷移、共有設定、フォント基盤等に影響する変更で、人間の有効なGitHub Approveが必要です。B（通常）は影響の限られた局所修正、素材・数値・文言・配置の調整、テスト追加等で、個別指定がなければ人間のApproveは不要です。両区分とも共通条件・個別承認・各区分の条件を満たせば、委任されたAIがマージできます。
- **調整と試遊**　fken57 が調整用統合ブランチを管理します。ローカルでの試行ごとにPRは不要です。main へは必要な統合試験・試遊・実機確認を済ませ、未解決のS0・S1がなく、回帰を評価し、S2以下の既知の指摘を記録した段階で反映します。
- **統合PRの承認資格**　AIが最終PRごとに承認可能な班員を照合します。管理だけなら実装担当には含めません。実質的な競合解消を行った人は実装側に含め、PR作成者も自己承認できません。有資格者がいればまとめて統合できます。いなければ独立して成立する単位に分け、各PRの全差分と統合結果を再検証します。分割不能な場合は事前に有資格者を確保します。形式的な分割で承認を回避しません。
- **main への最終統合**　素材だけの PR も含め、設計正本・開発規約と照合し、中間統合・競合解消を含む main への差分全体を実装担当から独立したレビュアーが審査します。さらに、**実装担当者以外の人間の班員1人以上**がその全体を確認し、当該 PR に GitHub 上で有効な Approve を記録することが必須です。AI に実装を依頼した人や取り込んだ変更の実装者も実装担当者です。
- 中間 PR の Approve、コメントの LGTM、traQ での意思表示、AI レビューだけでは最終承認になりません。一括確認でも各 main 向け PR に Approve を記録します。承認後にコードや審査対象の差分が変わった PR は再審査・再承認が必要です。比較先の変更や追加統合時も範囲を照合し、以前の承認を別の対象に流用しません。
- main への直接 push・強制 push・削除、管理者権限などによる承認や保護の回避は禁止です。実装側の main では PR、承認1人以上、変更時の古い承認の失効、共通 CI 4 項目を Ruleset でも要求します。

#### 人間の承認と AI の操作

AI の操作は依頼した班員本人の操作として扱います。実装担当者は本人も AI も自己承認できません。

- **承認の判断**　承認資格のある班員本人が対象の差分全体を確認し、承認するかを決めます。AI は承認の判断を代行できません。画面など一部の確認や指摘の許容だけで、PR 全体を承認したとは扱いません。
- **Approve の登録**　本人が GitHub で登録するか、本人の明示的な依頼により AI が登録操作だけを代行できます。本人と AI の間で対象リポジトリ、PR 番号、比較先、確認した head SHA を特定し、本人がその差分全体を承認すると明言した場合に限ります。一括で依頼するときも対象を PR ごとに特定します。
- **代理登録の確認と記録**　AI は登録直前に依頼者と GitHub の認証アカウントの一致、承認資格、比較先、head SHA、差分、既存の承認を確認します。確認できない場合や対象が変わった場合は登録しません。対象のコミットを指定し、レビュー本文に承認者、対象 SHA、AI が登録を代行した旨を記録します。失効した承認は復活させず、本人の再審査と新たな依頼を受けます。
- **執行**　実装担当者、承認した班員または統合担当は、自分の権限内で対象と条件を明示し、AI にマージ操作を事前に委任できます。統合担当自身が実装・承認に参加している必要はありません。委任範囲内では条件がそろった PR ごとに再指示は不要です。Approve 自体は操作の委任ではありません。
- **直前確認**　操作する人または AI は PR ごとに権限・委任範囲、base・head のブランチと SHA、最新差分、レビュー履歴、CI、依存・制約を再確認します。main では設定にかかわらず承認者・承認対象・有効性も照合します。確認した head SHA を指定してマージし、対象が変わった場合は判定をやり直します。確認不能な PR を保留しても、独立した PR は続けて処理できます。
- **変更後の確認**　base 変更や中間・最終統合のたびに、影響を受ける PR と Issue を取得し直します。作業ブランチへの統合で、そのブランチを head にする PR の審査範囲も変わります。新規コード、競合の解消箇所、挙動・契約への影響が変わった箇所、従来の承認範囲外の変更を再審査します。未変更部分のレビュー記録は活用できますが、差分が変わった main 向け PR は改めて全体の承認を受けます。

#### 実装とテストのレビュー手順

1. **テスト設計**　必須ケースに ID を付け、仕様、前提、入力、期待結果、検証する層、担当する実装 Issue を記録します。Core は [D11　Coreのテスト設計](design/D11_Coreのテスト設計.md)（[#28](https://github.com/traP-jp/h26w_07/issues/28)）を参照します。入力機器・Session・Unity 統合など Core 外の検証は別途扱います。未決の仕様は判断待ちとします。
2. **実装**　各機能の担当者がテストコードを書き、機能と一緒に同じ PR に出します。PR 本文に対応するケース ID と実行結果を書きます。テストを先に書き、作業中のブランチで失敗を確認しても構いません。
3. **レビュー**　レビュアーは仕様とケースを照合し、期待値が正しいか、境界値や競合条件を検証しているか、誤った実装ならテストが失敗するかを確認します。例えば、氷の再命中で冷却時間だけを更新するケースでは、冷却量を二重に加算すると失敗することも確かめます。
4. **修正と再確認**　P0・P1・P2 の指摘は、実装とテストのどちらに原因があるかを確認し、該当箇所を修正します。テストを再実行し、修正箇所の再レビューを受けてからマージします。CI を通すために期待値を実装に合わせたり、失敗するテストを無効にしたりしません。

| テストへの指摘の重大度 | 判断の目安 | マージ前の対応 |
|---|---|---|
| P0 | テストが実行されない、検証が無効で常に成功する | 修正必須 |
| P1 | 期待値が仕様と違う、重要な仕様の検証が抜けている | 修正必須 |
| P2 | 境界値や競合条件が抜け、想定した誤実装を検出できない | 修正必須 |
| P3 | 検証結果に影響しない命名・可読性・重複の改善 | 任意 |

この表はレビュー指摘の重大度を示します。Issue の優先度や、10.9 節の検査の導入順とは別に判定します。

### 4.3 コミットメッセージと PR

- 日本語で書きます。
- コミットメッセージは「1行目に要約（50字程度）、空行、本文」の形を推奨します。
- PR タイトルも内容を要約した50字程度とし、マージコミットから対象 PR をたどれるようにします。
- 本文には対象 Issue と目的、公式 Dependencies、先行 PR と基点 SHA、base とその理由、main までの取り込み順・制約を記載します。取り込んだ先行変更と今回の固有差分を分け、main 向けでは全体の変更範囲を示します。セルフレビュー、検査結果と対象 SHA、独立レビュー・承認の要否と時点も記載し、未実施の項目を区別します。

---

## 5. Unity プロジェクト

### 5.1 バージョン

- **6000.3.18f1** で固定し、期間中はパッチ版も上げません。
  - 使いたいバージョンが別にあれば教えてください
- C# は **LangVersion 9.0** に揃えます（Unity 6000.3 と同じ）。`dotnet test` などの csproj も 9.0 にします。
  - `readonly record struct` などの C# 10 以降の書き方は使えません。
  - `record` や `init` を使うときは、`System.Runtime.CompilerServices.IsExternalInit` の定義が要ります。

### 5.2 フォルダ構成

```
hackathon_26win_07/
├── docs/            設計書・仕様書等
├── AGENTS.md        AI 向けのチーム共通規約（正）
├── CLAUDE.md        AGENTS.md を参照するだけ　他AIサービスにおいても同様とする
├── Tests/           Core等のテスト
├── Tools/           制作データ・静的検査のツール
└── Assets/
    ├── Program/     コード。アーキテクチャ2.0の15章に従う
    ├── Content/
    │   ├── Resources/   balance.json / visuals.json / text.json、art/（画像。PNG）
    │   └── Schema/      生成した JSON Schema（手で書き換えない）
    ├── Audio/       音（WAV）
    ├── Prefabs/
    ├── Scenes/
    ├── Plugins/     DOTween など外部のもの
    └── _Sandbox/    各自の試し置き場（git に入れない）
```

- 設計書を `Assets/` の中に置くと、Unity が `.meta` を作ってしまうので、リポジトリ直下の `docs/` に置きます。
- 制作データの JSON と画像は `Assets/Content/Resources/` に置き、`Resources.Load` で読みます（制作データ管理設計書 7）。
- 名前空間は `Hackathon26Win07` から始めます（例: `Hackathon26Win07.Game.Core`）。
- `Program/` 内の論理構成は以下のとおりです。具体的なディレクトリ・Assembly 数はアーキテクチャ2.0の制約の範囲で決めます。

```
Program/
├── CompositionRoot/
├── Start/
├── Game/
│   ├── TypeI/
│   ├── TypeII/
│   ├── TypeIII/
│   ├── Session/
│   └── Core/
├── Result/
│   ├── Application/
│   └── Presentation/
├── Settings/
├── Contracts/
│   ├── Common/
│   └── Game/
└── Infrastructure/
```

### 5.3 パッケージ

| 入れる | 用途 |
|---|---|
| VContainer | 依存性の注入 |
| R3（NuGetForUnity と R3.Unity で入れる） | Handler から Presenter への伝達 |
| UniTask | 非同期処理（シーン遷移、フェードなど） |
| DOTween（Asset Store、`Assets/Plugins/` に置く） | 表示上のアニメーション |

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

- アーキテクチャ設計書2.0の3章・5.3を正とし、必要な Package ごとに asmdef を作ります。Common Contracts と Game Contracts は別の asmdef にします。
- Core は `noEngineReferences: true` とし、Unity・R3・VContainer・DOTween・他の機能・Contracts に依存させません。
- Common Contracts は Game Contracts と Core を参照しません。Game Contracts は Core の公開データ型を参照してよいものとします。
- Type I・II・III・Session は互いの具象実装を参照しません。必要な Game Contracts、Common Contracts、Core の公開データ型を利用します。Type II だけが Core の状態変更を実行します。
- Start・Game・Result・Settings は相互に具象実装を直接参照せず、Infrastructure の具象実装も参照しません。Result は Game Contracts と必要な公開結果型を利用できます。
- Infrastructure の共通実装は Common Contracts に依存し、Game 固有の実装に限り Game Contracts・必要な公開データ型を参照できます。
- Composition Root は各機能と Infrastructure の構築・登録に必要な参照を持ちます。Root の共有サービスが Scene 固有のインスタンスに依存することは認めません。
- 外部ライブラリは各 Package で必要なものに限定します。依存方向は10.5の検査対象にします。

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

矢印は参照する側から参照される側への静的依存を示します。Game は複数 Assembly の総称です。Core への Assembly 参照を許可することと、状態変更権限を与えることは別です。C# 標準のアクセス修飾子や公開契約で変更権限を制限します。

### 5.8 ProjectSettings と入力の設定

- ProjectSettings と `InputSystem_Actions.inputactions` は、統合担当が開発前に設定します。
- 以降は無断で変更しません。変更が必要なときは、traQ で統合担当に相談してから行います。

### 5.9 ビルド

- ビルド担当が Mac と Windows の両方のビルドを作ります。ビルド担当は Mac を使う人から決めます。
- ビルド担当は **Windows Build Support (Mono)** と **Mac Build Support (Mono)** のモジュールを入れます。導入結果は [B11 #87](https://github.com/traP-jp/h26w_07/issues/87) に記録します。
- Mac 版は Mac でビルドします。Windows でビルドすると、実行権限の付与などの追加作業が要るためです。

---

## 6. シーンとプレハブ

### 6.1 基本の考え方

- アーキテクチャ2.0の3シーン構成案を作業上の前提とし、Start（タイトル）・Game（営業）・Result（結果）をそれぞれ独立したシーンにします。一時停止メニューは Game 上に重ねるプレハブ、Settings は必要なシーンから利用する共通機能とします（8.3）。今回はチュートリアルを実装しません。
- Start・Game・Result には、それぞれ1人のシーン所有者を割り振ります（0.4）。**シーンは原則としてシーン所有者だけが編集します。** 所有者以外が編集するときは traQ で事前に連絡し、競合する編集を避けます。
- 1つのシーンでしか使わないもの（そのシーンの View・UI・鍋や火などの配置）は、シーン所有者がシーンに直接置いて編集します。プレハブを経由する必要はありません。
- 複数のシーンで使うものと、実行中に生成するものは共有Prefabにします（0.4）。共有Prefabは担当がプレハブ側で直し、シーン所有者がインスタンスを置きます。
- Pull型の作業でシーンに部品を置く・参照をつなぐ必要があるときは、Issue に書いてシーン所有者に頼みます。
- シーンに置いたプレハブのインスタンスで値を上書きすると、その項目はあとからプレハブを直しても反映されません。シーン所有者が上書きしてよいのは、自分が担当するプレハブではすべての値、それ以外のプレハブでは位置・親・シーンの中の参照の接続だけです。見た目や動きの値は、プレハブの担当がプレハブで直します。
- プレハブに仮の値を保存してよいのは、実行時に Presenter が必ず上書きする項目だけです（例: HUD の残り時間の「2:15」）。制作データで決まるもの（画像・文言）は、プレハブにもシーンにも保存しません（制作データ管理設計書 13.2）。
- AI にシーンやプレハブを操作させるときは、頼んだ人に当てはまる決まりを AI にも当てはめます。

### 6.2 試し置き場（`Assets/_Sandbox/traQID/`）

- 各自ここで、本物のシーンを複製したり、プレハブを作ったり、画像などをいれたりして自由に試してかまいません。
- 試してうまくいったものは、シーン所有者なら本物のシーンに直接移してかまいません。それ以外の人は **プレハブに保存** して、シーン所有者に渡します。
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
| 画像 | PNGorJPG | |
| 効果音 | WAV or MP3 | |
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

Package 間の受け渡し（継ぎ目）を先に確定することで、各担当は他の担当の実装を待たずに開発できます。

- 開発前（文章で）: Common Contracts・Game Contracts の項目名、意味、利用主体、状態変更権限を Design の Issue（D02〜D05）で決め、承認した契約をアーキテクチャ設計書 2.0 に書きます（D02 は 6・7章）。
- [B03 #18](https://github.com/traP-jp/h26w_07/issues/18)　開発初日 0:00（JST）から、統合担当が Contracts と Core の公開型を実装します。運営の開始時刻がそれより遅い場合は、その時刻に着手します。スタブなしでコンパイルが通ったら先に共有し、各担当が並行して開発できるようにします。
- [B10 #82](https://github.com/traP-jp/h26w_07/issues/82)　B03の後、統合担当がVContainerで各機能を接続します。未実装の部分だけスタブで補い、初日のうちに Start → Game → Result → Start を一周して、入力・状態配信・結果の引き継ぎを確認します。

#### 型を置く場所

| 区分 | 内容 |
|---|---|
| Common Contracts | シーン遷移、設定、ハイスコア参照・更新、音声、共通の素材取得など。Game 内部に依存しない契約。 |
| Game Contracts | 入力の書込・取得、営業制御、状態・事象の配信、結果の引継ぎ等。 |
| Core の公開型 | InputFrame、WorldState、確定した営業結果等、Core が受け取る・返す値。外部に内部の可変状態を渡さない。 |

Common Contracts は Game Contracts および Core を参照しません。Game Contracts は必要な Core の公開型を参照できます。Core は Contracts を参照しません。共有データ型の細部は契約の設計時に確定します。

### 8.2 継ぎ目を変えるときのルール

- 既存の利用側・実装側と互換性を維持する項目の追加は、各自の PR で行ってかまいません。
- 名前・意味・必須項目の変更や削除、既存の実装を壊す追加は契約変更です。統合担当と影響を受ける担当の承認が必要です。PR タイトルに【契約変更】を付け、traQ でも知らせます。
- 盤面の公開状態は必要な項目だけを追加します。不要になった項目の整理も契約変更ルールに従います。

### 8.3 全シーンの構成（全体図1）

Composition Root が VContainer の LifetimeScope を構築・管理します。Root Scope はアプリケーション全体の寿命、Scene Scope はそれぞれのシーンの寿命を表します。Infrastructure は外部機構への接続を担う論理的な層であり、Root Scope と同義ではありません。

```mermaid
flowchart TB
    subgraph Root["Root Scope：起動中ずっと残る"]
        RLS["Composition Root"]
        I["Infrastructure：制作データ・設定・保存・音声・遷移"]
        RA["Result Application：確定結果の処理・一時保持"]
    end
    subgraph Start["Start Scene"]
        SLS["StartLifetimeScope"]
        S["Start"]
        SU["Settings UI"]
    end
    subgraph Game["Game Scene：1回の営業の寿命"]
        GLS["GameLifetimeScope"]
        G["Type I〜III・Session・Core"]
        GU["一時停止 UI・Settings UI"]
    end
    subgraph Result["Result Scene"]
        RSL["ResultLifetimeScope"]
        RP["Result Presentation"]
    end
    RLS -- 親 --> SLS
    RLS -- 親 --> GLS
    RLS -- 親 --> RSL
```

Root の LifetimeScope は VContainer の Project Root に指定し、起動時に1回だけ作る方針とします。

| Scope | 残る期間 | 登録する機能 |
|---|---|---|
| RootLifetimeScope | 起動中ずっと | 制作データ、設定・ハイスコア、音声、シーン遷移、Result Application の結果処理・一時保持 |
| StartLifetimeScope | タイトル画面にいる間 | Start、Settings UI |
| GameLifetimeScope | 1回の営業の間 | Session、Type I〜III、Core、一時停止 UI、Settings UI |
| ResultLifetimeScope | 結果画面にいる間 | Result Presentation、画面操作受付 |

#### 共有サービスと利用先

| Root の部品 | 主な利用側 |
|---|---|
| 制作データ | Type II（GameRules）、Type III（PresentationCatalog）、必要に応じて Start・Result・Settings の表示側 |
| 設定 | Type I（ホイール感度）、音声、Settings |
| ハイスコア | Start・Result（参照）、Result Application（更新要求）、Settings（確認付きリセット） |
| シーン遷移 | Start・Game・Result の UseCase |
| 音声 | 各機能の表示側 |
| Result Application | Type II から結果を受け取り、Result Presentation に引継ぎ結果を提供 |

制作データ（`balance.json`、`visuals.json`、`text.json`）は Infrastructure が読み込み、必要な契約を介して各機能に渡します。設定・記録は Infrastructure の保存機能、音声は Infrastructure の再生機能が担当します。Composition Root はそれらを登録・接続するだけです。

#### ルール

- 子の Scope は Root の共有サービスを Common Contracts または必要な Game Contracts のインターフェースとして Inject で受け取ります。具象実装を直接参照しません。
- Root の共有サービスは Scene 固有のインスタンスを保持しません。Composition Root が構築のために機能の Assembly を参照することとは区別します。
- Game 終了時は確定結果を Root 側の Result Application に値として引き渡し、Game Scope を破棄します。Result は Core や Game の View を保持しません。
- Result Application の記録更新要求は Result Scene の表示成功に依存させません。ハイスコアの保存自体は Infrastructure に任せます。
- Settings の画面と設定値の保持を分離します。Start と Game で同じ Settings UI を利用し、画面破棄後も設定値を保持します。

### 8.4 営業シーンの中の構成

Type I〜III・Session・Core は GameLifetimeScope を共有しますが、他の Type や Session の具象実装に直接依存しません。

```mermaid
flowchart LR
    subgraph Game
        T1["Type I"]
        SE["Session"]
        T2["Type II"]
        C["Core"]
        T3["Type III"]
    end
    T1 -->|書込契約| SE
    SE -->|取得契約・InputFrame| T2
    T1 -->|営業制御契約| T2
    T2 -->|通常更新・Pause・Resume| C
    C -->|公開状態・事象・結果| T2
    T2 -->|出力契約| T3
    T2 -->|結果伝達契約| RA["Result Application：Root Scope"]
```

図は実行・情報伝達の経路であり、具象型への直接参照を示しません。

| 登録領域（メソッド名は例） | 担当 | 登録するもの |
|---|---|---|
| RegisterSession | 統合担当 | Offline Session を書込契約と取得契約の両方として同じ実体に登録 |
| RegisterTypeI | 該当実装タスクの作業者 | 入力受付・営業制御要求 |
| RegisterTypeII | 該当実装タスクの作業者 | Driver・通常更新と営業制御・Core |
| RegisterTypeIII | 該当実装タスクの作業者・View担当 | 出力受信・View の Lifecycle・表示・演出 |
| RegisterSettingsUI | Settings View担当（担当確定までは統合担当が調整） | Start・Game で共通利用する設定画面 |

#### DI の登録・Inject に関するルール

- 各実装タスクの作業者は必要な登録処理を編集します。共有登録ファイルの変更は調整し、LifetimeScope の構築・接続は統合担当が管理します。
- 同じ Package の中では具象型を Inject してかまいません。Package をまたぐときは契約のインターフェースを介します。
- 他 Package の実装を `new`、static、`Find` などで取りに行きません。
- VContainer 標準の `.As<T>()` 等を使って実装を契約に接続します。入力の書込・取得契約は同じ Session 実体に解決されるようにします。
- InputFrame・WorldState・確定結果は引数・戻り値などで受け渡す値であり、DI コンテナに可変状態として登録しません。
- シーン内に1つだけ置く View の登録には `RegisterComponentInHierarchy<T>()` を使用できます。重複した型を登録しないこと、対象が解決できることを Unity 上で検証します。ゲーム中に生成・破棄する虫や落下物等は Type III が Prefab から生成・管理します。
- 購読や初期公開状態の配信が準備できる前に Driver を起動しません。終了時には Driver・入力の停止、必要な結果の引継ぎ、購読解除、非同期処理の取消、View の解放、時間制御の復元を行います。

---

## 9. AI（Claude Code / Codex）の使い方

- `AGENTS.md` は人と AI が共通で読む規約の入口です。各分野の正本に従って更新し、開発手順・運用は本書を正とします。
- `CLAUDE.md` には `AGENTS.md` を参照する指示だけを書きます。
- 口調などの個人的な設定は各自の `CLAUDE.local.md` に書きます。このファイルは gitignore します。
- AI は委任範囲内で、0.4 節の分担に沿った Issue の取得・実装、レビュー指摘への対応、依存関係に基づく統合順の決定、中間統合、人間が承認済みの PR の main への統合を自律的に行えます。承認と執行は 4.2 節に従い、main への直接 push は禁止します。操作には原則として git、GitHub CLI、REST API、GraphQL API を使います。
- ゲーム仕様は現行の要件定義、基本構造はアーキテクチャ2.0、本書は開発運用の正本とします。AGENTS.md にはこれらの正本と参照順序を記載し、矛盾があれば人間に確認します。
- AI の実装は取得・割り当て済みの Issue の範囲に限り、契約変更は 8.2 節に従います。統合作業は委任された範囲で行い、同じブランチに並行して書き込みません。競合は当該 PR の実装担当が解消し、再テストします。統合担当がマージ先を修正しても、他者の変更を無断で書き換えません。
- 独自 API や記法を検査のためだけに追加しません。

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

Unityが生成する.metaファイルおよびYAML形式のシリアライズデータを利用し、
アセット間の参照整合性を静的に検査する。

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

検査結果は以下の3種類に分類する。

| 結果 | 意味 | CIでの扱い |
|---|---|---|
| Valid | 参照先の存在を確認できた | 成功 |
| Invalid | 参照が破損していると確認できた | 失敗 |
| Unverifiable | 静的検査では参照先を確定できない | 警告 |

Unityの組み込みアセット、外部Package、インポート時に生成される
SubAsset等については、静的に解決できない参照が存在する。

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

購読解除にはR3が標準で提供する機能を利用し、
独自の購読管理APIは導入しない。

#### 実装規約

- Subscribeによって取得したIDisposableを放置しない。
- 購読の所有者を明確にする。
- CompositeDisposable、DisposableBag、AddTo等の標準的な機能を利用する。
- 購読の寿命を所有者のLifecycleと一致させる。
- 不要になった購読は解除する。
- Rootの寿命を持つ購読と、営業シーンの寿命を持つ購読を区別する。
- 営業シーンの再生成によって購読が重複しないようにする。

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

VContainerによって生成・管理されるPresenterについては、
適切なLifetimeを指定し、Scopeの破棄に伴ってDisposeされるようにする。

MonoBehaviourの破棄と購読の寿命が一致する場合は、
R3標準のAddTo(this)等を利用してもよい。

ただし、GameObjectの非表示・無効化と破棄は区別する。

#### 静的解析

UnityではIDisposableAnalyzers 4.0.4を使う。

https://github.com/DotNetAnalyzers/IDisposableAnalyzers

| 診断ID | 検査内容 |
|---|---|
| IDISP001 | 生成したIDisposableの破棄漏れ |
| IDISP002 | メンバが所有するIDisposableの破棄漏れ |
| IDISP003 | 再代入前の破棄漏れ |
| IDISP004 | 生成したIDisposableの戻り値の無視（Unityでは無効） |
| H26W001 | R3の購読の戻り値を受け取らない呼び出し |
| IDISP006 | IDisposableの実装不足 |

IDISP004はR3の `AddTo` でも誤検知するため、Unityでは `Assets/csc.rsp` で抑制する。
独自AnalyzerのH26W001は、R3名前空間以下で名前が `Subscribe` から始まり、`IDisposable` を返す呼び出しの戻り値を単独の文で捨てるとエラーにする。

独自Analyzerの導入によって、プロダクト側に独自の記法を要求しない。

#### 動作検証

以下については静的検査だけで完全に保証することが難しいため、
必要に応じて動作検証を行う。

- 購読の寿命が適切であること
- 営業終了時に購読が解除されること
- シーン遷移後に古い購読が残っていないこと
- 営業を繰り返した際に購読が重複しないこと

必要に応じてR3のObservableTrackerを利用する。

### 10.5 Package間の依存関係

asmdefを解析し、設計書で定めたPackage間の依存関係に
違反していないことを検査する。

#### 検査項目

- Type I・II・III・Session間の直接参照
- CoreからUnity・Contracts・他機能・許可されていない外部ライブラリへの依存
- Common ContractsからGame Contracts・Coreへの依存
- Game Contractsから許可されていないPackageへの依存
- Start・Game・Result・Settings間の具象実装の直接参照
- 各機能からInfrastructureの具象実装への直接参照
- Package間の循環依存
- アーキテクチャ2.0の3章・5.3で許可されていないAssembly参照

参照先は名前による指定とGUIDによる指定の双方を考慮する。

なお、asmdefによる参照制限だけでは、
同一Assembly内の特定の公開型やメソッドへのアクセスは制限できない。

Coreの状態変更権限については、C#標準のアクセス修飾子、
インターフェース、依存関係の設計等によって制限する。

### 10.6 シーン遷移および起動処理

シーン遷移後の起動失敗については、
静的検査と実際の動作検証を組み合わせる。

#### 静的検査

Unity標準のBuild Settings、Build Profile、
Sceneのシリアライズ情報等を利用して検査する。

- 遷移先シーンが存在すること
- 必要なシーンがビルド対象に登録されていること
- Scene内のアセット参照が破損していないこと
- asmdefの依存関係に違反していないこと

シーン遷移は設計書で定めたRootのシーン遷移機能を通じて行う。

検査のためだけに独自のシーン定義ファイル等を追加しない。

#### VContainerの検証

VContainerの登録および依存解決については、
VContainerが標準で提供する機能を利用する。

以下を検証対象とする。

- 必要な依存関係が登録されていること
- 循環依存が存在しないこと
- 必要なViewが解決できること
- RootLifetimeScopeと各SceneのLifetimeScopeが正しく構築されること
- 同一インスタンスを共有すべきインターフェースが、同一インスタンスに解決されること
- LifetimeScopeの破棄時に、管理対象のリソースが適切に解放されること

コンテナを構築するだけでなく、
実際に必要となるEntryPointやサービスの依存解決まで行う。

VContainerの依存解決アルゴリズムを独自の静的解析器として再実装しない。

#### PlayModeテスト

最低限、以下のシーン遷移を検証する。

```mermaid
flowchart LR
    S1["Start"] --> G1["Game"]
    G1 --> R1["Result"]
    R1 --> S2["Start"]
    S2 --> G2["Game"]
```

以下を確認する。

- 各シーンが正常に起動する。
- 初期化処理において例外が発生しない。
- Coreが正常に進行する。
- 必要なViewが生成・更新される。
- RootLifetimeScopeが重複して生成されない。
- 営業終了時にFixedTickDriverが停止する。
- 前回の営業に関する購読や非同期処理が残存しない。
- 2回目の営業でも初回と同様に動作する。
- 一時停止中に最新の State が更新されても Core は進行せず、再開時に最新 State のみが適用され、古い Delta・Edge は適用されない。
- 一時停止メニューは操作でき、Game Scene 退出時に timeScale 等が復元される。
- Game Scope 破棄後も Result Scene から確定結果を取得でき、保存と表示が独立している。
- 途中退出（Game → Start）でも旧 Scope のリソースが解放される。

### 10.7 CIの構成

CIを、Unityを必要としない検査と、
Unityを必要とする統合検査に分ける。

#### Unityを必要としない検査

実装リポジトリの中間・最終 PR で実行する。Core は変更パスにかかわらず、各 PR で登録済みのテストを全件実行する。D11 で設計したケースは、各機能の実装 PR でテストコードを追加した時点から実行対象になる。base 変更や統合後に以前の検査が新しい組み合わせを検証していない場合は、影響範囲の検査を再実行する。レビューとマージの条件は 4.2 節に従う。

- Core・制作データ・独自Analyzerのテスト（dotnet test）
- 制作データの検証（ContentTool の validate）
- C#の静的解析
- GUID・meta・YAMLの参照整合性検査
- asmdefの依存関係検査
- シーンファイルおよびビルド対象への登録検査

C#の静的解析については、Coreだけでなく、
必要な参照Assemblyを解決できる範囲でType I・II・III等も対象とする。

Unity以外の環境で解析できないコードについては、
Unity側のコンパイル・静的解析によって検証する。

#### Unityを必要とする統合検査

CIの実行環境、ライセンス、実行時間等を考慮して、
実行頻度を決定する。

- Unity上でのコンパイル
- EditModeテスト
- PlayModeテスト
- Prefab・Sceneの参照検査
- VContainerの依存解決
- シーン遷移およびLifecycleの検証

自動化が困難な場合は、担当者による動作確認および
定期的な統合ビルドによって代替する。

人間が Unity 上で営業シーンの状態・挙動を確認できる環境を維持する。具体的な確認方法・頻度は開発開始時に調整する（旧文書12章の意図を反映）。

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

独自実装は、検査基盤としてプロダクトから分離する。

検査スクリプトや独自Analyzerのために、
ゲーム本体のコードが独自の構文やAPIに依存してはならない。

### 10.9 導入の優先順位

開発期間が限られていることから、すべての検査を
開発開始前に実装する必要はない。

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

P0を優先して導入し、それ以外は開発状況に応じて追加する。

検査基盤自体の開発が、ゲーム本体の開発を阻害してはならない。
    
---

## 11. 営業の進行制御とResultの実装上の要点

基本アーキテクチャの正本はアーキテクチャ設計書2.0の6〜12章とする。本章は開発担当間の接続・検証に必要な事項だけをまとめる。

### 11.1 停止・再開（A-10・A-11）

| 領域 | 役割 |
|---|---|
| Type I | 通常入力と Pause・Resume 要求の受付。停止中も State の観測を続ける。 |
| Session | State の最新値の保持。停止前の未消費 Delta・Edge と停止中の Delta・Edge を破棄する。 |
| Type II | Core の通常更新と営業制御要求を直列化し、Core の確定状態を配信する。 |
| Core | Running・Paused・Finished とゲーム内時間を管理する。 |
| Type III | Core の確定状態に追従して、ゲーム演出を停止・再開し、必要なメニューを表示する。 |

一時停止中も Pause・Resume 等の制御要求は通常 Tick とは別経路で処理可能にする。再開時は Session の最新 State を最初の InputFrame に反映し、停止時間分の Tick をまとめて実行しない。

Unity・DOTween 等の標準機能を用いる。timeScale を用いる場合、変更箇所を一箇所に限定し、メニュー等には必要に応じて UnscaledTime を使用する。Game Scene から退出する際には時間制御を復元する。音声・非同期処理等の具体的な停止対象は詳細設計で決める。

### 11.2 営業終了・結果引継ぎ（A-12・A-13に基づく採用案）

```mermaid
sequenceDiagram
    participant C as Core
    participant T as Type II
    participant R as Result Application (Root Scope)
    participant I as Infrastructure
    participant V as Result Presentation (Result Scope)
    C-->>T: Finished・確定結果
    Note over T: 通常Tickを停止
    T->>R: 契約を介して結果引継ぎ
    R->>R: 不変な結果を一時保持
    R->>I: ハイスコア更新要求
    I-->>R: 保存結果または失敗
    R->>I: Result Sceneへの遷移要求
    Note over T,I: Game Scopeを終了・破棄
    I->>V: Result Sceneを構築
    V->>R: 結果の取得
    R-->>V: 確定結果・保存結果
```

Result の Application と Presentation の寿命を区別し、確定結果は値として渡す。Game 側のインスタンスを Root に保持しない。保存の失敗によって確定結果を失わず、表示処理の成功を保存の前提にしない。重複通知や保存・遷移失敗時の具体的な契約は詳細設計で決める。

今回の必須画面遷移は Start → Game → Result → Start であり、途中退出は Game → Start とする。Result からの直接再プレイはアーキテクチャ上の拡張候補であり、現行要件の必須機能には含めない。

### 11.3 担当間の確認事項

- Start・Game・Result・Settings のScene／View／Prefab担当、および各Sceneの登録・統合担当を明示する。その他の実装はD01のPull型方針に従う。
- Start・Result・Settings の具体的な UI・クラス、設定通知と保存タイミングを別途確定する。
- 結果伝達、デバイス切断・再接続、シーン遷移・停止再開の境界条件を契約およびテストに反映する。
- 最新の要件定義とアーキテクチャ2.0に従い、旧案に由来する不要な Package・Scene・機能を実装しない。
