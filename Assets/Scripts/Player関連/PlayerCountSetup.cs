using UnityEngine;

public class PlayerCountSetup : MonoBehaviour
{
    [Header("プレイヤーオブジェクト（要素数4：0=1P, 1=2P, 2=3P, 3=4P）")]
    public GameObject[] playerObjects = new GameObject[GameSetupData.MaxPlayers];

    void Awake()
    {
        ApplyPlayerCount();
    }

    public void ApplyPlayerCount()
    {
        int activeCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        for (int i = 0; i < playerObjects.Length; i++)
        {
            if (playerObjects[i] == null) continue;
            playerObjects[i].SetActive(i < activeCount);
        }
    }
}