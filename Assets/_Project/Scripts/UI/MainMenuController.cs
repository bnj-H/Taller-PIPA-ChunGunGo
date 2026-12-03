using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Main";
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private TMP_Text masterValueText;
    [SerializeField] private TMP_Text musicValueText;
    [SerializeField] private TMP_Text sfxValueText;

    private void Awake()
    {
        Time.timeScale = 1f;
        if (mainPanel != null) mainPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        InitializeSlider(masterVolumeSlider, masterValueText, AudioManager.MasterVolume, AudioManager.SetMasterVolume);
        InitializeSlider(musicVolumeSlider, musicValueText, AudioManager.MusicVolume, AudioManager.SetMusicVolume);
        InitializeSlider(sfxVolumeSlider, sfxValueText, AudioManager.SfxVolume, AudioManager.SetSfxVolume);
        if (highScoreText != null)
        {
            int best = GameManager.GetHighScore();
            highScoreText.text = $"RÉCORD ACTUAL: {best} PTS";
        }
    }

    public void StartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
    }

    public void OpenSettings()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void BackToMenu()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        Debug.Log("ChunGunGo: Quit pressed in the Editor; Application.Quit is ignored there.");
#endif
    }

    private static void InitializeSlider(Slider slider, TMP_Text label, float value, UnityEngine.Events.UnityAction<float> changed)
    {
        if (slider == null) return;
        float clamped = Mathf.Clamp01(value);
        slider.SetValueWithoutNotify(clamped);
        UpdatePercentLabel(label, clamped);
        slider.onValueChanged.AddListener(v =>
        {
            changed(v);
            UpdatePercentLabel(label, v);
        });
    }

    private static void UpdatePercentLabel(TMP_Text label, float value)
    {
        if (label != null) label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
    }
}
