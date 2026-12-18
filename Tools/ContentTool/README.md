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

## 不足の補完と余剰の整理

実行前に編集内容を保存し、実行後に3ファイルの差分を確認してください。

- `dotnet run --project Tools/ContentTool -- fix` は不足した画像スロットと文言を補います。
- `dotnet run --project Tools/ContentTool -- prune` は使われなくなったスロットと文言を削除します。画像ファイルは残ります。
- 不足と余剰が混在し、両方を直す場合は `dotnet run --project Tools/ContentTool -- fix-and-prune` を指定します。片方だけの操作でエラーが残ると保存しません。

料理・工程の ID 変更にこれらのコマンドを使わないでください。旧 ID の画像割り当てと文言は新 ID に引き継がれません。
改名には ContentEditing の改名操作を使います。補完した文言は ID またはキーを使った仮の値です。
画像は未割当で、pivot は中央、scale は 1、影は鍋と虫だけです。保存後に実際の文言と絵に合わせて調整してください。

成功は終了コード 0、検証・入出力エラーは 1、使い方の誤りは 2 です。
保存時には変更が0件でも同じ Resources の書き込みロックを取得し、読み込み時の3ファイルと再照合します。
ほかの保存・整形がロックを保持中の場合や、読み込み後に内容が変わった場合は失敗します。
ロックの案内が出たら、まず Unity と CLI の書き込み処理が終わるまで待ってください。
強制終了後に残った場合に限り、同じ作業場所で書き込みが実行中でないことを確認し、
`Assets/Content/Resources/.content-write.lock` だけを手動で削除して再実行します。
`.*.bak` と `.*.during-restore` は復元に必要な場合があるため削除しないでください。
補完・整理で書き換えるファイルの既存数値が読み書きで丸められる場合、該当キーを表示して保存を中止します。
ほかのエディターなど、この排他に参加しない書き込みや電源断まで保護するものではありません。
復元に失敗したときは、表示された退避先と現在のファイルの両方を保全してください。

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
