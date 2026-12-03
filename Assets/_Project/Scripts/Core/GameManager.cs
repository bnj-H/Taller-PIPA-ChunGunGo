using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Referencias")]
    [SerializeField] private EnemySpawner spawner;
    [SerializeField] private Health playerHealth;

    [Header("Puntaje")]
    [SerializeField] private int pointsPerKill = 10;
    [SerializeField] private int pointsPerFall = 15;
    [SerializeField] private int score;

    [Header("Game Over")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private Button restartButton;    [SerializeField] private Button mainMenuButton;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private const string HighScoreKey = "ChunGunGo.HighScore";


    public int Score => score;
    public bool IsPlaying { get; private set; }
    public EnemySpawner Spawner => spawner;
    public Health PlayerHealth => playerHealth;

    private void Awake()
    {
        Instance = this;
        IsPlaying = true;
        Time.timeScale = 1f;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
    }

    private void OnEnable()
    {
        if (spawner != null) spawner.EnemyDied += OnEnemyDied;
        if (playerHealth != null) playerHealth.Died += OnPlayerDied;
    }

    private void OnDisable()
    {
        if (spawner != null) spawner.EnemyDied -= OnEnemyDied;
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
    }

    public void AddScore(int amount)
    {
        if (!IsPlaying) return;
        score += amount;
    }

    private void OnEnemyDied(Health enemy)
    {
        if (!IsPlaying) return;
        score += enemy.FellOff ? pointsPerFall : pointsPerKill;
    }

    private void OnPlayerDied(Health player)
    {
        if (!IsPlaying) return;
        IsPlaying = false;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopMusic();
            AudioManager.Instance.PlayGameOver();
        }

        bool isNewRecord = TrySaveHighScore(score);
        int best = GetHighScore();
        if (finalScoreText != null)
        {
            finalScoreText.text = highScoreText != null
                ? $"Puntaje final: {score}"
                : $"Puntaje final: {score}\n<size=72%><color=#9BD3E6>Mejor puntaje: {best}{(isNewRecord && score > 0 ? "  ¡NUEVO RÉCORD!" : "")}</color></size>";
        }
        if (highScoreText != null)
        {
            highScoreText.text = isNewRecord && score > 0
                ? $"¡NUEVO RÉCORD! Mejor puntaje: {best}"
                : $"Mejor puntaje: {best}";
        }
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(string.IsNullOrWhiteSpace(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName, LoadSceneMode.Single);
    }

    public static int GetHighScore()
    {
        try { return Mathf.Max(0, PlayerPrefs.GetInt(HighScoreKey, 0)); }
        catch (System.Exception) { return 0; }
    }

    public static bool TrySaveHighScore(int newScore)
    {
        int clamped = Mathf.Max(0, newScore);
        int currentBest = GetHighScore();
        if (clamped <= currentBest) return false;
        try
        {
            PlayerPrefs.SetInt(HighScoreKey, clamped);
            PlayerPrefs.Save();
        }
        catch (System.Exception) { }
        return true;
    }

}
