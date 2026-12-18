using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hackathon26Win07.Result
{
    // 文字の書体・大きさ・色は Prefab の TMP の文字が持ち、ここでは文字だけを書く（W47）
    public sealed class ResultView : MonoBehaviour
    {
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

        internal Button Back => back;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Result Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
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
    }
}
