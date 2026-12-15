using UnityEngine;

public enum PlayerCharacterType
{
    BeginnerAlien = 0, // 初心者用宇宙人（ガイド柱あり・スコア低め）
    FastAlien = 1, // 足速い宇宙人（足速い・スコア低め）
    NormalAlien = 2, // ノーマル宇宙人（標準）
    SlowAlien = 3  // 足遅い宇宙人（足遅い・スコア一番高い）
}

public static class GameSetupData
{
    public const int MaxPlayers = 4;

    // 遊ぶ人数（1〜4人）
    public static int playerCount = 2;

    // 各プレイヤー（0=1P, 1=2P, 2=3P, 3=4P）の選択キャラ
    public static PlayerCharacterType[] selectedCharacters = new PlayerCharacterType[MaxPlayers]
    {
        PlayerCharacterType.NormalAlien,
        PlayerCharacterType.BeginnerAlien,
        PlayerCharacterType.NormalAlien,
        PlayerCharacterType.NormalAlien
    };

    // 既存互換用（初心者用宇宙人かどうか）
    public static bool[] playerShowGuide = new bool[MaxPlayers]
    {
        false,
        true,
        false,
        true
    };

    public static bool player1ShowGuide
    {
        get => GetShowGuide(0);
        set => SetShowGuide(0, value);
    }

    public static bool player2ShowGuide
    {
        get => GetShowGuide(1);
        set => SetShowGuide(1, value);
    }

    public static PlayerCharacterType GetCharacter(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return PlayerCharacterType.NormalAlien;
        return selectedCharacters[playerIndex];
    }

    public static void SetCharacter(int playerIndex, PlayerCharacterType character)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return;
        selectedCharacters[playerIndex] = character;
        playerShowGuide[playerIndex] = (character == PlayerCharacterType.BeginnerAlien);
    }

    public static bool GetShowGuide(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return false;
        return selectedCharacters[playerIndex] == PlayerCharacterType.BeginnerAlien;
    }

    public static void SetShowGuide(int playerIndex, bool showGuide)
    {
        if (playerIndex < 0 || playerIndex >= MaxPlayers) return;
        playerShowGuide[playerIndex] = showGuide;
        selectedCharacters[playerIndex] = showGuide
            ? PlayerCharacterType.BeginnerAlien
            : PlayerCharacterType.NormalAlien;
    }

    // キャラごとの補正値ヘルパー（移動速度倍率・スコア倍率）
    public static float GetMoveSpeedMultiplier(int playerIndex)
    {
        switch (GetCharacter(playerIndex))
        {
            case PlayerCharacterType.FastAlien: return 1.35f;
            case PlayerCharacterType.SlowAlien: return 0.75f;
            case PlayerCharacterType.BeginnerAlien: return 1.0f;
            default: return 1.0f;
        }
    }

    public static float GetScoreMultiplier(int playerIndex)
    {
        switch (GetCharacter(playerIndex))
        {
            case PlayerCharacterType.BeginnerAlien: return 0.7f;
            case PlayerCharacterType.FastAlien: return 0.8f;
            case PlayerCharacterType.NormalAlien: return 1.0f;
            case PlayerCharacterType.SlowAlien: return 1.5f;
            default: return 1.0f;
        }
    }
}