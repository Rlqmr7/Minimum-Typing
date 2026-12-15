using System.Collections;
using TMPro;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    [Header("UI設定")]
    public TextMeshProUGUI scoreText;        // スコアを表示するTextMeshPro
    public TextMeshProUGUI comboText;        // コンボ数を表示するTextMeshPro（例: "3 コンボ"）
    [Tooltip("スコア加算時に拡大させる対象（空ならscoreTextを使う。バッジ全体も可）")]
    public RectTransform scorePunchTarget;
    [Tooltip("コンボ更新時に拡大させる対象（空ならcomboTextを使う）")]
    public RectTransform comboPunchTarget;

    [Header("キャラ別ポイント設定（低め=1, 普通=3, 高め=5）")]
    [Tooltip("キャラ選択（GameSetupData）に応じて1/3/5ptを適用するか")]
    public bool useCharacterPoints = true;
    public int lowPoints = 1;
    public int normalPoints = 3;
    public int highPoints = 5;

    [Header("フォールバック用ポイント設定（キャラ連動OFFや未指定時）")]
    [Tooltip("1Pがキーを押した瞬間の獲得ポイント")]
    public int p1PointsOnPress = 5;
    [Tooltip("2Pがキーを押した瞬間の獲得ポイント")]
    public int p2PointsOnPress = 2;
    [Tooltip("その他のプレイヤー番号（3P以降や未指定時）の獲得ポイント")]
    public int defaultOtherPlayerPointsOnPress = 1;
    [Tooltip("押した瞬間のポイントにコンボ倍率を掛けるか（falseなら固定ポイントをそのまま加算）")]
    public bool multiplyByComboOnPress = false;
    [Tooltip("押した瞬間にコンボも増やすか")]
    public bool incrementComboOnPress = true;

    [Header("スコア・コンボ設定")]
    private int currentScore = 0;
    private int comboCount = 0;              // 現在のコンボ数
    [Tooltip("単語クリア時の追加ボーナス（押した瞬間に反映するなら0でもOK）")]
    public int baseScorePerWord = 0;        // 1単語あたりの追加スコア

    [Header("ポップ演出設定")]
    [SerializeField] private float scorePunchScale = 1.22f;
    [SerializeField] private float scorePunchDuration = 0.16f;
    [SerializeField] private float comboPunchScale = 1.28f;
    [SerializeField] private float comboPunchDuration = 0.18f;

    private Coroutine scorePunchCoroutine;
    private Coroutine comboPunchCoroutine;
    private Vector3 baseScoreScale = Vector3.one;
    private Vector3 baseComboScale = Vector3.one;
    private bool hasScoreBaseScale = false;
    private bool hasComboBaseScale = false;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        InitPunchTargets();
    }

    private void InitPunchTargets()
    {
        if (scorePunchTarget == null && scoreText != null)
        {
            scorePunchTarget = scoreText.rectTransform;
        }

        if (scorePunchTarget != null)
        {
            baseScoreScale = scorePunchTarget.localScale;
            hasScoreBaseScale = true;
        }

        if (comboPunchTarget == null && comboText != null)
        {
            comboPunchTarget = comboText.rectTransform;
        }

        if (comboPunchTarget != null)
        {
            baseComboScale = comboPunchTarget.localScale;
            hasComboBaseScale = true;
        }
    }

    void Start()
    {
        UpdateUI(animateScore: false, animateCombo: false);
    }

    /// <summary>
    /// キーを押した瞬間に呼ぶ（キャラ別：低め=1 / 普通=3 / 高め=5）
    /// </summary>
    public void AddScoreOnChar(int playerIndex)
    {
        if (incrementComboOnPress)
        {
            comboCount++;
        }

        int basePoints = GetPointsForPlayer(playerIndex);
        int comboMultiplier = multiplyByComboOnPress ? Mathf.Max(1, comboCount) : 1;
        int earnedScore = Mathf.RoundToInt(basePoints * comboMultiplier);
        currentScore += earnedScore;

        Debug.Log($"キー押下即反映！({playerIndex}P) +{earnedScore}pt / {comboCount}コンボ (合計: {currentScore})");
        UpdateUI(animateScore: true, animateCombo: incrementComboOnPress && comboCount > 1);
    }

    private int GetPointsForPlayer(int playerIndex)
    {
        if (useCharacterPoints && playerIndex >= 1 && playerIndex <= GameSetupData.MaxPlayers)
        {
            PlayerCharacterType character = GameSetupData.GetCharacter(playerIndex - 1);
            switch (character)
            {
                case PlayerCharacterType.BeginnerAlien:
                case PlayerCharacterType.FastAlien:
                    return lowPoints;
                case PlayerCharacterType.SlowAlien:
                    return highPoints;
                case PlayerCharacterType.NormalAlien:
                default:
                    return normalPoints;
            }
        }

        switch (playerIndex)
        {
            case 1:
                return p1PointsOnPress;
            case 2:
                return p2PointsOnPress;
            default:
                return defaultOtherPlayerPointsOnPress;
        }
    }

    // 単語クリア時に呼ばれる（追加ボーナスがある場合に使う）
    public void AddScoreOnClear()
    {
        if (baseScorePerWord <= 0) return;

        int earnedScore = multiplyByComboOnPress ? baseScorePerWord * Mathf.Max(1, comboCount) : baseScorePerWord;
        currentScore += earnedScore;

        Debug.Log($"単語クリアボーナス！ +{earnedScore}pt (合計: {currentScore})");
        UpdateUI(animateScore: true, animateCombo: false);
    }

    // 不正解のときにコンボをリセットする
    public void ResetCombo()
    {
        if (comboCount > 0)
        {
            Debug.Log("コンボが途切れました…！");
        }
        comboCount = 0;
        UpdateUI(animateScore: false, animateCombo: false);
    }

    // 全リセット（ゲーム開始時ややり直し用）
    public void ResetAll()
    {
        currentScore = 0;
        comboCount = 0;
        UpdateUI(animateScore: false, animateCombo: false);
    }

    public int GetScore()
    {
        return currentScore;
    }

    // UIの表示更新
    void UpdateUI(bool animateScore = false, bool animateCombo = false)
    {
        if (scoreText != null)
        {
            scoreText.text = $"スコア : {currentScore}";
        }

        if (comboText != null)
        {
            if (comboCount > 1)
            {
                comboText.text = $"{comboCount} コンボ";
            }
            else
            {
                comboText.text = ""; // 1コンボ以下なら非表示
            }
        }

        if (animateScore)
        {
            PlayPunch(ref scorePunchCoroutine, scorePunchTarget, baseScoreScale, hasScoreBaseScale, scorePunchScale, scorePunchDuration);
        }

        if (animateCombo)
        {
            PlayPunch(ref comboPunchCoroutine, comboPunchTarget, baseComboScale, hasComboBaseScale, comboPunchScale, comboPunchDuration);
        }
    }

    private void PlayPunch(
        ref Coroutine activeCoroutine,
        RectTransform target,
        Vector3 baseScale,
        bool hasBase,
        float punchScale,
        float duration)
    {
        if (target == null || !hasBase) return;

        if (activeCoroutine != null)
        {
            StopCoroutine(activeCoroutine);
        }

        activeCoroutine = StartCoroutine(PunchCoroutine(target, baseScale, punchScale, duration));
    }

    private IEnumerator PunchCoroutine(RectTransform target, Vector3 baseScale, float punchScale, float duration)
    {
        target.localScale = baseScale;
        Vector3 peakScale = baseScale * punchScale;

        float half = Mathf.Max(0.01f, duration * 0.5f);
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float easeOut = 1f - Mathf.Pow(1f - t, 2f);
            target.localScale = Vector3.Lerp(baseScale, peakScale, easeOut);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float easeIn = t * t;
            target.localScale = Vector3.Lerp(peakScale, baseScale, easeIn);
            yield return null;
        }

        target.localScale = baseScale;
    }
}