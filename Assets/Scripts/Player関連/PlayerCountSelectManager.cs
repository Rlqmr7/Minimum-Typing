using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerCountSelectManager : MonoBehaviour
{
    [Header("遷移先シーン名")]
    public string characterSelectSceneName = "CharacterSelectScene";

    [Header("人数ボタン（1〜4人）")]
    public Button button1P;
    public Button button2P;
    public Button button3P;
    public Button button4P;

    [Header("現在の人数表示（任意）")]
    public TextMeshProUGUI selectedCountText;

    [Header("コントローラー操作設定")]
    public float stickRepeatCooldown = 0.22f;
    [Range(0.2f, 0.9f)]
    public float stickThreshold = 0.55f;

    private int currentCount = 2;
    private float stickCooldownTimer = 0f;

    void Start()
    {
        currentCount = Mathf.Clamp(GameSetupData.playerCount, 1, GameSetupData.MaxPlayers);

        if (button1P != null) button1P.onClick.AddListener(() => SelectAndProceed(1));
        if (button2P != null) button2P.onClick.AddListener(() => SelectAndProceed(2));
        if (button3P != null) button3P.onClick.AddListener(() => SelectAndProceed(3));
        if (button4P != null) button4P.onClick.AddListener(() => SelectAndProceed(4));

        UpdateUI();
    }

    void Update()
    {
        if (stickCooldownTimer > 0f)
        {
            stickCooldownTimer -= Time.deltaTime;
        }

        var gamepads = Gamepad.all;
        if (gamepads.Count >= 1)
        {
            Gamepad pad = gamepads[0];

            if (pad.dpad.left.wasPressedThisFrame)
            {
                ChangeCount(-1);
                stickCooldownTimer = stickRepeatCooldown;
            }
            else if (pad.dpad.right.wasPressedThisFrame)
            {
                ChangeCount(1);
                stickCooldownTimer = stickRepeatCooldown;
            }
            else if (stickCooldownTimer <= 0f)
            {
                float x = pad.leftStick.x.ReadValue();
                if (x <= -stickThreshold)
                {
                    ChangeCount(-1);
                    stickCooldownTimer = stickRepeatCooldown;
                }
                else if (x >= stickThreshold)
                {
                    ChangeCount(1);
                    stickCooldownTimer = stickRepeatCooldown;
                }
            }

            if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
            {
                SelectAndProceed(currentCount);
            }
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
            {
                ChangeCount(-1);
            }
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
            {
                ChangeCount(1);
            }
            else if (Keyboard.current.enterKey.wasPressedThisFrame)
            {
                SelectAndProceed(currentCount);
            }
        }
    }

    private void ChangeCount(int delta)
    {
        currentCount = Mathf.Clamp(currentCount + delta, 1, GameSetupData.MaxPlayers);
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (selectedCountText != null)
        {
            selectedCountText.text = $"{currentCount}人で遊ぶ";
        }
    }

    public void SelectAndProceed(int count)
    {
        currentCount = Mathf.Clamp(count, 1, GameSetupData.MaxPlayers);
        GameSetupData.playerCount = currentCount;

        if (!string.IsNullOrEmpty(characterSelectSceneName))
        {
            SceneManager.LoadScene(characterSelectSceneName);
        }
    }
}