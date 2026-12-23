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
        // 色と形は Figma「v2 カプセル統一」（1920×1080）。Canvas の単位はその2倍。
        // 1 フレームで進める時間の上限（秒）。
        const float MaxStep = 0.05f;

        [Serializable]
        struct Shape
        {
            public Image image;
            // 角の半径（Canvas の単位）。この値の角丸の絵を実行時に作って割り当てる。
            public int radius;
        }

        [SerializeField] Image logo;
        [SerializeField] Image pot;
        [SerializeField] Image fire;
        [SerializeField] TMP_Text score;
        [SerializeField] TMP_Text highScoreLabel;
        [SerializeField] Button play;
        [SerializeField] Button settings;
        [SerializeField] Button howToPlay;

        [Header("文字")]
        // 「最高得点」とその数字は共通フォント Pop SDF（Mochiy Pop One、W72）、タイトルのボタンは Heading SDF、操作方法の本文は Body SDF。元の ttf は参照しない。
        [SerializeField] TMP_FontAsset popFont;
        [SerializeField] TMP_FontAsset headingFont;
        [SerializeField] TMP_FontAsset bodyFont;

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
        [SerializeField] CanvasGroup howToPlayPop;

        // 登場が済んだ後の位置。登場はここへ向かって終わる。
        Vector2 fireRest, potRest, logoRest, fireBobRest, potBobRest;
        Vector2[] streakRest;
        readonly List<Object> generated = new List<Object>();
        float elapsed;
        bool introFinished;
        HowToPlayPanel panel;

        Button practice;
        const string PracticeTitle = "ちゅーとりある";
        CanvasGroup practicePop;
        internal event Action PracticeSelected;
        internal Hackathon26Win07.Contracts.Common.PracticeRequest PracticeRoute { get; private set; }
        internal void EnablePractice(Hackathon26Win07.Contracts.Common.PracticeRequest route)
        {
            PracticeRoute = route;
            // 1920×1080 の指定画面を Canvas の2倍座標で配置する。影は当たり判定に含めない。
            var start = (RectTransform)playPop.transform;
            start.sizeDelta = new Vector2(start.sizeDelta.x, 400);
            ((RectTransform)play.transform).sizeDelta = start.sizeDelta;
            var left = (RectTransform)settingsPop.transform;
            var copy = Instantiate(settingsPop.gameObject, settingsPop.transform.parent);
            copy.name = "PracticePop";
            practicePop = copy.GetComponent<CanvasGroup>();
            practice = copy.GetComponentInChildren<Button>(true);
            practice.name = "Practice";
            var pop = (RectTransform)copy.transform;
            pop.sizeDelta = new Vector2(700, left.sizeDelta.y);
            pop.anchoredPosition = new Vector2(start.anchoredPosition.x + (start.sizeDelta.x - pop.sizeDelta.x) / 2f,
                left.anchoredPosition.y);
            ((RectTransform)practice.transform).sizeDelta = pop.sizeDelta;
            DrawButton(practice);
            var label = practice.GetComponentInChildren<TMP_Text>(true);
            if (label == null) Caption(practice.transform, PracticeTitle, 74);
            else SetPracticeLabel(PracticeTitle);

            var help = (RectTransform)howToPlayPop.transform;
            help.anchorMin = help.anchorMax = Vector2.one;
            help.anchoredPosition = new Vector2(-164, -164);
            help.sizeDelta = new Vector2(184, 184);
            ((RectTransform)howToPlay.transform).sizeDelta = help.sizeDelta;
            var caption = howToPlay.GetComponentInChildren<TMP_Text>(true);
            if (caption != null) caption.text = "？";
            UpdateNavigation();
            practice.onClick.AddListener(() => PracticeSelected?.Invoke());
        }

        internal void ShowPracticeError() => SetPracticeLabel("読込失敗　もう一度");
        internal void RestorePracticeLabel() => SetPracticeLabel(PracticeTitle);

        void SetPracticeLabel(string text)
        {
            var label = practice.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.characterSpacing = ButtonSpacing(text);
        }

        internal Button Play => play;
        internal Button Settings => settings;
        internal Button HowToPlay => howToPlay;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Title Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            ConfigureMoveInput();

            SetFonts();
            DrawDecoration();
            RememberRest();
            if (playIntro) StartIntro();
            else FinishIntro();
        }

        void SetFonts()
        {
            // 「最高得点」とその数字だけ Pop SDF にする。ボタンの文字（Caption が実行時に作る）は Heading SDF で、Caption の中で渡す。
            UseFont(highScoreLabel, popFont);
            UseFont(score, popFont);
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

        // Scope と View のどちらが先に初期化されても、ボタンの有無と寸法が決まってから描く。
        void Start()
        {
            if (practice != null)
            {
                // 最高得点の黄色い札だけは両端を丸くする。値は従来どおり ShowScore で更新。
                foreach (var image in scorePanel.GetComponentsInChildren<Image>(true))
                {
                    int radius = Mathf.RoundToInt(image.rectTransform.rect.height * 0.5f);
                    if (radius > 0) image.sprite = Keep(TitleArt.RoundedRect(radius));
                }
            }
            DrawButton(play);
            DrawButton(settings);
            DrawButton(howToPlay);
        }

        // ボタンの絵。大きさは Button の RectTransform（外形、Canvas の単位）で、状態ごとの絵を実際の大きさで作って Selectable に渡す。
        // 影は選択中・押下で伸び縮みするので、絵に含めず別の部品（面の後ろの Shadow）にする。当たり判定は外形の Button だけが持つ。
        void DrawButton(Button button)
        {
            var size = ((RectTransform)button.transform).sizeDelta;
            int width = Mathf.RoundToInt(size.x), height = Mathf.RoundToInt(size.y);
            int radius = practice != null && button != howToPlay ? 40 : height / 2;
            var face = (Image)button.targetGraphic;
            var rect = face.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            face.type = Image.Type.Simple;
            face.preserveAspect = false;
            face.raycastTarget = false;
            face.color = Color.white;
            face.sprite = Keep(TitleArt.ButtonFace(width, height, radius, CapsuleState.Normal));

            // 選ぶ（ポインターを乗せる・フォーカス）は選択中の見た目にそろえる。別の光や枠は足さない。
            var focus = Keep(TitleArt.ButtonFace(width, height, radius, CapsuleState.Focus));
            button.spriteState = new SpriteState
            {
                highlightedSprite = focus,
                selectedSprite = focus,
                pressedSprite = Keep(TitleArt.ButtonFace(width, height, radius, CapsuleState.Pressed)),
                disabledSprite = Keep(TitleArt.ButtonFace(width, height, radius, CapsuleState.Disabled))
            };
            button.transition = Selectable.Transition.SpriteSwap;

            // 設定ボタンの複製にすでに影があれば使う。
            var shadow = button.transform.Find("Shadow")?.GetComponent<Image>();
            if (shadow == null)
            {
                shadow = new GameObject("Shadow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                shadow.transform.SetParent(button.transform, false);
                shadow.transform.SetAsFirstSibling();
            }
            shadow.rectTransform.anchorMin = Vector2.zero;
            shadow.rectTransform.anchorMax = Vector2.one;
            shadow.rectTransform.offsetMin = shadow.rectTransform.offsetMax = Vector2.zero;
            shadow.sprite = Keep(TitleArt.RoundedRect(radius));
            shadow.type = Image.Type.Sliced;
            shadow.color = TitleArt.Look(CapsuleState.Normal).ShadowColor;
            shadow.raycastTarget = false;
            button.GetComponent<TitleButtonMotion>().Bind(shadow, practice != null ? 12f : 0f);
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

        // 登場を最初から始める。Awake が1回だけ呼ぶ（設定を閉じたときには呼ばない）。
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

        void LateUpdate()
        {
            if (panel != null && panel.Visible)
            {
                panel.KeepFocus();
                return;
            }

            // 背景クリックで選択が外れた場合や、閉じた設定のボタンに選択が残った場合も復帰する。
            var events = EventSystem.current;
            if (events == null || !play.IsInteractable()) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy) return;
            if (!(events.currentInputModule is InputSystemUIInputModule input) ||
                input.move?.action?.WasPerformedThisFrame() != true) return;
            var direction = input.move.action.ReadValue<Vector2>();
            if (direction == Vector2.zero) return;
            if (direction.y > 0 && settings.IsInteractable()) settings.Select();
            else play.Select();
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
            Pop(playPop, t - TitleMotion.PlayStart, TitleMotion.PlayDuration, TitleMotion.PopEase, play);
            Pop(settingsPop, t - TitleMotion.SettingsStart, TitleMotion.SettingsDuration, TitleMotion.PopEase, settings);
            Pop(howToPlayPop, t - TitleMotion.SettingsStart, TitleMotion.SettingsDuration, TitleMotion.PopEase, howToPlay);
            if (practicePop != null)
                Pop(practicePop, t - TitleMotion.SettingsStart, TitleMotion.SettingsDuration, TitleMotion.PopEase, practice);
            UpdateNavigation();
        }

        static void Place(RectTransform target, Vector2 rest, float x, float angle)
        {
            target.anchoredPosition = rest + new Vector2(x, 0f);
            target.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        static void Pop(CanvasGroup target, float seconds, float duration, Vector4 curve, Button button = null)
        {
            TitleMotion.Pop(seconds, duration, curve, out var scale, out var alpha);
            target.transform.localScale = new Vector3(scale, scale, 1f);
            target.alpha = alpha;
            // 出る前（透明・縮小中・行き過ぎて戻る間）は押せない。見える姿が出きった（不透明で元の大きさ）ら押せる。
            target.blocksRaycasts = alpha >= 1f && scale == 1f;
            if (button == null) return;
            // Submit も止めるが、登場の途中で無効状態の灰色の絵にはしない。
            if (!target.blocksRaycasts) button.transition = Selectable.Transition.None;
            target.interactable = target.blocksRaycasts;
            if (button.IsInteractable()) button.transition = Selectable.Transition.SpriteSwap;
        }

        void ApplyIdle(float t)
        {
            fire.rectTransform.anchoredPosition = fireBobRest + new Vector2(0f, TitleMotion.Bob(t - TitleMotion.FireBobStart));
            pot.rectTransform.anchoredPosition = potBobRest + new Vector2(0f, TitleMotion.Bob(t - TitleMotion.PotBobStart));
            var rect = stripes.uvRect;
            rect.y = TitleMotion.StripeOffset(t);
            stripes.uvRect = rect;
        }

        // button（TitleButton のスロット）は受け取るだけで使わない。v2 のボタンは実行時に作るカプセル（DrawCapsule）。
        // 受け渡しの形（StartPresenter が渡すもの）は変えない。
        internal void ShowArtwork(Sprite title, Sprite potStanding, Sprite fireStanding, Sprite button)
        {
            SetArtwork(logo, title);
            SetArtwork(pot, potStanding);
            SetArtwork(fire, fireStanding);
        }

        static void SetArtwork(Image image, Sprite sprite)
        {
            // 仮表示用の色で共有画像を着色しない。画像の寿命は Root が管理する。
            image.color = Color.white;
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        internal void ShowLabels(string highScore, string start, string openSettings, string instructions)
        {
            highScoreLabel.text = highScore;
            Caption(play.transform, start, 147);
            Caption(settings.transform, openSettings, 74);
            Caption(howToPlay.transform, practice != null ? "？" : instructions, practice != null ? 112 : 74);
        }

        void Caption(Transform parent, string value, int maxSize)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            // カプセルの外形の真ん中に置く（両端の丸みを避けて左右に少し余白を取る）。
            label.rectTransform.anchorMin = new Vector2(0.06f, 0f);
            label.rectTransform.anchorMax = new Vector2(0.94f, 1f);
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
            label.color = TitleArt.LabelColor(CapsuleState.Normal);
            label.raycastTarget = false;
            // 字間は文字数で決める。Prefab の固定値には頼らない。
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

        internal void ShowScore(int value) => score.text = value.ToString();

        internal void ShowHowToPlay(Func<string, string> text, UnityEngine.Events.UnityAction confirm,
            UnityEngine.Events.UnityAction cancel)
        {
            panel ??= new HowToPlayPanel(transform, popFont, bodyFont, text, Keep);
            SetCovered(true);
            panel.Show(confirm, cancel);
        }

        internal void HideHowToPlay()
        {
            panel.Hide();
            SetCovered(false);
            if (howToPlay.isActiveAndEnabled && howToPlay.IsInteractable()) howToPlay.Select();
        }

        // 設定を上に重ねている間、タイトルのボタン操作だけを止める。見た目は変えない。
        // 無効の絵に替わらないよう、止めるときは transition を先に None にし、戻すときは interactable を先に戻す。
        // 戻すときに transition を SpriteSwap に戻すと、そのときの状態（通常・選択中など）の絵が当たる。
        // ボタンの姿勢も同じ順で、止める前に今の姿のまま保ち、戻した後に状態を決め直す。
        internal void SetCovered(bool covered)
        {
            if (covered)
            {
                play.GetComponent<TitleButtonMotion>().SetCovered(true);
                settings.GetComponent<TitleButtonMotion>().SetCovered(true);
                howToPlay.GetComponent<TitleButtonMotion>().SetCovered(true);
                if (practice != null) practice.GetComponent<TitleButtonMotion>().SetCovered(true);
                play.transition = settings.transition = howToPlay.transition = Selectable.Transition.None;
                if (practice != null) practice.transition = Selectable.Transition.None;
                SetInteractable(false);
            }
            else
            {
                SetInteractable(true);
                play.transition = settings.transition = howToPlay.transition = Selectable.Transition.SpriteSwap;
                play.GetComponent<TitleButtonMotion>().SetCovered(false);
                howToPlay.GetComponent<TitleButtonMotion>().SetCovered(false);
                settings.GetComponent<TitleButtonMotion>().SetCovered(false);
                if (practice != null)
                {
                    practice.transition = Selectable.Transition.SpriteSwap;
                    practice.GetComponent<TitleButtonMotion>().SetCovered(false);
                }
            }
        }

        internal void SetInteractable(bool enabled)
        {
            play.interactable = settings.interactable = howToPlay.interactable = enabled;
            if (practice != null) practice.interactable = enabled;
            if (enabled)
            {
                if (play.IsInteractable()) play.transition = Selectable.Transition.SpriteSwap;
                if (settings.IsInteractable()) settings.transition = Selectable.Transition.SpriteSwap;
                if (howToPlay.IsInteractable()) howToPlay.transition = Selectable.Transition.SpriteSwap;
                if (practice != null && practice.IsInteractable()) practice.transition = Selectable.Transition.SpriteSwap;
            }
            UpdateNavigation();
        }

        void UpdateNavigation()
        {
            // uGUI の明示移動は移動先の CanvasGroup.interactable を調べない。登場前のボタンは接続しない。
            var settingsTarget = settings.IsInteractable() ? settings : null;
            var playTarget = play.IsInteractable() ? play : null;
            var help = howToPlay.IsInteractable() ? howToPlay : null;
            var top = practice != null && practice.IsInteractable() ? practice : null;
            if (practice != null)
                practice.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = settingsTarget, selectOnLeft = settingsTarget, selectOnUp = help, selectOnRight = help };
            play.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = settingsTarget };
            settings.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = top,
                selectOnRight = top ?? help,
                selectOnDown = playTarget
            };
            howToPlay.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = top ?? settingsTarget, selectOnDown = top ?? playTarget
            };
        }

        void ConfigureMoveInput()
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
            panel?.Hide();
            foreach (var asset in generated) DestroyGenerated(asset);
            generated.Clear();
        }
    }
}
