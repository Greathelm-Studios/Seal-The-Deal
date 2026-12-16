using System.Collections.Generic;
using CloseTheDeal.Editor.Greybox;
using CloseTheDeal.Player.Hud;
using CloseTheDeal.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CloseTheDeal.Editor.Lanes
{
    /// <summary>Additive setup for crosshair feed and movement sound set.</summary>
    public static class MovementLaneSetup
    {
        [MenuItem("Seal the Deal/Lanes/Add Movement HUD To Open Scene")]
        public static void AddMovementHudToOpenScene()
        {
            if (EnsureCrosshairFeed())
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        /// <summary>Adds CrosshairFeed to the HUD's UiCrosshair when missing.</summary>
        public static bool EnsureCrosshairFeed()
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<CloseTheDeal.UI.GameMenu>(FindObjectsInactive.Include);
            GameObject hud = menu != null ? new SerializedObject(menu).FindProperty("_hudRoot").objectReferenceValue as GameObject : null;
            UiCrosshair crosshair = hud != null ? hud.GetComponentInChildren<UiCrosshair>(true) : null;
            if (crosshair == null)
            {
                Debug.LogWarning("[Movement lane] No kit crosshair under the game menu's HUD; the crosshair feed was not added.");
                return false;
            }

            if (crosshair.GetComponent<CrosshairFeed>() != null)
                return false;

            var feed = crosshair.gameObject.AddComponent<CrosshairFeed>();
            var so = new SerializedObject(feed);
            so.FindProperty("_crosshair").objectReferenceValue = crosshair;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[Movement lane] Added the crosshair feed to " + crosshair.name);
            return true;
        }

        const string SoundSetPath = "Assets/_Project/Profiles/MovementSounds.asset";
        const string MovementProfilePath = "Assets/_Project/Profiles/DefaultMovement.asset";
        const string MovementAudioFolder = "Assets/_Project/Audio/Movement";
        const string MixerPath = "Assets/_Project/Audio/UI/GameMixer.mixer";

        /// <summary>Creates MovementSounds.asset when missing and links empty clip slots from Audio/Movement.</summary>
        [MenuItem("Seal the Deal/Lanes/Set Up Movement Sounds")]
        public static void SetUpMovementSounds()
        {
            var set = AssetDatabase.LoadAssetAtPath<CloseTheDeal.Player.MovementSoundSet>(SoundSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CloseTheDeal.Player.MovementSoundSet>();
                AssetDatabase.CreateAsset(set, SoundSetPath);
                GeneratedAssetGuard.MarkGenerated(set);
            }

            var so = new SerializedObject(set);
            SerializedProperty output = so.FindProperty("Output");
            if (output.objectReferenceValue == null)
            {
                var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(MixerPath);
                var groups = mixer != null ? mixer.FindMatchingGroups("SFX") : null;
                if (groups != null && groups.Length > 0)
                    output.objectReferenceValue = groups[0];
            }

            FillClips(so, "Jump", "Move_Jump");
            FillClips(so, "LandLight", "Move_Land_Light");
            FillClips(so, "LandHeavy", "Move_Land_Heavy");
            FillClip(so, "SlideStart", "Move_Slide_Start");
            FillClip(so, "SlideLoop", "Move_Slide_Loop");
            FillClip(so, "SlideStop", "Move_Slide_Stop");
            FillClips(so, "Mantle", "Move_Mantle");
            FillClips(so, "Vault", "Move_Vault");
            FillClip(so, "WindLoop", "Move_Wind_Loop");
            FillClips(so, "FootstepWalk", "Move_Footstep_Walk");
            FillClips(so, "FootstepRun", "Move_Footstep_Run");
            so.ApplyModifiedPropertiesWithoutUndo();

            var profile = AssetDatabase.LoadAssetAtPath<CloseTheDeal.Player.MovementProfile>(MovementProfilePath);
            if (profile != null && profile.Sounds == null)
            {
                var ps = new SerializedObject(profile);
                ps.FindProperty("Sounds").objectReferenceValue = set;
                ps.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Movement lane] Movement sound set ready at " + SoundSetPath);
        }

        static void FillClip(SerializedObject so, string field, string clipName)
        {
            SerializedProperty slot = so.FindProperty(field);
            if (slot.objectReferenceValue == null)
                slot.objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(MovementAudioFolder + "/" + clipName + ".wav");
        }

        static void FillClips(SerializedObject so, string field, string clipPrefix)
        {
            SerializedProperty list = so.FindProperty(field);
            if (list.arraySize > 0 || !AssetDatabase.IsValidFolder(MovementAudioFolder))
                return;

            var found = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets(clipPrefix + " t:AudioClip", new[] { MovementAudioFolder }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null && clip.name.StartsWith(clipPrefix))
                    found.Add(clip);
            }
            list.arraySize = found.Count;
            for (int i = 0; i < found.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = found[i];
        }
    }
}
