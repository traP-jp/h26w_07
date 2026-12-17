using System;
using Hackathon26Win07.Contracts.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 一時停止メニューの View（W16）。Game の上に重ねる共有 Prefab（Assets/Prefabs/Game/PauseMenu.prefab）。
    // ボタン3つ（再開・設定を開く・タイトルへ戻る）の押下を PauseMenuPresenter へ渡し、表示の出し入れだけをする。
    // uGUI のボタンは拡大縮小されない時間で動くので、timeScale 0 の間も押せる（architecture.md 8.2）。
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] Canvas canvas;
        // メニューの見た目の根。GameObject 自体は常に有効にしておき、ここだけを出し入れする
        [SerializeField] GameObject panel;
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

        // 画像は Root が共有しているので、ここでは破棄しない
        public void ShowArtwork(ISpriteResolver images)
        {
            window.sprite = images.GetSprite(CommonSlotIds.PanelWindow);
            var normal = images.GetSprite(CommonSlotIds.TitleButton);
            var selected = images.GetSprite(CommonSlotIds.TitleButtonSelected);
            var states = new SpriteState
            {
                highlightedSprite = selected,
                selectedSprite = selected,
                pressedSprite = images.GetSprite(CommonSlotIds.TitleButtonPressed),
                disabledSprite = images.GetSprite(CommonSlotIds.TitleButtonDisabled)
            };
            foreach (var button in new[] { resumeButton, settingsButton, exitButton })
            {
                button.image.sprite = normal;
                button.spriteState = states;
            }
        }

        public void SetLabels(string resume, string settings, string exit)
        {
            resumeButton.GetComponentInChildren<TMP_Text>(true).text = resume;
            settingsButton.GetComponentInChildren<TMP_Text>(true).text = settings;
            exitButton.GetComponentInChildren<TMP_Text>(true).text = exit;
        }

        public void SetVisible(bool visible) => panel.SetActive(visible);

        // 設定画面を開いている間は、メニューのボタンを押せなくする
        public void SetInteractable(bool interactable)
        {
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
