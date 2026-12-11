using UnityEngine;

// Player options that aren't audio or video: stored in PlayerPrefs, read wherever they apply.
public static class GameSettings
{
    public static event System.Action Changed;

    public static readonly float[] HudScales = { 0.85f, 1f, 1.15f };
    public static readonly string[] HudScaleNames = { "Small", "Normal", "Large" };

    public static int HudScaleIndex
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("HudScale", 1), 0, HudScales.Length - 1);
        set => Set("HudScale", value);
    }
    public static float HudScale => HudScales[HudScaleIndex];

    // Gameplay camera field of view, in degrees. The scene camera was built around 60.
    public const int FovMin = 45, FovMax = 80, FovStep = 5;
    public static int Fov
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Fov", 60), FovMin, FovMax);
        set => Set("Fov", Mathf.Clamp(value, FovMin, FovMax));
    }

    // Green "smart suggestion" at the ingredient box and the machines.
    public static bool Hints
    {
        get => PlayerPrefs.GetInt("Hints", 1) == 1;
        set => Set("Hints", value ? 1 : 0);
    }

    // Floating name tags over the stations ("Grill", "Plates"...).
    public static bool StationLabels
    {
        get => PlayerPrefs.GetInt("StationLabels", 1) == 1;
        set => Set("StationLabels", value ? 1 : 0);
    }

    // Slows and softens fast pulses and flicker (urgent timers, burn warnings, stamina, hazard warnings).
    public static bool ReduceFlashing
    {
        get => PlayerPrefs.GetInt("ReduceFlashing", 0) == 1;
        set => Set("ReduceFlashing", value ? 1 : 0);
    }

    // Tap Run to start sprinting; it stops when you stop moving or run out of stamina.
    public static bool ToggleSprint
    {
        get => PlayerPrefs.GetInt("ToggleSprint", 0) == 1;
        set => Set("ToggleSprint", value ? 1 : 0);
    }

    private static void Set(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Use instead of Mathf.Sin(Time.time * speed) for anything that flashes or pulses fast.
    // Reduce Flashing caps it at ~0.5 Hz and a third of the swing.
    public static float Wave(float speed, bool unscaled = false)
    {
        float t = unscaled ? Time.unscaledTime : Time.time;
        return ReduceFlashing ? Mathf.Sin(t * Mathf.Min(speed, 3f)) * 0.35f : Mathf.Sin(t * speed);
    }
}
