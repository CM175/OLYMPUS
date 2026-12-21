// ZeusHeroGenerator.cs
// Unity Editor tool: creates a stylised, modular Zeus hero blockout in the scene.
// Usage: place this file in Assets/Editor/, then choose
// Tools > Greek Heroes > Create Stylised Zeus.

using UnityEditor;
using UnityEngine;

public static class ZeusHeroGenerator
{
    static Transform root;
    static Material gold, paleGold, cloth, blue, glow, skin, beard, dark;

    [MenuItem("Tools/Greek Heroes/Create Stylised Zeus")]
    public static void CreateZeus()
    {
        root = new GameObject("ZEUS_Hero").transform;
        root.position = Vector3.zero;

        gold = Mat("Zeus_Gold", new Color(0.83f, 0.53f, 0.12f), 0.72f, 0.25f);
        paleGold = Mat("Zeus_LightGold", new Color(1f, 0.79f, 0.34f), 0.65f, 0.2f);
        cloth = Mat("Zeus_RoyalBlue", new Color(0.035f, 0.12f, 0.34f), 0.1f, 0.55f);
        blue = Mat("Zeus_StormBlue", new Color(0.04f, 0.32f, 0.9f), 0.15f, 0.25f);
        glow = Mat("Zeus_LightningGlow", new Color(0.15f, 0.75f, 1f), 0.1f, 0.2f, true);
        skin = Mat("Zeus_Skin", new Color(0.72f, 0.48f, 0.32f), 0.05f, 0.65f);
        beard = Mat("Zeus_SilverBeard", new Color(0.78f, 0.82f, 0.88f), 0.15f, 0.5f);
        dark = Mat("Zeus_DarkLeather", new Color(0.12f, 0.075f, 0.045f), 0.05f, 0.8f);

        // Body and legs (approx. 2.1 Unity units tall).
        Part(PrimitiveType.Capsule, "Torso", new Vector3(0, 1.27f, 0), new Vector3(0.66f, 0.57f, 0.36f), cloth);
        Part(PrimitiveType.Sphere, "Chest Armour", new Vector3(0, 1.55f, -0.015f), new Vector3(0.72f, 0.42f, 0.39f), gold);
        Part(PrimitiveType.Cube, "Chest Inlay", new Vector3(0, 1.55f, 0.19f), new Vector3(0.22f, 0.32f, 0.035f), glow);
        Part(PrimitiveType.Capsule, "Waist", new Vector3(0, 0.92f, 0), new Vector3(0.55f, 0.22f, 0.31f), dark);
        Part(PrimitiveType.Cube, "Tunic Skirt", new Vector3(0, 0.68f, 0), new Vector3(0.78f, 0.48f, 0.4f), cloth);
        Part(PrimitiveType.Cube, "Gold Hem", new Vector3(0, 0.43f, 0), new Vector3(0.8f, 0.07f, 0.42f), gold);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.19f;
            Part(PrimitiveType.Capsule, side < 0 ? "Left Leg" : "Right Leg",
                new Vector3(x, 0.22f, 0), new Vector3(0.23f, 0.48f, 0.25f), skin);
            Part(PrimitiveType.Cube, "Greave", new Vector3(x, 0.25f, 0.19f),
                new Vector3(0.25f, 0.32f, 0.12f), gold);
            Part(PrimitiveType.Cube, "Boot", new Vector3(x, 0.06f, 0.08f),
                new Vector3(0.29f, 0.12f, 0.42f), dark);

            // Arms, shoulder plates and bracers.
            Part(PrimitiveType.Sphere, "Shoulder", new Vector3(side * 0.48f, 1.63f, 0),
                new Vector3(0.34f, 0.32f, 0.34f), gold);
            Part(PrimitiveType.Capsule, "Upper Arm", new Vector3(side * 0.59f, 1.34f, 0),
                new Vector3(0.22f, 0.38f, 0.22f), skin);
            Part(PrimitiveType.Capsule, "Forearm", new Vector3(side * 0.66f, 1.02f, 0.02f),
                new Vector3(0.19f, 0.34f, 0.2f), skin);
            Part(PrimitiveType.Cube, "Bracer", new Vector3(side * 0.66f, 1.08f, 0.18f),
                new Vector3(0.25f, 0.2f, 0.12f), paleGold);
            Part(PrimitiveType.Sphere, "Hand", new Vector3(side * 0.68f, 0.79f, 0.02f),
                new Vector3(0.2f, 0.2f, 0.2f), skin);
        }

        // Neck and expressive head.
        Part(PrimitiveType.Cylinder, "Neck", new Vector3(0, 1.83f, 0), new Vector3(0.16f, 0.13f, 0.16f), skin);
        Part(PrimitiveType.Sphere, "Head", new Vector3(0, 2.08f, 0), new Vector3(0.31f, 0.39f, 0.29f), skin);
        Part(PrimitiveType.Sphere, "Hair Cap", new Vector3(0, 2.29f, -0.015f), new Vector3(0.34f, 0.2f, 0.31f), beard);
        Part(PrimitiveType.Sphere, "Beard", new Vector3(0, 1.87f, 0.18f), new Vector3(0.25f, 0.28f, 0.17f), beard);
        Part(PrimitiveType.Sphere, "Left Beard Lock", new Vector3(-0.16f, 1.91f, 0.14f), new Vector3(0.12f, 0.24f, 0.13f), beard);
        Part(PrimitiveType.Sphere, "Right Beard Lock", new Vector3(0.16f, 1.91f, 0.14f), new Vector3(0.12f, 0.24f, 0.13f), beard);

        // Laurel crown: band plus seven leaf-like gold ellipsoids.
        Part(PrimitiveType.Cylinder, "Laurel Band", new Vector3(0, 2.34f, 0), new Vector3(0.34f, 0.035f, 0.34f), gold);
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Lerp(205f, -25f, i / 6f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(a) * 0.28f, 2.39f + Mathf.Sin(a) * 0.12f, 0);
            Transform leaf = Part(PrimitiveType.Sphere, "Laurel Leaf", p,
                new Vector3(0.12f, 0.055f, 0.045f), paleGold);
            leaf.localRotation = Quaternion.Euler(0, 0, -Mathf.Rad2Deg * a);
        }

        // Eyes and brows face +Z.
        Part(PrimitiveType.Sphere, "Left Eye Glow", new Vector3(-0.12f, 2.12f, 0.263f),
            new Vector3(0.055f, 0.035f, 0.025f), glow);
        Part(PrimitiveType.Sphere, "Right Eye Glow", new Vector3(0.12f, 2.12f, 0.263f),
            new Vector3(0.055f, 0.035f, 0.025f), glow);

        // Lightning staff in right hand: shaft, head and branching bolts.
        Transform staff = Part(PrimitiveType.Cylinder, "Lightning Staff",
            new Vector3(0.91f, 1.23f, 0.02f), new Vector3(0.055f, 0.82f, 0.055f), gold);
        staff.localRotation = Quaternion.Euler(0, 0, -8);
        Part(PrimitiveType.Sphere, "Staff Core", new Vector3(0.99f, 2.08f, 0.02f),
            new Vector3(0.14f, 0.14f, 0.14f), glow);
        Bolt("Lightning Fork A", new Vector3(0.99f, 2.08f, 0.02f),
            new Vector3(1.22f, 2.3f, 0.02f), new Vector3(1.15f, 2.48f, 0.02f));
        Bolt("Lightning Fork B", new Vector3(0.99f, 2.08f, 0.02f),
            new Vector3(0.78f, 2.28f, 0.02f), new Vector3(0.82f, 2.45f, 0.02f));

        // Shoulder mantle and back-mounted short cape.
        Part(PrimitiveType.Cube, "Cape", new Vector3(0, 1.18f, -0.27f),
            new Vector3(0.9f, 1.05f, 0.08f), cloth);
        Part(PrimitiveType.Cube, "Cape Clasp", new Vector3(0, 1.68f, 0.25f),
            new Vector3(0.2f, 0.12f, 0.06f), paleGold);

        // Remove primitive colliders; this is a visual asset, not a finished rig.
        foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        Selection.activeTransform = root;
        EditorGUIUtility.PingObject(root.gameObject);
        Debug.Log("Stylised Zeus created. Add a humanoid rig, Animator, and gameplay components before production use.");
    }

    static Transform Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    static void Bolt(string name, Vector3 a, Vector3 b, Vector3 c)
    {
        Transform t = Part(PrimitiveType.Cube, name + " 1", (a + b) * 0.5f,
            new Vector3(0.035f, Vector3.Distance(a, b) * 0.5f, 0.035f), glow);
        t.up = (b - a).normalized;
        Transform u = Part(PrimitiveType.Cube, name + " 2", (b + c) * 0.5f,
            new Vector3(0.035f, Vector3.Distance(b, c) * 0.5f, 0.035f), glow);
        u.up = (c - b).normalized;
    }

    static Material Mat(string name, Color color, float metallic, float smooth, bool emission = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader) { name = name, color = color };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 2.2f);
        }
        return m;
    }
}
