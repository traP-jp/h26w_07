# docs/

設計書・仕様書の正本は [fken57/h26w_07_docs_with_ai](https://github.com/fken57/h26w_07_docs_with_ai) にある。この `docs/` には、その写しを置く。

## 写しのファイル

写しの中身は書き換えない。直したいときは、正本のリポジトリに Issue か PR を出し、取り込まれたらここへコピーし直す。

| このリポジトリ | 正本のファイル | 正とする範囲 |
|---|---|---|
| [spec.md](spec.md) | `26冬ハッカソン07班 仕様書（要件定義）.md` | ゲームの実装範囲・ルール |
| [architecture.md](architecture.md) | `26冬ハッカソン07班 アーキテクチャ設計書 2.0.md` | 機能分割・依存関係・状態管理・Lifecycle |
| [team-development.md](team-development.md) | `26冬ハッカソン07班 チーム開発の決定事項と事前準備.md` | 開発手順・運用 |
| [graphics-order.md](graphics-order.md) | `26win_07 グラフィック発注書.md` | 画像の納品仕様 |
| [controller.md](controller.md) | `コントローラ定義書.md` | 自作コントローラの機器側の仕様と、Unity との境界 |
| [content-editor.md](content-editor.md) | `26冬ハッカソン07班 制作データ管理設計書.md` | 制作データの形・Editor のツール・当たり判定と配置 |
| [team-development-supplement.md](team-development-supplement.md) | `merge-from-h26w_07/team-development-supplement.md` | team-development.md の、このリポジトリでの具体形（リポジトリの事実、DOTween、asmdef の参照表、Action Map、DI の登録メソッド、画面の比率と Canvas） |

- コピー元: `31026ad`（2026-12-11「Merge pull request #3」）
- 正本では、補足は `merge-from-h26w_07/` に置かれていて、正本の文書への合成を待っている。合成されたら、この表の正本のファイルを書き換える。
- 写しの中のリンクは正本のファイル名のまま。たとえば spec.md の `コントローラ定義書.md` へのリンクは、ここでは controller.md を開く。
- 文書どうしが食い違うときは、AI も人も独断で決めず、影響を受ける担当者に確認する（team-development.md 冒頭・9）。

## 同期のしかた

1. 正本のリポジトリの最新を取得する。
2. 上の表のとおりにファイル名を変えて、`docs/` に上書きコピーする。
3. このファイルのコピー元のコミットを更新する。

`merge-from-h26w_07/contracts.md` は写さない。このリポジトリでは契約の草案を置かず、契約は Design の Issue で決める（team-development.md 8.1）。
