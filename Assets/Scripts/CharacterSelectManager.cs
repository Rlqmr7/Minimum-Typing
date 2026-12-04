using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NewMonoBehaviourScript;

public class CharacterSelectManager : MonoBehaviour
{
    [Header("シーン遷移設定")]
    [Tooltip("スタートボタンを押したときに移動するゲーム本編のシーン名")]
    public string gameSceneName = "GameScene";

    [Header("1P（赤）のUI表示")]
    public TextMeshProUGUI p1RoleText;
    public TextMeshProUGUI p1DescriptionText;
    public Button p1ExpertButton;   // 「慣れてる人用」ボタン
    public Button p1BeginnerButton; // 「初心者用」ボタン

    [Header("2P（青）のUI表示")]
    public TextMeshProUGUI p2RoleText;
    public TextMeshProUGUI p2DescriptionText;
    public Button p2ExpertButton;   // 「慣れてる人用」ボタン
    public Button p2BeginnerButton; // 「初心者用」ボタン

    [Header("スタートボタン")]
    public Button startGameButton;

    [Header("選択中ボタンの色強調")]
    public Color selectedButtonColor = new Color(1f, 0.85f, 0.25f);
    public Color normalButtonColor = Color.white;

    void Start()
    {
        // ボタンクリック時の処理を登録
        if (p1ExpertButton != null) p1ExpertButton.onClick.AddListener(() => SetPlayer1Beginner(false));
        if (p1BeginnerButton != null) p1BeginnerButton.onClick.AddListener(() => SetPlayer1Beginner(true));

        if (p2ExpertButton != null) p2ExpertButton.onClick.AddListener(() => SetPlayer2Beginner(false));
        if (p2BeginnerButton != null) p2BeginnerButton.onClick.AddListener(() => SetPlayer2Beginner(true));

        if (startGameButton != null) startGameButton.onClick.AddListener(OnStartGame);

        RefreshUI();
    }

    // 1Pの切り替え（true: 初心者用 / false: 慣れてる人用）
    public void SetPlayer1Beginner(bool isBeginner)
    {
        GameSetupData.player1ShowGuide = isBeginner;
        RefreshUI();
    }

    // 2Pの切り替え（true: 初心者用 / false: 慣れてる人用）
    public void SetPlayer2Beginner(bool isBeginner)
    {
        GameSetupData.player2ShowGuide = isBeginner;
        RefreshUI();
    }

    private void RefreshUI()
    {
        // 1P表示更新
        bool p1Beginner = GameSetupData.player1ShowGuide;
        if (p1RoleText != null)
        {
            p1RoleText.text = p1Beginner ? "初心者用（ガイドあり）" : "慣れてる人用（ガイドなし）";
        }
        if (p1DescriptionText != null)
        {
            p1DescriptionText.text = p1Beginner
                ? "母船レーザーが次のキーを教えてくれる！"
                : "レーザーなし！自力でキーを探して打ち込め！";
        }
        SetButtonHighlight(p1ExpertButton, !p1Beginner);
        SetButtonHighlight(p1BeginnerButton, p1Beginner);

        // 2P表示更新
        bool p2Beginner = GameSetupData.player2ShowGuide;
        if (p2RoleText != null)
        {
            p2RoleText.text = p2Beginner ? "初心者用（ガイドあり）" : "慣れてる人用（ガイドなし）";
        }
        if (p2DescriptionText != null)
        {
            p2DescriptionText.text = p2Beginner
                ? "母船レーザーが次のキーを教えてくれる！"
                : "レーザーなし！自力でキーを探して打ち込め！";
        }
        SetButtonHighlight(p2ExpertButton, !p2Beginner);
        SetButtonHighlight(p2BeginnerButton, p2Beginner);
    }

    private void SetButtonHighlight(Button btn, bool isSelected)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        if (img != null)
        {
            img.color = isSelected ? selectedButtonColor : normalButtonColor;
        }
    }

    public void OnStartGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }
}