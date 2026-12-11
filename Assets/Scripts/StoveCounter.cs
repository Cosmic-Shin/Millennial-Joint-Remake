using UnityEngine;
using UnityEngine.UI;

public class StoveCounter : BaseStation, IInteractable
{
    public KitchenItemData storedItem = new KitchenItemData();
    public KitchenItemVisualizer storedItemVisualizer;

    [Header("Cooking")]
    public float cookingTime = 5f;
    public float overcookTime = 10f;
    public GameObject cookingUIPanel;
    public Transform cookingAnchor;

    [Tooltip("Smoke that thickens while cooked food is about to burn")]
    public ParticleSystem burnSmoke;
    [Tooltip("Flickering light switched on while cooking")]
    public GameObject fireGlow;

    [Tooltip("Anchor for the timer ring (its own sprite stays hidden)")]
    public Image cookingUIImage;

    private bool isCooking = false;
    private PlayerControl cookingPlayer;
    private float cookingTimer = 0f;
    private bool isOvercooked = false;
    private float overcookTimer = 0f;

    // What each raw item turns into on the stove.
    private static readonly System.Collections.Generic.Dictionary<ItemType, ItemType> Cooks =
        new System.Collections.Generic.Dictionary<ItemType, ItemType>
        {
            { ItemType.PattyRaw, ItemType.PattyCooked },
            { ItemType.HotDogRaw, ItemType.HotDogCooked },
            { ItemType.MeatballsRaw, ItemType.MeatballsCooked },
        };

    public bool CanInteractWith(PlayerControl player)
    {
        if (player == null) return false;

        if (storedItem.IsEmpty)
            return Cooks.ContainsKey(player.heldItem.type);

        if (Cooks.ContainsKey(storedItem.type) || isCooking)
            return player.heldItem.IsEmpty;

        if (Cooks.ContainsValue(storedItem.type))
            return player.heldItem.IsEmpty;

        return false;
    }

    public void Interact(PlayerControl player)
    {
        if (player == null) return;

        if (isCooking)
        {
            if (cookingTimer <= 0f)
            {
                FinishCooking();
                Show(player, "Done!");
            }
            else
            {
                Show(player, $"Cooking... {cookingTimer:F1}s left");
            }
            return;
        }

        if (storedItem.IsEmpty)
        {
            if (Cooks.ContainsKey(player.heldItem.type))
            {
                storedItem.Set(player.heldItem.type);
                player.heldItem.Clear();

                UpdateStoredItemVisual();
                cookingPlayer = player;
                StartCooking();

                Show(player, "Cooking started");
                return;
            }

            Show(player, "Place a raw patty, hotdog or meatballs");
            return;
        }

        if (Cooks.ContainsValue(storedItem.type))
        {
            player.heldItem.Set(storedItem.type);
            storedItem.Clear();

            UpdateStoredItemVisual();

            isOvercooked = false;
            overcookTimer = 0f;
            ShowCookingUI(false);

            Show(player, "Picked up cooked item");
            AudioManager.Instance?.PlayCounterTopInteractSFX();
            return;
        }

        Show(player, "Cannot use stove right now");
    }

    private void Update()
    {
        if (isCooking)
        {
            SetBurnSizzle(true, 0f);
            cookingTimer -= Time.deltaTime * CookRate(cookingPlayer);
            SetCookRing(cookingUIImage, 1f - cookingTimer / cookingTime, new Color(0.2f, 0.85f, 0.25f));

            if (cookingTimer <= 0f)
            {
                FinishCooking();
                isOvercooked = true;
                overcookTimer = overcookTime;
            }
        }
        else if (isOvercooked && BurnProof(cookingPlayer))
        {
            // Insta Cook: hold the burn timer full and keep the warning off until the boost ends.
            overcookTimer = overcookTime;
            ShowCookingUI(false);
            ThrobFood(storedItemVisualizer, 0f);
        }
        else if (isOvercooked)
        {
            overcookTimer -= Time.deltaTime;
            FlashBurnWarning();

            if (overcookTimer <= 0f)
            {
                storedItem.Clear();
                UpdateStoredItemVisual();
                isOvercooked = false;
                ShowCookingUI(false);

                if (CameraMovement.Instance != null)
                    CameraMovement.Instance.Shake(0.3f, 0.35f);
                BurnPoof();
            }
        }
    }

    private void FlashBurnWarning()
    {
        ShowCookingUI(true);
        ThrobFood(storedItemVisualizer, 1f - overcookTimer / overcookTime);
        SetCookRing(cookingUIImage, overcookTimer / overcookTime,
            Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(1f, 0.85f, 0.2f), 0.5f + 0.5f * GameSettings.Wave(12f)));

        if (burnSmoke != null)
        {
            if (!burnSmoke.isPlaying)
                burnSmoke.Play();

            var emission = burnSmoke.emission;
            emission.rateOverTimeMultiplier = Mathf.Lerp(4f, 30f, 1f - overcookTimer / overcookTime);
        }

        SetBurnSizzle(true, 1f - overcookTimer / overcookTime);
    }

    private void StartCooking()
    {
        isCooking = true;
        cookingTimer = cookingTime;

        ShowCookingUI(true);
        SetSteam(true);
        AudioManager.Instance?.PlayStartCookingSFX();
    }

    private void FinishCooking()
    {
        if (Cooks.TryGetValue(storedItem.type, out ItemType cooked))
            storedItem.Set(cooked);

        UpdateStoredItemVisual();
        ShowCookingUI(false);
        isCooking = false;
        SetSteam(false);
        Sparkle();
        Bounce(0.2f);
        AudioManager.Instance?.PlayFinishedCookingSFX();
    }

    private void ShowCookingUI(bool show)
    {
        if (fireGlow != null)
            fireGlow.SetActive(show);

        if (cookingUIPanel != null)
            cookingUIPanel.SetActive(show);

        if (!show && burnSmoke != null)
            burnSmoke.Stop();

        if (!show)
            SetBurnSizzle(false);
    }

    private void UpdateStoredItemVisual()
    {
        if (storedItemVisualizer != null)
            storedItemVisualizer.Refresh(storedItem);
    }
}