# 制作データの検証と JSON Schema の更新

リポジトリのルートで .NET SDK を使います。Unity の起動は不要です。

```sh
dotnet run --project Tools/ContentTool -- schema
git diff -- Assets/Content/Schema
dotnet test Tests/Content.Tests
dotnet run --project Tools/ContentTool -- validate
```

`schema` は `Assets/Program/Infrastructure/Content/Data` の DTO から
`Assets/Content/Schema` に balance、visuals、text の3種類の Schema を生成します。
ファイルは UTF-8、BOM なし、改行 LF です。DTO の変更と生成結果は一緒にコミットしてください。
`validate` はファイルを書き換えず、エラーがあれば終了コード 1 を返します。
整形だけを直す場合は3ファイルを揃えてから `dotnet run --project Tools/ContentTool -- format` を使います。

## 検査の分担

- JSON Schema は VS Code の入力補完用です。既存の Newtonsoft.Json のコントラクトを使い、
  キー名、必須・省略・null の区別、数値の表現範囲、列挙値と標準の Description 属性を反映します。
  独自属性や追加の Schema ライブラリは使いません。
- 既存の CI の content ジョブで Content.Tests が3ファイルの生成結果をバイト単位で比較します。
  validate は DTO の読込、ID の重複、数値の範囲、ファイル間の参照、整形を検査します。
  温度計の上下端は必須の数値です。上下端の順序と全工程の適温帯の包含は RulesBuilder が検査します。
- 画像の未割当は情報、未納・大文字小文字の不一致・未使用は警告、未知のスロットや文言はエラーです。
- UI の飾り用スロット（`SlotCatalog` の `OptionalSizes`）は `visuals.json` に無くてもエラーにせず、既定値で補って未割当と同じ情報を出します。ほかのスロットの欠落はエラーです。
- 本番データの検証では `balance.json`、`visuals.json`、`text.json` の3ファイルが必須です。
  複数が同時に欠けていても、ファイルごとに `missing-file` エラーを報告します。

CLI と Editor の検証タブからは ContentValidator.ValidateDirectory に Resources フォルダのパスを渡します。
ValidateCatalog はディスクへの保存前にデータ自体を調べるための部分検査です。
検証結果の Key は該当項目への移動に使えます。例として core.dishes[0].baseScore、
title.logo.scale があります。辞書のドットを含むキーは ui['ui.start'] や
field['belt.left'].scale のように表し、JObject.SelectToken で参照します。
料理の dish.fried_rice.cooking は実際の階層のままです。画像の相対パスは両側を NFC に正規化し、大文字と小文字は区別します。

仕様書16章の調整値は既存の DTO に従います。18章の未決事項について値や ID を追加しません。
移動範囲や判定形状は Scene と Prefab の管理対象なので、生成する Schema には含みません。
