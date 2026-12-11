using System.Collections.Generic;
using UnityEngine;

public class IngredientBox : BaseStation, IInteractable
{
    [Header("Ingredient Selection")]
    public ItemType[] selectableIngredients = new ItemType[]
    {
        ItemType.Bun,
        ItemType.Bread,
        ItemType.VeggieRaw,
        ItemType.PattyRaw,
        ItemType.FrozenFries,
        ItemType.ChickenRaw,
        ItemType.HamRaw,
        ItemType.DogBun,
        ItemType.HotDogRaw,
        ItemType.ShrimpRaw,
        ItemType.DonutRaw,
        ItemType.OnionRingsRaw,
        ItemType.MeatballsRaw
    };

    [Header("Smart Suggestion")]
    public Color suggestionTextColor = new Color(0.05f, 0.5f, 0.1f);

    private static readonly (string name, ItemType[] items)[] Categories =
    {
        ("Breads", new[] { ItemType.Bun, ItemType.Bread, ItemType.DogBun }),
        ("Meats", new[] { ItemType.PattyRaw, ItemType.ChickenRaw, ItemType.HamRaw, ItemType.HotDogRaw, ItemType.ShrimpRaw, ItemType.MeatballsRaw }),
        ("Sweets", new[] { ItemType.DonutRaw }),
        ("Produce", new[] { ItemType.VeggieRaw, ItemType.FrozenFries, ItemType.OnionRingsRaw })
    };

    private PlayerControl currentPlayer;
    private bool isSelectingIngredient;
    private bool choosingCategory;
    private readonly List<(string name, List<ItemType> items)> groups = new List<(string, List<ItemType>)>();
    private int categoryIndex;
    private int itemIndex;
    private ItemType? suggestion;
    private Color normalTextColor = Color.black;

    public bool CanInteractWith(PlayerControl player)
    {
        if (player == null) return false;

        if (isSelectingIngredient && currentPlayer != player) return false;

        return player.heldItem.IsEmpty;
    }

    public void Interact(PlayerControl player)
    {
        if (player == null) return;
        if (isSelectingIngredient && currentPlayer != player) return;

        currentPlayer = player;

        if (!isSelectingIngredient)
            StartIngredientSelection();
        else if (choosingCategory)
            OpenCategory();
        else
            ConfirmIngredientSelection();
    }

    private void StartIngredientSelection()
    {
        BuildGroups();
        if (groups.Count == 0)
            return;

        isSelectingIngredient = true;
        currentPlayer.doMove = false;
        currentPlayer.ResetMenuStep();

        if (currentPlayer.emoteSelectionText != null)
            normalTextColor = currentPlayer.emoteSelectionText.color;

        suggestion = GameSettings.Hints ? FindSuggestion() : null;
        categoryIndex = Mathf.Max(0, groups.FindIndex(g => suggestion.HasValue && g.items.Contains(suggestion.Value)));
        choosingCategory = groups.Count > 1;
        if (!choosingCategory)
            OpenCategory();

        if (currentPlayer.emoteSelectionObject != null)
            currentPlayer.emoteSelectionObject.SetActive(true);

        UpdateIngredientSelectionText();
    }

    private void BuildGroups()
    {
        groups.Clear();
        foreach (var (name, items) in Categories)
        {
            var available = new List<ItemType>();
            foreach (ItemType item in items)
                if (Offers(item)) available.Add(item);

            if (available.Count > 0)
                groups.Add((name, available));
        }

        var other = new List<ItemType>();
        foreach (ItemType item in selectableIngredients)
            if (Offers(item) && !groups.Exists(g => g.items.Contains(item))) other.Add(item);
        if (other.Count > 0)
            groups.Add(("Other", other));
    }

    private void OpenCategory()
    {
        choosingCategory = false;
        itemIndex = suggestion.HasValue ? Mathf.Max(0, groups[categoryIndex].items.IndexOf(suggestion.Value)) : 0;
        currentPlayer.ResetMenuStep();
        UpdateIngredientSelectionText();
    }

    private void ConfirmIngredientSelection()
    {
        ItemType selectedType = groups[categoryIndex].items[itemIndex];
        currentPlayer.heldItem.Set(selectedType);
        currentPlayer.RefreshHeldItemDisplay();
        Show(currentPlayer, "Picked up " + currentPlayer.heldItem.GetDisplayName());
        AudioManager.Instance?.PlayGetIngredientFromBoxSFX();

        EndIngredientSelection();
    }

    private void EndIngredientSelection()
    {
        isSelectingIngredient = false;

        if (currentPlayer != null)
        {
            currentPlayer.doMove = true;
            currentPlayer.currentIngredientBox = null;

            if (currentPlayer.emoteSelectionObject != null)
                currentPlayer.emoteSelectionObject.SetActive(false);

            if (currentPlayer.emoteSelectionText != null)
            {
                currentPlayer.emoteSelectionText.text = string.Empty;
                currentPlayer.emoteSelectionText.color = normalTextColor;
            }
        }

        currentPlayer = null;
    }

    private void UpdateIngredientSelectionText()
    {
        if (currentPlayer == null || currentPlayer.emoteSelectionText == null)
            return;

        var group = groups[categoryIndex];
        bool suggested;
        string label;

        if (choosingCategory)
        {
            label = group.name;
            suggested = suggestion.HasValue && group.items.Contains(suggestion.Value);
        }
        else
        {
            ItemType item = group.items[itemIndex];
            label = GetIngredientDisplayName(item);
            suggested = suggestion.HasValue && suggestion.Value == item;
        }

        currentPlayer.emoteSelectionText.text = "< " + label + " >";
        currentPlayer.emoteSelectionText.color = suggested ? suggestionTextColor : normalTextColor;
    }

    private string GetIngredientDisplayName(ItemType type)
    {
        switch (type)
        {
            case ItemType.Bun: return "Bun";
            case ItemType.Bread: return "Bread";
            case ItemType.VeggieRaw: return "Veggie";
            case ItemType.PattyRaw: return "Raw Patty";
            case ItemType.FrozenFries: return "Frozen Fries";
            case ItemType.ChickenRaw: return "Raw Chicken";
            case ItemType.HamRaw: return "Ham & Cheese";
            case ItemType.DogBun: return "Dog Bun";
            case ItemType.HotDogRaw: return "Raw Hotdog";
            case ItemType.ShrimpRaw: return "Raw Shrimp";
            case ItemType.DonutRaw: return "Donut Dough";
            case ItemType.OnionRingsRaw: return "Raw Onion Rings";
            case ItemType.MeatballsRaw: return "Raw Meatballs";
            default: return type.ToString();
        }
    }

    public void HandleIngredientSelectionInput()
    {
        if (!isSelectingIngredient || currentPlayer == null)
            return;

        if (Vector3.Distance(transform.position, currentPlayer.transform.position) > 3f)
        {
            EndIngredientSelection();
            return;
        }

        if (currentPlayer.IsDropItemPressed())
        {
            if (!choosingCategory && groups.Count > 1)
            {
                choosingCategory = true;
                currentPlayer.ResetMenuStep();
                UpdateIngredientSelectionText();
            }
            else
            {
                EndIngredientSelection();
            }
            return;
        }

        int step = currentPlayer.GetMenuStep();
        if (step == 0)
            return;

        if (choosingCategory)
            categoryIndex = (categoryIndex + step + groups.Count) % groups.Count;
        else
            itemIndex = (itemIndex + step + groups[categoryIndex].items.Count) % groups[categoryIndex].items.Count;

        UpdateIngredientSelectionText();
    }

    // Walk orders VIP-first then by least time left. Each order claims box ingredients already in play
    // (held, on counters/stoves/fryers, dropped, or on a plate); the first one nobody has fetched yet is the suggestion.
    // So a burger suggests Bun, then Patty once a bun is out, then Veggie, then moves on to the next order.
    // ponytail: in-play items are shared across all orders/players, so a stray bun counts toward the top burger.
    private ItemType? FindSuggestion()
    {
        if (OrderManager.Instance == null || currentPlayer == null)
            return null;

        Dictionary<ItemType, int> inPlay = CountIngredientsInPlay();
        foreach (QueuedOrder order in OrderManager.Instance.OrdersByPriority(currentPlayer))
            foreach (ItemType need in Recipe(order.item.type))
            {
                if (inPlay.TryGetValue(need, out int n) && n > 0)
                    inPlay[need] = n - 1;
                else if (Offers(need))
                    return need;
            }

        return null;
    }

    private bool Offers(ItemType item) => System.Array.IndexOf(selectableIngredients, item) >= 0 && StoryMode.Stocks(item);

    private static Dictionary<ItemType, int> CountIngredientsInPlay()
    {
        var counts = new Dictionary<ItemType, int>();
        void Add(ItemType t) { if (t != ItemType.None) counts[t] = counts.TryGetValue(t, out int n) ? n + 1 : 1; }
        void AddItem(KitchenItemData d)
        {
            if (d == null) return;
            if (!d.IsPlate) { Add(AsBoxIngredient(d.type)); return; }
            if (d.plateHasBun) Add(ItemType.Bun);
            if (d.plateHasPatty) Add(ItemType.PattyRaw);
            if (d.plateHasVeggie) Add(ItemType.VeggieRaw);
            if (d.plateHasBread) Add(ItemType.Bread);
            if (d.plateHasHam) Add(ItemType.HamRaw);
            if (d.plateHasFries) Add(ItemType.FrozenFries);
            if (d.plateHasChicken) Add(ItemType.ChickenRaw);
            if (d.plateHasDogBun) Add(ItemType.DogBun);
            if (d.plateHasHotdog) Add(ItemType.HotDogRaw);
            if (d.plateHasShrimp) Add(ItemType.ShrimpRaw);
            if (d.plateHasDonut) Add(ItemType.DonutRaw);
            if (d.plateHasOnionRings) Add(ItemType.OnionRingsRaw);
            if (d.plateHasMeatballs) Add(ItemType.MeatballsRaw);
        }

        foreach (var p in FindObjectsByType<PlayerControl>(FindObjectsSortMode.None)) AddItem(p.heldItem);
        foreach (var c in FindObjectsByType<CounterTop>(FindObjectsSortMode.None)) AddItem(c.storedItem);
        foreach (var s in FindObjectsByType<StoveCounter>(FindObjectsSortMode.None)) AddItem(s.storedItem);
        foreach (var s in FindObjectsByType<StorageStation>(FindObjectsSortMode.None)) AddItem(s.storedItem);
        foreach (var d in FindObjectsByType<DroppedItem>(FindObjectsSortMode.None)) AddItem(d.item);
        return counts;
    }

    // Cooked items count as the raw ingredient they came from.
    private static ItemType AsBoxIngredient(ItemType t) => t switch
    {
        ItemType.PattyCooked => ItemType.PattyRaw,
        ItemType.FriesCooked => ItemType.FrozenFries,
        ItemType.ChickenCooked => ItemType.ChickenRaw,
        ItemType.HotDogCooked => ItemType.HotDogRaw,
        ItemType.ShrimpCooked => ItemType.ShrimpRaw,
        ItemType.DonutCooked => ItemType.DonutRaw,
        ItemType.OnionRingsCooked => ItemType.OnionRingsRaw,
        ItemType.MeatballsCooked => ItemType.MeatballsRaw,
        _ => t
    };

    // Box ingredients each dish needs, in the order they should be fetched.
    private static ItemType[] Recipe(OrderItemType dish) => dish switch
    {
        OrderItemType.Burger => new[] { ItemType.Bun, ItemType.PattyRaw, ItemType.VeggieRaw },
        OrderItemType.Sandwich => new[] { ItemType.Bread, ItemType.HamRaw },
        OrderItemType.ChiliDog => new[] { ItemType.DogBun, ItemType.HotDogRaw },
        OrderItemType.Fries => new[] { ItemType.FrozenFries },
        OrderItemType.FriedChicken => new[] { ItemType.ChickenRaw },
        OrderItemType.ShrimpTempura => new[] { ItemType.ShrimpRaw },
        OrderItemType.OnionRings => new[] { ItemType.OnionRingsRaw },
        OrderItemType.Meatballs => new[] { ItemType.MeatballsRaw },
        OrderItemType.ChocolateDonut or OrderItemType.StrawberryDonut or OrderItemType.GalaxyDonut => new[] { ItemType.DonutRaw },
        _ => System.Array.Empty<ItemType>()
    };

    private void LateUpdate()
    {
        if (!isSelectingIngredient || currentPlayer == null)
            return;

        if (currentPlayer.emoteSelectionObject == null)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Transform textTransform = currentPlayer.emoteSelectionObject.transform;

        Vector3 direction = cam.transform.position - textTransform.position;
        textTransform.rotation = Quaternion.LookRotation(direction);
        textTransform.Rotate(0f, 180f, 0f);
    }
}
