using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Star Rewards sheet: every star-locked cosmetic and how close the players are to it.
public class StoryRewardsPanel : MonoBehaviour
{
    public GameObject panel;
    [Tooltip("Hidden while the rewards are open")]
    public GameObject returnPanel;
    public Button openButton;
    public Button closeButton;
    public TMP_Text progressText;
    public RectTransform progressFill;

    [Header("One per StoryMode.Rewards entry")]
    public Image[] icons;
    public Image[] locks;
    public TMP_Text[] names;
    public TMP_Text[] costs;

    private static readonly Color Silhouette = new Color(0.16f, 0.16f, 0.21f);
    private static readonly Color Earned = new Color32(0x2F, 0x9E, 0x44, 255);
    private static readonly Color Waiting = new Color32(0x3B, 0x5B, 0xDB, 255);

    private void Awake()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (panel != null) panel.SetActive(false);
    }

    private void Open()
    {
        int total = StoryMode.TotalStars;
        progressText.text = StoryMode.NextRewardText;

        for (int i = 0; i < StoryMode.Rewards.Length; i++)
        {
            var reward = StoryMode.Rewards[i];
            bool unlocked = total >= reward.stars;
            icons[i].color = unlocked ? Color.white : Silhouette;
            locks[i].gameObject.SetActive(!unlocked);
            names[i].text = unlocked ? reward.name : "? ? ?";
            costs[i].text = unlocked ? "Unlocked" : $"{reward.stars} stars";
            costs[i].color = unlocked ? Earned : Waiting;
        }

        returnPanel.SetActive(false);
        panel.SetActive(true);
        StartCoroutine(FillBar(StoryMode.NextRewardProgress));
    }

    private IEnumerator FillBar(float target)
    {
        const float time = 0.5f;
        for (float t = 0f; t < time && panel.activeInHierarchy; t += Time.unscaledDeltaTime)
        {
            float eased = 1f - Mathf.Pow(1f - t / time, 3f);
            progressFill.anchorMax = new Vector2(target * eased, 1f);
            yield return null;
        }
        progressFill.anchorMax = new Vector2(target, 1f);
    }

    private void Close()
    {
        panel.SetActive(false);
        if (returnPanel.TryGetComponent(out SelectFirstOnEnable focus))
            focus.FocusNextOpen(openButton);
        returnPanel.SetActive(true);
    }
}
