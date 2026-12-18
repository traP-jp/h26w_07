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
        // 目印・中身・適温帯は anchor の y（0〜1）で位置を出す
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
        [SerializeField] GameObject reaction;
        [SerializeField] Image reactionImage;
        [SerializeField] TMP_Text reactionQualityText;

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
        public Image FaceImage => faceImage;
        public GameObject SpeechBubble => speechBubble;
        public GameObject WarningMark => warningMark;
        public GameObject Card => card;
        public TMP_Text DishNameText => dishNameText;
        public TMP_Text DishRemainingText => dishRemainingText;
        public GameObject Reaction => reaction;
        public Image ReactionImage => reactionImage;
        public TMP_Text ReactionQualityText => reactionQualityText;

        // Render Camera はシーンの Main Camera（補足 6.4）。Prefab からはシーンの物を指せないので、空なら起動時に入れる
        void Awake()
        {
            UseMainCamera();
            rowTemplate.gameObject.SetActive(false);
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
            customerBodyImage.sprite = images.GetSprite(GameSlotIds.CustomerBody);
            balloonImage.sprite = images.GetSprite(GameSlotIds.Balloon);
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

        public void ShowRemainingTime(string text) => remainingTimeText.text = text;

        public void ShowScore(string text) => scoreText.text = text;

        bool _paused;
        float _scoreTime;
        Vector3 _scoreScale;
        internal void SetPaused(bool paused) => _paused = paused;

        internal void PulseScore()
        {
            if (_scoreTime <= 0f) _scoreScale = scoreText.transform.localScale;
            _scoreTime = 0.35f;
            AdvanceScore(0f);
        }

        void AdvanceScore(float delta)
        {
            if (_scoreTime <= 0f) return;
            _scoreTime = Mathf.Max(0f, _scoreTime - delta);
            float t = _scoreTime / 0.35f;
            scoreText.transform.localScale = _scoreScale * (1f + 0.22f * t * t);
        }

        internal void StopScorePulse() => AdvanceScore(_scoreTime);

        void Update()
        {
            if (!_paused) AdvanceScore(Time.deltaTime);
        }

        void OnDisable() => StopScorePulse();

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

        public void ShowEffectivePower(float power01, string text)
        {
            knob.ShowEffectivePower(power01);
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

        public void ShowFace(Sprite face, bool warning)
        {
            faceImage.sprite = face;
            warningMark.SetActive(warning);
        }

        public void ShowCard(string dishName)
        {
            card.SetActive(true);
            dishNameText.text = dishName;
        }

        public void HideCard() => card.SetActive(false);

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

        public void ShowReaction(Sprite reactionSprite, string qualityText)
        {
            reaction.SetActive(true);
            reactionImage.sprite = reactionSprite;
            reactionQualityText.gameObject.SetActive(qualityText != null);
            reactionQualityText.text = qualityText ?? string.Empty;
        }

        public void HideReaction() => reaction.SetActive(false);

        static void SetVertical(RectTransform rect, float min, float max)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, min);
            rect.anchorMax = new Vector2(rect.anchorMax.x, max);
        }
    }
}
