using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TowerGlass
{
    const string Dir = "Assets/_Project/Art/Lobby/TowerGlass";
    const int Px = 512;
    // One texture tile covers 4 mullion bays x 2 storeys.
    const float TileW = 6f, TileH = 8f;
    const int Cols = 4, Floors = 2;

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Lobby")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Lobby");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Lobby", "TowerGlass");
        string albedoPath = Dir + "/TowerGlass_Albedo.png";
        string maskPath = Dir + "/TowerGlass_MetalSmooth.png";
        WriteTextures(albedoPath, maskPath);
        AssetDatabase.ImportAsset(albedoPath);
        AssetDatabase.ImportAsset(maskPath);
        Fix(albedoPath, true);
        Fix(maskPath, false);

        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);

        GameObject tower = GameObject.Find("Lobby/Outside/Our tower above");
        if (!tower) return "tower not found";
        Vector3 s = tower.transform.lossyScale;

        Material wide = Mat("TowerGlass_Wide", albedo, mask, new Vector2(s.x / TileW, s.y / TileH));
        Material narrow = Mat("TowerGlass_Narrow", albedo, mask, new Vector2(s.z / TileW, s.y / TileH));
        Material frame = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Kit/Materials/Frame_Aluminium.mat");

        Undo.RecordObject(tower.GetComponent<Renderer>(), "Tower glass");
        if (frame) tower.GetComponent<Renderer>().sharedMaterial = frame;

        var old = tower.transform.Find("Curtain wall");
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var wall = new GameObject("Curtain wall");
        Undo.RegisterCreatedObjectUndo(wall, "Tower glass");
        wall.transform.SetParent(tower.transform, false);

        // Local offsets: cube faces sit at +-0.5; push quads 3 cm out in world space.
        float ox = 0.5f + 0.03f / s.x, oz = 0.5f + 0.03f / s.z;
        Face(wall.transform, "South", new Vector3(0, 0, -oz), 0f, wide);
        Face(wall.transform, "North", new Vector3(0, 0, oz), 180f, wide);
        Face(wall.transform, "West", new Vector3(-ox, 0, 0), 90f, narrow);
        Face(wall.transform, "East", new Vector3(ox, 0, 0), -90f, narrow);

        EditorSceneManager.MarkSceneDirty(tower.scene);
        AssetDatabase.SaveAssets();
        return "ok scale=" + s;
    }

    static void Face(Transform parent, string name, Vector3 pos, float yaw, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = pos;
        q.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        q.transform.localScale = Vector3.one;
        q.GetComponent<Renderer>().sharedMaterial = m;
        q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Interior probes would mirror the lobby ceiling; the facade should mirror the sky.
        q.GetComponent<Renderer>().reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    static Material Mat(string name, Texture2D albedo, Texture2D mask, Vector2 tiling)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", albedo);
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_MetallicGlossMap", mask);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Smoothness", 1f);
        m.SetFloat("_GlossMapScale", 1f);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTextureScale("_MetallicGlossMap", tiling);
        m.mainTextureScale = tiling;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Fix(string path, bool srgb)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.sRGBTexture = srgb;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.SaveAndReimport();
    }

    static void WriteTextures(string albedoPath, string maskPath)
    {
        var a = new Texture2D(Px, Px, TextureFormat.RGBA32, false);
        var k = new Texture2D(Px, Px, TextureFormat.RGBA32, false);
        float mullion = 0.09f;      // metres
        float spandrel = 0.85f;     // metres, opaque band at each slab
        float floorH = TileH / Floors, bayW = TileW / Cols;
        var rng = new System.Random(7);
        var tint = new float[Cols, Floors];
        for (int c = 0; c < Cols; c++) for (int f = 0; f < Floors; f++) tint[c, f] = (float)rng.NextDouble();

        Color glassDeep = new Color(0.62f, 0.74f, 0.88f);
        Color glassPale = new Color(0.86f, 0.92f, 0.98f);
        Color spandrelC = new Color(0.50f, 0.60f, 0.72f);
        Color frameC = new Color(0.72f, 0.76f, 0.80f);

        for (int y = 0; y < Px; y++)
        for (int x = 0; x < Px; x++)
        {
            float mx = (x + 0.5f) / Px * TileW, my = (y + 0.5f) / Px * TileH;
            int c = Mathf.Min(Cols - 1, (int)(mx / bayW)), f = Mathf.Min(Floors - 1, (int)(my / floorH));
            float lx = mx - c * bayW, ly = my - f * floorH;
            bool vMull = lx < mullion * 0.5f || lx > bayW - mullion * 0.5f;
            bool hMull = ly < mullion * 0.6f || ly > floorH - mullion * 0.6f
                         || Mathf.Abs(ly - spandrel) < mullion * 0.4f;
            Color col; float metal, smooth;
            if (vMull || hMull) { col = frameC; metal = 0.8f; smooth = 0.55f; }
            else if (ly < spandrel) { col = spandrelC; metal = 0.9f; smooth = 0.9f; }
            else
            {
                col = Color.Lerp(glassDeep, glassPale, tint[c, f] * 0.6f + ly / floorH * 0.15f);
                metal = 1f; smooth = 0.93f + 0.07f * tint[c, f];
            }
            a.SetPixel(x, y, col);
            k.SetPixel(x, y, new Color(metal, metal, metal, smooth));
        }
        File.WriteAllBytes(albedoPath, a.EncodeToPNG());
        File.WriteAllBytes(maskPath, k.EncodeToPNG());
        Object.DestroyImmediate(a);
        Object.DestroyImmediate(k);
    }
}
