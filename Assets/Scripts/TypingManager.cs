using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class TypingManager : MonoBehaviour
{
    public static TypingManager Instance;

    [Header("UI設定")]
    public TextMeshProUGUI typedTextUI;
    [Tooltip("ScoreManagerが無い場合のフォールバック用スコアUI（任意）")]
    public TextMeshProUGUI fallbackScoreUI;

    [Header("プレイヤーカラー（1=赤, 2=青）")]
    public Color redPlayerColor = new Color(1.0f, 0.25f, 0.25f);
    public Color bluePlayerColor = new Color(0.25f, 0.65f, 1.0f);
    [Tooltip("入力済みの文字色")]
    public Color typedColor = new Color(0.55f, 0.55f, 0.55f);

    [Header("担当割り当て設定")]
    [Tooltip("true: 文字ごとに赤→青→赤…と交互に割り当て / false: 交互ボーナス方式")]
    public bool assignColorPerCharacter = true;
    [Tooltip("単語の先頭文字を赤(1)から始めるか青(2)から始めるか（1 or 2）")]
    [Range(1, 2)] public int startPlayerIndex = 1;
    [Tooltip("担当外のプレイヤーが踏んだときにスタンさせるか")]
    public bool stunOnWrongPlayer = false;
    public float wrongPlayerStunDuration = 0.6f;

    [Header("スコア・交互ボーナス設定")]
    public int baseCharScore = 100;
    public int altBonusPerCombo = 50;

    [System.Serializable]
    public struct WordData
    {
        [TextArea(2, 4)]
        public string text; // 1行目にローマ字、2行目に日本語
    }

    [Header("ゲーム設定（出題する単語プール）")]
    public List<WordData> targetWordsPool = new List<WordData> {
        new WordData { text = "natsuyasumi\nなつやすみ" },
        new WordData { text = "wareware\nわれわれ" },
        new WordData { text = "tare\nたれ" },
        new WordData { text = "sarada\nさらだ" },
        new WordData { text = "wareta\nわれた" },
        new WordData { text = "dareda\nだれだ" }
    };

    [Header("オーディオ設定（効果音）")]
    public AudioClip correctKeySound;
    public AudioClip incorrectKeySound;
    public AudioClip clearSound;
    private AudioSource audioSource;

    private List<WordData> remainingWords = new List<WordData>();
    private WordData currentWordData;

    private string typingTargetWord;
    private string displaySubText;
    private int nextCharIndex = 0;

    // 各文字の担当プレイヤー（1 = 赤, 2 = 青）
    private int[] charAssignedPlayers;

    // 交互連携・スコア管理
    private int lastTypistIndex = 0;
    private int alternatingCombo = 0;
    private int localFallbackScore = 0;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        ResetAndShufflePool();
        LoadNextWord();
        UpdateFallbackScoreUI();
    }

    void ResetAndShufflePool()
    {
        remainingWords = new List<WordData>(targetWordsPool);

        for (int i = 0; i < remainingWords.Count; i++)
        {
            WordData temp = remainingWords[i];
            int randomIndex = Random.Range(i, remainingWords.Count);
            remainingWords[i] = remainingWords[randomIndex];
            remainingWords[randomIndex] = temp;
        }
    }

    void LoadNextWord()
    {
        if (remainingWords.Count == 0)
        {
            ResetAndShufflePool();
        }

        if (remainingWords.Count > 0)
        {
            currentWordData = remainingWords[0];
            remainingWords.RemoveAt(0);

            string[] lines = currentWordData.text.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);

            if (lines.Length > 0)
            {
                typingTargetWord = lines[0].Trim();
            }
            else
            {
                typingTargetWord = "ERROR";
            }

            if (lines.Length > 1)
            {
                displaySubText = lines[1].Trim();
            }
            else
            {
                displaySubText = "";
            }
        }

        nextCharIndex = 0;
        BuildCharAssignments();
        UpdateUI();
    }

    // 単語の各文字に「赤(1)」または「青(2)」を割り振る
    private void BuildCharAssignments()
    {
        if (string.IsNullOrEmpty(typingTargetWord))
        {
            charAssignedPlayers = new int[0];
            return;
        }

        charAssignedPlayers = new int[typingTargetWord.Length];
        int currentAssign = (startPlayerIndex == 2) ? 2 : 1;

        for (int i = 0; i < typingTargetWord.Length; i++)
        {
            charAssignedPlayers[i] = currentAssign;
            if (assignColorPerCharacter)
            {
                currentAssign = (currentAssign == 1) ? 2 : 1;
            }
        }
    }

    // 既存互換（プレイヤー指定なし）
    public void AppendChar(char c)
    {
        AppendChar(c, null);
    }

    // プレイヤー情報付き判定（成功/失敗）
    public void AppendChar(char c, PlayerController typist)
    {
        if (string.IsNullOrEmpty(typingTargetWord) || nextCharIndex >= typingTargetWord.Length) return;

        bool isCharMatch = (c == typingTargetWord[nextCharIndex]);
        int requiredPlayer = (charAssignedPlayers != null && nextCharIndex < charAssignedPlayers.Length)
            ? charAssignedPlayers[nextCharIndex]
            : 0;

        int typistIndex = typist != null ? typist.PlayerIndex : 0;

        // 担当カラーが指定されている場合、正しい色のプレイヤーかチェック
        bool isPlayerMatch = true;
        if (assignColorPerCharacter && requiredPlayer != 0 && typistIndex != 0)
        {
            isPlayerMatch = (typistIndex == requiredPlayer);
        }

        // 文字が一致し、かつ担当プレイヤーも合っていれば「成功」
        if (isCharMatch && isPlayerMatch)
        {
            HandleSuccess(typistIndex);
        }
        else
        {
            HandleFailure(c, typist, isCharMatch, isPlayerMatch, requiredPlayer);
        }
    }

    private void HandleSuccess(int typistIndex)
    {
        if (correctKeySound != null) audioSource.PlayOneShot(correctKeySound);

        int earnedScore = baseCharScore;
        if (typistIndex != 0 && lastTypistIndex != 0 && typistIndex != lastTypistIndex)
        {
            alternatingCombo++;
            earnedScore += altBonusPerCombo * alternatingCombo;
        }
        else if (typistIndex != 0 && typistIndex == lastTypistIndex && !assignColorPerCharacter)
        {
            alternatingCombo = 0;
        }

        if (typistIndex != 0)
        {
            lastTypistIndex = typistIndex;
        }

        localFallbackScore += earnedScore;
        UpdateFallbackScoreUI();

        nextCharIndex++;
        UpdateUI();

        if (nextCharIndex >= typingTargetWord.Length)
        {
            if (clearSound != null) audioSource.PlayOneShot(clearSound);

            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.AddScoreOnClear();
            }

            LoadNextWord();
        }
    }

    private void HandleFailure(char c, PlayerController typist, bool isCharMatch, bool isPlayerMatch, int requiredPlayer)
    {
        if (incorrectKeySound != null) audioSource.PlayOneShot(incorrectKeySound);

        alternatingCombo = 0;

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetCombo();
        }

        if (!isPlayerMatch && stunOnWrongPlayer && typist != null)
        {
            typist.StartStun(wrongPlayerStunDuration);
        }

        string reason = !isCharMatch
            ? $"文字不一致 ('{c}' != '{typingTargetWord[nextCharIndex]}')"
            : $"担当カラー不一致 (必要:{requiredPlayer}P / 入力:{typist?.PlayerIndex}P)";

        Debug.Log($"判定【失敗】: {reason} - コンボリセット");
    }

    private Color GetPlayerColor(int playerIdx)
    {
        if (playerIdx == 1) return redPlayerColor;
        if (playerIdx == 2) return bluePlayerColor;
        return Color.white;
    }

    void UpdateUI()
    {
        if (typedTextUI != null && !string.IsNullOrEmpty(typingTargetWord))
        {
            StringBuilder sb = new StringBuilder();
            string typedHex = ColorUtility.ToHtmlStringRGB(typedColor);

            for (int i = 0; i < typingTargetWord.Length; i++)
            {
                char ch = typingTargetWord[i];

                if (i < nextCharIndex)
                {
                    // 入力済みの文字
                    sb.Append($"<color=#{typedHex}>{ch}</color>");
                }
                else
                {
                    // 未入力の文字：赤(1P) / 青(2P) で色分け
                    int owner = (charAssignedPlayers != null && i < charAssignedPlayers.Length)
                        ? charAssignedPlayers[i]
                        : 0;
                    string colorHex = ColorUtility.ToHtmlStringRGB(GetPlayerColor(owner));

                    if (i == nextCharIndex)
                    {
                        // 次に打つべき文字は太字＆少し大きくして強調
                        sb.Append($"<b><size=115%><color=#{colorHex}>{ch}</color></size></b>");
                    }
                    else
                    {
                        sb.Append($"<color=#{colorHex}>{ch}</color>");
                    }
                }
            }

            string line1 = sb.ToString();

            if (!string.IsNullOrEmpty(displaySubText))
            {
                typedTextUI.text = line1 + "\n<color=white>" + displaySubText + "</color>";
            }
            else
            {
                typedTextUI.text = line1;
            }
        }
    }

    private void UpdateFallbackScoreUI()
    {
        if (fallbackScoreUI != null)
        {
            fallbackScoreUI.text = $"SCORE: {localFallbackScore}";
        }
    }

    public void ResetTyping()
    {
        alternatingCombo = 0;
        lastTypistIndex = 0;
        localFallbackScore = 0;
        UpdateFallbackScoreUI();

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetAll();
        }
        ResetAndShufflePool();
        LoadNextWord();
    }
}