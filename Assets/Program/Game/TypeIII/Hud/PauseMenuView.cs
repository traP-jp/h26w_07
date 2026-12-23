using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 一時停止メニューの View（W16）。Game の上に重ねる共有 Prefab（Assets/Prefabs/Game/PauseMenu.prefab）。
    // 見出しの帯（ゲームを中断中）と、ボタン3つ（見た目の上から 設定・タイトルへ戻る・再開）の押下を PauseMenuPresenter へ渡し、表示の出し入れだけをする。
    // uGUI のボタンは拡大縮小されない時間で動くので、timeScale 0 の間も押せる（architecture.md 8.2）。
    // 絵（Figma「停止メニュー v3」、W84）は、共有の画像ではなく PauseMenuArt が実行時に作る。作った絵と、ボタンの文字の縁取り用の材質は
    // この View が持ち、作り直すとき・破棄するときに消す。
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] Canvas canvas;
        // メニューの見た目の根。GameObject 自体は常に有効にしておき、ここだけを出し入れする
        [SerializeField] GameObject panel;
        // 白い面・枠・右下の影を1枚に描いた絵（Box の最初の子 Frame）。面は箱より影の分だけ右と下へはみ出す
        [SerializeField] Image window;
        // 見出しの帯（Box の子 Header）と、その中の白い文字。どちらも入力を受け取らない
        [SerializeField] Image headerBand;
        [SerializeField] TMP_Text headerLabel;
        [SerializeField] Button resumeButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button exitButton;

        public Canvas Canvas => canvas;
        public Button ResumeButton => resumeButton;
        public Button SettingsButton => settingsButton;
        public Button ExitButton => exitButton;
        public bool IsVisible => panel.activeSelf;

        void Awake()
        {
            UseMainCamera();
        }

        // シーンの Main Camera が Awake の後に有効になる場合に備えて、Start でもう一度確かめる
        void Start() => UseMainCamera();

        void UseMainCamera()
        {
            // Screen Space - Camera のキャンバスは、カメラが空の間 renderMode が Overlay を返すので、renderMode では判定しない
            if (canvas != null && canvas.worldCamera == null)
            {
                canvas.worldCamera = Camera.main;
            }
        }

        // 作った Texture・Sprite・Material の持ち主はこの View。共有の画像（Root が持つスロットの絵）は使わないので、混ざらない
        readonly List<UnityEngine.Object> _generated = new List<UnityEngine.Object>();

        // パネルの枠・見出しの帯・ボタン3つの4状態の絵を作って入れ、ボタンの文字に縁取りの材質を付ける。作り直すときは、前に作った物を先に消す。
        // ボタンの絵は影も含めて1枚で、状態の切り替えは uGUI の SpriteSwap に任せる（当たりはボタン本体の透明な面だけ）
        public void ShowArtwork()
        {
            ReleaseArtwork();
            window.type = Image.Type.Sliced;
            window.sprite = Keep(PauseMenuArt.Panel());
            headerBand.type = Image.Type.Sliced;
            headerBand.sprite = Keep(PauseMenuArt.HeaderBand());
            foreach (var button in new[] { settingsButton, exitButton, resumeButton })
            {
                int height = Mathf.RoundToInt(((RectTransform)button.transform).rect.height);
                var selected = Keep(PauseMenuArt.Button(height, PauseButtonLook.Selected));
                button.image.sprite = Keep(PauseMenuArt.Button(height, PauseButtonLook.Normal));
                button.spriteState = new SpriteState
                {
                    highlightedSprite = selected,
                    selectedSprite = selected,
                    pressedSprite = Keep(PauseMenuArt.Button(height, PauseButtonLook.Pressed)),
                    disabledSprite = Keep(PauseMenuArt.Button(height, PauseButtonLook.Disabled))
                };
            }
            ApplyLabelOutline();
        }

        Sprite Keep(Sprite sprite)
        {
            _generated.Add(sprite.texture);
            _generated.Add(sprite);
            return sprite;
        }

        void ReleaseArtwork()
        {
            foreach (var asset in _generated)
            {
                if (asset != null) Destroy(asset);
            }
            _generated.Clear();
        }

        void OnDestroy() => ReleaseArtwork();

        // 見出しの字間と大きさは Prefab の値（12・80）のまま、文言だけを入れる
        public void SetLabels(string heading, string resume, string settings, string exit)
        {
            headerLabel.text = heading;
            _resumeLabel = LabelOf(resumeButton);
            _settingsLabel = LabelOf(settingsButton);
            _exitLabel = LabelOf(exitButton);
            SetCaption(_resumeLabel, resume);
            SetCaption(_settingsLabel, settings);
            SetCaption(_exitLabel, exit);
        }

        static TMP_Text LabelOf(Button button) => button.GetComponentInChildren<TMP_Text>(true);

        // ボタンの文字を入れ、字間を文字数で決める。Prefab の固定値（0）には頼らない。
        static void SetCaption(TMP_Text label, string value)
        {
            label.characterSpacing = ButtonSpacing(value);
            label.text = value;
        }

        // ボタンの文字の字間（TMP の characterSpacing。1 = 字の大きさの 1%）を、表示する文字の数で決める（W82、#218）。
        // 2〜3字は 12、4字は 8、5字以上は 5。0〜1字は決まりが無いので 0。記号 ⚠ は絵の代わりなので数えない。
        // Package ごとに同じ決まりの関数を1つずつ置く（Package どうしは参照しない）。
        internal static float ButtonSpacing(string value)
        {
            int count = 0;
            foreach (char c in value ?? string.Empty)
                if (c != '\u26A0' && c != '\uFE0F' && !char.IsLowSurrogate(c)) count++;
            return count >= 5 ? 5f : count == 4 ? 8f : count >= 2 ? 12f : 0f;
        }

        // ---- ボタンの文字の縁取り（W84、#218） ----
        // Figma は #FFFAF1 の 6px の線を字の輪郭の中心に引き、字の内側を隠している。見えるのは外側の 3px だけなので、Canvas では字の外側へ 6。
        // 共通フォント（Pop SDF の材質）は変えない決まりなので、実行時に材質の複製を1つ作り、3つのボタンの文字で共有する。
        const float LabelOutlineEdge = 6f;
        const float LabelFontSize = 72f;
        static readonly Color LabelOutline = new Color(0xFF / 255f, 0xFA / 255f, 0xF1 / 255f, 1f);

        // 縁取りの太さ（TMP の _OutlineWidth と _FaceDilate に同じ値を入れる）。
        // 式は SharedFontBuilder と同じで、edge ÷ 字の大きさ × サンプリングの大きさ ÷ (2 × 余白)。Pop SDF（60・余白 6）で 6÷72×60÷12≒0.417。
        // 字の内側へも同じだけ広がるので、字を同じだけ太らせて外側だけに出す。
        // TMP は「太字の分（_WeightNormal・_WeightBold の大きいほう ÷ 4）+ 字の太り + 縁取り」が 1 を超えると全体を縮めるので、
        // 超えない最大の (1 − 太字の分) ÷ 2 を上限にする（Pop SDF で 0.40625、Canvas で約 5.85）。
        internal static float OutlineWidth(float edge, float fontSize, float samplingPointSize, float atlasPadding, float weight)
        {
            float wanted = edge / fontSize * samplingPointSize / (2f * atlasPadding);
            return Mathf.Min(wanted, (1f - weight) / 2f);
        }

        // 縁取りの材質を作り、3つのボタンの文字へ付ける。材質を替えたら、文字の余白（メッシュの padding）も計算し直す
        void ApplyLabelOutline()
        {
            var labels = new[] { LabelOf(settingsButton), LabelOf(exitButton), LabelOf(resumeButton) };
            // 元は常に共通フォントの材質。前に付けた複製（この後に消える）を元にしない
            var font = labels[0].font;
            var source = font.material;
            ShaderUtilities.GetShaderPropertyIDs();
            float weight = Mathf.Max(source.GetFloat("_WeightNormal"), source.GetFloat("_WeightBold")) / 4f;
            float width = OutlineWidth(LabelOutlineEdge, LabelFontSize, font.faceInfo.pointSize, font.atlasPadding, weight);

            var material = new Material(source) { name = "PauseMenu Label Outline", hideFlags = HideFlags.HideAndDontSave };
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            // 共通フォントの縁取りの材質（Heading SDF - Outline など）は、どれも OUTLINE_ON と UNDERLAY_ON を一緒に持つ。
            // 書き出しで残るシェーダーの組み合わせがその組なので、同じ組にしておく。影は付けない（色を透明にして、太さ・ずらしも 0）
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(LabelOutline.r, LabelOutline.g, LabelOutline.b, 0f));
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, LabelOutline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, width);
            ShaderUtilities.UpdateShaderRatios(material);
            _generated.Add(material);

            foreach (var label in labels)
            {
                label.fontSharedMaterial = material;
                label.UpdateMeshPadding();
            }
        }

        // 開いたときは再開を選んでおく（キーボード・コントローラの操作の起点）。選ぶだけで、押したことにはしない。
        // 閉じるときは選びを外す。選んだままにすると、次に開いたときの選び直しが「もう選ばれている」として無視される
        public void SetVisible(bool visible)
        {
            bool opening = visible && !panel.activeSelf;
            if (!visible)
            {
                ResetLabels();
                ClearSelection();
            }
            panel.SetActive(visible);
            if (opening) SelectResume();
        }

        void SelectResume()
        {
            if (EventSystem.current == null || !resumeButton.IsActive() || !resumeButton.IsInteractable()) return;
            resumeButton.Select();
        }

        void ClearSelection()
        {
            var events = EventSystem.current;
            if (events == null) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(panel.transform)) events.SetSelectedGameObject(null);
        }

        // Button 本体と当たり判定は固定する。ホバー・選択・押下は uGUI の SpriteSwap と同じ状態で描く。
        // 営業の停止中も UI は反応させる。入力や画面遷移をアニメーションの終了で待たせない。
        TMP_Text _resumeLabel;
        TMP_Text _settingsLabel;
        TMP_Text _exitLabel;

        void Update()
        {
            if (!panel.activeInHierarchy || _resumeLabel == null) return;
            float delta = Time.unscaledDeltaTime;
            AnimateLabel(resumeButton, _resumeLabel, delta);
            AnimateLabel(settingsButton, _settingsLabel, delta);
            AnimateLabel(exitButton, _exitLabel, delta);
        }

        // 文字の色は #3A22A6（Prefab と同じ）。使えない間は Figma の無効の文字色 #918BB5
        static readonly Color LabelInk = new Color(0x3A / 255f, 0x22 / 255f, 0xA6 / 255f, 1f);
        static readonly Color LabelDisabled = new Color(0x91 / 255f, 0x8B / 255f, 0xB5 / 255f, 1f);

        static void AnimateLabel(Button button, TMP_Text label, float delta)
        {
            label.color = button.IsInteractable() ? LabelInk : LabelDisabled;
            if (!button.IsInteractable()) return;
            var image = button.image;
            var shown = image.overrideSprite;
            var states = button.spriteState;
            bool changed = shown != null && shown != image.sprite;
            bool pressed = changed && shown == states.pressedSprite;
            bool selected = changed && (shown == states.selectedSprite || shown == states.highlightedSprite);
            float target = pressed ? 0.94f : selected ? 1.08f : 1f;
            var rect = label.rectTransform;
            float current = rect.localScale.x;
            if (current == target) return;
            float rate = pressed ? 48f : 28f;
            float next = Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * delta));
            rect.localScale = Vector3.one * (Mathf.Abs(next - target) < 0.001f ? target : next);
        }

        void OnDisable() => ResetLabels();

        void ResetLabels()
        {
            if (_resumeLabel == null) return;
            _resumeLabel.rectTransform.localScale = Vector3.one;
            _settingsLabel.rectTransform.localScale = Vector3.one;
            _exitLabel.rectTransform.localScale = Vector3.one;
        }

        // 設定画面を開いている間は、メニューのボタンを押せなくする
        public void SetInteractable(bool interactable)
        {
            if (!interactable) ResetLabels();
            resumeButton.interactable = interactable;
            settingsButton.interactable = interactable;
            exitButton.interactable = interactable;
            if (interactable) RestoreSelection();
        }

        // 設定を閉じて押せるように戻したら、開いた元の「設定」を選び直す（キーボード・コントローラの起点。M05-B1）。
        // interactable を戻した後に選ぶ（戻す前だと押せないので選ばれない）。設定が使えなければ再開
        void RestoreSelection()
        {
            var events = EventSystem.current;
            if (events == null || !panel.activeInHierarchy) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null)
            {
                foreach (var button in new[] { resumeButton, settingsButton, exitButton })
                {
                    if (selected == button.gameObject && Usable(button)) return;
                }
            }
            if (Usable(settingsButton)) settingsButton.Select();
            else if (Usable(resumeButton)) resumeButton.Select();
        }

        static bool Usable(Button button) => button.IsActive() && button.IsInteractable();

        // 退出が確定した後は「タイトルへ戻る」だけを残し、再試行できるときに選択する。
        public void ShowExitOnly(bool canRetry)
        {
            resumeButton.interactable = settingsButton.interactable = false;
            resumeButton.gameObject.SetActive(false);
            settingsButton.gameObject.SetActive(false);
            exitButton.interactable = canRetry;
            if (canRetry) exitButton.Select();
        }

        // 押下を受け取る。戻り値を Dispose すると受け取りをやめる
        public IDisposable BindResume(Action onClick) => Bind(resumeButton, onClick);

        public IDisposable BindSettings(Action onClick) => Bind(settingsButton, onClick);

        public IDisposable BindExit(Action onClick) => Bind(exitButton, onClick);

        static IDisposable Bind(Button button, Action onClick)
        {
            if (onClick == null)
            {
                throw new ArgumentNullException(nameof(onClick));
            }
            UnityEngine.Events.UnityAction action = () => onClick();
            button.onClick.AddListener(action);
            return new Listener(button, action);
        }

        sealed class Listener : IDisposable
        {
            Button _button;
            readonly UnityEngine.Events.UnityAction _action;

            public Listener(Button button, UnityEngine.Events.UnityAction action)
            {
                _button = button;
                _action = action;
            }

            public void Dispose()
            {
                if (_button != null)
                {
                    _button.onClick.RemoveListener(_action);
                }
                _button = null;
            }
        }
    }
}
