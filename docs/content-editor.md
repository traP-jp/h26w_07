# 26冬ハッカソン07班 制作データ管理設計書

26冬ハッカソン07班。この文書は、ほかの文書が決めていない次の3つを補う。

- 制作データ: 制作中に後から編集・追加するデータ（ゲームの数値、画像、文章）の形
- Unity Editor のツール: 制作データを人が画面を見ながら編集するためのツール
- 当たり判定と調理台の上の配置: 判定形状と移動可能範囲・初期位置・受け渡し口の置き場所。斜めに見下ろす画面と、論理座標（調理台を真上から見た座標）での判定との対応

前半（1〜6章）で、何をしようとしたかと全体の仕組みを述べる。後半（7〜17章）に、コードを書くのに要る形・式・定数・Editor の動作を書く。後半は、AI がこの文書だけを読んで同じ動作のコードを書ける細かさで書く。

方式はデモのプロジェクト（以下、モック）で動かして確かめた。本制作ではこの方針に沿って実リポジトリ（traP-jp/h26w_07）にコードを書く。数値はすべて形を示すための仮の値で、実際の値は調整で決める。

# 前半 概要

## 1. ほかの文書との関係

| 文書 | 書いてあること | この文書が補うこと |
|---|---|---|
| 仕様書（要件定義） | 料理・工程・適温・妨害などのルール。値をコードの外のデータで編集できるようにすること | データのファイルの形、編集のしかた、検証 |
| グラフィック発注書 | 3840×2160 のキャンバス、台形の調理台、発注する絵の一覧 | 絵を画面に置くときの投影、画像ごとの表示の数値、ダミー |
| アーキテクチャ設計書 2.0 | Core・Type I〜III・Contracts の分け方、決定性 | 判定を Core のどこでどう計算するか |
| 契約（Design の Issue D05・D09） | `GameRules`、`IGameRulesProvider`、`PresentationCatalog` | ルールと表示定義の元になるファイルと変換 |
| チーム開発の決定事項 | 制作データの置き場所と `Resources.Load` で読むこと（5.2）、asmdef（5.7）、シーンとプレハブの決まり（6）、CI | Editor のツールの置き場所、検証のコマンド、テスト |
| 実リポジトリの `AGENTS.md` | AI の作業の決まり（`new`・static・`Find` で実装を手に入れない、など） | Editor のツールでの例外、AI が制作データを編集する手順 |

食い違うときは上の文書を優先し、食い違いは「5. 議題」に挙げる。

## 2. 目的

ほかの文書は「値をコードの外のデータで編集できるようにする」と決めているが、データの形と、人がどう編集するかは決めていない。この文書とモックで、次のことができる形を決める。

1. 画像を頻繁に差し替えられる。まだ描かれていない画像の代わりにダミーを表示し、何の画像が足りないかが画面で分かる。
2. 値を変える場所が1つに決まっていて、どこを変えると何が変わるかが分かる。
3. 人は Unity Editor の上で、画像を見ながら判定の大きさや配置を直せる。AI はファイルを直接編集でき、編集のあとで誤りがないことを機械的に確かめられる。
4. 別の人が別の値を直しても、git で衝突しにくい。
5. 当たり判定・配置・画像の見え方を、ゲームを動かさずに確かめられる。
6. うっかり触った値や一時的にずらした値が、気づかないうちに保存されない。

## 3. 全体の仕組み

```mermaid
flowchart LR
  H["人（Unity Editor）"] -->|"Content ウィンドウ・Scene ビューのハンドル"| J
  A["AI"] -->|"ファイルを直接編集"| J
  J["JSON（balance・visuals・text）と art/"] -->|"検証（dotnet・Editor）"| V["検証の結果"]
  J -->|"JSONは起動時に1回、画像は必要時に読む"| IC["Infrastructure.Content"]
  IC -->|"IGameRulesProvider"| T2["Type II → Core（判定と配置）"]
  IC -->|"PresentationCatalog"| T3["Type III（EntityView に描く）"]
  IC -->|"ISpriteResolver・IUiTextReader"| T3
  IC -->|"ISpriteResolver・IUiTextReader"| ST["Start"]
  IC -->|"IUiTextReader"| SE["Settings"]
  S["Game のシーン（鍋・火の判定形状、StageLayout）と虫・落下物のプレハブ"] -->|"営業開始時に読む"| T2
```

- 制作データは JSON のファイルに書き、ゲームも Editor のツールもそれを読む。ScriptableObject は使わない。
- ゲームは起動時にJSONを一度だけ読む。データを変えたら再生し直す。
- Edit モードでは、Editor のコードが JSON を直接読み、プレビューを描く。JSON を保存すると、プレビューはその場で変わる。
- 当たり判定は Core が論理座標で計算する。ワールド座標は表示のためだけに、調理台の四隅から作る投影で求める。
- 判定形状と調理台の上の配置（移動可能範囲・初期位置・受け渡し口）は JSON に置かない。鍋と火の判定形状は Game のシーンのオブジェクトに、虫と落下物の判定形状はプレハブに、配置と受け渡し口の形はシーンの `StageLayout` に置く。営業開始時に Type II がこれらを読んで Core に渡す。

## 4. 主な決定

| 決定 | 理由 |
|---|---|
| 制作データを JSON の3ファイル（`balance.json`・`visuals.json`・`text.json`）と画像のフォルダに分ける | 編集のしかたが違うものを分けるため。数値はほかの数値と比べて、画像は見た目で、文章はほかの文章と比べて直す |
| 値を `core`（ゲームの結果を変える値）と `presentation`（表示だけに効く値）に分ける | `core` は `GameRules` として Core に渡し、Core の決定性の対象になる |
| ファイルの形は C# の型（DTO）で決め、JSON Schema は DTO から作る | 形を書く場所を1つにするため。Schema は VS Code の入力補完に使う |
| 整形を1通りに決め、1行に値を1つ書く | 別の人が別の値を直したものを、git が自動でマージできるようにするため |
| 判定形状は部品（`HitShapeAuthoring`）に持たせる。鍋と火は Game のシーンのオブジェクトに、虫と落下物はプレハブに付ける | 鍋と火は Game のシーンに1つずつしか無く、虫と落下物はプレハブから作るため。画像と同じ場所で、Unity の Undo と保存がそのまま使える |
| 調理台の上の配置（移動可能範囲・初期位置・受け渡し口とその判定形状）は Game のシーンの部品（`StageLayout`）に持つ | Game のシーンは原則としてシーン所有者だけが編集するので、コンフリクトが起きにくい。Unity の Undo と保存がそのまま使える |
| 判定は Unity の物理を使わず、Core が論理座標で計算する | 決定性を保つため。ワールド座標は斜めの投影で、奥行きの方向が縮んでいる |
| 画像と判定輪郭に、四隅から決まる同じ遠近の歪みをかける | 調理台の左右の端や奥で、絵と判定の見え方がずれないようにするため |
| JSON に書き戻す編集（四隅のハンドル・Content ウィンドウ）は、すぐには保存しない | 一時的にずらした値が保存されないようにするため。変更の一覧を確かめてから、1件ずつかまとめて保存する |
| シーンは原則としてシーン所有者だけが編集し、1つのシーンでしか使わない物はシーンに直接置く（チーム開発の決定事項 6.1） | シーンのファイルのコンフリクトを避けるため。プレハブを通して間接的にシーンを変える手間をなくす |

## 5. 議題

まだ決まっていないこと。決める人と案を添える。

| # | 議題 | 決める人 | 案 |
|---|---|---|---|
| 1 | Editor のツールを置くアセンブリ | 統合担当 | 決定。Editor 専用の asmdef を1つ、`Hackathon26Win07.EditorTools`（`Assets/Program/EditorTools/`、Editor プラットフォームのみ）として置く。CompositionRoot と同じく、すべての自作アセンブリを参照してよい。実行時のアセンブリからは参照せず、ビルドにも入らないので、実行時の依存の向き（アーキテクチャ設計書 2.0 3.2）は変わらない。Infrastructure の下に置かないので、「Infrastructure は Game に依存しない」とも食い違わない |
| 2 | Newtonsoft Json の導入 | 統合担当 | 決定。`com.unity.nuget.newtonsoft-json`（3.2.2）を `Packages/manifest.json` に直接書いた（[W38 #108](https://github.com/traP-jp/h26w_07/pull/108)）。実行時の `Infrastructure.Content` も Editor のツールも、このパッケージを使う |
| 3 | CI への追加 | 統合担当 | `ci.yml` に、`Tests/Content.Tests` の `dotnet test` と、制作データの検証のコマンドを足す |
| 4 | 表示用データの契約の置き場所 | 統合担当・該当 Issue の作業者 | 決定（[D05](design/D05_制作データ取得契約.md)）。Unity に依存しない `PresentationCatalog` を `Contracts.Game` に置き、実行時のSprite取得とダミー生成は [D04](design/D04_共通サービス契約.md) の共通契約を通じて Infrastructure.Content が行う |
| 5 | モードごとの違いの持ち方 | 該当 Issue の作業者 | 保留。チュートリアル・練習モードは実装しない（仕様書 15）ので、いまのモードは通常営業だけ。モードが増えたら、`IGameRulesProvider.GetRules(GameMode)` の中でコードで違いを決め、値を調整したくなったら `balance.json` に区分を足す |
| 6 | 移動可能範囲の外に出ようとしたときの扱い | 該当 Issue の作業者 | 範囲の境界で止める |
| 7 | 仕様書とこの文書との食い違い | — | 解決済み。仕様書16章を JSON に直し、18章の見下ろしの描き方の保留は D01 で解消した |
| 8 | 料理を鍋と一緒に描くか | — | 解決済み（[D07](design/D07_盤面の投影とイラストの合成.md)）。鍋と料理は1枚の絵としてレイヤーを分けて描き、料理は鍋と同じ範囲で別の画像に書き出す。料理の状態ごとのスロット（`dish.料理ID.状態`）はそのまま使い、表示は12.4のとおり鍋に重ねる |
| 9 | 受け渡し口の数 | — | 解決済み。左右各3か所（奥・中央・手前）。D06 に従い鍋と指定口の境界接触を含む重なりで判定する。配置の検証例は [D09](design/D09_調理台の配置と当たり判定.md)、本番の調整は [W36](https://github.com/traP-jp/h26w_07/issues/76) を参照する |
| 10 | Core が判定形状と配置を受け取る形 | 統合担当・該当 Issue の作業者 | [D03](design/D03_公開状態・事象・営業結果.md)・[D09](design/D09_調理台の配置と当たり判定.md) に従い、Type II が `StageLayout.ToRule()` と `ToShapeSet()` で配置と形状を取得し、`GameSimulation` に渡す。Game のシーンの `StageLayout` が、鍋・火の `HitShapeAuthoring` と虫・落下物のプレハブへの参照を持つ。`RegisterTypeII(sessionId, seed)` の中で `RegisterComponentInHierarchy<StageLayout>()` として登録し、`GameLifetimeScope` は変えない（`[SerializeField]` で LifetimeScope に渡さない） |
| 11 | AI がシーンとプレハブを操作する手段 | 統合担当 | MCP for Unity を使う。操作は14章の規則に従う |
| 12 | シーン所有者 | チーム | Start は fken_57、Game は moppu、Result は shinn が担当する（チーム開発の決定事項 0.4・6.1）。 |

## 6. つまずきやすい点

モックを作るときに実際に起きた問題と、その対処。詳しくは右の列の節を読む。

| 起きること | 原因 | 対処 | 節 |
|---|---|---|---|
| 判定輪郭が重なって見えるのに、重なりの判定は「重なっていない」になる | 輪郭を、置いた位置によらず同じ形で描いていた。判定は論理座標で行うので、奥では輪郭が実際の判定より大きく見えた | 輪郭の点を、置いた位置で1点ずつ投影して描く | 12.3 |
| Ctrl+Z（Mac では Cmd+Z）で四隅や数値の変更が戻らない | 制作データの編集をメモリ上の DTO に直接書き、Unity の Undo に記録していなかった | 編集の前後の内容を、Undo の対象のオブジェクトに文字列で記録する | 13.5 |
| Scene ビューで画像をクリックすると、プレビューの子オブジェクトが選ばれ、ハンドルが出ない | 画像は子オブジェクトの SpriteRenderer にあり、クリックではそれが選ばれる | `EntityView` に `[SelectionBase]` を付ける | 13.3 |
| 一時的にずらしただけの値が保存される | ハンドルを離したときに保存していた | 未保存の変更として溜め、一覧で確かめてから保存する | 13.4 |
| 複数の変更のうち、一部だけを保存したり戻したりできない | 保存と取り消しが、ファイル全体の単位だった | 変更ごとに「保存」「戻す」を選べるようにする | 13.4 |
| Finder から画像を D&D すると、art/ の中の画像を自分自身に上書きコピーしようとする | Finder から渡るパスと Unity のパスで、濁点の表し方（Unicode の正規化の形、NFD と NFC）が違い、「art/ の中か」の比較が一致しなかった | 比べる前に、両方のパスを NFC にそろえる | 13.7 |
| 画像を D&D すると、ほかの未保存の変更も一緒に保存される | 割り当ての保存が `visuals.json` 全体を書き込む | `visuals.json` に未保存の変更があれば、続けるかを確かめる | 13.7 |
| ラベルのない `EditorGUILayout.DelayedDoubleField` で例外が出る | Unity 6.3 では、ラベルを省くと null のラベルを描こうとする | ラベルに `GUIContent.none` を渡す | 13.9 |
| `EditorSceneManager.NewScene` のあとで、プレハブの `Instantiate` が null で失敗する | 新しいシーンを作ると、それまで読んだアセットの参照が無効になることがある | 新しいシーンを作ったあとで、アセットをパスから読み直す | 13.9 |
| JSON にコメントや末尾のカンマを書いても読めてしまう | Newtonsoft は既定でこの2つを受け付ける。ほかのツールや言語では読めないファイルになる | 読む前に、文字を1つずつ見て、コメントと末尾のカンマを構文エラーにする | 8.3 |
| 既定値を入れたリストに、読み込んだ値が追加される | Newtonsoft は既定で、初期化済みのリストに要素を追加する | `ObjectCreationHandling.Replace` を設定する | 8.3 |
| 整数の値が `180.0` と書き出され、差分が出る | double の値を Newtonsoft がそのまま書き出す | 整数の double を `180` と書くコンバーターを入れる | 8.3 |
| プレビューの子オブジェクトを作ると、階層の変更の通知が繰り返し届く | 子を作ること自体が階層の変更になる | 通知を受けたら次の Editor の更新まで遅らせ、表示済みの View は飛ばす | 13.2 |
| プレビューがプレハブやシーンに保存されるおそれがある | Edit モードで作った子オブジェクトは、何もしなければ保存される | 子に `HideFlags.DontSave \| HideFlags.NotEditable` を付け、メニューで保存されていないことを確かめる | 13.2 |
| Unity でプロジェクトを開いたまま、batch mode で検査を実行できない | 同じプロジェクトを2つの Unity で開けない | 検証とテストは `dotnet` で実行する | 15.2 |
| 違うシードで動かした結果が、最終状態のハッシュでは一致することがある | 最終状態だけを比べると、途中の違いを見落とす | 決定性のテストでは、全 Tick の状態のハッシュをまとめて比べる | 11.7 |
| 値の範囲の検査に `System.ComponentModel.DataAnnotations` の `Range` を使えない | Unity の .NET Standard 2.1 の参照に含まれない（`Description` は含まれる） | 範囲は検証のコードに書く | 8.3 |
| asmdef を足したら CI が失敗する | `Tools/check_asmdef.py` が、表にないアセンブリを `Assets/Program/` に置くとエラーにする | 先に表への追加を統合担当に頼む（議題1） | 13.1 |
| 「使われていない画像」の警告を見て、画像の割り当ての保存が失敗したと判断した | 人が割り当てを外した場合も、同じ警告が出る | 保存に失敗したかは、コンソールの `[Content]` のログで確かめる | 15.1 |

# 後半 具体的な仕様

## 7. ファイル

| ファイル | 中身 |
|---|---|
| `Assets/Content/Resources/balance.json` | ゲームの数値。`core` と `presentation` の2区分 |
| `Assets/Content/Resources/visuals.json` | 調理台の四隅と作画の基準点（`stage`）、スロットごとの画像の割り当てと表示の数値 |
| `Assets/Content/Resources/text.json` | 料理名・工程名・UI の文言・台詞 |
| `Assets/Content/Resources/art/` | 画像（`.png`・`.jpg`・`.jpeg`）。フォルダはスロットのカテゴリに合わせる |
| `Assets/Content/Schema/*.schema.json` | DTO から作った JSON Schema。手で書き換えない |

各 JSON の先頭には `"$schema": "../Schema/<名前>.schema.json"` を書く。ゲームでは `Infrastructure.Content` が `Resources.Load` で読む。

次のものはこの仕組みに含めない。

| もの | 扱い |
|---|---|
| UI の配置 | シーンとプレハブで扱う |
| 設定とハイスコア | PlayerPrefs に保存する。初期値はコードに置く |
| 判定形状 | Game のシーンの鍋・火と、虫・落下物のプレハブに置く（11.4） |
| 調理台の上の配置 | Game のシーンの `StageLayout` に置く（11.5） |
| Tick の周期（1秒 = 60 Tick） | コードの定数。決定性の前提で、調整する値ではない |

## 8. データの形

### 8.1 座標と単位

- 調理台を真上から見た座標（論理座標）を使う。単位はユニット、原点は調理台の手前左の角で、X は右、Z は奥を正とする。`[x, z]` の2要素の配列で書く。
- 時間は秒、割合は % で書く。Tick 数や 0〜1 の値への変換は読み込みの処理（`RulesBuilder`）の1か所でだけ行う。秒から Tick への変換は `秒 × 60` を四捨五入する（0.5 は 0 から遠い方へ丸める）。割り切れない秒は検証で警告する。
- 四隅（`stage.corners`）だけはワールド座標 `[x, y]` で書く。

### 8.2 balance.json

`core` の項目。範囲は検証のコードで確かめる（`(0, 100]` は 0 を含まず 100 を含む）。

| キー | 型・単位 | 範囲 | Core での形 |
|---|---|---|---|
| `session.durationSec` | 秒 | 1〜3600 | 営業の Tick 数 |
| `board.width` / `board.depth` | ユニット | 1〜100 | 調理台の幅・奥行き |
| `movement.potSpeed` / `fireSpeed` | ユニット/秒 | (0, 100] | 1 Tick あたりの距離 |
| `heat.ambientTemp` | ℃ | -50〜1000 | 火から遠いときの温度 |
| `heat.maxTemp` | ℃ | 0〜1000 | 火力最大で重なったときの温度 |
| `heat.reachDistance` | ユニット | (0, 100] | 熱が届く距離 |
| `heatLevels.low` / `mid` / `high` | `{ minTemp, maxTemp }` ℃ | -50〜1000、下限 < 上限、low < mid < high | 適温の範囲 |
| `dishes[]` | `{ id, baseScore, timeLimitSec, steps[] }` | `id` は英小文字の snake_case で重複なし（`plate` は皿のスロットと紛れるので使えない）、`baseScore` 0〜100000、`timeLimitSec` (0, 3600] | `DishRule` |
| `dishes[].steps[]` | `{ id, heat, requiredSec }` | 料理ごとに1〜2個。`id` は料理の中で重複なし、`heat` は `low`・`mid`・`high`、`requiredSec` (0, 600] | `StepRule` |
| `flameStages[]` | `{ minPowerPct, burnsBugs }` | `minPowerPct` 0〜100 の昇順、`burnsBugs` は最後の段階だけ true | `FlameStageRule` |
| `burn.limitSec` / `burn.recoveryRate` | 秒 / 倍率 | (0, 600] / 0〜10 | 焦げの上限と回復の速さ |
| `overcook.limitPct` | % | (100, 1000] | 加熱しすぎの上限 |
| `overcook.gracePct` | % | 100 以上で `limitPct` 未満。省略時は 100。さらに全料理で、進捗が境目を超える最初の Tick が上限に達する Tick より前にあること | 品質を下げない進捗の上限（猶予の境目）。加熱しすぎの演出もこの値を超えてから出す（仕様書 6.4・6.5・12.2）。進捗は Tick ごとに飛び飛びに進むため、数値が上限未満でも演出が1 Tick も出ずに焦げる値は、読込時の検証で弾く |
| `quality.bugPenaltyPct` | % | 0〜100 | 虫1匹あたりの品質の減少 |
| `customer.reactionSec` | 秒 | 0〜60 | 次の客に替わるまでの時間 |
| `opening.sec` | 秒 | 0〜10。省略時は 0（合図なしで始める） | 営業画面に入ってから開店するまでの時間（仕様書 12.3）。営業の残り時間には含めない |
| `cooking.lowToleranceTemp` / `lowSpeedPct` / `highToleranceTemp` | ℃ / % / ℃ | 0〜100 / 0〜100 / 0〜100。省略時はどれも0 | 適温から少し外れたときの調理（仕様書 6.2）。低温側は下限から `lowToleranceTemp` 下までを `lowSpeedPct` の速さで進め、高温側は上限から `highToleranceTemp` 上までを通常の速さで進める（焦げポイントはたまる） |
| `falling.iceFullDepth` / `oilFullDepth` | 真偽 / 真偽 | 省略時はどちらも false | その種類の落ちる地点の奥行きを移動可能範囲の奥行きの中央にそろえ、左右だけを抽選する（仕様書 10.2）。どの種類も、判定形状が移動可能範囲からはみ出さない地点だけを抽選する。その種類のプレハブの判定形状を奥行きいっぱいの帯にするときに使う |
| `bug.spawnIntervalSec` / `lifetimeSec` / `speed` | 秒 / 秒 / ユニット/秒 | (0, 600] / (0, 600] / 0〜100 | `BugRule` |
| `bug.warningSec` | 秒 | 0〜10。省略時は 0（予告しない） | 虫が出現する前に地点を予告する時間（仕様書 10.1） |
| `bug.portClearance` | ユニット | 0〜100。省略時は 0（避けない） | 虫が出現する地点から外す、受け渡し口（左右すべて）のまわりの距離（仕様書 10.1） |

`presentation` の基本項目は `reactionTiers.greatPct`・`reactionTiers.goodPct`（客の反応の段階の境目。0〜100、great > good）と `nearBurnSmokePct`（焦げポイントがこの割合を超えたら煙を出す。0〜100）。加熱しすぎの演出を始める進捗は、品質の猶予と同じ `core.overcook.gracePct` を使い、`presentation` には置かない。読込時に同じ値を `GameRules` と `PresentationCatalog` の両方に渡し、演出と減点の始まりをずらさない。

温度計の上下端は `presentation.thermometer.minTemp` と `maxTemp`（℃）に置く。`PresentationData.Thermometer` に既存の `HeatRangeData` を使い、[D05 §4](design/D05_制作データ取得契約.md) の表示用の上下端に渡す。Schemaで必須と型（float の表現範囲）を検査し、読込時に有限な下端と上端が下端 < 上端を満たし、全工程の適温帯を含むことを確認する。実温度が範囲を外れても目印だけを端に固定する。焼却目盛りは最大段階の下限を参照する。

[D07](design/D07_盤面の投影とイラストの合成.md) の表示の値も `presentation` に置く。

| キー | 型・単位 | 範囲 | 意味 |
|---|---|---|---|
| `chill.flameScalePct` | % | (0, 100] | 氷で火が弱っている間の炎の大きさ |
| `chill.flameTint` | `#RRGGBB` | | 氷で火が弱っている間に炎に掛ける色。弱った炎の絵（`kitchen.fire.N.ice`）があるときは掛けない |
| `falling.warningOpacityPct` | % | (0, 100] | 落下の予告（`hazard.warning`・`hazard.warning.band`）の不透明度 |
| `bug.warningOpacityPct` | % | (0, 100]。省略時は 50 | 虫の出現の予告で、`hazard.bug` を薄く描く不透明度 |
| `falling.dropSec` | 秒 | (0, 10] | 落ちる直前に、落下物が落ちてくるように見せる時間 |
| `falling.dropElevation` | ユニット | (0, 100] | 落ちてくるように見せ始める高さ |
| `startSignal.readySec` | 秒 | 0 以上で `core.opening.sec` 以下。省略時は 0 | 開店前の最後に「Ready?」を出す時間（仕様書 12.3） |
| `result.happyScore` / `result.sadScore` | 点 / 点 | 0〜100000、sadScore ≤ happyScore | 結果画面の立ち絵の表情の境目（仕様書 3 章）。得点が happyScore 以上なら喜ぶ、sadScore 未満なら悲しむ、それ以外はふだん |
| `startSignal.goSec` | 秒 | (0, 5]。省略時は 0.8 | 「GO!」を出す時間。最後の 0.25 秒で消える |
| `endSignal.finishSec` | 秒 | [0, 5]。省略時は 0 | 営業が時間で終わってから結果画面へ移るまで「Finish!」を出す時間（仕様書 12.4）。0 なら出さない |

[D06](design/D06_受け渡し口と同一Tickの判定順.md) の調整値も `balance.json` で管理する。氷による火力の倍率（%）・鍋の冷却量（℃）・各効果の持続時間（秒）、虫の追尾の強さ、妨害頻度や難易度などの判定用の値は `core` に置く。具体値はプレイテストで調整する。

項目の一覧は仕様書に合わせて足す。`GameRules` の項目名は契約（D05）で決める名前（`DurationTicks` など）に合わせる。

### 8.3 型と整形

- DTO のプロパティの宣言順が JSON のキーの順になる。キーは camelCase にする。
- 辞書（スロットの各カテゴリなど）はキーを文字コード順（ordinal）に並べる型（モックでは `OrdinalMap<T>`、中身は `SortedDictionary<string, T>` に `StringComparer.Ordinal`）にする。
- すべてのキーを必須にする（`Required.Always`）。知らないキーはエラーにする（`MissingMemberHandling.Error`）。null は `visuals.json` の `image` だけで許す。
- `ObjectCreationHandling.Replace` を設定する。設定しないと、DTO の初期値のリストに読み込んだ要素が追加される。
- 整形: インデントは空白2つ、改行は LF、末尾に改行を1つ、1行に値を1つ。整数の double は `180.0` ではなく `180` と書く（専用のコンバーターを入れる）。
- 読む前に文字を1つずつ見て、文字列の外の `//`・`/*`（コメント）と、`}`・`]` の直前のカンマを構文エラーにする。Newtonsoft は既定でこの2つを受け付ける。
- 値の説明は `System.ComponentModel.Description` で書き、Schema の `description` にする。選べる値が決まっている文字列は enum にし、`StringEnumConverter` で文字列として読み書きする。範囲・ID の書式・ファイル間の対応は検証のコード（`ContentValidator`）に書き、検査のためだけの独自の属性は作らない（team-development.md 10.1・10.8）。`System.ComponentModel.DataAnnotations` の `Range` などは Unity の .NET Standard 2.1 の参照に含まれないので使えない。

### 8.4 visuals.json

```json
"stage": {
  "corners": { "frontLeft": [0, 0], "frontRight": [16, 0], "backRight": [13.6, 3.6], "backLeft": [2.4, 3.6] },
  "artAnchor": [8, 3],
  "shadowOpacity": 0.35,
  "shadowFadeElevation": 3
},
"kitchen": {
  "pot": { "image": "kitchen/pot.png", "scale": 1, "pivot": [0.5, 0.35], "order": 0, "elevation": 0.5, "shadow": true }
}
```

| キー | 意味 | 範囲 |
|---|---|---|
| `stage.corners` | 調理台の四隅が画面のどこに来るか（ワールド座標）。手前左・手前右・奥右・奥左の順で凸の四角形 | 12.1 |
| `stage.artAnchor` | 作画の基準点。画像と判定輪郭は、この位置に置いたときの見え方で描く（論理座標）。既定は調理台の中央 | 調理台の中 |
| `stage.distortionPct` | 画像の歪み（12.2）の強さ（%）。100 で計算どおり、50 で半分、0 で歪めない。省略時は 100 | 0〜100 |
| `stage.shadowOpacity` | 高さ0のときの影の濃さ。0 で影を描かない | 0〜1 |
| `stage.shadowFadeElevation` | この高さで影が消える | (0, 100] |
| `<カテゴリ>.<キー>.image` | art/ からの相対パス（区切りは `/`、拡張子込み）。null ならダミー | |
| `scale` | 表示の大きさの倍率 | (0, 20] |
| `pivot` | 接地点 `[横, 縦]`。画像の左下が `[0, 0]`、右上が `[1, 1]`。画像のこの点が足元に来る | |
| `order` | 同じ Sorting Layer の中での重なり順の補正。大きいほど手前 | -1000〜1000 |
| `elevation` | 見た目の高さ（ユニット）。画像をこの分だけ上にずらして描く。判定には影響しない | -10〜10 |
| `shadow` | 足元に影を落とすか | |

料理のスロットだけは `dish.<料理ID>.<状態>` の2段になる（`"dish": { "fried_rice": { "cooking": { ... } } }`）。皿（`dish.plate`）だけは `dish` の直下に1段で書く（`"dish": { "plate": { ... } }`）。皿は Effect の Layer に、運んでいる料理の1つ後ろの重なり順で描き、`order`・`shadow` は使わない。

### 8.5 text.json

| 区分 | キー | 値 | 一覧を決めるもの |
|---|---|---|---|
| `names` | 料理は `料理ID`、工程は `料理ID.工程ID` | 文字列 | `balance.json` の料理と工程 |
| `ui` | `ui.` で始まるキー（`ui.time_left` など） | 文字列 | 共通UI・タイトル・設定はContracts.Common、ゲーム固有はContracts.Game |
| `lines` | `line.` で始まるキー（`line.pot.done` など） | 文字列の配列。表示側が1つを選ぶ | Contracts.Game |

台詞を選ぶ乱数は表示側（Type III）のものを使い、Core の乱数は使わない。

### 8.6 3つのファイルにまたがる編集

料理の追加・削除・ID の変更は3つのファイルを一度に書き換える操作（`ContentEditing`）として用意する。

| 操作 | balance.json | visuals.json | text.json |
|---|---|---|---|
| 追加 | 料理を1つ足す（工程1つ） | 状態ごとのスロットを `image: null` で足す | 料理名と工程名を ID と同じ文字列で足す |
| 削除 | 料理を消す | 料理のスロットを消す | 料理名と工程名を消す |
| ID の変更 | ID を変える | キーを変え、割り当てた画像を引き継ぐ | キーを変え、文言を引き継ぐ |

工程の追加・削除・ID の変更も同じように行う。足りないスロットと文言を補う操作（`fix`）と、使われなくなったスロットと文言を消す操作（`prune`）、その両方を一度に行う操作（`fix-and-prune`）は、明示的に実行したときだけ行う。ツールを開いただけでファイルを書き換えない。不足と余剰が混在しているときに片方だけを実行すると、エラーが残るので保存しない。ID を手で書き換えてから `fix`・`prune` を実行すると、古い ID の画像の割り当てと文言は新しい ID に引き継がれない。ID の変更は、上の表の「ID の変更」（`ContentEditing` の改名）で行う。

## 9. スロット

スロットは、ゲームの中で画像が1枚必要な場所である。スロット ID は `カテゴリ.キー` の形で書く。

| カテゴリ | 例 | 一覧を決めるもの | Sorting Layer |
|---|---|---|---|
| `field` | `field.board`（調理台そのものの絵）、`field.port`（右の納品口の箱の絵）、`field.port_left`（左の受け取り口の箱の絵。無ければ `field.port` を左右反転して使う）、`field.port_highlight`（廃止。スロットは残るが使わない）、`field.belt.left`・`right`、`field.backdrop` | コード | Field |
| `dish` | `dish.fried_rice.cooking`、`dish.plate`（納品した料理を載せる全料理共通の皿） | 料理の一覧 × 状態（`ingredients`・`cooking`・`done`・`burnt`）。`plate` はコード | Entity（`dish.plate` だけ Effect） |
| `kitchen` | `kitchen.pot`、`kitchen.fire.0`〜、`kitchen.fire.0.ice`〜（氷で弱った炎） | `pot` はコード、`fire.<n>`・`fire.<n>.ice` は炎の段階の数 | Entity |
| `hazard` | `hazard.bug`・`ice`・`oil`・`warning` | コード | Entity |
| `effect` | `effect.smoke`・`flare`・`chill` | コード | Effect |
| `character` | `character.pot.calm`、`character.pot.standing` | コード | UI |
| `customer` | `customer.reaction.great`、`customer.body`、`customer.<客ID>.calm`・`happy`・`meh`・`angry` | `reaction`・`body` はコード。客の上半身は `visuals.json` の `customers`（客 ID の配列。英小文字・数字・`_`、重複は不可、`body`・`reaction` は使えない。省略すると客なし、null は検証エラー） | UI |
| `ui` | `ui.thermometer`、`ui.menu_card`、`ui.balloon`、`ui.hint.controller`・`mouse`、`ui.result_backdrop` | コード | UI |
| `title` | `title.logo`・`button`（タイトル画面） | コード | UI |

- タイトル・共通UIのIDはContracts.Common、ゲーム固有のIDと料理・炎のキー生成はContracts.Gameで定義する。`SlotCatalog` はその定義を使い、各スロットのダミー寸法を管理する。必須キーの一覧は表示と検証で共有する（[D05 §5](design/D05_制作データ取得契約.md)）。
- `visuals.json` では、グラフィック発注書 5.3 に挙げた装飾用の42個だけを省略できる。これ以外の必須スロットが足りない場合や、定義にない ID がある場合は検証エラーにする。
- ダミーはスロット ID から決めた色の四角に、スロット ID の文字を重ねたものとする。`image` が null のときと、画像のファイルが無いときに表示する。
- ダミーの大きさは、発注書の「サイズの目安」（3840×2160 のキャンバス上のピクセル）にそろえ、スロットごとに `SlotCatalog` に持たせる。絵が届く前から配置を決められるようにするためである（[D07](design/D07_盤面の投影とイラストの合成.md)）。
- `Infrastructure.Content` は `SlotCatalog.GetDummySizes(料理IDの一覧)` から各スロットの幅と高さを取得し、画像の有無にかかわらず `SlotVisual` に渡す。実行時の `ISpriteResolver` は `DummyWidthPx`・`DummyHeightPx` でダミーを生成する。表示側が倍率を掛ける。寸法を `visuals.json` に書き足す必要はない。
- Canvas の UI とタイトル画面の画像も、同じダミーを表示する。

### 9.1 装飾用スロットを省略したとき

任意かどうかは `SlotCatalog.OptionalSizes` で判定する。グラフィック発注書 5.3 のうち、共通・タイトル・結果画面用の11個（共通・タイトルの6個、結果画面の立ち絵の表情4個、結果画面の背景1個）は `CommonSlotIds`、営業画面用の31個は `GameSlotIds` で定義する。結果画面のスロットは `CommonSlotIds` に置く（W58 の立ち絵にそろえる）。複数のドットを含む ID では、最初のドット以降を1つのキーにする。例えば `ui.panel.window` は `ui` 内の `"panel.window"` として書く。

- キーがない場合、`SlotCatalog` は読み込み時に、その ID のダミー寸法と `image: null`、`scale: 1`、`pivot: [0.5, 0.5]`、`order: 0`、`elevation: 0`、`shadow: false` を使う。読み込んだデータや元の JSON にキーを書き足さない。
- キーがある場合は記載された値を使い、通常の検証を行う。スロットそのものが `null` の場合はエラーになる。画像だけを未割当にする場合は `image: null` と書く。

## 10. 画像の取り込み

art/ の画像のインポート設定は AssetPostprocessor（`OnPreprocessTexture`）で次の値に固定する。人はインポート設定を触らない。

| 設定 | 値 |
|---|---|
| Texture Type / Sprite Mode | Sprite / Single |
| Pixels Per Unit | 100 |
| Mip Maps | なし |
| Alpha Is Transparency | あり |
| Filter / Wrap | Bilinear / Clamp |
| Pivot / Mesh Type | Center / Full Rect（接地点は `visuals.json` の `pivot` だけで決める） |

設定を変えたら `GetVersion()` の値を上げ、art/ の画像を再インポートさせる。発注書のキャンバス（3840×2160）を等倍で映すときは、カメラの Orthographic Size を 10.8 にする。

## 11. 当たり判定

### 11.1 座標

- 判定は、Core（`Game.Core`。Unity を参照しない）が論理座標で計算する。Unity の物理と Collider2D は使わない。
- 判定の計算にワールド座標を混ぜない。
- 見た目の高さ（`elevation`）は判定に影響しない。浮いて見えるものも、判定は足元にある。

### 11.2 形

判定形状は `HitShapeData`（シーンとプレハブに保存する型）に、次の4つの値で持つ。

| `type` | 使う値 | 判定のしかた |
|---|---|---|
| `Circle` | `radius` | 厳密な円 |
| `Box` | `size`（幅・奥行き） | 座標軸に沿った四角 |
| `Ellipse` | `size`（幅・奥行き。直径） | 楕円に内接する正24角形 |

- どの形も中心からのずれ（`offset`）を持てる。回転する四角と、任意の多角形は扱わない。
- 使わない値（円の `size` など）も残す。形を切り替えたときに値が消えないようにするためである。
- 大きさが 0 以下の形は誤りとし（`HitShape.FindProblem()`）、Inspector に出す。
- 楕円の24角形の頂点は `i = 0〜23` について `offset + (cos(2πi/24) × 幅/2, sin(2πi/24) × 奥行き/2)` とし、反時計回りに並べる。辺の中点では本来の楕円より約0.9%内側になる。
- 輪郭を描くときも同じ24点を使う。描いた輪郭と判定の範囲が一致する。

### 11.3 重なりの計算

`HitShape.Overlaps(a, 位置a, b, 位置b)` は、次の順に調べる。

1. 外接円の半径（円は半径、四角は対角線の半分、楕円は幅と奥行きの大きい方の半分）の和より、中心どうしが離れていれば、重ならない。
2. 円と円は、1を通れば重なる。
3. 四角と四角は、X と Z のそれぞれで `|中心の差| <= (幅の和) / 2` なら重なる。
4. 円と四角は、四角の中で円の中心に最も近い点までの距離が半径以下なら重なる。
5. 楕円を含む組は分離軸定理で調べる（`ConvexPolygon`）。
   - 多角形どうし: 両方の多角形のすべての辺の法線を軸にし、両方の頂点を射影する。どれか1つの軸で `maxA < minB` か `maxB < minA` なら重ならない。
   - 多角形と円: 多角形の辺の法線（長さ1にする）と、円の中心から最も近い頂点への向きを軸にする。円の射影は `中心・軸 ± 半径`。
   - 24角形どうしは48本の軸のそれぞれに48頂点を射影する（1組あたり約2300回の内積）。判定を持つものは十数個なので、1 Tick あたりの計算は問題にならない。

境界がちょうど接しているときは「重なっている」とする。すべての組で比べ方（`<=`）をそろえる。

### 11.4 判定を持つもの

判定形状は判定を持つものごとに次の場所に置く。営業開始時に Type II が `StageLayout` を通してこれらを読み、`HitShapeSet` にまとめて Core に渡す（議題10）。

| もの | 置き場所 | `HitShapeSet` の項目 |
|---|---|---|
| 鍋 | Game のシーンの鍋のオブジェクトの `HitShapeAuthoring` | `Pot` |
| 火 | Game のシーンの火のオブジェクトの `HitShapeAuthoring`。虫を焼ける範囲にも、この形を使う | `Fire` |
| 虫 | 虫のプレハブの `HitShapeAuthoring` | `Bug` |
| 氷 | 氷のプレハブの `HitShapeAuthoring` | `Ice` |
| 油 | 油のプレハブの `HitShapeAuthoring` | `Oil` |
| 受け渡し口 | Game のシーンの `StageLayout` の `portShape`（どの受け渡し口も同じ形） | `Port` |

`HitShapeAuthoring` は判定形状だけを持つ部品で、表示用の `EntityView` とは分ける。Type II が読む値を、Type III の部品に持たせないためである。`HitShapeAuthoring` の GameObject の位置は Core には渡さない（位置は Core が決める）。Edit モードでは置いた位置に輪郭を描いて重なりを確かめるのに使う。

### 11.5 移動可能範囲・初期位置・受け渡し口

配置は Game のシーンに置く部品 `StageLayout` に、論理座標で持つ（13.6）。営業開始時に Type II が `StageLayout.ToRule()` で `LayoutRule` を作り、`GameRules` とは別に Core に渡す（議題10）。

- 鍋と火は、移動可能範囲の外に出られない。範囲の中にいるかは `LayoutRule.CanStandAt(位置)` で調べ、境界上も中に含める。
- 点が凸多角形の中にあるかは、すべての辺 `a → b` について `cross(b − a, 点 − a) >= 0` かで決める（反時計回りの多角形）。
- 多角形が凸で反時計回りかは、連続する3頂点 `a, b, c` のすべてで `cross(b − a, c − b) > 0` かで決める。
- 初期位置を持つものの一覧はコード（`SpawnIds`: `pot`・`fire`）で決める。
- 配置の誤りは `LayoutRule.FindProblems(幅, 奥行き)` で求め、Inspector に出す。誤りとするのは、範囲が凸で反時計回りでない、範囲の頂点や受け渡し口が調理台の外にある、初期位置が無いか範囲の外にある、受け渡し口が1つも無い、の4つである。

### 11.6 Core の型

```csharp
// Game.Core
public enum HitShapeType { Circle, Box, Ellipse }

public sealed class HitShape
{
    public const int EllipseSegments = 24;
    public string FindProblem();       // 大きさが 0 以下なら、人が読む文。無ければ null
    public HitShapeType Type { get; }
    public float Radius { get; }
    public Vec2 Size { get; }          // 四角・楕円の幅と奥行き
    public Vec2 Offset { get; }
    public float BoundingRadius { get; }
    public static HitShape Circle(float radius, Vec2 offset);
    public static HitShape Box(Vec2 size, Vec2 offset);
    public static HitShape Ellipse(Vec2 size, Vec2 offset);
    public static bool Overlaps(HitShape a, Vec2 pa, HitShape b, Vec2 pb);
    public IReadOnlyList<Vec2> Outline(int circleSegments = 32);   // オフセット込みの輪郭の点
}

public static class ConvexPolygon
{
    public static bool IsConvexCounterClockwise(IReadOnlyList<Vec2> points);
    public static bool Contains(IReadOnlyList<Vec2> polygon, Vec2 point);
    public static bool Overlaps(IReadOnlyList<Vec2> a, Vec2 ta, IReadOnlyList<Vec2> b, Vec2 tb);
    public static bool OverlapsCircle(IReadOnlyList<Vec2> polygon, Vec2 translation, Vec2 center, float radius);
}

public sealed class HitShapeSet
{
    public HitShape Pot { get; }
    public HitShape Fire { get; }
    public HitShape Bug { get; }
    public HitShape Ice { get; }       // 氷の落ちる範囲
    public HitShape Oil { get; }       // 油の落ちる範囲
    public HitShape Port { get; }
}

public sealed class LayoutRule
{
    public IReadOnlyList<Vec2> MovableArea { get; }
    public IReadOnlyDictionary<string, Vec2> Spawns { get; }
    public IReadOnlyList<Vec2> Ports { get; }
    public bool CanStandAt(Vec2 position);
    public IReadOnlyList<string> FindProblems(float boardWidth, float boardDepth);   // 誤りを人が読む文で返す
}
```

`Vec2` は `X`（左右）と `Z`（奥行き）を持つ読み取り専用の構造体とする。数値の表現（float か固定小数点か）は architecture.md 12.6 に従い、変えるときの影響をこの型にとどめる。

### 11.7 決定性とテスト

- Core では `Mathf` と Unity の乱数を使わない。
- `Overlaps(a, b)` と `Overlaps(b, a)` は同じ結果にする。
- 決定性のテストでは全 Tick の状態のハッシュをまとめて比べる。最終状態だけを比べると、途中の違いを見落とす。

`Tests/Core.Tests` で次を確かめる。

- 円と円、円と四角、四角と四角、ずれを含む判定
- 楕円と円、楕円と楕円、楕円と四角（斜め方向で、四角の角が楕円の外にある場合を含む）
- 引数の順を入れ替えても結果が同じこと
- 楕円の輪郭が判定に使う24角形そのものであること
- 移動可能範囲の内側・境界・外側
- 大きさが 0 以下の形を誤りとすること（`FindProblem`）
- 配置の誤り（`FindProblems`）を見つけること
- 時計回りの多角形とへこんだ多角形を「凸で反時計回り」と判定しないこと

## 12. 表示

### 12.1 投影

実行時とEditorは `Game.TypeIII.StageProjection` の `ToWorld(logical)` と `FromWorld(world)` を使う。論理座標は手前左が原点で `Vector2(x, z)`、ワールド座標は `Vector2(x, y)`。変換中は丸めず、配置を保存する際にEditorで範囲内に収めて0.01単位に丸める。不正な寸法・基準点、非有限値、退化・逆投影できない四隅を拒否し、Editorでは警告して直前の有効値を保つ。

論理座標からワールド座標への変換（投影）は、四隅 `p0`（手前左）・`p1`（手前右）・`p2`（奥右）・`p3`（奥左）から作る射影変換とする。台形・平行四辺形・左右非対称な形のどれでも表せる。

Type III は次の式に使う幅・奥行きと四隅を `PresentationCatalog.Stage` から取得する。幅と奥行きは `balance.json` の `core.board` に由来する `BoardWidth`・`BoardDepth`（ユニット）で、判定と同じ値を使う。四隅は `visuals.json` の `stage.corners` に由来する `FrontLeft`・`FrontRight`・`BackRight`・`BackLeft`（ワールド座標）の順に対応する。

```text
u = x / 幅,  v = z / 奥行き
dx1 = p1.x − p2.x,  dx2 = p3.x − p2.x,  dx3 = p0.x − p1.x + p2.x − p3.x（y も同じ）
g = (dx3·dy2 − dx2·dy3) / (dx1·dy2 − dx2·dy1)
h = (dx1·dy3 − dx3·dy1) / (dx1·dy2 − dx2·dy1)
a = p1.x − p0.x + g·p1.x,  b = p3.x − p0.x + h·p3.x,  c = p0.x
d = p1.y − p0.y + g·p1.y,  e = p3.y − p0.y + h·p3.y,  f = p0.y
画面の x = (a·u + b·v + c) / (g·u + h·v + 1)
画面の y = (d·u + e·v + f) / (g·u + h·v + 1)
```

ワールド座標から論理座標への逆投影は、この 3×3 の行列の逆行列で求める。四隅が平行四辺形なら `g = h = 0` になる。調理台の絵（`FieldAuthoring`）は原点に置く。

### 12.2 画像の歪み

イラストは作画の基準点（`stage.artAnchor`）に置いたときの見え方で描く。ほかの位置 p に置いた画像には次の 2×2 の線形変換 M をかける。

```text
J(p) = 投影の微分。列は「左右に1ユニット」「奥へ1ユニット」動いたときの画面上の移動
       （モックでは ±0.01 ユニットの中心差分で求める）
M = J(p) × J(artAnchor)⁻¹
M' = I + k × (M − I)   （k = stage.distortionPct / 100、I は単位行列。M' を下の分解に使う）
```

| 四隅の形と置いた位置 | 結果 |
|---|---|
| 台形 | 左右の端では、画像と輪郭が消失点の方へ傾く。奥ほど小さくなる |
| 平行四辺形 | どこに置いても M は単位行列になり、歪まない |
| 作画の基準点に置いたとき | M は単位行列になり、歪まない |

Transform はせん断を表せないので、M を「回転 φ × 拡大 (sx, sy) × 回転 θ」に分ける（2×2 の特異値分解）。

```text
M = [[m00, m01], [m10, m11]]
e = (m00 + m11) / 2,  f = (m00 − m11) / 2,  g = (m10 + m01) / 2,  h = (m10 − m01) / 2
q = √(e² + h²),  r = √(f² + g²)
sx = q + r,  sy = q − r（負なら裏返し）
a1 = atan2(g, f),  a2 = atan2(h, e)
φ = (a2 + a1) / 2,  θ = (a2 − a1) / 2
```

調理台の絵（Field の Layer）と UI は歪めない。ただしベルト（`field.belt.*`）だけは、受け渡し口ごとに、口の奥行きに合わせて縦だけ縮めて置く（横は縮めない。moppu599 の決定 2026-12-20、W86）。Prefab Mode では作画の基準点に置いた見え方（M は単位行列）で見せる。

### 12.3 判定輪郭

輪郭と影には `StageProjection.LocalToWorld(point, foot, prefab)`、ハンドルの逆投影には `WorldToLocal(point, foot, prefab)` を使う。`foot` はワールド座標の足元。`Outline()` の点にはすでに形状のずれが含まれるので、ずれは二重に加算しない。

判定輪郭は輪郭の点（`HitShape.Outline()`）を置いた位置で1点ずつ投影して描く。

```text
画面の点 = 足元の画面の位置 + (ToWorld(基準 + 輪郭の点) − ToWorld(基準))
基準 = シーンに置いたものは置いた位置（FromWorld(transform.position)）、Prefab Mode では stage.artAnchor
       受け渡し口は StageLayout の位置そのもの
```

輪郭を位置によらず同じ形で描くと、奥では実際の判定より大きく見え、重なって見えても判定は「重なっていない」になる。画像の歪み（12.2）はこの輪郭の変化を置いた位置の近くで直線で近似したもので、画像と輪郭は同じ四隅から求める。

### 12.4 EntityView

`EntityView` はスロット ID だけを持ち、ファイルを読まない。判定形状は持たない（11.4）。表示するものは外から渡す。実行時は Presenter が、Edit モードは Editor のコードが渡す。

```csharp
[SelectionBase]
public sealed class EntityView : MonoBehaviour
{
    public const string VisualName = "__visual";   // 歪みの外側（回転 φ と拡大 sx, sy）
    public const string ArtName = "__art";         // __visual の子。回転 θ と SpriteRenderer
    public const string ShadowName = "__shadow";
    [SerializeField] private string slotId;
    [SerializeField] private Material spriteMaterial;
    public void Show(EntityVisual visual);          // 画像・倍率・接地点・高さ・Sorting Layer
    public void SetDistortion(Linear2 distortion); // 12.2 の M
    public void SetSortingOrder(int order);
    public void ShowShadow(Sprite sprite, float alpha, Vector3 localCenter, Vector2 size);
    public void HideShadow();
}
```

- 実行時のPresenterは `ISpriteResolver` で解決したSpriteと `SlotVisual` の表示値を組み合わせ、Type III側の `EntityVisual` として渡す。Editモードはプレビュー用の画像を使う。
- GameObject の位置は足元（真上から見た位置を投影した点）とする。
- 画像のずれ v は `(取り込みの接地点 − pivot) × 画像の大きさ × scale + 上向き × elevation` とする。`__art` の位置は `回転θ × v`、回転は θ、拡大は `scale` にする。`__visual` の回転は φ、拡大は `(sx, sy)` にする。こうすると v と画像の両方に M がかかる。
- Edit モードで作る子オブジェクトには `HideFlags.DontSave | HideFlags.NotEditable` を付ける。
- 鍋の中の料理（`dish.<料理ID>.cooking`・`done`・`burnt`）は、鍋の `EntityView` の `__art` の下に SpriteRenderer をもう1つ置いて描き、鍋の画像と同じ位置・接地点・倍率・高さにする。料理の画像は鍋と同じ範囲で書き出す（[D07](design/D07_盤面の投影とイラストの合成.md)）ので、料理のスロットの `pivot`・`scale`・`elevation` は表示に使わない。重なり順は鍋の1つ手前にする。
- 氷で火が弱っている間（Core が公開する状態で判断する）は、炎の絵をその段階の `kitchen.fire.N.ice` に差し替え、炎の大きさに `chill.flameScalePct` を掛ける。`kitchen.fire.N.ice` が無いときだけ、今までどおり `effect.chill` を重ねて `chill.flameTint` を掛ける。氷が鍋にだけ当たったときは、炎を変えない（D06）。
- 落下物は、落ちる前の `falling.dropSec` 秒の間に、`elevation` を `falling.dropElevation` から 0 まで下げて描く。表示だけの動きで、Core の判定には使わない。予告は、油（円）を `hazard.warning`、氷（帯）を `hazard.warning.band` で、`falling.warningOpacityPct` の不透明度で描く。

### 12.5 重なり順と影

- Sorting Layer は手前から UI → Effect → Entity → Field とする。カテゴリとの対応は9章の表のとおり。
- Field の Layer では `sortingOrder = 0 + order` とする。
- そのほかの Layer では `sortingOrder = round(−(奥行き z − elevation × 1) × 100) + order` とする。奥行きが同じなら高い方が手前に来る。
- 影は絵を使わず、同じ GameObject の `HitShapeAuthoring` の判定形状（円と楕円は楕円の画像、四角は四角の画像）を Field の Layer の `sortingOrder = 100` に半透明の黒で描く。
- 影の濃さは `shadowOpacity × clamp01(1 − elevation / shadowFadeElevation)` とする。大きさと位置は、12.3 で投影した輪郭を囲む四角から決める。
- 影を落とすかはスロットの `shadow` で決める。鍋と虫は `true`、炎と落下物は `false` にする（[D07](design/D07_盤面の投影とイラストの合成.md)）。
- Editモードのダミーと影のために作る Texture2D と Sprite は、`AssemblyReloadEvents.beforeAssemblyReload` で破棄する。

## 13. Unity Editor のツール

### 13.1 置き場所と探し方

- Editor のコードは `Hackathon26Win07.EditorTools`（議題1）に置く。このアセンブリはビルドに入らず、実行時のアセンブリから参照しない。
- `Tools/check_asmdef.py` は、表にないアセンブリを `Assets/Program/` に置くとエラーにする。asmdef を足す前に、表への追加を統合担当に頼む。
- 実行時のコードではほかのパッケージの実装を `new`・static・`Find` で手に入れない（AGENTS.md）。Edit モードには DI のコンテナが無いので、Editor のツールが開いているシーンの部品を集めるときだけ `FindObjectsByType` を使ってよい。

### 13.2 プレビューの更新

Edit モードのプレビューは `[InitializeOnLoad]` の静的クラス（モックでは `EditorPreview`）が描く。

| きっかけ | すること |
|---|---|
| `EditorApplication.hierarchyChanged`、Prefab Mode を開いた、シーンを開いた | `EditorApplication.delayCall` で次の更新まで遅らせ、まだ表示していない View（またはスロット ID が変わった View）にだけ `Show` を呼ぶ |
| 制作データのファイルを読み直した | すべての View に `Show` を呼び直す |
| 編集中の内容が変わった（未保存の変更を含む） | 重なり順・歪み・影を計算し直し、Scene ビューを描き直す |
| Scene ビューを描くとき（`SceneView.duringSceneGui` の Repaint） | 重なり順・歪み・影と、判定の重なりを計算し直す |

- 子オブジェクトを作ると、また階層の変更が通知される。遅らせることと、表示済みの View を飛ばすことの2つで、通知の繰り返しを止める。
- 子オブジェクトは実行時の部品の `OnEnable` や `OnValidate` では作らない。
- プレビューは編集中の内容（未保存の変更を含む）を使う。読めないときは、最後にエラーなく読めた内容を使う。
- 受け渡し口の絵は、`StageLayout` の受け渡し口の数だけ、`field.port` を表示する `EntityView` を `StageLayout` の子に作って描く（名前は `__port0` から、`HideFlags.DontSave | HideFlags.NotEditable`）。位置は Scene ビューを描くたびに受け渡し口の位置に合わせ、数が変わったら次の Editor の更新で作り直す。絵をクリックしても選ばれないように、`SceneVisibilityManager.instance.DisablePicking` で選択の対象から外す。実行時は、Presenter が Core から受け取った受け渡し口の位置に描く。右半分の口は `field.port`、左半分の口は `field.port_left`（無ければ `field.port` を左右反転）を使う。Edit モードのプレビューは `field.port` のまま描く。
- 判定輪郭（`HitShapeAuthoring` と受け渡し口）は Editor 側から描く。重なっているものは赤、それ以外は緑にする。重なりはシーンに置いた `HitShapeAuthoring` の位置を逆投影した座標と `StageLayout` に保存した受け渡し口の論理位置を使い、Core の `HitShape.Overlaps` で調べる。
- プレハブとシーンに子オブジェクトが保存されていないことは、メニュー「デモ/プレビューが保存されていないか確認」で確かめる（プレハブとシーンのファイルに `__visual`・`__shadow`・`__port` の文字が無いかを調べる）。

### 13.3 選択

`EntityView` に `[SelectionBase]` を付ける。Scene ビューで画像をクリックすると、最初に `EntityView` の GameObject（判定のハンドルを持つ `HitShapeAuthoring` も同じ GameObject に付ける）が選ばれる。同じ所をもう一度クリックすると子が選ばれるのは Unity の標準の動作である。

### 13.4 編集と保存

制作データ（JSON）を変える編集（調理台の四隅と作画の基準点のハンドル、Content ウィンドウ）は、メモリ上の値を変えて「未保存の変更」にするだけで、ファイルには書き込まない。判定形状と配置はシーンとプレハブに保存するので、この節の対象ではない（Unity の Undo と保存をそのまま使う）。

| 項目 | 内容 |
|---|---|
| 書き戻すもの | 調理台の四隅・作画の基準点のハンドルと、Content ウィンドウの値。ハンドルは調理台の絵（`FieldAuthoring`）を選んだときだけ出る。移動ツールで GameObject を動かしても、JSON は変わらない |
| 未保存の表示 | 未保存の変更がある四隅と作画の基準点のハンドルは黄色にする。Scene ビュー左上に件数と「一覧を開く」「すべて保存」「すべて取り消し」を出す |
| 変更の一覧 | Content ウィンドウの上部に、変更ごとに `visuals.json stage.artAnchor: [8,3] → [8,2.5]` の形で並べ、各行に「保存」「戻す」を置く |
| すべて保存・すべて取り消し | 未保存の変更をまとめて書き込む、またはファイルから読み直して捨てる。取り消しの前に確かめる |

変更の一覧は次のように作る。

1. 未保存のファイルごとに、読み込んだ時点のファイルの内容と、編集中の内容を整形した文字列を、それぞれ JSON のトークン（`JToken`）にする。
2. 2つを上から比べる。オブジェクトはキーごとに、同じ長さの配列は要素ごとに比べる。数だけの配列（座標など）と、長さの違う配列は1つの値として扱う。
3. 違う値ごとに、ファイル・表示用のパス・トークンのパス（`JToken.Path`。`SelectToken` で使う形）・前後の値を記録する。

1件だけを「戻す」ときは、ファイルの内容のそのパスの値で編集中の内容を置き換え、全体を読み直す。1件だけを「保存」するときは、ファイルの内容のそのパスの値を編集中の値で置き換え、DTO を通して整形してから書き込む。どちらも、パスの値が片方に無ければ消し、もう片方に無ければ足す。

保存するときは、必ず8.3の整形を通す。保存の直前に、ファイルの内容が読み込んだ時点から変わっていないか（改行をそろえて比べる）を確かめる。AI の編集や git の更新で変わっていたら書き込まず、読み込み直すかを確かめる。

### 13.5 Undo

制作データの編集を、Unity の Undo（Ctrl+Z、Mac では Cmd+Z）に載せる。

```csharp
// 保存しない ScriptableObject（HideFlags.HideAndDontSave）。編集中の3つのファイルの内容を持つ。
public sealed class ContentUndoState : ScriptableObject
{
    public string Balance = "";
    public string Visuals = "";
    public string Text = "";
}
```

1. この入れ物にはつねに編集中の内容を整形した文字列を入れておく。
2. メモリ上の値を変えたら（`MarkDirty`）、まず `Undo.RecordObject(入れ物, "制作データの編集")` を呼ぶ。このとき入れ物はまだ変更の前の内容を持っている。そのあとで入れ物を新しい内容にする。
3. `Undo.undoRedoPerformed` を受けたら、入れ物の文字列から編集中の内容を作り直し、どのファイルが未保存かを決め直す。
4. ファイルから読み直したとき（すべて取り消し、外からの変更の取り込み）は `Undo.ClearUndo(入れ物)` を呼ぶ。戻すとファイルと食い違うためである。
5. ドメインの再読み込みのあとは `Resources.FindObjectsOfTypeAll<ContentUndoState>()` で残っている入れ物を探して使う。Undo の履歴がその入れ物を指しているためである。

ハンドルのドラッグは、1回のドラッグが1つの Undo にまとまる（Unity の標準の動作）。

### 13.6 ハンドル

- 判定形状のハンドル（`HitShapeAuthoring` の CustomEditor の `OnSceneGUI`）は、中央の四角でずれ、輪郭上の点で大きさを動かす。四角と楕円は幅と奥行きを別々に動かす。値は 0.01 単位に丸める。動かした画面の位置は 12.3 の式の逆（`WorldToLocal`）で判定の座標に戻す。値は `Undo.RecordObject` を通してシーンかプレハブに保存し、プレハブのインスタンスでは `PrefabUtility.RecordPrefabInstancePropertyModifications` で上書きとして記録する。
- 四隅のハンドルは調理台の絵（`FieldAuthoring`）を選んだときに出す。作画の基準点は紫の十字で示し、同じく動かせる。
- 配置（`StageLayout`）は選んでいないときも Scene ビューに描く（`[DrawGizmo]`）。移動可能範囲は水色の線、初期位置と受け渡し口はラベルで示す。誤りがあれば範囲の線を赤にし、Inspector に `FindProblems` の結果を出す。
- `StageLayout` を選んでいるあいだは、範囲の頂点・初期位置・受け渡し口をハンドルで動かせる。動かした位置は 12.1 の逆投影で論理座標に戻し、調理台の範囲に収め、0.01 単位に丸める。値は `Undo.RecordObject` を通してシーンに保存するので、Unity の Undo がそのまま効く。受け渡し口の判定形状は、Inspector か、受け渡し口の判定輪郭の上のつまみで直す。どの受け渡し口も同じ形なので、1つのつまみを動かすとすべての受け渡し口が変わる。円は半径を、四角と楕円は幅と奥行きを別々に動かし、0.01 単位に丸める。受け渡し口の絵（13.2）も、ハンドルと一緒に動く。
- 開いているシーンに `StageLayout` が無ければ、Game のシーン所有者が GameObject に `StageLayout` を足す（Add Component）。初期値は [D09](design/D09_調理台の配置と当たり判定.md) 2章の検証用の配置で、鍋・火・虫・落下物への参照は Inspector で割り当てる。

```csharp
// 本制作では Game.TypeII（モックでは Workbench）。Game のシーンに1つ置く
public sealed class StageLayout : MonoBehaviour
{
    [SerializeField] private List<Vector2> movableArea;   // (x, y) = 真上から見た (左右, 奥行き)
    [SerializeField] private Vector2 potSpawn;
    [SerializeField] private Vector2 fireSpawn;
    [SerializeField] private List<Vector2> ports;
    [SerializeField] private HitShapeData portShape;
    [SerializeField] private HitShapeAuthoring pot;            // Game のシーンの鍋
    [SerializeField] private HitShapeAuthoring fire;           // Game のシーンの火
    [SerializeField] private HitShapeAuthoring bugPrefab;      // 虫のプレハブ
    [SerializeField] private HitShapeAuthoring icePrefab;      // 氷のプレハブ
    [SerializeField] private HitShapeAuthoring oilPrefab;      // 油のプレハブ
    public LayoutRule ToRule();
    public HitShapeSet ToShapeSet();
}
```

GameObject の位置は使わない。値は調理台の座標なので、四隅を合わせ直しても配置は動かない。受け渡し口や初期位置をそれぞれ GameObject にして移動ツールで動かす方式は採らない。ワールド座標から逆算すると、四隅を合わせ直したときにゲーム上の位置が気づかないうちにずれ、Type II が表示の値（四隅）に依存するためである。

### 13.7 画像の割り当て（D&D）

タイトルも盤面も、既存のスロットへ一度割り当てれば同じIDを使う全画面に反映する。差し替えにコード変更・JSONの手編集・Inspectorへの再登録は不要。保存した内容はEditモードのプレビューで確認し、ゲームは再生し直す。

Content ウィンドウの画像タブで、スロットの行に画像を D&D すると、art/ へのコピーと `visuals.json` の書き換えを一度に行い、すぐに保存する。

1. `visuals.json` に未保存の変更があれば、一緒に保存されることを伝えて、続けるかを確かめる。
2. 渡されたパスと art/ のパスを、どちらも絶対パスにし、NFC（`string.Normalize(NormalizationForm.FormC)`）にそろえる。macOS の Finder から渡るパスは NFD のことがあり、そろえないと「art/ の中か」の比較が一致しない。
3. art/ の中の画像なら、コピーせずに art/ からの相対パスを使う。
4. art/ の外の画像なら、`art/<スロットのカテゴリ>/<ファイル名>` にコピーする。同じ名前のファイルがあれば上書きするかを確かめる。コピーしたら `AssetDatabase.ImportAsset` で取り込む。
5. スロットの `image` を書き換えて保存する。スロットが無いとき、コピーに失敗したときはダイアログで理由を出す。成功したらウィンドウに短い通知を出し、コンソールに `[Content] <スロット ID> に art/<パス> を割り当てて保存しました。` を出す。

### 13.8 ファイルの変更の取り込み

`AssetPostprocessor.OnPostprocessAllAssets` で `Assets/Content/Resources/` の下の変更を受け取り、制作データを読み直してプレビューに知らせる。未保存の変更があるあいだに外からファイルが変わったときは、読み直さずに警告だけを出す。AI が Unity の外でファイルを編集したときは、Unity のウィンドウに戻ったときに反映される。

### 13.9 Unity 6.3 で確かめた注意点

- ラベルのない `EditorGUILayout.DelayedDoubleField` などにはラベルに `GUIContent.none` を渡す。ラベルを省くと例外が出る。
- `EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)` のあとは、それより前に読んだアセットの参照が無効になることがある。パスから読み直してから使う。

### 13.10 操作の手順

本制作では、メニュー「パラメータ・画像の調整/調整ウィンドウを開く」で調整ウィンドウを開く。この文書の「Content ウィンドウ」は調整ウィンドウのことである。

**調理台の四隅と作画の基準点を合わせる（制作データに保存する）**

1. 調理台の絵（`FieldAuthoring` を付けた GameObject）を選ぶ。絵は原点 (0, 0, 0) に置く。
2. Scene ビューで四隅の点を絵の角までドラッグし、紫の十字（作画の基準点）も合わせる。投影を作れない位置（四隅がへこむなど）には動かず、元の値のままコンソールに警告が出る。
3. 動かした点は黄色になり、未保存の変更になる。Scene ビュー左上のバーに件数が出る。
4. 「一覧を開く」で調整ウィンドウを開き、変更ごとに「保存」か「戻す」を選ぶ。まとめて扱うときは「すべて保存」か「すべて取り消し」を使う。取り消しは確かめてから行う。
5. 保存すると、8.3 の整形で `Assets/Content/Resources/` のファイルに書き込む。保存の直前にファイルが外で変わっていたら書き込まず、読み込み直すかを確かめる（13.4）。

**配置を直す（Game のシーンに保存する）**

1. Game のシーン所有者が Game のシーンを開き、`StageLayout` を選ぶ。
2. 移動可能範囲の頂点、鍋と火の初期位置、受け渡し口をドラッグする。値は論理座標に戻り、調理台に収まり、0.01 単位に丸まる。受け渡し口の判定形状は、Inspector か判定輪郭の上のつまみで直す（13.6）。
3. Inspector に `FindProblems` の結果が出る。誤りがあれば、移動可能範囲の線が赤くなる。
4. シーンを保存する。配置は未保存の変更の一覧に載らず、制作データのファイルも変わらない。

**どちらにも共通すること**

- Ctrl+Z（Mac では Cmd+Z）で戻せる。1回のドラッグが1つの Undo になる。
- 制作データを読めないときや、四隅か作画の基準点が不正なときは、D09 の仮の四隅で描き、Inspector に理由を出す。
- 保存したら、`dotnet run --project Tools/ContentTool -- validate` と `dotnet test Tests/Content.Tests` で確かめる（15.2）。

## 14. シーンとプレハブの規則

シーンとプレハブの決まり（シーン所有者、シーンに直接置くもの、インスタンスで上書きしてよい値、プレハブに保存してよい仮の値）は、チーム開発の決定事項 6.1 に従う。この章には、判定と配置に関わることだけを書く。

- 鍋と火は Game のシーンに直接置き、`HitShapeAuthoring` を付ける。虫と落下物は共有プレハブにし、プレハブに `HitShapeAuthoring` を付ける。`StageLayout` は Game のシーンに1つ置き、これらへの参照を持たせる（13.6）。
- データで決まるもの（画像・文言）はプレハブにもシーンにも保存せず、13.2 のプレビューで見せる。
- 判定の重なりは、Game のシーン所有者が Edit モードで確かめる。鍋・火・虫を移動ツールで動かすと、重なった組の輪郭が赤くなる。
- モックのメニュー「デモ/セットアップ」は、ゲームのシーンの代わり（`Assets/Scenes/Game.unity`）と虫のプレハブ（`Assets/Prefabs/Bug.prefab`）を作る、モックだけの機能である。本制作には持ち込まない。実リポジトリにはすでに `Assets/Scenes/Game.unity` があり、上書きしてしまうためである。Game のシーンへの配置は、シーン所有者が手で行う。
- この文書のメニュー名の「デモ/」はモックのもので、本制作では使わない。本制作のメニューは「パラメータ・画像の調整」、ウィンドウは「調整ウィンドウ」（タブの名前は「パラメータ・画像・文言」）とする（13.10）。

## 15. 検証とテスト

### 15.1 検査する項目

| 種類 | 内容 | 結果 |
|---|---|---|
| 構文・形 | JSON として読めるか（コメントと末尾のカンマは不可）、型、必須の項目、知らないキー | エラー |
| 書式 | 決まった整形になっているか | エラー |
| 範囲・ID | 8.2・8.4 の範囲、ID の書式と重複 | エラー |
| ファイル間の対応 | 料理・工程・必須スロット・文言の参照が一致し、未知の ID がないか。9.1 の42個の省略は許容する | エラー |
| 値の大小関係 | 適温の範囲、温度計の上下端と全適温帯の包含、炎の段階、客の反応の境目 | エラー |
| 投影 | 四隅が凸の四角形か、作画の基準点が調理台の中か | エラー |
| Tick への変換 | 秒を Tick に直したときに割り切れるか | 警告 |
| 画像 | 指す画像があるか、大文字・小文字まで一致するか、使われていない画像が無いか | 警告 |
| ダミー | 画像が割り当てられていないスロット（9.1 で省略した装飾用スロットを含む） | 情報 |

判定形状と配置はシーンとプレハブにあるので、この検証の対象ではない。誤りは Inspector に出す（11.2・11.5）。

検証の結果は、種類を表すコード（`missing-slot`・`unused-image` など）と、該当する箇所へ移るためのキーを持つ。「使われていない画像」の警告は、人が割り当てを外したときにも出る。割り当ての保存に失敗したかどうかは、コンソールの `[Content]` のログで確かめる。

### 15.2 実行のしかた

検証のロジックは Unity に依存しない C# にあり、同じものをコマンドと Content ウィンドウの「検証」タブから呼ぶ。Unity でプロジェクトを開いているあいだは batch mode で同じプロジェクトを開けないので、検証とテストは `dotnet` で行う。

| コマンド | 内容 |
|---|---|
| `dotnet run --project Tools/ContentTool -- validate` | 検証する。エラーがあれば終了コード 1 |
| `dotnet run --project Tools/ContentTool -- format` | 3つのファイルを整形し直す |
| `dotnet run --project Tools/ContentTool -- fix` / `prune` | 足りないスロットと文言を補う／使われなくなったものを消す |
| `dotnet run --project Tools/ContentTool -- fix-and-prune` | 不足と余剰が混在するときに、両方を一度に直す |
| `dotnet run --project Tools/ContentTool -- schema` | DTO から Schema を作り直す |
| `dotnet test Tests/Content.Tests` | 実際のデータに検証エラーが無いこと、Schema が最新であること、検証が典型的な誤りを見つけること |
| `dotnet test Tests/Core.Tests` | 判定と配置の計算（11.7） |

- `fix`・`prune`・`fix-and-prune`・`format` と Editor の保存は、`Assets/Content/Resources/.content-write.lock` で互いに排他する。変更が0件でもロックを取り、読み込んだときの3ファイルと変わっていないことを確かめる。ほかの処理がロックを持っているときや、読み込んだ後に内容が変わったときは保存しない。
- 強制終了などでロックが残ったときは、書き込みが実行中でないことを確かめてから、ロックのファイルだけを手で消す。退避ファイル（`.*.bak`・`.*.during-restore`）は復元に要ることがあるので消さない。これらのファイルは Git の対象から外す。
- 補完・整理で書き換えるファイルの既存の数値が、読み書きで丸められる場合は保存しない。`format` は丸めた値で書き直す。
- 終了コードは、成功が 0、検証・入出力のエラーが 1、使い方の誤りが 2。

## 16. コードの置き場所

| モック | 本制作の置き場所 | 中身 |
|---|---|---|
| `Hackathon26Win07.Core` | `Game.Core` | `Vec2`、`HitShape`、`ConvexPolygon`、`GameRules`、`HitShapeSet`、`LayoutRule`、`SpawnIds` |
| `Hackathon26Win07.Content` | `Infrastructure.Content` の中の、Unity に依存しないフォルダ（`Data/`） | DTO、整形（`ContentJson`）、変換（`RulesBuilder`）、検証（`ContentValidator`）、3ファイルにまたがる編集（`ContentEditing`）、Schema の生成、`SlotCatalog`、`TextCatalog` |
| （モックでは Editor の `ContentHub` が兼ねる） | `Infrastructure.Content` | `Resources.Load` で読み、検証し、`IGameRulesProvider`・`ISpriteResolver`・`IUiTextReader` を実装する。`RootLifetimeScope` の `RegisterContent()` で登録する |
| `Hackathon26Win07.Workbench` の表示用データ | `Contracts.Game` | `PresentationCatalog`、`StageVisualRule`、`SlotVisual`、`PresentationRules` |
| `Hackathon26Win07.Workbench` | `Game.TypeIII` | `EntityView`、`EntityVisual`、`StageProjection`、`Linear2`、`SortingLayers`、`FieldAuthoring` |
| `StageLayout`・`HitShapeAuthoring`・`HitShapeData`（モックでは `Hackathon26Win07.Workbench`） | `Game.TypeII` | 判定形状と配置の部品。`RegisterTypeII(sessionId, seed)` が `StageLayout` を登録し、Type II が `HitShapeSet` と `LayoutRule` にして Core に渡す |
| `Hackathon26Win07.EditorTools` | `EditorTools`（`Assets/Program/EditorTools/`、Editor 専用。議題1） | `ContentStore`、`ContentUndoState`、`ContentWindow`、`EditorPreview`、`ContentSceneBar`、`HitShapeAuthoringEditor`、`StageLayoutEditor`、`SpriteResolver`、`ContentAssetPostprocessor`、各 CustomEditor、`WorkbenchMenu`（「デモ/セットアップ」は除く。14章） |
| `Tools/Hackathon26Win07.ContentTool` | `Tools/ContentTool` | 検証・整形・Schema の生成、補完・整理（`fix`・`prune`・`fix-and-prune`）のコマンド |
| `Tests/Hackathon26Win07.Tests`（xUnit） | `Tests/Content.Tests`（NUnit） | `Tests/Core.Tests` と同じ書き方にする |

- `Data/` フォルダは Unity の API を使わない。`Tests/Content.Tests` と `Tools/ContentTool` は、このフォルダと `Game.Core` のソースをそのままコンパイルする。どちらも C# 9.0 に制限する。
- `Infrastructure.Content` が起動時に一度だけ3つのファイルを読んで検証し、エラーがあれば内容をログに出す。検証後に `GameRules` を作り、そのインスタンスを `StageVisualRule` に渡して `PresentationCatalog` を組み立てる。
- Type II は `IGameRulesProvider.GetRules()` で `GameRules` を受け取り、`StageLayout` から作った `HitShapeSet`、`LayoutRule`、Seed と一緒に `GameSimulation` に渡す。
- Type IIとType IIIには同じGame Scopeの配置と形状を渡す。[D09](design/D09_調理台の配置と当たり判定.md) の並びで口の位置を参照する。
- [#124](https://github.com/traP-jp/h26w_07/issues/124) の移行では [#115](https://github.com/traP-jp/h26w_07/pull/115) を維持し、W14の投影部分とテストを先行公開する。両方の取り込み後、W40担当が後続PRでEditorToolsからGame.TypeIIIを参照して重複計算を削除する。Undo・保存・ハンドルはEditor専用とする。実行時からEditorToolsは参照しない。
- Type III は Root Scope に登録した `PresentationCatalog` を直接受け取る。Presenter が Core の公開状態から位置を求めて、`EntityView` に表示するもの・重なり順・歪みを渡す。

モックと本制作では、次の点が違う。

| 項目 | モック | 本制作 |
|---|---|---|
| 値の説明と検査 | 独自の属性（`Doc`、`ValueRange`、`UsedBy` など） | `Description`・enum・検証のコード（8.3） |
| テスト | xUnit、1つのプロジェクト | NUnit、`Tests/Core.Tests` と `Tests/Content.Tests` |
| `GameRules` の項目名 | `SessionTicks` など | 契約（D05）で決める名前（`DurationTicks` など） |
| 制作データの読み込み | Editor の `ContentHub` がファイルを読む | 実行時は `Infrastructure.Content`、Edit モードは Editor のコード |

## 17. AI が作業するとき

- 制作データは、JSON をファイルとして直接編集する。編集したら `validate` と `dotnet test` を実行し、エラーが無いことを確かめてから作業を終える。
- 整形が崩れたら `format` で直す。JSON にはコメントを書かない。値の説明は DTO に書く。
- 料理や工程を足したら `fix` で足りないスロットと文言を補う。使われなくなったものは `prune` で消す。不足と余剰が混在するときは `fix-and-prune` を使う。補った文言は ID やキーと同じ仮の値なので、実際の文言に書き換える。
- 料理や工程の ID を変えるときは、`fix`・`prune` を使わない（画像の割り当てと文言が引き継がれない）。8.6 の「ID の変更」（`ContentEditing` の改名）で行う。
- DTO を変えたら `schema` で Schema を作り直す。
- 初期位置は `SpawnIds` に追加する。スロットと文言キーはD05 §5の各定義元に追加し、`SlotCatalog` の寸法と `TextCatalog` の検証対象を揃える。判定を持つものを足すときは、`HitShapeSet` に項目を足す。
- シーンとプレハブは Unity を通して操作し（議題11）、チーム開発の決定事項 6.1 と14章の規則に従う。AI に頼んだ人に当てはまる決まりを、AI にも当てはめる。判定形状と配置もシーンとプレハブにあるので、同じく Unity を通して変える。
- 人が Unity Editor で制作データを編集しているあいだは、同じファイルを編集しない。重なったときは、13.4 の確認が保存を止める。
- Editor のコードを書いたら、Unity の DLL を参照してコンパイルを確かめる。Unity を閉じているときは batch mode でメソッドを実行して動作を確かめ、確認用に置いたスクリプトは消す。
