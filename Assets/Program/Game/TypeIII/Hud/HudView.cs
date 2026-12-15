using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD の View（W16）。Game のシーンに1つ置く Prefab（Assets/Prefabs/Game/Hud.prefab）。
    // 部品の参照を持ち、HudPresenter から受け取った値を表示するだけにする。値は計算し直さない。
    // 画像と文言は制作データから割り当てる（#132 の後）。今は単色の図形と数だけを出す。
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] Canvas canvas;

        [Header("営業")]
        [SerializeField] Text remainingTimeText;
        [SerializeField] Text scoreText;

        [Header("温度計")]
        // 目印と適温帯は anchor の y（0〜1）で位置を出す
        [SerializeField] RectTransform temperatureMarker;
        [SerializeField] RectTransform targetBand;
        [SerializeField] Text temperatureText;

        [Header("火力のつまみ")]
        [SerializeField] RectTransform setPowerFill;
        [SerializeField] RectTransform effectivePowerFill;
        [SerializeField] Text setPowerText;
        [SerializeField] Text effectivePowerText;
        [SerializeField] GameObject weakenedMark;
        [SerializeField] RectTransform burnMark;
        [SerializeField] Text flameStageText;

        [Header("鍋側の表情")]
        [SerializeField] Image faceImage;
        [SerializeField] GameObject speechBubble;
        [SerializeField] GameObject warningMark;
        [SerializeField] Color faceNormal = new Color(0.85f, 0.85f, 0.85f);
        [SerializeField] Color faceCompleted = new Color(0.4f, 0.8f, 0.4f);
        [SerializeField] Color faceWarning = new Color(0.95f, 0.35f, 0.2f);

        [Header("メニューカード")]
        [SerializeField] GameObject card;
        [SerializeField] Text dishNameText;
        [SerializeField] Text dishRemainingText;
        [SerializeField] RectTransform rowContainer;
        // 行の型。非表示のまま rowContainer の子に置き、必要な数だけ複製する
        [SerializeField] StepRowView rowTemplate;
        [SerializeField] Color heatLow = new Color(0.4f, 0.6f, 1f);
        [SerializeField] Color heatMid = new Color(1f, 0.75f, 0.3f);
        [SerializeField] Color heatHigh = new Color(1f, 0.3f, 0.25f);

        [Header("客の反応")]
        [SerializeField] GameObject reaction;
        [SerializeField] Image reactionImage;
        [SerializeField] Text reactionQualityText;
        [SerializeField] Color reactionSuccess = new Color(0.4f, 0.8f, 0.4f);
        [SerializeField] Color reactionAngry = new Color(0.9f, 0.25f, 0.25f);

        readonly List<StepRowView> _rows = new List<StepRowView>();
        readonly List<StepRowView> _active = new List<StepRowView>();

        public Canvas Canvas => canvas;
        public Text RemainingTimeText => remainingTimeText;
        public Text ScoreText => scoreText;
        public RectTransform TemperatureMarker => temperatureMarker;
        public RectTransform TargetBand => targetBand;
        public Text TemperatureText => temperatureText;
        public RectTransform SetPowerFill => setPowerFill;
        public RectTransform EffectivePowerFill => effectivePowerFill;
        public Text SetPowerText => setPowerText;
        public Text EffectivePowerText => effectivePowerText;
        public GameObject WeakenedMark => weakenedMark;
        public RectTransform BurnMark => burnMark;
        public Text FlameStageText => flameStageText;
        public Image FaceImage => faceImage;
        public GameObject SpeechBubble => speechBubble;
        public GameObject WarningMark => warningMark;
        public GameObject Card => card;
        public Text DishNameText => dishNameText;
        public Text DishRemainingText => dishRemainingText;
        public GameObject Reaction => reaction;
        public Image ReactionImage => reactionImage;
        public Text ReactionQualityText => reactionQualityText;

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

        public void ShowRemainingTime(string text) => remainingTimeText.text = text;

        public void ShowScore(string text) => scoreText.text = text;

        // 位置は Presenter が 0〜1 にそろえて渡す（D05-4 の端で止めるのも Presenter）。
        // View の Clamp01 は範囲外の念のための守りで、NaN は通すので、NaN を落とすのは Presenter の Position01 だけ
        public void ShowTemperature(float position01, string text)
        {
            SetVertical(temperatureMarker, Mathf.Clamp01(position01), Mathf.Clamp01(position01));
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
        }

        public void HideTargetBand() => targetBand.gameObject.SetActive(false);

        public void ShowSetPower(float power01, string text)
        {
            SetHorizontalFill(setPowerFill, power01);
            setPowerText.text = text;
        }

        public void ShowEffectivePower(float power01, string text)
        {
            SetHorizontalFill(effectivePowerFill, power01);
            effectivePowerText.text = text;
        }

        public void ShowFireWeakened(bool weakened) => weakenedMark.SetActive(weakened);

        public void ShowBurnMark(float position01)
        {
            var x = Mathf.Clamp01(position01);
            burnMark.anchorMin = new Vector2(x, burnMark.anchorMin.y);
            burnMark.anchorMax = new Vector2(x, burnMark.anchorMax.y);
        }

        public void ShowFlameStage(string text) => flameStageText.text = text;

        public Color FaceColor(PotFace face)
        {
            switch (face)
            {
                case PotFace.Completed: return faceCompleted;
                case PotFace.NearBurnWarning: return faceWarning;
                default: return faceNormal;
            }
        }

        Text _speechText;

        public void ShowSpeech(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                speechBubble.SetActive(false);
                if (_speechText != null) _speechText.text = string.Empty;
                return;
            }
            if (_speechText == null)
            {
                var label = new GameObject("SpeechText", typeof(RectTransform), typeof(Text));
                label.layer = speechBubble.layer;
                _speechText = label.GetComponent<Text>();
                var rect = _speechText.rectTransform;
                rect.SetParent(speechBubble.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(12f, 8f);
                rect.offsetMax = -rect.offsetMin;
                _speechText.font = scoreText.font;
                _speechText.fontSize = 32;
                _speechText.resizeTextForBestFit = true;
                _speechText.resizeTextMaxSize = 32;
                _speechText.color = Color.black;
                _speechText.alignment = TextAnchor.MiddleCenter;
                _speechText.raycastTarget = false;
                _speechText.supportRichText = false;
            }
            _speechText.text = line;
            speechBubble.SetActive(true);
        }

        public void ShowFace(PotFace face, bool warning)
        {
            faceImage.color = FaceColor(face);
            warningMark.SetActive(warning);
        }

        public Color HeatColor(HeatLevel heat)
        {
            switch (heat)
            {
                case HeatLevel.Low: return heatLow;
                case HeatLevel.High: return heatHigh;
                default: return heatMid;
            }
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

        public Color ReactionColor(bool success) => success ? reactionSuccess : reactionAngry;

        public void ShowReaction(bool success, string qualityText)
        {
            reaction.SetActive(true);
            reactionImage.color = ReactionColor(success);
            reactionQualityText.gameObject.SetActive(qualityText != null);
            reactionQualityText.text = qualityText ?? string.Empty;
        }

        public void HideReaction() => reaction.SetActive(false);

        static void SetVertical(RectTransform rect, float min, float max)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, min);
            rect.anchorMax = new Vector2(rect.anchorMax.x, max);
        }

        static void SetHorizontalFill(RectTransform rect, float value)
        {
            rect.anchorMax = new Vector2(Mathf.Clamp01(value), rect.anchorMax.y);
        }
    }
}
