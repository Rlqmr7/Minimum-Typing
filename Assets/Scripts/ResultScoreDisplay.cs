using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class ResultScoreDisplay : MonoBehaviour
{
    private const string ScoreKey = "PlayerScore";
    private const string HasNewScoreKey = "HasNewPlayerScore";
    private const string RankingJsonKey = "ScoreRankingJson";

    [Header("スコア表示用テキスト")]
    public TextMeshProUGUI scoreText;

    [Header("ランキング表示用テキスト（任意）")]
    public TextMeshProUGUI rankingText;
    [Tooltip("保存する順位の数")]
    public int maxRankingCount = 5;

    [Serializable]
    private class RankingEntry
    {
        public int score;
        public int playerCount;
        public string date;
    }

    [Serializable]
    private class RankingSaveData
    {
        public List<RankingEntry> entries = new List<RankingEntry>();
    }

    void Start()
    {
        int score = PlayerPrefs.GetInt(ScoreKey, 0);

        if (scoreText != null)
        {
            scoreText.text = $"スコア: {score} 点";
        }

        RankingSaveData data = LoadRanking();

        // 今回のプレイ結果が未登録ならランキングに追加（リロードでの二重登録を防止）
        if (PlayerPrefs.GetInt(HasNewScoreKey, 0) == 1)
        {
            data.entries.Add(new RankingEntry
            {
                score = score,
                playerCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers),
                date = DateTime.Now.ToString("MM/dd HH:mm")
            });

            data.entries.Sort((a, b) => b.score.CompareTo(a.score));
            if (data.entries.Count > maxRankingCount)
            {
                data.entries.RemoveRange(maxRankingCount, data.entries.Count - maxRankingCount);
            }

            SaveRanking(data);
            PlayerPrefs.SetInt(HasNewScoreKey, 0);
            PlayerPrefs.Save();
        }

        UpdateRankingUI(data);
    }

    private RankingSaveData LoadRanking()
    {
        string json = PlayerPrefs.GetString(RankingJsonKey, "");
        if (string.IsNullOrEmpty(json))
        {
            return new RankingSaveData();
        }

        RankingSaveData loaded = JsonUtility.FromJson<RankingSaveData>(json);
        return loaded ?? new RankingSaveData();
    }

    private void SaveRanking(RankingSaveData data)
    {
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(RankingJsonKey, json);
        PlayerPrefs.Save();
    }

    private void UpdateRankingUI(RankingSaveData data)
    {
        if (rankingText == null) return;

        if (data.entries == null || data.entries.Count == 0)
        {
            rankingText.text = "ランキング\nまだ記録がありません";
            return;
        }

        List<string> lines = new List<string> { "ランキング TOP5" };
        for (int i = 0; i < data.entries.Count; i++)
        {
            RankingEntry e = data.entries[i];
            lines.Add($"{i + 1}位: {e.score} 点 ({e.playerCount}人 / {e.date})");
        }

        rankingText.text = string.Join("\n", lines);
    }

    // テストやリセットボタンから呼べるランキング消去用
    public void ClearRanking()
    {
        PlayerPrefs.DeleteKey(RankingJsonKey);
        PlayerPrefs.Save();
        UpdateRankingUI(new RankingSaveData());
    }
}