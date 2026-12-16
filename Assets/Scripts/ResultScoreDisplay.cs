using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class ResultScoreDisplay : MonoBehaviour
{
    private const string ScoreKey = "PlayerScore";
    private const string HasNewScoreKey = "HasNewPlayerScore";
    private const string RankingJsonKeyPrefix = "ScoreRankingJson_";

    [Header("スコア表示用テキスト")]
    public TextMeshProUGUI scoreText;

    [Header("ランキング表示用テキスト（任意）")]
    public TextMeshProUGUI rankingText;
    [Tooltip("保存する順位の数")]
    public int maxRankingCount = 5;

    private int currentDisplayPlayerCount = 1;

    [Serializable]
    private class RankingEntry
    {
        public int score;
    }

    [Serializable]
    private class RankingSaveData
    {
        public List<RankingEntry> entries = new List<RankingEntry>();
    }

    void Start()
    {
        int score = PlayerPrefs.GetInt(ScoreKey, 0);
        int playedCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);
        currentDisplayPlayerCount = playedCount;

        if (scoreText != null)
        {
            scoreText.text = $"スコア: {score} 点";
        }

        RankingSaveData data = LoadRanking(playedCount);

        // 今回のプレイ結果が未登録なら、遊んだ人数用のランキングに追加（リロードでの二重登録を防止）
        if (PlayerPrefs.GetInt(HasNewScoreKey, 0) == 1)
        {
            data.entries.Add(new RankingEntry
            {
                score = score
            });

            data.entries.Sort((a, b) => b.score.CompareTo(a.score));
            if (data.entries.Count > maxRankingCount)
            {
                data.entries.RemoveRange(maxRankingCount, data.entries.Count - maxRankingCount);
            }

            SaveRanking(playedCount, data);
            PlayerPrefs.SetInt(HasNewScoreKey, 0);
            PlayerPrefs.Save();
        }

        UpdateRankingUI(playedCount, data);
    }

    /// <summary>
    /// UIボタン等から呼ぶ用：指定したプレイ人数（1〜4）のランキングを表示する
    /// </summary>
    public void ShowRankingForPlayerCount(int playerCount)
    {
        int count = Mathf.Clamp(playerCount, 1, GameSetupData.MaxPlayers);
        currentDisplayPlayerCount = count;
        RankingSaveData data = LoadRanking(count);
        UpdateRankingUI(count, data);
    }

    private string GetRankingKey(int playerCount)
    {
        int count = Mathf.Clamp(playerCount, 1, GameSetupData.MaxPlayers);
        return $"{RankingJsonKeyPrefix}{count}P";
    }

    private RankingSaveData LoadRanking(int playerCount)
    {
        string json = PlayerPrefs.GetString(GetRankingKey(playerCount), "");
        if (string.IsNullOrEmpty(json))
        {
            return new RankingSaveData();
        }

        RankingSaveData loaded = JsonUtility.FromJson<RankingSaveData>(json);
        return loaded ?? new RankingSaveData();
    }

    private void SaveRanking(int playerCount, RankingSaveData data)
    {
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(GetRankingKey(playerCount), json);
        PlayerPrefs.Save();
    }

    private void UpdateRankingUI(int playerCount, RankingSaveData data)
    {
        if (rankingText == null) return;

        if (data.entries == null || data.entries.Count == 0)
        {
            rankingText.text = $"{playerCount}人プレイ ランキング\nまだ記録がありません";
            return;
        }

        List<string> lines = new List<string> { $"{playerCount}人プレイ ランキング TOP{maxRankingCount}" };
        for (int i = 0; i < data.entries.Count; i++)
        {
            RankingEntry e = data.entries[i];
            lines.Add($"{i + 1}位: {e.score} 点");
        }

        rankingText.text = string.Join("\n", lines);
    }

    // 現在表示中の人数分のランキングを消去
    public void ClearRanking()
    {
        PlayerPrefs.DeleteKey(GetRankingKey(currentDisplayPlayerCount));
        PlayerPrefs.Save();
        UpdateRankingUI(currentDisplayPlayerCount, new RankingSaveData());
    }

    // 1人〜4人すべてのランキングをまとめて消去
    public void ClearAllRankings()
    {
        for (int i = 1; i <= GameSetupData.MaxPlayers; i++)
        {
            PlayerPrefs.DeleteKey(GetRankingKey(i));
        }
        PlayerPrefs.Save();
        UpdateRankingUI(currentDisplayPlayerCount, new RankingSaveData());
    }
}