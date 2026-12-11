using System;
using System.Linq;
using UnityEngine;

// The 2-player campaign: Time matches with a fixed map, menu and goal. Static, so it survives the scene reload used by Retry.
public static class StoryMode
{
    public class Chapter
    {
        public string title;
        public string layoutName;
        public float goal;
        public float seconds;
        public OrderItemType[] menu;
        public string challenge;
        public Func<OrderManager.RoundStats, bool> passed;
        public Func<OrderManager.RoundStats, string> progress;
        [Tooltip("True when the bonus starts met and can be lost (the \"miss no orders\" kind)")]
        public bool canFail;
    }

    // Cosmetics earned with story stars (chapter stars + bonus stars). Everything else is free from the start.
    public static readonly (string asset, string name, int stars)[] Rewards =
    {
        ("Hat_Hat_PartyHat", "Party Hat", 3),
        ("Glasses_Glasses_Star", "Star Glasses", 6),
        ("Hat_Hat_Propeller", "Propeller Hat", 9),
        ("Hat_Hat_BurgerHelmet", "Burger Helmet", 12),
        ("Accessory_Acc_Cape", "Cape", 15),
        ("Top_Top_BurgerCostume", "Burger Costume", 18),
        ("Accessory_Acc_Jetpack", "Jetpack", 21),
        ("Hat_Hat_SaturnRing", "Saturn Ring", 24)
    };

    // Money / goal needed for 2 and 3 stars (reaching the goal = 1 star).
    public const float TwoStarRatio = 1.35f;
    public const float ThreeStarRatio = 1.7f;

    // ponytail: goals = old distance-based estimates x2.8, after a solo player cleared chapter 1 (solo ~$120, duo ~1.7x).
    // Aim: a good solo run falls just short of 1 star. Tune per chapter once real 2-player scores come in.
    // Chapters 3-6 then got x1.1 for VIP/Hasty customers (~+16% pay if all served, minus missed Hasty orders).
    // Every story run logs "[Story tuning]" to the console / Player.log: use those lines to retune.
    public static readonly Chapter[] Chapters =
    {
        new Chapter { title = "Grand Opening", layoutName = "Main", goal = 140f, seconds = 120f,
            menu = new[] { OrderItemType.Soda, OrderItemType.FriedChicken },
            challenge = "Serve 15 orders", passed = s => s.served >= 15, progress = s => $"{s.served}/15 orders" },
        new Chapter { title = "Side Orders", layoutName = "SplitIslands", goal = 170f, seconds = 150f,
            menu = new[] { OrderItemType.Soda, OrderItemType.IceTea, OrderItemType.FriedChicken, OrderItemType.Fries, OrderItemType.OnionRings },
            challenge = "Miss no orders", passed = s => s.missed == 0, canFail = true, progress = s => $"{s.missed} missed" },
        new Chapter { title = "Morning Rush", layoutName = "BridgeIslands", goal = 215f, seconds = 150f,
            menu = new[] { OrderItemType.StrawberryIceCream, OrderItemType.OrangeJuice, OrderItemType.Coffee, OrderItemType.Fries }, // long names first: the ticket's left column has room for a NEW stamp
            challenge = "Reach a x1.5 combo", passed = s => s.bestCombo >= 1.5f, progress = s => $"combo x{Mathf.Max(1f, s.bestCombo):0.##}/x1.5" },
        new Chapter { title = "Orbital Sweets", layoutName = "RingStation", goal = 265f, seconds = 180f,
            menu = new[] { OrderItemType.ShrimpTempura, OrderItemType.BubblegumIceCream, OrderItemType.MangoIceCream, OrderItemType.Coffee, OrderItemType.FriedChicken },
            challenge = "Earn $10 in tips", passed = s => s.tips >= 10f, progress = s => $"${s.tips:0.##}/$10 tips" },
        new Chapter { title = "Lunch in Transit", layoutName = "ShuttleHop", goal = 290f, seconds = 270f,
            menu = new[] { OrderItemType.ChocolateDonut, OrderItemType.StrawberryDonut, OrderItemType.Meatballs, OrderItemType.Burger, OrderItemType.OrangeJuice },
            challenge = "Miss at most 1 order", passed = s => s.missed <= 1, canFail = true, progress = s => $"{s.missed}/1 missed" },
        new Chapter { title = "The Big Bang Special", layoutName = "AsteroidDiner", goal = 520f, seconds = 270f,
            menu = new[] { OrderItemType.GalaxyDonut, OrderItemType.Sandwich, OrderItemType.ChiliDog, OrderItemType.Burger, OrderItemType.ShrimpTempura },
            challenge = "Reach a x2 combo", passed = s => s.bestCombo >= 2f, progress = s => $"combo x{Mathf.Max(1f, s.bestCombo):0.##}/x2" }
    };

    private const string UnlockedKey = "Story_Unlocked";

    public static int CurrentIndex = -1;
    public static bool IsActive => CurrentIndex >= 0;
    public static Chapter Current => IsActive ? Chapters[CurrentIndex] : null;
    public static bool HasNext => IsActive && CurrentIndex + 1 < Chapters.Length;

    public static int UnlockedCount => Mathf.Clamp(PlayerPrefs.GetInt(UnlockedKey, 1), 1, Chapters.Length);
    public static bool IsUnlocked(int chapter) => chapter >= 0 && chapter < UnlockedCount;
    public static int GetStars(int chapter) => PlayerPrefs.GetInt("Story_Stars_" + chapter, 0);
    public static int IndexOfLayout(string layoutName) => Array.FindIndex(Chapters, c => c.layoutName == layoutName);

    // Time, Speed and Versus: a map opens once its chapter is cleared. The first map is always open.
    public static bool IsMapOpen(string layoutName)
    {
        int chapter = IndexOfLayout(layoutName);
        return chapter <= 0 || GetStars(chapter) > 0;
    }

    public static bool HasBonus(int chapter) => PlayerPrefs.GetInt("Story_Bonus_" + chapter, 0) == 1;
    public static int TotalStars => Enumerable.Range(0, Chapters.Length).Sum(c => GetStars(c) + (HasBonus(c) ? 1 : 0));
    public static int MaxStars => Chapters.Length * 4;

    // Hard Mode: replay any chapter after finishing the story. Its stars are tracked separately.
    public const float HardGoalRatio = 1.35f;
    public const float HardPatience = 0.75f;
    public const float HardPowerUpInterval = 2f;

    public static bool HardSelected;
    public static bool HardUnlocked => GetStars(Chapters.Length - 1) > 0;
    public static bool IsHard => IsActive && HardSelected && HardUnlocked;
    public static int GetHardStars(int chapter) => PlayerPrefs.GetInt("Story_HardStars_" + chapter, 0);
    public static int TotalHardStars => Enumerable.Range(0, Chapters.Length).Sum(GetHardStars);
    public static int MaxHardStars => Chapters.Length * 3;
    public static float GoalFor(int chapter, bool hard) =>
        hard ? Mathf.Ceil(Chapters[chapter].goal * HardGoalRatio / 5f) * 5f : Chapters[chapter].goal;

    // Clearing every chapter on Hard earns the Crown (outside the star rewards).
    public const string HardReward = "Hat_Hat_Crown";
    public const string HardRewardName = "Crown";
    public static int HardClears => Enumerable.Range(0, Chapters.Length).Count(c => GetHardStars(c) > 0);
    public static bool HardCleared => HardClears == Chapters.Length;
    private static bool CrownIsNext => Array.FindIndex(Rewards, r => r.stars > TotalStars) < 0 && !HardCleared;

    // 0..1 towards the next reward's track: stars, or Hard chapters once only the Crown is left.
    public static float NextRewardProgress =>
        CrownIsNext ? HardClears / (float)Chapters.Length : TotalStars / (float)MaxStars;

    public static bool IsCosmeticUnlocked(CosmeticDefinition item)
    {
        if (item.name == HardReward)
            return HardCleared;
        int reward = Array.FindIndex(Rewards, r => r.asset == item.name);
        return reward < 0 || TotalStars >= Rewards[reward].stars;
    }

    public static string NextRewardText
    {
        get
        {
            int total = TotalStars;
            int next = Array.FindIndex(Rewards, r => r.stars > total);
            return next >= 0 ? $"Next reward: {Rewards[next].name} at {Rewards[next].stars} stars ({total}/{MaxStars})"
                : !HardCleared ? $"Next reward: {HardRewardName} for clearing every Hard chapter ({HardClears}/{Chapters.Length} cleared)"
                : $"All rewards unlocked ({total}/{MaxStars} stars)";
        }
    }

    // Fits the Dress Up column.
    public static string NextRewardShort
    {
        get
        {
            int total = TotalStars;
            int next = Array.FindIndex(Rewards, r => r.stars > total);
            return next >= 0 ? $"Next: {Rewards[next].name} at {Rewards[next].stars} stars"
                : !HardCleared ? $"Next: {HardRewardName} for clearing Hard"
                : "All rewards unlocked!";
        }
    }

    // An epilogue note earned by the last result (StoryScenePanel scene index), or -1.
    public static int PendingEpilogue { get; private set; } = -1;

    // What the last finished chapter earned, for the end screen.
    public static bool LastBonusEarned { get; private set; }
    public static string[] LastRewards { get; private set; } = Array.Empty<string>();
    public static bool OnMenu(OrderItemType meal) => !IsActive || Current.menu.Contains(meal);

    // Station pickers: the next option on today's menu, wrapping around.
    public static int NextOnMenu(OrderItemType[] options, int from, int step)
    {
        for (int i = 1; i <= options.Length; i++)
        {
            int index = ((from + step * i) % options.Length + options.Length) % options.Length;
            if (OnMenu(options[index]))
                return index;
        }
        return Mathf.Max(from, 0);
    }

    // Deals the whole menu before repeating, so every meal (especially new ones) actually comes up.
    private static readonly System.Collections.Generic.List<OrderItemType> mealBag = new System.Collections.Generic.List<OrderItemType>();

    public static OrderItemType RandomMeal()
    {
        if (mealBag.Count == 0)
            mealBag.AddRange(Current.menu);

        int pick = UnityEngine.Random.Range(0, mealBag.Count);
        OrderItemType meal = mealBag[pick];
        mealBag.RemoveAt(pick);
        return meal;
    }

    // A finished meal from this chapter's menu, for the Free Food power-up.
    public static KitchenItemData RandomFinishedMeal()
    {
        OrderItemType meal = Current.menu[UnityEngine.Random.Range(0, Current.menu.Length)];
        var food = new KitchenItemData();
        switch (meal)
        {
            case OrderItemType.Soda: food.Set(ItemType.Cup); food.cupHasSoda = true; break;
            case OrderItemType.IceTea: food.Set(ItemType.Cup); food.cupHasIceTea = true; break;
            case OrderItemType.OrangeJuice: food.Set(ItemType.Cup); food.cupHasOrangeJuice = true; break;
            case OrderItemType.Coffee: food.Set(ItemType.Cup); food.cupHasCoffee = true; break;
            case OrderItemType.StrawberryIceCream: food.Set(ItemType.StrawberryIceCream); break;
            case OrderItemType.BubblegumIceCream: food.Set(ItemType.BubblegumIceCream); break;
            case OrderItemType.MangoIceCream: food.Set(ItemType.MangoIceCream); break;
            default:
                food.Set(ItemType.Plate);
                food.plateHasBun = food.plateHasPatty = food.plateHasVeggie = meal == OrderItemType.Burger;
                food.plateHasBread = food.plateHasHam = meal == OrderItemType.Sandwich;
                food.plateHasChicken = meal == OrderItemType.FriedChicken;
                food.plateHasFries = meal == OrderItemType.Fries;
                food.plateHasDogBun = food.plateHasHotdog = food.plateHasChili = meal == OrderItemType.ChiliDog;
                food.plateHasShrimp = meal == OrderItemType.ShrimpTempura;
                food.plateHasOnionRings = meal == OrderItemType.OnionRings;
                food.plateHasMeatballs = meal == OrderItemType.Meatballs;
                food.plateHasDonut = meal is OrderItemType.ChocolateDonut or OrderItemType.StrawberryDonut or OrderItemType.GalaxyDonut;
                food.donutGlaze = meal == OrderItemType.ChocolateDonut ? DonutGlaze.Chocolate
                    : meal == OrderItemType.StrawberryDonut ? DonutGlaze.Strawberry
                    : meal == OrderItemType.GalaxyDonut ? DonutGlaze.Galaxy : DonutGlaze.None;
                break;
        }
        return food;
    }

    // Meals that appear for the first time in this chapter.
    public static OrderItemType[] NewMeals(int chapter) =>
        Chapters[chapter].menu.Where(m => !Chapters.Take(chapter).Any(c => c.menu.Contains(m))).ToArray();

    public static bool Stocks(ItemType ingredient) => !IsActive || Current.menu.Any(m => Ingredients(m).Contains(ingredient));

    private static ItemType[] Ingredients(OrderItemType meal) => meal switch
    {
        OrderItemType.Burger => new[] { ItemType.Bun, ItemType.PattyRaw, ItemType.VeggieRaw },
        OrderItemType.Sandwich => new[] { ItemType.Bread, ItemType.HamRaw },
        OrderItemType.FriedChicken => new[] { ItemType.ChickenRaw },
        OrderItemType.Fries => new[] { ItemType.FrozenFries },
        OrderItemType.ChiliDog => new[] { ItemType.DogBun, ItemType.HotDogRaw },
        OrderItemType.ShrimpTempura => new[] { ItemType.ShrimpRaw },
        OrderItemType.OnionRings => new[] { ItemType.OnionRingsRaw },
        OrderItemType.Meatballs => new[] { ItemType.MeatballsRaw },
        OrderItemType.ChocolateDonut or OrderItemType.StrawberryDonut or OrderItemType.GalaxyDonut => new[] { ItemType.DonutRaw },
        _ => Array.Empty<ItemType>() // drinks and ice cream come from their machines
    };

    // Story matches ignore the custom Match Rules so every chapter plays the same.
    public static void ApplyRules(OrderManager om)
    {
        if (!IsActive || om == null)
            return;

        mealBag.Clear();
        MatchRules.OrderTimeMultiplier = IsHard ? HardPatience : 1f;
        MatchRules.MoveSpeedMultiplier = 1f;
        MatchRules.UnlimitedStamina = false;
        MatchRules.PowerUpIntervalMultiplier = IsHard ? HardPowerUpInterval : 1f;
        om.timeModeDuration = Current.seconds;
        om.timeModeQuota = GoalFor(CurrentIndex, IsHard);
    }

    // Returns true when this win opened a new chapter.
    public static bool RecordResult(int stars, OrderManager.RoundStats stats)
    {
        LastBonusEarned = false;
        LastRewards = Array.Empty<string>();
        PendingEpilogue = -1;
        if (!IsActive || stars <= 0)
            return false;

        int before = TotalStars;
        bool hardBefore = HardCleared;
        string starKey = (IsHard ? "Story_HardStars_" : "Story_Stars_") + CurrentIndex;
        if (stars > PlayerPrefs.GetInt(starKey, 0))
            PlayerPrefs.SetInt(starKey, stars);

        LastBonusEarned = Current.passed(stats);
        if (LastBonusEarned)
            PlayerPrefs.SetInt("Story_Bonus_" + CurrentIndex, 1);

        int after = TotalStars;
        LastRewards = Rewards.Where(r => r.stars > before && r.stars <= after).Select(r => r.name).ToArray();

        if (!hardBefore && HardCleared)
        {
            LastRewards = LastRewards.Append(HardRewardName).ToArray();
            PendingEpilogue = StoryScenePanel.HardScene;
        }
        else if (before < MaxStars && after >= MaxStars)
        {
            PendingEpilogue = StoryScenePanel.PerfectScene;
        }

        bool opened = HasNext && UnlockedCount <= CurrentIndex + 1;
        if (opened)
            PlayerPrefs.SetInt(UnlockedKey, CurrentIndex + 2);
        PlayerPrefs.Save();
        return opened;
    }
}
