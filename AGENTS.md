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
- チュートリアル・練習モードは今回実装しない（spec.md 15）。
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

## git

- main に直接 push しない。
- ブランチ名は `traQID/内容`。1日以内にマージできる大きさにする。
- PR は squash merge。タイトルとコミットメッセージは日本語、1行目は50字程度の要約。
- 契約（Contracts と、Core が公開する型）の名前変更・削除・意味の変更は、PR タイトルに【契約変更】を付ける。追加は自由。
- `ProjectSettings/`、`InputSystem_Actions.inputactions`、`GameLifetimeScope` のコードは統合担当の承認なしに変更しない。
- シーン・プレハブを編集する前に、team-development.md 6.1（シーン所有者、シーンに直接置くもの、インスタンスで上書きしてよい値）を読む。AI には、頼んだ人に当てはまる決まりを当てはめる。
- `Assets/_Sandbox/` のアセットを、コミットするアセットから参照しない。
- DOTween（`Assets/Plugins/Demigiant/`）は公式配布物のまま置いている。ライセンス上、改変しない。

### PR のレビューとマージ

- 素材だけの PR を含むすべての PR で、マージ前に**実装担当者以外の班員1人以上が最新の変更内容を確認し、GitHub 上で Approve すること**を必須とする。AI に実装を依頼した班員も実装担当者に含める。
- AI の操作は依頼者本人の操作として扱う。AI は独自に承認を判断しない。承認操作は、確認・承認した実装担当者以外の班員本人から直接依頼された場合だけ代行する。実装担当者は AI でセルフレビューできるが、本人も AI も自己承認しない。
- 第三者の Approve が上記の条件を満たした後は、承認した班員または実装担当者が自分の AI にマージを明示的に依頼できる。Approve だけでマージの依頼とみなさない。実装担当者の AI が他の班員に代わって Approve を付けることは禁止する。
- コメントの「LGTM」、traQ での意思表示、AI のレビューだけではマージしない。一括承認でも対象を明示し、各 PR に Approve を記録する。
- 操作前に PR ごとに依頼者と依頼内容を確認する。Ruleset の設定にかかわらず、マージ前に GitHub のレビュー履歴で有効な Approve の承認者、承認対象、最新の差分を照合する。内容が変わった PR は再度 Approve を受ける。確認できない PR は操作しない。
- `main` は PR 経由で変更し、共通 CI 4 項目（Core テスト、静的検査、制作データ検証、Analyzer）の通過を確認する。強制 push と削除は禁止する。
- マージ前に最新の変更で `dotnet test` が通り、修正必須の指摘が解消されていることを確認する。契約変更時の承認など、ほかのマージ条件もすべて守る（`docs/team-development.md` 4.2 節・8.2 節）。
