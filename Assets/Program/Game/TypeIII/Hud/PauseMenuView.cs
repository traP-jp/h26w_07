using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 一時停止メニューの View（W16）。Game の上に重ねる共有 Prefab（Assets/Prefabs/Game/PauseMenu.prefab）。
    // ボタン3つ（再開・設定を開く・タイトルへ戻る）の押下を PauseMenuPresenter へ渡し、表示の出し入れだけをする。
    // uGUI のボタンは拡大縮小されない時間で動くので、timeScale 0 の間も押せる（architecture.md 8.2）。
    // 絵（Figma「v2 カプセル統一」の停止メニュー、W74）は、共有の画像ではなく PauseMenuArt が実行時に作る。作った絵はこの View が持ち、
    // 作り直すとき・破棄するときに消す。
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] Canvas canvas;
        // メニューの見た目の根。GameObject 自体は常に有効にしておき、ここだけを出し入れする
        [SerializeField] GameObject panel;
        // 白い面・枠・右下の影を1枚に描いた絵（Box の最初の子 Frame）。面は箱より影の分だけ右と下へはみ出す
        [SerializeField] Image window;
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

        // 作った Texture と Sprite の持ち主はこの View。共有の画像（Root が持つスロットの絵）は使わないので、混ざらない
        readonly List<UnityEngine.Object> _generated = new List<UnityEngine.Object>();

        // パネルの枠とボタン3つの4状態の絵を作って入れる。作り直すときは、前に作った絵を先に消す。
        // ボタンの絵は影も含めて1枚で、状態の切り替えは uGUI の SpriteSwap に任せる（当たりはボタン本体の透明な面だけ）
        public void ShowArtwork()
        {
            ReleaseArtwork();
            window.type = Image.Type.Sliced;
            window.sprite = Keep(PauseMenuArt.Panel());
            foreach (var button in new[] { resumeButton, settingsButton, exitButton })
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

        public void SetLabels(string resume, string settings, string exit)
        {
            _resumeLabel = resumeButton.GetComponentInChildren<TMP_Text>(true);
            _settingsLabel = settingsButton.GetComponentInChildren<TMP_Text>(true);
            _exitLabel = exitButton.GetComponentInChildren<TMP_Text>(true);
            SetCaption(_resumeLabel, resume);
            SetCaption(_settingsLabel, settings);
            SetCaption(_exitLabel, exit);
        }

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
        }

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
