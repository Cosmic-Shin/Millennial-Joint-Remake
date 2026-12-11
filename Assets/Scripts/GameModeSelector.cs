using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameModeSelector : MonoBehaviour
{
    public static GameModeSelector Instance { get; private set; }

    public GameObject modePanel;
    public Button timeModeBut;
    public Button speedModeBut;
    public Button versusModeBut;
    public Button storyModeBut;

    [Header("Mode Card Descriptions (filled from OrderManager's settings)")]
    public TMP_Text timeModeDesc;
    public TMP_Text speedModeDesc;
    public TMP_Text versusModeDesc;
    public TMP_Text storyModeDesc;

    [Header("Choose Control Panel")]
    public GameObject controlPanel;
    public TMP_Text p1DeviceText;
    public TMP_Text p2DeviceText;
    public TMP_Text joystickStatusText;
    public Button p1PrevBut;
    public Button p1NextBut;
    public Button p2PrevBut;
    public Button p2NextBut;
    public Button startBut;
    public Button controlBackBut;
    public Image p1DeviceIcon;
    public Image p2DeviceIcon;
    public Sprite keyboardIcon;
    public Sprite joystickIcon;

    private static readonly string[] DeviceNames = { "Keyboard (WASD)", "Keyboard (Arrows)", "Joystick 1", "Joystick 2" };
    private static int[] chosenDevices;

    public static OrderManager.GameMode? retryMode;

    private OrderManager.GameMode pendingMode;
    public OrderManager.GameMode PendingMode => pendingMode;
    private Vector3? startBaseScale;
    private readonly List<int> connectedJoysticks = new List<int>();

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
        if (timeModeBut != null)
            timeModeBut.onClick.AddListener(() => SelectArcadeMode(OrderManager.GameMode.TIME));

        if (speedModeBut != null)
            speedModeBut.onClick.AddListener(() => SelectArcadeMode(OrderManager.GameMode.SPEED));

        if (versusModeBut != null)
            versusModeBut.onClick.AddListener(() => SelectArcadeMode(OrderManager.GameMode.VERSUS));

        if (storyModeBut != null)
            storyModeBut.onClick.AddListener(() =>
            {
                StoryMode.CurrentIndex = StoryMode.UnlockedCount - 1;
                SelectMode(OrderManager.GameMode.TIME);
            });

        FillModeDescriptions();

        if (p1PrevBut != null) p1PrevBut.onClick.AddListener(() => CycleDevice(0, -1));
        if (p1NextBut != null) p1NextBut.onClick.AddListener(() => CycleDevice(0, 1));
        if (p2PrevBut != null) p2PrevBut.onClick.AddListener(() => CycleDevice(1, -1));
        if (p2NextBut != null) p2NextBut.onClick.AddListener(() => CycleDevice(1, 1));

        if (startBut != null)
            startBut.onClick.AddListener(StartWithChosenControls);

        if (controlBackBut != null)
            controlBackBut.onClick.AddListener(BackToModeSelect);

        if (controlPanel != null)
            controlPanel.SetActive(false);
    }

    public void FillModeDescriptions()
    {
        OrderManager om = OrderManager.Instance;
        if (om == null)
            return;

        if (MatchRules.Instance != null)
        {
            MatchRules.Instance.Apply(OrderManager.GameMode.TIME);
            MatchRules.Instance.Apply(OrderManager.GameMode.SPEED);
            MatchRules.Instance.Apply(OrderManager.GameMode.VERSUS);
        }

        if (timeModeDesc != null)
            timeModeDesc.text = $"Earn ${om.timeModeQuota:0} in {Duration(om.timeModeDuration)}";

        if (speedModeDesc != null)
            speedModeDesc.text = $"Reach ${om.speedModeQuota:0} as fast as you can";

        if (versusModeDesc != null)
            versusModeDesc.text = $"{Duration(om.versusModeDuration)}, most money wins";

        if (storyModeDesc != null)
            storyModeDesc.text = StoryMode.HardUnlocked
                ? $"{StoryMode.TotalStars}/{StoryMode.MaxStars} stars, Hard {StoryMode.TotalHardStars}/{StoryMode.MaxHardStars}"
                : $"Chapter {StoryMode.UnlockedCount} of {StoryMode.Chapters.Length}, {StoryMode.TotalStars}/{StoryMode.MaxStars} stars";

        // Auto-size would shrink each line on its own; fit all four at the size of the longest so they match.
        TMP_Text[] descs = { timeModeDesc, speedModeDesc, versusModeDesc, storyModeDesc };
        float size = float.MaxValue;
        foreach (TMP_Text d in descs)
            if (d != null)
            {
                d.enableAutoSizing = false;
                d.fontSize = d.fontSizeMax;
                float width = d.GetPreferredValues(d.text).x;
                float fit = width > 0f ? d.fontSizeMax * d.rectTransform.rect.width / width * 0.97f : d.fontSizeMax;
                size = Mathf.Min(size, Mathf.Clamp(fit, d.fontSizeMin, d.fontSizeMax));
            }
        foreach (TMP_Text d in descs)
            if (d != null)
                d.fontSize = size;
    }

    private void SelectArcadeMode(OrderManager.GameMode mode)
    {
        StoryMode.CurrentIndex = -1;
        SelectMode(mode);
    }

    private static string Duration(float seconds)
    {
        int s = Mathf.RoundToInt(seconds);
        if (s >= 60 && s % 60 == 0)
            return s == 60 ? "1 minute" : $"{s / 60} minutes";
        return $"{s} seconds";
    }

    private void Update()
    {
        if (controlPanel != null && controlPanel.activeInHierarchy)
            RefreshControlPanel();
    }

    public void SelectMode(OrderManager.GameMode mode)
    {
        pendingMode = mode;

        // Story chapters have fixed rules.
        if (MatchRules.Instance != null && MatchRules.Instance.openButton != null)
            MatchRules.Instance.openButton.gameObject.SetActive(!StoryMode.IsActive);

        if (controlPanel == null)
        {
            StartMode(mode);
            return;
        }

        if (modePanel != null)
            modePanel.SetActive(false);

        ScanJoysticks();

        if (chosenDevices == null)
        {
            chosenDevices = new[]
            {
                Mathf.Clamp(PlayerPrefs.GetInt("Device_P1", 0), 0, 3),
                Mathf.Clamp(PlayerPrefs.GetInt("Device_P2", connectedJoysticks.Count > 0 ? 2 : 1), 0, 3)
            };

            if (chosenDevices[0] == chosenDevices[1])
                chosenDevices[1] = (chosenDevices[0] + 1) % DeviceNames.Length;
        }

        controlPanel.SetActive(true);
        RefreshControlPanel();
    }

    private void ScanJoysticks()
    {
        connectedJoysticks.Clear();
        string[] names = Input.GetJoystickNames();

        for (int i = 0; i < names.Length && i < 4; i++)
        {
            if (!string.IsNullOrEmpty(names[i]))
                connectedJoysticks.Add(i + 1);
        }
    }

    private int JoysticksNeeded() => Mathf.Max(chosenDevices[0], chosenDevices[1]) - 1;

    private void CycleDevice(int playerIndex, int step)
    {
        int other = chosenDevices[1 - playerIndex];
        int device = chosenDevices[playerIndex];

        do device = (device + step + DeviceNames.Length) % DeviceNames.Length;
        while (device == other);

        chosenDevices[playerIndex] = device;
        RefreshControlPanel();
    }

    private void RefreshControlPanel()
    {
        ScanJoysticks();

        if (p1DeviceText != null)
            p1DeviceText.text = DeviceNames[chosenDevices[0]];

        if (p2DeviceText != null)
            p2DeviceText.text = DeviceNames[chosenDevices[1]];

        int needed = JoysticksNeeded();
        int found = connectedJoysticks.Count;
        bool enough = found >= needed;

        if (joystickStatusText != null)
        {
            // Kept short so it fits the panel on one line; the red colour already says "can't start yet".
            joystickStatusText.text = found == 0 ? "No joystick detected"
                : enough ? $"Joysticks detected: {found}"
                : $"Need {needed - found} more joystick";
            joystickStatusText.color = enough ? new Color32(0x2A, 0x2A, 0x35, 255) : new Color32(0xD6, 0x33, 0x6C, 255);
        }

        if (startBut != null)
        {
            startBut.interactable = enough;

            if (startBaseScale == null)
                startBaseScale = startBut.transform.localScale;

            startBut.transform.localScale = startBaseScale.Value * (enough ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f) : 1f);
        }

        SetDeviceIcon(p1DeviceIcon, chosenDevices[0]);
        SetDeviceIcon(p2DeviceIcon, chosenDevices[1]);
    }

    private void SetDeviceIcon(Image icon, int device)
    {
        if (icon != null)
            icon.sprite = device < 2 ? keyboardIcon : joystickIcon;
    }

    private void StartWithChosenControls()
    {
        ScanJoysticks();
        if (connectedJoysticks.Count < JoysticksNeeded())
        {
            RefreshControlPanel();
            return;
        }

        PlayerControl[] players = FindObjectsByType<PlayerControl>(FindObjectsSortMode.None);
        System.Array.Sort(players, (a, b) => a.playerNumber.CompareTo(b.playerNumber));

        foreach (PlayerControl player in players)
        {
            int device = chosenDevices[Mathf.Clamp(player.playerNumber - 1, 0, 1)];
            player.controlScheme = device < 2 ? ControlScheme.Keyboard : ControlScheme.Joystick;

            if (player.UsesJoystick)
                player.joystickNumber = connectedJoysticks[device - 2];
            else if (player.arrowsLayout != (device == 1) && players.Length == 2)
                PlayerControl.SwapKeyboardKeys(players[0], players[1]);
        }

        PlayerPrefs.SetInt("Device_P1", chosenDevices[0]);
        PlayerPrefs.SetInt("Device_P2", chosenDevices[1]);
        PlayerPrefs.Save();

        KeybindManager.Instance?.RefreshAllKeybindDisplay();

        PaperWipe.Play(() =>
        {
            controlPanel.SetActive(false);

            if (SelectFlow.Instance != null && !retrying)
                SelectFlow.Instance.Open(() => PaperWipe.Play(() => StartMode(pendingMode)), () => controlPanel.SetActive(true));
            else
                StartMode(pendingMode);
        });
    }

    private bool retrying;

    private void BackToModeSelect()
    {
        if (controlPanel != null)
            controlPanel.SetActive(false);

        if (modePanel != null)
            modePanel.SetActive(true);
    }

    private void StartMode(OrderManager.GameMode mode, bool noteShown = false)
    {
        if (modePanel != null)
            modePanel.SetActive(false);

        // Every story run opens with the chapter's note; its Skip button jumps straight in.
        if (StoryMode.IsActive && StoryScenePanel.Instance != null && !noteShown)
        {
            StoryScenePanel.Instance.Show(StoryMode.CurrentIndex, () => StartMode(mode, true));
            return;
        }

        Time.timeScale = 1f;

        MatchRules.Instance?.Apply(mode);
        StoryMode.ApplyRules(OrderManager.Instance);
        OrderManager.Instance?.SetGameMode(mode);
        OrderUIManager.Instance?.SetHardLook(StoryMode.IsHard);
        if (StoryMode.IsActive && SelectFlow.Instance != null)
            SelectFlow.Instance.PlayChapterIntro();

        if (PauseManager.Instance != null)
        {
            PauseManager.Instance.ForceResume();
        }

        AudioManager.Instance?.PlayGameplayBGM();
    }

    public void ShowModeSelector()
    {
        if (retryMode.HasValue)
        {
            OrderManager.GameMode mode = retryMode.Value;
            retryMode = null;

            SelectMode(mode);
            if (controlPanel != null)
            {
                retrying = true;
                StartWithChosenControls();
                retrying = false;
            }
            return;
        }

        StoryMode.CurrentIndex = -1;

        if (controlPanel != null)
            controlPanel.SetActive(false);

        if (modePanel != null)
            modePanel.SetActive(true);

        OrderUIManager.Instance?.HideStatus();
        OrderUIManager.Instance?.ClearOrderImages();
        VersusUIManager.Instance?.HideVersusUI();
    }
}
