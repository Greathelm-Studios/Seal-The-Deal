using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class TowerProbe
{
    const string CubePath = "Assets/_Project/Art/Lobby/TowerGlass/TowerReflection.exr";

    public static string Build()
    {
        GameObject tower = GameObject.Find("Lobby/Outside/Our tower above");
        if (!tower) return "tower not found";
        Bounds b = tower.GetComponent<Renderer>().bounds;

        Transform old = tower.transform.parent.Find("Tower reflection");
        if (old) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject("Tower reflection");
        go.transform.SetParent(tower.transform.parent, false);
        go.transform.position = b.center;

        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Custom;
        probe.resolution = 1024;
        probe.hdr = true;
        probe.boxProjection = false;
        probe.size = b.size + Vector3.one * 2f;
        probe.importance = 10;
        probe.nearClipPlane = 0.3f;
        probe.farClipPlane = 3000f;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;

        bool ok = Lightmapping.BakeReflectionProbe(probe, CubePath);
        AssetDatabase.ImportAsset(CubePath);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(CubePath);

        foreach (Renderer r in tower.GetComponentsInChildren<Renderer>())
            if (r.gameObject != tower) r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

        EditorSceneManager.MarkSceneDirty(tower.scene);
        return $"baked={ok} tex={probe.customBakedTexture} bounds={b}";
    }
}
