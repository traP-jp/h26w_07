using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Start
{
    public sealed class StartView : MonoBehaviour
    {
        // 色と形はモック案F。Canvas の単位はモックの px の3倍。
        static readonly Color Ink = new Color32(0x3A, 0x22, 0xA6, 255);
        // 1 フレームで進める時間の上限（秒）。
        const float MaxStep = 0.05f;

        [Serializable]
        struct Shape
        {
            public Image image;
            // 角の半径（Canvas の単位）。この値の角丸の絵を実行時に作って割り当てる。
            public int radius;
        }

        [SerializeField] GameObject menu;
        [SerializeField] Image logo;
        [SerializeField] Image pot;
        [SerializeField] Image fire;
        [SerializeField] TMP_Text score;
        [SerializeField] TMP_Text highScoreLabel;
        [SerializeField] Button play;
        [SerializeField] Button settings;

        [Header("文字")]
        // W47 の共通フォント（Static の Font Asset。見出しは Heading SDF、数字は HudNumber SDF）。元の ttf・otf は参照しない。
        [SerializeField] TMP_FontAsset headingFont;
        [SerializeField] TMP_FontAsset numberFont;

        [Header("背景と飾り")]
        [SerializeField] RawImage gradient;
        [SerializeField] RawImage stripes;
        [SerializeField] RawImage dots;
        [SerializeField] Image footShadow;
        [SerializeField] Shape[] shapes;

        [Header("登場の動き")]
        // シーンを開いた最初の1回だけ再生する。Prefab では切っておき、Start シーンの置き場所で入れる。
        [SerializeField] bool playIntro;
        [SerializeField] RectTransform fireDash;
        [SerializeField] RectTransform potDash;
        [SerializeField] RectTransform logoSlide;
        [SerializeField] Image[] streaks;
        [SerializeField] CanvasGroup scorePanel;
        [SerializeField] CanvasGroup playPop;
        [SerializeField] CanvasGroup settingsPop;

        // 登場が済んだ後の位置。登場はここへ向かって終わる。
        Vector2 fireRest, potRest, logoRest, fireBobRest, potBobRest;
        Vector2[] streakRest;
        readonly List<Object> generated = new List<Object>();
        float elapsed;
        bool introFinished;

        Button practice;
        CanvasGroup practicePop;
        internal event Action PracticeSelected;
        internal Hackathon26Win07.Contracts.Common.PracticeRequest PracticeRoute { get; private set; }
        internal void EnablePractice(Hackathon26Win07.Contracts.Common.PracticeRequest route)
        {
            PracticeRoute = route;
            // Clone the title button after its artwork is assigned, outside its intro animation.
            var copy = Instantiate(settingsPop.gameObject, settingsPop.transform.parent);
            copy.name = "PracticePop";
            practicePop = copy.GetComponent<CanvasGroup>();
            // Align artwork edges in the 3840 x 2160 reference canvas, accounting for the
            // button texture's transparent margins. Keep the same targets and pop motion.
            Arrange(scorePanel, 907, 1126, 1196, 184);
            Arrange(settingsPop, 521, 1400, 450, 258);
            Arrange(practicePop, 1150, 1400, 731, 258);
            Arrange(playPop, 897, 1782, 1238, 510);
            practicePop.interactable = true;
            practicePop.alpha = settingsPop.alpha;
            practicePop.blocksRaycasts = settingsPop.blocksRaycasts;
            practice = copy.GetComponentInChildren<Button>(true);
            practice.name = "Practice";
            var label = practice.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "ちゅーとりある";
            else Caption(practice.transform, "ちゅーとりある", 72);
            FitButtons();
            practice.onClick.AddListener(() => PracticeSelected?.Invoke());
        }

        static void Arrange(CanvasGroup group, float x, float y, float width, float height)
        {
            var rect = (RectTransform)group.transform;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        void FitButtons()
        {
            if (practice == null) return;
            foreach (var button in new[] { settings, practice, play })
            {
                button.image.preserveAspect = false;
                var text = button.GetComponentInChildren<TMP_Text>(true);
                if (text == null) continue;
                text.rectTransform.anchorMin = new Vector2(.045f, .18f);
                text.rectTransform.anchorMax = new Vector2(.935f, .86f);
                text.fontSizeMax = button == play ? 144 : 71;
            }
        }

        internal void ShowPracticeError()
        {
            practice.GetComponentInChildren<TMP_Text>().text = "練習を読み込めませんでした。";
            practice.interactable = false;
        }

        internal Button Play => play;
        internal Button Settings => settings;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Title Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            ConfigureNavigation();

            SetFonts();
            DrawDecoration();
            RememberRest();
            if (playIntro) StartIntro();
            else FinishIntro();
        }

        void SetFonts()
        {
            // Scene の Scope が先に初期化したボタン文言にも同じ書体を使う。割り当てがなければ TMP の既定（Body SDF）のまま。
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                UseFont(label, label == score ? numberFont : headingFont);
        }

        static void UseFont(TMP_Text label, TMP_FontAsset asset)
        {
            if (asset != null) label.font = asset;
        }

        void DrawDecoration()
        {
            gradient.texture = Keep(TitleArt.Gradient());
            gradient.raycastTarget = false;

            var stripeTexture = Keep(TitleArt.Stripes());
            stripes.texture = stripeTexture;
            stripes.raycastTarget = false;
            // 1 周期 = 画像の高さ分。縞の面の高さに合わせて繰り返す。
            stripes.uvRect = new Rect(0f, 0f, 1f, RectSize(stripes).y / stripeTexture.height);

            var dotTexture = Keep(TitleArt.Dots());
            dots.texture = dotTexture;
            dots.raycastTarget = false;
            var dotSize = RectSize(dots);
            dots.uvRect = new Rect(0f, 0f, dotSize.x / dotTexture.width, dotSize.y / dotTexture.height);

            footShadow.sprite = Keep(TitleArt.Ellipse());
            footShadow.raycastTarget = false;

            var cache = new Dictionary<int, Sprite>();
            foreach (var shape in shapes)
            {
                if (!cache.TryGetValue(shape.radius, out var sprite))
                    cache[shape.radius] = sprite = Keep(TitleArt.RoundedRect(shape.radius));
                shape.image.sprite = sprite;
                shape.image.type = Image.Type.Sliced;
                shape.image.raycastTarget = false;
            }
            foreach (var streak in streaks)
                streak.raycastTarget = false;
        }

        // Awake の時点では親の大きさが決まっていないことがある。ここで使う面は中央固定の大きさなので sizeDelta で足りる。
        static Vector2 RectSize(Graphic graphic) => graphic.rectTransform.sizeDelta;

        T Keep<T>(T asset) where T : Object
        {
            generated.Add(asset);
            if (asset is Sprite sprite) generated.Add(sprite.texture);
            return asset;
        }

        void RememberRest()
        {
            fireRest = fireDash.anchoredPosition;
            potRest = potDash.anchoredPosition;
            logoRest = logoSlide.anchoredPosition;
            fireBobRest = fire.rectTransform.anchoredPosition;
            potBobRest = pot.rectTransform.anchoredPosition;
            streakRest = new Vector2[streaks.Length];
            for (int i = 0; i < streaks.Length; i++) streakRest[i] = streaks[i].rectTransform.anchoredPosition;
        }

        // 登場を最初から始める。Awake が1回だけ呼ぶ（設定を閉じて表示が戻ったときには呼ばない）。
        void StartIntro()
        {
            elapsed = 0f;
            introFinished = false;
            ApplyIntro(0f);
        }

        void FinishIntro()
        {
            // 登場を使わないときは、待機の動きの時刻だけを進めておく。
            elapsed = TitleMotion.IntroEnd + 10f;
            introFinished = true;
            ApplyIntro(elapsed);
        }

        void Update()
        {
            // シーンの読み込み直後などの長いフレームで、登場の前半を飛ばさない。
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            if (!introFinished)
            {
                ApplyIntro(elapsed);
                if (elapsed >= TitleMotion.IntroEnd) introFinished = true;
            }
            ApplyIdle(elapsed);
        }

        void ApplyIntro(float t)
        {
            TitleMotion.Dash(t - TitleMotion.FireStart, out var x, out var angle);
            Place(fireDash, fireRest, x, angle);
            TitleMotion.Dash(t - TitleMotion.PotStart, out x, out angle);
            Place(potDash, potRest, x, angle);

            TitleMotion.Slide(t - TitleMotion.LogoStart, out x, out angle);
            Place(logoSlide, logoRest, x, angle);

            for (int i = 0; i < streaks.Length; i++)
            {
                TitleMotion.Streak(t - TitleMotion.StreakStarts[i], out x, out var alpha);
                streaks[i].rectTransform.anchoredPosition = streakRest[i] + new Vector2(x, 0f);
                var color = streaks[i].color;
                color.a = alpha;
                streaks[i].color = color;
            }

            Pop(scorePanel, t - TitleMotion.ScoreStart, TitleMotion.ScoreDuration, TitleMotion.EaseOut);
            Pop(playPop, t - TitleMotion.PlayStart, TitleMotion.PlayDuration, TitleMotion.PopEase);
            Pop(settingsPop, t - TitleMotion.SettingsStart, TitleMotion.SettingsDuration, TitleMotion.PopEase);
            if (practicePop != null)
                Pop(practicePop, t - TitleMotion.SettingsStart, TitleMotion.SettingsDuration, TitleMotion.PopEase);
        }

        static void Place(RectTransform target, Vector2 rest, float x, float angle)
        {
            target.anchoredPosition = rest + new Vector2(x, 0f);
            target.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        static void Pop(CanvasGroup target, float seconds, float duration, Vector4 curve)
        {
            TitleMotion.Pop(seconds, duration, curve, out var scale, out var alpha);
            target.transform.localScale = new Vector3(scale, scale, 1f);
            target.alpha = alpha;
            // 出る前（透明・縮小中・行き過ぎて戻る間）は押せない。見える姿が出きった（不透明で元の大きさ）ら押せる。
            target.blocksRaycasts = alpha >= 1f && scale == 1f;
        }

        void ApplyIdle(float t)
        {
            fire.rectTransform.anchoredPosition = fireBobRest + new Vector2(0f, TitleMotion.Bob(t - TitleMotion.FireBobStart));
            pot.rectTransform.anchoredPosition = potBobRest + new Vector2(0f, TitleMotion.Bob(t - TitleMotion.PotBobStart));
            var rect = stripes.uvRect;
            rect.y = TitleMotion.StripeOffset(t);
            stripes.uvRect = rect;
        }

        internal void ShowArtwork(Sprite title, Sprite potStanding, Sprite fireStanding, Sprite button)
        {
            SetArtwork(logo, title);
            SetArtwork(pot, potStanding);
            SetArtwork(fire, fireStanding);
            SetArtwork(play.image, button);
            SetArtwork(settings.image, button);
            if (practice != null) SetArtwork(practice.image, button);
            FitButtons();
        }

        static void SetArtwork(Image image, Sprite sprite)
        {
            // 仮表示用の色で共有画像を着色しない。画像の寿命は Root が管理する。
            image.color = Color.white;
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        internal void ShowLabels(string highScore, string start, string openSettings)
        {
            highScoreLabel.text = highScore;
            Caption(play.transform, start, 120);
            Caption(settings.transform, openSettings, 72);
            FitButtons();
        }

        void Caption(Transform parent, string value, int maxSize)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            // 絵の枠の中（下の影と、未納画像に描くスロットIDを避けた上側 78%）に収める。
            label.rectTransform.anchorMin = new Vector2(0.04f, 0.26f);
            label.rectTransform.anchorMax = new Vector2(0.94f, 0.90f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            // Scope が View の Awake より先に呼ぶことがあるので、書体は直に渡す。
            UseFont(label, headingFont);
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSize = maxSize;
            label.enableAutoSizing = true;
            label.fontSizeMin = 8;
            label.fontSizeMax = maxSize;
            label.color = Ink;
            label.raycastTarget = false;
            label.text = value;
        }

        internal void ShowScore(int value)
        {
            score.text = value.ToString();
            menu.SetActive(true);
        }

        internal void HideMenu() => menu.SetActive(false);

        internal void SetInteractable(bool enabled)
        {
            play.interactable = settings.interactable = enabled;
            if (practice != null) practice.interactable = enabled;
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
            foreach (var asset in generated) DestroyGenerated(asset);
            generated.Clear();
        }
    }
}
