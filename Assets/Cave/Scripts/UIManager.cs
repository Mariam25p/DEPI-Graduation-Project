using UnityEngine;
using UnityEngine.UI;
using TMPro; // لو بتستخدم TextMeshPro



public class UIManager : MonoBehaviour
{
    [Header("المراجع")]
    [SerializeField] private MemoryGameManager gameManager;

    [Header("نصوص الواجهة")]
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private TextMeshProUGUI movesText;

    [Header("شاشة النهاية")]
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private TextMeshProUGUI endGameTitle;
    [SerializeField] private Button retryButton; // <--- جديد

    private void Awake()
    {
        gameManager.OnTimeChanged += UpdateTime;
        gameManager.OnStatsChanged += UpdateStats;
        gameManager.OnGameWin += ShowWin;
        gameManager.OnGameLose += ShowLose;

        if (retryButton != null)
            retryButton.onClick.AddListener(RetryGame); // <--- جديد
    }

    private void UpdateTime(float time)
    {
        if (timeText != null)
            timeText.text = "Time: " + Mathf.CeilToInt(time).ToString();
    }

    private void UpdateStats(int moves, int matches)
    {
        if (movesText != null)
            movesText.text = "Moves: " + moves;
    }

    private void ShowWin()
    {
        if (endGamePanel != null) endGamePanel.SetActive(true);
        if (endGameTitle != null) endGameTitle.text = "🎉 You Win!";
    }

    private void ShowLose()
    {
        if (endGamePanel != null) endGamePanel.SetActive(true);
        if (endGameTitle != null) endGameTitle.text = "Game Over!\nTime's up.";
    }

    // <--- جديد
    private void RetryGame()
    {
        // 1. نخفي شاشة النهاية
        if (endGamePanel != null) endGamePanel.SetActive(false);

        // 2. نبدأ اللعبة من جديد
        gameManager.StartGame();
    }
}