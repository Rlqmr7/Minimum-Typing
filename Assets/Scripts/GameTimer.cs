using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement; // シーン遷移に必要

public class GameTimer : MonoBehaviour
{
    [Header("UI設定")]
    public TextMeshProUGUI timerText; // 左上の残り時間を表示するTextMeshPro
    [Tooltip("3秒カウントダウンと同じTextMeshPro（残り30秒・10秒通知用）")]
    public TextMeshProUGUI warningText;

    [Header("タイマー設定")]
    public float timeLimit = 180f;    // 3分 = 180秒
    [Tooltip("1回目の警告を出す残り秒数")]
    public float firstWarningSeconds = 30f;
    public string firstWarningMessage = "残り30秒";
    [Tooltip("2回目の警告を出す残り秒数")]
    public float secondWarningSeconds = 10f;
    public string secondWarningMessage = "残り10秒";
    [Tooltip("警告テキストを表示し続ける秒数")]
    public float warningDisplayDuration = 3f;

    private float currentTime;
    private bool isPlaying = true;
    private bool hasShownFirstWarning = false;
    private bool hasShownSecondWarning = false;
    private float warningHideTimer = 0f;

    void Start()
    {
        currentTime = timeLimit;
        ClearWarningText();
        UpdateTimerUI();
    }

    void Update()
    {
        if (!isPlaying) return;

        // 開始カウントダウン中はタイマーを進めない
        if (!GameStartCountdown.IsGameplayActive) return;

        // 警告テキストの自動消去タイマー
        if (warningHideTimer > 0f)
        {
            warningHideTimer -= Time.deltaTime;
            if (warningHideTimer <= 0f)
            {
                ClearWarningText();
            }
        }

        // 時間を減らす
        if (currentTime > 0f)
        {
            currentTime -= Time.deltaTime;

            if (!hasShownFirstWarning && currentTime <= firstWarningSeconds && currentTime > 0f)
            {
                hasShownFirstWarning = true;
                ShowWarningText(firstWarningMessage);
            }

            if (!hasShownSecondWarning && currentTime <= secondWarningSeconds && currentTime > 0f)
            {
                hasShownSecondWarning = true;
                ShowWarningText(secondWarningMessage);
            }

            if (currentTime <= 0f)
            {
                currentTime = 0f;
                isPlaying = false;
                ClearWarningText();
                OnTimeUp();
            }
            UpdateTimerUI();
        }
    }

    private void ShowWarningText(string message)
    {
        if (warningText != null)
        {
            warningText.text = message;
            warningText.gameObject.SetActive(true);
        }
        warningHideTimer = Mathf.Max(0.1f, warningDisplayDuration);
    }

    private void ClearWarningText()
    {
        warningHideTimer = 0f;
        if (warningText != null)
        {
            warningText.text = "";
        }
    }

    // UIの表示を更新するメソッド
    void UpdateTimerUI()
    {
        if (timerText != null)
        {
            // 分と秒を計算
            int minutes = Mathf.FloorToInt(currentTime / 60f);
            int seconds = Mathf.FloorToInt(currentTime % 60f);

            if (minutes > 0)
            {
                timerText.text = $"残り {minutes}m {seconds:00}s";
            }
            else
            {
                timerText.text = $"残り {seconds}s";
            }
        }
    }

    // 時間切れになったときの処理
    void OnTimeUp()
    {
        Debug.Log("タイムアップ！リザルト画面に移動します");

        // --- ScoreManagerから現在のスコアを取得して保存する ---
        int finalScore = 0;
        if (ScoreManager.Instance != null)
        {
            finalScore = ScoreManager.Instance.GetScore();
        }

        PlayerPrefs.SetInt("PlayerScore", finalScore);
        PlayerPrefs.Save(); // 保存を確定
        // --------------------------------------------------

        // リザルト画面（ResultScene）へシーン遷移
        SceneManager.LoadScene("ResultScene");
    }

    // 外からタイマーをリスタートさせたい時用
    public void ResetTimer()
    {
        currentTime = timeLimit;
        isPlaying = true;
        hasShownFirstWarning = false;
        hasShownSecondWarning = false;
        ClearWarningText();
        UpdateTimerUI();
    }
}