using UnityEngine;

public class ServingCounter : BaseStation, IInteractable
{
    public int totalServed;

    [Header("Price Popup")]
    public GameObject pricePopupPrefab;

    [Header("Popup Settings")]
    public float popupYOffset = 1.5f;

    [Header("Serve Burst")]
    public ParticleSystem serveBurst;

    public bool CanInteractWith(PlayerControl player)
    {
        if (player == null) return false;

        bool hasCompletePlate = player.heldItem.IsPlate &&
            (player.heldItem.IsCompleteBurger ||
             player.heldItem.IsCompleteSandwich ||
             player.heldItem.IsCompleteFriedChicken ||
             player.heldItem.IsCompleteFries ||
             player.heldItem.IsCompleteChiliDog ||
             player.heldItem.IsCompleteTempura ||
             player.heldItem.IsCompleteDonut ||
             player.heldItem.IsCompleteOnionRings ||
             player.heldItem.IsCompleteMeatballs);

        bool hasCompleteDrink = player.heldItem.IsCompleteDrink;

        bool hasIceCream = player.heldItem.type == ItemType.StrawberryIceCream ||
                          player.heldItem.type == ItemType.BubblegumIceCream ||
                          player.heldItem.type == ItemType.MangoIceCream;

        return hasCompletePlate || hasCompleteDrink || hasIceCream;
    }

    public void Interact(PlayerControl player)
    {
        if (player == null) return;

        float earned = 0f;

        if (OrderManager.Instance != null)
            earned = OrderManager.Instance.TryServeItem(player, player.heldItem);

        if (earned <= 0f)
        {
            Show(player, player.heldItem.GetDisplayName() + " is not part of the current order");
            player.PlayNope();
            return;
        }

        string servedName = player.heldItem.GetDisplayName();

        player.heldItem.Clear();
        player.RefreshHeldItemDisplay();

        totalServed++;

        if (OrderManager.Instance != null &&
            OrderManager.Instance.GetCurrentMode() == OrderManager.GameMode.VERSUS)
        {
            Show(player, "Player " + player.playerNumber + " served " + servedName + "!");
        }
        else
        {
            Show(player, servedName + " served! Total served: " + totalServed);
        }

        SpawnPricePopup(earned);

        bool versus = OrderManager.Instance != null && OrderManager.Instance.GetCurrentMode() == OrderManager.GameMode.VERSUS;
        OrderUIManager.Instance?.FlyCoins(transform.position + Vector3.up * popupYOffset, versus ? player.playerNumber : 0, Mathf.Clamp(Mathf.RoundToInt(earned / 4f), 3, 8));

        if (serveBurst != null)
            serveBurst.Play();
        VisualFx.Puff(transform.position + Vector3.up * popupYOffset * 0.6f, new Color(2.2f, 1.6f, 0.3f), 16, 0.2f, 3f); // gold coin spray

        if (CameraMovement.Instance != null)
        {
            bool bigServe = OrderManager.Instance != null && OrderManager.Instance.LastServeMultiplier >= 1.5f;
            CameraMovement.Instance.Shake(bigServe ? 0.45f : 0.18f, bigServe ? 0.45f : 0.25f);
            if (bigServe)
                CameraMovement.Instance.HitStop(0.08f);
        }

        AudioManager.Instance?.PlayServeFoodSFX();
    }

    private void SpawnPricePopup(float earned)
    {
        if (pricePopupPrefab == null)
            return;

        Vector3 popupPos = transform.position + Vector3.up * popupYOffset;
        GameObject popup = Instantiate(pricePopupPrefab, popupPos, Quaternion.identity);

        WorldTextFade fade = popup.GetComponent<WorldTextFade>();

        float tip = OrderManager.Instance != null ? OrderManager.Instance.LastServeTip : 0f;
        float multiplier = OrderManager.Instance != null ? OrderManager.Instance.LastServeMultiplier : 1f;

        string text = "$" + earned.ToString("0.##")
            + (tip > 0f ? "  tip!" : "")
            + (multiplier > 1f ? "  x" + multiplier.ToString("0.##") + " combo" : "");

        if (fade != null)
            fade.Play(text, Color.green);
        else
            Debug.LogWarning("Price popup prefab needs WorldTextFade script.");
    }
}