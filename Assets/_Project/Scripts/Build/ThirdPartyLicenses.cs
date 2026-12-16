using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CloseTheDeal.Build
{
    /// <summary>Loads bundled third-party licence notices from StreamingAssets (or plugin sources in the Editor).</summary>
    public static class ThirdPartyLicenses
    {
        public const string FileName = "THIRD_PARTY_LICENSES.txt";

        static readonly (string heading, string relativePath)[] Sources =
        {
            ("CONCENTUS 2.2.2 (OPUS) - BSD 3-CLAUSE LICENSE", "Assets/Plugins/Concentus/LICENSE.txt"),
            ("RNNOISE 0.1.1 - BSD 3-CLAUSE LICENSE", "Assets/Plugins/RNNoise/LICENSE.txt"),
            ("STEAM AUDIO 4.8.1 - APACHE LICENSE 2.0", "Assets/Plugins/SteamAudio/LICENSE.md"),
            ("STEAM AUDIO - THIRD-PARTY NOTICES", "Assets/Plugins/SteamAudio/THIRDPARTY.md"),
        };

        static string _cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _cached = null;

        /// <summary>Returns the full third-party licence text for display in the hidden Licences modal.</summary>
        public static string Load()
        {
            if (_cached != null)
                return _cached;

            string streamingPath = Path.Combine(Application.streamingAssetsPath, FileName);
            if (TryReadFile(streamingPath, out string text))
            {
                _cached = text;
                return _cached;
            }

#if UNITY_EDITOR
            _cached = BuildCombinedText(Directory.GetCurrentDirectory());
            return _cached;
#else
            _cached = "Seal the Deal uses Concentus (BSD 3-Clause), RNNoise (BSD 3-Clause), and Steam Audio (Apache 2.0).\n"
                + "See THIRD_PARTY_LICENSES.txt in the game installation folder for the full licence texts.";
            return _cached;
#endif
        }

        /// <summary>Combines the upstream plugin licence files under <paramref name="projectRoot"/> into one document.</summary>
        public static string BuildCombinedText(string projectRoot)
        {
            var sb = new StringBuilder(32768);
            sb.AppendLine("SEAL THE DEAL - THIRD-PARTY LICENCES");
            sb.AppendLine();
            sb.AppendLine("This software includes the following third-party components under their respective licences:");
            sb.AppendLine("- Concentus 2.2.2 (BSD 3-Clause)");
            sb.AppendLine("- RNNoise 0.1.1 (BSD 3-Clause)");
            sb.AppendLine("- Steam Audio 4.8.1 (Apache 2.0 and included third-party notices)");

            for (int i = 0; i < Sources.Length; i++)
            {
                string path = Path.Combine(projectRoot, Sources[i].relativePath);
                sb.AppendLine();
                sb.AppendLine("================================================================================");
                sb.AppendLine(Sources[i].heading);
                sb.AppendLine("================================================================================");
                sb.AppendLine();
                if (TryReadFile(path, out string body))
                    sb.AppendLine(body.Trim());
                else
                    sb.AppendLine($"(Licence file missing at {Sources[i].relativePath})");
            }

            return sb.ToString();
        }

        static bool TryReadFile(string path, out string content)
        {
            content = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            try
            {
                content = File.ReadAllText(path, Encoding.UTF8);
                return !string.IsNullOrEmpty(content);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
