using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    public static MainMenuManager Instance;

    public static bool skipMainMenuOnLoad = false;
    [Tooltip("Set by the story finale: the credits roll as soon as the title screen loads")]
    public static bool showCreditsOnLoad = false;

    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject startPanel;
    public GameObject pausePanel;

    [Header("Buttons")]
    public Button playButton;
    public Button quitButton;
    public Button backButton;
    public Button howToPlayButton;
    public Button settingsButton;
    public Button creditsButton;
    public Button achievementsButton;

    [Header("Fade")]
    public Image blackFadeImage;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (!skipMainMenuOnLoad)
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (startPanel != null) startPanel.SetActive(false);
        }
        else
        {
            skipMainMenuOnLoad = false;

            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (startPanel != null) startPanel.SetActive(false);

            StartCoroutine(ShowModeSelectorNextFrame());
        }

        if (pausePanel != null)
            pausePanel.SetActive(false);

        AudioManager.Instance?.PlayMenuBGM();

        SetFade(0f);

        if (playButton != null)
            playButton.onClick.AddListener(OnPlay);

        if (quitButton != null)
            quitButton.onClick.AddListener(Quit);

        if (backButton != null)
            backButton.onClick.AddListener(OnBack);

        if (howToPlayButton != null)
            howToPlayButton.onClick.AddListener(() => PauseManager.Instance?.OpenFromMainMenu(PauseManager.Instance.howToPlayPanel));

        if (settingsButton != null)
            settingsButton.onClick.AddListener(() => PauseManager.Instance?.OpenFromMainMenu(PauseManager.Instance.pausePanel));

        if (creditsButton != null)
            creditsButton.onClick.AddListener(() => PauseManager.Instance?.OpenFromMainMenu(PauseManager.Instance.creditsPanel));

        if (achievementsButton != null)
            achievementsButton.onClick.AddListener(() => PauseManager.Instance?.OpenFromMainMenu(PauseManager.Instance.achievementsPanel));

        if (showCreditsOnLoad)
        {
            showCreditsOnLoad = false;
            StartCoroutine(ShowCreditsNextFrame());
        }
    }

    private IEnumerator ShowCreditsNextFrame()
    {
        yield return null; // after PauseManager.Start has hidden its panels
        PauseManager.Instance?.OpenFromMainMenu(PauseManager.Instance.creditsPanel);
    }

    private IEnumerator ShowModeSelectorNextFrame()
    {
        yield return null;

        if (GameModeSelector.Instance != null)
        {
            GameModeSelector.Instance.ShowModeSelector();
        }
    }

    public void OnPlay() => PaperWipe.Play(() =>
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (startPanel != null) startPanel.SetActive(true);
    });

    public void OnBack() => PaperWipe.Play(() =>
    {
        if (startPanel != null) startPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    });

    private void SetFade(float alpha)
    {
        if (blackFadeImage == null) return;

        Color c = blackFadeImage.color;
        c.a = alpha;
        blackFadeImage.color = c;
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}