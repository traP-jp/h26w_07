# docs/

設計書・仕様書の正本は [fken57/h26w_07_docs_with_ai](https://github.com/fken57/h26w_07_docs_with_ai) にある。この `docs/` には、その写しを置く。

> **暫定（2026-12-18〜）**：fken57 の不在中は、moppu599 が正本を決め、[moppu599/h26w_07_docs_with_ai の main](https://github.com/moppu599/h26w_07_docs_with_ai) を暫定の正本とする。この写しもそこから取る。fken57 の復帰後、暫定の正本の変更は本家へまとめて反映する。

## 写しのファイル

写しの中身は書き換えない。直したいときは、正本のリポジトリに Issue か PR を出し、取り込まれたらここへコピーし直す。

| このリポジトリ | 正本のファイル | 正とする範囲 |
|---|---|---|
| [spec.md](spec.md) | `26冬ハッカソン07班 仕様書（要件定義）.md` | ゲームの実装範囲・ルール |
| [architecture.md](architecture.md) | `26冬ハッカソン07班 アーキテクチャ設計書 2.0.md` | 機能分割・依存関係・状態管理・Lifecycle |
| [team-development.md](team-development.md) | `26冬ハッカソン07班 チーム開発の決定事項と事前準備.md` | 開発手順・運用 |
| [graphics-order.md](graphics-order.md) | `26win_07 グラフィック発注書.md` | 画像の納品仕様 |
| [sound-order.md](sound-order.md) | `26win_07_サウンド発注書_草案.md` | サウンド発注書（草案）。BGM・SEの使用場面と音源の共有方法 |
| [controller.md](controller.md) | `コントローラ定義書.md` | 自作コントローラの機器側の仕様と、Unity との境界 |
| [content-editor.md](content-editor.md) | `26冬ハッカソン07班 制作データ管理設計書.md` | 制作データの形・Editor のツール・当たり判定と配置 |
| [team-development-supplement.md](team-development-supplement.md) | `26冬ハッカソン07班 チーム開発の補足（実リポジトリ）.md` | team-development.md の、このリポジトリでの具体形（リポジトリの事実、DOTween、asmdef の参照表、Action Map、DI の登録メソッド、画面の比率と Canvas、CI） |
| [design/](design/) | `design/` | 各 Design の契約・判断理由・確認項目。承認状況は各文書と対応する Issue で確認する |
| [extension-ideas.md](extension-ideas.md) | `26冬ハッカソン07班 拡張案（検討用）.md` | 拡張案（検討用）。採用・優先順位・対象バージョンは未定 |

- コピー元は [暫定の正本の 30cfb86](https://github.com/moppu599/h26w_07_docs_with_ai/tree/30cfb86)（2026-12-29。moppu599 の決定による暫定の正本の変更を含む）。
- v1.0 に入っていない、v1.1 で作る予定の決定も含む：客の上半身と氷で弱った炎の絵（仕様書 12 章・12.2）、タイトルから開く設定の重ね方（13 章）、最高得点の更新の演出（3 章）、納品した料理の皿（12.2・グラフィック発注書 `dish.plate`）、営業の終わりの「Finish!」（12.4）、客欄の枠と皿の残り時間の円（12.1）、BGM は営業中だけ（サウンド発注書）、タイトルのボタンの3段と「操作方法」（3 章）、練習（チュートリアル）の設計（`design/tutorial/`）、営業中の操作の案内（アーキテクチャ設計書 5.2 の `IInputActivityReader`・D03 の `WorldState.CanInteract`・グラフィック発注書 `ui.hint.controller`・`ui.hint.mouse`）、結果画面の背景（グラフィック発注書 `ui.result_backdrop`）、ベルトを口ごとにまっすぐ置いて縦だけ縮めることと左の口の箱（D07・グラフィック発注書 `field.belt.*`・`field.port_left`・制作データ管理設計書 12.2）、Type III が皿の制限時間など表示に要るルールの値を `IGameRulesProvider` から読み取ること（D05-3 の例外）。
- 写しの本文には正本のファイル名が残る。日本語名のリンクを開くときは、上の対応表かコピー元を使う。`design/` 内のファイル名は正本と同じ。
- 文書どうしが食い違うときは、AI も人も独断で決めず、影響を受ける担当者に確認する（team-development.md 冒頭・9）。

## 同期のしかた

1. 正本のリポジトリの最新を取得する。
2. 上の表に従ってルートの9文書を改名し、`design/` は同じディレクトリ構成で、同一コミットから `docs/` にコピーする。
3. コピー元のコミットへのリンクと日付を更新し、各文書の内容がそのコミットと一致することを確認する。
