using System.IO;
using UnityEngine;

public static class TowerShot
{
    public static string Run()
    {
        string dir = "C:/Users/alexf/AppData/Local/Temp/claude/s/920729959562/scratchpad";
        Shot(new Vector3(24f, 1.7f, -6f), new Vector3(24f, 20f, -20f), 75f, dir + "/tower_up.png");
        Shot(new Vector3(-6f, 1.7f, 12f), new Vector3(24f, 35f, -26f), 60f, dir + "/tower_up2.png");
        Shot(new Vector3(10f, 1.7f, 10f), new Vector3(24f, 30f, -26f), 70f, dir + "/tower_plaza.png");
        return "ok";
    }

    static void Shot(Vector3 pos, Vector3 target, float fov, string path)
    {
        var go = new GameObject("TempShotCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.LookAt(target);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 2000f;
        var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
