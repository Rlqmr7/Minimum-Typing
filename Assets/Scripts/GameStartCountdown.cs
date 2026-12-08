using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class GameStartCountdown : MonoBehaviour
{
    public static GameStartCountdown Instance { get; private set; }

    [Header("UI表示")]
    [Tooltip("カウントダウン数字や「START!」を表示するテキスト")]
    public TextMeshProUGUI countdownText;
    [Tooltip("カウント終了後にテキストを自動で消すか")]
    public bool hideTextAfterStart = true;
    [Tooltip("「START!」を表示する秒数")]
    public float startMessageDuration = 0.8f;

    [Header("カウント設定")]
    [Tooltip("カウント開始の数字（3なら 3, 2, 1）")]
    public int startFromSeconds = 3;
    [Tooltip("1カウントあたりの秒数")]
    public float stepInterval = 1.0f;
    public string goMessage = "START!";

    [Header("効果音（任意）")]
    public AudioClip tickSound;
    public AudioClip startSound;

    private AudioSource audioSource;

    /// <summary>
    /// カウントダウンが終わってプレイ可能になったら true
    /// </summary>
    public static bool IsGameplayActive { get; private set; } = true;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        audioSource = GetComponent<AudioSource>();

        // シーン読み込み直後の1フレーム目から動かないよう先にfalseにしておく
        IsGameplayActive = false;
    }

    void Start()
    {
        StartCoroutine(CountdownRoutine());
    }

    private IEnumerator CountdownRoutine()
    {
        IsGameplayActive = false;

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);
        }

        int current = Mathf.Max(1, startFromSeconds);

        while (current > 0)
        {
            if (countdownText != null)
            {
                countdownText.text = current.ToString();
            }

            if (tickSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(tickSound);
            }

            yield return new WaitForSeconds(stepInterval);
            current--;
        }

        if (countdownText != null)
        {
            countdownText.text = goMessage;
        }

        if (startSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(startSound);
        }

        IsGameplayActive = true;

        if (startMessageDuration > 0f)
        {
            yield return new WaitForSeconds(startMessageDuration);
        }

        if (hideTextAfterStart && countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsGameplayActive = true;
        }
    }
}