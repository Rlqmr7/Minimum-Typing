using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CharacterSelectManager : MonoBehaviour
{
    [Header("シーン遷移設定")]
    [Tooltip("ボタンを押したときに移動するシーン名（例: PlayScene）")]
    public string gameSceneName = "PlayScene";

    [Header("各プレイヤー（1P〜4P / 要素数4）のUI表示")]
    [Tooltip("各プレイヤー枠の親オブジェクト（要素数4：0=1P, 1=2P, 2=3P, 3=4P。任意）")]
    public GameObject[] playerSlotRoots = new GameObject[GameSetupData.MaxPlayers];

    [Tooltip("各プレイヤーの選択中モード表示テキスト（要素数4）")]
    public TextMeshProUGUI[] roleTexts = new TextMeshProUGUI[GameSetupData.MaxPlayers];

    [Tooltip("各プレイヤーの説明文テキスト（要素数4）")]
    public TextMeshProUGUI[] descriptionTexts = new TextMeshProUGUI[GameSetupData.MaxPlayers];

    [Header("進むボタンと10秒ロック")]
    public Button proceedButton;
    [Tooltip("画面遷移してからボタンを有効化するまでの秒数")]
    public float proceedButtonLockDuration = 10f;
    [Tooltip("残り秒数を表示するテキスト（任意）")]
    public TextMeshProUGUI lockCountdownText;

    [Header("コントローラー操作設定")]
    [Tooltip("スティックを倒したときの連打防止クールタイム（秒）")]
    public float stickRepeatCooldown = 0.22f;
    [Tooltip("スティック左右の判定しきい値")]
    [Range(0.2f, 0.9f)]
    public float stickThreshold = 0.55f;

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
            remainingLockTimer -= Time.deltaTime;
            if (remainingLockTimer <= 0f)
            {
                remainingLockTimer = 0f;
            }
            UpdateProceedLockState();
        }

        int activeCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        for (int i = 0; i < GameSetupData.MaxPlayers; i++)
        {
            if (stickCooldownTimers[i] > 0f)
            {
                stickCooldownTimers[i] -= Time.deltaTime;
            }
        }

        var gamepads = Gamepad.all;

        // 接続されているコントローラーを各プレイヤー枠へ割り当て
        for (int i = 0; i < activeCount; i++)
        {
            if (i < gamepads.Count)
            {
                HandlePlayerPadInput(gamepads[i], i, ref stickCooldownTimers[i]);

                if (canProceed && (gamepads[i].startButton.wasPressedThisFrame || gamepads[i].buttonSouth.wasPressedThisFrame))
                {
                    LoadNextScene();
                    return;
                }
            }
        }

        // キーボードテスト用（A/D または ←/→ で1P切り替え、Enterで次へ）
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
            {
                SetPlayerBeginner(0, false);
            }
            else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
            {
                SetPlayerBeginner(0, true);
            }

            if (canProceed && Keyboard.current.enterKey.wasPressedThisFrame)
            {
                LoadNextScene();
            }
        }
    }

    private void UpdateProceedLockState()
    {
        canProceed = remainingLockTimer <= 0f;

        if (proceedButton != null)
        {
            proceedButton.interactable = canProceed;
        }

        if (lockCountdownText != null)
        {
            if (!canProceed)
            {
                int sec = Mathf.CeilToInt(remainingLockTimer);
                lockCountdownText.text = $"あと {sec} 秒でプレイシーンへ進めます";
            }
            else
            {
                lockCountdownText.text = "";
            }
        }
    }

    private void HandlePlayerPadInput(Gamepad pad, int playerIndex, ref float cooldownTimer)
    {
        if (pad == null) return;

        if (pad.dpad.left.wasPressedThisFrame)
        {
            SetPlayerBeginner(playerIndex, false);
            cooldownTimer = stickRepeatCooldown;
            return;
        }
        if (pad.dpad.right.wasPressedThisFrame)
        {
            SetPlayerBeginner(playerIndex, true);
            cooldownTimer = stickRepeatCooldown;
            return;
        }

        if (cooldownTimer <= 0f)
        {
            float x = pad.leftStick.x.ReadValue();
            if (x <= -stickThreshold)
            {
                SetPlayerBeginner(playerIndex, false);
                cooldownTimer = stickRepeatCooldown;
            }
            else if (x >= stickThreshold)
            {
                SetPlayerBeginner(playerIndex, true);
                cooldownTimer = stickRepeatCooldown;
            }
        }
    }

    public void SetPlayerBeginner(int playerIndex, bool isBeginner)
    {
        if (playerIndex < 0 || playerIndex >= GameSetupData.MaxPlayers) return;
        GameSetupData.SetShowGuide(playerIndex, isBeginner);
        RefreshUI();
    }

    // 既存の1P/2P呼び出し互換用
    public void SetPlayer1Beginner(bool isBeginner)
    {
        SetPlayerBeginner(0, isBeginner);
    }

    public void SetPlayer2Beginner(bool isBeginner)
    {
        SetPlayerBeginner(1, isBeginner);
    }

    private void RefreshUI()
    {
        int activeCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        for (int i = 0; i < GameSetupData.MaxPlayers; i++)
        {
            bool isActivePlayer = i < activeCount;

            if (playerSlotRoots != null && i < playerSlotRoots.Length && playerSlotRoots[i] != null)
            {
                playerSlotRoots[i].SetActive(isActivePlayer);
            }

            if (roleTexts != null && i < roleTexts.Length && roleTexts[i] != null)
            {
                roleTexts[i].gameObject.SetActive(isActivePlayer);
                if (isActivePlayer)
                {
                    bool beginner = GameSetupData.GetShowGuide(i);
                    roleTexts[i].text = beginner ? "初心者用（ガイドあり）" : "慣れてる人用（ガイドなし）";
                }
            }

            if (descriptionTexts != null && i < descriptionTexts.Length && descriptionTexts[i] != null)
            {
                descriptionTexts[i].gameObject.SetActive(isActivePlayer);
                if (isActivePlayer)
                {
                    bool beginner = GameSetupData.GetShowGuide(i);
                    descriptionTexts[i].text = beginner
                        ? "ガイドで次のキーを教えてくれる！"
                        : "ガイドなし＆少し鈍足！";
                }
            }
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