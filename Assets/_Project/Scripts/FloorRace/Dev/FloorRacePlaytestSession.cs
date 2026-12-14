#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CloseTheDeal.Combat;
using CloseTheDeal.FloorGen;
using CloseTheDeal.Integration;
using CloseTheDeal.Lobby;
using CloseTheDeal.MatchMode;
using CloseTheDeal.Net;
using CloseTheDeal.Player;
using CloseTheDeal.UI;
using FishNet;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CloseTheDeal.FloorRace.Dev
{
    /// <summary>
    /// Hands-free 2-player background full-match test harness (Host + Client) for FloorRace.
    /// Boots only when launched with -floorRaceTest host|client in Editor or Development builds.
    /// </summary>
    public sealed class FloorRacePlaytestSession : MonoBehaviour
    {
        const float HardTimeoutSeconds = 120f;
        const ushort DefaultPort = 17782;

        string _role;
        string _outDir;
        ushort _port = DefaultPort;

        Keyboard _keyboard;
        InputSettings.BackgroundBehavior _savedBackground;
        int _failures;
        bool _sampling;
        bool _done;
        float _startedAt;

        readonly List<string> _checks = new(32);
        readonly List<string> _notes = new(32);
        readonly List<string> _errors = new(16);
        readonly List<float> _fpsSamples = new(4096);
        readonly List<int> _pingSamples = new(4096);
        readonly List<string> _cashLog = new(16);

        SteamLobby _lobby;
        FloorRaceDirector _race;
        int _totalCash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string role = Arg("-floorRaceTest");
            if (string.IsNullOrEmpty(role))
                return;

            string normalized = role.Trim().ToLowerInvariant();
            if (normalized != "host" && normalized != "client")
                return;

            var go = new GameObject("FloorRacePlaytestSession");
            DontDestroyOnLoad(go);
            var session = go.AddComponent<FloorRacePlaytestSession>();
            session._role = normalized;
            session._outDir = Arg("-testOut") ?? Application.temporaryCachePath;
            if (ushort.TryParse(Arg("-testPort"), out ushort parsed))
                session._port = parsed;
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        IEnumerator Start()
        {
            _startedAt = Time.unscaledTime;
            Directory.CreateDirectory(_outDir);

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            _savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            PlayerInputReader.ScriptedCapture = true;
            PlayerInputReader.IgnoreSavedBindings = true;
            _keyboard = InputSystem.AddDevice<Keyboard>("FloorRaceTestKeyboard");

            Application.logMessageReceived += OnLog;

            // Isolate local test traffic from any interactive instances on port 7770.
            yield return null;
            var tugboat = FindAnyObjectByType<Tugboat>();
            if (tugboat != null)
                tugboat.SetPort(_port);

            _lobby = FindAnyObjectByType<SteamLobby>();
            _race = FloorRaceDirector.Instance;
            if (_race != null)
                _race.OnCashEarned += OnCashEarned;

            Note($"Started {_role} on port {_port}; out={_outDir}");

            if (_role == "host")
                yield return HostRoutine();
            else
                yield return ClientRoutine();
        }

        void Update()
        {
            if (_done)
                return;

            if (Time.unscaledTime - _startedAt > HardTimeoutSeconds)
            {
                Check("hard_timeout", false, $"Exceeded {HardTimeoutSeconds:0}s limit");
                StartCoroutine(FinishAndQuit());
                return;
            }

            if (!_sampling)
                return;

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
                _fpsSamples.Add(1f / dt);

            PlayerMotor motor = PlayerMotor.Local;
            if (motor != null && motor.TimeManager != null)
                _pingSamples.Add((int)motor.TimeManager.RoundTripTime);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            if (_race != null)
                _race.OnCashEarned -= OnCashEarned;

            PlayerInputReader.ScriptedCapture = false;
            PlayerInputReader.IgnoreSavedBindings = false;
            InputSystem.settings.backgroundBehavior = _savedBackground;
            if (_keyboard != null && _keyboard.added)
                InputSystem.RemoveDevice(_keyboard);
        }

        void OnCashEarned(int amount, int total, int floor)
        {
            _totalCash = total;
            _cashLog.Add($"floor={floor} +{amount} total={total}");
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            if (condition != null && condition.Contains("Steam", StringComparison.OrdinalIgnoreCase))
                return;
            _errors.Add($"[{type}] {condition}");
        }

        IEnumerator HostRoutine()
        {
            // 1. Host & Wait for Client in Reception
            float waitReady = 15f;
            while ((_lobby == null || !_lobby.Ready) && waitReady > 0f)
            {
                _lobby ??= FindAnyObjectByType<SteamLobby>();
                waitReady -= Time.unscaledDeltaTime;
                yield return null;
            }
            if (!Check("lobby_ready", _lobby != null && _lobby.Ready, "SteamLobby ready"))
            {
                yield return FinishAndQuit();
                yield break;
            }

            _lobby.Host();
            yield return WaitUntil(() => PlayerMotor.Local != null && FirmMember.Local != null
                && LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 2, 25f, "host_client_in_reception");
            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            FreezeGameMenu();
            _sampling = true;
            yield return new WaitForSecondsRealtime(1.0f);

            bool hostInRoom = LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position);
            Check("reception_spawn", hostInRoom && LobbyRoster.Instance.FirmSize(0) == 1 && LobbyRoster.Instance.FirmSize(1) == 1,
                $"inRoom={hostInRoom} f0={LobbyRoster.Instance.FirmSize(0)} f1={LobbyRoster.Instance.FirmSize(1)}");
            Capture("01_reception_host.png");

            // 2. Reception Movement & 3s Launch
            yield return DriveMovementCheck("reception", 1.2f, 0.8f, 1.0f);

            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 10f, "client_readied");
            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            float launchAt = Time.unscaledTime;
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => LobbyRoster.Instance.Launching, 5f, "launch_countdown_active");
            Note($"Host observed launch countdown int={LobbyRoster.Instance.LaunchCountdownInt}");
            Capture("02_countdown_host.png");

            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running
                && FloorRaceDirector.Instance != null && FloorRaceDirector.Instance.Floor == 1
                && FloorRaceDirector.Instance.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen, 20f, "floor1_running");
            float toFloor1Seconds = Time.unscaledTime - launchAt;
            Note($"Launch to Floor 1 playable took {toFloor1Seconds:0.00} s");
            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.4f);
            bool hostLeftReception = LobbyRoom.Instance != null && !LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position);
            Check("floor1_outside_reception", hostLeftReception, $"pos={PlayerMotor.Local.transform.position}");
            Capture("03_floor1_host.png");

            // Give Client 4s to finish Floor 1 movement & correction test cleanly without teleports.
            yield return new WaitForSecondsRealtime(4.2f);

            // 3. Briefcase Pickup, Drop, Steal (Client pickup), & Wipe/Respawn
            yield return WaitUntil(() => Briefcase.Current != null, 5f, "briefcase_present");
            FirmMember.Local.ServerTeleport(Briefcase.Current.Position + Vector3.up * 0.25f);
            yield return new WaitForSecondsRealtime(0.25f);
            FirmMember.Local.RequestInteract();
            yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried
                && MatchDirector.Instance.IsCarrying(FirmMember.Local), 5f, "host_pickup_case");

            FirmMember.Local.RequestDrop();
            yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried, 5f, "host_drop_case");
            FirmMember.Local.ServerTeleport(FirmMember.Local.Position + Vector3.forward * 4f);
            yield return new WaitForSecondsRealtime(0.2f);

            FirmMember clientMember = FindRemoteMember();
            Check("remote_member_found", clientMember != null, $"count={FirmMember.All.Count}");
            if (clientMember == null)
            {
                yield return FinishAndQuit();
                yield break;
            }

            // Teleport Client near the dropped briefcase so Client performs real networked RequestInteract().
            clientMember.ServerTeleport(Briefcase.Current.Position + Vector3.up * 0.25f);
            yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried
                && MatchDirector.Instance.IsCarrying(clientMember), 10f, "client_stole_case");
            Capture("04_carrying_host.png");
            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            // Host self-wipe & wipe-respawn check on Floor 1
            Health hostHealth = FirmMember.Local.GetComponent<Health>();
            float deathAt = Time.unscaledTime;
            hostHealth.ApplyDamage(1000f, FirmMember.Local.Position, Vector3.down, -1);
            yield return WaitUntil(() => hostHealth.IsDead, 3f, "host_died");
            yield return WaitUntil(() => !hostHealth.IsDead, 12f, "host_wipe_respawned");
            Note($"Host wipe respawn took {Time.unscaledTime - deathAt:0.00} s");

            // 4. Climb Floors 1 -> FloorCount (5) via Exit Lifts with Briefcase
            int totalFloors = FloorRaceDirector.Instance.FloorCount;
            for (int f = 1; f < totalFloors; f++)
            {
                yield return WaitUntil(() => FloorRaceDirector.Instance.Floor == f
                    && FloorRaceDirector.Instance.Stage == RaceStage.Playing, 20f, $"floor_{f}_ready_for_lift");
                if (_failures > 0)
                    break;

                BuiltFloor built = FloorRaceDirector.Instance.Current;
                FloorLayout layout = built.Layout;
                Vector3 liftPos = built.World(layout.ExitLift.CarX, layout.ExitLift.CarY,
                    layout.ExitLift.Level * FloorLayout.StoreyHeight + 0.1f);
                clientMember.ServerTeleport(liftPos);

                bool sawTransitionFreeze = false;
                float deadline = Time.unscaledTime + 25f;
                while (FloorRaceDirector.Instance.Floor < f + 1 && Time.unscaledTime < deadline)
                {
                    if (PlayerInputReader.TransitionFrozen)
                        sawTransitionFreeze = true;
                    yield return null;
                }

                bool arrived = FloorRaceDirector.Instance.Floor == f + 1;
                Check($"ascend_floor_{f}_to_{f + 1}", arrived, $"floor={FloorRaceDirector.Instance.Floor} freeze={sawTransitionFreeze}");
                if (!arrived)
                    break;

                if (f == 1)
                {
                    yield return WaitUntil(() => FloorRaceDirector.Instance.Stage == RaceStage.HeadStart
                        || FloorRaceDirector.Instance.Stage == RaceStage.Playing, 10f, "floor2_headstart_reached");
                    Capture("05_floor2_headstart_host.png");
                    yield return WaitUntil(() => FloorRaceDirector.Instance.Stage == RaceStage.Playing
                        && !PlayerInputReader.TransitionFrozen, 12f, "floor2_headstart_finished");
                    // Let client run its Floor 2 movement check.
                    yield return new WaitForSecondsRealtime(2.5f);
                }
            }

            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            // 5. Floor 5 Manager's Office Win & Auto Return to Reception
            yield return WaitUntil(() => FloorRaceDirector.Instance.Floor == totalFloors
                && FloorRaceDirector.Instance.IsTopFloor
                && FloorRaceDirector.Instance.Stage == RaceStage.Playing, 15f, "top_floor_playing");
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("06_floor5_host.png");

            FloorLayout topLayout = FloorRaceDirector.Instance.Current.Layout;
            Check("top_floor_has_office", topLayout.HasOffice, $"floor={topLayout.Floor}");
            Vector3 officeCenter = FloorRaceDirector.Instance.Current.World(
                (topLayout.OfficeX0 + topLayout.OfficeX1) * 0.5f,
                (topLayout.OfficeY0 + topLayout.OfficeY1) * 0.5f, 0.1f);
            clientMember.ServerTeleport(officeCenter);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 10f, "match_ended_win");
            bool winOk = MatchDirector.Instance.Snapshot.Winner == clientMember.Firm
                && MatchDirector.Instance.Snapshot.Reason == MatchEndReason.ManagersOffice;
            Check("win_credited_correctly", winOk,
                $"winner={MatchDirector.Instance.Snapshot.Winner} reason={MatchDirector.Instance.Snapshot.Reason}");
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("07_win_host.png");

            // Wait for LobbyRunFlow automatic return to Reception (~8s)
            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress
                && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position),
                15f, "returned_to_reception");
            yield return new WaitForSecondsRealtime(0.4f);
            bool resetBrowsing = LobbyRoster.Instance.TryGetLocal(out LobbyMember meAfter) && meAfter.State == MemberState.Browsing;
            Check("reception_ready_reset", resetBrowsing, $"state={(LobbyRoster.Instance.TryGetLocal(out LobbyMember m) ? m.State.ToString() : "missing")}");
            Check("menu_closed_on_return", !GameMenu.OpenInGame, $"open={GameMenu.OpenInGame}");
            Capture("08_returned_host.png");

            yield return FinishAndQuit();
        }

        IEnumerator ClientRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            float waitReady = 15f;
            while ((_lobby == null || !_lobby.Ready) && waitReady > 0f)
            {
                _lobby ??= FindAnyObjectByType<SteamLobby>();
                waitReady -= Time.unscaledDeltaTime;
                yield return null;
            }
            if (!Check("lobby_ready", _lobby != null && _lobby.Ready, "SteamLobby ready"))
            {
                yield return FinishAndQuit();
                yield break;
            }

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                _lobby.JoinLocal();
                float deadline = Time.unscaledTime + 6f;
                while (PlayerMotor.Local == null && Time.unscaledTime < deadline)
                {
                    if (_lobby.Problem != LobbyProblem.None && !_lobby.IsActive)
                        break;
                    yield return null;
                }
                if (PlayerMotor.Local != null)
                    break;
                Note($"JoinLocal attempt {attempt} ended ({_lobby.Problem}), retrying...");
                yield return new WaitForSecondsRealtime(1f);
            }

            yield return WaitUntil(() => PlayerMotor.Local != null && FirmMember.Local != null
                && LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 2, 15f, "client_in_reception");
            if (_failures > 0)
            {
                yield return FinishAndQuit();
                yield break;
            }

            FreezeGameMenu();
            _sampling = true;
            yield return new WaitForSecondsRealtime(1.0f);

            bool clientInRoom = LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position);
            Check("reception_spawn", clientInRoom && LobbyRoster.Instance.FirmSize(0) == 1 && LobbyRoster.Instance.FirmSize(1) == 1,
                $"inRoom={clientInRoom} f0={LobbyRoster.Instance.FirmSize(0)} f1={LobbyRoster.Instance.FirmSize(1)}");
            Capture("01_reception_client.png");

            // 2. Reception Movement & Ready Up
            yield return DriveMovementCheck("reception", 1.2f, 0.8f, 1.0f);
            LobbyRoster.Instance.RequestReady(true);

            yield return WaitUntil(() => LobbyRoster.Instance.Launching, 15f, "client_saw_countdown");
            Note($"Client observed launch countdown int={LobbyRoster.Instance.LaunchCountdownInt}");
            Capture("02_countdown_client.png");

            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running
                && FloorRaceDirector.Instance != null && FloorRaceDirector.Instance.Floor == 1
                && FloorRaceDirector.Instance.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen, 20f, "floor1_running");
            yield return new WaitForSecondsRealtime(0.3f);

            bool clientLeftReception = LobbyRoom.Instance != null && !LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position);
            Check("floor1_outside_reception", clientLeftReception, $"pos={PlayerMotor.Local.transform.position}");
            Capture("03_floor1_client.png");

            // 3. Floor 1 Clean Client Movement & Corrections Check
            yield return DriveMovementCheck("floor1", 1.5f, 1.0f, 1.0f);

            // Wait for Host to drop the briefcase next to us, then pick up cleanly across network.
            yield return WaitUntil(() => Briefcase.Current != null
                && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.4f, 15f, "briefcase_brought_to_client");
            if (_failures == 0)
            {
                FirmMember.Local.RequestInteract();
                yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried
                    && MatchDirector.Instance.IsCarrying(FirmMember.Local), 8f, "client_picked_up_case");
                yield return new WaitForSecondsRealtime(0.25f);
                Capture("04_carrying_client.png");
            }

            // 4. Track Floor 2 HeadStart, run Floor 2 movement check, then wait for Top Floor
            int totalFloors = FloorRaceDirector.Instance.FloorCount;
            yield return WaitUntil(() => FloorRaceDirector.Instance.Floor >= 2
                && (FloorRaceDirector.Instance.Stage == RaceStage.HeadStart || FloorRaceDirector.Instance.Stage == RaceStage.Playing),
                45f, "client_reached_floor2");
            Capture("05_floor2_headstart_client.png");

            yield return WaitUntil(() => FloorRaceDirector.Instance.Floor >= 2
                && FloorRaceDirector.Instance.Stage == RaceStage.Playing
                && !PlayerInputReader.TransitionFrozen, 12f, "floor2_headstart_finished");
            yield return DriveMovementCheck("floor2", 0.8f, 0.6f, 0.6f);

            yield return WaitUntil(() => FloorRaceDirector.Instance.Floor == totalFloors
                && FloorRaceDirector.Instance.IsTopFloor
                && FloorRaceDirector.Instance.Stage == RaceStage.Playing, 55f, "top_floor_playing");
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("06_floor5_client.png");

            // 5. Win & Auto Return to Reception
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 20f, "match_ended_win");
            bool winOk = MatchDirector.Instance.Snapshot.Winner == FirmMember.Local.Firm
                && MatchDirector.Instance.Snapshot.Reason == MatchEndReason.ManagersOffice;
            Check("win_credited_correctly", winOk,
                $"winner={MatchDirector.Instance.Snapshot.Winner} reason={MatchDirector.Instance.Snapshot.Reason}");
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("07_win_client.png");

            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress
                && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position),
                15f, "returned_to_reception");
            yield return new WaitForSecondsRealtime(0.4f);
            bool resetBrowsing = LobbyRoster.Instance.TryGetLocal(out LobbyMember meAfter) && meAfter.State == MemberState.Browsing;
            Check("reception_ready_reset", resetBrowsing, $"state={(LobbyRoster.Instance.TryGetLocal(out LobbyMember m) ? m.State.ToString() : "missing")}");
            Check("menu_closed_on_return", !GameMenu.OpenInGame, $"open={GameMenu.OpenInGame}");
            Capture("08_returned_client.png");

            yield return FinishAndQuit();
        }

        IEnumerator DriveMovementCheck(string label, float leg1, float leg2, float leg3)
        {
            PlayerMotor motor = PlayerMotor.Local;
            Vector3 startPos = motor.transform.position;
            int corrBefore = motor.CorrectionCount;
            float maxCorrBefore = motor.LastCorrectionMetres;
            float worstLegCorr = 0f;
            float peakSpeed = 0f;

            // Leg 1: Sprint forward (W + LeftShift)
            float end1 = Time.unscaledTime + leg1;
            while (Time.unscaledTime < end1)
            {
                SendKeys(Key.W, Key.LeftShift);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore)
                    worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }

            // Leg 2: Strafe + Jump (D + Space)
            float end2 = Time.unscaledTime + leg2;
            while (Time.unscaledTime < end2)
            {
                SendKeys(Key.D, Key.Space);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore)
                    worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }

            // Leg 3: Back-strafe (S)
            float end3 = Time.unscaledTime + leg3;
            while (Time.unscaledTime < end3)
            {
                SendKeys(Key.S);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore)
                    worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }

            SendKeys();
            float displacement = Vector3.Distance(startPos, motor.transform.position);
            int deltaCorr = motor.CorrectionCount - corrBefore;
            Note($"Move[{label}]: disp={displacement:0.00}m peakSpeed={peakSpeed:0.00}m/s corrections={deltaCorr} worst={worstLegCorr:0.000}m (prevLast={maxCorrBefore:0.000}m)");
            Check($"movement_{label}_moved", displacement >= 0.8f || peakSpeed >= 2.0f,
                $"disp={displacement:0.00}m peak={peakSpeed:0.00}m/s");
        }

        void SendKeys(params Key[] keys)
        {
            if (_keyboard == null)
                return;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        void FreezeGameMenu()
        {
            var menu = FindAnyObjectByType<GameMenu>();
            if (menu == null)
                return;
            menu.Resume();
            menu.enabled = false;
        }

        static FirmMember FindRemoteMember()
        {
            for (int i = 0; i < FirmMember.All.Count; i++)
            {
                if (FirmMember.All[i] != FirmMember.Local)
                    return FirmMember.All[i];
            }
            return null;
        }

        IEnumerator WaitUntil(Func<bool> predicate, float timeoutSeconds, string label)
        {
            float deadline = Time.unscaledTime + timeoutSeconds;
            while (Time.unscaledTime < deadline)
            {
                if (predicate())
                {
                    Check(label, true, "ok");
                    yield break;
                }
                yield return null;
            }
            Check(label, false, $"timed out after {timeoutSeconds:0}s");
        }

        bool Check(string name, bool ok, string detail)
        {
            if (!ok)
                _failures++;
            string line = $"{(ok ? "PASS" : "FAIL")}  {name}: {detail}";
            _checks.Add(line);
            Debug.Log($"[FullMatchTest:{_role}] {line}");
            return ok;
        }

        void Note(string text)
        {
            _notes.Add(text);
            Debug.Log($"[FullMatchTest:{_role}] {text}");
        }

        void Capture(string fileName)
        {
            string path = Path.Combine(_outDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
        }

        IEnumerator FinishAndQuit()
        {
            if (_done)
                yield break;
            _done = true;
            _sampling = false;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.5f);

            string reportPath = Path.Combine(_outDir, $"{_role}_report.txt");
            File.WriteAllText(reportPath, BuildReport(), Encoding.UTF8);
            Debug.Log($"[FullMatchTest:{_role}] Wrote {reportPath} (failures={_failures})");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit(_failures == 0 && _errors.Count == 0 ? 0 : 1);
        }

        string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== FLOOR RACE FULL-MATCH REPORT ({_role.ToUpperInvariant()}) ===");
            sb.AppendLine($"Duration: {Time.unscaledTime - _startedAt:0.00} s");
            sb.AppendLine($"Failures: {_failures} | Unity Errors/Exceptions: {_errors.Count}");

            if (_fpsSamples.Count > 0)
            {
                _fpsSamples.Sort();
                float sum = 0f;
                for (int i = 0; i < _fpsSamples.Count; i++)
                    sum += _fpsSamples[i];
                float avg = sum / _fpsSamples.Count;
                float p5 = _fpsSamples[Mathf.Clamp((int)(_fpsSamples.Count * 0.05f), 0, _fpsSamples.Count - 1)];
                sb.AppendLine($"FPS ({_fpsSamples.Count} frames): avg={avg:0.0}  p5={p5:0.0}  min={_fpsSamples[0]:0.0}  max={_fpsSamples[^1]:0.0}");
            }

            if (_pingSamples.Count > 0)
            {
                _pingSamples.Sort();
                long sum = 0;
                for (int i = 0; i < _pingSamples.Count; i++)
                    sum += _pingSamples[i];
                sb.AppendLine($"Ping RTT (ms): avg={sum / (float)_pingSamples.Count:0.0}  min={_pingSamples[0]}  p95={_pingSamples[Mathf.Clamp((int)(_pingSamples.Count * 0.95f), 0, _pingSamples.Count - 1)]}  max={_pingSamples[^1]}");
            }

            if (PlayerMotor.Local != null)
                sb.AppendLine($"Final PlayerMotor.CorrectionCount={PlayerMotor.Local.CorrectionCount}  LastCorrectionMetres={PlayerMotor.Local.LastCorrectionMetres:0.000}");

            sb.AppendLine($"Total Cash Earned: {_totalCash} ({(_cashLog.Count == 0 ? "none" : string.Join(", ", _cashLog))})");

            sb.AppendLine();
            sb.AppendLine("--- CHECKS ---");
            for (int i = 0; i < _checks.Count; i++)
                sb.AppendLine(_checks[i]);

            sb.AppendLine();
            sb.AppendLine("--- NOTES & TIMINGS ---");
            for (int i = 0; i < _notes.Count; i++)
                sb.AppendLine(_notes[i]);

            if (_errors.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- UNITY ERRORS / EXCEPTIONS ---");
                for (int i = 0; i < _errors.Count; i++)
                    sb.AppendLine(_errors[i]);
            }

            return sb.ToString();
        }
    }
}
#endif
