# Infrastructureのテスト

[テスト一覧](README.md)

設定・最高得点の保存、Scene遷移、音声の再生をサービスごとに検証します。

## W26　Infrastructure・設定

担当Issue　[#66](https://github.com/traP-jp/h26w_07/issues/66)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W26-01` | EditMode | BGMとSEをそれぞれ0・1に設定し、片方の変更で他方が変わらない。感度の更新が感度の購読者に届く。 |
| `W26-02` | EditMode | 記録用の保存先で変更だけなら書込なし、Saveで最新値を保存する。書込み失敗時はfalseが返る。 |
| `W26-03` | PlayMode | 隔離したキーで保存後に設定サービスを再生成し、BGM・SE・感度の3値を復元する。テスト用キーだけを後始末する。プロセス終了後の永続性はW30-05で検証する。 |

## W27　Infrastructure・記録

担当Issue　[#67](https://github.com/traP-jp/h26w_07/issues/67)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W27-01` | EditMode | 既存100に99・100・101を別々に提出し、保存回数は0・0・1。101のみ新記録でPrevious=100、Current=101。 |
| `W27-02` | EditMode | 新記録の保存失敗でSaveFailedがtrue。リセット保存の失敗ではResetがfalse。 |
| `W27-03` | PlayMode | テスト用キーへ記録し再読込で同じ得点を得る。リセット成功後に再読込すると0で、他の設定キーを維持する。プロセス終了後の永続性はW30-05で検証する。 |

## W28　Infrastructure・遷移

担当Issue　[#68](https://github.com/traP-jp/h26w_07/issues/68)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W28-01` | EditMode | 3つの遷移要求を記録用ロード先へ渡し、それぞれ対応したSceneだけを指定する。 |
| `W28-02` | EditMode | ロード失敗と開始前キャンセルを再現しFailedとCanceledが返る。続く有効な要求が完了する。 |
| `W28-03` | PlayMode | 検証用の呼出元から本番の遷移契約でStart→Game→Result→Startを進み、各成功時に対象Sceneを利用できる。通しの寿命確認はB09と共有する。 |

## W29　Infrastructure・音声

担当Issue　[#69](https://github.com/traP-jp/h26w_07/issues/69)

| ケース | 検証方法 | 入力・操作と期待結果 |
|---|---|---|
| `W29-01` | EditMode | 異なる仮IDをBGMとSEに指定し、対応した出力先へ各1回渡る。BGM停止で新しいSE要求が妨げられない。 |
| `W29-02` | PlayMode | 再生中にBGM音量を0、次に1へ変え、SE設定が維持される。SE側も独立して両端を確認する。 |
| `W29-03` | 手動 | 仮音源で再生・停止・Scene往復を行い、指定音が聞こえ、再生系の二重化がない。調理ループの開始・停止の重複で再始動や例外がなく、ループの停止はBGMと単発SEに干渉しない。 |
