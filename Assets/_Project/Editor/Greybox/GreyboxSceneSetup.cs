using CloseTheDeal.Combat;
using CloseTheDeal.Net;
using CloseTheDeal.Player;
using CloseTheDeal.Tower;
using CloseTheDeal.UI;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Multipass;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CloseTheDeal.Editor.Greybox
{
    /// <summary>Play-rig, Player.prefab, and tuning asset setup (respects GeneratedAssetGuard).</summary>
    public static class GreyboxSceneSetup
    {
        const string PrefabFolder = "Assets/_Project/Prefabs";
        const string PlayerPrefabPath = PrefabFolder + "/Player.prefab";
        const string ProfileFolder = "Assets/_Project/Profiles";
        const string MatchmakingProfilePath = ProfileFolder + "/Net/MatchmakingProfile.asset";
        const string MovementProfilePath = ProfileFolder + "/DefaultMovement.asset";
        const string AnimationProfilePath = ProfileFolder + "/DefaultAnimation.asset";
        const string PhysicsFolder = "Assets/_Project/Physics";
        const string PlayerPhysicsMaterialPath = PhysicsFolder + "/Frictionless.physicsMaterial";
        const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        const string PlayerLayerName = "Player";
        const string PropLayerName = "Prop";
        public const int PlayerLayer = 6;
        public const int PropLayer = 7;
        const int TickRate = 60;

        const float BodyHeight = 1.8f;
        const float BodyRadius = 0.35f;
        const float BodyMass = 80f;
        const float HipHeight = 0.9f;
        const string CharacterModelPath = "Assets/_Project/Art/Characters/STDMC/STDMC_Toon.prefab";

        /// <summary>Additively adds camera follow, spawn points, NetworkManager, Steam, and UI to the active scene (does not save).</summary>
        public static void EnsurePlayRig(Vector3 spawnA, Vector3 spawnB)
        {
            EnsureLayers();
            NetworkObject playerPrefab = EnsurePlayerPrefab();
            EnsurePlayerCamera();
            EnsureNetworkManager(playerPrefab, EnsureSpawn("SpawnA", spawnA), EnsureSpawn("SpawnB", spawnB));
            GreyboxUiSetup.Ensure(EnsureSteam());
        }

        [MenuItem("Seal the Deal/Greybox/Rebuild Player Prefab")]
        public static void RebuildPlayerPrefab()
        {
            EnsureLayers();
            RebuildPlayerPrefabIfOwned();
        }

        /// <summary>Rebuilds Player.prefab and the prop prefabs via GeneratedAssetGuard.</summary>
        [MenuItem("Seal the Deal/Greybox/Rebuild Everything")]
        public static void RebuildEverything()
        {
            EnsureLayers();
            RebuildPlayerPrefabIfOwned();
            GreyboxPropSetup.Ensure(true);
        }

        internal static void RebuildPlayerPrefabIfOwned()
        {
            if (GeneratedAssetGuard.MayOverwrite(PlayerPrefabPath))
                BuildPlayerPrefab();
        }

        static NetworkObject EnsurePlayerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existing == null)
                return BuildPlayerPrefab();

            if (existing.GetComponent<PlayerMotor>() == null)
                Debug.LogWarning("[Greybox] Player.prefab is from before PlayerMotor. Run Seal the Deal > Greybox > Rebuild Player Prefab.");

            return existing.GetComponent<NetworkObject>();
        }

        static NetworkObject BuildPlayerPrefab()
        {
            EnsureFolder("Assets/_Project", "Prefabs");
            MovementProfile movement = EnsureAsset<MovementProfile>(ProfileFolder, MovementProfilePath);
            PhysicsMaterial frictionless = EnsureFrictionlessMaterial();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (actions == null)
                Debug.LogError("[Greybox] Input actions asset missing at " + InputActionsPath);

            var root = new GameObject("Player") { layer = PlayerLayer };

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = BodyHeight;
            capsule.radius = BodyRadius;
            capsule.center = new Vector3(0f, BodyHeight * 0.5f, 0f);
            capsule.material = frictionless;

            var body = root.AddComponent<Rigidbody>();
            body.mass = BodyMass;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;

            Transform graphics = BuildGraphics(root.transform, out Transform leanPivot);

            var networkObject = root.AddComponent<NetworkObject>();
            var input = root.AddComponent<PlayerInputReader>();
            var motor = root.AddComponent<PlayerMotor>();

            var serializedNetworkObject = new SerializedObject(networkObject);
            SetBool(serializedNetworkObject, "_enablePrediction", true);
            SetEnum(serializedNetworkObject, "_predictionType", 1); // Rigidbody
            SetReference(serializedNetworkObject, "_graphicalObject", graphics);
            serializedNetworkObject.ApplyModifiedPropertiesWithoutUndo();

            var serializedInput = new SerializedObject(input);
            SetReference(serializedInput, "_actions", actions);
            serializedInput.ApplyModifiedPropertiesWithoutUndo();

            var serializedMotor = new SerializedObject(motor);
            SetReference(serializedMotor, "_profile", movement);
            SetInt(serializedMotor, "_groundMask", ~(1 << PlayerLayer));
            SetReference(serializedMotor, "_cameraTarget", graphics);
            SetReference(serializedMotor, "_hipPivot", leanPivot);
            serializedMotor.ApplyModifiedPropertiesWithoutUndo();

            AddAnimator(graphics, motor);
            GreyboxViewmodelSetup.AddTo(root, motor, actions);
            // After the ragdoll exists (AddAnimator), so its hit profile can be filled in.
            GreyboxHitsSetup.AddTo(root, GreyboxHitsSetup.EnsureProfile());

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            GeneratedAssetGuard.MarkGenerated(prefab);
            Debug.Log("[Greybox] Wrote " + PlayerPrefabPath);
            return prefab.GetComponent<NetworkObject>();
        }

        static Transform BuildGraphics(Transform root, out Transform leanPivot)
        {
            var graphics = new GameObject("Graphics") { layer = PlayerLayer };
            graphics.transform.SetParent(root, false);

            var lean = new GameObject("Lean") { layer = PlayerLayer };
            lean.transform.SetParent(graphics.transform, false);
            lean.transform.localPosition = new Vector3(0f, HipHeight, 0f);
            leanPivot = lean.transform;

            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);
            if (modelPrefab == null)
            {
                Debug.LogError("[Greybox] Character model missing at " + CharacterModelPath + "; the player has no visible body.");
                return graphics.transform;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, leanPivot);
            model.name = "Body";
            // The model prefab stands 1.8 m tall with its feet at its own origin, so dropping it
            // by the pivot's height puts the feet at the player's feet.
            // No turn is needed: the model prefab already faces +Z, the way the player moves.
            model.transform.localPosition = new Vector3(0f, -HipHeight, 0f);
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = PlayerLayer;

            return graphics.transform;
        }

        static void AddAnimator(Transform graphics, PlayerMotor motor)
        {
            var avatar = graphics.GetComponentInChildren<Animator>();
            if (avatar == null || avatar.avatar == null || !avatar.avatar.isHuman)
            {
                Debug.LogWarning("[Greybox] The character model has no humanoid Animator; the player will not be animated.");
                return;
            }

            var animator = graphics.gameObject.AddComponent<PlayerAnimator>();
            var serialized = new SerializedObject(animator);
            AnimationProfile profile = EnsureAsset<AnimationProfile>(ProfileFolder, AnimationProfilePath);
            SetReference(serialized, "_profile", profile);
            SetReference(serialized, "_motor", motor);
            SetReference(serialized, "_avatar", avatar);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // The ragdoll shows a physical body chasing the animator's pose; it runs straight after it.
            var ragdoll = graphics.gameObject.AddComponent<PlayerRagdoll>();
            var serializedRagdoll = new SerializedObject(ragdoll);
            SetReference(serializedRagdoll, "_profile", profile);
            SetReference(serializedRagdoll, "_animator", animator);
            SetReference(serializedRagdoll, "_avatar", avatar);
            SetInt(serializedRagdoll, "_solid", ~(1 << PlayerLayer));
            serializedRagdoll.ApplyModifiedPropertiesWithoutUndo();

            // Once the animation has a real crouch, the motor's stand-in (squashing the whole
            // body toward the feet) would squash a body that is already crouching.
            // PLAYER_MOVEMENT.md says to switch it off at that point.
            if (profile.HasCrouchClips)
            {
                var serializedMotor = new SerializedObject(motor);
                SetBool(serializedMotor, "_squashBodyWhenCrouched", false);
                serializedMotor.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static PhysicsMaterial EnsureFrictionlessMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PlayerPhysicsMaterialPath);
            if (existing != null)
                return existing;

            EnsureFolder("Assets/_Project", "Physics");
            var material = new PhysicsMaterial("Frictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(material, PlayerPhysicsMaterialPath);
            return material;
        }

        static void EnsurePlayerCamera()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<PlayerCamera>() == null)
                cam.gameObject.AddComponent<PlayerCamera>();
        }

        static Transform EnsureSpawn(string name, Vector3 position)
        {
            GameObject found = GameObject.Find(name);
            if (found != null)
                return found.transform;

            var spawn = new GameObject(name);
            spawn.transform.position = position;
            return spawn.transform;
        }

        static void EnsureNetworkManager(NetworkObject playerPrefab, Transform spawnA, Transform spawnB)
        {
            NetworkManager manager = Object.FindAnyObjectByType<NetworkManager>();
            if (manager == null)
            {
                var go = new GameObject("NetworkManager");
                manager = go.AddComponent<NetworkManager>();

                var transportManager = go.AddComponent<TransportManager>();
                var transport = go.AddComponent<global::FishySteamworks.FishySteamworks>();
                transportManager.Transport = transport;

                // Steam relays traffic between friends over the peer-to-peer socket, not an IP socket.
                var serialized = new SerializedObject(transport);
                SetBool(serialized, "_peerToPeer", true);
                SetInt(serialized, "_maximumClients", 7);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EnsureTeamSpawner(manager.gameObject, playerPrefab, spawnA, spawnB);
            EnsureTimeManager(manager.gameObject);
            EnsureMultipass(manager.gameObject);
        }

        static void EnsureMultipass(GameObject managerObject)
        {
            var steam = managerObject.GetComponent<global::FishySteamworks.FishySteamworks>();
            if (steam == null)
                steam = managerObject.AddComponent<global::FishySteamworks.FishySteamworks>();

            var local = managerObject.GetComponent<FishNet.Transporting.Tugboat.Tugboat>();
            if (local == null)
                local = managerObject.AddComponent<FishNet.Transporting.Tugboat.Tugboat>();

            var multipass = managerObject.GetComponent<Multipass>();
            if (multipass != null)
                return;

            multipass = managerObject.AddComponent<Multipass>();
            multipass.GlobalServerActions = false;
            var serialized = new SerializedObject(multipass);
            SerializedProperty transports = Find(serialized, "_transports");
            if (transports != null)
            {
                transports.arraySize = 2;
                transports.GetArrayElementAtIndex(0).objectReferenceValue = steam;
                transports.GetArrayElementAtIndex(1).objectReferenceValue = local;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var transportManager = managerObject.GetComponent<TransportManager>();
            var serializedManager = new SerializedObject(transportManager);
            SetReference(serializedManager, "Transport", multipass);
            serializedManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureTeamSpawner(GameObject managerObject, NetworkObject playerPrefab, Transform spawnA, Transform spawnB)
        {
            PlayerSpawner old = managerObject.GetComponent<PlayerSpawner>();
            if (old != null)
                Object.DestroyImmediate(old);

            TeamSpawner spawner = managerObject.GetComponent<TeamSpawner>();
            if (spawner == null)
            {
                spawner = managerObject.AddComponent<TeamSpawner>();
                spawner.FallbackSpawns = new[] { spawnA, spawnB };
            }

            if (spawner.PlayerPrefab == null)
                spawner.SetPlayerPrefab(playerPrefab);
        }

        static void EnsureTimeManager(GameObject managerObject)
        {
            TimeManager timeManager = managerObject.GetComponent<TimeManager>();
            if (timeManager != null)
            {
                if (timeManager.PhysicsMode != PhysicsMode.TimeManager)
                    Debug.LogWarning("[Greybox] The TimeManager's physics mode isn't TimeManager. Player prediction needs it; set it back in the Inspector unless that was deliberate.");
                return;
            }

            timeManager = managerObject.AddComponent<TimeManager>();
            var serialized = new SerializedObject(timeManager);
            SetEnum(serialized, "_physicsMode", (int)PhysicsMode.TimeManager);
            SetInt(serialized, "_tickRate", TickRate);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static SteamLobby EnsureSteam()
        {
            SteamLobby existing = Object.FindAnyObjectByType<SteamLobby>();
            GameObject go = existing != null ? existing.gameObject : new GameObject("Steam");
            if (go.GetComponent<SteamService>() == null)
                go.AddComponent<SteamService>();
            if (existing == null)
                existing = go.AddComponent<SteamLobby>();
            if (go.GetComponent<SteamPartyService>() == null)
                go.AddComponent<SteamPartyService>();
            var mm = go.GetComponent<SteamMatchmakingService>();
            if (mm == null)
                mm = go.AddComponent<SteamMatchmakingService>();
            var profile = AssetDatabase.LoadAssetAtPath<MatchmakingProfile>(MatchmakingProfilePath);
            if (profile != null)
            {
                var so = new SerializedObject(mm);
                SerializedProperty prop = so.FindProperty("_profile");
                if (prop != null && prop.objectReferenceValue == null)
                {
                    prop.objectReferenceValue = profile;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return existing;
        }

        internal static void EnsureLayers()
        {
            EnsureLayer(PlayerLayer, PlayerLayerName);
            EnsureLayer(PropLayer, PropLayerName);
            GreyboxViewmodelSetup.EnsureLayer();
        }

        internal static void EnsureLayer(int index, string name)
        {
            if (LayerMask.LayerToName(index) == name)
                return;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            SerializedProperty slot = layers.GetArrayElementAtIndex(index);
            if (!string.IsNullOrEmpty(slot.stringValue) && slot.stringValue != name)
            {
                Debug.LogError($"[Greybox] Layer {index} is already '{slot.stringValue}'; expected it free for '{name}'.");
                return;
            }

            slot.stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Greybox] Named layer {index} '{name}'.");
        }

        internal static T EnsureAsset<T>(string folder, string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
                return existing;

            EnsureFolder("Assets/_Project", folder.Substring(folder.LastIndexOf('/') + 1));
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            Debug.Log("[Greybox] Created " + path);
            return asset;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        internal static void SetBool(SerializedObject so, string field, bool value)
        {
            SerializedProperty p = Find(so, field);
            if (p != null) p.boolValue = value;
        }

        internal static void SetInt(SerializedObject so, string field, int value)
        {
            SerializedProperty p = Find(so, field);
            if (p != null) p.intValue = value;
        }

        internal static void SetFloat(SerializedObject so, string field, float value)
        {
            SerializedProperty p = Find(so, field);
            if (p != null) p.floatValue = value;
        }

        internal static void SetEnum(SerializedObject so, string field, int index)
        {
            SerializedProperty p = Find(so, field);
            if (p != null) p.enumValueIndex = index;
        }

        internal static void SetReference(SerializedObject so, string field, Object value)
        {
            SerializedProperty p = Find(so, field);
            if (p != null) p.objectReferenceValue = value;
        }

        static SerializedProperty Find(SerializedObject so, string field)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
                Debug.LogWarning($"[Greybox] {so.targetObject.GetType().Name} has no field '{field}'; set it by hand in the Inspector.");
            return p;
        }
    }
}
