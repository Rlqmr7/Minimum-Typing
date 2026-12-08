using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CharacterSelectManager : MonoBehaviour
{
    [Header("シーン遷移設定")]
    [Tooltip("ボタンを押したときに移動するシーン名（例: DifficultyScene）")]
    public string gameSceneName = "DifficultyScene";

    [Header("1P（赤）のUI表示")]
    public TextMeshProUGUI p1RoleText;
    public TextMeshProUGUI p1DescriptionText;

    [Header("2P（青）のUI表示")]
    public TextMeshProUGUI p2RoleText;
    public TextMeshProUGUI p2DescriptionText;

    [Header("進むボタン（「モード選択画面へ」）と10秒ロック")]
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

    private float p1StickCooldownTimer = 0f;
    private float p2StickCooldownTimer = 0f;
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

        if (p1StickCooldownTimer > 0f) p1StickCooldownTimer -= Time.deltaTime;
        if (p2StickCooldownTimer > 0f) p2StickCooldownTimer -= Time.deltaTime;

        var gamepads = Gamepad.all;

        // 1Pコントローラー（インデックス0）：1P側のみ切り替え
        if (gamepads.Count >= 1)
        {
            HandlePlayerPadInput(gamepads[0], isPlayer1: true, ref p1StickCooldownTimer);

            if (canProceed && (gamepads[0].startButton.wasPressedThisFrame || gamepads[0].buttonSouth.wasPressedThisFrame))
            {
                LoadNextScene();
                return;
            }
        }

        // 2Pコントローラー（インデックス1）：2P側のみ切り替え
        if (gamepads.Count >= 2)
        {
            HandlePlayerPadInput(gamepads[1], isPlayer1: false, ref p2StickCooldownTimer);

            if (canProceed && (gamepads[1].startButton.wasPressedThisFrame || gamepads[1].buttonSouth.wasPressedThisFrame))
            {
                LoadNextScene();
                return;
            }
        }

        // キーボードテスト用（A/D または ←/→ で1P切り替え、Enterで次へ）
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
            {
                SetPlayer1Beginner(false);
            }
            else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
            {
                SetPlayer1Beginner(true);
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
                lockCountdownText.text = $"あと {sec} 秒で モード選択画面へ進めます";
            }
            else
            {
                lockCountdownText.text = "";
            }
        }
    }

    private void HandlePlayerPadInput(Gamepad pad, bool isPlayer1, ref float cooldownTimer)
    {
        if (pad == null) return;

        if (pad.dpad.left.wasPressedThisFrame)
        {
            SetPlayerBeginner(isPlayer1, false);
            cooldownTimer = stickRepeatCooldown;
            return;
        }
        if (pad.dpad.right.wasPressedThisFrame)
        {
            SetPlayerBeginner(isPlayer1, true);
            cooldownTimer = stickRepeatCooldown;
            return;
        }

        if (cooldownTimer <= 0f)
        {
            float x = pad.leftStick.x.ReadValue();
            if (x <= -stickThreshold)
            {
                SetPlayerBeginner(isPlayer1, false);
                cooldownTimer = stickRepeatCooldown;
            }
            else if (x >= stickThreshold)
            {
                SetPlayerBeginner(isPlayer1, true);
                cooldownTimer = stickRepeatCooldown;
            }
        }
    }

    private void SetPlayerBeginner(bool isPlayer1, bool isBeginner)
    {
        if (isPlayer1)
        {
            SetPlayer1Beginner(isBeginner);
        }
        else
        {
            SetPlayer2Beginner(isBeginner);
        }
    }

    public void SetPlayer1Beginner(bool isBeginner)
    {
        GameSetupData.player1ShowGuide = isBeginner;
        RefreshUI();
    }

    public void SetPlayer2Beginner(bool isBeginner)
    {
        GameSetupData.player2ShowGuide = isBeginner;
        RefreshUI();
    }

    private void RefreshUI()
    {
        bool p1Beginner = GameSetupData.player1ShowGuide;
        if (p1RoleText != null)
        {
            p1RoleText.text = p1Beginner ? "初心者用（ガイドあり）" : "慣れてる人用（ガイドなし）";
        }
        if (p1DescriptionText != null)
        {
            p1DescriptionText.text = p1Beginner
                ? "ガイドで次のキーを教えてくれる！"
                : "ガイドなし＆少し鈍足！";
        }

        bool p2Beginner = GameSetupData.player2ShowGuide;
        if (p2RoleText != null)
        {
            p2RoleText.text = p2Beginner ? "初心者用（ガイドあり）" : "慣れてる人用（ガイドなし）";
        }
        if (p2DescriptionText != null)
        {
            p2DescriptionText.text = p2Beginner
                ? "ガイドで次のキーを教えてくれる！！"
                : "ガイドなし＆少し鈍足！";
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