# コントローラ定義書

自作コントローラの機器側仕様とUnityとの境界。D02・D08の参照資料。ゲームの操作・判定は要件定義を正とし、具体的な契約・実機検証条件は各Issueで確定する。

## 機器・実装

- Raspberry Pi Pico H、3端子可変抵抗、ブレッドボード、方向スイッチ（アーケードレバー）。
- CircuitPython、usb_hid、adafruit_hid。
- USB HIDのキーボード＋マウス複合デバイスとして動作。市販のキーボードとマウスで代用可能。
- 部品候補：[1](https://www.sengoku.co.jp/mod/sgk_cart/detail.php?code=EEHD-4KTK#)、[2](https://www.sengoku.co.jp/mod/sgk_cart/detail.php?code=EEHD-664V)、[3](https://www.askul.co.jp/p/XR97734/)。

| 部品 | Picoピン |
|---|---|
| 可変抵抗の両端 | GND、3V3(OUT) |
| 可変抵抗の中央 | GP26（ADC0、0〜3.3V） |
| 上／下／左／右 | GP2／GP3／GP4／GP5 とGND（内部プルアップ、押下LOW） |

## 入力割り当て

| 物理操作 | HID出力 | Unity Input Systemのバインド |
|---|---|---|
| 上 | Keycode.UP_ARROW | `<Keyboard>/upArrow` |
| 下 | Keycode.DOWN_ARROW | `<Keyboard>/downArrow` |
| 左 | Keycode.LEFT_ARROW | `<Keyboard>/leftArrow` |
| 右 | Keycode.RIGHT_ARROW | `<Keyboard>/rightArrow` |
| 時計回り | wheel > 0 | `<Mouse>/scroll/y` |
| 反時計回り | wheel < 0 | `<Mouse>/scroll/y` |

MoveはValue／Vector2（2D Vector Composite）、DialはPass Through／Axisを候補とする。元資料のAction Map名Playerは機器側資料の例である。D02で承認した役割別入力契約に合わせ、実際のAction Mapの具体名・設定は入力実装時に整合させる。

## 信号処理

- アナログ読み取り0〜65535、ポーリング10ms（100Hz）。
- 全可動域100ステップを基準とし、THRESHOLD=655を調整初期値とする（初期案の1500より後段の100ステップ仕様を優先）。
- 1回のHID送信は−127〜127の範囲。端数保持・ノイズ対策は機器側で確認する。
- 正規化した1ステップにつき火力0.01を基準とする。OS／Input Systemが返すスクロール値は実測で確認する。
- D02で入力契約を承認済み。Type Iで正規化・感度適用したPowerDeltaをSessionで累積し、CoreがTick単位で火力を更新する。切断・再接続だけでは火力を変更しない。停止時・停止中のDeltaは破棄する。物理端点とゲーム内火力の初期値・実機の整合確認はD08で行う。

元資料：2026-12-11共有の「コントローラ定義書.md」。入力仕様の重複を整理した版。
