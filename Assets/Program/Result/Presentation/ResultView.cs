using System;
using System.Collections.Generic;
using System.Globalization;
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

namespace Hackathon26Win07.Result
{
    // 文字の書体・大きさ・色は Prefab の TMP の文字が持ち、ここでは文字だけを書く（W47）。
    // 背景・札・ボタンの形は画像ファイルを使わず実行時に作り（W55）、数字は表示のたびに順に出て数え上がる。
    // 背景は、絵（ui.result_backdrop）があればそれを敷く（W81）。
    public sealed class ResultView : MonoBehaviour
    {
        [Serializable]
        struct Shape
        {
            public Image image;
            // 角の半径（Canvas の単位）。この値の角丸の絵を実行時に作って割り当てる。
            public int radius;
            public RoundedCorners corners;
        }

        // 1 フレームで進める時間の上限（秒）。読み込み直後の長いフレームで、動きの前半を飛ばさない。
        const float MaxStep = 0.05f;

        // 点線の線と間の長さ（Canvas の単位）。行の間は 16・16、見出しの下は 20・16
        internal const int RowDash = 16;
        internal const int RowGap = 16;
        internal const int HeadingDash = 20;
        internal const int HeadingGap = 16;

        [SerializeField] TMP_Text titleLabel;
        [SerializeField] TMP_Text successLabel;
        [SerializeField] TMP_Text failureLabel;
        [SerializeField] TMP_Text averageQualityLabel;
        [SerializeField] TMP_Text scoreLabel;
        [SerializeField] TMP_Text highScoreLabel;
        [SerializeField] TMP_Text score;
        [SerializeField] TMP_Text highScore;
        [SerializeField] TMP_Text success;
        [SerializeField] TMP_Text failure;
        [SerializeField] TMP_Text averageQuality;
        [SerializeField] TMP_Text saveWarning;
        [SerializeField] Button back;
        [SerializeField] TMP_Text backLabel;

        [Header("背景と飾り")]
        [SerializeField] RawImage paper;
        [SerializeField] RawImage dots;
        [SerializeField] RawImage awning;
        [SerializeField] RawImage checker;
        // 上下の帯の下の紺の線
        [SerializeField] Image awningLine;
        [SerializeField] Image checkerLine;
        // 上下の市松の帯と紺の線（awning・awningLine・checker・checkerLine の4つ）を描くか。
        // いまは暗い厨房の背景だけにするため描かない（W86、一時的）。4つの部品と絵の作り方は残してあるので、戻すときはこれを true にするだけ。
        [SerializeField] bool showBands;
        // 行の間の薄紫の点線
        [SerializeField] RawImage[] dashes;
        // 見出しの下のピンクの点線2本
        [SerializeField] RawImage[] headingDashes;
        [SerializeField] Shape[] shapes;
        // 金具の輪と留め具の楕円（大きさは Image の大きさ）
        [SerializeField] Image[] ovals;

        [Header("立ち絵")]
        [SerializeField] Image potStanding;
        [SerializeField] Image fireStanding;

        // 数え上げの途中の数字は、TMP の textPreprocessor で表示だけを差し替える。
        // text（Presenter・テストが読む値）は、数え上げの間も最終の値のまま変えない。
        sealed class Counter : ITextPreprocessor
        {
            public TMP_Text Text;
            public CanvasGroup Group;
            public RectTransform Rect;
            public Vector2 Rest;
            // 数え上げる先。数でない表示（"--" など）のときは数え上げない
            public bool Counts;
            public int Target;
            public string Suffix;
            // 数え上げの途中に表示する文字。null のときは text をそのまま表示する
            public string Shown;

            public string PreprocessText(string text) => Shown ?? text;
        }

        enum Motion
        {
            Idle,
            // 表示した直後の1フレーム。読み込みで長くなりがちなので、時間を進めずに待つ
            Held,
            Running
        }

        readonly List<Object> generated = new List<Object>();
        Counter[] counters;
        Motion motion;
        float elapsed;
        // 最高得点を更新したときの演出（W68）。更新ありの Show が初めて来たときに作り、使い回す
        string newRecordText = string.Empty;
        bool record;
        ResultCelebration celebration;

        internal Button Back => back;

        // 上下の市松の帯と紺の線を描いているか（試験が読む）
        internal bool BandsVisible => showBands;

        // 帯と線を描く・描かないを替える。部品の順番と大きさは変えず、描くかどうかだけを替える（試験が使う）
        internal void SetBandsVisible(bool visible)
        {
            showBands = visible;
            ApplyBands();
        }

        void ApplyBands()
        {
            awning.enabled = awningLine.enabled = checker.enabled = checkerLine.enabled = showBands;
        }

        // 角丸の半径（Canvas の単位）。形を持たない部品は -1（試験が見る）
        internal int RadiusOf(Image image)
        {
            foreach (var shape in shapes)
                if (shape.image == image) return shape.radius;
            return -1;
        }

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Result Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            ConfigureNavigation();

            DrawDecoration();
            PrepareCounters();
        }

        void DrawDecoration()
        {
            paper.texture = Keep(ResultArt.Paper());
            dots.texture = Keep(ResultArt.Dots());
            awning.texture = Keep(ResultArt.Awning());
            checker.texture = Keep(ResultArt.Checker());
            ApplyBands();
            // 点線は横に繰り返す。左端は線の真ん中から始まる（Figma の点線と同じ）
            var dashTexture = Keep(ScreenSprites.Dashes(RowDash, RowGap));
            foreach (var dash in dashes) dash.texture = dashTexture;
            var headingTexture = Keep(ScreenSprites.Dashes(HeadingDash, HeadingGap));
            foreach (var dash in headingDashes) dash.texture = headingTexture;

            var ovalCache = new Dictionary<Vector2Int, Sprite>();
            foreach (var oval in ovals)
            {
                var size = Vector2Int.RoundToInt(oval.rectTransform.sizeDelta);
                if (!ovalCache.TryGetValue(size, out var sprite))
                    ovalCache[size] = sprite = Keep(ScreenSprites.Oval(size.x, size.y));
                oval.sprite = sprite;
                oval.type = Image.Type.Simple;
            }

            var cache = new Dictionary<(int, RoundedCorners), Sprite>();
            foreach (var shape in shapes)
            {
                var key = (shape.radius, shape.corners);
                if (!cache.TryGetValue(key, out var sprite))
                    cache[key] = sprite = Keep(ScreenSprites.RoundedRect(shape.radius, shape.corners));
                shape.image.sprite = sprite;
                shape.image.type = Image.Type.Sliced;
            }
        }

        T Keep<T>(T asset) where T : Object
        {
            generated.Add(asset);
            if (asset is Sprite sprite) generated.Add(sprite.texture);
            return asset;
        }

        void PrepareCounters()
        {
            var texts = new[] { score, highScore, success, failure, averageQuality };
            counters = new Counter[texts.Length];
            for (int i = 0; i < texts.Length; i++)
            {
                var group = texts[i].GetComponent<CanvasGroup>();
                if (group == null) group = texts[i].gameObject.AddComponent<CanvasGroup>();
                var rect = texts[i].rectTransform;
                counters[i] = new Counter { Text = texts[i], Group = group, Rect = rect, Rest = rect.anchoredPosition, Suffix = string.Empty };
                texts[i].textPreprocessor = counters[i];
            }
        }

        // 共有画像を入れるだけ。generated には入れず、破棄しない（寿命は Root が持つ）。
        internal void ShowStandings(Sprite pot, Sprite fire)
        {
            potStanding.sprite = pot;
            fireStanding.sprite = fire;
        }

        // 背景の絵を、グラデーションの代わりに画面いっぱいに敷く。null（絵が無い）なら何も変えない。
        // 縦横比は絵のまま、余りを切って覆う。点の模様は背景の一部なので、絵があるときは出さない。
        // 共有画像を入れるだけ。generated には入れず、破棄しない（寿命は Root が持つ）。
        internal void ShowBackdrop(Sprite sprite)
        {
            if (sprite == null) return;
            paper.texture = sprite.texture;
            dots.enabled = false;
            var fitter = paper.GetComponent<AspectRatioFitter>();
            if (fitter == null) fitter = paper.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        internal void ShowLabels(string title, string current, string best, string successes, string failures,
            string quality, string warning, string returnToTitle, string newRecord)
        {
            titleLabel.text = title;
            successLabel.text = successes;
            failureLabel.text = failures;
            averageQualityLabel.text = quality;
            saveWarning.text = warning;
            scoreLabel.text = current;
            highScoreLabel.text = best;
            backLabel.characterSpacing = ButtonSpacing(returnToTitle);
            backLabel.text = returnToTitle;
            newRecordText = newRecord;
            celebration?.SetLabel(newRecord);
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

        internal void Show(ResultDisplay display)
        {
            var stats = display?.Statistics;
            score.text = stats?.Score.ToString() ?? "--";
            highScore.text = display?.HighScore.Current.ToString() ?? "--";
            success.text = stats?.SuccessCount.ToString() ?? "--";
            failure.text = stats?.FailureCount.ToString() ?? "--";
            averageQuality.text = display?.AverageQualityText ?? "--%";
            saveWarning.gameObject.SetActive(display?.HighScore.SaveFailed == true);
            record = display?.HighScore.IsNewRecord == true;
            BeginMotion();
        }

        // text は最終の値のまま、数字だけを隠して、次のフレーム以降の動きを待つ
        void BeginMotion()
        {
            if (counters == null) return;
            foreach (var counter in counters)
            {
                counter.Shown = null;
                var text = counter.Text.text;
                counter.Suffix = text.EndsWith("%", StringComparison.Ordinal) ? "%" : string.Empty;
                counter.Counts = int.TryParse(text.Substring(0, text.Length - counter.Suffix.Length),
                    NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out counter.Target);
            }
            elapsed = 0f;
            motion = Motion.Held;
            for (int i = 0; i < counters.Length; i++) Place(i, -1f, false);
            if (record && celebration == null)
            {
                celebration = new ResultCelebration((RectTransform)score.transform.parent, highScoreLabel.rectTransform, highScore.rectTransform,
                    fireStanding.transform, titleLabel, sprite => Keep(sprite));
                celebration.SetLabel(newRecordText);
            }
            celebration?.Hide();
        }

        void Update() => Step(Time.unscaledDeltaTime);

        internal void Step(float delta)
        {
            if (motion == Motion.Idle) return;
            if (motion == Motion.Held)
            {
                motion = Motion.Running;
                return;
            }
            // 更新したときだけ、画面を押すと最後の状態へ飛ぶ（マウス・タッチ・ペン。キーボードとつまみは今までどおり）
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (record && pointer != null && pointer.press.wasPressedThisFrame)
            {
                FinishMotion();
                return;
            }
            elapsed += Mathf.Min(delta, MaxStep);
            ApplyMotion(elapsed);
        }

        // この時刻（表示してからの秒）の姿にする。終わっていれば最終の値と元の位置に戻して止める
        internal void ApplyMotion(float seconds)
        {
            if (counters == null) return;
            float numbersEnd = ResultMotion.End(counters.Length);
            if (seconds >= (record ? ResultRecordMotion.End(counters.Length) : numbersEnd))
            {
                FinishMotion();
                return;
            }
            if (seconds >= numbersEnd) SettleCounters();
            else for (int i = 0; i < counters.Length; i++) Place(i, seconds - i * ResultMotion.Stagger, true);
            if (record) celebration?.Apply(seconds - numbersEnd);
        }

        void Place(int index, float x, bool writeText)
        {
            var counter = counters[index];
            float opacity = ResultMotion.Opacity(x);
            counter.Group.alpha = opacity;
            // 自分の高さの 25% 下から上がる
            counter.Rect.anchoredPosition = counter.Rest - new Vector2(0f, (1f - opacity) * ResultMotion.Rise * counter.Rect.rect.height);
            float scale = ResultMotion.Scale(x);
            counter.Rect.localScale = new Vector3(scale, scale, 1f);
            if (writeText && counter.Counts)
                Display(counter, Mathf.RoundToInt(counter.Target * ResultMotion.CountProgress(x)).ToString(CultureInfo.InvariantCulture) + counter.Suffix);
        }

        static void Display(Counter counter, string shown)
        {
            if (counter.Shown == shown) return;
            counter.Shown = shown;
            counter.Text.ForceMeshUpdate(false, true);
        }

        void FinishMotion()
        {
            if (motion == Motion.Idle) return;
            motion = Motion.Idle;
            SettleCounters();
            if (record) celebration?.Finish();
        }

        void SettleCounters()
        {
            foreach (var counter in counters)
            {
                // 数え上げの途中で止めても、最後は必ず最終の値（text そのまま）の表示に戻す
                if (counter.Shown != null)
                {
                    counter.Shown = null;
                    counter.Text.ForceMeshUpdate(false, true);
                }
                counter.Group.alpha = 1f;
                counter.Rect.anchoredPosition = counter.Rest;
                counter.Rect.localScale = Vector3.one;
            }
        }

        // 画面が隠れたときに、動きの途中の数字を残さない
        void OnDisable()
        {
            if (counters != null) FinishMotion();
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
