using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CharacterSelectManager : MonoBehaviour
{
    [Header("シーン遷移設定")]
    public string gameSceneName = "PlayScene";

    [Header("各プレイヤー（1P〜4P / 要素数4）のUI")]
    public GameObject[] playerSlotRoots = new GameObject[GameSetupData.MaxPlayers];
    public TextMeshProUGUI[] roleTexts = new TextMeshProUGUI[GameSetupData.MaxPlayers];
    public TextMeshProUGUI[] descriptionTexts = new TextMeshProUGUI[GameSetupData.MaxPlayers];

    [Header("進むボタンと10秒ロック")]
    public Button proceedButton;
    public float proceedButtonLockDuration = 10f;
    public TextMeshProUGUI lockCountdownText;

    [Header("コントローラー操作設定")]
    public float stickRepeatCooldown = 0.22f;
    [Range(0.2f, 0.9f)] public float stickThreshold = 0.55f;

    private readonly float[] stickCooldownTimers = new float[GameSetupData.MaxPlayers];
    private float remainingLockTimer = 0f;
    private bool canProceed = false;

    void Start()
    {
        if (proceedButton != null)
        {
            proceedButton.onClick.AddListener(OnProceedButtonClicked);
        }

        remainingLockTimer = Mathf.Max(0f, proceedButtonLockDuration);
        UpdateProceedLockState();
        RefreshUI();
    }

    void Update()
    {
        if (!canProceed)
        {
            remainingLockTimer = Mathf.Max(0f, remainingLockTimer - Time.deltaTime);
            UpdateProceedLockState();
        }

        int activeCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        for (int i = 0; i < GameSetupData.MaxPlayers; i++)
        {
            if (stickCooldownTimers[i] > 0f) stickCooldownTimers[i] -= Time.deltaTime;
        }

        var gamepads = Gamepad.all;
        for (int i = 0; i < activeCount; i++)
        {
            if (i < gamepads.Count)
            {
                HandlePadInput(gamepads[i], i, ref stickCooldownTimers[i]);

                if (canProceed && (gamepads[i].startButton.wasPressedThisFrame || gamepads[i].buttonSouth.wasPressedThisFrame))
                {
                    LoadNextScene();
                    return;
                }
            }
        }

        // キーボードテスト用（1Pキャラを切り替え）
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
            {
                CycleCharacter(0, -1);
            }
            else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
            {
                CycleCharacter(0, 1);
            }

            if (canProceed && Keyboard.current.enterKey.wasPressedThisFrame)
            {
                LoadNextScene();
            }
        }
    }

    private void HandlePadInput(Gamepad pad, int playerIndex, ref float cooldown)
    {
        if (pad == null) return;

        if (pad.dpad.left.wasPressedThisFrame)
        {
            CycleCharacter(playerIndex, -1);
            cooldown = stickRepeatCooldown;
            return;
        }
        if (pad.dpad.right.wasPressedThisFrame)
        {
            CycleCharacter(playerIndex, 1);
            cooldown = stickRepeatCooldown;
            return;
        }

        if (cooldown <= 0f)
        {
            float x = pad.leftStick.x.ReadValue();
            if (x <= -stickThreshold)
            {
                CycleCharacter(playerIndex, -1);
                cooldown = stickRepeatCooldown;
            }
            else if (x >= stickThreshold)
            {
                CycleCharacter(playerIndex, 1);
                cooldown = stickRepeatCooldown;
            }
        }
    }

    public void CycleCharacter(int playerIndex, int delta)
    {
        int count = System.Enum.GetValues(typeof(PlayerCharacterType)).Length;
        int current = (int)GameSetupData.GetCharacter(playerIndex);
        int next = (current + delta + count) % count;
        GameSetupData.SetCharacter(playerIndex, (PlayerCharacterType)next);
        RefreshUI();
    }

    // UIボタンから直接指定したい場合用（例: 0, 1）
    public void SelectCharacter(int playerIndex, int characterIndex)
    {
        if (!System.Enum.IsDefined(typeof(PlayerCharacterType), characterIndex)) return;
        GameSetupData.SetCharacter(playerIndex, (PlayerCharacterType)characterIndex);
        RefreshUI();
    }

    private void RefreshUI()
    {
        int activeCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        for (int i = 0; i < GameSetupData.MaxPlayers; i++)
        {
            bool active = i < activeCount;

            if (playerSlotRoots != null && i < playerSlotRoots.Length && playerSlotRoots[i] != null)
            {
                playerSlotRoots[i].SetActive(active);
            }

            PlayerCharacterType type = GameSetupData.GetCharacter(i);
            GetCharacterTexts(type, out string title, out string desc);

            if (roleTexts != null && i < roleTexts.Length && roleTexts[i] != null)
            {
                roleTexts[i].gameObject.SetActive(active);
                if (active) roleTexts[i].text = title;
            }

            if (descriptionTexts != null && i < descriptionTexts.Length && descriptionTexts[i] != null)
            {
                descriptionTexts[i].gameObject.SetActive(active);
                if (active) descriptionTexts[i].text = desc;
            }
        }
    }

    private void GetCharacterTexts(PlayerCharacterType type, out string title, out string desc)
    {
        switch (type)
        {
            case PlayerCharacterType.BeginnerAlien:
                title = "初心者用宇宙人";
                desc = "キー上に自分の色の柱ガイドあり／スコアは低め";
                break;
            case PlayerCharacterType.FastAlien:
                title = "足速い宇宙人";
                desc = "移動速度が速い／スコアは低め";
                break;
            case PlayerCharacterType.SlowAlien:
                title = "足遅い宇宙人";
                desc = "移動速度が遅い／スコアは一番高い";
                break;
            default:
                title = "ノーマル宇宙人";
                desc = "特殊効果なし／スコアは普通";
                break;
        }
    }

    private void UpdateProceedLockState()
    {
        canProceed = remainingLockTimer <= 0f;
        if (proceedButton != null) proceedButton.interactable = canProceed;

        if (lockCountdownText != null)
        {
            lockCountdownText.text = !canProceed
                ? $"あと {Mathf.CeilToInt(remainingLockTimer)} 秒でプレイシーンへ進めます"
                : "";
        }
    }

    public void OnProceedButtonClicked()
    {
        if (!canProceed) return;
        LoadNextScene();
    }

    private void LoadNextScene()
    {
        if (string.IsNullOrEmpty(gameSceneName)) return;
        SceneManager.LoadScene(gameSceneName);
    }
}