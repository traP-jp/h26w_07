# コントローラ定義書

自作コントローラとUnityの境界を定める。入力契約はアーキテクチャ設計書2.0の6章、採用理由と実機確認手順は [D08](design/D08_自作つまみと火力入力.md) を参照する。

## 機器・実装

- Raspberry Pi Pico H、3端子可変抵抗、ブレッドボード、方向スイッチ（アーケードレバー）。
- CircuitPython、usb_hid、adafruit_hid。
- 方向スイッチはUSB HIDキーボードの方向キーとして扱う。つまみは現在位置を絶対値で渡す。USB HIDの絶対軸と方向キーの併用を候補とし、機器側の対応と両OSでの認識を確認する。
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
| 自作つまみ | 現在位置の絶対値（時計回りで増加） | Windowsで確認した候補は `<HID::Raspberry Pi CircuitPython HID>/stick/x` |
| 市販マウスのホイール | 上で正、下で負の相対値 | `<Mouse>/scroll/y` |

MoveはValue／Vector2（2D Vector Composite）を候補とする。つまみは静止中でも現在位置を取得できることを確認する。Action Map名・軸のパス・Actionの設定は実機の認識結果に合わせる。

## 信号処理

- アナログ読み取り0〜65535、ポーリング10ms（100Hz）。
- 機器側はADCの端点校正とノイズ対策を行う。起動・再接続時には、回さなくても現在位置を取得できるようにする。位置の送信形式・分解能・静止時の許容誤差は実機で確認する。
- Type Iは校正済みの位置を0〜1に正規化し、`SetPowerTarget` に渡す。最小値の0と未取得の `null` を区別する。つまみの回転をホイール差分に変換しない。
- つまみが未接続または有効値取得前の場合だけ、市販マウスのスクロール量をType Iで正規化し、ホイール感度を適用して `AddPowerDelta` に渡す。OSごとの値は実測する。
- 接続・切断・再開時の設定火力はD08の確認表に従う。氷による実効火力の変化を機器側に反映する必要はない。

## Windows実測（2026-12-16、#81）

- CircuitPython 11.0.0、USB HID JoystickのReport ID 4、Xは符号なし16 bitリトルエンディアンの下位12 bit（0〜4095）。GP26の校正範囲は320〜65152。4回平均と平滑化、前回値との差が4を超えたときの更新、端点での即時反映、静止時約100 msごとの再送を使う。
- Unity 6000.3.18f1 / Input System 1.19.0で、この機器の標準処理にはX=1792〜2303を一律0とするデッドゾーンがある。実測した軸に限り、処理前の値vを `Clamp01((v+1)/2)` で変換するとX/4095に一致する。最初の軸報告までと切断後は `null`。最小値0は有効。
- 共有のFire/Knobは実測時点で未割当。検証用のGame Scopeが所有する複製で上記パスを確認した。方向は矢印キーで送る。軸の報告後の切断で右移動が止まることと、鍋役のWが継続することは別々の実機試行で確認した。同時押しの確認には仮想機器を使った。WindowsでPicoとPCが同じKeyboardにまとまり、軸の報告後にPicoを切断すると、その営業画面では押していたPC側の矢印も一度離すまで無効になる。この制約はWindowsで入力元を区別できない場合に限り許容する。適用条件と測定結果は[D08の第3・4節](design/D08_自作つまみと火力入力.md)を参照。

元資料は2026-12-11共有の「コントローラ定義書.md」。同日のD08でつまみの出力方式を絶対値に改訂した。
