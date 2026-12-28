# 共通フォント（W47、#220）

全画面が使う TextMeshPro の Static Font Asset と、ふち・影のマテリアルプリセット。
共通フォント管理者は moppu599。`Assets/Fonts/` と `Assets/TextMesh Pro/` は管理者だけが変える。

## 書体の記録

| 項目 | 見出し | 数字 | 本文 | ポップ |
|---|---|---|---|---|
| 用途 | 料理名・台詞・客の反応・ボタン | 残り時間・得点など | 小さい文字・本文・エラー文 | ボタンの文字・見出し・項目名（v1.1 のタイトル・停止メニュー・営業結果・設定） |
| Font Asset | `Heading SDF` | `HudNumber SDF` | `Body SDF` | `Pop SDF` |
| 書体 | くらむぼん（Kuramubon） | Londrina Solid Black | Zen Maru Gothic Bold | Mochiy Pop One |
| 版 | 1.02 | 1.002 | 1.001 | 2.000 |
| 著作者 | Yoshikawa Kinomi（フロップデザイン）、The Dela Gothic Project Authors | The Londrina Solid Authors（Marcelo Magalhães） | The Zen Maru Gothic Project Authors（Yoshimichi Ohira） | The Mochiypop Project Authors |
| 入手元 | <https://www.flopdesign.com/freefont/kuramubon.html> の配布 zip | <https://github.com/marcelommp/Londrina-Typeface>（著作権表記にある URL） | <https://github.com/googlefonts/zen-marugothic>（著作権表記にある URL） | <https://github.com/google/fonts/tree/main/ofl/mochiypopone> |
| 元のファイル（`Source/`） | `Kuramubon.otf` | `LondrinaSolid-Black.ttf` | `ZenMaruGothic-Bold.ttf` | `MochiyPopOne-Regular.ttf` |
| SHA-256 | `15638fee24b4d9d428b9c580742659e6831043c62404668cf78435bca14dd06b` | `8c63a15e3fa34e0b362abeb903944a2bd45e71b1efa122486c0a47e295eae06f` | `fe24426b9c8b5523a0146a8235c8674eccf0493af354a53ec895c3596d9eb745` | `9e009430e1316c271a5f34759c6b65fc343c4e806f193042528887e7235a92c6` |
| ライセンス（`Licenses/`） | `OFL_Kuramubon.txt` | `OFL_LondrinaSolid.txt` | `OFL_ZenMaruGothic.txt` | `OFL_MochiyPopOne.txt` |
| 予約名（Reserved Font Name） | 指定なし | **「Londrina Solid」** | 指定なし | 指定なし |

この文書で「見出し」「数字」「本文」と書くときは、それぞれ `Heading SDF`・`HudNumber SDF`・`Body SDF` を指す。

- ライセンスは4つとも SIL Open Font License 1.1。ゲームに同梱・再配布でき、著作権表記とライセンスの文を添える必要がある（条件2）。フォントだけを売ることはできない（条件1）。
- 元のファイルは、入手したまま変えていない。Font Asset は形式を変えた派生物なので、予約名を使えない（条件3）。**Font Asset・アトラス・マテリアルの名前に Londrina を使わない。**
- くらむぼんの著作権表記は、配布元の `OFL.txt`（Yoshikawa Kinomi と The Dela Gothic Project Authors の2行）と、フォントの中（The Dela Gothic Project Authors, flopdesign.com）で少し違う。配布元がこの組で配っているので、どちらも書き換えずに載せている。
- 配布元の希望によるクレジット: フォント：くらむぼん <https://www.flopdesign.com/freefont/kuramubon.html>
- `Licenses/` はゲームのビルドに入らない。**配布版には、4つの OFL の文を別に添える。**
- Static の Font Asset は元のファイルを実行時に参照しないので、`Source/` もビルドに入らない。

## TMP の付属ファイル（`Assets/TextMesh Pro/`）

- Unity 6000.3.18f1 の `com.unity.ugui` 2.0.0 に付属する TMP Essential Resources から、使う10ファイルだけを入れた。見本（Examples & Extras）、LiberationSans、EmojiOne などは入れていない。Unity の更新で入れ直すときも、丸ごと取り込まない。
- 変えたのは `TMP Settings` の2か所だけ。既定フォントを `Body SDF`、既定スプライトをなしにした。
- ライセンスは共通フォントの OFL ではなく、`com.unity.ugui` の `LICENSE.md`（Unity Companion License）に従う。

## 収録している字

| Font Asset | 一覧 | 収録数 | 無い字 |
|---|---|---|---|
| `Heading SDF` | `CharacterSets/common.txt`（2,638字） | 2,630 | `‖` `〓` `゛` `゜` `＋` `＾` `｀` `￣` |
| `HudNumber SDF` | `CharacterSets/number.txt`（95字） | 95 | なし |
| `Body SDF` | `CharacterSets/common.txt` | 2,628 | `―` `Å`（U+212B） `ゕ` `ゖ` `剝` `塡` `頰` `＄` `－` `～` |
| `Pop SDF` | `CharacterSets/common.txt` | 2,563 | 記号75字（表の下に書く） |

- `Pop SDF` は 60pt・余白6で作る。無い75字は、次の記号。
  `‖` `†` `‡` `‰` `※` `℃` `Å`（U+212B） `⇒` `⇔` `∀` `∂` `∃` `∇` `∈` `∋` `√` `∝` `∞` `∠` `∧` `∨` `∩` `∪` `∫` `∬` `∴` `∵` `∽` `≒` `≠` `≡` `≦` `≧` `≪` `≫` `⊂` `⊃` `⊆` `⊇` `⊥` `⌒` `■` `□` `▲` `△` `▼` `▽` `◆` `◇` `○` `◎` `●` `◯` `★` `☆` `♭` `♯` `〒` `〓` `゛` `゜` `＂` `＃` `＄` `＇` `＊` `－` `＜` `＞` `＾` `＿` `｀` `｜` `￣` `￥`
  75字のうち68字は `Heading SDF` で補う。見出しにも無い7字（`‖` `〓` `゛` `゜` `＾` `｀` `￣`）は、既定フォントの `Body SDF` で出る。
- `common.txt` は、英数字、ひらがな・カタカナ、JIS X 0208 の1区・2区の記号、全角の英数字・記号、常用漢字（2010年）、`text.json` の全文字、料理の文言で使いそうな常用外の字。
- `number.txt` は、半角の英数字・記号（U+0020〜U+007E）。
- 無い字は TMP の Fallback で補う。`HudNumber SDF` → `Heading SDF`、`Body SDF` → `Heading SDF`、`Pop SDF` → `Heading SDF`。
- `Heading SDF` には Fallback を設定しない。本文と互いに補わせると循環するため。TMP が最後に探す既定フォント（TMP Settings の `Body SDF`）で出る。
- **TMP Settings の既定フォントを `Body SDF` から変えない。** 変えると見出しの8字と `Pop SDF` の上の7字が出なくなり、`SharedFontTests` が落ちる。
- 見出しの8字と、数字の `×` は、元のファイルに登録はあるが正しく出ない（8字は中身が空、`×` は四角に斜め線の仮の形）。Font Asset に入れると補われなくなるので、入れない。
- 見出しの8字をふち付きのプリセットで使うと、補う本文の Padding が小さいので、ふちと影が細くなる。ふち付きの `＋` が要るときは、半角の `+` を使う。
- 数字の `×` も、ふち付きのプリセットで使うと、補う見出しの書体ではふちと影が少し細くなる（計算では、得点の大きさでふちが 7.2px から約 6.1px、影が 12px から約 10.3px）。欠けたり切れたりはしない。
- 常用漢字の `𠮟`（U+20B9F）は、どの Font Asset にも入っていない（見出し・数字・本文の書体に無い。Mochiy Pop One のファイルには登録があるが、`common.txt` に無いので収録していない）。許容字体の `叱`（U+53F1）を使う。
- `▶` は4書体のどれにも無い。文字ではなく画像を使う。

## ふちと影のプリセット

TMP のふちは字の大きさに比例して太る。決まった見た目では、ふちは字の大きさによらず 7.2px なので、使う大きさごとにプリセットを分けた。
**文字の大きさに合うものを選ぶ。** 表に無い大きさの文字には近いものを使い、太さが合わなければ管理者に連絡する。

大きさ・ふち・影は 3840×2160 の px（1600×900 のモックの 2.4 倍）。影は右と下へ同じ長さだけずらし、ぼかさない。

| プリセット（`Materials/`） | 使う文字 | 大きさ | ふち | 影 |
|---|---|---|---|---|
| `Heading SDF - Outline` | 料理名 | 71.8 | 7.2 | 10.2 |
| `Heading SDF - Outline 91` | 鍋の台詞 | 91.2 | 7.2 | 10.2 |
| `Heading SDF - Outline 65` | 客の反応 | 64.8 | 7.2 | 10.2 |
| `Heading SDF - Outline 80` | 今はどの画面でも使っていない（元は停止メニューのボタン。材質・定義・試験は残す） | 80 | 7.2 | なし |
| `HudNumber SDF - Outline` | 得点 | 93.6 | 7.2 | 12 |
| `HudNumber SDF - Outline 145` | 営業の残り時間 | 145.1 | 7.2 | 12 |
| `HudNumber SDF - Outline 62` | 注文の残り時間 | 61.8 | 7.2 | 12 |
| `HudNumber SDF - Outline Signal` | 開始の合図（Ready?・GO!） | 330・540 | 字の高さの5% | 字の高さの9.5%、真下だけ |

- ふちと影の色は `#3A22A6`。`Outline Signal` だけは `#39239E`。
- `Outline Signal` は、ふちと影を字の大きさに比例させるので、2つの大きさで共用する。出た瞬間に白く光らせるため、字の色は文字側の Vertex Color（`#FFD056`）で付ける。
- 見出しは、字の色を文字側の Vertex Color で付ける（料理名は白、台詞と客の反応は `#F27D9A`）。
- 数字（`Outline Signal` を除く）は、字の色 `#FFD28E` がプリセットに入っている。Vertex Color は白のままにする。
- 本文、`Pop SDF`、ふちの無い見出しは、プリセットを使わず Font Asset のマテリアルのまま使い、色は Vertex Color で付ける。例外は、停止メニューの3つのボタンの文字だけ（次の項目）。
- **例外：停止メニューの3つのボタン（設定・タイトルへ戻る・再開）の文字のふち。** 管理者の moppu599 が 2026-12-29 に認めた。ほかの画面でふちが要るときは、今までどおり管理者にプリセットを頼む。
  - `PauseMenuView` が画面の絵を作るときに、`Pop SDF` のマテリアルを1つ複製してふちを付け、3つの文字で共有する。共通のマテリアルは書き換えない。
  - 字の大きさは 72、ふちの色は `#FFFAF1`、影は無し。ふちは字の外側へ 6 を狙うが、TMP の上限のため実際は約 5.85（単位は上の表と同じ）。字の色 `#3A22A6` は Vertex Color で付ける。
  - 複製は `PauseMenuView` が持ち、絵を作り直すときと、`PauseMenuView` が破棄されるときに消す。
  - `HudArtTests` の `W47_表示した後も文字は共通のマテリアルを使う` は、HUD と停止メニューのほかの文字に広がらないことを確かめる。操作の案内と練習の文字、ほかの画面（タイトル・設定・営業結果など）はこの試験の対象外なので、同じ作り方を足していないかはレビューで見る。

## 字を足す・作り直す（管理者だけ）

1. 足す字を `CharacterSets/common.txt`（数字は `number.txt`）に書く。UTF-8、BOM なし。改行以外の字は、空白も含めてすべて収録対象になる。並び順は問わない。
2. 次のどちらかで作り直す。設定は `Assets/Program/EditorTools/SharedFontDefinition.cs` にある。
   - メニュー「パラメータ・画像の調整 > 共通フォントを作り直す（管理者だけ）」
   - `Unity -batchmode -nographics -quit -projectPath . -executeMethod Hackathon26Win07.EditorTools.SharedFontBuilder.BuildAll`
3. 正しく出ない字（書体に無い、中身が空、仮の箱、アトラスに入り切らない）があると、その書体のファイルを書き換える前に失敗し、どの字かを表示する。書体のせいなら `KnownMissing` に足し、入り切らないなら Sampling を下げる。`国` のようにもともと四角い字が箱と判定されたら、形を見てから `SharedFontGlyphCheck` の `SquareCharacters` に足す。
4. EditMode テストの `SharedFontTests` を通す。
5. 既にあるアセットは消さない。中身だけを置き換えるので、GUID と fileID は変わらず、Prefab の参照も切れない。保存するのは作り直した Font Asset とプリセットだけで、編集中のほかのアセットは保存しない（道具は `AssetDatabase.SaveAssets()` を使わず `SaveAssetIfDirty` で保存する。`SharedFontToolsDoNotSaveAllAssets` が確かめる）。
6. 見出し・本文・`Pop SDF` は1つ約35MBあり、作り直すたびに履歴が増える。値が決まってから1回だけコミットする。
