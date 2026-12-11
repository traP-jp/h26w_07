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

- コピー元: `818b5eb`（2026-12-11「docs: approve D01 hybrid push/pull development workflow」）
- content-editor.md は、正本に追加する PR（fken57/h26w_07_docs_with_ai#2）の版を写している。マージされたら写し直す。
- 写しの中のリンクは正本のファイル名のまま。たとえば spec.md の `コントローラ定義書.md` へのリンクは、ここでは controller.md を開く。
- 文書どうしが食い違うときは、AI も人も独断で決めず、影響を受ける担当者に確認する（team-development.md 冒頭・9）。

## このリポジトリだけにある文書

| ファイル | 内容 |
|---|---|
| [team-development-supplement.md](team-development-supplement.md) | team-development.md を、このリポジトリの実際の構成に合わせて具体化したもの（リポジトリの事実、DOTween、asmdef の参照表、Action Map、DI の登録メソッド）。正本に取り込まれた項目は消す |
| [contracts.md](contracts.md) | 継ぎ目（Contracts）の草案。Design の Issue（D02〜D05）で合意した内容に合わせて直す。D02・D08 の決定（つまみは相対入力で、`HasKnob`・入力方式の切り替えは要求しない）はまだ反映していない |

## 同期のしかた

1. 正本のリポジトリの最新を取得する。
2. 上の表のとおりにファイル名を変えて、`docs/` に上書きコピーする。
3. このファイルのコピー元のコミットを更新する。
4. 補足（team-development-supplement.md）のうち、正本に取り込まれた項目を消す。
