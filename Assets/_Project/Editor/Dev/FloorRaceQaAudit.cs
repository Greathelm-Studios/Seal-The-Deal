using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CloseTheDeal.FloorGen;
using CloseTheDeal.FloorRace;
using CloseTheDeal.Glass;
using CloseTheDeal.Integration;
using CloseTheDeal.Lobby;
using CloseTheDeal.Props;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloseTheDeal.Editor.Dev
{
    /// <summary>
    /// Headless QA static/procedural geometry, Z-fighting, shader, collider, prop placement, and 50-seed FloorGen auditor.
    /// Does not modify scene or asset files.
    /// </summary>
    public static class FloorRaceQaAudit
    {
        const string ScenePath = "Assets/_Project/Scenes/FloorRace.unity";
        const string DefaultOut = "/Users/adamf/.gemini/antigravity/brain/e0b124b5-2661-48b1-ab81-bcce72cc593a/scratch/qa_audit/editor_audit_report.txt";

        struct FaceObb
        {
            public Vector3 Center;
            public Vector3 Normal;
            public Vector3 TangentU;
            public Vector3 TangentV;
            public float HalfU;
            public float HalfV;
        }

        sealed class OverlapStat
        {
            public int Count;
            public string MaterialA;
            public string MaterialB;
            public int QueueA;
            public int QueueB;
            public float MinDist;
            public float MaxArea;
            public string Sample;
        }

        public static void RunFromCommandLine()
        {
            string outPath = Arg("-qaOut") ?? DefaultOut;
            Directory.CreateDirectory(Path.GetDirectoryName(outPath) ?? ".");
            var sb = new StringBuilder();
            sb.AppendLine("=== SEAL THE DEAL: EDITOR STATIC & 50-SEED FLOORGEN AUDIT ===");
            sb.AppendLine($"Timestamp: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var race = Object.FindAnyObjectByType<FloorRaceDirector>(FindObjectsInactive.Include);
            var builder = Object.FindAnyObjectByType<FloorBuilder>(FindObjectsInactive.Include);
            var lobby = Object.FindAnyObjectByType<LobbyRoom>(FindObjectsInactive.Include);

            if (race == null || race.Profile == null || race.Profile.Floors == null || builder == null)
            {
                sb.AppendLine("FATAL: Missing FloorRaceDirector / FloorGenProfile / FloorBuilder in FloorRace.unity");
                File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
                EditorApplication.Exit(1);
                return;
            }

            // 1. Scene & Reception Static Audit
            sb.AppendLine();
            sb.AppendLine("--- 1. SCENE & RECEPTION AUDIT ---");
            var receptionRoot = lobby != null ? lobby.gameObject : null;
            var receptionCoplanar = new Dictionary<string, OverlapStat>();
            var sceneIssues = new List<string>();
            AuditSceneObjects(sceneIssues, receptionCoplanar, receptionRoot);
            sb.AppendLine($"Scene asset/collider/text issues: {sceneIssues.Count}");
            foreach (string issue in sceneIssues)
                sb.AppendLine("  ISSUE  " + issue);
            WriteOverlapSummary(sb, "Reception & Static Scene Coplanar Pairs (<= 8mm)", receptionCoplanar);

            // 2. 50-Seed Procedural Layout Audit (50 seeds x 5 floors = 250 layouts)
            sb.AppendLine();
            sb.AppendLine("--- 2. 50-SEED FLOORGEN & NAV AUDIT (250 LAYOUTS) ---");
            FloorGenProfile profile = race.Profile.Floors;
            int totalLayouts = 0, invalidLayouts = 0, unreachableCount = 0;
            var layoutFailures = new List<string>();
            var perfMs = new List<double>(250);

            for (uint seed = 1001; seed <= 1050; seed++)
            {
                for (int floor = 1; floor <= profile.FloorCount; floor++)
                {
                    totalLayouts++;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    FloorLayout layout = FloorGenerator.Generate(seed, floor, profile);
                    sw.Stop();
                    perfMs.Add(sw.Elapsed.TotalMilliseconds);

                    if (layout == null || !layout.Valid)
                    {
                        invalidLayouts++;
                        string probs = layout == null ? "null" : string.Join("; ", layout.Problems);
                        layoutFailures.Add($"seed={seed} floor={floor} INVALID attempt={layout?.Attempt}: {probs}");
                        continue;
                    }

                    // Verify Nav reachability & spawns explicitly
                    bool reachOk = VerifyReachability(layout, out string navErr);
                    if (!reachOk)
                    {
                        unreachableCount++;
                        layoutFailures.Add($"seed={seed} floor={floor} NAV_GAP: {navErr}");
                    }
                }
            }

            perfMs.Sort();
            double avgGen = 0;
            for (int i = 0; i < perfMs.Count; i++) avgGen += perfMs[i];
            avgGen /= Math.Max(1, perfMs.Count);
            sb.AppendLine($"Tested: {totalLayouts} layouts | Invalid: {invalidLayouts} | Nav Reachability Gaps: {unreachableCount}");
            sb.AppendLine($"Gen time: avg={avgGen:0.0} ms  p95={perfMs[(int)(perfMs.Count * 0.95)]:0.0} ms  max={perfMs[^1]:0.0} ms");
            foreach (string lf in layoutFailures)
                sb.AppendLine("  " + lf);

            // 3. 10 Built 3D Floors Audit (Seeds 1001 & 1002 x Floors 1..5)
            sb.AppendLine();
            sb.AppendLine("--- 3. BUILT 3D FLOOR GEOMETRY, Z-FIGHTING & PROP AUDIT (10 FLOORS) ---");
            var floorCoplanar = new Dictionary<string, OverlapStat>();
            var floorIssues = new List<string>();
            int totalGlassPanes = 0, brokenGlassSetup = 0;
            int totalTmpLabels = 0, truncatedTmpLabels = 0;

            uint[] buildSeeds = { 1001u, 1002u };
            foreach (uint seed in buildSeeds)
            {
                for (int floor = 1; floor <= profile.FloorCount; floor++)
                {
                    FloorLayout layout = FloorGenerator.Generate(seed, floor, profile);
                    BuiltFloor built = builder.Build(layout);
                    if (built == null || built.Root == null)
                    {
                        floorIssues.Add($"seed={seed} floor={floor}: FloorBuilder returned null");
                        continue;
                    }

                    AuditBuiltFloor(seed, floor, built, floorIssues, floorCoplanar,
                        ref totalGlassPanes, ref brokenGlassSetup, ref totalTmpLabels, ref truncatedTmpLabels);
                    Object.DestroyImmediate(built.Root);
                    EditorUtility.UnloadUnusedAssetsImmediate();
                }
            }

            sb.AppendLine($"GlassPanes audited: {totalGlassPanes} (missing/disabled collider/renderer: {brokenGlassSetup})");
            sb.AppendLine($"World TMP_Text labels audited: {totalTmpLabels} (truncated: {truncatedTmpLabels})");
            sb.AppendLine($"Built 3D floor issues: {floorIssues.Count}");
            for (int i = 0; i < Math.Min(floorIssues.Count, 80); i++)
                sb.AppendLine("  ISSUE  " + floorIssues[i]);
            if (floorIssues.Count > 80)
                sb.AppendLine($"  ... (+{floorIssues.Count - 80} more)");

            WriteOverlapSummary(sb, "Generated 3D Floor Coplanar Pairs (<= 8mm)", floorCoplanar);

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[QaAudit] Wrote report to {outPath}");
            EditorApplication.Exit(0);
        }

        static bool VerifyReachability(FloorLayout layout, out string err)
        {
            if (layout.Nav == null)
            {
                err = "FloorNav is null";
                return false;
            }
            if (layout.StartA.Count == 0 || layout.StartB.Count == 0)
            {
                err = $"missing starts A={layout.StartA.Count} B={layout.StartB.Count}";
                return false;
            }
            if (layout.Floor == 1 && !layout.HasBriefcase)
            {
                err = "missing Briefcase spot";
                return false;
            }
            if (!layout.HasExitLift && !layout.HasOffice)
            {
                err = "missing both ExitLift and ManagersOffice";
                return false;
            }

            FloorNav nav = layout.Nav;
            int[] steps = new int[nav.Count];
            int startA = NodeFor(nav, layout.StartA[0]);
            int startB = NodeFor(nav, layout.StartB[0]);
            int anchor = layout.HasBriefcase ? NodeFor(nav, layout.Briefcase) : startA;

            if (nav.Blocked[startA] || nav.Blocked[startB] || (layout.HasBriefcase && nav.Blocked[anchor]))
            {
                err = $"spawn/case node blocked (A={nav.Blocked[startA]}, B={nav.Blocked[startB]})";
                return false;
            }

            if (layout.HasBriefcase)
            {
                nav.Distances(startA, steps);
                if (steps[anchor] == FloorNav.Unreached)
                {
                    err = "StartA cannot reach Briefcase";
                    return false;
                }

                nav.Distances(startB, steps);
                if (steps[anchor] == FloorNav.Unreached)
                {
                    err = "StartB cannot reach Briefcase";
                    return false;
                }
            }

            nav.Distances(anchor, steps);
            if (layout.HasExitLift)
            {
                int liftNode = NodeFor(nav, layout.ExitLift.FrontX, layout.ExitLift.FrontY, layout.ExitLift.Level);
                if (steps[liftNode] == FloorNav.Unreached)
                {
                    err = "Reachability gap to ExitLift front";
                    return false;
                }
            }
            else if (layout.HasOffice)
            {
                float ox = (layout.OfficeX0 + layout.OfficeX1) * 0.5f;
                float oy = (layout.OfficeY0 + layout.OfficeY1) * 0.5f;
                int officeNode = NodeFor(nav, ox, oy, layout.Levels - 1);
                if (steps[officeNode] == FloorNav.Unreached)
                {
                    err = "Reachability gap to ManagersOffice";
                    return false;
                }
            }

            err = null;
            return true;
        }

        static int NodeFor(FloorNav nav, FloorSpot s) => NodeFor(nav, s.X, s.Y, s.Level);

        static int NodeFor(FloorNav nav, float x, float y, int level)
        {
            int a = Mathf.Clamp(Mathf.FloorToInt(x / FloorNav.Node), 0, nav.W - 1);
            int b = Mathf.Clamp(Mathf.FloorToInt(y / FloorNav.Node), 0, nav.H - 1);
            return a + b * nav.W + Mathf.Clamp(level, 0, nav.Levels - 1) * (nav.W * nav.H);
        }

        static void AuditSceneObjects(List<string> issues, Dictionary<string, OverlapStat> coplanar, GameObject receptionRoot)
        {
            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (MeshRenderer mr in renderers)
            {
                if (mr.gameObject.name.StartsWith("Floor "))
                    continue;
                CheckMaterials(mr, issues);
            }

            Collider[] colliders = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Collider c in colliders)
            {
                Vector3 ls = c.transform.lossyScale;
                if (ls.x <= 0f || ls.y <= 0f || ls.z <= 0f)
                    issues.Add($"Negative/zero scale collider: {PathOf(c.transform)} scale={ls}");
                if (c is MeshCollider mc && !mc.convex && c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
                    issues.Add($"Non-convex dynamic MeshCollider: {PathOf(c.transform)}");
            }

            TMP_Text[] texts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (TMP_Text t in texts)
            {
                if (t is TextMeshPro)
                {
                    t.ForceMeshUpdate(true, true);
                    if (t.isTextTruncated)
                        issues.Add($"World TMP truncated: '{t.text}' on {PathOf(t.transform)}");
                }
            }

            // Check Reception furniture props against ground
            if (receptionRoot != null)
            {
                foreach (Renderer r in receptionRoot.GetComponentsInChildren<Renderer>(false))
                {
                    if (r.name.Contains("Slab") || r.name.Contains("Wall") || r.name.Contains("Ceiling") || r.name.Contains("Directory"))
                        continue;
                    Bounds b = r.bounds;
                    if (b.size.y < 3.5f && b.min.y > 0.12f && b.min.y < 1.2f)
                        issues.Add($"Reception elevated object ({b.min.y:0.000}m off y=0): {PathOf(r.transform)} size={b.size}");
                }
            }

            // Scan static scene geometry for coplanar faces
            var staticList = new List<MeshRenderer>();
            foreach (MeshRenderer mr in renderers)
            {
                if (!mr.gameObject.name.StartsWith("Floor "))
                    staticList.Add(mr);
            }
            ScanCoplanarPairs(staticList, coplanar, "Scene");
        }

        static void AuditBuiltFloor(uint seed, int floor, BuiltFloor built, List<string> issues, Dictionary<string, OverlapStat> coplanar,
            ref int totalGlassPanes, ref int brokenGlass, ref int totalLabels, ref int truncatedLabels)
        {
            Transform root = built.Root.transform;
            MeshRenderer[] mrs = root.GetComponentsInChildren<MeshRenderer>(false);
            foreach (MeshRenderer mr in mrs)
                CheckMaterials(mr, issues, $"seed={seed} f={floor}: ");

            var list = new List<MeshRenderer>(mrs);
            ScanCoplanarPairs(list, coplanar, $"s{seed}_f{floor}");

            // Check GlassPanes
            GlassPane[] panes = root.GetComponentsInChildren<GlassPane>(true);
            totalGlassPanes += panes.Length;
            foreach (GlassPane gp in panes)
            {
                Collider[] cols = gp.GetComponentsInChildren<Collider>(true);
                Renderer[] rends = gp.GetComponentsInChildren<Renderer>(true);
                bool hasCol = false, hasRend = false;
                foreach (Collider c in cols) if (c.enabled) hasCol = true;
                foreach (Renderer r in rends) if (r.enabled) hasRend = true;
                if (!hasCol || !hasRend)
                {
                    brokenGlass++;
                    issues.Add($"seed={seed} f={floor} GlassPane missing active col/rend: {PathOf(gp.transform)}");
                }
            }

            // Check World-Space TMP_Text labels for truncation and wall/mullion clipping
            TMP_Text[] labels = root.GetComponentsInChildren<TMP_Text>(false);
            foreach (TMP_Text t in labels)
            {
                totalLabels++;
                t.ForceMeshUpdate(true, true);
                if (t.isTextTruncated)
                {
                    truncatedLabels++;
                    issues.Add($"seed={seed} f={floor} Truncated sign '{t.text}' on {PathOf(t.transform)}");
                }

                // Check if world sign mesh overlaps a structural solid collider deeply (sign clipping into wall/mullion)
                Renderer signRend = t.GetComponent<Renderer>();
                if (signRend != null)
                {
                    Bounds sb = signRend.bounds;
                    foreach (Collider col in Physics.OverlapBox(sb.center, sb.extents * 0.9f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (col.transform.IsChildOf(t.transform))
                            continue;
                        if (col.name.Contains("Glass") || col.name.Contains("Partition") || col.name.Contains("Mullion"))
                        {
                            // Record only severe sign clipping in first seed so report stays concise
                            if (seed == 1001u && floorIssuesCount(issues) < 60)
                                issues.Add($"seed={seed} f={floor} Sign '{t.text}' intersects {col.name} at {sb.center}");
                            break;
                        }
                    }
                }
            }

            // Check PropSpots sit properly over solid slab
            foreach (PropSpot ps in built.Layout.PropSpots)
            {
                Vector3 w = built.World(ps.X, ps.Y, ps.Height + 0.5f);
                if (!Physics.Raycast(w, Vector3.down, out RaycastHit hit, 1.0f, ~0, QueryTriggerInteraction.Ignore))
                    issues.Add($"seed={seed} f={floor} PropSpot {ps.Kind} at ({ps.X:0.1},{ps.Y:0.1},h={ps.Height:0.1}) has NO floor below within 1m");
                else if (Mathf.Abs(hit.point.y - built.World(ps.X, ps.Y, ps.Height).y) > 0.08f)
                    issues.Add($"seed={seed} f={floor} PropSpot {ps.Kind} height mismatch: spotY={built.World(ps.X, ps.Y, ps.Height).y:0.000}, hitY={hit.point.y:0.000}");
            }
        }

        static int floorIssuesCount(List<string> l) => l.Count;

        static void CheckMaterials(Renderer r, List<string> issues, string prefix = "")
        {
            Material[] mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0)
            {
                issues.Add($"{prefix}No materials on {PathOf(r.transform)}");
                return;
            }
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null)
                    issues.Add($"{prefix}Null material slot {i} on {PathOf(r.transform)}");
                else if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                    issues.Add($"{prefix}Error shader on {PathOf(r.transform)} mat={m.name}");
            }
        }

        static void ScanCoplanarPairs(List<MeshRenderer> renderers, Dictionary<string, OverlapStat> stats, string tag)
        {
            int n = renderers.Count;
            var filters = new MeshFilter[n];
            var bounds = new Bounds[n];
            var faces = new FaceObb[n][];

            for (int i = 0; i < n; i++)
            {
                filters[i] = renderers[i].GetComponent<MeshFilter>();
                Bounds b = renderers[i].bounds;
                b.Expand(0.016f);
                bounds[i] = b;
            }

            for (int i = 0; i < n; i++)
            {
                MeshRenderer rA = renderers[i];
                MeshFilter mfA = filters[i];
                if (mfA == null || mfA.sharedMesh == null)
                    continue;
                if (IsParticleOrIgnored(rA))
                    continue;

                for (int j = i + 1; j < n; j++)
                {
                    if (!bounds[i].Intersects(bounds[j]))
                        continue;

                    MeshRenderer rB = renderers[j];
                    MeshFilter mfB = filters[j];
                    if (mfB == null || mfB.sharedMesh == null)
                        continue;
                    if (IsParticleOrIgnored(rB))
                        continue;
                    if (rA.transform == rB.transform)
                        continue;

                    faces[i] ??= ExtractFaces(rA.transform, mfA.sharedMesh);
                    faces[j] ??= ExtractFaces(rB.transform, mfB.sharedMesh);

                    if (FindCoplanarOverlap(faces[i], faces[j], out float minDist, out float overlapArea))
                    {
                        string keyA = NormalizeName(rA.gameObject.name);
                        string keyB = NormalizeName(rB.gameObject.name);
                        string key = string.CompareOrdinal(keyA, keyB) <= 0 ? $"{keyA}  <->  {keyB}" : $"{keyB}  <->  {keyA}";
                        if (!stats.TryGetValue(key, out OverlapStat st))
                        {
                            Material mA = rA.sharedMaterial;
                            Material mB = rB.sharedMaterial;
                            st = new OverlapStat
                            {
                                MinDist = minDist,
                                MaxArea = overlapArea,
                                MaterialA = mA != null ? $"{mA.name} ({mA.shader?.name})" : "null",
                                MaterialB = mB != null ? $"{mB.name} ({mB.shader?.name})" : "null",
                                QueueA = mA != null ? mA.renderQueue : -1,
                                QueueB = mB != null ? mB.renderQueue : -1,
                                Sample = $"{tag}: {PathOf(rA.transform)} vs {PathOf(rB.transform)} @ {rA.bounds.center}"
                            };
                            stats[key] = st;
                        }
                        st.Count++;
                        st.MinDist = Mathf.Min(st.MinDist, minDist);
                        st.MaxArea = Mathf.Max(st.MaxArea, overlapArea);
                    }
                }
            }
        }

        static bool IsParticleOrIgnored(Renderer r)
        {
            if (r is ParticleSystemRenderer) return true;
            Material m = r.sharedMaterial;
            if (m != null && m.renderQueue >= 3000 && (r.gameObject.name.Contains("Glass") || r.gameObject.name.Contains("Splat")))
                return false; // still inspect glass & decals to spot genuine coplanar overlap!
            return false;
        }

        static FaceObb[] ExtractFaces(Transform tr, Mesh mesh)
        {
            Bounds lb = mesh.bounds;
            Vector3 c = lb.center;
            Vector3 e = lb.extents;
            Matrix4x4 m = tr.localToWorldMatrix;

            Vector3 ux = m.MultiplyVector(Vector3.right * e.x);
            Vector3 uy = m.MultiplyVector(Vector3.up * e.y);
            Vector3 uz = m.MultiplyVector(Vector3.forward * e.z);
            Vector3 wc = m.MultiplyPoint3x4(c);

            var result = new List<FaceObb>(6);
            TryAddPair(result, wc, ux, uy, uz);
            TryAddPair(result, wc, uy, ux, uz);
            TryAddPair(result, wc, uz, ux, uy);
            return result.ToArray();
        }

        static void TryAddPair(List<FaceObb> list, Vector3 wc, Vector3 nVec, Vector3 uVec, Vector3 vVec)
        {
            float hu = uVec.magnitude;
            float hv = vVec.magnitude;
            if (hu < 0.02f || hv < 0.02f)
                return;

            Vector3 nDir = nVec.sqrMagnitude > 1e-8f ? nVec.normalized : Vector3.Cross(uVec, vVec).normalized;
            Vector3 uDir = uVec / hu;
            Vector3 vDir = vVec / hv;
            list.Add(new FaceObb { Center = wc + nVec, Normal = nDir, TangentU = uDir, TangentV = vDir, HalfU = hu, HalfV = hv });
            if (nVec.sqrMagnitude > 1e-8f)
                list.Add(new FaceObb { Center = wc - nVec, Normal = -nDir, TangentU = uDir, TangentV = vDir, HalfU = hu, HalfV = hv });
        }

        static bool FindCoplanarOverlap(FaceObb[] a, FaceObb[] b, out float minDist, out float maxArea)
        {
            minDist = float.MaxValue;
            maxArea = 0f;
            bool found = false;

            for (int i = 0; i < a.Length; i++)
            {
                FaceObb fa = a[i];
                for (int j = 0; j < b.Length; j++)
                {
                    FaceObb fb = b[j];
                    // Only flag same-facing coplanar faces (genuine visible Z-fighting), plus thin quads whose back can bleed.
                    float dotN = Vector3.Dot(fa.Normal, fb.Normal);
                    if (dotN < 0.998f)
                        continue;

                    float dist = Mathf.Abs(Vector3.Dot(fb.Center - fa.Center, fa.Normal));
                    if (dist > 0.008f)
                        continue;

                    // Check oriented rectangle intersection along fa's TangentU / TangentV
                    Vector3 delta = fb.Center - fa.Center;
                    float du = Vector3.Dot(delta, fa.TangentU);
                    float dv = Vector3.Dot(delta, fa.TangentV);
                    float bExtU = Mathf.Abs(Vector3.Dot(fb.TangentU, fa.TangentU)) * fb.HalfU
                                + Mathf.Abs(Vector3.Dot(fb.TangentV, fa.TangentU)) * fb.HalfV;
                    float bExtV = Mathf.Abs(Vector3.Dot(fb.TangentU, fa.TangentV)) * fb.HalfU
                                + Mathf.Abs(Vector3.Dot(fb.TangentV, fa.TangentV)) * fb.HalfV;

                    float overlapU = Mathf.Min(fa.HalfU, du + bExtU) - Mathf.Max(-fa.HalfU, du - bExtU);
                    float overlapV = Mathf.Min(fa.HalfV, dv + bExtV) - Mathf.Max(-fa.HalfV, dv - bExtV);
                    if (overlapU <= 0.05f || overlapV <= 0.05f)
                        continue;

                    float area = overlapU * overlapV;
                    if (area < 0.03f)
                        continue;

                    found = true;
                    minDist = Mathf.Min(minDist, dist);
                    maxArea = Mathf.Max(maxArea, area);
                }
            }

            return found;
        }

        static void WriteOverlapSummary(StringBuilder sb, string heading, Dictionary<string, OverlapStat> stats)
        {
            sb.AppendLine($"{heading}: {stats.Count} unique pair pattern(s)");
            var list = new List<KeyValuePair<string, OverlapStat>>(stats);
            list.Sort((x, y) => x.Value.MinDist.CompareTo(y.Value.MinDist));
            foreach (var kv in list)
            {
                OverlapStat s = kv.Value;
                sb.AppendLine($"  COPLANAR x{s.Count} | dist={s.MinDist * 1000f:0.0}mm | area={s.MaxArea:0.00}m2 | {kv.Key}");
                sb.AppendLine($"    mats: [{s.QueueA}] {s.MaterialA}   vs   [{s.QueueB}] {s.MaterialB}");
                sb.AppendLine($"    sample: {s.Sample}");
            }
        }

        static string NormalizeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "?";
            s = s.Replace("(Clone)", "").Trim();
            int paren = s.IndexOf(" (");
            if (paren > 0) s = s.Substring(0, paren);
            return s;
        }

        static string PathOf(Transform t)
        {
            var stack = new Stack<string>();
            while (t != null)
            {
                stack.Push(t.name);
                t = t.parent;
            }
            return string.Join("/", stack);
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
