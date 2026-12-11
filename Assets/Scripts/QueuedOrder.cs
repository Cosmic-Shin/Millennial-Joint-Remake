using System;
using UnityEngine;

[Serializable]
public class QueuedOrder
{
    // Hasty customers wait much less but pay more; VIPs pay double for a little less time.
    public enum Kind { Regular, Hasty, VIP }

    public OrderItem item;
    public Kind kind;
    public float timer;
    public float duration;
    public const float TIMER_DURATION = 45f;
    public const float VERSUS_TIMER_DURATION = 60f;
    private bool served = false;

    public QueuedOrder(float duration, Kind kind = Kind.Regular)
    {
        this.kind = kind;
        item = new OrderItem(GetRandomItemType());
        timer = duration;
        this.duration = duration;
        served = false;
    }

    public static OrderItemType GetRandomItemType()
    {
        if (StoryMode.IsActive)
            return StoryMode.RandomMeal();

        var types = new[]
        {
            OrderItemType.Burger,
            OrderItemType.Sandwich,
            OrderItemType.FriedChicken,
            OrderItemType.Fries,
            OrderItemType.Soda,
            OrderItemType.IceTea,
            OrderItemType.OrangeJuice,
            OrderItemType.Coffee,
            OrderItemType.ChiliDog,
            OrderItemType.StrawberryIceCream,
            OrderItemType.BubblegumIceCream,
            OrderItemType.MangoIceCream,
            OrderItemType.ShrimpTempura,
            OrderItemType.ChocolateDonut,
            OrderItemType.StrawberryDonut,
            OrderItemType.GalaxyDonut,
            OrderItemType.OnionRings,
            OrderItemType.Meatballs
        };

        return types[UnityEngine.Random.Range(0, types.Length)];
    }

    public void UpdateTimer(float deltaTime)
    {
        if (timer > 0f)
            timer -= deltaTime;
    }

    public bool IsExpired()
    {
        return timer <= 0f;
    }

    public bool TryServe(KitchenItemData item)
    {
        if (served)
            return false;

        if (this.item.IsMatching(item))
        {
            served = true;
            return true;
        }

        return false;
    }

    public bool IsServed()
    {
        return served;
    }

    public string GetDisplayName()
    {
        return item.GetDisplayName();
    }
}
