# Type IIのテスト

[テスト一覧](README.md)

通常Tick・営業制御の実行と、確定した状態・事象の配信を検証します。

## W11　Type II・実行

担当Issue　[#51](https://github.com/traP-jp/h26w_07/issues/51)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W11-01` | EditMode | Readerを取得失敗→無操作成功の順に設定し、経過Tickの増分が0→1になる。入力イベントだけを増やしてもStep回数は増えない。 |
| `W11-02` | EditMode | Tick直前にPauseを要求すると入力取得0回でPausedになる。実行中に要求した場合は現在のTickのみ完了し次の取得前に停止する。 |
| `W11-03` | PlayMode | 停止中に複数の周期を経過させて再開する。停止時間分の追いつき処理がなく、最初の通常更新で最新Stateを使う。 |
| `W11-04` | EditMode | 短い営業を終了させ、最終結果の引渡し前にDriverが停止している。追加の周期やResumeでTickと結果件数は増えない。 |

## W12　Type II・配信

担当Issue　[#52](https://github.com/traP-jp/h26w_07/issues/52)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W12-01` | EditMode | 初期購読で現在のWorldとStatus、事象0件を確認して共通の履歴を空にする。Statusが変わり事象A・Bを含む1遷移を配信し、履歴が正確にWorld→Status→A→Bとなる。A・Bの各コールバックで新しいWorldとStatusを読める。同値Statusの再通知は要求しない。 |
| `W12-02` | EditMode | 途中から購読すると最新状態が届き、過去のA・Bは0件。購読解除後は新しい通知が届かない。 |
| `W12-03` | EditMode | 短い営業の通常終了で正しいSessionIdと確定結果を1回Submitする。Pause・Resume・途中退出の各経路では0回。 |
