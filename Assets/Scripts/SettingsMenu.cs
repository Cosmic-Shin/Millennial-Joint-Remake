using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Options panel: a tab strip and one "Label  < Value >" row per setting, built from the same row template
// as Match Rules, so every option looks the same and works with keyboard, controller and mouse.
// Up/Down moves between rows, Left/Right changes the value (or the tab), Submit steps forward / opens.
public class SettingsMenu : MonoBehaviour
{
    [Tooltip("Inactive row to clone: children Underline, Label (TMP), Prev (Button), Value (TMP), Next (Button)")]
    public RectTransform rowTemplate;
    [Tooltip("Row (from the same template) whose Label lists the tabs; Left/Right switches tab")]
    public StepperRow tabRow;
    public float firstRowY = 120f;
    public float rowSpacing = 92f;

    public Color inkColor = new Color32(0x2A, 0x2A, 0x35, 255);
    public Color valueColor = new Color32(0x3B, 0x5B, 0xDB, 255);
    public Color dimTabColor = new Color32(0x9A, 0x96, 0x90, 255);

    private static readonly string[] Tabs = { "Audio", "Video", "Gameplay", "Controls" };
    private static int tab;

    private class Option
    {
        public string label;
        public Func<string> value;
        public Action<int> step;    // -1 / +1; null for an action row
        public Action open;         // action rows: Submit or Right opens it
    }

    private readonly List<RectTransform> rows = new List<RectTransform>();
    private readonly List<(Option option, TMP_Text value)> shown = new List<(Option, TMP_Text)>();
    private Vector2Int[] resolutions;
    private int resolutionIndex;

    private void Awake()
    {
        if (rowTemplate != null)
            rowTemplate.gameObject.SetActive(false);
        fullscreen = Screen.fullScreen;

        resolutions = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct().ToArray();
        resolutionIndex = Array.IndexOf(resolutions, new Vector2Int(Screen.width, Screen.height));
        if (resolutionIndex < 0)
            resolutionIndex = resolutions.Length - 1;

        if (tabRow != null)
        {
            tabRow.previous.onClick.AddListener(() => SwitchTab(-1));
            tabRow.next.onClick.AddListener(() => SwitchTab(1));
        }
    }

    private void OnEnable()
    {
        Build();
        var focus = GetComponent<SelectFirstOnEnable>();
        if (focus != null && tabRow != null)
            focus.firstSelected = tabRow;
    }

    private void SwitchTab(int direction)
    {
        tab = (tab + direction + Tabs.Length) % Tabs.Length;
        AudioManager.Instance?.PlayChalkHoverSFX();
        Build();
    }

    // Rows of the current tab.
    private IEnumerable<Option> Options()
    {
        AudioManager audio = AudioManager.Instance;
        switch (tab)
        {
            case 0:
                if (audio != null)
                {
                    yield return Volume("Music", audio.GetMusicVolume, audio.SetMusicVolume);
                    yield return Volume("Sound Effects", audio.GetSFXVolume, audio.SetSFXVolume);
                    yield return Volume("UI Sounds", audio.GetUIVolume, audio.SetUIVolume);
                }
                break;

            case 1:
                yield return new Option { label = "Fullscreen", value = () => fullscreen ? "On" : "Off",
                    step = d => ApplyDisplay(!fullscreen, resolutionIndex) };
                if (resolutions.Length > 0)
                    yield return new Option { label = "Resolution",
                        value = () => $"{resolutions[resolutionIndex].x} x {resolutions[resolutionIndex].y}",
                        step = d => ApplyDisplay(fullscreen, (resolutionIndex + d + resolutions.Length) % resolutions.Length) };
                yield return Cycle("Graphics", GraphicsQuality.Names, () => GraphicsQuality.Level, v => GraphicsQuality.Level = v);
                yield return Cycle("Particles", ParticleQuality.Names, () => ParticleQuality.Level, v => ParticleQuality.Level = v);
                yield return new Option { label = "Field of View", value = () => GameSettings.Fov.ToString(),
                    step = d => GameSettings.Fov += d * GameSettings.FovStep };
                break;

            case 2:
                yield return Cycle("UI Scale", GameSettings.HudScaleNames, () => GameSettings.HudScaleIndex, v => GameSettings.HudScaleIndex = v);
                yield return Toggle("Orders", "Top", "Bottom", () => OrderUIManager.OrdersAtBottom, v => OrderUIManager.OrdersAtBottom = v);
                yield return Toggle("Hints", "Off", "On", () => GameSettings.Hints, v => GameSettings.Hints = v);
                yield return Toggle("Station Labels", "Off", "On", () => GameSettings.StationLabels, v => GameSettings.StationLabels = v);
                yield return Toggle("Reduce Flashing", "Off", "On", () => GameSettings.ReduceFlashing, v => GameSettings.ReduceFlashing = v);
                break;

            case 3:
                yield return Toggle("Sprint", "Hold", "Toggle", () => GameSettings.ToggleSprint, v => GameSettings.ToggleSprint = v);
                if (PauseManager.Instance != null && PauseManager.Instance.howToPlayPanel != null)
                    yield return new Option { label = "Key Bindings", value = () => "Edit", open = () => PauseManager.Instance.OpenKeyBindings() };
                break;
        }
    }

    private static Option Volume(string label, Func<float> get, Action<float> set) => new Option
    {
        label = label,
        value = () => Mathf.RoundToInt(get() * 100f) + "%",
        step = d => set(Mathf.Clamp(Mathf.Round(get() * 10f) + d, 0f, 10f) / 10f)
    };

    private static Option Cycle(string label, string[] names, Func<int> get, Action<int> set) => new Option
    {
        label = label,
        value = () => names[get()],
        step = d => set((get() + d + names.Length) % names.Length)
    };

    private static Option Toggle(string label, string off, string on, Func<bool> get, Action<bool> set) => new Option
    {
        label = label,
        value = () => get() ? on : off,
        step = d => set(!get())
    };

    private void Build()
    {
        foreach (RectTransform r in rows)
            if (r != null)
                Destroy(r.gameObject);
        rows.Clear();
        shown.Clear();

        if (tabRow != null)
        {
            var tabs = Tabs.Select((t, i) => i == tab
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(inkColor)}><u>{t}</u></color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(dimTabColor)}>{t}</color>");
            tabRow.transform.Find("Label").GetComponent<TMP_Text>().text = string.Join("    ", tabs);
        }

        if (rowTemplate == null)
            return;

        int i = 0;
        foreach (Option option in Options())
        {
            RectTransform row = Instantiate(rowTemplate, rowTemplate.parent);
            row.name = option.label;
            row.anchoredPosition = new Vector2(rowTemplate.anchoredPosition.x, firstRowY - i++ * rowSpacing);
            row.gameObject.SetActive(true);
            rows.Add(row);

            row.Find("Label").GetComponent<TMP_Text>().text = option.label;
            TMP_Text value = row.Find("Value").GetComponent<TMP_Text>();
            Button prev = row.Find("Prev").GetComponent<Button>();
            Button next = row.Find("Next").GetComponent<Button>();

            if (option.open != null)
            {
                prev.gameObject.SetActive(false);
                next.onClick.AddListener(() => option.open());
            }
            else
            {
                prev.onClick.AddListener(() => Step(option, -1));
                next.onClick.AddListener(() => Step(option, 1));
            }
            shown.Add((option, value));
        }
        RefreshValues();
    }

    private void Step(Option option, int direction)
    {
        option.step(direction);
        AudioManager.Instance?.PlayChalkHoverSFX();
        RefreshValues();
    }

    private void RefreshValues()
    {
        foreach (var (option, value) in shown)
        {
            value.text = option.value();
            value.color = option.open != null ? inkColor : valueColor;
        }
    }

    // What the player chose. Screen.fullScreen lags a frame in builds and never changes in the Editor's
    // Game view, so the row shows this instead of reading it back.
    private bool fullscreen;

    private void ApplyDisplay(bool on, int index)
    {
        fullscreen = on;
        resolutionIndex = index;
        if (resolutions.Length > 0)
        {
            Vector2Int res = resolutions[index];
            Screen.SetResolution(res.x, res.y, on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
        else
        {
            Screen.fullScreen = on;
        }
    }

    // Lets the Key Bindings screen put focus back on its row when it closes.
    public Selectable RowFor(string label) =>
        rows.FirstOrDefault(r => r != null && r.name == label)?.GetComponent<Selectable>();
}
