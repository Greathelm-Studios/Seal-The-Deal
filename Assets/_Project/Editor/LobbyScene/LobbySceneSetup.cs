using System.IO;
using System.Text;
using CloseTheDeal.Combat;
using CloseTheDeal.Customisation;
using CloseTheDeal.Editor.Art;
using CloseTheDeal.Editor.Dev;
using CloseTheDeal.Editor.Greybox;
using CloseTheDeal.Editor.Lanes;
using CloseTheDeal.Editor.UI;
using CloseTheDeal.FloorRace;
using CloseTheDeal.Integration;
using CloseTheDeal.Items;
using CloseTheDeal.Lobby;
using CloseTheDeal.Tower;
using FishNet.Component.Transforming;
using FishNet.Object;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using L = CloseTheDeal.Editor.Lanes.LobbyLaneSetup;

namespace CloseTheDeal.Editor.LobbyScene
{
    /// <summary>Builds Lobby.unity: the double-height atrium with reception, two lift fronts, a rear balcony, a shooting range and a movement course. Layout: ArtSource/Kit/concepts/Lobby_Atrium.</summary>
    public static class LobbySceneSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game/Lobby.unity";
        const string RaceProfilePath = "Assets/_Project/Profiles/FloorRace/FloorRace.asset";
        const string GunMapPath = "Assets/_Project/Profiles/Integration/GunPickupMap.asset";
        const string ItemFolder = "Assets/_Project/Profiles/Items/";
        const string PropFolder = "Assets/_Project/Prefabs/Props/";
        const string KitMaterials = "Assets/_Project/Art/Kit/Materials/";
        const string LobbyMaterials = "Assets/_Project/Prefabs/Lobby/Materials/";
        const string FirmMaterials = LobbyMaterials + "Lobby_Firm";
        const string ProbeFolder = "Assets/_Project/Art/Look/Probes";

        // Plan metres: x from the west wall (0 to 48), z from the glass front (0 to 32). Unity z is minus plan z.
        // Looking in from the street (-Z), +X is on the left, so plan x is flipped once, in X().
        const float Bay = 4f;
        const int BaysX = 12, BaysZ = 8, HallBaysZ = 5, RoomBaysX = 4;
        const float Width = BaysX * Bay, Depth = BaysZ * Bay;
        const float SlabHeight = 4.5f, Soffit = 4.3f, WallThickness = 0.2f;
        const float RoofTop = 9f, RoofSoffit = 8.8f;
        const float BackZ = -Depth + WallThickness;
        // The two back rooms start here; the hall in front of them and the bay between them are double height.
        const float RoomFrontZ = -HallBaysZ * Bay;
        const float RoomWidth = RoomBaysX * Bay;
        // The lift wall and the balcony edge above it. The stairs are Stair_Straight_2m: 7.2 m run, 4.5 m rise.
        const float LiftZ = -28f, StairFootZ = -20.8f, StairInset = 0.1f, StairWidth = 2f;
        const float EntryFrom = 21f, EntryTo = 27f, DoorHeight = 2.6f;
        const float CounterTop = 1.1f;
        const float Eye = 1.65f;
        const float DeskZ = -18f, StandZ = -6.5f;
        const float SignZ = -8.55f, SignCentre = 3.31f, SignWidth = 4.4f, SignHeight = 0.8f;

        static readonly Color Navy = new(0.067f, 0.106f, 0.22f), Ink = new(0.29f, 0.33f, 0.41f), White = new(0.95f, 0.96f, 0.96f);

        // Room lights. URP has no bounce, so without these everything out of the sun sits in flat ambient grey.
        // Pool and wash values match KitOfficeScene's room pools so the two scenes read alike.
        static readonly Color PoolColour = new(1f, 0.9f, 0.74f), DeskColour = new(1f, 0.9f, 0.74f), BounceColour = new(1f, 0.98f, 0.95f);
        const float PoolY = 4.05f, PoolIntensity = 13f, PoolRange = 6f, PoolAngle = 100f;
        const float WashIntensity = 11f, WashRange = 6f, WashAngle = 80f, WashOffWall = 1.2f;
        // Upward lights stand in for light bouncing off the floor onto the ceiling: one per bay in the low rooms.
        const float BounceY = 0.15f, BounceIntensity = 2.2f, BounceRange = 6f, BounceAngle = 160f, BounceInner = 40f;
        // The hall is twice as high, so its lights hang from 8.5 m on an 8 m grid and are brighter to reach the floor.
        // Its upward lights start at balcony height so they light the roof without lighting players from below.
        const float HallLightY = 8.5f, HallPoolIntensity = 11f, HallRange = 11f, HallPoolAngle = 80f;
        const float HallBounceY = 4.4f, HallBounceIntensity = 3f, HallBounceRange = 8f;
        const float DeskIntensity = 66f, DeskAngle = 40f;
        // Underside of the hall's suspended ceiling panels, where its light strips sit.
        const float PanelUnderside = RoofSoffit - 0.22f;

        // The lobby's own look, on top of the shared office look (docs/systems/LOBBY.md, "Look").
        // The hall is high-key: more ambient than the office floors, a gentler sun through two storeys of glass.
        // Shade is cool, never grey: bright from above, deeper from below, so shapes out of the sun still have a top and an underside.
        static readonly Color ShadeSky = new(0.62f, 0.66f, 0.76f), ShadeSide = new(0.5f, 0.53f, 0.62f), ShadeGround = new(0.38f, 0.4f, 0.48f);
        static readonly Color SunColour = new(1f, 0.93f, 0.78f);
        const float SunIntensity = 3f;
        static readonly Color FloorColour = new(0.95f, 0.96f, 0.98f);
        const float FloorSmoothness = 0.8f;
        // The lobby's own grade over the office look: richer colour, blue-lifted darks, a little glow on lights.
        const string GradePath = "Assets/_Project/Art/Look/LobbyLook_Volume.asset";
        const float GradeSaturation = 10f, GradeContrast = 16f, GradeExposure = 0.45f, GradeBloom = 0.5f, GradeBloomThreshold = 1.1f, GradePriority = 10f;
        static readonly Vector4 GradeLift = new(0.99f, 0.99f, 1.02f, 0f);
        static readonly Color JointColour = new(0.82f, 0.86f, 0.92f), CarpetColour = new(0.2f, 0.29f, 0.5f), CeilingGlow = new(0.66f, 0.68f, 0.74f);
        // Accent pools pick places out of the shade; side washes fade the long walls from bright at the top.
        static readonly Color AccentColour = new(1f, 0.9f, 0.74f);
        const float AccentIntensity = 66f, AccentAngle = 46f, SideWashIntensity = 31f, SideWashAngle = 70f;
        // Reflection probes, as FloorReflections bakes them for KitOffice: boxes reach past the walls so the floor never mirrors sky.
        const float ProbeMargin = 0.4f, ProbeBlend = 0.2f, ProbeEye = 1f;
        const int ProbeResolution = 512;
        static Material _joint, _ceiling, _carpet, _floor;

        [MenuItem("Seal the Deal/Lobby/Build Scene")]
        static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Build Lobby Scene", "Stop Play Mode first.", "OK");
                return;
            }
            if (!GeneratedAssetGuard.MayOverwrite(ScenePath))
            {
                EditorUtility.DisplayDialog("Build Lobby Scene", "Lobby.unity has been edited by hand since the tool built it, so it was left alone.", "OK");
                return;
            }
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            if (exists && !EditorUtility.DisplayDialog("Build Lobby Scene", "Lobby.unity already exists. Rebuilding replaces everything in it.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Debug.Log(BuildAndSave());
        }

        /// <summary>Batch entry: -executeMethod CloseTheDeal.Editor.LobbyScene.LobbySceneSetup.BuildFromCommandLine [-lobbyOut folder] renders review PNGs when a folder is given.</summary>
        public static void BuildFromCommandLine()
        {
            if (!GeneratedAssetGuard.MayOverwrite(ScenePath))
            {
                Debug.LogError("[Lobby] Lobby.unity has been edited by hand since the tool built it; nothing built.");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log(BuildAndSave());
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-lobbyOut");
            if (at >= 0 && at + 1 < args.Length)
                Debug.Log(Capture(SceneManager.GetActiveScene(), args[at + 1]));
            EditorApplication.Exit(0);
        }

        /// <summary>Builds and saves the scene without asking. The menu item asks first.</summary>
        public static string BuildAndSave()
        {
            EnsureFolder("Assets/_Project/Scenes", "Game");
            EnsureFolder("Assets/_Project/Scenes", "Testing");
            L.EnsureCatalog();
            L.EnsureRules();
            L.EnsureAsset<SecretaryLines>(L.LinesPath, L.FillLines);
            L.PatchPlayerPrefab(L.EnsureCharacterPrefab(AssetDatabase.LoadAssetAtPath<OutfitCatalog>(L.CatalogPath)));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // A new scene unloads unused assets; references taken before it would save as "none".
            var rules = AssetDatabase.LoadAssetAtPath<LobbyRules>(L.RulesPath);
            var lines = AssetDatabase.LoadAssetAtPath<SecretaryLines>(L.LinesPath);
            var character = AssetDatabase.LoadAssetAtPath<GameObject>(L.CharacterPrefabPath);
            L.LoadMaterials();
            LoadLobbyMaterials();

            Transform root = new GameObject("Lobby").transform;
            Shell(root);
            Outside(root);
            Reception(root, rules, lines, character);
            LiftWall(root);
            Balcony(root);
            Tailor(root);
            Lounge(root);
            Furniture(root);
            Dressing(root);
            Range(root);
            Course(root);
            Typeset(root);
            Finish(root);
            Lights(root);
            AddCamera();

            GreyboxSceneSetup.EnsurePlayRig(new Vector3(23f, 0.1f, -2.25f), new Vector3(25f, 0.1f, -2.25f));
            Spawns();
            EditorSceneManager.SaveScene(scene, ScenePath);
            OfficeLook.Apply(askFirst: false);

            L.Systems(rules, lines);
            L.BuildUi(rules);
            ShootingLaneSetup.AddToOpenScene();
            PickupsLaneSetup.BuildPromptCanvas();
            AddGunPickups();
            UiKitSetup.AddToOpenScene();
            Look();
            string probes = Reflections(root);

            EditorSceneManager.SaveScene(scene, ScenePath);
            string ids = KitOfficeScene.GiveNetworkSceneIds(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GeneratedAssetGuard.MarkGenerated(AssetDatabase.LoadMainAssetAtPath(ScenePath));
            return $"[Lobby] Built {ScenePath}. {probes} {ids}";
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(KitMaterials + name + ".mat");

        static void LoadLobbyMaterials()
        {
            _joint = LobbyMaterial("Lobby_Joint", null, m =>
            {
                m.SetColor("_BaseColor", JointColour);
                m.SetFloat("_Smoothness", 0.4f);
            });
            _carpet = LobbyMaterial("Lobby_Carpet", null, m =>
            {
                m.SetColor("_BaseColor", CarpetColour);
                m.SetFloat("_Smoothness", 0.1f);
            });
            // The kit floor's grey marbling reads dull under this much light; the lobby's is one clean pale tone.
            _floor = LobbyMaterial("Lobby_Floor", Mat("Floor_Carpet"), m =>
            {
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", FloorColour);
                m.SetFloat("_Smoothness", FloorSmoothness);
            });
            // Nothing lights a ceiling from below in real time, so the lobby's glows a little by itself.
            _ceiling = LobbyMaterial("Lobby_Ceiling", Mat("Ceiling_Tile"), m =>
            {
                foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    m.SetTexture(map, null);
                m.DisableKeyword("_NORMALMAP");
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetColor("_BaseColor", TileColour);
                m.SetFloat("_Smoothness", TileSmoothness);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", CeilingGlow);
            });
        }

        const float PaperSmoothness = 0.6f, TileSmoothness = 0.12f, NavySmoothness = 0.45f;
        static readonly Color PaperColour = new(0.953f, 0.969f, 0.969f), TileColour = new(0.937f, 0.957f, 0.957f);
        static readonly string[] Printed = { "Poster_Stretching", "Cabinet_FirstAid", "Sign_Notice", "Vending_Machine", "Water_Server", "Slipper_Cabinet" };
        const float JambWidth = 0.2f, ClothSmoothness = 0.15f, MetalSmoothness = 0.55f, MetalMetallic = 0.5f;
        static readonly Color MetalColour = new(0.86f, 0.89f, 0.92f), ClothCobalt = new(0.14f, 0.31f, 0.73f), ClothGrey = new(0.6f, 0.65f, 0.72f);

        /// <summary>A kit material without its tiling maps, for lobby pieces whose own mapping smears them.</summary>
        static Material Plain(string name, string kit, System.Action<Material> tune = null)
            => LobbyMaterial(name, Mat(kit), m =>
            {
                // The smoothness mask goes too: its mottling is what reads as blotches on a lit wall.
                foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    m.SetTexture(map, null);
                m.DisableKeyword("_NORMALMAP");
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                tune?.Invoke(m);
            });

        static Material Flat(string name, string kit, Color colour, float smoothness)
            => Plain(name, kit, m =>
            {
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Smoothness", smoothness);
            });

        const string TowerGlass = "Assets/_Project/Art/Lobby/TowerGlass/";
        const float TowerGlassProud = 0.03f, TowerTileWidth = 6f, TowerTileHeight = 8f, TowerProbeFar = 3000f;
        const int TowerProbeResolution = 1024, TowerProbeImportance = 10;

        /// <summary>The tower over the back rooms as a glass curtain wall: a quad on each face, and a probe holding the sky it mirrors.</summary>
        /// <remarks>Runs after the metal swap: the tower keeps the kit's brushed aluminium, which reads as cladding at this size.</remarks>
        static void Tower(Transform root)
        {
            Transform tower = root.Find("Outside/Our tower above");
            var wide = AssetDatabase.LoadAssetAtPath<Material>(TowerGlass + "TowerGlass_Wide.mat");
            var narrow = AssetDatabase.LoadAssetAtPath<Material>(TowerGlass + "TowerGlass_Narrow.mat");
            if (tower == null || wide == null || narrow == null)
                return;
            tower.GetComponent<MeshRenderer>().sharedMaterial = Mat("Frame_Aluminium");
            Vector3 size = tower.lossyScale;
            foreach ((Material glass, float run) in new[] { (wide, size.x), (narrow, size.z) })
                foreach (string map in new[] { "_BaseMap", "_MetallicGlossMap" })
                    glass.SetTextureScale(map, new Vector2(run / TowerTileWidth, size.y / TowerTileHeight));

            Transform wall = L.Group(tower, "Curtain wall");
            float z = 0.5f + TowerGlassProud / size.z, x = 0.5f + TowerGlassProud / size.x;
            foreach ((string name, Vector3 at, float yaw, Material glass) in new[]
            {
                ("South", new Vector3(0f, 0f, -z), 0f, wide), ("North", new Vector3(0f, 0f, z), 180f, wide),
                ("West", new Vector3(-x, 0f, 0f), 90f, narrow), ("East", new Vector3(x, 0f, 0f), -90f, narrow),
            })
            {
                GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.name = name;
                Object.DestroyImmediate(face.GetComponent<Collider>());
                face.transform.SetParent(wall, false);
                face.transform.localPosition = at;
                face.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var renderer = face.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = glass;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            }

            var go = new GameObject("Tower reflection");
            go.transform.SetParent(tower.parent, false);
            go.transform.position = tower.position;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.resolution = TowerProbeResolution;
            probe.hdr = true;
            probe.boxProjection = false;
            probe.size = size + Vector3.one * 2f;
            probe.importance = TowerProbeImportance;
            probe.farClipPlane = TowerProbeFar;
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(TowerGlass + "TowerReflection.exr");
        }

        /// <summary>Last pass over the built lobby: clean metal everywhere, and a jamb closing the slot at each end of every window.</summary>
        static void Finish(Transform root)
        {
            // The kit's brushed aluminium smears into streaks on every piece here, so the lobby uses a plain one.
            Swap(root, Mat("Frame_Aluminium"), Plain("Lobby_Aluminium", "Frame_Aluminium", m =>
            {
                m.SetColor("_BaseColor", MetalColour);
                m.SetFloat("_Metallic", MetalMetallic);
                m.SetFloat("_Smoothness", MetalSmoothness);
            }));

            // Walls, ceiling tiles and navy trim: one clean tone each, at the smoothness their kit masks average.
            Material paper = Flat("Lobby_Paper", "Wall_PaperWhite", PaperColour, PaperSmoothness);
            Swap(root, Mat("Wall_PaperWhite"), paper);
            Swap(root, Mat("Ceiling_Tile"), Flat("Lobby_Tile", "Ceiling_Tile", TileColour, TileSmoothness));
            Swap(root, Mat("Trim_Navy"), Flat("Lobby_Navy", "Trim_Navy", Navy, NavySmoothness));
            Tower(root);

            // Printed faces (KitSigns labels) for the pieces whose placement does not add them itself.
            foreach (Transform piece in root.GetComponentsInChildren<Transform>())
                if (System.Array.IndexOf(Printed, piece.name) >= 0 && PrefabUtility.GetNearestPrefabInstanceRoot(piece.gameObject) == piece.gameObject)
                    KitSigns.Decorate(piece.gameObject, piece.name);

            // A window's frame stops 0.2 m short of each end of its bay; without a jamb the wall is open there.
            Material pier = paper;
            foreach (Transform window in root.GetComponentsInChildren<Transform>())
            {
                if (!window.name.StartsWith("Window_"))
                    continue;
                MeshRenderer sill = null;
                foreach (MeshRenderer r in window.GetComponentsInChildren<MeshRenderer>())
                    if (r.name.EndsWith("_Sill"))
                        sill = r;
                if (sill == null)
                    continue;
                float width = window.name.Contains("2m") ? 2f : Bay;
                float z = window.InverseTransformPoint(sill.bounds.center).z;
                foreach (float x in new[] { JambWidth * 0.5f, width - JambWidth * 0.5f })
                    L.Box(window, "Window jamb", new Vector3(x, 0f, z), new Vector3(JambWidth, Soffit, WallThickness), pier, false);
            }
        }

        // Sign faces are white animated screens: aqua waves, bubbles and a glass sheen behind the builder's dark text.
        const string ScreenShader = "Close the Deal/Animated/Lobby Screen";
        // The firm band is the foot of the sign, behind its caption; the waves sit above it.
        const float FirmBand = 0.3f, FirmWaves = 0.55f;
        const float ScreenGlowLift = 0.3f, FirmTextShade = 0.6f, NameWaves = 0.3f, ReadingWaves = 0.14f;
        static readonly Color ScreenDeep = new(0.94f, 0.97f, 0.99f), ScreenGlow = new(0.25f, 0.8f, 1f);
        // The share of each reading screen above its cyan rule, which the title bar fills.
        const float RulesHeader = 0.3f, DirectoryHeader = 0.234f;
        static readonly Vector2 PlateFace = new(3.73f, 0.73f), DirectoryFace = new(1.83f, 2.03f), RulesFace = new(2.9f, 1.7f), FirmFace = new(4.32f, 0.72f);

        /// <summary>A screen material for one sign face. Size and centre are the face's, in the model's own metres.</summary>
        static Material ScreenMaterial(string name, Vector2 size, Vector2 centre, float waves, Color deep, Color glow, float header = 0f, float band = 0f, Color bandColour = default)
            => LobbyMaterial(name, null, m =>
            {
                m.shader = Shader.Find(ScreenShader);
                m.SetColor("_Deep", deep);
                m.SetColor("_Glow", glow);
                m.SetVector("_Size", size);
                m.SetVector("_Centre", centre);
                m.SetFloat("_WaveHeight", waves);
                m.SetFloat("_Header", header);
                m.SetFloat("_Band", band);
                m.SetColor("_BandColor", bandColour);
            });

        /// <summary>A material only the lobby uses, rewritten on each build unless someone has edited it since.</summary>
        static Material LobbyMaterial(string name, Material source, System.Action<Material> tune)
        {
            string path = LobbyMaterials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && !GeneratedAssetGuard.MayOverwrite(path))
                return material;
            if (material == null)
            {
                material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            else if (source != null)
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            tune(material);
            EditorUtility.SetDirty(material);
            GeneratedAssetGuard.MarkGenerated(material);
            return material;
        }

        static void Swap(Transform under, Material from, Material to)
        {
            foreach (MeshRenderer r in under.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == from)
                    {
                        mats[i] = to;
                        changed = true;
                    }
                if (changed)
                    r.sharedMaterials = mats;
            }
        }

        /// <summary>The lobby's own shade colour, sun and grade, set over the shared office look for this scene only. Apply Office Look undoes the first two until the next build.</summary>
        static void Look()
        {

            RenderSettings.ambientSkyColor = ShadeSky;
            RenderSettings.ambientEquatorColor = ShadeSide;
            RenderSettings.ambientGroundColor = ShadeGround;
            if (RenderSettings.sun != null)
            {
                RenderSettings.sun.intensity = SunIntensity;
                RenderSettings.sun.color = SunColour;
            }

            var volume = new GameObject("Lobby Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = GradePriority;
            volume.sharedProfile = Grade();
            DynamicGI.UpdateEnvironment();
        }

        static VolumeProfile Grade()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GradePath);
            if (profile != null && !GeneratedAssetGuard.MayOverwrite(GradePath))
                return profile;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, GradePath);
            }
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                VolumeComponent old = profile.components[i];
                profile.components.RemoveAt(i);
                if (old != null)
                    Object.DestroyImmediate(old, true);
            }

            var colour = GradePart<ColorAdjustments>(profile);
            colour.saturation.Override(GradeSaturation);
            colour.contrast.Override(GradeContrast);
            colour.postExposure.Override(GradeExposure);
            GradePart<LiftGammaGain>(profile).lift.Override(GradeLift);
            var bloom = GradePart<Bloom>(profile);
            bloom.intensity.Override(GradeBloom);
            bloom.threshold.Override(GradeBloomThreshold);
            EditorUtility.SetDirty(profile);
            GeneratedAssetGuard.MarkGenerated(profile);
            return profile;
        }

        static T GradePart<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T part = profile.Add<T>(true);
            part.name = typeof(T).Name;
            // VolumeProfile.Add creates the component only in memory; attach as sub-asset to persist.
            AssetDatabase.AddObjectToAsset(part, profile);
            return part;
        }

        /// <summary>Bakes one box-projected probe per space so the polished floor mirrors the room instead of the sky.</summary>
        static string Reflections(Transform root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                // Networked things move (loose props, targets), so they stay out of the baked picture.
                if (renderer.GetComponentInParent<NetworkObject>() != null)
                    continue;
                GameObject go = renderer.gameObject;
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.ReflectionProbeStatic);
            }

            (string name, Vector3 min, Vector3 max)[] spaces =
            {
                ("Hall", new Vector3(0f, 0f, RoomFrontZ), new Vector3(Width, RoofSoffit, 0f)),
                ("Lifts", new Vector3(RoomWidth, 0f, LiftZ), new Vector3(Width - RoomWidth, RoofSoffit, RoomFrontZ)),
                ("Balcony", new Vector3(RoomWidth, SlabHeight, -Depth), new Vector3(Width - RoomWidth, RoofSoffit, LiftZ)),
                ("Security", new Vector3(Width - RoomWidth, 0f, -Depth), new Vector3(Width, Soffit, RoomFrontZ)),
                ("Wellness", new Vector3(0f, 0f, -Depth), new Vector3(RoomWidth, Soffit, RoomFrontZ)),
            };
            if (!AssetDatabase.IsValidFolder(ProbeFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Look", "Probes");
            Transform group = L.Group(root, "Reflection Probes");
            int baked = 0;
            foreach (var space in spaces)
            {
                Vector3 centre = (space.min + space.max) * 0.5f;
                var go = new GameObject("Reflection Probe " + space.name);
                go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(centre.x, space.min.y + ProbeEye, centre.z);
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                probe.boxProjection = true;
                probe.center = centre - go.transform.localPosition;
                probe.size = space.max - space.min + Vector3.one * (2f * ProbeMargin);
                probe.blendDistance = ProbeBlend;
                probe.resolution = ProbeResolution;
                probe.hdr = true;
                string path = $"{ProbeFolder}/Lobby_{space.name}.exr";
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                baked++;
            }
            return $"Baked {baked} of {spaces.Length} reflection probes.";
        }


        static float X(float planX) => Width - planX;

        /// <summary>A point given by plan x, with height and Unity z as they are.</summary>
        static Vector3 P(float planX, float y, float z) => new(Width - planX, y, z);

        /// <summary>A kit prop whose pivot is its bottom centre, at plan x and z. Yaw is Unity's.</summary>
        static GameObject Prop(Transform parent, string piece, float planX, float planZ, float yaw = 0f) => L.Kit(parent, piece, X(planX), 0f, -planZ, yaw);

        static GameObject Box(Transform parent, string name, Vector3 planFootprint, Vector3 size, Material material, bool solid = true)
            => L.Box(parent, name, P(planFootprint.x, planFootprint.y, planFootprint.z), size, material, solid);

        /// <summary>Wall text at plan x. Yaw is Unity's: 180 reads from the street side, 90 on the range's end wall, -90 on the course's.</summary>

        // Lobby type: the project's three faces. Display for big wall and sign names, UI for headings and reading text, mono for codes.
        const string FontFolder = "Assets/_Project/UI/Fonts/";
        const string DisplayFont = "SairaExpanded-Light SDF.asset", UiFont = "ArchivoSemiExpanded-Regular SDF.asset";
        const string UiBoldFont = "ArchivoSemiExpanded-Medium SDF.asset", MonoFont = "MartianMono-Light SDF.asset";
        const float DisplayFrom = 2.9f, HeadingFrom = 1.9f, DisplayTracking = 6f, HeadingTracking = 8f, MonoTracking = 10f, AutoSizeFloor = 0.5f;
        static readonly Color Aqua = new(0.04f, 0.5f, 0.64f);

        static TMP_FontAsset Font(string file) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + file);

        /// <summary>Gives every label still in TMP's default face a role by its size. Labels that already chose a font are left alone.</summary>
        static void Typeset(Transform root)
        {
            TMP_FontAsset display = Font(DisplayFont), ui = Font(UiFont), bold = Font(UiBoldFont);
            foreach (TextMeshPro label in root.GetComponentsInChildren<TextMeshPro>(true))
            {
                bool code = _codeLines.Contains(label);
                if (label.font != TMP_Settings.defaultFontAsset && !code)
                    continue;
                // Pale text is on a screen: it glows, and white type fades to aqua at its foot like lit glass.
                if (label.color.grayscale > ScreenTextFrom)
                {
                    if (!code)
                    {
                        label.enableVertexGradient = true;
                        label.colorGradient = new VertexGradient(Color.white, Color.white, TypeFoot, TypeFoot);
                    }
                    label.ForceMeshUpdate();
                    _glowing.Add(label);
                }
                if (code)
                    continue;
                float size = label.fontSize;
                if (size < HeadingFrom)
                {
                    label.font = ui;
                    continue;
                }
                bool big = size >= DisplayFrom;
                label.font = big ? display : bold;
                label.characterSpacing = big ? DisplayTracking : HeadingTracking;
                label.fontStyle |= FontStyles.UpperCase;
                // The display face is a light cut: on a white screen it needs the extra weight to read across the hall.
                if (big)
                    label.fontStyle |= FontStyles.Bold;
                // Wide faces: a long name shrinks to its box instead of running off the sign.
                label.enableAutoSizing = true;
                label.fontSizeMax = size;
                label.fontSizeMin = size * AutoSizeFloor;
            }

            foreach (TextMeshPro label in _glowing)
                label.fontSharedMaterial = GlowMaterial(label.font);
            _glowing.Clear();
            _codeLines.Clear();
        }

        const float ScreenTextFrom = 0.6f, GlowOuter = 0.55f, GlowPower = 0.75f, GlowAlpha = 0.55f;
        static readonly Color TypeFoot = new(0.62f, 0.9f, 1f), TypeGlow = new(0.3f, 0.85f, 1f, GlowAlpha);
        static readonly System.Collections.Generic.List<TextMeshPro> _glowing = new(), _codeLines = new();

        /// <summary>The font's own material with a soft aqua glow, so screen text reads as lit, not printed.</summary>
        static Material GlowMaterial(TMP_FontAsset font)
            => LobbyMaterial("Lobby_Type_" + font.name.Replace(" SDF", "").Replace(" ", ""), font.material, m =>
            {
                m.shader = Shader.Find("TextMeshPro/Distance Field");
                m.EnableKeyword("GLOW_ON");
                m.SetColor("_GlowColor", TypeGlow);
                m.SetFloat("_GlowOffset", 0f);
                m.SetFloat("_GlowInner", 0f);
                m.SetFloat("_GlowOuter", GlowOuter);
                m.SetFloat("_GlowPower", GlowPower);
            });

        const float PlateWidth = 3.4f, PlateCentre = 3.3f, PlateNameUp = 0.08f, PlateRuleDown = 0.15f, PlateCodeDown = 0.27f;
        const float PlateNameSize = 0.42f, PlateCodeSize = 0.1f, RuleThickness = 0.008f, RuleOffWall = 0.016f, TextOffWall = 0.02f;

        /// <summary>A room's name on a navy plate on its back wall: name, cyan rule and a code line.</summary>
        static void RoomPlate(Transform parent, string name, string code, float planX)
            => PlateText(parent, parent, name, code, planX, PlateCentre, BackZ);

        /// <summary>The plate goes under <paramref name="plateParent"/> so a material swap on the text's parent leaves it navy.</summary>
        static void PlateText(Transform parent, Transform plateParent, string name, string code, float planX, float centre, float wallZ)
        {
            Swap(L.Kit(plateParent, "Sign_Room_Header", X(planX), centre, wallZ).transform, Mat("Trim_Navy"),
                ScreenMaterial("Lobby_Screen_Plate", PlateFace, Vector2.zero, NameWaves, ScreenDeep, ScreenGlow));
            Text(parent, name, new Vector3(planX, centre + PlateNameUp, wallZ + TextOffWall), PlateNameSize, Navy, new Vector2(PlateWidth, 0.5f));
            Box(parent, "Plate rule", new Vector3(planX, centre - PlateRuleDown, wallZ + RuleOffWall), new Vector3(PlateWidth, RuleThickness, 0.004f), L._cyan, false);
            Code(parent, code, new Vector3(planX, centre - PlateCodeDown, wallZ + TextOffWall), PlateCodeSize, Aqua, new Vector2(PlateWidth, 0.2f));
        }

        /// <summary>A small tracked code line in the mono face, in plan coordinates like <see cref="Text"/>.</summary>
        static TextMeshPro Code(Transform parent, string text, Vector3 at, float size, Color colour, Vector2 box, float yaw = 180f, TextAlignmentOptions align = TextAlignmentOptions.Center)
            => Mono(Text(parent, text, at, size, colour, box, yaw, align));

        static TextMeshPro Mono(TextMeshPro label)
        {
            label.font = Font(MonoFont);
            _codeLines.Add(label);
            label.characterSpacing = MonoTracking;
            label.fontStyle |= FontStyles.UpperCase;
            return label;
        }

        static TextMeshPro Text(Transform parent, string text, Vector3 at, float size, Color colour, Vector2 box, float yaw = 180f, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            TextMeshPro label = L.Label(parent, text, P(at.x, at.y, at.z), size, colour, align, box);
            label.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return label;
        }

        // The skylight: a glass roof over the middle of the hall, four bays wide and four deep.
        const int SkyFromX = 4, SkyToX = 8, SkyFromZ = 1, SkyToZ = 5;
        const float SkyFrame = 0.15f;

        const int FeatureFromZ = 3;
        // Dressing that breaks up the hall: columns on the skylight's edges, pools under it, screens, ribbons and pendants.
        const float ColumnInset = 0.4f, PoolFrontZ = -9.5f, PoolAcross = 4f, PoolLip = 0.6f, ScreenZ = -8.4f, RibbonLength = 16f, RibbonCentre = 1.91f;
        const float RibbonFromZ = -2f, RibbonLift = 0.003f, PendantSpread = 1.1f, LightboxZ = -8.2f, LightboxWidth = 3.6f, SignZ0 = -0.45f;

        static bool InSkylight(int i, int j) => i >= SkyFromX && i < SkyToX && j >= SkyFromZ && j < SkyToZ;

        static bool InRoom(int i, int j) => j >= HallBaysZ && (i < RoomBaysX || i >= BaysX - RoomBaysX);

        static void Shell(Transform root)
        {
            Transform floor = L.Group(root, "Floor"), ceiling = L.Group(root, "Ceiling"), walls = L.Group(root, "Walls"), lights = L.Group(root, "Ceiling lights");
            float[] strip = { 1.25f, 2.75f };
            for (int i = 0; i < BaysX; i++)
            {
                float x = i * Bay;
                for (int j = 0; j < BaysZ; j++)
                {
                    float z = -j * Bay;
                    L.Kit(floor, "Slab_4x4", x, 0f, z);
                    if (InRoom(i, j))
                    {
                        L.Kit(ceiling, "Slab_4x4", x, SlabHeight, z);
                        foreach (float ox in strip)
                        foreach (float oz in strip)
                            L.Kit(lights, "Ceiling_LightStrip", x + ox, Soffit, z - oz);
                        continue;
                    }
                    if (InSkylight(i, j))
                        continue;
                    L.Kit(ceiling, "Slab_4x4", x, RoofTop, z);
                    L.Kit(ceiling, "Ceiling_Panel_4x4", x, RoofSoffit, z);
                    foreach (float ox in strip)
                        L.Kit(lights, "Ceiling_LightStrip", x + ox, PanelUnderside, z - Bay * 0.5f);
                }

                // The street front: two storeys of glass, with the open entrance between two solid piers.
                if (x + Bay <= EntryFrom || x >= EntryTo)
                    L.Kit(walls, "Window_4m", x, 0f, 0f);
                L.Kit(walls, "Window_4m", x, SlabHeight, 0f);

                L.Kit(walls, "Wall_Solid_4m", x, 0f, BackZ);
                bool logoWall = x >= EntryFrom - 1f && x < EntryTo;
                L.Kit(walls, logoWall ? "Wall_Solid_4m_Cobalt" : "Wall_Solid_4m", x, SlabHeight, BackZ);
            }

            // The windows are 4 m, so the 6 m entrance leaves 1 m each side: a solid pier fills it.
            float pier = EntryFrom - 5 * Bay;
            L.Box(walls, "Entrance pier", new Vector3(EntryFrom - pier * 0.5f, 0f, -WallThickness * 0.5f), new Vector3(pier, Soffit, WallThickness), L._paper);
            L.Box(walls, "Entrance pier", new Vector3(EntryTo + pier * 0.5f, 0f, -WallThickness * 0.5f), new Vector3(pier, Soffit, WallThickness), L._paper);

            foreach (float y in new[] { 0f, SlabHeight })
            for (int j = 0; j < BaysZ; j++)
            {
                // The two back rooms look out through glass on their outer side at ground level.
                // Towards the back of the hall each side wall carries a feature two bays wide: lit niches below, cobalt above.
                bool feature = j >= FeatureFromZ && j < HallBaysZ;
                string side = j >= HallBaysZ ? (y == 0f ? "Window_4m" : "Wall_Solid_4m")
                    : feature ? (y == 0f ? "Wall_Niche_4m" : "Wall_Solid_4m_Cobalt") : "Wall_Solid_4m";
                L.Kit(walls, side, 0f, y, -(j + 1) * Bay, -90f);
                L.Kit(walls, side, Width, y, -j * Bay, 90f);
                if (j < HallBaysZ)
                    continue;
                // The rooms' inner walls, and the sides of the bay between them above the rooms.
                L.Kit(walls, "Wall_Solid_4m", Width - RoomWidth, y, -(j + 1) * Bay, -90f);
                L.Kit(walls, "Wall_Solid_4m", RoomWidth, y, -j * Bay, 90f);
            }

            // Wall pieces are 4.3 m and storeys 4.5 m: where no slab sits between them, a band closes the gap.
            float hall = -RoomFrontZ, gap = SlabHeight - Soffit;
            L.Box(walls, "Storey band", new Vector3(Width * 0.5f, Soffit, -WallThickness * 0.5f), new Vector3(Width, gap, WallThickness), L._paper);
            L.Box(walls, "Storey band", new Vector3(WallThickness * 0.5f, Soffit, -hall * 0.5f), new Vector3(WallThickness, gap, hall), L._paper);
            L.Box(walls, "Storey band", new Vector3(Width - WallThickness * 0.5f, Soffit, -hall * 0.5f), new Vector3(WallThickness, gap, hall), L._paper);

            RoomFronts(walls);
            Skylight(ceiling);
            Swap(walls, Mat("Trim_Navy"), _joint);
            Swap(ceiling, Mat("Ceiling_Tile"), _ceiling);
            Swap(floor, Mat("Floor_Carpet"), _floor);
        }

        /// <summary>Glass over the hole in the hall roof, with a lining round its edge and bars between the panes that throw shadows on the floor.</summary>
        const float ScreenPanel = 2.2f, SofaFrontRow = 3.55f, SofaBackRow = 8.45f, SofaSideX = 45.3f;

        static void Dressing(Transform root)
        {
            Transform dressing = L.Group(root, "Dressing");
            float left = SkyFromX * Bay, right = SkyToX * Bay;

            // Columns stand just outside the skylight, so their shadows fall across the lit floor.
            foreach (float x in new[] { left - ColumnInset, right + ColumnInset })
            foreach (float z in new[] { -SkyFromZ * Bay, -(SkyFromZ + 2) * Bay })
                L.Kit(dressing, "Column_Graphic_Tall", x, 0f, z);

            // A reflecting pool each side of the aisle, under the glass, long side to the aisle.
            L.Kit(dressing, "Pool_Raised_8x4", left + PoolAcross, 0f, PoolFrontZ, 90f);
            L.Kit(dressing, "Pool_Raised_8x4", right - PoolAcross, 0f, PoolFrontZ - 2f * Bay, -90f);

            // Screens between the front zones and the desks behind them.
            L.Kit(dressing, "Partition_Fluted_4m", left - 5f, 0f, ScreenZ);
            L.Kit(dressing, "Partition_Fluted_4m", right + 1f, 0f, ScreenZ);
            L.Kit(dressing, "Partition_Louvre_4m", 2f, 0f, ScreenZ - 2.6f);
            L.Kit(dressing, "Partition_Louvre_4m", Width - 6f, 0f, ScreenZ - 2.6f);

            // Ribbons lead from the front to each room's door: on the floor, and under the roof beside the skylight.
            foreach (float door in new[] { 10f, Width - 10f })
            {
                L.Kit(dressing, "Ribbon_Floor_16m", door + RibbonCentre, RibbonLift, RibbonFromZ, 90f);
                L.Kit(dressing, "Ribbon_Ceiling_16m", (door < Width * 0.5f ? door - 2f : door + 2f) + RibbonCentre, PanelUnderside, RibbonFromZ, 90f);
            }

            // Wave lightboxes and zone letters on the long side walls.
            float face = WallThickness + 0.01f;
            KitSigns.Decorate(L.Kit(dressing, "Lightbox_Wall_Wave", face, 0f, LightboxZ, 90f), "Lightbox_Wall_Wave");
            KitSigns.Decorate(L.Kit(dressing, "Lightbox_Wall_Wave", Width - face, 0f, LightboxZ - LightboxWidth, -90f), "Lightbox_Wall_Wave");
            L.Kit(dressing, "Sign_Zone_L", face, 0f, SignZ0, 90f);
            L.Kit(dressing, "Sign_Zone_R", Width - face, 0f, SignZ0 - 3.3f, -90f);

            // Pendants over the places people stop, hung from the roof outside the skylight.
            foreach (Vector3 at in new[] { P(5f, 0f, -6f), P(43f, 0f, -6f), P(14f, 0f, -14.6f), P(34f, 0f, -14.6f) })
            for (int i = 0; i < 3; i++)
            {
                float turn = i * 120f * Mathf.Deg2Rad;
                L.Kit(dressing, "Pendant_Sphere", at.x + Mathf.Cos(turn) * PendantSpread, PanelUnderside, at.z + Mathf.Sin(turn) * PendantSpread);
            }

            foreach (float x in new[] { 1.2f, Width - 1.2f })
            foreach (float z in new[] { -13f, -19f })
                L.Kit(dressing, "Planter_Box", x, 0f, z, x < Width * 0.5f ? 90f : -90f);
            foreach (float x in new[] { EntryFrom - 1.6f, EntryTo + 1.6f })
                L.Kit(dressing, "Planter_Box", x, 0f, -0.8f);
            foreach (float x in new[] { left + PoolAcross * 0.5f, right - PoolAcross * 0.5f })
                L.Kit(dressing, "Planter_Box", x, 0f, PoolFrontZ + 0.7f);

            Trim(L.Group(root, "Wall and ceiling trim"));
        }

        const float CorniceHeight = 0.2f;

        /// <summary>Skirting, pilasters and cornices on the hall's two long walls, and a coffer round every ceiling bay.</summary>
        static void Trim(Transform trim)
        {
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? WallThickness : Width - WallThickness;
                float yaw = side == 0 ? 90f : -90f;
                for (int j = 0; j < HallBaysZ; j++)
                {
                    float mid = -(j + 0.5f) * Bay;
                    L.Kit(trim, "Wall_Skirting_Lobby_4m", x, 0f, mid, yaw);
                    L.Kit(trim, "Wall_Cornice_Lobby_4m", x, Soffit, mid, yaw);
                    L.Kit(trim, "Wall_Cornice_Lobby_4m", x, PanelUnderside - CorniceHeight, mid, yaw);
                    if (j > 0)
                        L.Kit(trim, "Wall_Pilaster_Lobby", x, 0f, -j * Bay, yaw);
                }
            }

            for (int i = 0; i < BaysX; i++)
            for (int j = 0; j < BaysZ; j++)
                if (!InRoom(i, j) && !InSkylight(i, j))
                    L.Kit(trim, "Ceiling_Coffer_4x4", (i + 0.5f) * Bay, PanelUnderside, -(j + 0.5f) * Bay);

            // The coffers hang between the hall's downlights and the floor; they must not cut the light pools up.
            foreach (Renderer r in trim.GetComponentsInChildren<Renderer>())
                if (r.transform.parent.name.Contains("Ceiling_Coffer"))
                    r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Skylight(Transform ceiling)
        {
            float x0 = SkyFromX * Bay, x1 = SkyToX * Bay, z0 = -SkyFromZ * Bay, z1 = -SkyToZ * Bay;
            float across = x1 - x0, deep = z0 - z1, midX = (x0 + x1) * 0.5f, midZ = (z0 + z1) * 0.5f, lining = RoofTop - PanelUnderside;
            Transform sky = L.Group(ceiling, "Skylight");
            L.Box(sky, "Skylight glass", new Vector3(midX, RoofTop - 0.05f, midZ), new Vector3(across, 0.05f, deep), L._glass, false);
            foreach (float x in new[] { x0, x1 })
                L.Box(sky, "Skylight lining", new Vector3(x, PanelUnderside, midZ), new Vector3(SkyFrame, lining, deep + SkyFrame), _joint, false);
            foreach (float z in new[] { z0, z1 })
                L.Box(sky, "Skylight lining", new Vector3(midX, PanelUnderside, z), new Vector3(across + SkyFrame, lining, SkyFrame), _joint, false);
            for (float x = x0 + Bay * 0.5f; x < x1; x += Bay * 0.5f)
                L.Box(sky, "Skylight bar", new Vector3(x, RoofTop - lining * 0.5f, midZ), new Vector3(SkyFrame, lining * 0.5f, deep), _joint, false);
            for (float z = z0 - Bay; z > z1; z -= Bay)
                L.Box(sky, "Skylight bar", new Vector3(midX, RoofTop - lining * 0.5f, z), new Vector3(across, lining * 0.5f, SkyFrame), _joint, false);
        }

        /// <summary>The rooms' walls onto the hall: Security solid, Wellness glass, each with a 4 m doorway, and a cobalt wall above both.</summary>
        static void RoomFronts(Transform walls)
        {
            float security = Width - RoomWidth;
            L.Kit(walls, "Wall_Solid_2m", security, 0f, RoomFrontZ);
            L.Kit(walls, "Wall_Solid_2m", security + 6f, 0f, RoomFrontZ);
            L.Kit(walls, "Wall_Solid_4m", security + 8f, 0f, RoomFrontZ);
            L.Kit(walls, "Wall_Solid_4m", security + 12f, 0f, RoomFrontZ);
            L.Kit(walls, "Window_4m", 0f, 0f, RoomFrontZ);
            L.Kit(walls, "Window_4m", 4f, 0f, RoomFrontZ);
            L.Kit(walls, "Window_2m", 8f, 0f, RoomFrontZ);
            L.Kit(walls, "Window_2m", 14f, 0f, RoomFrontZ);

            foreach ((string name, float planX, string code) in new[] { ("Security", 12f, "R-01 / Training range"), ("Wellness", 36f, "R-02 / Fire-drill course") })
            {
                Box(walls, "Door header", new Vector3(planX, DoorHeight, RoomFrontZ - WallThickness * 0.5f), new Vector3(Bay, Soffit - DoorHeight, WallThickness), L._cobalt);
                // The plate goes under the scene root, not the walls: the walls' navy is swapped for the pale joint colour.
                PlateText(walls, walls.parent, name, code, planX, (DoorHeight + Soffit) * 0.5f, RoomFrontZ);
            }

            for (int i = 0; i < RoomBaysX; i++)
            {
                L.Kit(walls, "Wall_Solid_4m_Cobalt", i * Bay, SlabHeight, RoomFrontZ);
                L.Kit(walls, "Wall_Solid_4m_Cobalt", security + i * Bay, SlabHeight, RoomFrontZ);
            }
        }

        static void Outside(Transform root)
        {
            Transform outside = L.Group(root, "Outside");
            L.Box(outside, "Plaza", new Vector3(24f, -0.4f, 10f), new Vector3(110f, 0.2f, 60f), L._plaza);
            // The tower stands over the back rooms only, so the hall roof and its skylight are open to the sky.
            L.Box(outside, "Our tower above", new Vector3(24f, RoofTop + 0.01f, (RoomFrontZ - Depth) * 0.5f), new Vector3(Width, 60f, Depth + RoomFrontZ), L._paper, false);

            // Invisible kerbs: the plaza outside the entrance ends nowhere, so nobody walks off it.
            Transform kerbs = L.Group(outside, "Kerbs");
            L.Kerb(kerbs, new Vector3(24f, -0.2f, 12f), new Vector3(70f, 5f, 0.5f));
            L.Kerb(kerbs, new Vector3(-8f, -0.2f, 6f), new Vector3(0.5f, 5f, 14f));
            L.Kerb(kerbs, new Vector3(56f, -0.2f, 6f), new Vector3(0.5f, 5f, 14f));
            L.Kerb(kerbs, new Vector3(-4f, -0.2f, 0.3f), new Vector3(8f, 5f, 0.5f));
            L.Kerb(kerbs, new Vector3(52f, -0.2f, 0.3f), new Vector3(8f, 5f, 0.5f));
        }

        static void Reception(Transform root, LobbyRules rules, SecretaryLines lines, GameObject character)
        {
            Transform reception = L.Group(root, "Reception");
            ReceptionDesk desk = L.Desk(reception, lines, rules, character);
            desk.transform.localPosition = new Vector3(24f, 0f, DeskZ);
            KitDeskBody(desk.transform);
            Prop(reception, "Counter_Capsule_2m", 20.8f, -DeskZ);
            Prop(reception, "Counter_Capsule_2m", 27.2f, -DeskZ);

            // The central aisle from the entrance to the desk: two thin inlays in the floor.
            float aisle = -DeskZ;
            foreach (float x in new[] { EntryFrom, EntryTo })
                Box(reception, "Aisle inlay", new Vector3(x, 0.002f, -aisle * 0.5f), new Vector3(0.08f, 0.004f, aisle), L._cobalt, false);
            Box(reception, "Entrance mat", new Vector3(24f, 0.005f, -1.2f), new Vector3(EntryTo - EntryFrom, 0.01f, 2f), L._navy, false);
            Prop(reception, "Umbrella_Stand", 27.6f, 0.7f);

            (float stand, float sign, float planter)[] firms = { (19f, 17.5f, 17.6f), (29f, 30.5f, 30.4f) };
            for (int firm = 0; firm < firms.Length; firm++)
            {
                L.Stand(reception, rules, firm, P(firms[firm].stand, 0f, StandZ));
                // L.Stand writes the firm's colour to this material, so the sign and mat follow LobbyRules too.
                var colour = AssetDatabase.LoadAssetAtPath<Material>(FirmMaterials + firm + ".mat");
                Box(reception, "Firm mat", new Vector3(firms[firm].stand, 0.004f, StandZ - 0.4f), new Vector3(2.4f, 0.006f, 2.6f), colour, false);
                Prop(reception, "Planter_Box", firms[firm].planter, -StandZ);
                HangingSign(reception, rules.FirmName(firm), firms[firm].sign, colour);
            }

            // On the Security room's wall onto the hall, left of its doorway.
            float plate = RoomFrontZ + 0.02f;
            Text(reception, "Directory", new Vector3(8.2f, 2.64f, plate), 0.2f, Navy, new Vector2(1.6f, 0.3f), 180f, TextAlignmentOptions.Left);
            Box(reception, "Directory rule", new Vector3(8.2f, 2.44f, RoomFrontZ + 0.016f), new Vector3(1.6f, 0.008f, 0.004f), L._cyan, false);
            const string floor = "<color=#0A7FA3>1F</color><pos=20%>", upper = "<color=#0A7FA3>2F</color><pos=20%>";
            Text(reception, floor + "Reception\n" + floor + "Lifts\n" + upper + "Gallery\n" + floor + "Tailor\n" + floor + "Lounge\n" + floor + "Security training\n" + floor + "Wellness suite",
                new Vector3(8.2f, 1.6f, plate), 0.13f, Navy, new Vector2(1.6f, 1.5f), 180f, TextAlignmentOptions.TopLeft);
            Code(reception, "Aonagi tower / ground floor", new Vector3(8.2f, 1.02f, plate), 0.07f, Aqua, new Vector2(1.6f, 0.15f), 180f, TextAlignmentOptions.Left);

            Swap(L.Kit(reception, "Sign_Directory", X(8.2f), 1.9f, RoomFrontZ).transform, Mat("Trim_Navy"),
                ScreenMaterial("Lobby_Screen_Directory", DirectoryFace, Vector2.zero, ReadingWaves, ScreenDeep, ScreenGlow, DirectoryHeader));

            Transform board = L.Group(reception, "House rules board");
            board.localPosition = P(5f, 0.9f, RoomFrontZ + 0.03f);
            L.Kit(board, "Board_Rules", 0f, 0f, 0f);
            Swap(board, Mat("Trim_Navy"), ScreenMaterial("Lobby_Screen_Rules", RulesFace, new Vector2(0f, 0.9f), ReadingWaves, ScreenDeep, ScreenGlow, RulesHeader));
            L.Label(board, "House rules", new Vector3(0f, 1.5f, 0.04f), 0.24f, Navy, TextAlignmentOptions.Left, new Vector2(2.7f, 0.4f));
            L.Box(board, "Rule", new Vector3(0f, 1.24f, 0.035f), new Vector3(2.7f, 0.012f, 0.005f), L._cyan, false);
            TextMeshPro body = L.Label(board, "Set by the host.", new Vector3(0f, 0.6f, 0.04f), 0.17f, Navy, TextAlignmentOptions.TopLeft, new Vector2(2.7f, 1.15f));
            var rulesBoard = new SerializedObject(board.gameObject.AddComponent<RulesBoard>());
            rulesBoard.FindProperty("_match").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FloorRaceProfile>(RaceProfilePath);
            rulesBoard.FindProperty("_lobby").objectReferenceValue = rules;
            rulesBoard.FindProperty("_text").objectReferenceValue = body;
            rulesBoard.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A firm's name hung from the roof behind its stand, readable from the entrance and from the desk.</summary>
        static void HangingSign(Transform parent, string firm, float planX, Material colour)
        {
            Transform sign = L.Group(parent, "Hanging sign " + firm);
            sign.localPosition = P(planX, SignCentre, SignZ);
            const float face = 0.07f;
            // The model's cobalt body becomes a screen in the firm's colour; its rods reach the ceiling panels from this height.
            L.Kit(sign, "Sign_Hanging_Firm", 0f, 0f, 0f);
            Color firmColour = colour.GetColor("_BaseColor");
            Color glow = Color.Lerp(firmColour, Color.white, ScreenGlowLift), firmText = firmColour * FirmTextShade;
            firmText.a = 1f;
            Swap(sign, Mat("Accent_Cobalt"), ScreenMaterial("Lobby_Screen_" + firm.Replace(" ", "").Replace("&", ""), FirmFace, Vector2.zero, FirmWaves, ScreenDeep, glow, 0f, FirmBand, firmColour));
            var size = new Vector2(SignWidth - 0.3f, SignHeight - 0.2f);
            const float nameUp = 0.06f, captionDown = -0.24f, captionSize = 0.09f;
            var strip = new Vector2(SignWidth - 0.3f, 0.15f);
            L.Label(sign, firm, new Vector3(0f, nameUp, face), 0.3f, firmText, TextAlignmentOptions.Center, size);
            L.Label(sign, firm, new Vector3(0f, nameUp, -face), 0.3f, firmText, TextAlignmentOptions.Center, size).transform.localRotation = Quaternion.identity;
            Mono(L.Label(sign, "Sign in below", new Vector3(0f, captionDown, face), captionSize, White, TextAlignmentOptions.Center, strip));
            Mono(L.Label(sign, "Sign in below", new Vector3(0f, captionDown, -face), captionSize, White, TextAlignmentOptions.Center, strip)).transform.localRotation = Quaternion.identity;
        }

        /// <summary>Swaps the lane tool's box-built desk body for the kit desk, keeping its screen, phone, bell, secretary and interaction.</summary>
        static void KitDeskBody(Transform desk)
        {
            foreach (string part in new[] { "Front", "Cobalt band", "Counter" })
            {
                Transform t = desk.Find(part);
                if (t != null)
                    Object.DestroyImmediate(t.gameObject);
            }
            foreach (TextMeshPro label in desk.GetComponentsInChildren<TextMeshPro>(true))
                if (label.text == "Reception")
                    Object.DestroyImmediate(label.gameObject);
            KitSigns.Decorate(L.Kit(desk, "Desk_Reception", 0f, 0f, 0f), "Desk_Reception");
        }

        /// <summary>The wall under the balcony: two lift fronts either side of the water wall. Scenery; the lifts do not run.</summary>
        static void LiftWall(Transform root)
        {
            Transform wall = L.Group(root, "Lift wall");
            float from = RoomWidth, mid = Width * 0.5f;
            L.Kit(wall, "Wall_Solid_2m_Cobalt", from, 0f, LiftZ);
            L.Kit(wall, "Wall_Solid_2m_Cobalt", Width - RoomWidth - StairWidth, 0f, LiftZ);
            L.Kit(wall, "Wall_Solid_4m_Cobalt", mid - Bay * 0.5f, 0f, LiftZ);

            // Leaf offset behind the frame's face, as KitOfficeScene.Lift places them.
            const float LeafBehind = 0.225f;
            foreach (float x in new[] { from + StairWidth, mid + Bay * 0.5f })
            {
                KitSigns.Decorate(L.Kit(wall, "Lift_Door_Frame_4m_1F", x, 0f, LiftZ), "Lift_Door_Frame_4m_1F");
                L.Kit(wall, "Lift_Door_Panel", x + Bay * 0.5f, 0f, LiftZ - LeafBehind, 180f);
                L.Kit(wall, "Lift_Door_Panel", x + Bay * 0.5f, 0f, LiftZ - LeafBehind);
            }

            // Water_Wall is 1.8 x 2.7 m: two of them, stretched, fill the 4 m bay to the soffit.
            const float PanelWidth = 1.8f, PanelHeight = 2.7f, Reveal = 0.05f;
            var stretch = new Vector3((Bay * 0.5f - Reveal) / PanelWidth, (Soffit - Reveal) / PanelHeight, 1f);
            foreach (float x in new[] { mid - Bay * 0.5f + Reveal, mid })
                L.Kit(wall, "Water_Wall", x, 0f, LiftZ + 0.005f).transform.localScale = stretch;

            // Logo_Aonagi is a 0.4 m ring whose centre sits at (1.9, 1.895) from its pivot.
            const float RingScale = 5f, RingHeight = 2.2f;
            GameObject ring = L.Kit(wall, "Logo_Aonagi", mid - 1.9f * RingScale, RingHeight - 1.895f * RingScale, LiftZ + 0.12f);
            ring.transform.localScale = Vector3.one * RingScale;
            Swap(wall, Mat("Trim_Navy"), _joint);
        }

        /// <summary>The only walkable upper level: a 16 x 4 m gallery over the lifts, reached by a stair on each side.</summary>
        static void Balcony(Transform root)
        {
            Transform balcony = L.Group(root, "Balcony");
            float from = RoomWidth, to = Width - RoomWidth;
            for (float x = from; x < to; x += Bay)
                L.Kit(balcony, "Slab_4x4", x, SlabHeight, LiftZ);
            L.Kit(balcony, "Stair_Straight_2m", from + StairInset, 0f, StairFootZ);
            L.Kit(balcony, "Stair_Straight_2m", to - StairInset - StairWidth, 0f, StairFootZ);
            for (float x = from + StairWidth; x < to - StairWidth; x += Bay)
                L.Kit(balcony, "Guard_Glass_4m", x, SlabHeight, LiftZ);

            KitSigns.Decorate(L.Kit(balcony, "Lightbox_Wall_Logo", 22.2f, SlabHeight, BackZ), "Lightbox_Wall_Logo");
            foreach (float x in new[] { 20f, 22.7f, 25.3f, 28f })
                L.Kit(balcony, "Chair_Pod", x, SlabHeight, BackZ + 0.9f);
        }

        static void Tailor(Transform root)
        {
            // Open corner by the entrance: plan x 1 to 9, z 2 to 10, on its own carpet.
            Transform corner = L.Group(root, "Tailor's corner");
            Carpet(corner, 1f, 2f, 2, 2);
            for (int i = -1; i <= 1; i++) Prop(corner, "Screen_Panel_2m", 1.45f, 5.9f + i * ScreenPanel, 90f);

            Transform mirror = L.Group(corner, "Mirror");
            mirror.localPosition = P(1.56f, 0f, -5.1f);
            mirror.localRotation = Quaternion.Euler(0f, -90f, 0f);
            L.Kit(mirror, "Mirror_Frame", 0f, 0f, 0f);
            L.Box(mirror, "Glass", new Vector3(0f, 0.08f, 0.035f), new Vector3(1.05f, 2.14f, 0.01f), L._glass, false);
            var use = new SerializedObject(mirror.gameObject.AddComponent<FittingRoomMirror>());
            use.FindProperty("_focusOffset").vector3Value = new Vector3(0f, 1.3f, 0.05f);
            use.ApplyModifiedPropertiesWithoutUndo();

            // The plinth and the suit rack have no colliders: the plinth would be a step players get stuck on in front of the mirror.
            Prop(corner, "Plinth_Fitting", 3.27f, 5.1f);
            Transform rack = Prop(corner, "Rack_Suits", 1.95f, 8.1f, -90f).transform;
            // Cloth, not the kit's glossy trim: matte, and without the tiling maps.
            // The kit's navy and white carry their colour in the maps that Plain removes, so each cloth names its own.
            foreach ((string kit, Color cloth) in new[] { ("Trim_Navy", Navy), ("Accent_Cobalt", ClothCobalt), ("Accent_Mist", ClothGrey), ("Wall_PaperWhite", White) })
                Swap(rack, Mat(kit), Plain("Lobby_Cloth_" + kit.Substring(kit.IndexOf('_') + 1), kit, m =>
                {
                    m.SetColor("_BaseColor", cloth);
                    m.SetFloat("_Smoothness", ClothSmoothness);
                }));
            Prop(corner, "Drawers_Tailor", 1.9f, 3f, -90f);
            Prop(corner, "Bench_Fitting", 6.5f, 2.7f);
            Prop(corner, "Planter_Box", 4.2f, 0.8f);
            Text(corner, "Tailor", new Vector3(1.54f, 2.2f, -8.15f), 0.22f, White, new Vector2(2f, 0.4f), 90f);
        }

        static void Lounge(Transform root)
        {
            // Mirrors the tailor's corner: plan x 39 to 47, z 2 to 10.
            Transform lounge = L.Group(root, "Lounge");
            Carpet(lounge, 39f, 2f, 2, 2);
            foreach (float x in new[] { 41.85f, 43.85f })
            {
                Prop(lounge, "Sofa_Lounge_2m", x, SofaFrontRow, 180f);
                Prop(lounge, "Sofa_Lounge_2m", x, SofaBackRow);
            }
            Prop(lounge, "Sofa_Lounge_Corner", SofaSideX, SofaFrontRow, 90f);
            Prop(lounge, "Sofa_Lounge_Corner", SofaSideX, SofaBackRow);
            Prop(lounge, "Sofa_Lounge_2m", SofaSideX, 5f, 90f);
            Prop(lounge, "Sofa_Lounge_2m", SofaSideX, 7f, 90f);
            Prop(lounge, "Table_Coffee", 42.4f, 6f);
            Prop(lounge, "Vending_Machine", 47.4f, 4.2f, 90f);
            Prop(lounge, "Water_Server", 47.45f, 5.6f, 90f);

            // Side landmarks clear of both room doorways. The kit has no tree, so each is a plinth of planters.
            const float PlinthHeight = 0.4f, PlanterOut = 0.45f;
            foreach (float planX in new[] { 4.1f, 43.9f })
            {
                Transform mark = L.Group(root, "Planter landmark");
                mark.localPosition = P(planX, 0f, -13.7f);
                L.Kit(mark, "Plinth_Landmark", 0f, 0f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = Quaternion.Euler(0f, i * 90f, 0f) * (Vector3.forward * PlanterOut);
                    L.Kit(mark, "Planter_Box", at.x, PlinthHeight, at.z, i * 90f);
                }
            }
        }

        static void Furniture(Transform root)
        {
            // Two office clusters either side of the aisle, each a carpet with two desks.
            Transform office = L.Group(root, "Office furniture");
            float[] deskZ = { 10.4f, 14.5f };
            foreach (float planX in new[] { 14f, 34f })
            {
                Carpet(office, planX - Bay * 0.5f, 8.5f, 1, 2);
                foreach (float z in deskZ)
                    Prop(office, "Desk_Sculpt", planX, z);
            }

            // Eight loose props to throw: half the per-floor cap in docs/systems/PROPS.md.
            const float ChairBehind = 0.9f, DeskTop = 0.8f, Drop = 0.3f;
            Transform loose = L.Group(root, "Loose furniture");
            foreach (float planX in new[] { 14f, 34f })
            {
                foreach (float z in deskZ)
                    Loose(loose, "Chair", "Chair_Task", planX, Drop, z + ChairBehind);
                Loose(loose, "Monitor", "Monitor_Flat", planX, DeskTop, deskZ[0], 180f);
            }
            Loose(loose, "Cabinet", "Cabinet_File", 12.6f, Drop, deskZ[1]);
            Loose(loose, "Cabinet", "Cabinet_File", 35.4f, Drop, deskZ[1]);
        }

        /// <summary>Carpet_Overlay_4x4 tiles from a plan corner, counted along plan x and into the building.</summary>
        static void Carpet(Transform parent, float planX, float planZ, int across, int deep)
        {
            for (int i = 0; i < across; i++)
            for (int j = 0; j < deep; j++)
                Swap(L.Kit(parent, "Carpet_Overlay_4x4", X(planX + (i + 1) * Bay), 0f, -planZ - j * Bay).transform, Mat("Carpet_Dark"), _carpet);
        }

        /// <summary>A throwable prop wearing a kit model: the prop keeps its own box collider and its grey box is hidden.</summary>
        static void Loose(Transform parent, string prop, string look, float x, float y, float planZ, float lookYaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropFolder + prop + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning($"[Lobby] No {prop}.prefab under {PropFolder}; that loose prop was left out.");
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = P(x, y, -planZ);

            foreach (MeshRenderer box in go.GetComponentsInChildren<MeshRenderer>())
                box.enabled = false;
            GameObject model = L.Kit(go.transform, look, 0f, 0f, 0f, lookYaw);
            // The prop is thrown about, so its look must not collide by itself or be batched as static.
            foreach (Collider c in model.GetComponentsInChildren<Collider>())
                c.enabled = false;
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        // The range's firing line: counters along plan x 10, just inside the doorway, shooting west at the outer wall.
        const float FiringLine = 10f, BackstopPanel = 1.9f;
        const int BackstopPanels = 6;
        static readonly float[] Lanes = { 22.5f, 24.5f, 26.5f, 28.5f };

        static void Range(Transform root)
        {
            // Security training: plan x 0 to 16, z 20 to 32.
            Transform range = L.Group(root, "Security training");
            foreach (float z in Lanes)
                Prop(range, "Counter_Capsule_2m", FiringLine, z, 90f);
            Prop(range, "Lockers_Range", 15.4f, 30f, 90f);
            L.Kit(range, "Cabinet_FirstAid", X(13f), 1.1f, BackZ + AidOffWall);
            L.Kit(range, "Sign_Notice", X(11.6f), 1.55f, BackZ);
            for (int i = 0; i < BackstopPanels; i++) Prop(range, "Backstop_Panel", 0.35f, 26f + (i - (BackstopPanels - 1) * 0.5f) * BackstopPanel, -90f);
            RoomPlate(range, "Security training", "R-01 / Eye protection on the line", 6f);
            for (float z = Lanes[0] - 1f; z <= Lanes[^1] + 1f; z += 2f)
                Box(range, "Lane line", new Vector3(5f, 0.002f, -z), new Vector3(9f, 0.004f, 0.03f), L._navy, false);

            var body = AssetDatabase.LoadAssetAtPath<GameObject>(HitDummySetup.PrefabPath);
            if (body == null)
            {
                Debug.LogWarning("[Lobby] No HitDummy.prefab (run Seal the Deal > Dev > Build Hit Dummy Prefab first); the range has no targets.");
                return;
            }
            Transform targets = L.Group(range, "Targets");
            Quaternion facing = Quaternion.Euler(0f, -90f, 0f);
            WeaponTestScene.Target(targets, body, "Target 3 m", P(7f, 0f, -Lanes[0]), facing);
            WeaponTestScene.Target(targets, body, "Target 6 m", P(4f, 0f, -Lanes[1]), facing);
            WeaponTestScene.Target(targets, body, "Target 9 m", P(1.2f, 0f, -Lanes[2]), facing);
            GameObject runner = WeaponTestScene.Target(targets, body, "Moving target", P(2.5f, 0f, -31.2f), facing);
            runner.AddComponent<NetworkTransform>();
            var mover = new SerializedObject(runner.AddComponent<MovingTarget>());
            // The run is in the target's own space: turned to face the firing line, its right is toward the street.
            mover.FindProperty("_run").vector3Value = new Vector3(4f, 0f, 0f);
            mover.FindProperty("_speed").floatValue = 3f;
            mover.ApplyModifiedPropertiesWithoutUndo();
        }

        const float PosterOffWall = 0.0175f, AidOffWall = 0.07f;   // half each model's depth, so its back sits on the wall

        static void Undrawn(GameObject box) => Object.DestroyImmediate(box.GetComponent<MeshRenderer>());

        static void Course(Transform root)
        {
            // Wellness suite: plan x 32 to 48, z 20 to 32. Out along the lane from the doorway, back down the steps.
            Transform course = L.Group(root, "Wellness suite");
            Material white = L._paper;
            Prop(course, "Desk_Sculpt", 39f, 21.4f);
            Prop(course, "Desk_Sculpt", 39f, 23.2f);
            Undrawn(Box(course, "Vault box", new Vector3(39f, 0f, -24.8f), new Vector3(2f, 1.1f, 0.6f), white));
            Prop(course, "Course_Vault", 39f, 24.8f);
            // The course's boxes stay as its colliders, exactly as they were; kit models are drawn in their place.
            Undrawn(Box(course, "Slide bar", new Vector3(39f, 0.75f, -26.3f), new Vector3(2f, 0.05f, 0.05f), L._silver));
            Undrawn(Box(course, "Slide bar leg", new Vector3(38f, 0f, -26.3f), new Vector3(0.05f, 0.75f, 0.05f), L._silver));
            Undrawn(Box(course, "Slide bar leg", new Vector3(40f, 0f, -26.3f), new Vector3(0.05f, 0.75f, 0.05f), L._silver));
            Prop(course, "Course_SlideBar", 39f, 26.3f);
            L.Kit(course, "Ramp_2x4", X(44f), 0f, -26f);
            Undrawn(Box(course, "Platform", new Vector3(43f, 0f, -31f), new Vector3(4f, 1f, 2f), white));
            Prop(course, "Course_Platform", 43f, 31f);
            float[] stepZ = { 29.1f, 26.9f, 24.7f, 22.5f }, stepTop = { 0.85f, 0.7f, 0.55f, 0.4f };
            string[] stepModel = { "Course_Step_085", "Course_Step_070", "Course_Step_055", "Course_Step_040" };
            for (int i = 0; i < stepZ.Length; i++)
            {
                Undrawn(Box(course, "Step " + (i + 1), new Vector3(45.5f, 0f, -stepZ[i]), new Vector3(1.4f, stepTop[i], 1.4f), white));
                Prop(course, stepModel[i], 45.5f, stepZ[i]);
            }
            Prop(course, "Slipper_Cabinet", 33.1f, 20.7f);

            // On the room's inner wall: its outer wall is glass.
            L.Kit(course, "Poster_Stretching", RoomWidth - WallThickness - PosterOffWall, 1f, -26f, -90f);
            RoomPlate(course, "Wellness suite", "R-02 / Fire-drill route", 40f);
            // Route marks inlaid in the floor.
            Box(course, "Route out", new Vector3(37.6f, 0.002f, -23.6f), new Vector3(0.15f, 0.004f, 6.4f), L._cyan, false);
            Box(course, "Route to ramp", new Vector3(41f, 0.002f, -26.9f), new Vector3(3f, 0.004f, 0.15f), L._cyan, false);
            Box(course, "Route back", new Vector3(42f, 0.002f, -20.7f), new Vector3(7f, 0.004f, 0.15f), L._cyan, false);
        }

        static void Lights(Transform root)
        {
            Transform lights = L.Group(root, "Room lights");
            Transform pools = L.Group(lights, "Pools"), washes = L.Group(lights, "Wall washes"), bounce = L.Group(lights, "Ceiling bounce");
            float mid = Width * 0.5f;
            float[] roomX = { 4f, 12f, Width - 12f, Width - 4f };

            // Pools down onto the floor: the hall on an 8 m grid from the roof, each room four from its own ceiling.
            for (float x = Bay; x < Width; x += Bay * 2f)
            foreach (float z in new[] { -5f, -15f })
            {
                Spot(pools, "Hall pool", new Vector3(x, HallLightY, z), Vector3.down, HallPoolIntensity, HallRange, HallPoolAngle, PoolColour);
                Spot(bounce, "Hall bounce", new Vector3(x, HallBounceY, z), Vector3.up, HallBounceIntensity, HallBounceRange, BounceAngle, BounceColour).innerSpotAngle = BounceInner;
            }
            Spot(bounce, "Hall bounce", new Vector3(mid, HallBounceY, -24f), Vector3.up, HallBounceIntensity, HallBounceRange, BounceAngle, BounceColour).innerSpotAngle = BounceInner;
            foreach (float x in roomX)
            foreach (float z in new[] { -23f, -29f })
                Spot(pools, "Pool", new Vector3(x, PoolY, z), Vector3.down, PoolIntensity, PoolRange, PoolAngle, PoolColour);
            Spot(pools, "Balcony pool", new Vector3(mid, HallLightY, (LiftZ - Depth) * 0.5f), Vector3.down, PoolIntensity, PoolRange, PoolAngle, PoolColour);

            // Washes graze the back walls, the lift wall and the logo wall so they fade from bright at the top to softer at the floor.
            Vector3 toBack = (Vector3.back + Vector3.down * 1.5f).normalized;
            foreach (float x in roomX)
                Spot(washes, "Wash", new Vector3(x, PoolY, BackZ + WashOffWall), toBack, WashIntensity, WashRange, WashAngle, PoolColour);
            foreach (float x in new[] { mid - Bay, mid + Bay })
                Spot(washes, "Lift wash", new Vector3(x, PoolY, LiftZ + WashOffWall), toBack, WashIntensity, WashRange, WashAngle, PoolColour);
            Spot(washes, "Logo wash", new Vector3(mid, HallLightY, BackZ + WashOffWall), toBack, WashIntensity, WashRange, WashAngle, PoolColour);

            // Accents from the roof onto the places people gather, so they stand out of the hall's shade.
            Transform accents = L.Group(lights, "Accents");
            foreach (Vector3 at in new[] { P(19f, 0f, StandZ), P(29f, 0f, StandZ), P(5f, 0f, -6f), P(43f, 0f, -6f), P(14f, 0f, -14.6f), P(34f, 0f, -14.6f) })
                Spot(accents, "Accent", new Vector3(at.x, HallLightY, at.z), Vector3.down, AccentIntensity, HallRange, AccentAngle, AccentColour);

            // The hall's long side walls and the cobalt walls over the rooms, grazed from the roof.
            foreach (float z in new[] { -6f, -14f })
            {
                Spot(washes, "Side wash", new Vector3(WashOffWall * 2f, HallLightY, z), (Vector3.left + Vector3.down * 1.5f).normalized, SideWashIntensity, HallRange, SideWashAngle, PoolColour);
                Spot(washes, "Side wash", new Vector3(Width - WashOffWall * 2f, HallLightY, z), (Vector3.right + Vector3.down * 1.5f).normalized, SideWashIntensity, HallRange, SideWashAngle, PoolColour);
            }
            foreach (float x in new[] { RoomWidth * 0.5f, Width - RoomWidth * 0.5f })
                Spot(washes, "Cobalt wash", new Vector3(x, HallLightY, RoomFrontZ + WashOffWall * 2f), toBack, SideWashIntensity, HallRange, WashAngle, PoolColour);

            // The desk is the room's focus: a warmer, brighter pool over it.
            Spot(lights, "Desk pool", new Vector3(mid, HallLightY, DeskZ + 0.4f), Vector3.down, DeskIntensity, HallRange, DeskAngle, DeskColour);

            for (int i = 0; i < BaysX; i++)
            for (int j = HallBaysZ; j < BaysZ; j++)
            {
                if (!InRoom(i, j))
                    continue;
                Spot(bounce, "Bounce", new Vector3((i + 0.5f) * Bay, BounceY, -(j + 0.5f) * Bay), Vector3.up,
                    BounceIntensity, BounceRange, BounceAngle, BounceColour).innerSpotAngle = BounceInner;
            }
        }

        static Light Spot(Transform parent, string name, Vector3 at, Vector3 direction, float intensity, float range, float angle, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(direction));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.color = colour;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        static void AddCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            // The player camera takes this object over in play; without a listener here the scene is silent.
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(new Vector3(24f, Eye, -1f), Quaternion.Euler(0f, 180f, 0f));
        }

        static void Spawns()
        {
            var spawner = Object.FindAnyObjectByType<TeamSpawner>();
            Transform group = new GameObject("Lobby spawns").transform;
            var points = new Transform[8];
            for (int i = 0; i < points.Length; i++)
            {
                Transform p = new GameObject("Spawn " + (i + 1)).transform;
                p.SetParent(group, false);
                p.SetLocalPositionAndRotation(new Vector3(EntryFrom + (i % 4) * 2f, 0.1f, -2.25f - (i / 4) * 1.5f), Quaternion.Euler(0f, 180f, 0f));
                points[i] = p;
            }
            spawner.FallbackSpawns = points;
            EditorUtility.SetDirty(spawner);
        }

        static void AddGunPickups()
        {
            var map = AssetDatabase.LoadAssetAtPath<GunPickupMap>(GunMapPath);
            var go = new GameObject("Gun Pickups");
            go.AddComponent<SharedHands>();
            go.AddComponent<NetworkObject>();
            var pickups = new SerializedObject(go.AddComponent<GunPickups>());
            pickups.FindProperty("_map").objectReferenceValue = map;
            pickups.ApplyModifiedPropertiesWithoutUndo();

            string[] guns = { "Item_Pistol", "Item_Pistol", "Item_AR15", "Item_AR15" };
            var spawns = new SerializedObject(go.AddComponent<LooseGunSpawns>());
            spawns.FindProperty("_map").objectReferenceValue = map;
            SerializedProperty spots = spawns.FindProperty("_spots");
            spots.arraySize = guns.Length;
            for (int i = 0; i < guns.Length; i++)
            {
                Transform spot = new GameObject("Counter spot " + (i + 1)).transform;
                spot.SetParent(go.transform, false);
                spot.SetPositionAndRotation(P(FiringLine, CounterTop + 0.02f, -Lanes[i]), Quaternion.identity);
                SerializedProperty entry = spots.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Place").objectReferenceValue = spot;
                entry.FindPropertyRelative("Gun").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemFolder + guns[i] + ".asset");
            }
            spawns.ApplyModifiedPropertiesWithoutUndo();
        }

        static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("01_arrival", P(24f, Eye, -0.6f), P(24f, 2.2f, DeskZ)),
            ("02_hall_wide", P(40f, Eye, -1.5f), P(14f, 2f, -16f)),
            ("03_range", P(13f, Eye, -26f), P(3f, 1.2f, -26f)),
            ("04_course", P(36f, Eye, -20.8f), P(44f, 0.8f, -29f)),
            ("05_tailor", P(9.5f, Eye, -6f), P(1.5f, 1.3f, -5.5f)),
            ("06_rules_board", P(6f, Eye, -15f), P(5.5f, 1.8f, RoomFrontZ)),
            ("07_from_desk", P(24f, Eye, -16.5f), P(24f, 2f, 0f)),
            ("08_lifts", P(24f, Eye, -21f), P(24f, 3f, LiftZ)),
            ("09_balcony", P(24f, SlabHeight + Eye, -29f), P(24f, 1f, -5f)),
            ("10_stair", P(21f, Eye, -19.5f), P(17.1f, 2.5f, -26f)),
            ("11_street", P(24f, Eye, 9f), P(24f, 4f, -10f)),
            ("12_lounge", P(37f, Eye, -11f), P(44f, 0.8f, -5f)),
        };

        static string Capture(Scene scene, string folder)
        {
            const int W = 1600, H = 900;
            var report = new StringBuilder("[Lobby] ");
            Directory.CreateDirectory(folder);
            var go = new GameObject("Capture Camera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var rt = new RenderTexture(W, H, 24);
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                // Warm-up renders with shaders compiled up front: otherwise the first frames show uncompiled materials in magenta.
                ShaderUtil.allowAsyncCompilation = false;
                cam.targetTexture = rt;
                foreach (var v in Views)
                {
                    go.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.target - v.eye));
                    cam.Render();
                }
                foreach (var v in Views)
                {
                    go.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.target - v.eye));
                    cam.Render();
                    RenderTexture previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    image.Apply();
                    RenderTexture.active = previous;
                    string path = Path.Combine(folder, $"lobby_{v.name}.png");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    report.Append("wrote ").Append(path).Append("; ");
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(go);
            }
            return report.ToString();
        }
    }
}
