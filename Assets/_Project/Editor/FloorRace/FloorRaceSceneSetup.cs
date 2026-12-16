using System.Collections.Generic;
using CloseTheDeal.Combat;
using CloseTheDeal.Editor.Art;
using CloseTheDeal.Editor.Greybox;
using CloseTheDeal.Editor.Lanes;
using CloseTheDeal.Editor.UI;
using CloseTheDeal.FloorRace;
using CloseTheDeal.Integration;
using CloseTheDeal.MatchMode;
using CloseTheDeal.Net;
using CloseTheDeal.UI;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CloseTheDeal.Editor.FloorRace
{
    /// <summary>Builds FloorRace.unity: the play rig, the match and its HUD, and the Floor Race object that generates the floors at runtime.</summary>
    public static class FloorRaceSceneSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/FloorRace.unity";
        const string RaceProfilePath = FloorLayoutPreview.ProfileFolder + "/FloorRace.asset";
        const string MatchmakingProfilePath = "Assets/_Project/Profiles/Net/MatchmakingProfile.asset";
        const string ItemFolder = "Assets/_Project/Prefabs/Items/";
        const string PropFolder = "Assets/_Project/Prefabs/Props/";
        const string GunMapPath = "Assets/_Project/Profiles/Integration/GunPickupMap.asset";
        const string PistolPath = "Assets/_Project/Profiles/Weapons/Pistol.asset";
        const string RaceObjectName = "Floor Race";
        // Fallback spawns only: the mode places players at the generated floor's starts.
        static readonly Vector3 SpawnA = new(6f, 0.1f, -6f), SpawnB = new(34f, 0.1f, -26f);
        static readonly Vector3 CameraAt = new(20f, 30f, -40f), CameraLook = new(20f, 0f, -16f);
        static readonly (string prefab, int weight)[] DefaultLoot =
        {
            ("Pistol", 3), ("AR15", 2), ("GrenadeCase", 1), ("FireExtinguisher", 1), ("WetFloorSign", 1)
        };

        /// <summary>Headless rebuild: -executeMethod CloseTheDeal.Editor.FloorRace.FloorRaceSceneSetup.BuildFromCommandLine. Exits 1 on any problem.</summary>
        public static void BuildFromCommandLine()
        {
            string result = BuildAndSave();
            bool failed = result.Contains(" problem");
            if (failed)
                Debug.LogError(result);
            else
                Debug.Log(result);
            EditorApplication.Exit(failed ? 1 : 0);
        }

        [MenuItem("Seal the Deal/Floor Race/Build Scene")]
        static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Build Floor Race Scene", "Stop Play Mode first.", "OK");
                return;
            }

            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            if (exists && !EditorUtility.DisplayDialog("Build Floor Race Scene",
                    "FloorRace.unity already exists. Rebuilding replaces everything in it, including anything placed or changed by hand.",
                    "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string result = BuildAndSave();
            if (result.Contains(" problem"))
                Debug.LogError(result);
            else
                Debug.Log(result);
        }

        /// <summary>Builds and saves the scene without asking. The menu item asks first.</summary>
        public static string BuildAndSave()
        {
            Debug.Log(FloorBuildMeasure.FillKit());
            var problems = new List<string>();
            FloorRaceProfile profile = EnsureRaceProfile(problems);
            string profilePath = AssetDatabase.GetAssetPath(profile);
            EnsureMatchmakingProfile();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddCamera();
            GreyboxSceneSetup.EnsurePlayRig(SpawnA, SpawnB);
            EditorSceneManager.SaveScene(scene, ScenePath);
            OfficeLook.Apply(askFirst: false);
            UiKitSetup.BuildAssets(true);

            LobbyLaneSetup.AddReceptionToOpenScene(new Vector3(-80f, 0f, 0f), out Transform[] lobbySpawns);
            MatchDirector match = GameModeLaneSetup.AddMatch();
            EnsureMatchmakingSession(match);
            AddStartingLoadout(problems);
            // Health, ammo and hit marks; it leaves the pistol-only loadout above alone.
            ShootingLaneSetup.AddToOpenSceneWithOfficeHud();
            PickupsLaneSetup.BuildPromptCanvas();
            AddIntegration(lobbySpawns, problems);
            // A new scene unloads unused assets; references taken before it would save as "none".
            AddRace(Need<FloorRaceProfile>(profilePath, problems), problems);
            if (!FloorRaceHudSetup.AddToOpenScene())
                problems.Add("The Floor Race HUD was not added (see the earlier error).");
            // Moves the match section (the host's Start button) into the kit's in-game menu.
            UiKitSetup.AddToOpenScene();
            LiftNetworkReadout();

            EditorSceneManager.SaveScene(scene, ScenePath);
            string ids = KitOfficeScene.GiveNetworkSceneIds(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string built = $"[Floor Race] Built {ScenePath}";
            return problems.Count == 0
                ? $"{built}. {ids}"
                : $"{built} with {problems.Count} {(problems.Count == 1 ? "problem" : "problems")}: {string.Join(" ", problems)} {ids}";
        }

        static void LiftNetworkReadout()
        {
            var menu = Object.FindAnyObjectByType<CloseTheDeal.UI.GameMenu>();
            var readout = menu != null ? menu.transform.Find("Hud/KitNetworkReadout") as RectTransform : null;
            if (readout != null)
            {
                readout.anchorMin = readout.anchorMax = readout.pivot = Vector2.one;
                readout.anchoredPosition = new Vector2(-16f, -16f);
                readout.sizeDelta = new Vector2(424f, 60f);
                var plate = readout.Find("Plate") as RectTransform;
                var tokens = AssetDatabase.LoadAssetAtPath<UiTokens>("Assets/_Project/UI/Tokens/UiTokens.asset");
                UiKitSetup.StyleReadoutPlate(plate, tokens);
            }
        }

        static MatchmakingProfile EnsureMatchmakingProfile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<MatchmakingProfile>(MatchmakingProfilePath);
            if (existing != null)
                return existing;

            if (!AssetDatabase.IsValidFolder("Assets/_Project/Profiles/Net"))
                AssetDatabase.CreateFolder("Assets/_Project/Profiles", "Net");
            var asset = ScriptableObject.CreateInstance<MatchmakingProfile>();
            AssetDatabase.CreateAsset(asset, MatchmakingProfilePath);
            GeneratedAssetGuard.MarkGenerated(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        static void EnsureMatchmakingSession(MatchDirector match)
        {
            if (match != null && match.GetComponent<MatchmakingSession>() == null)
                match.gameObject.AddComponent<MatchmakingSession>();
        }

        static FloorRaceProfile EnsureRaceProfile(List<string> problems)
        {
            var existing = AssetDatabase.LoadAssetAtPath<FloorRaceProfile>(RaceProfilePath);
            if (existing != null)
                return existing;

            FloorRaceProfile profile = FloorLayoutPreview.EnsureAsset<FloorRaceProfile>(RaceProfilePath);
            profile.Floors = FloorLayoutPreview.EnsureGenProfile();
            profile.Loot = new FloorRaceProfile.LootEntry[DefaultLoot.Length];
            for (int i = 0; i < DefaultLoot.Length; i++)
            {
                profile.Loot[i].Prefab = Load(ItemFolder + DefaultLoot[i].prefab + ".prefab", problems);
                profile.Loot[i].Weight = DefaultLoot[i].weight;
            }
            profile.ChairProp = Load(PropFolder + "Chair.prefab", problems);
            profile.MonitorProp = Load(PropFolder + "Monitor.prefab", problems);
            profile.CabinetProp = Load(PropFolder + "Cabinet.prefab", problems);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        static NetworkObject Load(string path, List<string> problems)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Floor Race] No networked prefab at {path}; that loot or prop slot is left empty.");
                problems.Add($"No networked prefab at {path}, so that loot or prop slot is empty.");
            }
            return prefab;
        }

        static T Need<T>(string path, List<string> problems) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                problems.Add($"No {typeof(T).Name} at {path}.");
            return asset;
        }

        static void AddCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            // The player camera takes this object over in play; without a listener here the scene is silent.
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(CameraAt, Quaternion.LookRotation(CameraLook - CameraAt));
        }

        static void AddStartingLoadout(List<string> problems)
        {
            if (Object.FindAnyObjectByType<StartingLoadout>() != null)
                return;

            var go = new GameObject("Starting Loadout");
            go.AddComponent<StartingLoadout>().Weapons = new[] { Need<WeaponDefinition>(PistolPath, problems) };
        }

        static void AddIntegration(Transform[] lobbySpawns, List<string> problems)
        {
            var go = new GameObject("Integration");
            go.AddComponent<SharedHands>();
            var guns = go.AddComponent<GunPickups>();
            var serialized = new SerializedObject(guns);
            GreyboxSceneSetup.SetReference(serialized, "_map", Need<GunPickupMap>(GunMapPath, problems));
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var flow = go.AddComponent<LobbyRunFlow>();
            var flowSo = new SerializedObject(flow);
            SerializedProperty spawns = flowSo.FindProperty("_lobbySpawns");
            spawns.arraySize = lobbySpawns.Length;
            for (int i = 0; i < lobbySpawns.Length; i++)
                spawns.GetArrayElementAtIndex(i).objectReferenceValue = lobbySpawns[i];
            flowSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddRace(FloorRaceProfile profile, List<string> problems)
        {
            var go = new GameObject(RaceObjectName);
            go.AddComponent<NetworkObject>();
            var builder = go.AddComponent<FloorBuilder>();
            var serializedBuilder = new SerializedObject(builder);
            GreyboxSceneSetup.SetReference(serializedBuilder, "_kit", Need<FloorKit>(FloorLayoutPreview.KitPath, problems));
            serializedBuilder.ApplyModifiedPropertiesWithoutUndo();

            var director = go.AddComponent<FloorRaceDirector>();
            var serialized = new SerializedObject(director);
            GreyboxSceneSetup.SetReference(serialized, "_profile", profile);
            GreyboxSceneSetup.SetReference(serialized, "_builder", builder);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
