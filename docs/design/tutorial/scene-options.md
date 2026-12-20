# 練習のシーン構成と試作からの引き継ぎ

[T00 の決定（2026年12月20日）](https://github.com/traP-jp/h26w_07/issues/323#issuecomment-7877862237) により、v1.1 は **Game を共用** し、統合先を `moppu599/main2-staging` とする。[入場と退出の契約案](contracts.md) に採用方針を反映した。以下は決定前の [設計案 911166f](https://github.com/fken57/h26w_07_docs_with_ai/blob/911166fa3a23c68c17b4632d76bc2b5d8cf4f9b2/design/tutorial/contracts.md) と [試作 29f6645](https://github.com/traP-jp/h26w_07/tree/29f66451116b8052a0c2e34187a0a065c03487ab) の比較記録。v1.0 の仕様と出荷条件は維持する。

## 受け取りと温度説明の順序

[設計案の進行表](https://github.com/fken57/h26w_07_docs_with_ai/blob/911166fa3a23c68c17b4632d76bc2b5d8cf4f9b2/design/tutorial/scenario.json) と [試作の進行表](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Resources/Tutorial/scenario.json) の同じ段階を比較した。試作では先に食材を受け取り、皿を持ったまま適温帯を見る。

| 段階 | 設計案 911166f | 試作 29f6645 |
|---|---|---|
| S05 | 温度と適温帯 | 注文の確認 |
| S06 | 注文の確認 | 受け取り。達成条件は `pickedUp` |
| S07 | 受け取り。達成条件は `pickedUp` | 適温帯の確認 |
| S08 | 強火と焦げの説明 | 温度・強火・焦げの説明。説明中から鍋・火・火力を操作 |

進行表・文面・スキーマと実行条件の更新は [文書 PR #50](https://github.com/fken57/h26w_07_docs_with_ai/pull/50) で扱う。S06 で操作せずに受取済みにならないこと、S07 では皿を保持して調理を止めること、S08 では説明中の操作と補助時間の計測開始を区別することが照合点になる。この順序はどちらのシーン構成でも使える。

## シーンをどこで分けるか

[統合後の main 8e20693](https://github.com/traP-jp/h26w_07/blob/8e20693e3b654e40c75c3a56152e182b870c3dc4/Assets/Program/Contracts/Common/SceneNavigation.cs) の `ISceneNavigator` の行き先は Start、Game、Result の3つ。試作もこの3つを使う。

| 確認点 | Game を共用する試作 | Tutorial を分ける設計案 |
|---|---|---|
| 入場 | [StartPresenter](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/Start/StartPresenter.cs) が検証後に `PracticeRequest.Pending` を立てて Game へ進む。遷移失敗時は要求を取り消す。 | Start から Tutorial への遷移を追加し、専用の `TutorialLifetimeScope` で起動する。 |
| 初期化・データ | [TypeIIRegistration](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/Game/TypeII/TypeIIRegistration.cs) が要求を一度消費する。[PracticeData](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/Game/TypeII/PracticeData.cs) は Type II から Resources を読む。 | Infrastructure.Content が `ITutorialRepository` を実装し、練習用のシナリオと文面を渡す。 |
| 進行と表示 | [FixedTickDriver](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/Game/TypeII/FixedTickDriver.cs) が `PracticeTick` と通常の `Step` を切り替える。[IPracticeOutput](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/Contracts/Game/PracticeOutput.cs) から Core の `PracticeLesson` を参照する。 | Tutorial.Model が進行を持つ。Type II は実行方針を読み、更新前後の状態と事象を通知する。Core にシナリオや表示文を渡さない。 |
| 終了 | [GameSessionLifetime](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Program/CompositionRoot/GameSessionLifetime.cs) で入力と演出を終了し、次の Game または Start に移る。 | 練習用の Scope を破棄し、Game または Start へ進む。 |

**採用方針**　盤面・入力・HUD の設定を Game に集約する。入場要求は一度だけ消費し、遷移失敗時は取り消す。進行は Tutorial.Model、読込は Infrastructure.Content、入力と更新の仲介は Type II が担当する。

## 試作から引き継ぐ作業

| 対象 | 引き継ぐものと確認項目 |
|---|---|
| [T01](https://github.com/traP-jp/h26w_07/issues/324)・[T08](https://github.com/traP-jp/h26w_07/issues/331) | 入場要求、完了後の二択、途中退出の経路。選んだ構成に合わせて公開型・参照方向・DI を確定し、開始直行と練習からの本番移行を分けて検査する。 |
| T02・T03・T05・T07 | [既存の Core 試験](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Tests/Core.Tests/PracticeLessonTests.cs) を起点に、半量停止、妨害ごとの再試行、再加熱、押し直し、補助時間の境界を追う。通常営業は同じ乱数種と入力列で比較する。 |
| T04・T06 | 進行表と文面を分離したまま、読込失敗からの復帰、機器別案内、文字の収録と重なりを確認する。 |
| [T09](https://github.com/traP-jp/h26w_07/issues/332)〜T11 | [試作の通し試験](https://github.com/traP-jp/h26w_07/blob/29f66451116b8052a0c2e34187a0a065c03487ab/Assets/Tests/PlayMode/TutorialFlowTests.cs) を起点に、練習結果の非保存、通常営業180秒、結果送信1回、再入場時の入力・音の重複を確認する。初見二人での試遊は別に記録する。 |

[契約と検証項目 V01〜V08](contracts.md) ｜ [作業一覧](issues.md) ｜ [設計案の概要](README.md)

この表は担当割り当てや着手承認を変更しない。設計と公式 Dependencies を照合し、試作と重複する実装を避ける。
