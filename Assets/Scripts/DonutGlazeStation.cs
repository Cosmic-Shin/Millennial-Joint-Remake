using UnityEngine;
using UnityEngine.UI;

// Bring a plate with a fried donut and press once: glazing starts right away with the flavour the
// most urgent donut order wants (shown in green). Left/right during the first moment swaps flavour.
public class DonutGlazeStation : BaseStation, IInteractable
{
    private static readonly DonutGlaze[] Glazes = { DonutGlaze.Chocolate, DonutGlaze.Strawberry, DonutGlaze.Galaxy };
    private static readonly OrderItemType[] GlazeOrders = { OrderItemType.ChocolateDonut, OrderItemType.StrawberryDonut, OrderItemType.GalaxyDonut };
    private static readonly Color[] GlazeColors = { new Color(0.55f, 0.32f, 0.18f), new Color(1f, 0.55f, 0.8f), new Color(0.6f, 0.4f, 1f) };

    [Header("Smart Suggestion")]
    public Color suggestionTextColor = new Color(0.05f, 0.5f, 0.1f);

    [Header("Glazing")]
    public float glazingTime = 2.5f;
    [Tooltip("Seconds after starting (or after each flavour change) that left/right can still swap the flavour")]
    public float pickWindow = 0.6f;
    public GameObject glazingUIPanel;
    public Image glazingUIImage;

    private PlayerControl currentPlayer;
    private bool isPicking;
    private bool isGlazing;
    private int selectedIndex;
    private int suggestedIndex = -1;
    private Color normalTextColor = Color.black;
    private float glazingTimer;
    private float pickTimer;

    private static bool HasPlainDonut(KitchenItemData item) =>
        item.IsPlate && item.plateHasDonut && item.donutGlaze == DonutGlaze.None;

    public bool CanInteractWith(PlayerControl player)
    {
        if (player == null) return false;

        if (currentPlayer != null)
            return currentPlayer == player;

        return HasPlainDonut(player.heldItem);
    }

    public void Interact(PlayerControl player)
    {
        if (player == null) return;
        if (currentPlayer != null && currentPlayer != player) return;

        if (isGlazing)
        {
            if (isPicking)
                ClosePicker(); // second press locks the flavour in
            else
                Show(player, $"Glazing... {glazingTimer:F1}s left");
            return;
        }

        if (!HasPlainDonut(player.heldItem))
        {
            Show(player, player.heldItem.IsPlate && player.heldItem.plateHasDonut
                ? "Already glazed"
                : "Bring a plate with a fried donut");
            return;
        }

        currentPlayer = player;
        currentPlayer.currentGlazeStation = this;
        StartGlazing();
    }

    private void StartGlazing()
    {
        QueuedOrder urgent = GameSettings.Hints && OrderManager.Instance != null
            ? OrderManager.Instance.MostUrgentOrder(currentPlayer, dish => System.Array.IndexOf(GlazeOrders, dish) >= 0)
            : null;
        suggestedIndex = urgent != null ? System.Array.IndexOf(GlazeOrders, urgent.item.type) : -1;
        selectedIndex = suggestedIndex >= 0 ? suggestedIndex : StoryMode.NextOnMenu(GlazeOrders, -1, 1);

        if (currentPlayer.emoteSelectionText != null)
            normalTextColor = currentPlayer.emoteSelectionText.color;

        currentPlayer.doMove = false;
        currentPlayer.ResetMenuStep();

        if (currentPlayer.emoteSelectionObject != null)
            currentPlayer.emoteSelectionObject.SetActive(true);

        isGlazing = true;
        isPicking = true;
        pickTimer = pickWindow;
        glazingTimer = glazingTime;
        UpdateSelectionText();
        ShowGlazingUI(true);
        Bounce(0.15f);
        AudioManager.Instance?.PlayStartGlazeSFX();
    }

    // Called every frame by the player while they use this station.
    public void HandleGlazeSelectionInput()
    {
        if (!isPicking || currentPlayer == null)
            return;

        if (currentPlayer.IsDropItemPressed())
        {
            Show(currentPlayer, "Glazing cancelled");
            EndUse();
            return;
        }

        int step = currentPlayer.GetMenuStep();
        if (step != 0)
        {
            selectedIndex = StoryMode.NextOnMenu(GlazeOrders, selectedIndex, step);
            pickTimer = pickWindow;
            UpdateSelectionText();
        }
    }

    private void UpdateSelectionText()
    {
        if (currentPlayer == null || currentPlayer.emoteSelectionText == null)
            return;

        currentPlayer.emoteSelectionText.text = "< " + Glazes[selectedIndex] + " >";
        currentPlayer.emoteSelectionText.color = selectedIndex == suggestedIndex ? suggestionTextColor : normalTextColor;
    }

    private void ClosePicker()
    {
        isPicking = false;
        HideSelection();
        if (currentPlayer != null)
            Show(currentPlayer, "Glazing " + Glazes[selectedIndex].ToString().ToLower() + "...");
    }

    private void Update()
    {
        if (!isGlazing)
            return;

        // The plate left the player's hands mid-glaze (stolen, dropped, swapped).
        if (currentPlayer == null || !HasPlainDonut(currentPlayer.heldItem))
        {
            if (currentPlayer != null)
            {
                Show(currentPlayer, "Glaze ruined!");
                currentPlayer.PlayNope();
            }
            Bounce(-0.2f);
            EndUse();
            return;
        }

        if (isPicking && (pickTimer -= Time.deltaTime) <= 0f)
            ClosePicker();

        glazingTimer -= Time.deltaTime * CookRate(currentPlayer);
        SetCookRing(glazingUIImage, 1f - glazingTimer / glazingTime, GlazeColors[selectedIndex]);

        if (glazingTimer <= 0f)
            FinishGlazing();
    }

    private void FinishGlazing()
    {
        currentPlayer.heldItem.donutGlaze = Glazes[selectedIndex];
        currentPlayer.RefreshHeldItemDisplay();
        Show(currentPlayer, Glazes[selectedIndex] + " Donut complete!");
        Bounce(0.2f);
        VisualFx.Puff(transform.position + fxOffset, GlazeColors[selectedIndex], 22, 0.25f, 2.2f);
        AudioManager.Instance?.PlayFinishedGlazeSFX();
        AudioManager.Instance?.PlayCounterTopInteractSFX();

        EndUse();
    }

    private void EndUse()
    {
        isPicking = false;
        isGlazing = false;
        ShowGlazingUI(false);
        HideSelection();

        if (currentPlayer != null)
        {
            currentPlayer.doMove = true;
            currentPlayer.currentGlazeStation = null;
        }

        currentPlayer = null;
    }

    private void HideSelection()
    {
        if (currentPlayer == null)
            return;

        if (currentPlayer.emoteSelectionObject != null)
            currentPlayer.emoteSelectionObject.SetActive(false);

        if (currentPlayer.emoteSelectionText != null)
        {
            currentPlayer.emoteSelectionText.text = string.Empty;
            currentPlayer.emoteSelectionText.color = normalTextColor;
        }
    }

    private void ShowGlazingUI(bool show)
    {
        if (glazingUIPanel != null)
            glazingUIPanel.SetActive(show);
    }

    private void LateUpdate()
    {
        if (!isPicking || currentPlayer == null || currentPlayer.emoteSelectionObject == null)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Transform textTransform = currentPlayer.emoteSelectionObject.transform;
        textTransform.rotation = Quaternion.LookRotation(cam.transform.position - textTransform.position);
        textTransform.Rotate(0f, 180f, 0f);
    }
}
