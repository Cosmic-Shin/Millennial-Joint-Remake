using UnityEngine;

public class MenuChefs : MonoBehaviour
{
    public Camera chefCamera;
    public Animator[] chefs;
    public string[] emoteTriggers = { "Emote1", "Emote2", "Emote3", "Emote4" };
    [Tooltip("Seconds between emotes (random in this range)")]
    public Vector2 emoteInterval = new Vector2(3f, 6f);
    [Tooltip("Each time the title screen opens, the chefs slots show different chefs picked at random from these")]
    public CharacterDefinition[] characters;
    [Tooltip("Unlocked ones are worn at random by the menu chefs")]
    public CosmeticDefinition[] cosmetics;
    [Tooltip("Chance each slot (hat, glasses, top...) gets something")]
    [Range(0f, 1f)] public float cosmeticChance = 0.5f;

    private float[] nextEmote;
    private Animator[] slots; // the scene's chefs: kept hidden as position markers once random chefs replace them

    private void OnEnable()
    {
        if (chefCamera != null)
            chefCamera.enabled = true;

        RandomizeChefs();

        foreach (Animator chef in chefs)
            if (chef != null)
                PlayerOutline.AddTo(chef.gameObject);

        nextEmote = new float[chefs.Length];
        for (int i = 0; i < chefs.Length; i++)
            nextEmote[i] = Time.unscaledTime + Random.Range(1f, emoteInterval.y) + i * 1.5f;
    }

    private void RandomizeChefs()
    {
        if (characters == null || characters.Length < chefs.Length)
            return;

        if (slots == null)
            slots = (Animator[])chefs.Clone();

        // Shuffle the roster and take the first few, so no chef appears twice.
        var roster = (CharacterDefinition[])characters.Clone();
        for (int i = roster.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (roster[i], roster[j]) = (roster[j], roster[i]);
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null)
                continue;
            if (chefs[i] != null && chefs[i] != slots[i])
                Destroy(chefs[i].gameObject); // last visit's chef

            Transform slot = slots[i].transform;
            Animator chef = ChefVisual.Spawn(roster[i], RandomOutfit(), slot.parent);
            chef.transform.SetLocalPositionAndRotation(slot.localPosition, slot.localRotation);
            chef.transform.localScale = slot.localScale;
            chef.gameObject.layer = slot.gameObject.layer; // the menu chef camera only renders this layer
            foreach (Transform t in chef.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = slot.gameObject.layer;

            slot.gameObject.SetActive(false);
            chefs[i] = chef;
        }
    }

    // At most one item per slot, only from what the players have unlocked (no spoiling star rewards).
    private System.Collections.Generic.List<CosmeticDefinition> RandomOutfit()
    {
        var outfit = new System.Collections.Generic.List<CosmeticDefinition>();
        if (cosmetics == null)
            return outfit;

        foreach (var slot in System.Linq.Enumerable.GroupBy(
                     System.Linq.Enumerable.Where(cosmetics, c => c != null && StoryMode.IsCosmeticUnlocked(c)), c => c.slot))
        {
            var options = System.Linq.Enumerable.ToArray(slot);
            if (Random.value < cosmeticChance)
                outfit.Add(options[Random.Range(0, options.Length)]);
        }
        return outfit;
    }

    private void OnDisable()
    {
        if (chefCamera != null)
            chefCamera.enabled = false;
    }

    private void Update()
    {
        for (int i = 0; i < chefs.Length; i++)
        {
            if (chefs[i] == null || Time.unscaledTime < nextEmote[i])
                continue;

            chefs[i].SetTrigger(emoteTriggers[Random.Range(0, emoteTriggers.Length)]);
            nextEmote[i] = Time.unscaledTime + Random.Range(emoteInterval.x, emoteInterval.y);
        }
    }
}
