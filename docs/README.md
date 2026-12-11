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

- コピー元: `01c37bc`（2026-12-10「開発要件をアーキテクチャ2.0に統合」）
- 文書どうしが食い違うときは、AI も人も独断で決めず、影響を受ける担当者に確認する（team-development.md 冒頭・9）。

## このリポジトリだけにある文書

| ファイル | 内容 |
|---|---|
| [team-development-supplement.md](team-development-supplement.md) | team-development.md を、このリポジトリの実際の構成に合わせて具体化したもの（リポジトリの事実、DOTween、asmdef の参照表、Action Map、DI の登録メソッド）。正本に取り込まれた項目は消す |
| [contracts.md](contracts.md) | 継ぎ目（Contracts）の草案。Design の Issue（D02〜D05）で合意した内容に合わせて直す |

## 同期のしかた

1. 正本のリポジトリの最新を取得する。
2. 上の表のとおりにファイル名を変えて、`docs/` に上書きコピーする。
3. このファイルのコピー元のコミットを更新する。
4. 補足（team-development-supplement.md）のうち、正本に取り込まれた項目を消す。
