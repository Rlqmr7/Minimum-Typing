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

    [Header("次のキーの光の柱ガイド設定（1本使い回し）")]
    [Tooltip("次の文字に対応するキーの上に柱型の光を表示するか")]
    public bool showNextKeyBeam = true;
    [Tooltip("各プレイヤー（1P〜4P / 要素数4）のガイド柱表示設定（開始時にGameSetupDataから反映）")]
    public bool[] showBeamForPlayers = new bool[GameSetupData.MaxPlayers] { false, true, false, true };
    [Tooltip("シーンに1つだけ置く使い回し用の光の柱")]
    public GameObject sharedGuideBeam;
    [Tooltip("柱の色を変えるRenderer（未指定ならsharedGuideBeamから自動取得）")]
    public Renderer sharedBeamRenderer;
    [Tooltip("キー座標から上へずらす高さオフセット")]
    public float beamYOffset = 0.25f;
    [Tooltip("担当プレイヤーの色を柱にも反映するか")]
    public bool tintBeamByAssignedPlayer = true;
    [Tooltip("柱の透明度（0〜1）")]
    [Range(0.05f, 1f)] public float beamAlpha = 0.45f;
    [Tooltip("Emissionが有効な場合の強さ倍率（白飛び防止用）")]
    [Range(0f, 3f)] public float emissionIntensity = 0.8f;

    [Header("プレイヤーカラー（1P〜4P / 要素数4）")]
    public Color[] playerColors = new Color[GameSetupData.MaxPlayers]
    {
        new Color(1.0f, 0.25f, 0.25f), // 1P: 赤
        new Color(0.25f, 0.65f, 1.0f), // 2P: 青
        new Color(1.0f, 0.85f, 0.20f), // 3P: 黄
        new Color(0.30f, 0.90f, 0.45f)  // 4P: 緑
    };
    [Tooltip("入力済みの文字色")]
    public Color typedColor = new Color(0.55f, 0.55f, 0.55f);

    [Header("担当割り当て設定")]
    [Tooltip("true: 文字ごとに参加人数（1〜playerCount）順で割り当て / false: 交互ボーナス方式")]
    public bool assignColorPerCharacter = true;
    [Tooltip("単語の先頭文字を誰から始めるか（1〜4）")]
    [Range(1, 4)] public int startPlayerIndex = 1;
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

    // 各文字の担当プレイヤー番号（1 〜 playerCount）
    private int[] charAssignedPlayers;

    // 交互連携・スコア管理
    private int lastTypistIndex = 0;
    private int alternatingCombo = 0;
    private int localFallbackScore = 0;

    // 小文字キー文字 -> PhysicalKey の対応表
    private readonly Dictionary<char, PhysicalKey> keyMap = new Dictionary<char, PhysicalKey>();

    private int ActivePlayerCount => Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

    void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        audioSource = GetComponent<AudioSource>();

        if (sharedGuideBeam != null && sharedBeamRenderer == null)
        {
            sharedBeamRenderer = sharedGuideBeam.GetComponentInChildren<Renderer>();
        }

        BuildKeyMap();
        HideSharedBeam();
    }

    private void BuildKeyMap()
    {
        keyMap.Clear();
        PhysicalKey[] keys = FindObjectsByType<PhysicalKey>(FindObjectsSortMode.None);

        foreach (PhysicalKey key in keys)
        {
            if (key == null) continue;
            char c = char.ToLowerInvariant(key.keyValue);
            if (!keyMap.ContainsKey(c))
            {
                keyMap.Add(c, key);
            }
        }
    }

    private void HideSharedBeam()
    {
        if (sharedGuideBeam != null)
        {
            sharedGuideBeam.SetActive(false);
        }
    }

    private bool IsBeamEnabledForPlayer(int playerNumber)
    {
        if (playerNumber < 1 || playerNumber > GameSetupData.MaxPlayers) return false;
        if (showBeamForPlayers == null || showBeamForPlayers.Length < playerNumber) return true;
        return showBeamForPlayers[playerNumber - 1];
    }

    private void UpdateNextKeyBeam()
    {
        if (sharedGuideBeam == null) return;

        if (!showNextKeyBeam || string.IsNullOrEmpty(typingTargetWord) || nextCharIndex >= typingTargetWord.Length)
        {
            HideSharedBeam();
            return;
        }

        // 次の文字の担当プレイヤー番号（1〜4）を確認
        int owner = (charAssignedPlayers != null && nextCharIndex < charAssignedPlayers.Length)
            ? charAssignedPlayers[nextCharIndex]
            : 0;

        // 担当プレイヤーのガイド設定がOFFなら非表示にして終了
        if (owner >= 1 && !IsBeamEnabledForPlayer(owner))
        {
            HideSharedBeam();
            return;
        }

        if (keyMap.Count == 0)
        {
            BuildKeyMap();
        }

        char targetChar = char.ToLowerInvariant(typingTargetWord[nextCharIndex]);
        if (!keyMap.TryGetValue(targetChar, out PhysicalKey targetKey) || targetKey == null)
        {
            HideSharedBeam();
            return;
        }

        Vector3 basePos = targetKey.transform.position;
        if (targetKey.keyRenderer != null)
        {
            basePos = targetKey.keyRenderer.bounds.center;
        }
        else if (targetKey.visualMesh != null)
        {
            basePos = targetKey.visualMesh.position;
        }

        sharedGuideBeam.transform.position = basePos + new Vector3(0f, beamYOffset, 0f);

        if (tintBeamByAssignedPlayer && sharedBeamRenderer != null)
        {
            Color c = (owner >= 1) ? GetPlayerColor(owner) : Color.cyan;
            Color baseCol = c;
            baseCol.a = beamAlpha;

            Material mat = sharedBeamRenderer.material;

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseCol);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.color = baseCol;
            }

            if (mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", c * emissionIntensity);
            }
        }

        sharedGuideBeam.SetActive(true);
    }

    void Start()
    {
        // キャラクター選択画面で選んだ各プレイヤー（1P〜4P）のガイド設定を反映
        if (showBeamForPlayers == null || showBeamForPlayers.Length < GameSetupData.MaxPlayers)
        {
            showBeamForPlayers = new bool[GameSetupData.MaxPlayers];
        }

        for (int i = 0; i < GameSetupData.MaxPlayers; i++)
        {
            showBeamForPlayers[i] = GameSetupData.GetShowGuide(i);
        }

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

    // 単語の各文字に参加人数（1 〜 ActivePlayerCount）の範囲で担当を割り振る
    private void BuildCharAssignments()
    {
        if (string.IsNullOrEmpty(typingTargetWord))
        {
            charAssignedPlayers = new int[0];
            return;
        }

        int playerCount = ActivePlayerCount;
        int clampedStart = Mathf.Clamp(startPlayerIndex, 1, playerCount);
        int currentAssign = clampedStart;

        charAssignedPlayers = new int[typingTargetWord.Length];

        for (int i = 0; i < typingTargetWord.Length; i++)
        {
            charAssignedPlayers[i] = currentAssign;
            if (assignColorPerCharacter)
            {
                currentAssign++;
                if (currentAssign > playerCount)
                {
                    currentAssign = 1;
                }
            }
        }
    }

    public void AppendChar(char c)
    {
        AppendChar(c, null);
    }

    public void AppendChar(char c, PlayerController typist)
    {
        if (!GameStartCountdown.IsGameplayActive) return;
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

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddScoreOnChar(typistIndex);
        }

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

    private Color GetPlayerColor(int playerNumber)
    {
        int idx = playerNumber - 1;
        if (playerColors != null && idx >= 0 && idx < playerColors.Length)
        {
            return playerColors[idx];
        }
        return Color.white;
    }

    void UpdateUI()
    {
        UpdateNextKeyBeam();

        if (typedTextUI != null && !string.IsNullOrEmpty(typingTargetWord))
        {
            StringBuilder sb = new StringBuilder();
            string typedHex = ColorUtility.ToHtmlStringRGB(typedColor);

            for (int i = 0; i < typingTargetWord.Length; i++)
            {
                char ch = typingTargetWord[i];

                if (i < nextCharIndex)
                {
                    sb.Append($"<color=#{typedHex}>{ch}</color>");
                }
                else
                {
                    int owner = (charAssignedPlayers != null && i < charAssignedPlayers.Length)
                        ? charAssignedPlayers[i]
                        : 0;
                    string colorHex = ColorUtility.ToHtmlStringRGB(GetPlayerColor(owner));

                    if (i == nextCharIndex)
                    {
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