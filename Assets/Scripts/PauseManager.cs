using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    [Header("Panels")]
    public GameObject pausePanel;
    public GameObject howToPlayPanel;

    [Header("Pause Panel Buttons")]
    public Button closeButton;
    public Button howToPlayButton;
    public Button retryButton;
    public Button quitButton;

    [Header("Sub Panel Buttons")]
    public Button howToPlayCloseButton;

    [Header("Credits")]
    public GameObject creditsPanel;
    public Button creditsBackButton;

    [Header("Achievements")]
    public GameObject achievementsPanel;
    public Button achievementsBackButton;
    public TMPro.TMP_Text achievementsList;

    private bool isPaused = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);
        SetPanel(creditsPanel, false);

        if (creditsBackButton != null)
            creditsBackButton.onClick.AddListener(ReturnToMainMenu);

        SetPanel(achievementsPanel, false);
        if (achievementsBackButton != null)
            achievementsBackButton.onClick.AddListener(ReturnToMainMenu);

        if (closeButton != null)
            closeButton.onClick.AddListener(Resume);

        if (howToPlayButton != null)
            howToPlayButton.onClick.AddListener(OpenHowToPlay);

        if (retryButton != null)
            retryButton.onClick.AddListener(Retry);

        if (quitButton != null)
            quitButton.onClick.AddListener(QuitToMainMenu);

        if (howToPlayCloseButton != null)
            howToPlayCloseButton.onClick.AddListener(BackToPausePanel);

    }

    private bool openedFromMainMenu;

    private GameObject[] GameOnlyButtons => new[]
    {
        howToPlayButton != null ? howToPlayButton.gameObject : null,
        retryButton != null ? retryButton.gameObject : null,
        quitButton != null ? quitButton.gameObject : null
    };

    public void OpenFromMainMenu(GameObject panel)
    {
        if (panel == null)
            return;

        if (panel == achievementsPanel && achievementsList != null)
            achievementsList.text = Achievements.ListText();

        openedFromMainMenu = true;
        MainMenuManager.Instance?.mainMenuPanel.SetActive(false);

        foreach (GameObject button in GameOnlyButtons)
            SetPanel(button, panel != pausePanel);

        if (panel == pausePanel)
            DressPausePanel(false);
        SetPanel(panel, true);
    }

    private GameObject pauseDim;

    // In a match the panel is titled Paused and the frozen kitchen stays visible, dimmed, behind it;
    // from the title screen it's Options over the space backdrop.
    private void DressPausePanel(bool inGame)
    {
        if (pausePanel == null)
            return;

        // Only while closed: PanelFadeIn balances its backdrop count on disable using this flag.
        var fade = pausePanel.GetComponent<PanelFadeIn>();
        if (fade != null && !pausePanel.activeSelf)
            fade.useBackdrop = !inGame;

        if (pauseDim == null)
        {
            var dim = new GameObject("Pause Dim", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)dim.transform;
            r.SetParent(pausePanel.transform, false);
            r.SetAsFirstSibling();
            r.sizeDelta = new Vector2(6000f, 6000f); // well past any screen edge
            var img = dim.GetComponent<Image>();
            img.color = new Color(0.05f, 0.03f, 0.1f, 0.6f);
            img.raycastTarget = true; // clicks don't reach the HUD underneath
            pauseDim = dim;
        }
        pauseDim.SetActive(inGame);

        Transform title = pausePanel.transform.Find("Options");
        if (title != null && title.TryGetComponent(out TMPro.TMP_Text text))
            text.text = inGame ? "Paused" : "Options";
    }

    private void ReturnToMainMenu()
    {
        openedFromMainMenu = false;
        howToPlayFromSettings = false;

        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);
        SetPanel(creditsPanel, false);
        SetPanel(achievementsPanel, false);

        foreach (GameObject button in GameOnlyButtons)
            SetPanel(button, true);

        MainMenuManager.Instance?.mainMenuPanel.SetActive(true);
    }

    private void Update()
    {
        if (KeybindManager.Instance != null && KeybindManager.Instance.IsCapturingInput)
            return;

        if (openedFromMainMenu)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (howToPlayFromSettings && howToPlayPanel != null && howToPlayPanel.activeSelf)
                    BackToPausePanel();
                else
                    ReturnToMainMenu();
            }
            return;
        }

        if (OrderManager.Instance != null && OrderManager.Instance.state != OrderManager.GameState.Playing)
            return;

        if (isPaused && howToPlayPanel != null && howToPlayPanel.activeSelf
            && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)))
        {
            BackToPausePanel();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)
            || (isPaused && Input.GetKeyDown(KeyCode.JoystickButton1)))
        {
            if (isPaused)
                Resume();
            else
                Pause();
        }
    }

    public void Pause()
    {
        isPaused = true;
        Time.timeScale = 0f;

        DressPausePanel(true);
        SetPanel(pausePanel, true);
        SetPanel(howToPlayPanel, false);
    }

    public void Resume()
    {
        if (openedFromMainMenu)
        {
            ReturnToMainMenu();
            return;
        }

        isPaused = false;
        Time.timeScale = 1f;

        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);
    }

    public void ForceResume()
    {
        isPaused = false;
        Time.timeScale = 1f;

        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);
    }

    // How To Play doubles as the key binding screen; opened from Options it returns to Options.
    private bool howToPlayFromSettings;
    private string returnFocusRow;

    public void OpenHowToPlay()
    {
        howToPlayFromSettings = true;
        returnFocusRow = null;
        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, true);
    }

    public void OpenKeyBindings()
    {
        OpenHowToPlay();
        returnFocusRow = "Key Bindings";
    }

    public void BackToPausePanel()
    {
        if (openedFromMainMenu && !howToPlayFromSettings)
        {
            ReturnToMainMenu();
            return;
        }

        howToPlayFromSettings = false;
        SettingsMenu settings = pausePanel != null ? pausePanel.GetComponent<SettingsMenu>() : null;
        DressPausePanel(!openedFromMainMenu);
        SetPanel(pausePanel, true);
        SetPanel(howToPlayPanel, false);

        // Rows are rebuilt on open, so look the row up after the panel is back.
        if (settings != null && returnFocusRow != null)
        {
            var focus = pausePanel.GetComponent<SelectFirstOnEnable>();
            Selectable row = settings.RowFor(returnFocusRow);
            if (focus != null && row != null)
                focus.FocusNextOpen(row);
        }
    }

    public void Retry()
    {
        Time.timeScale = 1f;

        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);

        isPaused = false;

        GameModeSelector.retryMode = OrderManager.Instance?.GetCurrentMode();
        MainMenuManager.skipMainMenuOnLoad = true;

        PaperWipe.ReloadScene();
    }

    public void QuitToMainMenu()
    {
        Time.timeScale = 1f;

        SetPanel(pausePanel, false);
        SetPanel(howToPlayPanel, false);
        isPaused = false;
        StoryMode.CurrentIndex = -1;

        PaperWipe.ReloadScene();
    }

    private void SetPanel(GameObject panel, bool active)
    {
        if (panel != null)
            panel.SetActive(active);
    }
}
