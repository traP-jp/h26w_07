# 子パッケージ別テスト一覧

開発リポジトリ `traP-jp/h26w_07` の実装Issue（#41〜#80、#125〜#127）から、入力・操作と期待結果をまとめました。実装PRでは元のケースIDを使って実行結果を記録します。仕様や合格条件の更新は各ページの担当Issueで確認してください。[テスト設計の完了条件 #28](https://github.com/traP-jp/h26w_07/issues/28)・[Coreの担当と分割方針 #40](https://github.com/traP-jp/h26w_07/issues/40)

| パッケージ・担当領域 | 実装Issue | ケース数 |
|---|---|---:|
| [Core / Board](core-board.md) | [#41](https://github.com/traP-jp/h26w_07/issues/41)、[#44](https://github.com/traP-jp/h26w_07/issues/44)、[#45](https://github.com/traP-jp/h26w_07/issues/45) | 6 |
| [Core / Cooking](core-cooking.md) | [#41](https://github.com/traP-jp/h26w_07/issues/41)、[#42](https://github.com/traP-jp/h26w_07/issues/42)、[#44](https://github.com/traP-jp/h26w_07/issues/44)、[#45](https://github.com/traP-jp/h26w_07/issues/45) | 14 |
| [Core / Order・Rules・Random](core-order.md) | [#43](https://github.com/traP-jp/h26w_07/issues/43)、[#46](https://github.com/traP-jp/h26w_07/issues/46) | 12 |
| [Core / GameSimulation](core-simulation.md) | [#47](https://github.com/traP-jp/h26w_07/issues/47) | 23 |
| [Type I・Session](input.md) | [#48](https://github.com/traP-jp/h26w_07/issues/48)、[#49](https://github.com/traP-jp/h26w_07/issues/49)、[#50](https://github.com/traP-jp/h26w_07/issues/50) | 12 |
| [Type II](driver.md) | [#51](https://github.com/traP-jp/h26w_07/issues/51)、[#52](https://github.com/traP-jp/h26w_07/issues/52) | 7 |
| [Type III](presentation.md) | [#53](https://github.com/traP-jp/h26w_07/issues/53)、[#54](https://github.com/traP-jp/h26w_07/issues/54)、[#55](https://github.com/traP-jp/h26w_07/issues/55)、[#56](https://github.com/traP-jp/h26w_07/issues/56)、[#57](https://github.com/traP-jp/h26w_07/issues/57)、[#58](https://github.com/traP-jp/h26w_07/issues/58) | 29 |
| [Start](start.md) | [#59](https://github.com/traP-jp/h26w_07/issues/59)、[#60](https://github.com/traP-jp/h26w_07/issues/60) | 7 |
| [Result](result.md) | [#61](https://github.com/traP-jp/h26w_07/issues/61)、[#62](https://github.com/traP-jp/h26w_07/issues/62)、[#63](https://github.com/traP-jp/h26w_07/issues/63) | 9 |
| [Settings](settings.md) | [#64](https://github.com/traP-jp/h26w_07/issues/64)、[#65](https://github.com/traP-jp/h26w_07/issues/65) | 8 |
| [Infrastructure](infrastructure.md) | [#66](https://github.com/traP-jp/h26w_07/issues/66)、[#67](https://github.com/traP-jp/h26w_07/issues/67)、[#68](https://github.com/traP-jp/h26w_07/issues/68)、[#69](https://github.com/traP-jp/h26w_07/issues/69) | 12 |
| [Composition Root](composition.md) | [#70](https://github.com/traP-jp/h26w_07/issues/70)、[#71](https://github.com/traP-jp/h26w_07/issues/71)、[#72](https://github.com/traP-jp/h26w_07/issues/72)、[#73](https://github.com/traP-jp/h26w_07/issues/73)、[#74](https://github.com/traP-jp/h26w_07/issues/74) | 24 |
| [Infrastructure.Content・Editor](content-editor.md) | [#78](https://github.com/traP-jp/h26w_07/issues/78)、[#79](https://github.com/traP-jp/h26w_07/issues/79)、[#80](https://github.com/traP-jp/h26w_07/issues/80) | 11 |
| [制作データの調整](tuning.md) | [#75](https://github.com/traP-jp/h26w_07/issues/75)、[#76](https://github.com/traP-jp/h26w_07/issues/76)、[#77](https://github.com/traP-jp/h26w_07/issues/77) | 9 |
| [表示契約と共通素材取得](display-contracts.md) | [#125](https://github.com/traP-jp/h26w_07/issues/125)、[#126](https://github.com/traP-jp/h26w_07/issues/126)、[#127](https://github.com/traP-jp/h26w_07/issues/127) | 10 |
| **合計** | **43件** | **193** |

C01〜C07の55ケースは `dotnet test Tests/Core.Tests/Core.Tests.csproj` で確認します。L0は営業全体、L1は機能群の接続、L2は個別規則です。Unity側は各行にEditMode・PlayMode・手動などの検証方法を記載しています。

[開発基盤の確認項目](foundation.md)には、B01〜B11の完了条件を収録しています。上表のケース数はC01〜C07・W08〜W41・W42-A・W42-Bに付番されたものです。
