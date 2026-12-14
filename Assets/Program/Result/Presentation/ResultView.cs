using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hackathon26Win07.Result
{
    public sealed class ResultView : MonoBehaviour
    {
        [SerializeField] Text scoreLabel;
        [SerializeField] Text highScoreLabel;
        [SerializeField] Text score;
        [SerializeField] Text highScore;
        [SerializeField] Text success;
        [SerializeField] Text failure;
        [SerializeField] Text averageQuality;
        [SerializeField] GameObject saveWarning;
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

            font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP"
            }, 96);
            foreach (var label in GetComponentsInChildren<Text>(true))
                label.font = font;
        }

        internal void ShowLabels(string current, string best, string returnToTitle)
        {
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
            saveWarning.SetActive(display?.HighScore.SaveFailed == true);
        }

        void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
