# 開発基盤の確認項目

[テスト一覧](README.md)

各基盤Issueの完了条件です。B03で契約と公開型を用意し、B10でスタブを使って一周します。B09で実際のシーン遷移を回帰テストします。

## B01　Unityプロジェクトと3シーンの骨格を用意する

担当Issue　[#16](https://github.com/traP-jp/h26w_07/issues/16)

- 新規チェックアウトからコンパイルでき、登録した3シーンを開ける。
- Common ContractsとGame Contractsが別Assemblyになり、CoreがUnityに依存しない。
- 入力アクションとSorting Layerをチームで確認できる。

## B02　Coreテストと静的検査を全PRで実行する

担当Issue　[#17](https://github.com/traP-jp/h26w_07/issues/17)

- 変更パスを問わず、各PRでdotnet test、GUID・meta、asmdef依存、シーン存在・登録の検査が走る。
- 正常な変更が通り、不整合を含むテスト例では該当箇所を特定できる。
- 改行・除外設定、UnityYAMLMergeの手順、AGENTS.md・CLAUDE.mdと現行文書の参照先が揃う。

## B03　Contracts・Core公開型を実装する

担当Issue　[#18](https://github.com/traP-jp/h26w_07/issues/18)

- 各パッケージがD02〜D05で合意した契約・Core公開型を既存のasmdefから参照でき、スタブなしでコンパイルが通る。
- Coreの公開状態・結果から内部の可変状態を変更できず、`GameResult` の生成はCore内部に限られる。
- CoreはUnity・Contractsに依存せず、CommonはGame・Coreに依存しない。`Tools/check_asmdef.py` が通る。

## B04　Giteaへのバックアップと復旧手順を検証する

担当Issue　[#19](https://github.com/traP-jp/h26w_07/issues/19)

- 全履歴を取得して転送を直列化し、検証用ブランチの更新がGiteaに届く。
- mainの履歴が分岐した場合に強制上書きせず、GitHub側のブランチ削除も転送しないことを確認する。
- 転送失敗時の再実行、障害中の連絡、復旧後の差分をPRで戻す手順を共有する。

## B05　制作データを編集するUnity Editorツールを整備する

担当Issue　[#22](https://github.com/traP-jp/h26w_07/issues/22)

- 移動可能範囲を線で、鍋・火の初期位置と受け渡し口を点とラベルで表示する。Gameシーンの `StageLayout` を選択中だけ配置ハンドルを出し、共通の `portShape` はInspectorか、Sceneビューの判定輪郭の上のつまみで編集する。1つの口で変えると全口に反映する。
- ハンドルの位置を論理座標に逆投影し、調理台の範囲に収めて0.01単位に丸める。配置の不備は `LayoutRule.FindProblems` の結果をInspectorに表示する。
- 配置の変更はUnityのUndoで戻せる。シーンの保存・再読込後に値が一致し、配置だけを編集した場合はJSONに差分が出ない。
- 調理台の四隅と作画の基準点、Contentウィンドウで編集するJSONは、未保存の変更を一覧で確認して保存・取り消しできる。
- 重複する調整ウィンドウを整理し、Editor用アセンブリの追加とNewtonsoftの明示的な導入を統合担当と相談する。合意した構成と操作手順を `docs/content-editor.md` に記す。

## B06　制作データのJSON Schema生成とCI検証を整備する

担当Issue　[#23](https://github.com/traP-jp/h26w_07/issues/23)

- 同じDTOから `balance.json`・`visuals.json`・`text.json` 用のSchemaを再生成できる。生成手順と差分の確認方法を記録する。
- 正常例と、ID重複・不正参照・範囲外の値を含む異常例で検証する。失敗時に対象ファイル、項目、原因が分かり、素材未納とデータ不整合を区別できる。
- 統合担当とCIへの追加方法、Newtonsoftの扱い、仕様書16章・18章との相違点を確認し、合意した検証をローカルとCIで再現できるようにする。

## B07　IDisposableAnalyzersを導入し購読の解除漏れを検出する

担当Issue　[#29](https://github.com/traP-jp/h26w_07/issues/29)

- 版を固定した IDisposableAnalyzers（4.0.4。4.0.5 以降は Unity 6.3 の Roslyn 4.3 で読み込めない）が入り、DOTween やパッケージのコードには警告が出ない。
- 試しのコードで、IDISP001・003・006 が警告になり、IDISP004 は `Assets/csc.rsp` で止まることを確かめ、結果を PR に書く。
- H26W001 で、購読の戻り値を捨てるとエラーになり、`AddTo`・`_ =`・代入・return・引数渡し・using では出ないことを、dotnet test と Unity の両方で確かめる。
- Unity の CI（B08）のコンパイルでも、同じ警告とエラーが出ることを確かめる。

## B08　game-ciでUnityのコンパイルとテストをCIで実行する

担当Issue　[#30](https://github.com/traP-jp/h26w_07/issues/30)

- 3つのきっかけ（main への push・手動実行・`unity-ci` ラベル）でワークフローが動き、正常な変更では成功する。git で入れる UPM パッケージと NuGetForUnity の依存が、新しい環境でも解決される。
- マージしない検証用のブランチで、コンパイルエラー・EditMode の失敗・シーンの起動時の例外がそれぞれ失敗になり、ログから該当のテストが分かる。その実行へのリンクを PR に書く。
- 手動実行で Windows 版を成果物として取得でき、起動できる。
- 仮のテストには、差し替えるときの条件をコメントで書く。実行のきっかけ・テストの置き場所・ライセンスと Secrets の扱いを、正本のチーム開発の補足に「CI」の節として足す。

[手動ビルドの成果物](https://github.com/traP-jp/h26w_07/actions/runs/48841462772)（`03a8440`）は2026年12月12日にWindowsで起動し、Unity 6000.3.18f1の初期化とプロセスの応答を確認しました。実行手順はチーム開発の補足「10. CI」を参照してください。

## B09　シーン遷移のPlayModeテストを本物の遷移で整備する

担当Issue　[#31](https://github.com/traP-jp/h26w_07/issues/31)

- Root のシーン遷移の仕組みを通して Start → Game → Result → Start → Game をたどる。`SceneManager` を直接呼ぶ仮の処理はなくなる。
- 次のうち D11 で合意した項目をテストにする。
  - 各シーンが例外なく起動する
  - RootLifetimeScope が1つだけである
  - 営業終了時に FixedTickDriver が止まる
  - 2回目の営業も初回と同じように動く
  - Game Scope を破棄したあとも、Result Scene から確定結果を取れる
  - 途中で退出（Game → Start）したときに、古い Scope の購読と非同期処理が残らない
  - 一時停止中は Core が進まず、再開したときに最新の State だけが適用される
- マージしない検証用のブランチで、わざと入れた不具合（Driver を止め忘れる、購読を解除し忘れる、など）が失敗として検出されることを確かめる。

## B10　スタブとComposition Rootを配線し、3シーンを一周させる

担当Issue　[#82](https://github.com/traP-jp/h26w_07/issues/82)　先行Issue　[B03 #18](https://github.com/traP-jp/h26w_07/issues/18)

- ダミー入力から状態配信と結果通知までが通り、Start → Game → Result → Startを往復できる。
- Gameを破棄してもRootのResult Applicationから不変の結果を取得でき、Rootに旧Gameの参照が残らない。
- 途中退出・再入場でもRootは一つで、旧購読やDriverが重複しない。

## B11　Windows・Mac向けビルドモジュールの導入を確認する

担当Issue　[#87](https://github.com/traP-jp/h26w_07/issues/87)　分割元　[B01 #16](https://github.com/traP-jp/h26w_07/issues/16)

ビルド担当のMacでUnity 6000.3.18f1の環境を確認する。B03の着手条件には含めない。

- Windows Build Support (Mono) が導入済みである。
- Mac Build Support (Mono) が導入済みである。
- 確認日、Unityのバージョン、両モジュールの確認結果をIssueに記録する。

## B16　料理・工程の追加・削除とスロットの補完を3ファイルまとめて行う

担当Issue　[#223](https://github.com/traP-jp/h26w_07/issues/223)　分割元　[B05 #22](https://github.com/traP-jp/h26w_07/issues/22)・[B06 #23](https://github.com/traP-jp/h26w_07/issues/23)

- `fix` は足りないスロット（`image: null`）と文言だけを補い、すでにある値・並び・割り当てた画像を変えない。2回続けて実行しても、ファイルは変わらない。
- `prune` は使われなくなったスロットと文言だけを消し、画像のファイルは残す。不足と余剰が混在するときは、片方だけの操作では保存せず、`fix-and-prune` で両方を直せる。
- 料理と工程の追加・削除・ID の変更が、3つのファイルを一度に書き換える。ID の変更では、割り当てた画像・文言・抽選の重みを引き継ぐ。
- どの操作も、明示的に実行したときだけ書き込む。途中で失敗したとき、外部から書き換えられたとき、ほかの処理がロックを持っているときは、3つのファイルを元のバイト列のまま保つ。変更が0件の保存もロックと再照合を通る。
- 操作のあとのデータで `validate` がエラー0件になる。
- 調整ウィンドウにつなぐときは、料理の操作でも W39-04・W39-05 の確認をやり直す。
