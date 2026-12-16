using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CloseTheDeal.Editor.Art
{
    /// <summary>Swaps primitive greybox gadget visuals for sculpted Blender FBX meshes while preserving prefab wiring.</summary>
    public static class GadgetMeshSwap
    {
        const string ModelDir = "Assets/_Project/Art/Items/Models";
        const string MatDir = "Assets/_Project/Prefabs/Items/Materials";

        static readonly Dictionary<string, string> MaterialMap = new(StringComparer.OrdinalIgnoreCase)
        {
            { "WetFloorYellow", $"{MatDir}/WetFloorYellow.mat" },
            { "ExtinguisherRed", $"{MatDir}/ExtinguisherRed.mat" },
            { "ExtinguisherLabel", $"{MatDir}/ExtinguisherLabel.mat" },
            { "GrenadeCaseRed", $"{MatDir}/GrenadeCaseRed.mat" },
            { "GrenadeCaseHazard", $"{MatDir}/GrenadeCaseHazard.mat" },
            { "GrenadeCaseDark", $"{MatDir}/GrenadeCaseDark.mat" },
            { "GrenadeCaseLamp", $"{MatDir}/GrenadeCaseLamp.mat" },
        };

        [MenuItem("Seal the Deal/Art/Swap Gadget Prefabs To Blender FBX")]
        public static void ApplyFromCommandLine()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Swap("Assets/_Project/Prefabs/Items/WetFloorSign.prefab", $"{ModelDir}/WetFloorSign.fbx", preserveSmoke: false, rebindLight: false);
            Swap("Assets/_Project/Prefabs/Items/FireExtinguisher.prefab", $"{ModelDir}/FireExtinguisher.fbx", preserveSmoke: true, rebindLight: false);
            Swap("Assets/_Project/Prefabs/Items/GrenadeCase.prefab", $"{ModelDir}/GrenadeCase.fbx", preserveSmoke: false, rebindLight: true);

            AssetDatabase.SaveAssets();
            Debug.Log("[GadgetMeshSwap] Swapped WetFloorSign, FireExtinguisher, and GrenadeCase prefabs to Blender FBX meshes.");
        }

        static void Swap(string prefabPath, string fbxPath, bool preserveSmoke, bool rebindLight)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (modelAsset == null)
                throw new InvalidOperationException($"Missing FBX model at {fbxPath}. Run Tools/Blender/build_gadgets.py first.");

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                    throw new InvalidOperationException($"Prefab {prefabPath} has no Visual child.");

                var toDelete = new List<GameObject>();
                for (int i = 0; i < visual.childCount; i++)
                {
                    Transform child = visual.GetChild(i);
                    if (preserveSmoke && child.name == "Smoke")
                        continue;
                    toDelete.Add(child.gameObject);
                }
                foreach (GameObject oldChild in toDelete)
                    UnityEngine.Object.DestroyImmediate(oldChild);

                var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, visual);
                modelInstance.name = "Model";
                modelInstance.transform.localPosition = Vector3.zero;
                modelInstance.transform.localRotation = Quaternion.identity;
                modelInstance.transform.localScale = Vector3.one;

                foreach (Collider col in modelInstance.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(col);

                foreach (MeshRenderer mr in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        string srcName = mats[m] != null ? mats[m].name : string.Empty;
                        foreach (var kv in MaterialMap)
                        {
                            if (srcName.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                Material targetMat = AssetDatabase.LoadAssetAtPath<Material>(kv.Value);
                                if (targetMat != null)
                                {
                                    mats[m] = targetMat;
                                    changed = true;
                                }
                                break;
                            }
                        }
                    }
                    if (changed)
                        mr.sharedMaterials = mats;
                }

                if (rebindLight)
                {
                    var grenade = root.GetComponent<CloseTheDeal.Items.GrenadeCase>();
                    Transform lightNode = FindRecursive(modelInstance.transform, "Warning light");
                    if (grenade != null && lightNode != null && lightNode.TryGetComponent(out Renderer lightRenderer))
                    {
                        var so = new SerializedObject(grenade);
                        so.FindProperty("_light").objectReferenceValue = lightRenderer;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Transform FindRecursive(Transform root, string targetName)
        {
            if (root.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindRecursive(root.GetChild(i), targetName);
                if (hit != null)
                    return hit;
            }
            return null;
        }
    }
}
