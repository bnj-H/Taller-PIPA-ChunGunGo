using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Displays the victory celebration screen when Level 1 is cleared,
/// showing stats and a restart button to generate a new layout.
/// </summary>
public class VictoryPanelUI : MonoBehaviour
{
    [Header("UI Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text statsSummaryText;
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private Button playAgainButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private void Awake()
    {
        if (playAgainButton != null)
        {
            playAgainButton.onClick.AddListener(RestartGame);
        }
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(GoToMainMenu);
        }
    }

    private void OnEnable()
    {
        UpdateStats();
    }

    public void UpdateStats()
    {
        if (DungeonManager.Instance == null) return;

        float elapsed = DungeonManager.Instance.ElapsedTime;
        int minutes = Mathf.FloorToInt(elapsed / 60f);
        int seconds = Mathf.FloorToInt(elapsed % 60f);

        int totalRooms = DungeonManager.Instance.TotalRooms;
        int rooms = DungeonManager.Instance.IsLevelCompleted ? totalRooms : DungeonManager.Instance.ClearedRooms;
        int score = GameManager.Instance != null ? GameManager.Instance.Score : 0;
        bool isNewRecord = GameManager.TrySaveHighScore(score);
        int best = GameManager.GetHighScore();

        if (titleText != null)
        {
            titleText.text = "¡NIVEL 1 COMPLETADO!";
        }

        if (statsSummaryText != null)
        {
            statsSummaryText.text = $"Tiempo: {minutes:00}:{seconds:00}\nSalas despejadas: {rooms}/{totalRooms}\nEnemigos eliminados: {DungeonManager.Instance.TotalKills}";
        }

        if (finalScoreText != null)
        {
            finalScoreText.text = highScoreText != null
                ? $"Puntaje final: {score}"
                : $"Puntaje final: {score}\n<size=72%><color=#FFE27A>Mejor puntaje: {best}{(isNewRecord && score > 0 ? "  ¡NUEVO RÉCORD!" : "")}</color></size>";
        }

        if (highScoreText != null)
        {
            highScoreText.text = isNewRecord && score > 0
                ? $"¡NUEVO RÉCORD! Mejor puntaje: {best}"
                : $"Mejor puntaje: {best}";
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(string.IsNullOrWhiteSpace(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName, LoadSceneMode.Single);
    }

}
