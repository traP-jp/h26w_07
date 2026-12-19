using System;
using System.Linq;
using System.Reflection;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Result
{
    public sealed class ResultView : MonoBehaviour
    {
        [SerializeField] Text titleLabel;
        [SerializeField] Text successLabel;
        [SerializeField] Text failureLabel;
        [SerializeField] Text averageQualityLabel;
        [SerializeField] Text scoreLabel;
        [SerializeField] Text highScoreLabel;
        [SerializeField] Text score;
        [SerializeField] Text highScore;
        [SerializeField] Text success;
        [SerializeField] Text failure;
        [SerializeField] Text averageQuality;
        [SerializeField] Text saveWarning;
        [SerializeField] Button back;
        [SerializeField] Text backLabel;
        Font font;

        internal Button Back => back;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Result Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            ConfigureNavigation();

            font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP"
            }, 96);
            foreach (var label in GetComponentsInChildren<Text>(true))
                label.font = font;
        }

        internal void ShowLabels(string title, string current, string best, string successes, string failures,
            string quality, string warning, string returnToTitle)
        {
            titleLabel.text = title;
            successLabel.text = successes;
            failureLabel.text = failures;
            averageQualityLabel.text = quality;
            saveWarning.text = warning;
            scoreLabel.text = current;
            highScoreLabel.text = best;
            backLabel.text = returnToTitle;
        }

        internal void Show(ResultDisplay display)
        {
            var stats = display?.Statistics;
            score.text = stats?.Score.ToString() ?? "--";
            highScore.text = display?.HighScore.Current.ToString() ?? "--";
            success.text = stats?.SuccessCount.ToString() ?? "--";
            failure.text = stats?.FailureCount.ToString() ?? "--";
            averageQuality.text = display?.AverageQualityText ?? "--%";
            saveWarning.gameObject.SetActive(display?.HighScore.SaveFailed == true);
        }

        void ConfigureNavigation()
        {
            var events = EventSystem.current;
            if (events == null || events.gameObject.scene != gameObject.scene ||
                !events.TryGetComponent<InputSystemUIInputModule>(out var input) || input.move == null) return;

            // 同じモジュールを借りる View は既存の複製を購読し、最後の購読解除まで残す。
            if (input.move is IObservable<InputActionReference> existing)
            {
                existing.Call(move => SetMove(input, move)).AddTo(this);
                return;
            }

            var source = input.move.action;
            if (source?.actionMap == null || !source.bindings.Any(b =>
                    b.effectivePath is "<Joystick>/stick/left" or "<Joystick>/stick/right")) return;

            var filter = ScriptableObject.CreateInstance<FilteredMove>();
            try
            {
                filter.Initialize(input);
                filter.Call(move => SetMove(input, move)).AddTo(this);
            }
            catch
            {
                filter.Release();
                throw;
            }
        }

        static void SetMove(InputSystemUIInputModule input, InputActionReference move)
        {
            if (input.move == move) return;
            // Input System 1.19 の SwapAction は移動量を消さず、公開 API でのリセットもできない。
            // 共有 Action とデバイスには触れず、受信済みの移動とリピートだけを初期化する。
            var state = typeof(InputSystemUIInputModule).GetField("m_NavigationState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (state == null) throw new MissingFieldException(nameof(InputSystemUIInputModule), "m_NavigationState");
            input.move = move;
            state.SetValue(input, null);
        }

        sealed class FilteredMove : InputActionReference, IObservable<InputActionReference>
        {
            InputSystemUIInputModule input;
            InputActionReference original;
            InputActionAsset copy;
            event Action<InputActionReference> changed;

            public void Initialize(InputSystemUIInputModule module)
            {
                input = module;
                original = input.move;
                var source = original.action;
                copy = CreateInstance<InputActionAsset>();
                var map = source.actionMap.Clone();
                copy.AddActionMap(map);
                var move = map.FindAction(source.name, true);
                move.ApplyBindingOverride(string.Empty, path: "<Joystick>/stick/left");
                move.ApplyBindingOverride(string.Empty, path: "<Joystick>/stick/right");
                Set(move);
                if (IsDefaultMove()) InputSystem.onBeforeUpdate += RestoreFilter;
            }

            public IDisposable Subscribe(IObserver<InputActionReference> observer)
            {
                observer.OnNext(this);
                changed += observer.OnNext;
                return Disposable.Create(() =>
                {
                    changed -= observer.OnNext;
                    if (changed == null) Release();
                });
            }

            // OnEnable が生成した既定の Navigate だけを対象にする。別アセットでも Action ID は一致し得る。
            bool IsDefaultMove()
            {
                var field = typeof(InputSystemUIInputModule).GetField("defaultActions",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var defaults = field?.GetValue(null) as DefaultInputActions;
                return defaults != null && input.actionsAsset == defaults.asset &&
                       input.move != null && input.move.action == defaults.UI.Navigate;
            }

            void RestoreFilter()
            {
                if (input == null || input.move == this || !input.isActiveAndEnabled) return;
                if (!IsDefaultMove() || input.actionsAsset == original.asset)
                {
                    InputSystem.onBeforeUpdate -= RestoreFilter;
                    return;
                }
                original = input.move;
                changed?.Invoke(this);
            }

            public void Release()
            {
                InputSystem.onBeforeUpdate -= RestoreFilter;
                try
                {
                    if (input != null && input.move == this) SetMove(input, original);
                }
                finally
                {
                    if (copy != null) copy.Disable();
                    DestroyGenerated(copy);
                    DestroyGenerated(this);
                }
            }
        }

        static void DestroyGenerated(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        void OnDestroy()
        {
            DestroyGenerated(font);
        }
    }
}
