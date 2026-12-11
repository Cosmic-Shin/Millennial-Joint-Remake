using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("Game End Panel")]
    public GameObject gameEndPanel;
    [Tooltip("Big heading: \"You Win!\" or \"Game Over\"")]
    public TextMeshProUGUI gameEndTitleText;
    public TextMeshProUGUI gameEndScoreText;
    public Button gameEndRetryButton;
    public Button gameEndQuitButton;
    [Tooltip("Story Mode: shown after a win when another chapter follows")]
    public Button gameEndNextButton;
    public Sprite newChapterStamp;
    public Sprite clearedStamp;
    public Sprite missedStamp;
    public Sprite hardStamp;

    [Header("Stars")]
    public Image[] starImages = new Image[3];
    public Color starOnColor = new Color(1f, 0.85f, 0.2f);
    public Color starOffColor = new Color(1f, 1f, 1f, 0.2f);
    [Tooltip("Time mode: money / goal needed for 2 and 3 stars (reaching the goal = 1 star)")]
    public float timeTwoStarRatio = 1.5f;
    public float timeThreeStarRatio = 2f;
    [Tooltip("Speed mode: reach the goal within these seconds for 3 / 2 stars")]
    public float speedThreeStarSeconds = 90f;
    public float speedTwoStarSeconds = 150f;
    [Tooltip("The Speed star times are for this goal; other goals (Match Rules) scale them")]
    public float speedStarGoal = 100f;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (gameEndPanel != null) gameEndPanel.SetActive(false);
        if (gameEndRetryButton != null) gameEndRetryButton.onClick.AddListener(Retry);
        if (gameEndQuitButton != null) gameEndQuitButton.onClick.AddListener(Menu);
        if (gameEndNextButton != null)
        {
            gameEndNextButton.onClick.AddListener(NextChapter);
            gameEndNextButton.gameObject.SetActive(false);
        }
    }

    public void ShowGameEndPanel(bool won, OrderManager.GameMode mode, float money, float time)
    {
        Time.timeScale = 0f;

        // Saved before the animation, so pressing Retry or Menu during it can't lose the result.
        int stars = CountStars(won, mode, money, time);
        OrderManager.RoundStats roundStats = OrderManager.Instance != null ? OrderManager.Instance.GetStats(0) : default;
        if (StoryMode.IsActive)
            Debug.Log($"[Story tuning] chapter {StoryMode.CurrentIndex + 1}{(StoryMode.IsHard ? " Hard" : "")}: ${money:0} of ${StoryMode.GoalFor(StoryMode.CurrentIndex, StoryMode.IsHard):0} goal, " +
                      $"{stars} stars, players {FindObjectsByType<PlayerControl>(FindObjectsSortMode.None).Length}, served {roundStats.served}, missed {roundStats.missed}, " +
                      $"best combo x{roundStats.bestCombo:0.##}, tips ${roundStats.tips:0}");
        bool openedChapter = StoryMode.RecordResult(stars, roundStats);
        Achievements.OnMatchEnd(won, mode, stars, roundStats);

        string map = MapSelector.Instance?.Current?.name;
        bool newBest = !StoryMode.IsActive && stars > GetBestStars(mode, map);
        if (newBest)
        {
            PlayerPrefs.SetInt(BestStarsKey(mode, map), stars);
            PlayerPrefs.Save();
        }

        OrderUIManager.Instance?.HideNormalGameplayUI(); // tickets and timer otherwise poke out over the end sheet

        if (gameEndPanel != null)
            gameEndPanel.SetActive(true);

        StartCoroutine(EndScreenRoutine(won, mode, money, time, stars, openedChapter, newBest));
    }

    // "Next star at $X" or "$X short of the goal" (money goals only).
    private string NextStarHint(bool won, int stars, OrderManager.GameMode mode, float money)
    {
        if (mode != OrderManager.GameMode.TIME && !StoryMode.IsActive)
            return "";
        float goal = OrderManager.Instance != null ? OrderManager.Instance.moneyQuota : 0f;
        if (!won)
            return OrderUIManager.Money(Mathf.Ceil(goal - money)) + " short of the goal";
        float two = StoryMode.IsActive ? StoryMode.TwoStarRatio : timeTwoStarRatio;
        float three = StoryMode.IsActive ? StoryMode.ThreeStarRatio : timeThreeStarRatio;
        return stars >= 3 ? "" : "Next star at " + OrderUIManager.Money(Mathf.Ceil(goal * (stars == 1 ? two : three)));
    }

    private System.Collections.IEnumerator EndScreenRoutine(bool won, OrderManager.GameMode mode, float money, float time, int stars, bool openedChapter, bool newBest)
    {
        string header = "";
        string winTitle = !StoryMode.IsActive ? "You Win!" : StoryMode.HasNext ? "Chapter Cleared!" : "Story Complete!";
        string loseTitle = StoryMode.IsActive ? "Goal Missed" : "Game Over"; // Hard Mode gets its own stamp
        if (gameEndTitleText != null)
        {
            gameEndTitleText.text = won ? winTitle : loseTitle;
            StartCoroutine(VisualFx.Pop(gameEndTitleText.transform, 1.6f, 0.3f));
        }
        else
            header = (won ? winTitle : loseTitle) + "\n";

        foreach (Image star in starImages)
        {
            if (star == null) continue;
            star.color = starOffColor;
            star.transform.localScale = Vector3.one;
        }

        if (gameEndScoreText != null)
        {
            if (mode == OrderManager.GameMode.TIME)
                yield return VisualFx.CountUp(money, 1.2f, v => gameEndScoreText.text = header + "Money Earned: " + OrderUIManager.Money(v < money ? Mathf.Round(v) : money));
            else
                yield return VisualFx.CountUp(time, 1.2f, v => gameEndScoreText.text = header + "Time Reached: " + OrderUIManager.Clock(v));

            if (OrderManager.Instance != null)
                gameEndScoreText.text += "\n<size=45%>" + OrderUIManager.Summary(OrderManager.Instance.GetStats(0)) + "</size>";

            string hint = NextStarHint(won, stars, mode, money);
            if (hint.Length > 0)
                gameEndScoreText.text += "\n<size=50%><color=#3B5BDB>" + hint + "</color></size>";
            if (newBest)
                gameEndScoreText.text += "\n<size=50%><color=#D6336C>New best!</color></size>";

            if (StoryMode.IsActive)
            {
                string challenge = StoryMode.Current.challenge;
                gameEndScoreText.text += StoryMode.LastBonusEarned
                    ? $"\n<size=50%><color=#2F9E44>Bonus star: {challenge}!</color></size>"
                    : $"\n<size=50%><color=#3B5BDB>Bonus{(StoryMode.HasBonus(StoryMode.CurrentIndex) ? " (earned)" : "")}: {challenge}</color></size>";

                if (StoryMode.LastRewards.Length > 0)
                    gameEndScoreText.text += "\n<size=50%><color=#D6336C>New cosmetic: " + string.Join(", ", StoryMode.LastRewards) + "</color></size>";
            }
        }

        if (won)
        {
            AudioManager.Instance?.PlayChapterClearSFX();
            StartCoroutine(VisualFx.Confetti((RectTransform)gameEndPanel.transform, starOnColor));
        }

        for (int i = 0; i < stars && i < starImages.Length; i++)
        {
            if (starImages[i] == null) continue;
            starImages[i].color = starOnColor;
            AudioManager.Instance?.PlayStoryStarSFX(i);
            yield return VisualFx.Pop(starImages[i].transform, 1.8f, 0.3f);
        }

        yield return SlamStamp(won ? clearedStamp : missedStamp, new Vector2(470f, 118f), -11f);
        if (StoryMode.IsHard)
            yield return SlamStamp(hardStamp, new Vector2(-470f, 118f), 9f);

        if (!StoryMode.IsActive || !won)
            yield break;

        if (!StoryMode.HasNext || StoryMode.PendingEpilogue >= 0)
        {
            // Last chapter, or a completion milestone: the same button opens the finale / epilogue.
            if (gameEndNextButton != null && StoryScenePanel.Instance != null)
            {
                gameEndNextButton.GetComponentInChildren<TMP_Text>(true).text = !StoryMode.HasNext ? "Finale" : "Epilogue";
                gameEndNextButton.gameObject.SetActive(true);
                gameEndNextButton.Select();
            }
            yield break;
        }

        if (openedChapter)
        {
            AudioManager.Instance?.PlayChapterUnlockSFX();
            if (gameEndScoreText != null)
            {
                // The new meals are listed on the next chapter's ticket; here they'd crowd the sheet.
                gameEndScoreText.text += $"\n<size=50%><color=#D6336C>Unlocked: {StoryMode.Chapters[StoryMode.CurrentIndex + 1].title}</color></size>";
            }
        }

        if (gameEndNextButton != null)
        {
            gameEndNextButton.gameObject.SetActive(true);
            gameEndNextButton.Select(); // so a gamepad lands on Next

            if (openedChapter && newChapterStamp != null)
            {
                var stamp = new GameObject("New Stamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                stamp.rectTransform.SetParent(gameEndNextButton.transform, false);
                stamp.rectTransform.anchoredPosition = new Vector2(150f, 42f);
                stamp.rectTransform.sizeDelta = new Vector2(120f, 60f);
                stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                stamp.sprite = newChapterStamp;
                stamp.raycastTarget = false;
                yield return VisualFx.Pop(stamp.transform, 3.2f, 0.22f);
            }
        }
    }

    // A rubber stamp comes down on the sheet and gives it a little knock.
    private System.Collections.IEnumerator SlamStamp(Sprite sprite, Vector2 position, float tilt)
    {
        if (sprite == null)
            yield break;

        var stamp = new GameObject("Result Stamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        stamp.rectTransform.SetParent(gameEndPanel.transform, false);
        stamp.rectTransform.anchoredPosition = position;
        stamp.rectTransform.sizeDelta = new Vector2(370f, 148f);
        stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        stamp.sprite = sprite;
        stamp.raycastTarget = false;

        yield return VisualFx.Pop(stamp.transform, 3.4f, 0.16f);
        AudioManager.Instance?.PlayLandSFX(1f);
        Transform board = gameEndPanel.transform.Find("Board");
        if (board != null)
            yield return VisualFx.Shake((RectTransform)board, 12f, 0.16f);
    }

    private void NextChapter()
    {
        if (!StoryMode.HasNext || StoryMode.PendingEpilogue >= 0)
        {
            if (StoryScenePanel.Instance == null)
                return;

            // Finale (last chapter) -> any epilogue just earned -> credits after the finale, then the menu.
            bool finale = !StoryMode.HasNext;
            int epilogue = StoryMode.PendingEpilogue;
            System.Action end = () =>
            {
                MainMenuManager.showCreditsOnLoad = finale;
                if (finale)
                    StoryMode.CurrentIndex = -1; // back to the title screen, like Quit
                Menu();
            };
            System.Action afterFinale = epilogue >= 0 ? () => StoryScenePanel.Instance.Show(epilogue, end) : end;
            if (finale)
                StoryScenePanel.Instance.Show(StoryScenePanel.FinaleScene, afterFinale);
            else
                afterFinale();
            return;
        }

        if (SelectFlow.Instance == null)
            return;

        StoryMode.CurrentIndex++;
        GameSession.Map = System.Array.Find(SelectFlow.Instance.maps, m => m.layoutName == StoryMode.Current.layoutName);
        Retry();
    }

    public static int GetBestStars(OrderManager.GameMode mode, string map) => PlayerPrefs.GetInt(BestStarsKey(mode, map), 0);

    private static string BestStarsKey(OrderManager.GameMode mode, string map) => "BestStars_" + mode + "_" + map;

    private int CountStars(bool won, OrderManager.GameMode mode, float money, float time)
    {
        if (!won)
            return 0;

        float quota = OrderManager.Instance != null ? Mathf.Max(0.01f, OrderManager.Instance.moneyQuota) : speedStarGoal;

        if (mode == OrderManager.GameMode.TIME)
        {
            float ratio = money / quota;
            float three = StoryMode.IsActive ? StoryMode.ThreeStarRatio : timeThreeStarRatio;
            float two = StoryMode.IsActive ? StoryMode.TwoStarRatio : timeTwoStarRatio;
            return ratio >= three ? 3 : ratio >= two ? 2 : 1;
        }

        float scale = quota / Mathf.Max(0.01f, speedStarGoal);
        return time <= speedThreeStarSeconds * scale ? 3 : time <= speedTwoStarSeconds * scale ? 2 : 1;
    }

    private void Retry()
    {
        Time.timeScale = 1f;
        GameModeSelector.retryMode = OrderManager.Instance?.GetCurrentMode();
        MainMenuManager.skipMainMenuOnLoad = true;
        PaperWipe.ReloadScene();
    }

    private void Menu()
    {
        Time.timeScale = 1f;
        MainMenuManager.skipMainMenuOnLoad = !MainMenuManager.showCreditsOnLoad; // the credits roll over the title screen
        PaperWipe.ReloadScene();
    }
}
