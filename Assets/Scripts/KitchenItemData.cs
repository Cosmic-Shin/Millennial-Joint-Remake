using System;
using UnityEngine;

public enum ItemType
{
    None,
    Plate,
    Bun,
    Bread,
    VeggieRaw,
    PattyRaw,
    PattyCooked,
    HamRaw,
    Cup,
    FrozenFries,
    FriesCooked,
    ChickenRaw,
    ChickenCooked,
    DogBun,
    HotDogRaw,
    HotDogCooked,
    Chili,
    StrawberryIceCream,
    BubblegumIceCream,
    MangoIceCream,
    ShrimpRaw,
    ShrimpCooked,
    DonutRaw,
    DonutCooked,
    OnionRingsRaw,
    OnionRingsCooked,
    MeatballsRaw,
    MeatballsCooked
}

public enum DonutGlaze { None, Chocolate, Strawberry, Galaxy }

[Serializable]
public class KitchenItemData
{
    public ItemType type = ItemType.None;

    [Header("Plate Contents")]
    public bool plateHasBun;
    public bool plateHasBread;
    public bool plateHasPatty;
    public bool plateHasVeggie;
    public bool plateHasHam;
    public bool plateHasFries;
    public bool plateHasChicken;
    public bool plateHasDogBun;
    public bool plateHasHotdog;
    public bool plateHasChili;
    public bool plateHasShrimp;
    public bool plateHasDonut;
    public DonutGlaze donutGlaze;
    public bool plateHasOnionRings;
    public bool plateHasMeatballs;

    [Header("Cup Contents")]
    public bool cupHasSoda;
    public bool cupHasIceTea;
    public bool cupHasOrangeJuice;
    public bool cupHasCoffee;

    public bool IsEmpty  => type == ItemType.None;
    public bool IsPlate  => type == ItemType.Plate;
    public bool IsCup    => type == ItemType.Cup;

    public bool IsCompleteBurger =>
        type == ItemType.Plate &&
        plateHasBun && plateHasPatty && plateHasVeggie &&
        !plateHasFries && !plateHasChicken &&
        !plateHasHam && !plateHasBread;

    public bool IsCompleteSandwich =>
        type == ItemType.Plate &&
        plateHasBread && plateHasHam &&
        !plateHasBun && !plateHasPatty && !plateHasVeggie &&
        !plateHasFries && !plateHasChicken;

    public bool IsCompleteFriedChicken =>
        type == ItemType.Plate &&
        plateHasChicken &&
        !plateHasBun && !plateHasPatty && !plateHasVeggie &&
        !plateHasFries && !plateHasHam && !plateHasBread;

    public bool IsCompleteFries =>
        type == ItemType.Plate &&
        plateHasFries &&
        !plateHasBun && !plateHasPatty && !plateHasVeggie &&
        !plateHasHam && !plateHasBread && !plateHasChicken;

    public bool IsCompleteDrink =>
        type == ItemType.Cup &&
        (cupHasSoda || cupHasIceTea || cupHasOrangeJuice || cupHasCoffee);

    public bool IsCompleteTempura =>
        type == ItemType.Plate && plateHasShrimp && !plateHasDonut;

    // A fried donut on a plate, glazed at the glaze station.
    public bool IsCompleteDonut =>
        type == ItemType.Plate && plateHasDonut && donutGlaze != DonutGlaze.None && !plateHasShrimp;

    public bool IsCompleteOnionRings => type == ItemType.Plate && plateHasOnionRings;

    public bool IsCompleteMeatballs => type == ItemType.Plate && plateHasMeatballs;

    public bool IsCompleteChiliDog =>
        type == ItemType.Plate &&
        plateHasDogBun && plateHasHotdog && plateHasChili &&
        !plateHasBun && !plateHasPatty && !plateHasVeggie &&
        !plateHasHam && !plateHasBread &&
        !plateHasFries && !plateHasChicken;

    public void Set(ItemType newType)
    {
        type = newType;

        if (newType != ItemType.Plate)
        {
            plateHasBun     = false;
            plateHasBread   = false;
            plateHasPatty   = false;
            plateHasVeggie  = false;
            plateHasHam     = false;
            plateHasFries   = false;
            plateHasChicken = false;
            plateHasDogBun  = false;
            plateHasHotdog  = false;
            plateHasChili   = false;
            plateHasShrimp  = false;
            plateHasDonut   = false;
            donutGlaze      = DonutGlaze.None;
            plateHasOnionRings = false;
            plateHasMeatballs  = false;
        }

        if (newType != ItemType.Cup)
        {
            cupHasSoda        = false;
            cupHasIceTea      = false;
            cupHasOrangeJuice = false;
            cupHasCoffee      = false;
        }
    }

    public void MakePlate()
    {
        Clear();
        type = ItemType.Plate;
    }

    public void Clear()
    {
        type              = ItemType.None;
        plateHasBun       = false;
        plateHasBread     = false;
        plateHasPatty     = false;
        plateHasVeggie    = false;
        plateHasHam       = false;
        plateHasFries     = false;
        plateHasChicken   = false;
        cupHasSoda        = false;
        cupHasIceTea      = false;
        cupHasOrangeJuice = false;
        cupHasCoffee      = false;
        plateHasDogBun    = false;
        plateHasHotdog    = false;
        plateHasChili     = false;
        plateHasShrimp    = false;
        plateHasDonut     = false;
        donutGlaze        = DonutGlaze.None;
        plateHasOnionRings = false;
        plateHasMeatballs  = false;
    }

    public void CopyFrom(KitchenItemData other)
    {
        type              = other.type;
        plateHasBun       = other.plateHasBun;
        plateHasBread     = other.plateHasBread;
        plateHasPatty     = other.plateHasPatty;
        plateHasVeggie    = other.plateHasVeggie;
        plateHasHam       = other.plateHasHam;
        plateHasFries     = other.plateHasFries;
        plateHasChicken   = other.plateHasChicken;
        plateHasDogBun    = other.plateHasDogBun;
        plateHasHotdog    = other.plateHasHotdog;
        plateHasChili     = other.plateHasChili;
        plateHasShrimp    = other.plateHasShrimp;
        plateHasDonut     = other.plateHasDonut;
        donutGlaze        = other.donutGlaze;
        plateHasOnionRings = other.plateHasOnionRings;
        plateHasMeatballs  = other.plateHasMeatballs;
        cupHasSoda        = other.cupHasSoda;
        cupHasIceTea      = other.cupHasIceTea;
        cupHasOrangeJuice = other.cupHasOrangeJuice;
        cupHasCoffee      = other.cupHasCoffee;
    }

    public string GetDisplayName()
    {
        if (type == ItemType.Plate)
        {
            string result = "Plate";
            result += plateHasBun     ? " + Bun"           : "";
            result += plateHasBread   ? " + Bread"         : "";
            result += plateHasPatty   ? " + CookedPatty"   : "";
            result += plateHasVeggie  ? " + Veggie"        : "";
            result += plateHasHam     ? " + Ham & Cheese"  : "";
            result += plateHasFries   ? " + Fries"         : "";
            result += plateHasChicken ? " + CookedChicken" : "";
            result += plateHasDogBun ? " + Dog Bun" : "";
            result += plateHasHotdog ? " + Hotdog" : "";
            result += plateHasChili ? " + Chili" : "";
            result += plateHasShrimp ? " + Shrimp Tempura" : "";
            result += plateHasDonut ? " + " + (donutGlaze == DonutGlaze.None ? "" : donutGlaze + " ") + "Donut" : "";
            result += plateHasOnionRings ? " + Onion Rings" : "";
            result += plateHasMeatballs ? " + Meatballs" : "";

            if (IsCompleteSandwich)          result += " (Complete Sandwich)";
            else if (IsCompleteBurger)       result += " (Complete Burger)";
            else if (IsCompleteFriedChicken) result += " (Complete Fried Chicken)";
            else if (IsCompleteFries)        result += " (Complete Fries)";
            else if (IsCompleteChiliDog) result += " (Chili Dog)";
            else if (IsCompleteTempura) result += " (Shrimp Tempura)";
            else if (IsCompleteDonut) result += " (" + donutGlaze + " Donut)";
            else if (IsCompleteOnionRings) result += " (Onion Rings)";
            else if (IsCompleteMeatballs) result += " (Meatballs)";

            return result;
        }

        if (type == ItemType.Cup)
        {
            if (cupHasCoffee)      return "Coffee";
            if (cupHasIceTea)      return "Cup + Ice Tea";
            if (cupHasSoda)        return "Cup + Soda";
            if (cupHasOrangeJuice) return "Cup + Orange Juice";
            return "Empty Cup";
        }

        return type switch
        {
            ItemType.Bun           => "Bun",
            ItemType.Bread         => "Bread",
            ItemType.VeggieRaw     => "Veggie",
            ItemType.PattyRaw      => "Raw Patty",
            ItemType.PattyCooked   => "Cooked Patty",
            ItemType.HamRaw        => "Ham & Cheese",
            ItemType.FrozenFries   => "Frozen Fries",
            ItemType.FriesCooked   => "Cooked Fries",
            ItemType.ChickenRaw    => "Raw Chicken",
            ItemType.ChickenCooked => "Cooked Chicken",
            ItemType.DogBun        => "Dog Bun",
            ItemType.HotDogRaw     => "Raw Hotdog",
            ItemType.HotDogCooked  => "Cooked Hotdog",
            ItemType.StrawberryIceCream => "Strawberry Ice Cream",
            ItemType.BubblegumIceCream  => "Bubblegum Ice Cream",
            ItemType.MangoIceCream      => "Mango Ice Cream",
            ItemType.ShrimpRaw          => "Raw Shrimp",
            ItemType.ShrimpCooked       => "Shrimp Tempura",
            ItemType.DonutRaw           => "Donut Dough",
            ItemType.DonutCooked        => "Fried Donut",
            ItemType.OnionRingsRaw      => "Raw Onion Rings",
            ItemType.OnionRingsCooked   => "Onion Rings",
            ItemType.MeatballsRaw       => "Raw Meatballs",
            ItemType.MeatballsCooked    => "Cooked Meatballs",
            _ => type.ToString(),
        };
    }
}