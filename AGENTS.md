# AGENTS.md

26冬ハッカソン07班（2人協力型料理ゲーム、Unity 6000.3.18f1 / URP 2D）のチーム共通規約。人間と AI の双方が従う。

## 正典

- 正本は fken57/h26w_07_docs_with_ai。`docs/` はその写しで、中身を書き換えない（`docs/README.md`）。分野ごとに次を正とする。
  - ゲームの実装範囲・ルール: `docs/spec.md`（仕様書）
  - 機能分割・依存関係・状態管理・Lifecycle: `docs/architecture.md`（アーキテクチャ設計書 2.0）
  - 開発手順・運用: `docs/team-development.md`。このリポジトリでの具体形は `docs/team-development-supplement.md`
  - 画像の納品仕様: `docs/graphics-order.md`（グラフィック発注書）
  - 制作データの形・Editor のツール・当たり判定と配置: `docs/content-editor.md`（制作データ管理設計書）
  - 自作コントローラの機器側の仕様: `docs/controller.md`（コントローラ定義書）
- 文書どうし、または文書と指示が食い違うときは、独断で仕様を変えずに人間に確認する。
- 用語は `GLOSSARY.md` に合わせる。
- 未決の設計は、継ぎ目（Contracts）を含めて GitHub の Design の Issue（D01〜）で合意してから実装する。
- チュートリアル・練習モードは v1.0 では実装しない（spec.md 15.1）。v1.1 の練習は spec.md 15.2 と `docs/design/tutorial/` に従う。
- 実装前に、触る Package の節を architecture.md で確認する（Game の内部: 5〜8、Result: 9、Settings: 10、Scene と Scope: 12、状態の正本: 13）。

## アーキテクチャの規則

- Core（`Assets/Program/Game/Core/`）はゲーム世界と営業状態の唯一の正本。Unity・R3・VContainer・通信・実時間に依存しない（asmdef は `noEngineReferences: true`）。
- Core の状態を変更するのは Type II だけ。通常の入力イベントから Core を直接実行しない。
- Package 間は Contracts のインターフェースだけで受け渡す。許可された asmdef 参照は `docs/team-development-supplement.md` 5.7 の表のとおり。参照を足すときは表と architecture.md 3.2・5.3 を確認する。
- Type I・II・III・Session は互いに参照しない。Start・Result・Settings も互いに参照しない。
- Contracts.Common は Contracts.Game と Core を参照しない。Infrastructure（共通サービス）は Game に依存しない。
- Flow のような新しい Package を作らない。独自の DSL・ラッパー・Lifecycle 基盤を作らない（architecture.md 1）。
- 依存は VContainer のコンストラクタ Inject で受け取る。`new`・static・`Find` で他 Package の実装を取りに行かない。Edit モードの Editor のツールだけは、開いているシーンの部品を `FindObjectsByType` で集めてよい（content-editor.md 13.1）。
- R3 の購読は所有者の寿命に合わせて必ず破棄する（`AddTo`、`CompositeDisposable`）。

## コード

- 名前空間はアセンブリ名と同じにする（`Hackathon26Win07.<Package>`。例: `Hackathon26Win07.Game.TypeII`）。
- C# は 9.0。`record struct`、file-scoped namespace、global using など C# 10 以降の書き方は使わない。`record`・`init` を使うなら `IsExternalInit` の定義が要る。
- Core の変更には `Tests/` のテストを付け、`dotnet test` が通ることを確認する。

## ブランチと Issue

- ブランチ名は `traQID/内容` とし、保全用の `release/v0.9` と `release/v1.0` は例外とする。PR タイトルとコミットメッセージは日本語で1行目は50字程度の要約とする。小さな単位で作り、先行実装と固有変更を区別する。
- 論理的な依存関係は GitHub の公式 Dependencies を正とする。Git の親子関係や Projects の進捗で代用しない。先行実装を利用でき、公開契約が安定し、承認済みの担当範囲なら、先行 PR が main に入る前から Stacked PR で並行開発できる。
- 実装開始・中間統合・完了を区別する。Issue の完了条件と必要な先行統合を確認し、main への反映が必要な Issue を中間統合だけで閉じない。
- 原則は通常の Merge Commit とし、祖先関係を残す。Squash Merge・Rebase Merge などの例外には理由、影響、後続への対処を記録し、統合担当の明示承認を得る。履歴の書き換えや強制 push を独断で行わない。後続が利用中のブランチは削除しない。
- 先行 PR を比較先にしただけではそこにマージしない。複数の先行変更は必要に応じて比較・検証用ブランチで合わせる。先行統合後は合意した順に base を移し、merge-base、固有差分、実際の統合結果を照合する。旧 Squash 分の再混入を防ぐ。競合は当該 PR の実装担当が解消し再テストする。
- PR に Issue、目的、担当、比較先と理由、先行変更、固有差分、Dependencies、main までの順序、禁止事項、テスト・セルフレビュー結果、独立審査と承認の時点を明記する。

### 変更範囲と権限

- Contracts と Core 公開型の名前・意味・必須項目の変更、削除や既存実装を壊す追加には【契約変更】を付け、統合担当と影響を受ける担当の承認を得て traQ で知らせる（8.2 節）。互換性を保つ追加は可能。
- 他者の作業を無断で変更しない。仕様・契約・担当範囲や共有設定の変更に必要な承認は中間統合でも必要。`ProjectSettings/`、`InputSystem_Actions.inputactions`、`GameLifetimeScope` のコードは統合担当の承認なしに変更しない。
- シーン・プレハブの編集前に team-development.md 6.1 を読む。シーン所有者の範囲を守る。コミット対象から `Assets/_Sandbox/` を参照しない。DOTween（`Assets/Plugins/Demigiant/`）は公式配布物のまま改変しない。

### PR の審査とマージ（team-development.md 0.4・4.2・9・10）

- 共通条件は、作業権限、妥当な目的・統合先、セルフレビュー、必要な CI とテストの成功、阻害指摘の解消、依存・統合順序・単独禁止・同時統合・凍結・保護条件の充足。Draft と競合中の PR は保留する。共通 CI は Core の dotnet test、静的検査、制作データ検証、Analyzer の4項目。
- **危険度と独立審査**　実装側の AI が実際の影響から区分と理由を PR に明記し、独立した AI が全 PR をレビューして区分も再判定する。不明・不一致は A とし、差分変更時は再判定する。人間は判定を変更できる。
- **中間統合**　A（重大）は契約・Core・DI・入力・保存・シーン遷移・共有設定・フォント基盤などに影響する変更で、人間の有効な GitHub Approve が必要。B（通常）は影響の限られた局所修正、素材・数値・文言・配置の調整、テスト追加などで、個別指定がなければ人間の Approve は不要。どちらも共通条件・個別承認・区分ごとの条件を満たせば委任された AI がマージできる。
- **調整と試遊**　fken57 が調整用統合ブランチを管理する。ローカル試行ごとの PR は不要。main への反映は、必要な統合試験・試遊・実機確認を済ませ、未解決の S0・S1 がなく、回帰を評価し、S2 以下の既知の指摘を記録した段階で判断する。
- **main への最終統合**　素材だけの PR も対象とする。設計正本と開発規約に適合し、中間統合・競合解消を含む全差分について独立した品質審査と、実装担当者以外の班員1人以上による有効な GitHub Approve を必須とする。取り込まれた実装の担当者と AI に実装を依頼した人も実装担当者に含む。LGTM、AI レビュー、中間 PR での承認だけでは足りない。
- AI は最終 PR ごとに承認資格を照合する。管理だけなら実装担当に含めず、実質的な競合解消をした人は実装担当に含める。PR 作成者は自己承認できない。有資格者がいれば一括統合でき、いなければ独立して成立する単位に分け、各 PR の全差分と統合結果を再検証する。分割不能なら事前に有資格者を確保する。形式的な分割で承認を回避しない。
- 承認は資格のある班員本人が差分全体を確認して判断する。本人がリポジトリ・PR・比較先・head SHA を特定して全差分の承認と登録の委任を明示した場合に限り、AI は [4.2 節](docs/team-development.md) に従い Approve の登録だけを代行できる。画面など一部の確認だけでは登録しない。
- 代理登録の直前に PR ごとに依頼者と認証アカウントの一致、承認資格、比較先、head SHA、差分、既存の承認を照合する。不明点や対象の変更があれば登録しない。対象コミットを指定し、レビュー本文に承認者・対象 SHA・AI による代理登録を明記する。失効した承認は復活させず、本人の再審査と新たな依頼を受ける。
- 自己承認、保護の回避、main への直接 push・強制 push・削除は禁止。マージ操作は承認とは別に委任を受け、条件を満たす場合に AI が実行できる。
- 直前に head・base のブランチと SHA、承認対象・現在の差分、CI、指摘、依存関係を照合し、確認した head SHA を指定する。差分変更時は再審査・再承認を受ける。不変部分の検証記録を活用し、新規変更、競合解消、統合で影響が変わる箇所を再検証する。後続 PR を再評価する。

### 版の確定と保全

- [開発規約 0.4 節の D21](docs/team-development.md) に従い、版の確定は fken57 が判断する。v0.9 確定後から v1.0 までアーキテクチャを凍結する。重大な阻害要因を既存構成で解決できない場合のみ、人間の明示承認を得て最小限の変更、正本同期、回帰試験、独立審査を行う。
- v0.9 と v1.0 は各タグと同じ SHA に保全用ブランチを作る。復旧手順と成果物を保存し、確定したタグ・保全用ブランチ・成果物は変更しない。RC ごとの結果は #219 に集約し、正式版には検証済み候補のコミットと成果物をそのまま使う。
