using System.Collections.Generic;
using UnityEngine;

// Shows base parts + equipped cosmetics on a chef model, hides everything else.
public class CosmeticApplier : MonoBehaviour
{
    public static readonly string[] BaseParts =
        { "Head", "Hair", "FacialHair", "Hat_Chef", "Shirt", "Arms", "Gloves", "Pants", "Belt", "Shoes", "Apron" };

    [Tooltip("Child mesh name prefix, e.g. Charles_New_")]
    public string partPrefix;

    [Tooltip("Fixes for parts that only sit wrong on this chef (from its CharacterDefinition)")]
    public PartFix[] characterFixes;

    private Dictionary<string, GameObject> parts;

    private void CacheParts()
    {
        parts = new Dictionary<string, GameObject>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r.name.StartsWith(partPrefix))
                parts[r.name.Substring(partPrefix.Length)] = r.gameObject;
    }

    public void Apply(IEnumerable<CosmeticDefinition> equipped)
    {
        if (parts == null)
            CacheParts();

        var visible = new HashSet<string>(BaseParts);
        var worn = new List<CosmeticDefinition>();

        if (equipped != null)
            foreach (CosmeticDefinition c in equipped)
            {
                if (c == null || worn.Exists(w => w.slot == c.slot || w.ConflictsWith(c)))
                    continue;
                worn.Add(c);
                visible.Add(c.partSuffix);
                visible.UnionWith(c.extraParts);
            }

        foreach (CosmeticDefinition c in worn)
            visible.ExceptWith(c.hides);

        foreach (var pair in parts)
        {
            bool show = visible.Contains(pair.Key);
            if (show)
                Fit(pair.Key, pair.Value, worn);
            pair.Value.SetActive(show);
        }
    }

    private void Fit(string name, GameObject part, List<CosmeticDefinition> worn)
    {
        var fixes = new List<PartFix>();
        if (characterFixes != null)
            fixes.AddRange(System.Array.FindAll(characterFixes, f => f.part == name));
        foreach (CosmeticDefinition c in worn)
        {
            if (c.partSuffix != name)
                continue;
            if (c.fixes != null)
                fixes.AddRange(c.fixes);
            if (c.lift != 0f)
                fixes.Add(new PartFix { move = Vector3.up * c.lift });
        }

        if (fixes.Count > 0)
            Reshape(part.GetComponent<SkinnedMeshRenderer>(), fixes);
    }

    // Parts are skinned to bones, so moving the transform does nothing: reshape the mesh itself (in bind-pose
    // space, so it still follows the bones). One reshaped copy per source mesh, shared by every spawn of that chef.
    private static readonly Dictionary<Mesh, Mesh> fitted = new Dictionary<Mesh, Mesh>();
    private static readonly HashSet<Mesh> fittedCopies = new HashSet<Mesh>();

    private static void Reshape(SkinnedMeshRenderer smr, List<PartFix> fixes)
    {
        if (smr == null || smr.sharedMesh == null || fittedCopies.Contains(smr.sharedMesh))
            return;

        if (!fitted.TryGetValue(smr.sharedMesh, out Mesh mesh))
        {
            mesh = Instantiate(smr.sharedMesh);
            mesh.name = smr.sharedMesh.name + "_Fitted";
            foreach (PartFix fix in fixes)
                ApplyFix(mesh, fix, smr.sharedMaterials);
            mesh.RecalculateBounds();
            fitted[smr.sharedMesh] = mesh;
            fittedCopies.Add(mesh);
        }

        smr.sharedMesh = mesh;
        PlayerOutline.Refresh(smr); // its outline was built from the old shape
    }

    // The chef meshes are exported Z-up, facing -Y.
    private static Vector3 ToCharacter(Vector3 m) => new Vector3(m.x, m.z, -m.y);
    private static Vector3 ToMesh(Vector3 c) => new Vector3(c.x, -c.z, c.y);

    private static void ApplyFix(Mesh mesh, PartFix fix, Material[] materials)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;

        var picked = new HashSet<int>();
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            string mat = s < materials.Length && materials[s] != null ? materials[s].name : "";
            bool take = string.IsNullOrEmpty(fix.material) || (fix.material == "*" ? s > 0 : mat == fix.material);
            if (take)
                picked.UnionWith(mesh.GetTriangles(s));
        }
        if (picked.Count == 0)
            return;

        var bounds = new Bounds(ToCharacter(vertices[First(picked)]), Vector3.zero);
        foreach (int i in picked)
            bounds.Encapsulate(ToCharacter(vertices[i]));
        Vector3 pivot = fix.pivotTop ? new Vector3(bounds.center.x, bounds.max.y, bounds.center.z) : bounds.center;
        Quaternion turn = Quaternion.Euler(fix.rotate);

        foreach (int i in picked)
        {
            Vector3 c = pivot + turn * Vector3.Scale(fix.scale, ToCharacter(vertices[i]) - pivot) + fix.move;
            if (fix.maxForward > 0f)
                c.z = Mathf.Min(c.z, fix.maxForward);
            vertices[i] = ToMesh(c);
            if (normals.Length > i)
                normals[i] = ToMesh(turn * ToCharacter(normals[i]));
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
    }

    private static int First(HashSet<int> set)
    {
        foreach (int i in set)
            return i;
        return 0;
    }
}
