using UnityEngine;

public static class GameSetupData
{
    public const int MaxPlayers = 4;

    // 遊ぶ人数（1〜4人）。ひとまず2人からスタート
    public static int playerCount = 2;

    // 各プレイヤー（0=1P, 1=2P, 2=3P, 3=4P）のガイド表示設定
    public static bool[] playerShowGuide = new bool[MaxPlayers]
    {
        false, // 1P（初期：慣れてる人用／ガイドなし）
        true,  // 2P（初期：初心者用／ガイドあり）
        false, // 3P
        true   // 4P
    };

    // 既存の1P・2P用プロパティ（そのまま使えるように維持）
    public static bool player1ShowGuide
    {
        get => playerShowGuide[0];
        set => playerShowGuide[0] = value;
    }

    public static bool player2ShowGuide
    {
        get => playerShowGuide[1];
        set => playerShowGuide[1] = value;
    }

    public static bool GetShowGuide(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return false;
        return playerShowGuide[playerIndex];
    }

    public static void SetShowGuide(int playerIndex, bool showGuide)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return;
        playerShowGuide[playerIndex] = showGuide;
    }
}