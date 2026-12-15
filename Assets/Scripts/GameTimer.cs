using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement; // シーン遷移に必要

public class GameTimer : MonoBehaviour
{
    [Header("UI設定")]
    public TextMeshProUGUI timerText; // 左上の残り時間を表示するTextMeshPro
    [Tooltip("3秒カウントダウンと同じTextMeshPro（残り30秒・10秒・タイムアップ通知用）")]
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

    [Header("タイムアップ演出設定")]
    public string timeUpMessage = "タイムアップ";
    [Tooltip("タイムアップを表示してからリザルト画面へ遷移するまでの秒数")]
    public float timeUpDisplayDuration = 3f;
    public string resultSceneName = "ResultScene";

    private float currentTime;
    private bool isPlaying = true;
    private bool isTimeUpSequenceRunning = false;
    private bool hasShownFirstWarning = false;
    private bool hasShownSecondWarning = false;
    private float warningHideTimer = 0f;
    private Coroutine timeUpCoroutine;

    void Start()
    {
        currentTime = timeLimit;
        ClearWarningText();
        UpdateTimerUI();
    }

    void Update()
    {
        if (!isPlaying || isTimeUpSequenceRunning) return;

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
                UpdateTimerUI();
                OnTimeUp();
            }
            else
            {
                UpdateTimerUI();
            }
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
        if (isTimeUpSequenceRunning) return;

        Debug.Log("タイムアップ！3秒後にリザルト画面に移動します");

        // --- ScoreManagerから現在のスコアを取得して保存する ---
        int finalScore = 0;
        if (ScoreManager.Instance != null)
        {
            finalScore = ScoreManager.Instance.GetScore();
        }

        PlayerPrefs.SetInt("PlayerScore", finalScore);
        PlayerPrefs.SetInt("HasNewPlayerScore", 1);
        PlayerPrefs.Save(); // 保存を確定
        // --------------------------------------------------

        if (timeUpCoroutine != null)
        {
            StopCoroutine(timeUpCoroutine);
        }
        timeUpCoroutine = StartCoroutine(TimeUpRoutine());
    }

    private IEnumerator TimeUpRoutine()
    {
        isTimeUpSequenceRunning = true;
        warningHideTimer = 0f;

        if (warningText != null)
        {
            warningText.text = timeUpMessage;
            warningText.gameObject.SetActive(true);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, timeUpDisplayDuration));

        if (!string.IsNullOrEmpty(resultSceneName))
        {
            SceneManager.LoadScene(resultSceneName);
        }
    }

    // 外からタイマーをリスタートさせたい時用
    public void ResetTimer()
    {
        if (timeUpCoroutine != null)
        {
            StopCoroutine(timeUpCoroutine);
            timeUpCoroutine = null;
        }

        currentTime = timeLimit;
        isPlaying = true;
        isTimeUpSequenceRunning = false;
        hasShownFirstWarning = false;
        hasShownSecondWarning = false;
        ClearWarningText();
        UpdateTimerUI();
    }
}