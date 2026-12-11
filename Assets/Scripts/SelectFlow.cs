using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Character -> Cosmetics -> Map select, run after the control panel's Start.
// Each player drives their own column with their own controls (move = browse, interact = ready/use, drop = back).
public class SelectFlow : MonoBehaviour
{
    public static SelectFlow Instance { get; private set; }

    [Header("Data")]
    public CharacterDefinition[] characters;
    public CosmeticDefinition[] cosmetics;
    public MapDefinition[] maps;

    [Header("Panels")]
    public GameObject characterPanel;
    public GameObject cosmeticPanel;
    public GameObject mapPanel;

    [Header("3D Preview")]
    public Camera previewCamera;
    public Transform[] previewPivots = new Transform[2];
    [Tooltip("Preview chef X offset on the character screen / cosmetics screen")]
    public float characterPivotX = 1.4f;
    public float cosmeticPivotX = 0.55f;

    [Header("Character Select")]
    public TMP_Text[] chefNameTexts = new TMP_Text[2];
    public TMP_Text[] characterStatusTexts = new TMP_Text[2];

    [Header("Cosmetics")]
    public TMP_Text[] cosmeticListTexts = new TMP_Text[2];
    public TMP_Text[] cosmeticStatusTexts = new TMP_Text[2];

    [Header("Map Select")]
    public Image[] mapCards;
    public TMP_Text[] mapCardLabels;
    public TMP_Text mapStatusText;
    public int mapColumns = 5;
    [Tooltip("Picture on the Random card (a shadowed map)")]
    public Sprite randomPreview;

    [Header("Story Mode (on the map screen)")]
    public GameObject storyTicket;
    public TMP_Text mapTitleText;
    public Sprite lockSprite;
    public Color lockedPictureColor = new Color(0.28f, 0.27f, 0.3f);

    [Header("Back buttons (mouse)")]
    public Button[] backButtons;

    [Header("Style")]
    public Color[] playerColors = { new Color(1f, 0.38f, 0.32f), new Color(0.38f, 0.62f, 1f) };
    public Color highlightColor = new Color(1f, 0.85f, 0.25f);
    public Color cardColor = new Color(1f, 1f, 1f, 0.15f);
    public Color dimmedPictureColor = new Color(0.6f, 0.6f, 0.6f);
    public Color bestStarOnColor = new Color(0.91f, 0.643f, 0f);
    public Color bestStarOffColor = new Color(0.78f, 0.76f, 0.706f);

    private enum Step { None, Character, Cosmetics, Map }

    private static readonly CosmeticSlot[] Slots = (CosmeticSlot[])Enum.GetValues(typeof(CosmeticSlot));
    private int RandomizeRow => Slots.Length;
    private int ResetRow => Slots.Length + 1;
    private int ReadyRow => Slots.Length + 2;

    private Step step;
    private PlayerControl[] players;
    private readonly bool[] ready = new bool[2];
    private readonly int[] row = new int[2];
    private readonly int[] lastVertical = new int[2];
    private readonly Animator[] previews = new Animator[2];
    private int mapIndex;
    private const int BackCard = -1; // mapIndex when the Back arrow is selected
    private Action onDone, onBack;
    private int openedFrame;

    private Vector3[] pivotScales;

    private void Awake()
    {
        Instance = this;
        pivotScales = Array.ConvertAll(previewPivots, p => p != null ? p.localScale : Vector3.one);
        foreach (Button b in backButtons)
            if (b != null)
                b.onClick.AddListener(Back);
        HideAll();
    }

#if UNITY_EDITOR
    // Every CosmeticDefinition asset in the project shows up in the select screen: new ones are appended
    // to the list automatically (save the scene afterwards so builds get them too).
    private void OnValidate() => UnityEditor.EditorApplication.delayCall += AddMissingCosmetics;

    private void AddMissingCosmetics()
    {
        if (this == null)
            return;
        cosmetics ??= new CosmeticDefinition[0];
        CosmeticDefinition[] missing = UnityEditor.AssetDatabase.FindAssets("t:CosmeticDefinition")
            .Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<CosmeticDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null && !cosmetics.Contains(c))
            .OrderBy(c => c.slot).ThenBy(c => c.name)
            .ToArray();
        if (missing.Length == 0)
            return;
        cosmetics = cosmetics.Concat(missing).ToArray();
        UnityEditor.EditorUtility.SetDirty(this);
        if (!Application.isPlaying && gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    public void Open(Action done, Action back)
    {
        openedFrame = Time.frameCount;
        onDone = done;
        onBack = back;

        players = FindObjectsByType<PlayerControl>(FindObjectsSortMode.None)
            .OrderBy(p => p.playerNumber).Take(2).ToArray();

        for (int i = 0; i < 2; i++)
            if (GameSession.Players[i].character == null)
                LoadChoice(i); // first open since launch: last saved chef and outfit

        foreach (GameSession.PlayerChoice choice in GameSession.Players)
            foreach (var pair in choice.cosmetics.ToList())
                if (!StoryMode.IsCosmeticUnlocked(pair.Value))
                    choice.cosmetics.Remove(pair.Key);

        mapIndex = StoryMode.IsActive
            ? Mathf.Max(0, Array.FindIndex(maps, m => m.layoutName == StoryMode.Current.layoutName))
            : GameSession.Map != null ? Mathf.Max(0, Array.IndexOf(maps, GameSession.Map)) : maps.Length;
        if (CardLocked(mapIndex))
            mapIndex = maps.Length; // last map came from an unfinished chapter: fall back to Random
        previewCamera.enabled = true;
        RebuildPreview(0);
        RebuildPreview(1);
        Show(Step.Character);
    }

    private void Show(Step next)
    {
        step = next;
        ready[0] = ready[1] = false;
        row[0] = row[1] = 0;
        characterPanel.SetActive(step == Step.Character);
        cosmeticPanel.SetActive(step == Step.Cosmetics);
        mapPanel.SetActive(step == Step.Map);
        previewCamera.enabled = step == Step.Character || step == Step.Cosmetics;
        if (step == Step.Map)
            LayoutLastMapRow();
        float x = step == Step.Cosmetics ? cosmeticPivotX : characterPivotX;
        for (int i = 0; i < previewPivots.Length; i++)
        {
            previewPivots[i].localPosition = new Vector3(i == 0 ? -x : x, 0f, 0f);
            // A ready-up emote shouldn't carry over and dive into the other chef on the next screen.
            if (previews[i] != null)
                previews[i].Rebind();
        }
        foreach (PlayerControl p in players)
        {
            p.ResetMenuStep();
            lastVertical[p.playerNumber - 1] = Vertical(p);
        }
        Refresh();
    }

    private void HideAll()
    {
        step = Step.None;
        characterPanel.SetActive(false);
        cosmeticPanel.SetActive(false);
        mapPanel.SetActive(false);
        if (previewCamera != null)
            previewCamera.enabled = false;
    }

    private void Update()
    {
        if (step == Step.None || Time.frameCount == openedFrame)
            return;

        AnimateMapCards();

        // Keep UI selection empty so Enter (P2's interact) doesn't click a button.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Back();
            return;
        }

        if (step == Step.Map)
        {
            foreach (PlayerControl p in players)
                MapInput(p);
        }
        else
        {
            foreach (PlayerControl p in players)
                PlayerInput(p, p.playerNumber - 1);

            if (ready[0] && ready[1])
                Show(step == Step.Character ? Step.Cosmetics : Step.Map);
        }

        if (step != Step.None)
            Refresh();
    }

    private static int Vertical(PlayerControl p) => p.IsMoveUpHeld() ? -1 : p.IsMoveDownHeld() ? 1 : 0;

    private int VerticalPressed(PlayerControl p, int i)
    {
        int v = Vertical(p);
        int pressed = v != lastVertical[i] ? v : 0;
        lastVertical[i] = v;
        return pressed;
    }

    private void PlayerInput(PlayerControl p, int i)
    {
        int horizontal = p.GetMenuStep();
        int vertical = VerticalPressed(p, i);

        if (p.IsDropItemPressed())
        {
            if (ready[i])
            {
                ready[i] = false;
                AudioManager.Instance?.PlayNopeSFX();
            }
            else
                Back();
            return;
        }

        if (ready[i])
            return;

        if (step == Step.Character)
        {
            if (horizontal != 0)
                CycleCharacter(i, horizontal);
            if (p.IsPrimaryActionPressed())
                SetReady(i);
            return;
        }

        if (vertical != 0)
        {
            row[i] = (row[i] + vertical + ReadyRow + 1) % (ReadyRow + 1);
            AudioManager.Instance?.PlayChalkHoverSFX();
        }

        if (horizontal != 0 && row[i] < Slots.Length)
            CycleCosmetic(i, Slots[row[i]], horizontal);

        if (p.IsPrimaryActionPressed())
        {
            if (row[i] == RandomizeRow) Randomize(i);
            else if (row[i] == ResetRow) ResetCosmetics(i);
            else SetReady(i);
        }
    }

    private void MapInput(PlayerControl p)
    {
        int count = maps.Length + 1; // the last card is Random, or the Hard Mode switch in Story
        int horizontal = p.GetMenuStep();
        int vertical = VerticalPressed(p, p.playerNumber - 1);
        int before = mapIndex;
        if (mapIndex == BackCard)
        {
            if (horizontal != 0 || vertical > 0)
                mapIndex = 0;
        }
        else
        {
            if (horizontal != 0)
                mapIndex = (mapIndex + horizontal + count) % count;
            if (vertical < 0 && mapIndex < mapColumns)
                mapIndex = BackCard; // up from the top row reaches the Back arrow
            else if (vertical != 0)
                mapIndex = Mathf.Clamp(mapIndex + vertical * mapColumns, 0, count - 1);
        }
        if (mapIndex != before)
            AudioManager.Instance?.PlayChalkHoverSFX();

        if (p.IsDropItemPressed())
            Back();
        else if (p.IsPrimaryActionPressed())
        {
            if (mapIndex == BackCard) Back();
            else Finish();
        }
    }

    // Mouse click on a map card.
    public void PickMap(int index)
    {
        mapIndex = index;
        Finish();
    }

    public void Back()
    {
        switch (step)
        {
            case Step.Character:
                HideAll();
                onBack?.Invoke();
                break;
            case Step.Cosmetics: Show(Step.Character); break;
            case Step.Map: Show(Step.Cosmetics); break;
        }
    }

    private int ChapterOf(int card) => card < maps.Length ? StoryMode.IndexOfLayout(maps[card].layoutName) : -1;

    private bool CardLocked(int card)
    {
        if (card >= maps.Length)
            return StoryMode.IsActive && !StoryMode.HardUnlocked; // Hard Mode switch (Random is always open)
        return StoryMode.IsActive ? !StoryMode.IsUnlocked(ChapterOf(card)) : !StoryMode.IsMapOpen(maps[card].layoutName);
    }

    // Chef and outfit are saved per player by asset name, so they come back next launch.
    private static string ChefKey(int i) => "Chef_P" + (i + 1);
    private static string OutfitKey(int i) => "Outfit_P" + (i + 1);

    private void SaveChoice(int i)
    {
        GameSession.PlayerChoice choice = GameSession.Players[i];
        PlayerPrefs.SetString(ChefKey(i), choice.character != null ? choice.character.name : "");
        PlayerPrefs.SetString(OutfitKey(i), string.Join(",", choice.cosmetics.Values.Where(c => c != null).Select(c => c.name)));
    }

    private void LoadChoice(int i)
    {
        GameSession.PlayerChoice choice = GameSession.Players[i];
        string chef = PlayerPrefs.GetString(ChefKey(i), "");
        choice.character = characters.FirstOrDefault(c => c != null && c.name == chef) ?? characters[i % characters.Length];

        choice.cosmetics.Clear();
        foreach (string item in PlayerPrefs.GetString(OutfitKey(i), "").Split(','))
        {
            CosmeticDefinition cosmetic = cosmetics.FirstOrDefault(c => c != null && c.name == item);
            if (cosmetic != null) // unknown names (removed items) are skipped; locked ones are dropped just below
                choice.cosmetics[cosmetic.slot] = cosmetic;
        }
    }

    private void Finish()
    {
        if (CardLocked(mapIndex))
        {
            AudioManager.Instance?.PlayChapterLockedSFX();
            if (Time.unscaledTime >= nextLockShake) // one shake at a time, or the card drifts from its spot
            {
                nextLockShake = Time.unscaledTime + 0.32f;
                StartCoroutine(VisualFx.Shake((RectTransform)mapCards[mapIndex].transform, 14f, 0.3f));
            }
            return;
        }

        if (StoryMode.IsActive && mapIndex >= maps.Length)
        {
            StoryMode.HardSelected = !StoryMode.HardSelected;
            AudioManager.Instance?.PlayChapterUnlockSFX();
            StartCoroutine(VisualFx.Pop(mapCards[mapIndex].transform, 1.25f, 0.2f, mapCards[mapIndex].transform.localScale));
            return;
        }

        if (StoryMode.IsActive)
            StoryMode.CurrentIndex = ChapterOf(mapIndex);

        GameSession.Map = mapIndex < maps.Length ? maps[mapIndex] : null;
        MapSelector.Instance?.Choose(GameSession.Map);
        SaveChoice(0);
        SaveChoice(1);
        PlayerPrefs.Save();
        Achievements.OnMatchStart(GameSession.Players);

        foreach (PlayerControl p in players)
            p.GetComponent<ChefVisual>()?.ApplyFromSession();

        HideAll();
        onDone?.Invoke();
    }

    private void CycleCharacter(int i, int dir)
    {
        GameSession.PlayerChoice choice = GameSession.Players[i];
        int index = Array.IndexOf(characters, choice.character);
        choice.character = characters[(index + dir + characters.Length) % characters.Length];
        RebuildPreview(i);
        Bounce(i, 0.55f);
        StartCoroutine(VisualFx.Pop(chefNameTexts[i].transform, 1.25f, 0.2f));
    }

    private List<CosmeticDefinition> Options(CosmeticSlot slot)
    {
        var list = new List<CosmeticDefinition> { null };
        list.AddRange(cosmetics.Where(c => c.slot == slot && StoryMode.IsCosmeticUnlocked(c)));
        return list;
    }

    private void CycleCosmetic(int i, CosmeticSlot slot, int dir)
    {
        var worn = GameSession.Players[i].cosmetics;
        List<CosmeticDefinition> options = Options(slot);
        worn.TryGetValue(slot, out CosmeticDefinition current);
        int index = (options.IndexOf(current) + dir + options.Count) % options.Count;
        Equip(i, slot, options[index]);
        ApplyPreview(i);
        Bounce(i, 0.85f);
    }

    // Equipping an item removes anything it conflicts with.
    private static void Equip(int i, CosmeticSlot slot, CosmeticDefinition item)
    {
        var worn = GameSession.Players[i].cosmetics;
        if (item == null)
        {
            worn.Remove(slot);
            return;
        }

        foreach (var pair in worn.ToList())
            if (pair.Key != slot && item.ConflictsWith(pair.Value))
                worn.Remove(pair.Key);
        worn[slot] = item;
    }

    private void Randomize(int i)
    {
        GameSession.Players[i].cosmetics.Clear();
        foreach (CosmeticSlot slot in Slots)
        {
            List<CosmeticDefinition> options = Options(slot);
            Equip(i, slot, options[UnityEngine.Random.Range(0, options.Count)]);
        }
        ApplyPreview(i);
        Bounce(i, 0.6f);
        AudioManager.Instance?.PlayPadSFX();
    }

    private void ResetCosmetics(int i)
    {
        GameSession.Players[i].cosmetics.Clear();
        ApplyPreview(i);
        Bounce(i, 0.85f);
    }

    // The cards sit in a fixed grid. A part-filled last row is centred, except in Story where it stays
    // left-aligned under the top row so the chapter ticket fits beside it instead of covering it.
    private void LayoutLastMapRow()
    {
        int count = maps.Length + 1; // + Random / Hard card
        if (mapCards == null || mapCards.Length < 2 || count > mapCards.Length)
            return;

        int first = (count - 1) / mapColumns * mapColumns;
        int inRow = count - first;
        float x0 = mapCards[0].rectTransform.anchoredPosition.x;
        float step = mapCards[1].rectTransform.anchoredPosition.x - x0;
        for (int c = first; c < count; c++)
        {
            RectTransform r = mapCards[c].rectTransform;
            float x = StoryMode.IsActive ? x0 + (c - first) * step : (c - first - (inRow - 1) / 2f) * step;
            r.anchoredPosition = new Vector2(x, r.anchoredPosition.y);
        }

        if (StoryMode.IsActive && storyTicket != null)
        {
            // Ticket's left edge sits just right of the last card's frame.
            var t = (RectTransform)storyTicket.transform;
            float cardRight = x0 + (inRow - 1) * step + mapCards[0].rectTransform.sizeDelta.x / 2f + 40f;
            t.anchoredPosition = new Vector2(cardRight + t.sizeDelta.x / 2f, t.anchoredPosition.y);
        }
    }

    private void SetReady(int i)
    {
        ready[i] = true;
        // Squash-pop in place (growing clipped the Player label) and a little celebration.
        if (previewPivots[i] != null)
            StartCoroutine(VisualFx.Pop(previewPivots[i], 0.85f, 0.3f, pivotScales[i]));
        if (previews[i] != null)
            previews[i].SetTrigger("Emote" + UnityEngine.Random.Range(1, 5));
        AudioManager.Instance?.PlayDoneInteractingSFX();
    }

    // The chef preview pops back to size: on a swap, a new outfit, or readying up.
    private void Bounce(int i, float from)
    {
        if (previewPivots[i] == null)
            return;
        StartCoroutine(VisualFx.Pop(previewPivots[i], from, 0.25f, pivotScales[i]));
        if (from < 1f)
            AudioManager.Instance?.PlayChalkHoverSFX();
    }

    private void RebuildPreview(int i)
    {
        if (previews[i] != null)
            Destroy(previews[i].gameObject);

        GameSession.PlayerChoice choice = GameSession.Players[i];
        previews[i] = ChefVisual.Spawn(choice.character, choice.cosmetics.Values, previewPivots[i]);
        previews[i].updateMode = AnimatorUpdateMode.UnscaledTime;
    }

    private void ApplyPreview(int i)
    {
        if (previews[i] != null)
            previews[i].GetComponent<CosmeticApplier>().Apply(GameSession.Players[i].cosmetics.Values);
    }

    private string KeyName(PlayerControl p, bool interact)
    {
        if (p.UsesJoystick)
            return interact ? "A" : "X";
        return KeybindManager.FormatKey(p, interact ? p.PrimaryAction : p.DropItem);
    }

    private string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    private void Refresh()
    {
        foreach (PlayerControl p in players)
        {
            int i = p.playerNumber - 1;
            string status = ready[i]
                ? $"<color=#2F9E44><b>READY!</b></color>  ({KeyName(p, false)} to cancel)"
                : $"{KeyName(p, true)} = Ready   {KeyName(p, false)} = Back";

            if (step == Step.Character)
            {
                string chef = GameSession.Players[i].character.displayName;
                // Locked in: green, and no arrows since it can't change until cancelled.
                chefNameTexts[i].text = ready[i] ? $"<color=#2F9E44>{chef}</color>" : $"< {chef} >";
                characterStatusTexts[i].text = status;
            }
            else if (step == Step.Cosmetics)
            {
                cosmeticListTexts[i].text = CosmeticList(i);
                cosmeticStatusTexts[i].text = status;
            }
        }

        if (step == Step.Map)
        {
            for (int c = 0; c < mapCards.Length; c++)
            {
                bool exists = c <= maps.Length;
                mapCards[c].gameObject.SetActive(exists);
                if (!exists)
                {
                    if (mapGlows != null && c < mapGlows.Length && mapGlows[c] != null)
                        mapGlows[c].color = Color.clear;
                    continue;
                }

                MapDefinition map = c < maps.Length ? maps[c] : null;
                mapCards[c].sprite = map != null ? map.preview
                    : StoryMode.IsActive && hardCardSprite != null ? hardCardSprite : randomPreview;
                bool picture = mapCards[c].sprite != null;
                Transform question = mapCards[c].transform.Find("Question");
                if (question != null)
                    question.gameObject.SetActive(map == null && !StoryMode.IsActive);
                bool selected = c == mapIndex;
                // A yellow tint would muddy the picture, so picture cards dim when not selected instead.
                mapCards[c].color = picture ? (selected ? Color.white : dimmedPictureColor) : selected ? highlightColor : cardColor;
                if (map == null && StoryMode.IsActive) // the flames light up when Hard is on
                    mapCards[c].color = StoryMode.HardSelected && StoryMode.HardUnlocked ? Color.white : dimmedPictureColor;
                mapCardLabels[c].text = map != null ? map.displayName
                    : !StoryMode.IsActive ? "Random"
                    : StoryMode.HardSelected && StoryMode.HardUnlocked ? "Hard: On" : "Hard: Off";
                ShowBestStars(mapCards[c].transform.Find("Best Stars"), map);

                bool locked = CardLocked(c);
                if (locked)
                {
                    mapCards[c].color = lockedPictureColor;
                    Transform stars = mapCards[c].transform.Find("Best Stars");
                    if (stars != null)
                        stars.gameObject.SetActive(false);
                }
                CardLock(c).gameObject.SetActive(locked);
            }
            string p1 = KeyName(players[0], true), p2 = players.Length > 1 ? KeyName(players[1], true) : p1;
            bool hardCard = StoryMode.IsActive && mapIndex >= maps.Length;
            mapStatusText.text = mapIndex == BackCard ? $"{p1} / {p2} to go back"
                : hardCard
                ? (CardLocked(mapIndex) ? "Finish the story to unlock Hard Mode" : $"{p1} / {p2} to switch Hard Mode")
                : !CardLocked(mapIndex) ? $"Move to browse, {p1} / {p2} to start"
                : StoryMode.IsActive ? "Clear the chapter before this one to unlock it"
                : $"Clear Chapter {ChapterOf(mapIndex) + 1} in Story Mode to unlock";
            if (mapTitleText != null)
                mapTitleText.text = !StoryMode.IsActive ? "Choose a Map"
                    : StoryMode.HardSelected && StoryMode.HardUnlocked ? "Story Mode: Hard" : "Story Mode";
            RefreshStoryTicket();
        }
    }

    private Image[] cardLocks;
    private float nextLockShake;
    public Sprite hardCardSprite;

    private Image CardLock(int c)
    {
        cardLocks ??= new Image[mapCards.Length];
        if (cardLocks[c] != null)
            return cardLocks[c];

        var go = new GameObject("Lock", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(mapCards[c].transform, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(110f, 110f);
        Image img = go.GetComponent<Image>();
        img.sprite = lockSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return cardLocks[c] = img;
    }

    private void RefreshStoryTicket()
    {
        if (storyTicket == null || mapIndex == BackCard) // keep the last ticket while on Back
            return;

        int chapter = StoryMode.IsActive ? ChapterOf(mapIndex) : -1;
        storyTicket.SetActive(StoryMode.IsActive);
        if (chapter >= 0)
            FillTicket(storyTicket.transform, chapter);
        else if (StoryMode.IsActive)
            FillHardTicket(storyTicket.transform);
    }

    private static void FillHardTicket(Transform ticket)
    {
        ticket.Find("Hard Stamp").gameObject.SetActive(true);
        ticket.Find("Title").GetComponent<TMP_Text>().text = "Hard Mode";
        ticket.Find("Goal").GetComponent<TMP_Text>().text = $"Hard stars: {StoryMode.TotalHardStars}/{StoryMode.MaxHardStars}";
        ticket.Find("Challenge").GetComponent<TMP_Text>().text = "";
        string[] rules = { "Bigger money goals", "Less order patience", "Fewer power-ups" };
        for (int i = 0; ticket.Find("Meal " + i) != null; i++)
        {
            TMP_Text label = ticket.Find("Meal " + i).GetComponent<TMP_Text>();
            label.gameObject.SetActive(i < rules.Length);
            if (i < rules.Length)
            {
                label.text = rules[i];
                label.transform.Find("New").gameObject.SetActive(false);
            }
        }
    }

    private void FillTicket(Transform ticket, int chapter)
    {
        StoryMode.Chapter info = StoryMode.Chapters[chapter];
        bool open = StoryMode.IsUnlocked(chapter);
        bool hard = StoryMode.HardSelected && StoryMode.HardUnlocked;
        ticket.Find("Hard Stamp").gameObject.SetActive(hard);
        ticket.Find("Title").GetComponent<TMP_Text>().text = (hard ? "Hard " : "Chapter ") + $"{chapter + 1}: {info.title}";
        ticket.Find("Goal").GetComponent<TMP_Text>().text = $"Earn ${StoryMode.GoalFor(chapter, hard):0} in {OrderUIManager.Clock(info.seconds)}";
        ticket.Find("Challenge").GetComponent<TMP_Text>().text = StoryMode.HasBonus(chapter)
            ? $"<color=#1F8A38>Bonus done: {info.challenge}</color>"
            : $"<color=#2748C9>Bonus: {info.challenge}</color>";

        OrderItemType[] fresh = StoryMode.NewMeals(chapter);
        for (int i = 0; ticket.Find("Meal " + i) != null; i++)
        {
            TMP_Text label = ticket.Find("Meal " + i).GetComponent<TMP_Text>();
            bool used = i < info.menu.Length;
            label.gameObject.SetActive(used);
            if (!used)
                continue;

            label.text = open ? new OrderItem(info.menu[i]).GetDisplayName() : "? ? ?"; // meals stay secret until unlocked
            var stamp = (RectTransform)label.transform.Find("New");
            stamp.gameObject.SetActive(open && !hard && Array.IndexOf(fresh, info.menu[i]) >= 0);
            stamp.anchoredPosition = new Vector2(label.GetPreferredValues(label.text).x - label.rectTransform.rect.width / 2f + 52f, 2f);
        }
    }

    public void PlayChapterIntro()
    {
        if (storyTicket != null)
            StartCoroutine(ChapterIntro());
    }

    // The chapter's ticket slides up during the 3-2-1, so both players see the goal and menu.
    private System.Collections.IEnumerator ChapterIntro()
    {
        var card = (RectTransform)Instantiate(storyTicket, mapPanel.transform.parent).transform;
        card.name = "Chapter Intro";
        card.SetSiblingIndex(mapPanel.transform.GetSiblingIndex());
        card.localRotation = Quaternion.Euler(0f, 0f, -2f);
        card.gameObject.SetActive(true);
        FillTicket(card, StoryMode.CurrentIndex);

        // Panels are laid out at 1080p and scaled down inside the canvas, so the ticket follows that scale.
        float scale = mapPanel.transform.localScale.y;
        card.localScale = mapPanel.transform.localScale;
        float hidden = -860f * scale, shown = -335f * scale;
        const float slide = 0.35f, hold = 2.2f;
        // Unscaled, so pausing during the countdown can't leave the ticket stuck on screen.
        for (float t = 0f; t < slide; t += Time.unscaledDeltaTime)
        {
            card.anchoredPosition = new Vector2(0f, Mathf.Lerp(hidden, shown, 1f - Mathf.Pow(1f - t / slide, 3f)));
            yield return null;
        }
        card.anchoredPosition = new Vector2(0f, shown);

        yield return new WaitForSecondsRealtime(hold);

        for (float t = 0f; t < slide; t += Time.unscaledDeltaTime)
        {
            float k = t / slide;
            card.anchoredPosition = new Vector2(0f, Mathf.Lerp(shown, hidden, k * k));
            yield return null;
        }
        Destroy(card.gameObject);
    }

    [Tooltip("Hand-drawn highlighter frame behind the selected map card and its label")]
    public Sprite mapSelectFrame;

    // The selected card grows slightly and sits on a highlighter swatch, like the mode buttons.
    private void AnimateMapCards()
    {
        if (step != Step.Map || mapCards == null)
            return;

        float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);

        Button back = Array.Find(backButtons, b => b != null && b.transform.parent == mapPanel.transform);
        if (back != null)
        {
            bool on = mapIndex == BackCard;
            float target = on ? 1.3f + 0.05f * pulse : 1f;
            back.transform.localScale = Vector3.Lerp(back.transform.localScale, Vector3.one * target, k);
            if (back.image != null)
                back.image.color = on ? highlightColor : Color.white;
        }

        for (int c = 0; c < mapCards.Length; c++)
        {
            if (mapCards[c] == null || !mapCards[c].gameObject.activeSelf)
                continue;

            bool selected = c == mapIndex;
            Transform t = mapCards[c].transform;
            float target = selected ? 1.05f + 0.01f * pulse : 0.95f;
            t.localScale = Vector3.Lerp(t.localScale, Vector3.one * target, k);

            Image glow = MapGlow(c);
            glow.color = new Color(1f, 1f, 1f, Mathf.Lerp(glow.color.a, selected ? 1f : 0f, k));

            // The frame sits behind the card (sibling just before it) and wraps the picture and label.
            RectTransform g = glow.rectTransform, card = (RectTransform)t;
            g.anchorMin = card.anchorMin; g.anchorMax = card.anchorMax; g.pivot = card.pivot;
            g.anchoredPosition = card.anchoredPosition + Vector2.down * (29f * t.localScale.y);
            g.sizeDelta = new Vector2(card.sizeDelta.x + 44f, 227f);
            g.localScale = t.localScale;
            if (g.GetSiblingIndex() != t.GetSiblingIndex() - 1)
                g.SetSiblingIndex(t.GetSiblingIndex());
        }
    }

    private Image[] mapGlows;

    private Image MapGlow(int c)
    {
        if (mapGlows == null || mapGlows.Length != mapCards.Length)
            mapGlows = new Image[mapCards.Length];
        if (mapGlows[c] != null)
            return mapGlows[c];

        var go = new GameObject("Map Frame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        go.transform.SetParent(mapCards[c].transform.parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = mapSelectFrame;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        return mapGlows[c] = img;
    }

    // Best rating on this map for the chosen mode; Versus and Random have none.
    private void ShowBestStars(Transform stars, MapDefinition map)
    {
        if (stars == null)
            return;
        OrderManager.GameMode mode = GameModeSelector.Instance != null ? GameModeSelector.Instance.PendingMode : OrderManager.GameMode.TIME;
        bool show = map != null && mode != OrderManager.GameMode.VERSUS;
        stars.gameObject.SetActive(show);
        if (!show)
            return;
        int chapter = StoryMode.IndexOfLayout(map.layoutName);
        int earned = StoryMode.IsHard ? StoryMode.GetHardStars(chapter)
            : StoryMode.IsActive ? StoryMode.GetStars(chapter)
            : ScoreManager.GetBestStars(mode, map.layoutName);
        for (int i = 0; i < stars.childCount; i++)
            if (stars.GetChild(i).TryGetComponent(out Image star))
                star.color = i < earned ? bestStarOnColor : bestStarOffColor;
    }

    private string CosmeticList(int i)
    {
        var worn = GameSession.Players[i].cosmetics;
        var sb = new System.Text.StringBuilder();
        for (int r = 0; r <= ReadyRow; r++)
        {
            string line;
            if (r < Slots.Length)
            {
                worn.TryGetValue(Slots[r], out CosmeticDefinition item);
                line = $"{Slots[r]}:  < {(item != null ? item.displayName : "None")} >";
            }
            else
            {
                line = r == RandomizeRow ? "Randomize" : r == ResetRow ? "<color=#D6336C>Reset</color>" : "<color=#2F9E44>Ready</color>";
            }

            sb.AppendLine(r == row[i] && !ready[i] ? $"<mark=#{Hex(highlightColor)}99>> {line}</mark>" : line);
        }
        sb.Append("<size=72%><color=#2748C9>" + StoryMode.NextRewardShort + "</color></size>");
        return sb.ToString();
    }
}
