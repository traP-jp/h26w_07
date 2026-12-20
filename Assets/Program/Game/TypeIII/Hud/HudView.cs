using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD の View（W16）。Game のシーンに1つ置く Prefab（Assets/Prefabs/Game/Hud.prefab）。
    // 部品の参照を持ち、HudPresenter から受け取った値を表示するだけにする。値は計算し直さない。
    // 画像と文言は制作データから受け取る。Prefab には画像も文言も保存しない。
    // 文字の大きさ・色・ふち・影は Prefab の TMP の文字が持ち、ここでは文字だけを書く（W48）。
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] Canvas canvas;

        [Header("営業")]
        [SerializeField] TMP_Text remainingTimeText;
        [SerializeField] TMP_Text scoreText;
        [SerializeField] TMP_Text timeLabelText;
        [SerializeField] TMP_Text scoreLabelText;
        [SerializeField] Image scorePanelImage;
        [SerializeField] Image timeLabelImage;
        [SerializeField] Image scoreLabelImage;

        [Header("温度計")]
        [SerializeField] Image thermometerImage;
        [SerializeField] Image bracketImage;
        // 目印・中身・適温帯は anchor の y（0〜1）で位置を出す。
        // 目印は左右の2本に分け、まん中を空けて、細い適温帯と重なっても帯が見えるようにする
        [SerializeField] RectTransform temperatureMarker;
        [SerializeField] RectTransform temperatureFill;
        [SerializeField] RectTransform targetBand;
        // 中身の絵は動かさず、temperatureFill（RectMask2D）で見える高さだけを変える
        [SerializeField] Image liquidImage;
        [SerializeField] Image targetMarkImage;
        // 中身と帯の絵が無いときに出す単色の表示
        [SerializeField] Image[] plainFillImages;
        [SerializeField] Image plainBandImage;
        [SerializeField] TMP_Text temperatureText;

        [Header("火力のつまみ")]
        [SerializeField] KnobView knob;
        [SerializeField] TMP_Text setPowerText;
        [SerializeField] TMP_Text effectivePowerText;
        [SerializeField] GameObject weakenedMark;
        [SerializeField] Image weakenedIcon;
        [SerializeField] TMP_Text flameStageText;

        [Header("鍋側の表情")]
        [SerializeField] Image faceImage;
        [SerializeField] GameObject speechBubble;
        [SerializeField] Image speechBubbleImage;
        [SerializeField] TMP_Text speechText;
        [SerializeField] GameObject warningMark;

        [Header("メニューカード")]
        [SerializeField] GameObject card;
        [SerializeField] Image cardImage;
        [SerializeField] TMP_Text dishNameText;
        [SerializeField] TMP_Text dishRemainingText;
        [SerializeField] RectTransform rowContainer;
        // 行の型。非表示のまま rowContainer の子に置き、必要な数だけ複製する
        [SerializeField] StepRowView rowTemplate;

        [Header("客の反応")]
        [SerializeField] Image customerPanelImage;
        [SerializeField] Image customerBodyImage;
        [SerializeField] Image balloonImage;
        // 客の枠（W89）。枠の絵は実行時に作り、客の絵（customerBodyImage）は枠の内側の切り抜き（RectMask2D）の中に置く。
        // 吹き出し（reaction）は切り抜きの外にあり、枠からはみ出してよい。皿の残り時間の札（dishTimerDiscImage の持ち主）も切り抜きの外
        [SerializeField] Image customerFrameImage;
        [SerializeField] Image dishTimerDiscImage;
        [SerializeField] Image dishTimerRingImage;
        [SerializeField] TMP_Text dishTimerText;
        [SerializeField] GameObject reaction;
        [SerializeField] Image reactionImage;
        [SerializeField] TMP_Text reactionQualityText;
        // 虫（混入で怒られたときだけ出す）。Prefab で非表示（Image を無効）にしておき、ここでは出し入れだけをする
        [SerializeField] Image mixedBugImage;
        // 虫を出すときの怒り記号の位置と大きさ。出さないときは Prefab の reactionImage の値に戻す（どちらも Prefab で調整する）
        [Tooltip("虫を出すときの怒り記号の位置（倍率を掛ける前の Prefab の配置。実際の位置は PlaceSymbolAndBug が内側の中心へ寄せて置く）。虫を出さないときの位置は吹き出しの内側の中心から決まる")]
        [SerializeField] Vector2 reactionWithBugPosition = new Vector2(55f, -7f);
        [Tooltip("虫を出すときの怒り記号の大きさ。虫を出さないときの大きさは ReactionImage の RectTransform で調整する")]
        [SerializeField] float reactionWithBugSize = 333f;
        // 倍率の名前を reactionScale から変えた。Prefab に古い値 1.1 が残っているので、同じ名前のままだと既定の変更が効かない
        // （Hud.prefab は W56 が変更中のため触らない。Prefab を次に直すときに古い reactionScale の行を消す）
        [Tooltip("客の反応の吹き出しを表示する倍率（既定 1.5、2026-12-19 に moppu599 が 1.1 から変更）。中の記号・虫・文字も同じ比率で大きくなる。右端は動かさず、広げた分だけ左へ伸ばす")]
        [SerializeField] float customerBalloonScale = 1.5f;
        [Tooltip("吹き出しの上端を Prefab の位置から上へ動かす距離（px）。1.5 倍にすると下の受け渡し口3の▼に届くので、上端が画面の上の縁に近づくまで上げる。Great の行き過ぎでも画面の外に出ない余裕（約 11px）を残す")]
        [SerializeField] float reactionLift = 80f;
        [Tooltip("評価記号を吹き出しの内側いっぱいに近づけるための、記号だけの追加の倍率（吹き出しの倍率とは別）。微妙は絵が小さいので PlaceSymbolAndBug でさらに大きくする")]
        [SerializeField] float reactionSymbolScale = 1.5f;

        // 帯の絵（9スライス）が使えるか。ShowArtwork で決まり、帯の高さが端より低い間は単色の帯で出す
        bool _hasMark;

        readonly List<StepRowView> _rows = new List<StepRowView>();
        readonly List<StepRowView> _active = new List<StepRowView>();

        public Canvas Canvas => canvas;
        public TMP_Text RemainingTimeText => remainingTimeText;
        public TMP_Text ScoreText => scoreText;
        public TMP_Text TimeLabelText => timeLabelText;
        public TMP_Text ScoreLabelText => scoreLabelText;
        public RectTransform TemperatureMarker => temperatureMarker;
        public RectTransform TargetBand => targetBand;
        public TMP_Text TemperatureText => temperatureText;
        public KnobView Knob => knob;
        public TMP_Text SetPowerText => setPowerText;
        public TMP_Text EffectivePowerText => effectivePowerText;
        public GameObject WeakenedMark => weakenedMark;
        public TMP_Text FlameStageText => flameStageText;
        public Image FaceImage => _faceMotion?.Portrait ?? faceImage;
        public GameObject SpeechBubble => speechBubble;
        public GameObject WarningMark => warningMark;
        public GameObject Card => card;
        public TMP_Text DishNameText => dishNameText;
        public TMP_Text DishRemainingText => dishRemainingText;
        public GameObject Reaction => reaction;
        public Image CustomerBodyImage => customerBodyImage;
        public Image CustomerFrameImage => customerFrameImage;
        public GameObject DishTimer => dishTimerDiscImage.gameObject;
        public Image DishTimerRing => dishTimerRingImage;
        public Image DishTimerDisc => dishTimerDiscImage;
        public TMP_Text DishTimerText => dishTimerText;
        public Image ReactionImage => reactionImage;
        public TMP_Text ReactionQualityText => reactionQualityText;

        // Render Camera はシーンの Main Camera（補足 6.4）。Prefab からはシーンの物を指せないので、空なら起動時に入れる
        void Awake()
        {
            UseMainCamera();
            rowTemplate.gameObject.SetActive(false);
            PrepareMotion();
        }

        // Game の Scope から ShowArtwork が Awake より前に呼ばれる場合もある。
        void PrepareMotion()
        {
            if (_faceMotion != null) return;
            ConfigureClock();
            _clockOrigin = remainingTimeText.rectTransform.anchoredPosition;
            _clockColor = remainingTimeText.color;
            _reactionBase = ((RectTransform)reaction.transform).anchoredPosition;
            // 虫が出ないときの評価記号の大きさは、Prefab の値で出す（位置は PlaceSymbolAndBug が吹き出しの内側の中心から置く）
            _symbolSize = reactionImage.rectTransform.sizeDelta;
            if (mixedBugImage != null) _bugPosition = mixedBugImage.rectTransform.anchoredPosition;
            _faceMotion = new HudFaceMotion(faceImage);
            PrepareFrame();
            CreateSparkles();
            ApplyReactionScale();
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

        // 画像は Root が共有しているので、ここでは破棄しない。slots は、任意のスロットに画像があるかを見るためだけに使う
        public void ShowArtwork(ISpriteResolver images, IReadOnlyDictionary<string, SlotVisual> slots)
        {
            PrepareMotion();
            scorePanelImage.sprite = images.GetSprite(GameSlotIds.PanelScore);
            timeLabelImage.sprite = images.GetSprite(GameSlotIds.LabelTime);
            scoreLabelImage.sprite = images.GetSprite(GameSlotIds.LabelScore);
            thermometerImage.sprite = images.GetSprite(GameSlotIds.Thermometer);
            ShowOptional(bracketImage, GameSlotIds.ThermometerBracket, images, slots);
            var hasLiquid = ShowPlacedArt(liquidImage, GameSlotIds.ThermometerLiquid, images, slots, false);
            foreach (var plain in plainFillImages) plain.enabled = !hasLiquid;
            _hasMark = ShowPlacedArt(targetMarkImage, GameSlotIds.ThermometerMark, images, slots, true);
            ShowBandArt();
            knob.ShowArtwork(images, slots);
            weakenedIcon.sprite = images.GetSprite(GameSlotIds.Chill);
            speechBubbleImage.sprite = images.GetSprite(GameSlotIds.BalloonWide);
            cardImage.sprite = images.GetSprite(GameSlotIds.MenuCard);
            customerPanelImage.sprite = images.GetSprite(GameSlotIds.PanelCustomer);
            balloonImage.sprite = images.GetSprite(GameSlotIds.Balloon);
            var star = images.GetSprite(GameSlotIds.Star);
            _faceMotion.SetStar(star);
            foreach (var sparkle in _sparkles) sparkle.sprite = star;
            // 後で複製する行は型の絵を引き継ぐ
            rowTemplate.ShowArtwork(images);
            foreach (var row in _rows) row.ShowArtwork(images);
        }

        // 画像の無い任意のスロットは何も出さない。GetSprite は画像が無いとダミーの四角を返すので、先に有無を見る
        internal static bool ShowOptional(Image target, string slotId, ISpriteResolver images,
            IReadOnlyDictionary<string, SlotVisual> slots)
        {
            var hasImage = slots.TryGetValue(slotId, out var slot) && slot.Image != null;
            target.sprite = hasImage ? images.GetSprite(slotId) : null;
            target.enabled = hasImage;
            return hasImage;
        }

        // 中身と帯の絵は、管の中の決まった位置に置く前提で、透明な余白を含めて描いてある。
        // パスが書いてあってもファイルが無い・読めないと、GetSprite は不透明なダミーの四角を返し、管や適温の範囲を覆う。
        // そこで、スロットの画像そのもの（帯は9スライスの上下の端も）が取れたときだけ出し、そうでなければ何も出さない。
        // 呼ぶ側は、出さないときに単色の表示へ戻す（W48）。ダミーと違って画面では欠けが分からないので、警告に出す
        internal static bool ShowPlacedArt(Image target, string slotId, ISpriteResolver images,
            IReadOnlyDictionary<string, SlotVisual> slots, bool needsVerticalBorder)
        {
            if (!ShowOptional(target, slotId, images, slots)) return false;
            var sprite = target.sprite;
            var image = slots[slotId].Image;
            string reason = null;
            if (!IsImageOf(sprite, slotId, image))
                reason = $"読めた絵の名前（{(sprite == null ? "なし" : sprite.name)}）がファイル名と合いません。" +
                    "ファイルが無い、ファイル名がスロット ID と同じ、取り込みが Single でない、のどれかです";
            else if (needsVerticalBorder && !(sprite.border.y > 0f && sprite.border.w > 0f))
                reason = "画像に9スライスの上下の端（Border）がありません";
            if (reason == null) return true;
            Debug.LogWarning($"[HUD] {slotId} の画像 {image} を使えないので、単色で出します。{reason}");
            target.sprite = null;
            target.enabled = false;
            return false;
        }

        // Resources から読んだ画像（取り込みは Single）は、ファイル名（拡張子なし）を名前に持つ。
        // 実行時のダミー（Infrastructure.Content の DummySprite）はスロット ID を名前に持つので、ファイル名と比べればダミーは除ける。
        // それでもスロット ID と同じ名前を除くのは、ファイル名がスロット ID と同じ（例: ui/ui.thermometer.mark.png）でファイルが無いと、
        // ダミーの名前がファイル名と一致してしまうため。その名前の本物の画像も単色になるが、ShowPlacedArt の警告で分かる。
        // Resources のキーは大文字と小文字を区別しない（SlotCatalog.GetSlots）ので、比べ方もそろえる
        internal static bool IsImageOf(Sprite sprite, string slotId, string image)
        {
            if (sprite == null || string.IsNullOrEmpty(image)) return false;
            var file = image.Substring(image.LastIndexOf('/') + 1);
            var dot = file.LastIndexOf('.');
            var name = (dot > 0 ? file.Substring(0, dot) : file).Normalize();
            var actual = sprite.name.Normalize();
            return string.Equals(actual, name, System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(actual, slotId, System.StringComparison.OrdinalIgnoreCase);
        }

        // 帯の高さが9スライスの上下の端（透明な余白と線）より低いと、Unity は端を縮めて描き、線が範囲の上下端からずれる。
        // その間は単色の帯（TargetBand 自身。大きさは範囲そのもの）で出す
        void ShowBandArt()
        {
            var showMark = _hasMark && SlicesFit(targetMarkImage);
            targetMarkImage.enabled = showMark;
            plainBandImage.enabled = !showMark;
        }

        // Image の Sliced と同じ換算（端の px ÷ (pixelsPerUnit × pixelsPerUnitMultiplier)）で、端が縦に収まるかを見る
        internal static bool SlicesFit(Image image)
        {
            var sprite = image.sprite;
            if (sprite == null) return false;
            var border = sprite.border;
            var unitsPerPixel = 1f / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier);
            return image.rectTransform.rect.height >= (border.y + border.w) * unitsPerPixel - SliceTolerance;
        }

        // 小数の誤差で、ちょうど収まる高さを「収まらない」としないための幅（UI の単位）
        const float SliceTolerance = 0.001f;

        public void ShowLabels(string timeLeft, string score)
        {
            timeLabelText.text = timeLeft;
            scoreLabelText.text = score;
        }

        // 時計だけ桁幅を固定する。TMP の元の文字列は時刻のままにする。
        sealed class ClockSpacing : ITextPreprocessor
        {
            public string PreprocessText(string text) => "<mspace=0.53em>" + text + "</mspace>";
        }

        void ConfigureClock()
        {
            remainingTimeText.richText = true;
            remainingTimeText.characterSpacing = 0f;
            remainingTimeText.textPreprocessor = new ClockSpacing();
        }

        public void ShowRemainingTime(string text) => remainingTimeText.text = text;

        int _scoreTarget;
        int _scoreStart;
        bool _scorePlaying;
        // 数え上げを始めてからの秒数。負の間は料理の着地を待ち、前の得点を見せる
        float _scoreElapsed;
        Vector3 _scoreScale;
        const float ScoreCountSeconds = 0.156f;
        const float ScoreSeconds = 0.26f;
        // 大満足の喜ぶ顔を保つ残り秒数
        float _greatFaceTime;

        // 反応が 0 Tick で公開状態に喜ぶ顔が出ないときも、大満足なら鍋側のキャラが喜ぶ（顔は Presenter が選ぶ）
        internal bool GreatDeliveryPlaying => _greatFaceTime > 0f;

        // World の合計が先に届き、同じ Tick の納品通知で今回の加点分だけを数え上げる。
        public void ShowScore(int value)
        {
            if (_scorePlaying && value == _scoreTarget) return;
            StopScorePulse();
            _scoreTarget = value;
            scoreText.text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // 納品の見返り（仕様書 12.2）。得点 → 客の吹き出し → 注文カードの退場の順に、盤面の着地に合わせて見せる。
        // 公開状態は同じ呼び出しの中で先に届いているので、ここで時計を負の時刻に戻すだけで、新しい表示は一瞬も見えない。
        // wait が false（営業終了）なら、画面が替わる前に見せるため待たずに始める
        internal void PlayDelivery(int added, bool great, bool wait)
        {
            if (added > 0)
            {
                if (!_scorePlaying) _scoreScale = scoreText.transform.localScale;
                _scoreStart = Mathf.Max(0, _scoreTarget - added);
                _scorePlaying = true;
                _scoreElapsed = wait ? -DeliveryTiming.LandingSeconds : 0f;
                AdvanceScore(0f);
            }
            _greatFaceTime = great ? DeliveryTiming.GreatFaceSeconds : 0f;
            if (!wait) return;
            if (reaction.activeSelf)
            {
                _reactionTime = -DeliveryTiming.ReactionStart;
                PositionReaction();
                ApplyCustomerFace();
                RefreshDishTimer();
            }
            if (!card.activeSelf && _incoming != null && _incoming.gameObject.activeSelf)
            {
                _cardTime = -DeliveryTiming.CardExitStart;
                AdvanceCardChange(0f);
            }
        }

        // 待っている得点・吹き出し・カードをその場で始める（営業終了）
        internal void EndDeliveryWait()
        {
            if (_scorePlaying && _scoreElapsed < 0f)
            {
                _scoreElapsed = 0f;
                AdvanceScore(0f);
            }
            if (reaction.activeSelf && _reactionTime < 0f)
            {
                _reactionTime = 0f;
                PositionReaction();
                ApplyCustomerFace();
                RefreshDishTimer();
            }
            if (_cardTime < 0f)
            {
                _cardTime = 0f;
                AdvanceCardChange(0f);
            }
        }

        void AdvanceScore(float delta)
        {
            if (!_scorePlaying) return;
            _scoreElapsed += delta;
            if (_scoreElapsed >= ScoreSeconds)
            {
                StopScorePulse();
                return;
            }
            float u = Mathf.Clamp01(1f - _scoreElapsed / ScoreCountSeconds);
            int value = _scoreTarget - Mathf.RoundToInt((_scoreTarget - _scoreStart) * u * u);
            scoreText.text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float t = _scoreElapsed / ScoreSeconds;
            float punch = t < 0f ? 0f : 0.2f * (1f - t) * (1f - t) * Mathf.Cos(4f * Mathf.PI * t);
            scoreText.transform.localScale = _scoreScale * (1f + punch);
        }

        // 着地を待っている間でも、最後の得点と元の大きさに確定する
        internal void StopScorePulse()
        {
            if (!_scorePlaying) return;
            _scorePlaying = false;
            scoreText.text = _scoreTarget.ToString(System.Globalization.CultureInfo.InvariantCulture);
            scoreText.transform.localScale = _scoreScale;
        }

        // 位置は Presenter が 0〜1 にそろえて渡す（D05-4 の端で止めるのも Presenter）。
        // View の Clamp01 は範囲外の念のための守りで、NaN は通すので、NaN を落とすのは Presenter の Position01 だけ
        public void ShowTemperature(float position01, string text)
        {
            var y = Mathf.Clamp01(position01);
            SetVertical(temperatureMarker, y, y);
            SetVertical(temperatureFill, 0f, y);
            temperatureText.text = text;
        }

        // 適温帯の下限と上限の大小は、正本では制作データを読み込むときにエラーにする（制作データ管理 8.2・15.1）。
        // その検査が入るまでの表示の守りとして、逆に来ても小さいほうを下にする
        public void ShowTargetBand(float min01, float max01)
        {
            targetBand.gameObject.SetActive(true);
            var low = Mathf.Clamp01(Mathf.Min(min01, max01));
            var high = Mathf.Clamp01(Mathf.Max(min01, max01));
            SetVertical(targetBand, low, high);
            ShowBandArt();
        }

        public void HideTargetBand() => targetBand.gameObject.SetActive(false);

        public void ShowSetPower(float power01, string text)
        {
            knob.ShowSetPower(power01);
            setPowerText.text = text;
        }

        public void ShowEffectivePower(float power01, string text, int stage)
        {
            knob.ShowEffectivePower(power01, stage);
            effectivePowerText.text = text;
        }

        public void ShowFireWeakened(bool weakened) => weakenedMark.SetActive(weakened);

        public void ShowBurnMark(float position01) => knob.ShowBurnMark(position01);

        public void ShowFlameStage(string text) => flameStageText.text = text;

        public void ShowSpeech(string line)
        {
            var visible = !string.IsNullOrEmpty(line);
            speechText.text = visible ? line : string.Empty;
            speechBubble.SetActive(visible);
        }

        internal void ShowFace(Sprite face, bool warning, PotFace expression, bool delivered)
        {
            _faceMotion.Show(face, expression, delivered);
            warningMark.SetActive(warning);
        }

        public void ShowCard(string dishName)
        {
            if (!card.activeSelf) StopCardChange();
            card.SetActive(true);
            dishNameText.text = dishName;
        }

        public void HideCard(bool reacting = false)
        {
            if (reacting && card.activeSelf) StartCardChange();
            else if (!reacting) StopCardChange();
            StopStepChange();
            card.SetActive(false);
        }

        HudFaceMotion _faceMotion;
        bool _paused;
        StepRowView _finishedRow;
        StepRowView _currentRow;
        float _stepElapsed;
        const float StepDuration = 0.36f;

        internal void SetPaused(bool paused) => _paused = paused;

        bool _heating;
        // 加熱が進んでいる間だけ、今の工程のバーのしまが流れる（Presenter が World の Order.Heating を渡す）
        public bool Heating => _heating;
        public void SetHeating(bool heating) => _heating = heating;

        internal void PlayStepChange(int index)
        {
            if (index <= 0 || index >= _active.Count || !card.activeSelf) return;
            StopStepChange();
            _finishedRow = _active[index - 1];
            _currentRow = _active[index];
            _stepElapsed = 0f;
            ShowStepChange();
        }

        void Update() => Advance(Time.deltaTime);

        public void Advance(float delta)
        {
            if (_paused || !isActiveAndEnabled) return;
            AdvanceScore(delta);
            _greatFaceTime = Mathf.Max(0f, _greatFaceTime - delta);
            _faceMotion.Advance(delta);
            knob.AdvanceFlame(delta);
            if (_clockTime < 0.5f || _beatTime < BeatSeconds) AdvanceClock(delta);
            if (reaction.activeSelf && _reactionTime < ReactionTotalSeconds())
            {
                _reactionTime += delta;
                PositionReaction();
                ApplyCustomerFace();
                RefreshDishTimer();
            }
            if (_cardTime < EnterDuration) AdvanceCardChange(delta);
            if (!card.activeInHierarchy) return;
            foreach (var row in _active)
            {
                row.AdvanceShake(delta);
                row.AdvanceFlow(delta, _heating);
            }
            if (_currentRow == null) return;
            _stepElapsed += delta;
            if (_stepElapsed >= StepDuration) StopStepChange();
            else ShowStepChange();
        }

        // 行の内容と適温の上下端は即時更新し、視線だけを次の火加減へ誘導する。
        void ShowStepChange()
        {
            _finishedRow.ShowStepSweep(_stepElapsed / 0.12f);
            float check = Mathf.Sin(Mathf.PI * Mathf.Clamp01((_stepElapsed - 0.06f) / 0.16f));
            float swap = Mathf.SmoothStep(0f, 1f, (_stepElapsed - 0.08f) / 0.18f);
            float heat = Mathf.Sin(Mathf.PI * Mathf.Clamp01((_stepElapsed - 0.14f) / 0.22f));
            _finishedRow.Check.transform.localScale = Vector3.one * (1f + 0.24f * check);
            _finishedRow.transform.localScale = new Vector3(1f, 1.12f - 0.12f * swap, 1f);
            _currentRow.transform.localScale = Vector3.one * (0.92f + 0.08f * swap);
            _currentRow.HeatImage.transform.localScale = Vector3.one * (1f + 0.16f * heat);
            targetBand.localScale = new Vector3(1f + 0.22f * heat, 1f, 1f);
        }

        internal void StopStepChange()
        {
            if (_currentRow == null) return;
            _finishedRow.ShowStepSweep(1f);
            _finishedRow.Check.transform.localScale = Vector3.one;
            _finishedRow.transform.localScale = Vector3.one;
            _currentRow.transform.localScale = Vector3.one;
            _currentRow.HeatImage.transform.localScale = Vector3.one;
            targetBand.localScale = Vector3.one;
            _finishedRow = _currentRow = null;
        }

        Vector2 _clockOrigin;
        Color _clockColor;
        bool _clockDanger;
        float _clockTime = 0.5f;
        float _beatTime = BeatSeconds;
        // 残り10〜1秒の脈打ち。1.08 倍まで 0.1 秒（OutBack）で上がり、0.2 秒で戻る
        const float BeatScale = 0.08f;
        const float BeatUp = 0.1f;
        const float BeatSeconds = 0.3f;
        // 残り10秒以下の文字色。Hud.prefab の温度計の単色と ResultView が使っている赤（#E8412B）にそろえる。
        // 濃い青紫のふち（#3A22A6）の上でも読める
        static readonly Color ClockDangerColor = new Color32(0xE8, 0x41, 0x2B, 0xFF);

        internal void PulseClock() => _clockTime = 0f;
        internal void BeatClock() => _beatTime = 0f;

        // 残り10秒以下は危険の色にする。点滅はしない。元の色は最初に控えておき、戻すときはそれを使う
        internal void ShowClockDanger(bool danger)
        {
            PrepareMotion();
            if (_clockDanger == danger) return;
            _clockDanger = danger;
            remainingTimeText.color = danger ? ClockDangerColor : _clockColor;
        }

        void AdvanceClock(float delta)
        {
            _clockTime += delta;
            _beatTime += delta;
            ApplyClock();
        }

        // 縦の伸びも脈打ちも終わらせて元に戻す
        void FinishClock()
        {
            _clockTime = 0.5f;
            _beatTime = BeatSeconds;
            ApplyClock();
        }

        void ApplyClock()
        {
            float t = Mathf.Clamp01((_clockTime - 0.25f) / 0.25f);
            float amount = _clockTime < 0.1f ? 1f - Mathf.Pow(1f - _clockTime / 0.1f, 4f)
                : t < 0.5f ? 1f - 4f * t * t * t : 4f * Mathf.Pow(1f - t, 3f);
            float beat = _beatTime < BeatUp ? HudEasing.OutBack(_beatTime / BeatUp, HudEasing.StandardBack)
                : _beatTime < BeatSeconds ? 1f - HudEasing.OutQuad((_beatTime - BeatUp) / (BeatSeconds - BeatUp)) : 0f;
            var rect = remainingTimeText.rectTransform;
            // 下辺を固定して、縦の伸びは上へ、脈打ちは左右の中心から広げる。
            float pulse = 1f + BeatScale * beat;
            float stretch = pulse * (1f + 0.48f * amount);
            rect.localScale = new Vector3(pulse, stretch, 1f);
            rect.anchoredPosition = _clockOrigin +
                new Vector2(rect.rect.center.x * (1f - pulse), -rect.rect.yMin * (stretch - 1f));
        }

        // 倍率を掛けた後の休み位置（左上）と、元の Prefab の位置、休みの倍率
        Vector2 _reactionOrigin;
        Vector2 _reactionBase;
        float _reactionRestScale = 1f;
        float _reactionTime;
        ReactionKind _reactionKind = ReactionKind.Good;
        Image _outgoing;
        Image _incoming;
        const float ExitDuration = DeliveryTiming.CardExitSeconds;
        const float EnterDuration = DeliveryTiming.CardEnterSeconds;
        float _cardTime = EnterDuration;

        // 両方とも装飾の枠だけ。注文の中身は次の公開状態が届くまで表示しない。
        Image CreateFrame(string name)
        {
            var source = cardImage.rectTransform;
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = card.layer;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(source.parent, false);
            rect.SetSiblingIndex(source.GetSiblingIndex());
            rect.anchorMin = rect.anchorMax = source.anchorMin;
            rect.sizeDelta = source.rect.size;
            return image;
        }

        void StartCardChange(float elapsed = 0f)
        {
            if (_incoming == null) _incoming = CreateFrame("IncomingFrame");
            if (_outgoing == null) _outgoing = CreateFrame("OutgoingFrame");
            _incoming.sprite = _outgoing.sprite = cardImage.sprite;
            _incoming.gameObject.SetActive(true);
            _outgoing.gameObject.SetActive(true);
            _cardTime = 0f;
            AdvanceCardChange(elapsed);
        }

        void AdvanceCardChange(float delta)
        {
            _cardTime += delta;
            var source = cardImage.rectTransform;
            var center = source.anchoredPosition + source.rect.center;
            float t = Mathf.Clamp01(_cardTime / ExitDuration);
            float travel = t * t * t;
            var old = _outgoing.rectTransform;
            old.localRotation = Quaternion.Euler(0f, 0f, 24f * travel);
            old.localScale = Vector3.one * (1f - 0.72f * travel);
            old.anchoredPosition = center - new Vector2(540f * travel, 270f * travel * travel);
            var tint = cardImage.color;
            tint.a *= 1f - t * t;
            _outgoing.color = tint;
            if (t >= 1f) _outgoing.gameObject.SetActive(false);

            // 退場と同じフレームで発進し、加速してから定位置を少し越えて戻る。
            float progress = Mathf.Clamp01(_cardTime / EnterDuration);
            float u = progress * progress - 1f;
            float distance = u * u * (-2.35f * u - 1.35f);
            var next = _incoming.rectTransform;
            next.localRotation = Quaternion.Euler(0f, 0f, -19f * distance);
            next.localScale = Vector3.one * (1f - 0.62f * distance);
            next.anchoredPosition = center + new Vector2(480f * distance, -260f * distance * distance);
            tint = cardImage.color;
            tint.a *= Mathf.Clamp01(progress * 2.5f);
            _incoming.color = tint;
        }

        void StopCardChange()
        {
            _cardTime = EnterDuration;
            if (_outgoing != null) _outgoing.gameObject.SetActive(false);
            if (_incoming != null) _incoming.gameObject.SetActive(false);
        }

        // 右上の客欄の左端を起点に右へ広げる。吹き出しの背景は原画のまま反転しない（しっぽは右下）。
        // 段階ごとに出方を変える。左端は動かさず、広げ方だけを変える（仕様書 11.2・12.1）
        //   大満足: 行き過ぎ約3.7%の OutBack で 0.3 秒、キラキラを 40ms ずつずらして出す
        //   満足  : 行き過ぎ約1.8%の小さな OutBack
        //   微妙  : 行き過ぎずに、少し沈んで止まる
        //   怒り  : 横に揺らす（11px）。横に揺れるのは怒りだけ
        const float GreatSeconds = 0.3f;
        // 行き過ぎは 1.5 倍の吹き出しが上の縁と受け渡し口3の▼の間に収まる大きさまで下げた（縦の中心から広げるので、半分の高さ × 行き過ぎ分だけ上下に伸びる）
        const float GreatOvershoot = 1.0f;
        const float GoodSeconds = 0.3f;
        const float GoodOvershoot = 0.7f;
        const float MehSeconds = 0.36f;
        const float MehSink = 28f;
        const float AngrySeconds = 0.42f;
        const float AngryShake = 11f;
        // 終わる直前に左の起点へ引き込む距離（倍率を掛ける前の単位）
        const float ReactionPull = 64f;
        const float SparkleStagger = 0.04f;
        const float SparkleSeconds = 0.36f;
        float _reactionExit;
        readonly Image[] _sparkles = new Image[3];

        static float EnterSeconds(ReactionKind kind)
        {
            switch (kind)
            {
                case ReactionKind.Great: return GreatSeconds;
                case ReactionKind.Meh: return MehSeconds;
                case ReactionKind.Angry: return AngrySeconds;
                default: return GoodSeconds;
            }
        }

        // 出る動きが終わるまでの秒数。大満足はキラキラが消えるまで
        float ReactionTotalSeconds() => _reactionKind == ReactionKind.Great
            ? Mathf.Max(GreatSeconds, SparkleStagger * (_sparkles.Length - 1) + SparkleSeconds)
            : EnterSeconds(_reactionKind);

        // 倍率を変える（撮影と確認用）。非表示のとき休みの姿勢も合わせる
        public void SetReactionScale(float scale)
        {
            PrepareMotion();
            customerBalloonScale = scale;
            ApplyReactionScale();
        }

        public float ReactionScale => _reactionRestScale;
        public ReactionKind ShownReactionKind => _reactionKind;

        // 今出ているキラキラの数（大満足の出る間だけ。ほかでは 0）
        public int VisibleSparkles
        {
            get
            {
                var count = 0;
                foreach (var star in _sparkles) if (star != null && star.enabled) count++;
                return count;
            }
        }

        // 右端は Prefab の位置のまま、広げた分だけ左へ伸ばす（右の端まで 255 しかなく、左端のままでは大きくした分がはみ出す）。
        // 上端は reactionLift だけ上げる（広げた分が下の受け渡し口3の▼に届かないように）
        void ApplyReactionScale()
        {
            var rect = (RectTransform)reaction.transform;
            _reactionRestScale = Mathf.Max(0.01f, customerBalloonScale);
            _reactionOrigin = _reactionBase + new Vector2(-rect.rect.width * (_reactionRestScale - 1f), reactionLift);
            if (reaction.activeSelf) PositionReaction();
            else RestReaction();
        }

        void RestReaction()
        {
            var rect = (RectTransform)reaction.transform;
            rect.localScale = Vector3.one * _reactionRestScale;
            rect.anchoredPosition = _reactionOrigin;
        }

        void PositionReaction()
        {
            var rect = (RectTransform)reaction.transform;
            float t = Mathf.Clamp01(_reactionTime / EnterSeconds(_reactionKind));
            float grow, shake = 0f, sink = 0f;
            switch (_reactionKind)
            {
                case ReactionKind.Great:
                    grow = HudEasing.OutBack(t, GreatOvershoot);
                    break;
                case ReactionKind.Meh:
                    grow = HudEasing.OutCubic(t);
                    sink = MehSink * (1f - HudEasing.OutQuad(t));
                    break;
                case ReactionKind.Angry:
                    grow = HudEasing.OutCubic(t / 0.5f);
                    shake = AngryShake * Mathf.Sin(10f * Mathf.PI * t) * (1f - t);
                    break;
                default:
                    grow = HudEasing.OutBack(t, GoodOvershoot);
                    break;
            }
            // 残り8 Tick で左の起点へ加速して引き込む。次の注文を待たせない。
            float pull = 1f - _reactionExit * _reactionExit * _reactionExit;
            float scale = grow * pull;
            float shown = _reactionRestScale * scale;
            rect.localScale = Vector3.one * shown;
            // 縦の中心を固定して拡大縮小する。広げるときは左端も動かさない（引き込むときだけ左へ寄せる）
            rect.anchoredPosition = _reactionOrigin + new Vector2(
                shake - ReactionPull * _reactionRestScale * (1f - pull),
                rect.rect.center.y * _reactionRestScale * (1f - scale) + sink);
            PositionSparkles();
        }

        // 大満足のキラキラ。吹き出しの縁の外側に置き、反応の絵に描いてある星と重ならないようにする
        static readonly Vector3[] SparkleLayout =
        {
            // 1つ目は、回って大きくなる最大（約1.4倍の外接）でも吹き出しの上端より上に出ないよう、下げた
            new Vector3(495f, -72f, 90f), new Vector3(48f, -62f, 70f), new Vector3(525f, -262f, 60f)
        };

        void CreateSparkles()
        {
            var parent = (RectTransform)reaction.transform;
            for (int i = 0; i < _sparkles.Length; i++)
            {
                var image = new GameObject("Sparkle" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.gameObject.layer = reaction.layer;
                var rect = image.rectTransform;
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = Vector2.one * SparkleLayout[i].z;
                rect.anchoredPosition = new Vector2(SparkleLayout[i].x, SparkleLayout[i].y);
                image.raycastTarget = false;
                image.preserveAspect = true;
                image.enabled = false;
                _sparkles[i] = image;
            }
        }

        void PositionSparkles()
        {
            for (int i = 0; i < _sparkles.Length; i++)
            {
                var star = _sparkles[i];
                float u = (_reactionTime - i * SparkleStagger) / SparkleSeconds;
                bool visible = _reactionKind == ReactionKind.Great && reaction.activeSelf && u > 0f && u < 1f;
                star.enabled = visible;
                if (!visible) continue;
                // 開いて（OutBack）、すぐ閉じる。向きは交互にひねる
                float size = u < 0.45f ? HudEasing.OutBack(u / 0.45f, HudEasing.StandardBack)
                    : 1f - HudEasing.InQuad((u - 0.45f) / 0.55f);
                star.rectTransform.localScale = Vector3.one * size;
                star.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 36f : -36f) * u);
            }
        }

        void HideSparkles()
        {
            foreach (var star in _sparkles)
            {
                if (star == null) continue;
                star.enabled = false;
                star.rectTransform.localScale = Vector3.one;
                star.rectTransform.localRotation = Quaternion.identity;
            }
        }

        void StopTransientMotion()
        {
            StopScorePulse();
            StopStepChange();
            _greatFaceTime = 0f;
            if (_faceMotion == null) return;
            _faceMotion.Reset();
            knob.ResetMotion();
            FinishClock();
            HideSparkles();
        }

        internal void ResetMotion()
        {
            StopTransientMotion();
            StopCardChange();
            HideReaction();
            _heating = false;
            // 危険の色は表示の状態なので、動きだけを止める場合（再表示など）では戻さず、停止・退出のときに元の色へ戻す
            if (_faceMotion != null) ShowClockDanger(false);
        }

        // 初回購読・再有効化では停止中でも表示を確定し、通知や次の Update を待たない。
        internal void SettleMotion()
        {
            if (_faceMotion == null) return;
            StopTransientMotion();
            if (!reaction.activeSelf) return;
            // 終わりぎわの端数でキラキラが残らないよう、終わりを少し過ぎた時刻にそろえる
            _reactionTime = ReactionTotalSeconds() + 1f;
            PositionReaction();
            ApplyCustomerFace();
            RefreshDishTimer();
            if (card.activeSelf) return;
            StartCardChange(EnterDuration);
        }

        void OnEnable() => SettleMotion();

        // 非表示のままの行の型には OnDestroy が届かないので、実行時に作った絵はここでまとめて破棄する
        void OnDestroy()
        {
            CustomerFrameArt.Release(ref _frameSprite);
            CustomerFrameArt.Release(ref _badgeSprite);
            CustomerFrameArt.Release(ref _ringSprite);
            if (rowTemplate != null) rowTemplate.ReleaseArtwork();
            foreach (var row in _rows)
            {
                if (row != null) row.ReleaseArtwork();
            }
        }

        void OnDisable()
        {
            StopTransientMotion();
        }

        public void ShowDishRemaining(string text)
        {
            dishRemainingText.gameObject.SetActive(true);
            dishRemainingText.text = text;
        }

        public void HideDishRemaining() => dishRemainingText.gameObject.SetActive(false);

        // 工程の行を count 個だけ表示し、その一覧を返す。足りなければ型から作り、余った行は隠す
        public IReadOnlyList<StepRowView> SetRowCount(int count)
        {
            while (_rows.Count < count)
            {
                var row = Instantiate(rowTemplate, rowContainer, false);
                row.name = "Row" + _rows.Count;
                _rows.Add(row);
            }
            _active.Clear();
            for (var i = 0; i < _rows.Count; i++)
            {
                var show = i < count;
                _rows[i].gameObject.SetActive(show);
                if (show)
                {
                    _active.Add(_rows[i]);
                }
            }
            return _active;
        }

        public IReadOnlyList<StepRowView> ActiveRows() => _active;

        Vector2 _symbolSize;
        Vector2 _bugPosition;

        // 吹き出しの内側（customer_reaction_frame.png の白 42〜287 × 32〜285 を、Prefab の 552×396 に伸ばした範囲）の中心。
        // 吹き出しの左上から、y は下向き。評価記号と虫は、描いてある絵の範囲がこの内側いっぱいに近づくよう、これを中心に置く
        static readonly Vector2 BalloonInteriorCenter = new Vector2(277f, 194.5f);
        // 評価記号の絵（327×322）の中で、描いてある範囲の縦の中心（上からの割合）。4種とも 0.458〜0.472
        const float SymbolArtCenterV = 0.462f;
        // 微妙の絵は小さく（高さが枠の内側の 0.45）、ほかの種類と同じ倍率では上下に余白が残るので、さらに大きくする
        const float MehSymbolExtra = 1.2f;
        // 虫のとき、怒り記号と虫を並べた絵の範囲の中心（Prefab の既定の配置 (55,-7)・333 と (384,-228)・146 で、左上から y は下向き）と、まとめて大きくする倍率
        static readonly Vector2 BugGroupCenter = new Vector2(294f, 180f);
        const float BugGroupScale = 1.15f;

        // 評価記号の四角（大きさは Prefab のまま、倍率だけ localScale で掛ける）を、絵の中心が吹き出しの内側の中心に来るよう置く。
        // 虫のときは、怒り記号と虫の並びを BugGroupCenter を軸に BugGroupScale 倍にして、内側の中心へ寄せる
        void PlaceSymbolAndBug(bool bug, ReactionKind kind)
        {
            var symbol = reactionImage.rectTransform;
            var size = symbol.sizeDelta;
            float k;
            Vector2 center;
            if (bug)
            {
                k = BugGroupScale;
                center = BalloonInteriorCenter + k * (BoxCenter(reactionWithBugPosition, size, symbol.pivot) - BugGroupCenter);
            }
            else
            {
                k = reactionSymbolScale * (kind == ReactionKind.Meh ? MehSymbolExtra : 1f);
                center = BalloonInteriorCenter + new Vector2(0f, (0.5f - SymbolArtCenterV) * size.y * k);
            }
            symbol.localScale = new Vector3(k, k, 1f);
            symbol.anchoredPosition = AnchoredFor(center, size * k, symbol.pivot);

            if (mixedBugImage == null) return;
            var bugRect = mixedBugImage.rectTransform;
            if (bug)
            {
                var bugCenter = BalloonInteriorCenter + BugGroupScale * (BoxCenter(_bugPosition, bugRect.sizeDelta, bugRect.pivot) - BugGroupCenter);
                bugRect.localScale = new Vector3(BugGroupScale, BugGroupScale, 1f);
                bugRect.anchoredPosition = AnchoredFor(bugCenter, bugRect.sizeDelta * BugGroupScale, bugRect.pivot);
            }
            else
            {
                bugRect.localScale = Vector3.one;
                bugRect.anchoredPosition = _bugPosition;
            }
        }

        // 左上基準（anchor が左上）の RectTransform の、中心の位置（吹き出しの左上から、y は下向き）
        static Vector2 BoxCenter(Vector2 anchored, Vector2 size, Vector2 pivot) =>
            new Vector2(anchored.x + (0.5f - pivot.x) * size.x, -anchored.y + (pivot.y - 0.5f) * size.y);

        // BoxCenter の逆。倍率を掛けた後の大きさ scaledSize の四角の中心を center に置く anchoredPosition
        static Vector2 AnchoredFor(Vector2 center, Vector2 scaledSize, Vector2 pivot) =>
            new Vector2(center.x - (0.5f - pivot.x) * scaledSize.x, -(center.y - (pivot.y - 0.5f) * scaledSize.y));

        // 品質の文字は #218 で表示しない（enabled=false）。部品と文字は残し、qualityText が無いときだけ部品ごと隠す。
        // 虫は showBug が真のときだけ出す。bugSprite が null のとき（View を直接呼ぶ場合）は何も描かない。
        // Presenter 経由では、画像が無くても GetSprite がダミーを返すので、虫の位置にダミーが出る（制作データ管理設計書 9章）。
        public void ShowReaction(Sprite reactionSprite, string qualityText, bool showBug = false, Sprite bugSprite = null, long ticksLeft = 0,
            ReactionKind kind = ReactionKind.Good)
        {
            PrepareMotion();
            if (!reaction.activeSelf) _reactionTime = 0f;
            _reactionKind = kind;
            _reactionExit = ticksLeft > 0 ? Mathf.Clamp01(1f - ticksLeft / 8f) : 0f;
            PositionReaction();
            reaction.SetActive(true);
            RefreshDishTimer();
            reactionImage.sprite = reactionSprite;
            reactionQualityText.enabled = false;
            reactionQualityText.gameObject.SetActive(qualityText != null);
            reactionQualityText.text = qualityText ?? string.Empty;

            // 虫の Image が外れていても反応は出す（虫だけ出ない）。虫が描けないときは評価記号を通常の配置のままにする
            var bug = showBug && mixedBugImage != null;
            reactionImage.rectTransform.sizeDelta = bug ? Vector2.one * reactionWithBugSize : _symbolSize;
            PlaceSymbolAndBug(bug, kind);
            if (mixedBugImage == null) return;
            mixedBugImage.sprite = bugSprite;
            mixedBugImage.enabled = bug && bugSprite != null;
        }

        public void HideReaction()
        {
            if (!reaction.activeSelf) return;
            reaction.SetActive(false);
            // 保持中に反応が終わったら、次の注文まで消したままにする（吹き出しが消えたので、保持だけが外れて円が戻らないように）
            if (_timerHold) HideDishTimer();
            HideSparkles();
            RestReaction();
            ApplyCustomerFace();
        }

        Sprite _customerCalm;
        Sprite _customerFace;

        // 客の枠と残り時間の札の絵（実行時に作る。HudView が壊れるときに破棄する）
        Sprite _frameSprite;
        Sprite _badgeSprite;
        Sprite _ringSprite;
        Color _timerRingColor;
        Color _timerTextColor;

        void PrepareFrame()
        {
            if (_frameSprite != null) return;
            _frameSprite = CustomerFrameArt.Frame();
            _badgeSprite = CustomerFrameArt.Badge();
            _ringSprite = CustomerFrameArt.RingFill();
            customerFrameImage.sprite = _frameSprite;
            dishTimerDiscImage.sprite = _badgeSprite;
            dishTimerRingImage.sprite = _ringSprite;
            // 元の色は Prefab の値を最初に控え、危険の色から戻すときに使う
            _timerRingColor = dishTimerRingImage.color;
            _timerTextColor = dishTimerText.color;
        }

        // 客の上半身（仕様書 12.1）。営業中ずっと出す。calm はふだんの顔、face は今の反応の段の顔（反応なしなら calm と同じ）。
        // 枠は客が出るときだけ出す（客の一覧が空なら、空の枠も円も出さない）
        public void ShowCustomer(Sprite calm, Sprite face)
        {
            PrepareFrame();
            _customerCalm = calm;
            _customerFace = face;
            customerBodyImage.enabled = true;
            customerFrameImage.gameObject.SetActive(true);
            ApplyCustomerFace();
        }

        // 皿の残り時間の札（仕様書 12.1）。fraction は円の残り（1 が満タン）、seconds は数字（null なら数字を出さない）。
        // 残り10秒以下（danger）は、営業の時計と同じ赤にする。次の皿では danger が偽になり、元の色に戻る
        public void ShowDishTimer(float fraction, string seconds, bool danger)
        {
            PrepareFrame();
            _timerShown = true;
            _timerHold = false;
            dishTimerRingImage.fillAmount = float.IsNaN(fraction) ? 0f : Mathf.Clamp01(fraction);
            dishTimerText.gameObject.SetActive(seconds != null);
            if (seconds != null) dishTimerText.text = seconds;
            dishTimerRingImage.color = danger ? ClockDangerColor : _timerRingColor;
            dishTimerText.color = danger ? ClockDangerColor : _timerTextColor;
            RefreshDishTimer();
        }

        // 次の注文が来るまで、円も数字も出さない
        public void HideDishTimer()
        {
            _timerShown = false;
            _timerHold = false;
            RefreshDishTimer();
        }

        // 客の反応が始まった（W94）。最後に出した円と数字をそのまま残し、客の吹き出しが出た瞬間に消す（フェードなし）。
        // 納品の吹き出しは料理の着地まで遅れて出る（_reactionTime が負の間）。失敗のように待ちの無い反応では、すぐ消える。
        // 反応が終わっても戻さない。次の注文で ShowDishTimer が呼ばれたときに、満タンで出し直す
        public void HoldDishTimer()
        {
            _timerHold = true;
            RefreshDishTimer();
        }

        bool _timerShown = true;
        bool _timerHold;

        // 円の出し入れの決まりはここだけに置く。保持中（_timerHold）は、吹き出しが出ている間（反応が出ていて着地の待ちが終わった後）だけ消す
        void RefreshDishTimer()
        {
            var bubbleOut = reaction.activeSelf && _reactionTime >= 0f;
            dishTimerDiscImage.gameObject.SetActive(_timerShown && !(_timerHold && bubbleOut));
        }

        // 納品の着地を待つ間はふだんの顔のままにし、吹き出しと同時に顔を変える（仕様書 12.2）。失敗は待ちが無いのですぐ変わる
        void ApplyCustomerFace()
        {
            if (_customerCalm == null) return;
            customerBodyImage.sprite = reaction.activeSelf && _reactionTime < 0f ? _customerCalm : _customerFace;
        }

        static void SetVertical(RectTransform rect, float min, float max)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, min);
            rect.anchorMax = new Vector2(rect.anchorMax.x, max);
        }
    }
}
