using UnityEngine;

public enum CosmeticSlot { Hat, Glasses, Top, Apron, Neck, Wrist, Accessory, Shoes }

[CreateAssetMenu(menuName = "Big Bang Burgers/Cosmetic")]
public class CosmeticDefinition : ScriptableObject
{
    public string id;
    public string displayName;
    public CosmeticSlot slot;
    [Tooltip("Child mesh suffix after the chef prefix, e.g. Hat_Beanie")]
    public string partSuffix;
    [Tooltip("Extra child meshes shown with this item, e.g. Hat_Propeller_Blades")]
    public string[] extraParts = new string[0];
    [Tooltip("Parts hidden while this is worn (base parts or other cosmetics)")]
    public string[] hides = new string[0];
    [Tooltip("Cosmetics that can't be worn together with this one")]
    public CosmeticDefinition[] conflicts = new CosmeticDefinition[0];
    [Tooltip("Raise (or lower, if negative) the part by this many metres, for parts modelled at the wrong height")]
    public float lift;
    [Tooltip("Reshapes the part to sit right on every chef")]
    public PartFix[] fixes = new PartFix[0];

    public bool ConflictsWith(CosmeticDefinition other) =>
        other != null && (System.Array.IndexOf(conflicts, other) >= 0 || System.Array.IndexOf(other.conflicts, this) >= 0);
}

// Reshapes one part's mesh at load time, for fits the model got slightly wrong.
// Character space, metres: x = right, y = up, z = forward.
[System.Serializable]
public class PartFix
{
    [Tooltip("Character fixes only: part suffix, e.g. Acc_GooglyEyes. Cosmetic fixes always reshape the cosmetic's own part.")]
    public string part;
    [Tooltip("Only this material's section; \"*\" = every section but the first (prints and details); empty = the whole part")]
    public string material;
    public Vector3 move;
    public Vector3 scale = Vector3.one;
    [Tooltip("Degrees; positive x tips the bottom backward")]
    public Vector3 rotate;
    [Tooltip("Scale and rotate around the part's top instead of its centre")]
    public bool pivotTop;
    [Tooltip("Anything further forward than this is pressed back onto it (0 = off)")]
    public float maxForward;
}
