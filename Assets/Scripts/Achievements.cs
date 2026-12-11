using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Local achievements, saved per device. Static API for the game; the instance only exists to run the unlock toasts.
public class Achievements : MonoBehaviour
{
    public class Achievement
    {
        public string id, title, description;
        public string counter; // cumulative goals: the counter key and target
        public int target;
    }

    public static readonly Achievement[] All =
    {
        new Achievement { id = "first_serve", title = "Order Up!", description = "Serve your first order", counter = "served", target = 1 },
        new Achievement { id = "served_100", title = "Short Order Cook", description = "Serve 100 orders", counter = "served", target = 100 },
        new Achievement { id = "served_500", title = "Galactic Franchise", description = "Serve 500 orders", counter = "served", target = 500 },
        new Achievement { id = "vip_10", title = "Red Carpet", description = "Serve 10 VIP customers", counter = "vip", target = 10 },
        new Achievement { id = "hasty_10", title = "Fast Food", description = "Serve 10 Hasty customers", counter = "hasty", target = 10 },
        new Achievement { id = "combo_2", title = "On Fire", description = "Reach a x2 combo" },
        new Achievement { id = "tips_25", title = "Big Tipper", description = "Earn $25 in tips in one match" },
        new Achievement { id = "no_miss", title = "Not a Single Complaint", description = "Win a match serving 10+ orders and missing none" },
        new Achievement { id = "versus_win", title = "Kitchen Rivals", description = "Win a Versus match" },
        new Achievement { id = "dress_up", title = "Dressed to Grill", description = "Start a match wearing 4 or more cosmetics" },
        new Achievement { id = "chapter_1", title = "Grand Opening", description = "Clear Story Chapter 1" },
        new Achievement { id = "three_stars", title = "Overachiever", description = "Get 3 stars on a story chapter" },
        new Achievement { id = "story", title = "Five Galaxies", description = "Finish the story" },
        new Achievement { id = "all_stars", title = "A Perfect Kitchen", description = "Earn every story star" },
        new Achievement { id = "hard_any", title = "Turn Up the Heat", description = "Clear a chapter on Hard" },
        new Achievement { id = "hard_all", title = "Hardest Kitchen in the Galaxy", description = "Clear every chapter on Hard" }
    };

    public static bool IsUnlocked(string id) => PlayerPrefs.GetInt("Ach_" + id, 0) == 1;
    public static int Count(string counter) => PlayerPrefs.GetInt("Ach_Count_" + counter, 0);
    public static int UnlockedCount => All.Count(a => IsUnlocked(a.id));

    public static void Unlock(string id, bool toast = true)
    {
        if (IsUnlocked(id))
            return;
        PlayerPrefs.SetInt("Ach_" + id, 1);
        PlayerPrefs.Save();
        Achievement a = Array.Find(All, x => x.id == id);
        if (toast && a != null)
            Runner.toasts.Enqueue(a);
    }

    private static void AddCount(string counter, int amount = 1)
    {
        int value = Count(counter) + amount;
        PlayerPrefs.SetInt("Ach_Count_" + counter, value); // saved with the next unlock or at match end
        foreach (Achievement a in All)
            if (a.counter == counter && value >= a.target)
                Unlock(a.id);
    }

    // ---- Game hooks ----

    public static void OnServe(QueuedOrder.Kind kind, float comboMultiplier)
    {
        AddCount("served");
        if (kind == QueuedOrder.Kind.VIP) AddCount("vip");
        if (kind == QueuedOrder.Kind.Hasty) AddCount("hasty");
        if (comboMultiplier >= 2f) Unlock("combo_2");
    }

    public static void OnMatchEnd(bool won, OrderManager.GameMode mode, int stars, OrderManager.RoundStats stats)
    {
        if (stats.tips >= 25f) Unlock("tips_25");
        if (won && stats.served >= 10 && stats.missed == 0) Unlock("no_miss");
        SyncStory(true);
        PlayerPrefs.Save();
    }

    public static void OnVersusWin() => Unlock("versus_win");

    public static void OnMatchStart(IEnumerable<GameSession.PlayerChoice> players)
    {
        if (players.Any(p => p.cosmetics.Values.Count(c => c != null) >= 4))
            Unlock("dress_up");
    }

    // Story achievements come straight from the saved progress, so older saves earn them too (silently, at launch).
    private static void SyncStory(bool toast)
    {
        int last = StoryMode.Chapters.Length - 1;
        var chapters = Enumerable.Range(0, StoryMode.Chapters.Length);
        if (StoryMode.GetStars(0) > 0) Unlock("chapter_1", toast);
        if (chapters.Any(c => StoryMode.GetStars(c) >= 3)) Unlock("three_stars", toast);
        if (StoryMode.GetStars(last) > 0) Unlock("story", toast);
        if (StoryMode.TotalStars >= StoryMode.MaxStars) Unlock("all_stars", toast);
        if (chapters.Any(c => StoryMode.GetHardStars(c) > 0)) Unlock("hard_any", toast);
        if (StoryMode.HardCleared) Unlock("hard_all", toast);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SyncAtLaunch() => SyncStory(false);

    // The list for the Achievements sheet.
    public static string ListText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"<b>{UnlockedCount} / {All.Length} unlocked</b>\n");
        foreach (Achievement a in All)
        {
            bool done = IsUnlocked(a.id);
            string progress = !done && a.counter != null && a.target > 1 ? $"  ({Mathf.Min(Count(a.counter), a.target)}/{a.target})" : "";
            sb.AppendLine(done
                ? $"<color=#2F9E44><b>{a.title}</b></color>  -  {a.description}"
                : $"<color=#8A8A99><b>{a.title}</b>  -  {a.description}{progress}</color>");
        }
        return sb.ToString();
    }

    // ---- Unlock toast: a paper slip that drops in at the top of the screen ----

    private readonly Queue<Achievement> toasts = new Queue<Achievement>();
    private static Achievements runner;

    private static Achievements Runner
    {
        get
        {
            if (runner == null)
            {
                runner = new GameObject("Achievements").AddComponent<Achievements>();
                DontDestroyOnLoad(runner.gameObject);
            }
            return runner;
        }
    }

    private RectTransform slip;
    private TMP_Text slipText;
    private bool showing;

    private void Update()
    {
        if (!showing && toasts.Count > 0)
            StartCoroutine(Show(toasts.Dequeue()));
    }

    private IEnumerator Show(Achievement a)
    {
        showing = true;
        if (slip == null)
            BuildSlip();

        slipText.text = $"<size=70%>Achievement unlocked!</size>\n<b>{a.title}</b>";
        AudioManager.Instance?.PlayChapterUnlockSFX();

        const float slide = 0.3f, hold = 2.6f;
        Vector2 hidden = new Vector2(0f, 140f), shown = new Vector2(0f, -24f);
        for (float t = 0f; t < slide; t += Time.unscaledDeltaTime) // unscaled: the end screen freezes time
        {
            slip.anchoredPosition = Vector2.Lerp(hidden, shown, 1f - Mathf.Pow(1f - t / slide, 3f));
            yield return null;
        }
        slip.anchoredPosition = shown;
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 0f; t < slide; t += Time.unscaledDeltaTime)
        {
            slip.anchoredPosition = Vector2.Lerp(shown, hidden, t / slide);
            yield return null;
        }
        slip.anchoredPosition = hidden;
        showing = false;
    }

    private void BuildSlip()
    {
        var canvas = new GameObject("Achievement Toast", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var paper = new GameObject("Slip", typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<Image>();
        slip = paper.rectTransform;
        slip.SetParent(canvas.transform, false);
        slip.anchorMin = slip.anchorMax = slip.pivot = new Vector2(0.5f, 1f);
        slip.sizeDelta = new Vector2(620f, 120f);
        slip.anchoredPosition = new Vector2(0f, 140f);
        paper.color = new Color(0.97f, 0.95f, 0.9f);
        paper.raycastTarget = false;
        var outline = paper.GetComponent<Outline>();
        outline.effectColor = new Color(0.16f, 0.16f, 0.21f);
        outline.effectDistance = new Vector2(4f, -4f);

        slipText = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        slipText.rectTransform.SetParent(slip, false);
        slipText.rectTransform.anchorMin = Vector2.zero;
        slipText.rectTransform.anchorMax = Vector2.one;
        slipText.rectTransform.sizeDelta = new Vector2(-30f, -10f);
        slipText.alignment = TextAlignmentOptions.Center;
        slipText.fontSize = 44f;
        slipText.color = new Color(0.16f, 0.16f, 0.21f);
        slipText.raycastTarget = false;
        // Same handwriting as the menus.
        TMP_Text menuText = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.font != null && t.font.name.Contains("Marker"));
        if (menuText != null)
            slipText.font = menuText.font;
    }
}
