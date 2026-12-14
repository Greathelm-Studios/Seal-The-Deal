#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CloseTheDeal.Combat;
using CloseTheDeal.Customisation;
using CloseTheDeal.FloorGen;
using CloseTheDeal.Glass;
using CloseTheDeal.Integration;
using CloseTheDeal.Items;
using CloseTheDeal.Lobby;
using CloseTheDeal.MatchMode;
using CloseTheDeal.Net;
using CloseTheDeal.Player;
using CloseTheDeal.Props;
using CloseTheDeal.UI;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace CloseTheDeal.FloorRace.Dev
{
    /// <summary>
    /// 10-scenario adversarial multiplayer stress & break-the-game harness.
    /// Activated by "-qaChaos host|client -chaosScenario <1..10> -chaosSlot <0..3>".
    /// </summary>
    public sealed class FloorRaceChaosSession : MonoBehaviour
    {
        const ushort DefaultPort = 17800;

        string _role;
        int _scenario;
        int _slot;
        string _outDir;
        ushort _port = DefaultPort;
        int _latencyMs;
        float _delaySeconds;
        float _hardTimeout = 190f;

        Keyboard _keyboard;
        Mouse _mouse;
        InputSettings.BackgroundBehavior _savedBackground;
        int _failures;
        bool _sampling;
        bool _done;
        float _startedAt;

        readonly List<string> _checks = new(64);
        readonly List<string> _bugs = new(64);
        readonly List<string> _notes = new(96);
        readonly List<string> _errors = new(32);
        readonly List<float> _fpsSamples = new(16384);
        readonly List<int> _pingSamples = new(16384);

        SteamLobby _lobby;
        FloorRaceDirector _race;
        int _kickedCount;
        bool _localKicked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string role = Arg("-qaChaos");
            if (string.IsNullOrEmpty(role))
                return;

            string normalized = role.Trim().ToLowerInvariant();
            if (normalized != "host" && normalized != "client")
                return;

            var go = new GameObject("FloorRaceChaosSession");
            DontDestroyOnLoad(go);
            var session = go.AddComponent<FloorRaceChaosSession>();
            session._role = normalized;
            int.TryParse(Arg("-chaosScenario") ?? "1", out session._scenario);
            int.TryParse(Arg("-chaosSlot") ?? "0", out session._slot);
            session._outDir = Arg("-testOut") ?? Application.temporaryCachePath;
            if (ushort.TryParse(Arg("-testPort"), out ushort parsedPort))
                session._port = parsedPort;
            if (int.TryParse(Arg("-chaosLatency") ?? "0", out int lat))
                session._latencyMs = Mathf.Max(0, lat);
            if (float.TryParse(Arg("-chaosDelay") ?? "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float delay))
                session._delaySeconds = Mathf.Max(0f, delay);
            if (session._scenario == 10)
                session._hardTimeout = 300f;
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

            _keyboard = InputSystem.AddDevice<Keyboard>("FloorRaceChaosKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("FloorRaceChaosMouse");

            Application.logMessageReceived += OnLog;
            LobbyRoster.LocalRemovedByHost += OnLocalRemovedByHost;

            if (_delaySeconds > 0f)
                yield return new WaitForSecondsRealtime(_delaySeconds);

            yield return null;

            var tugboat = FindAnyObjectByType<Tugboat>();
            if (tugboat != null)
                tugboat.SetPort(_port);

            if (_latencyMs > 0 && FishNet.InstanceFinder.TransportManager != null)
            {
                var sim = FishNet.InstanceFinder.TransportManager.LatencySimulator;
                sim.SetEnabled(true);
                sim.SetLatency(_latencyMs);
            }

            _lobby = FindAnyObjectByType<SteamLobby>();
            _race = FloorRaceDirector.Instance;
            Note($"Started S{_scenario:00} {_role} slot={_slot} port={_port} latency={_latencyMs}ms delay={_delaySeconds:0.0}s");

            switch (_scenario)
            {
                case 1: yield return _role == "host" ? HostS01() : ClientS01(); break;
                case 2: yield return _role == "host" ? HostS02() : ClientS02(); break;
                case 3: yield return _role == "host" ? HostS03() : ClientS03(); break;
                case 4: yield return _role == "host" ? HostS04() : ClientS04(); break;
                case 5: yield return _role == "host" ? HostS05() : ClientS05(); break;
                case 6: yield return _role == "host" ? HostS06() : ClientS06(); break;
                case 7: yield return _role == "host" ? HostS07() : ClientS07(); break;
                case 8: yield return _role == "host" ? HostS08() : ClientS08(); break;
                case 9: yield return _role == "host" ? HostS09() : ClientS09(); break;
                case 10: yield return _role == "host" ? HostS10() : ClientS10(); break;
                default:
                    Check("valid_scenario", false, $"Unknown scenario {_scenario}");
                    yield return FinishAndQuit();
                    break;
            }
        }

        void Update()
        {
            if (_done) return;

            if (Time.unscaledTime - _startedAt > _hardTimeout)
            {
                string stateDump = $"match={MatchDirector.Instance?.Phase} race={_race?.Stage} floor={_race?.Floor} roster={LobbyRoster.Instance?.Count} members={FirmMember.All.Count} case={MatchDirector.Instance?.CaseStatus.State} pos={PlayerMotor.Local?.transform.position}";
                Bug("HARD_TIMEOUT", $"S{_scenario:00} exceeded {_hardTimeout:0}s: {stateDump}");
                Check("hard_timeout", false, stateDump);
                Capture($"FAIL_timeout_{_role}_s{_slot}.png");
                StartCoroutine(FinishAndQuit());
                return;
            }

            if (!_sampling) return;
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f) _fpsSamples.Add(1f / dt);
            PlayerMotor motor = PlayerMotor.Local;
            if (motor != null && motor.TimeManager != null)
                _pingSamples.Add((int)motor.TimeManager.RoundTripTime);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            LobbyRoster.LocalRemovedByHost -= OnLocalRemovedByHost;
            PlayerInputReader.ScriptedCapture = false;
            PlayerInputReader.IgnoreSavedBindings = false;
            InputSystem.settings.backgroundBehavior = _savedBackground;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
        }

        void OnLocalRemovedByHost()
        {
            _localKicked = true;
            _kickedCount++;
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            if (condition != null && condition.Contains("Steam", StringComparison.OrdinalIgnoreCase))
                return;
            _errors.Add($"[{type}] {condition}");
        }

        // =========================================================================
        // S01: 4-PLAYER FULL 2v2 MATCH (Friendly-fire, Partial vs Full Wipe, Grace Boarding)
        // =========================================================================
        IEnumerator HostS01()
        {
            yield return WaitLobbyReadyAndHost(4, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => LobbyRoster.Instance.FirmSize(0) == 2 && LobbyRoster.Instance.FirmSize(1) == 2, 12f, "s01_firms_2v2");
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 3, 20f, "s01_clients_ready");
            yield return HostLaunchAndWaitFloor1("s01");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            Check("s01_4_members_spawned", FirmMember.All.Count == 4, $"members={FirmMember.All.Count}");
            VerifyAllMembersOnFloor("s01_f1_spawn");

            // 1. Friendly-fire check against same-firm teammate
            FirmMember teammate = FindMember(sameFirm: true, skipIndex: 0);
            Check("s01_teammate_found", teammate != null, $"total={FirmMember.All.Count}");
            if (teammate != null)
            {
                Vector3 stand = FindClearStandNear(teammate.Position, teammate.transform);
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.25f);
                yield return FaceWorld(teammate.Position + Vector3.up * 1.15f);
                var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
                Health mateHp = teammate.GetComponent<Health>();
                float before = mateHp != null ? mateHp.Current : -1f;
                for (int s = 0; s < 4; s++)
                {
                    yield return FaceWorld(teammate.Position + Vector3.up * 1.15f);
                    weapons.PullTrigger();
                    yield return new WaitForSecondsRealtime(0.08f);
                    weapons.ReleaseTrigger();
                    yield return new WaitForSecondsRealtime(0.18f);
                }
                float after = mateHp != null ? mateHp.Current : -1f;
                Check("s01_friendly_fire_blocked", Mathf.Approximately(before, after), $"teammate HP {before:0.0}->{after:0.0}");
                if (after < before)
                    Bug("FRIENDLY_FIRE_LEAK", $"Shooting teammate dealt damage {before:0.0}->{after:0.0}");
            }

            // 2. Partial wipe vs full wipe check on 2 rivals
            List<FirmMember> rivals = FindAllMembers(sameFirm: false);
            Check("s01_two_rivals", rivals.Count == 2, $"rivals={rivals.Count}");
            if (rivals.Count == 2)
            {
                Health r0 = rivals[0].GetComponent<Health>();
                Health r1 = rivals[1].GetComponent<Health>();
                r0.ApplyDamage(1000f, rivals[0].Position, Vector3.down, -1);
                yield return WaitUntil(() => r0.IsDead || r0.IsKnockedOut, 4f, "s01_rival0_down");
                yield return new WaitForSecondsRealtime(3.5f);
                bool stayedDownWithLivingMate = r0.IsDead || r0.IsKnockedOut;
                Check("s01_no_solo_respawn_while_mate_alive", stayedDownWithLivingMate, $"r0Down={stayedDownWithLivingMate}");
                if (!stayedDownWithLivingMate)
                    Bug("PARTIAL_WIPE_RESPAWN", "Downed rival respawned before teammate went down.");

                r1.ApplyDamage(1000f, rivals[1].Position, Vector3.down, -1);
                yield return WaitUntil(() => !r0.IsDead && !r0.IsKnockedOut && !r1.IsDead && !r1.IsKnockedOut, 12f, "s01_both_rivals_wipe_respawned");
            }

            // 3. Rival0 grabs briefcase and boards lift ALONE (Rival1 stays outside) -> grace departure
            yield return WaitUntil(() => Briefcase.Current != null, 8f, "s01_briefcase_present");
            rivals = FindAllMembers(sameFirm: false);
            FirmMember carrier = rivals.Count > 0 ? rivals[0] : FindRemoteMember();
            FirmMember straggler = rivals.Count > 1 ? rivals[1] : null;
            if (straggler != null)
            {
                BuiltFloor bf = _race.Current;
                straggler.ServerTeleport(bf.World(bf.Layout.SpawnSpots[0], 0.1f));
            }
            yield return EnsureMemberHasBriefcase(carrier, "s01");

            // Ascend Floors 1->5 with straggler left outside ExitLift on floor 1 to exercise grace timer
            for (int f = 1; f < _race.FloorCount; f++)
            {
                yield return WaitUntil(() => _race.Floor == f && _race.Stage == RaceStage.Playing, 25f, $"s01_wait_f{f}");
                if (f == 1 && straggler != null)
                {
                    BuiltFloor cur = _race.Current;
                    straggler.ServerTeleport(cur.World(cur.Layout.SpawnSpots[0], 0.1f));
                }
                TeleportToExitLiftCar(carrier);
                yield return WaitUntil(() => _race.Floor == f + 1, 25f, $"s01_ascend_{f}_{f + 1}");
            }

            yield return WaitUntil(() => _race.Floor == _race.FloorCount && _race.IsTopFloor && _race.Stage == RaceStage.Playing, 15f, "s01_top_floor");
            TeleportToOffice(carrier);
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, "s01_match_ended");
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && AllMembersInReception(), 20f, "s01_all_returned_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS01()
        {
            yield return ClientJoinWithRetry();
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            int wantedFirm = (_slot % 2 == 0) ? 0 : 1;
            if (FirmMember.Local.Firm != wantedFirm)
            {
                LobbyRoster.Instance.RequestFirm(wantedFirm);
                yield return WaitUntil(() => FirmMember.Local != null && FirmMember.Local.Firm == wantedFirm, 5f, $"s01_c{_slot}_firm_{wantedFirm}");
            }
            LobbyRoster.Instance.RequestReady(true);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing, 45f, $"s01_c{_slot}_f1");

            // Wait and interact if Briefcase is placed within reach on Floor 1
            float deadline = Time.unscaledTime + 130f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_slot == 1 && _race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.4f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.2f);
            }

            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Ended, 20f, $"s01_c{_slot}_ended");
            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s01_c{_slot}_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S02: CARRIER SIGKILL MID-FLOOR & LIFT-FIRM SIGKILL MID-LIFT RIDE
        // =========================================================================
        IEnumerator HostS02()
        {
            yield return WaitLobbyReadyAndHost(3, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => LobbyRoster.Instance.FirmSize(1) == 2, 12f, "s02_firm1_has_two");
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 2, 20f, "s02_clients_ready");
            yield return HostLaunchAndWaitFloor1("s02");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            // Wait for C1 (slot 1) to grab Briefcase and SIGKILL
            List<FirmMember> rivals = FindAllMembers(sameFirm: false);
            Check("s02_two_rivals_start", rivals.Count == 2, $"rivals={rivals.Count}");
            FirmMember c1 = rivals.Count > 0 ? rivals[0] : null;
            yield return EnsureMemberHasBriefcase(c1, "s02_c1");

            // Wait for C1 disconnect -> orphan Briefcase recovery (10s Tugboat timeout)
            yield return WaitUntil(() => FirmMember.All.Count == 2, 20f, "s02_c1_killed_dropped_out");
            yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried && Briefcase.Current != null,
                10f, "s02_orphan_case_recovered");
            Vector3 recoveredPos = Briefcase.Current.Position;
            Check("s02_case_inside_floor1", InsideCurrentFloorOrMargin(recoveredPos, 2f) && recoveredPos.y > -1f, $"pos={recoveredPos}");
            if (!InsideCurrentFloorOrMargin(recoveredPos, 2f) || float.IsNaN(recoveredPos.x))
                Bug("ORPHAN_CASE_LOST", $"Briefcase landed outside floor after carrier SIGKILL: {recoveredPos}");

            // C2 picks up Briefcase and rides ExitLift -> C2 SIGKILLs during Departing/Building
            FirmMember c2 = FindRemoteMember();
            Check("s02_c2_remaining", c2 != null, $"members={FirmMember.All.Count}");
            yield return EnsureMemberHasBriefcase(c2, "s02_c2");
            TeleportToExitLiftCar(c2);

            yield return WaitUntil(() => _race.Floor == 2 && _race.Stage == RaceStage.Playing, 30f, "s02_arrived_floor2_after_midlift_kill");
            yield return WaitUntil(() => FirmMember.All.Count == 1, 20f, "s02_host_alone_survivor");
            yield return new WaitForSecondsRealtime(2.5f); // give orphan/stray case recovery time if needed
            bool caseAliveOnF2 = Briefcase.Current != null && !float.IsNaN(Briefcase.Current.Position.x)
                && Briefcase.Current.Position.y >= _race.Current.Root.transform.position.y - 1f;
            Check("s02_case_valid_on_floor2", caseAliveOnF2, $"pos={Briefcase.Current?.Position} floorY={_race.Current.Root.transform.position.y:0.0} state={MatchDirector.Instance.CaseStatus.State}");
            if (!caseAliveOnF2)
                Bug("MIDLIFT_SIGKILL_CASE_STRANDED", $"Briefcase stranded after lift firm SIGKILL: pos={Briefcase.Current?.Position} vs floorY={_race.Current.Root.transform.position.y:0.0}");

            // Host picks up Briefcase and completes Floor 2 -> 5 alone
            if (caseAliveOnF2)
            {
                yield return EnsureMemberHasBriefcase(FirmMember.Local, "s02_host");
                if (MatchDirector.Instance.IsCarrying(FirmMember.Local))
                {
                    for (int f = 2; f < _race.FloorCount; f++)
                    {
                        yield return WaitUntil(() => _race.Floor == f && _race.Stage == RaceStage.Playing, 25f, $"s02_wait_f{f}");
                        TeleportToExitLiftCar(FirmMember.Local);
                        yield return WaitUntil(() => _race.Floor == f + 1, 25f, $"s02_ascend_{f}_{f + 1}");
                    }
                    yield return WaitUntil(() => _race.Floor == _race.FloorCount && _race.IsTopFloor && _race.Stage == RaceStage.Playing, 15f, "s02_top");
                    TeleportToOffice(FirmMember.Local);
                    yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, "s02_ended");
                    yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s02_reception");
                }
            }
            yield return FinishAndQuit();
        }

        IEnumerator ClientS02()
        {
            yield return ClientJoinWithRetry();
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 3, 15f, $"s02_c{_slot}_roster3");
            if (FirmMember.Local.Firm != 1)
            {
                LobbyRoster.Instance.RequestFirm(1);
                yield return WaitUntil(() => FirmMember.Local != null && FirmMember.Local.Firm == 1, 6f, $"s02_c{_slot}_firm1");
            }
            LobbyRoster.Instance.RequestReady(true);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing, 45f, $"s02_c{_slot}_f1");

            if (_slot == 1)
            {
                // Pick up briefcase when within reach, then SIGKILL immediately
                while (!MatchDirector.Instance.IsCarrying(FirmMember.Local))
                {
                    if (Briefcase.Current != null && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                        && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                        FirmMember.Local.RequestInteract();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                Check("s02_c1_picked_before_kill", true, "carrying");
                WriteReportImmediate("intentionally_killed_carrying_on_floor1");
                Process.GetCurrentProcess().Kill();
                yield break;
            }

            // Slot 2: wait until slot 1 disconnects, pick up Briefcase, then SIGKILL once lift enters Departing/Building
            yield return WaitUntil(() => FirmMember.All.Count == 2, 30f, "s02_c2_sees_c1_gone");
            while (!MatchDirector.Instance.IsCarrying(FirmMember.Local))
            {
                if (Briefcase.Current != null && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.15f);
            }
            Check("s02_c2_carrying", true, "ok");
            yield return WaitUntil(() => _race.Stage == RaceStage.Departing || _race.Stage == RaceStage.Building, 25f, "s02_c2_midlift_trigger");
            WriteReportImmediate("intentionally_killed_midlift");
            Process.GetCurrentProcess().Kill();
        }

        // =========================================================================
        // S03: LATE-JOIN MID-MATCH (FLOOR 1) & REJOIN MID-LIFT TRANSITION (FLOOR 2->3)
        // =========================================================================
        IEnumerator HostS03()
        {
            yield return WaitLobbyReadyAndHost(2, 25f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 20f, "s03_c1_ready");
            yield return HostLaunchAndWaitFloor1("s03");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            // Wait for late joiner C2 (slot 2) to join mid-Floor 1
            yield return WaitUntil(() => FirmMember.All.Count == 3, 40f, "s03_c2_latejoined_floor1");
            yield return new WaitForSecondsRealtime(2.0f);
            // Wait for C2 to leave again before driving Floors 1->2->3
            yield return WaitUntil(() => FirmMember.All.Count == 2, 25f, "s03_c2_left_for_rejoin");

            FirmMember c1 = FindRemoteMember();
            yield return EnsureMemberHasBriefcase(c1, "s03_c1");

            // Ascend 1->2 cleanly
            TeleportToExitLiftCar(c1);
            yield return WaitUntil(() => _race.Floor == 2 && _race.Stage == RaceStage.Playing, 25f, "s03_floor2_playing");
            yield return new WaitForSecondsRealtime(0.5f);

            // Trigger 2->3 so C2 rejoins RIGHT ON the lift transition!
            TeleportToExitLiftCar(c1);
            yield return WaitUntil(() => _race.Floor == 3 && _race.Stage == RaceStage.Playing, 30f, "s03_floor3_playing");
            yield return WaitUntil(() => FirmMember.All.Count == 3, 30f, "s03_c2_rejoined_on_f3");
            yield return new WaitForSecondsRealtime(1.5f);
            VerifyAllMembersOnFloor("s03_f3_after_rejoin");

            // Complete Floor 3 -> 5
            for (int f = 3; f < _race.FloorCount; f++)
            {
                yield return WaitUntil(() => _race.Floor == f && _race.Stage == RaceStage.Playing, 25f, $"s03_wait_f{f}");
                TeleportToExitLiftCar(c1);
                yield return WaitUntil(() => _race.Floor == f + 1, 25f, $"s03_ascend_{f}_{f + 1}");
            }
            yield return WaitUntil(() => _race.Floor == _race.FloorCount && _race.IsTopFloor && _race.Stage == RaceStage.Playing, 15f, "s03_top");
            TeleportToOffice(c1);
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, "s03_ended");
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s03_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS03()
        {
            if (_slot == 1)
            {
                yield return ClientJoinWithRetry();
                if (_failures > 0) { yield return FinishAndQuit(); yield break; }
                FreezeGameMenu();
                _sampling = true;
                LobbyRoster.Instance.RequestReady(true);

                float deadline = Time.unscaledTime + 150f;
                while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
                {
                    if (_race != null && _race.Floor == 1 && Briefcase.Current != null
                        && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                        && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                        FirmMember.Local.RequestInteract();
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s03_c1_reception");
                yield return FinishAndQuit();
                yield break;
            }

            // Late joiner C2 (slot 2, launched with -chaosDelay 18)
            yield return ClientJoinWithRetry();
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => MatchDirector.Instance != null && _race != null
                && MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1
                && PlayerMotor.Local != null, 15f, "s03_latejoin_f1_sync");
            yield return new WaitForSecondsRealtime(0.6f);
            bool onF1 = _race.Floor == 1 && !InReception() && _race.Current != null
                && InsideCurrentFloorOrMargin(PlayerMotor.Local.transform.position, 2f);
            Check("s03_latejoin_spawned_inside_f1", onF1, $"floor={_race?.Floor} inReception={InReception()} pos={PlayerMotor.Local?.transform.position}");
            if (!onF1)
                Bug("LATEJOIN_BAD_SPAWN", $"Late joiner landed at floor={_race?.Floor} inRec={InReception()} pos={PlayerMotor.Local?.transform.position}");
            yield return DriveMovementCheck("s03_latejoin_f1", 0.5f, 0.3f, 0.3f);

            // Leave, wait until host hits Floor 2->3 ride (4s), then rejoin mid-lift!
            _lobby.Leave();
            yield return WaitUntil(() => !_lobby.IsActive && FirmMember.Local == null, 10f, "s03_c2_left");
            yield return new WaitForSecondsRealtime(4.0f);

            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            yield return WaitUntil(() => _race != null && _race.Floor >= 3 && _race.Stage == RaceStage.Playing && PlayerMotor.Local != null,
                40f, "s03_rejoin_synced_f3");
            yield return new WaitForSecondsRealtime(0.6f);
            bool onF3 = _race.Floor >= 3 && !InReception() && InsideCurrentFloorOrMargin(PlayerMotor.Local.transform.position, 2f);
            Check("s03_rejoin_spawned_on_f3", onF3, $"floor={_race?.Floor} inRec={InReception()} pos={PlayerMotor.Local?.transform.position}");
            if (!onF3)
                Bug("MIDLIFT_REJOIN_BAD_SPAWN", $"Rejoin landed outside floor 3: floor={_race?.Floor} inRec={InReception()} pos={PlayerMotor.Local?.transform.position}");

            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Ended, 80f, "s03_c2_ended");
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s03_c2_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S04: RAPID RECONNECT STORM (5x Join/Leave in Reception -> Full Match -> Leave/Rejoin)
        // =========================================================================
        IEnumerator HostS04()
        {
            yield return WaitUntil(() => _lobby != null && _lobby.Ready, 15f, "lobby_ready");
            _lobby.Host();
            yield return WaitUntil(() => PlayerMotor.Local != null && LobbyRoster.Instance != null, 15f, "host_started");
            FreezeGameMenu();
            _sampling = true;

            for (int cycle = 1; cycle <= 5; cycle++)
            {
                yield return WaitUntil(() => LobbyRoster.Instance.Count == 2 && FirmMember.All.Count == 2, 20f, $"s04_host_cycle{cycle}_joined");
                int motors = FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None).Length;
                Check($"s04_cycle{cycle}_no_dup_motors", motors == 2, $"motors={motors}");
                if (motors != 2)
                    Bug("DUPLICATE_PLAYER_MOTOR", $"Cycle {cycle}: found {motors} PlayerMotors for 2 clients.");
                yield return WaitUntil(() => LobbyRoster.Instance.Count == 1 && FirmMember.All.Count == 1, 15f, $"s04_host_cycle{cycle}_left");
            }

            // Rejoin #6 -> finish a match
            yield return WaitUntil(() => LobbyRoster.Instance.Count == 2 && LobbyRoster.Instance.ReadyCount >= 1, 25f, "s04_ready_after_storm");
            yield return HostLaunchAndWaitFloor1("s04");
            FirmMember c1 = FindRemoteMember();
            yield return EnsureMemberHasBriefcase(c1, "s04");
            yield return AscendAllFloorsAndFinish("s04", c1);
            yield return WaitUntil(() => LobbyRoster.Instance.Count == 1, 20f, "s04_postmatch_left");
            yield return WaitUntil(() => LobbyRoster.Instance.Count == 2 && FirmMember.All.Count == 2, 20f, "s04_postmatch_rejoined");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS04()
        {
            _sampling = true;
            for (int cycle = 1; cycle <= 5; cycle++)
            {
                yield return ClientJoinWithRetry();
                yield return WaitUntil(() => LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 2 && FirmMember.Local != null,
                    15f, $"s04_c_cycle{cycle}_joined");
                yield return new WaitForSecondsRealtime(0.25f);
                _lobby.Leave();
                yield return WaitUntil(() => !_lobby.IsActive && FirmMember.Local == null, 10f, $"s04_c_cycle{cycle}_left");
                yield return new WaitForSecondsRealtime(0.2f);
            }

            // Rejoin #6 and play match
            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            LobbyRoster.Instance.RequestReady(true);
            float deadline = Time.unscaledTime + 110f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_race != null && _race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.2f);
            }
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s04_c_reception");
            // Post-match leave & rejoin #7
            _lobby.Leave();
            yield return WaitUntil(() => !_lobby.IsActive, 10f, "s04_c_postmatch_left");
            yield return ClientJoinWithRetry();
            Check("s04_c_postmatch_rejoined", FirmMember.Local != null && InReception(), "ok");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S05: RECEPTION LOBBY RPC SPAM STORM (4-player 6s rapid RPC contention)
        // =========================================================================
        IEnumerator HostS05()
        {
            yield return WaitLobbyReadyAndHost(4, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            float endSpam = Time.unscaledTime + 6.0f;
            bool toggle = false;
            while (Time.unscaledTime < endSpam)
            {
                toggle = !toggle;
                if (toggle) LobbyRoster.Instance.RequestLaunch();
                else LobbyRoster.Instance.RequestCancelLaunch();
                LobbyRoster.Instance.RequestFirm(toggle ? 0 : 1);
                yield return new WaitForSecondsRealtime(0.12f);
            }

            if (LobbyRoster.Instance.Launching)
                LobbyRoster.Instance.RequestCancelLaunch();
            yield return new WaitForSecondsRealtime(2.5f);
            if (LobbyRoster.Instance.RunInProgress)
            {
                // Countdown already completed naturally during/after settle - verify clean running state!
                Note("Run started directly from settled launch countdown.");
                yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                    25f, "s05_f1_running");
            }
            else
            {
                Check("s05_firms_valid", LobbyRoster.Instance.Count == 4 && Mathf.Abs(LobbyRoster.Instance.FirmSize(0) - LobbyRoster.Instance.FirmSize(1)) <= 2,
                    $"f0={LobbyRoster.Instance.FirmSize(0)} f1={LobbyRoster.Instance.FirmSize(1)}");
                yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 3, 20f, "s05_ready_settled");
                yield return HostLaunchAndWaitFloor1("s05");
            }

            FirmMember carrier = FindRemoteMember();
            yield return EnsureMemberHasBriefcase(carrier, "s05");
            yield return AscendAllFloorsAndFinish("s05", carrier);
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && AllMembersInReception(), 20f, "s05_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS05()
        {
            yield return ClientJoinWithRetry();
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            float endSpam = Time.unscaledTime + 6.0f;
            int step = 0;
            while (Time.unscaledTime < endSpam && !LobbyRoster.Instance.RunInProgress)
            {
                step++;
                LobbyRoster.Instance.RequestFirm((step + _slot) % 2);
                LobbyRoster.Instance.RequestFitting((step % 3) == 0);
                LobbyRoster.Instance.RequestReady((step % 2) == 0);
                yield return new WaitForSecondsRealtime(0.12f);
            }

            LobbyRoster.Instance.RequestFitting(false);
            yield return new WaitForSecondsRealtime(0.4f);
            LobbyRoster.Instance.RequestReady(true);

            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1,
                40f, $"s05_c{_slot}_f1");
            float deadline = Time.unscaledTime + 110f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.2f);
            }
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s05_c{_slot}_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S06: HOST KICK IN RECEPTION & MID-MATCH WHILE CARRYING BRIEFCASE
        // =========================================================================
        IEnumerator HostS06()
        {
            yield return WaitLobbyReadyAndHost(3, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            // Find a non-host clientId to kick in Reception
            int victimClientId = FirstRemoteClientId();
            Check("s06_victim_found", victimClientId >= 0, $"id={victimClientId}");
            LobbyRoster.Instance.RequestKick(victimClientId);
            yield return WaitUntil(() => LobbyRoster.Instance.Count == 2 && FirmMember.All.Count == 2, 10f, "s06_kicked_in_reception");

            // Wait for victim to rejoin Reception
            yield return WaitUntil(() => LobbyRoster.Instance.Count == 3 && LobbyRoster.Instance.ReadyCount >= 2, 25f, "s06_victim_rejoined");
            yield return HostLaunchAndWaitFloor1("s06");

            // Give briefcase to a remote member and kick that exact carrier mid-match!
            FirmMember carrier = FindRemoteMember();
            Check("s06_carrier_target", carrier != null && carrier.Owner != null, $"carrier={carrier}");
            int kickId = carrier.Owner.ClientId;
            yield return EnsureMemberHasBriefcase(carrier, "s06_carry");
            LobbyRoster.Instance.RequestKick(kickId);

            yield return WaitUntil(() => FirmMember.All.Count == 2, 10f, "s06_carrier_kicked_midmatch");
            yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried && Briefcase.Current != null,
                8f, "s06_case_dropped_on_kick");
            Vector3 dropPos = Briefcase.Current.Position;
            Check("s06_case_valid_floor1", InsideCurrentFloorOrMargin(dropPos, 2f), $"pos={dropPos}");
            if (!InsideCurrentFloorOrMargin(dropPos, 2f))
                Bug("KICK_CARRIER_CASE_LOST", $"Briefcase dropped out of bounds on carrier kick: {dropPos}");

            FirmMember survivor = FindRemoteMember();
            if (survivor == null)
                survivor = FirmMember.Local;
            yield return EnsureMemberHasBriefcase(survivor, "s06_survivor");
            yield return AscendAllFloorsAndFinish("s06", survivor);
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s06_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS06()
        {
            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            _sampling = true;
            LobbyRoster.Instance.RequestReady(true);

            // Poll for Reception kick OR match start
            float deadline = Time.unscaledTime + 150f;
            bool handledReceptionKick = false;
            bool sawMatch = false;
            while (Time.unscaledTime < deadline)
            {
                if (MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running)
                    sawMatch = true;

                if (!sawMatch && !handledReceptionKick && (_localKicked || !_lobby.IsActive))
                {
                    handledReceptionKick = true;
                    yield return WaitUntil(() => !_lobby.IsActive && FirmMember.Local == null, 8f, $"s06_c{_slot}_disconnected_after_kick");
                    yield return new WaitForSecondsRealtime(2.0f);
                    var title = FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
                    var problem = FindAnyObjectByType<ProblemPanel>(FindObjectsInactive.Include);
                    bool backOnTitle = title != null && title.gameObject.activeInHierarchy && (problem == null || !problem.gameObject.activeInHierarchy);
                    Check($"s06_c{_slot}_title_visible", backOnTitle, $"kicked={_localKicked} title={title?.gameObject.activeInHierarchy} problem={problem?.gameObject.activeInHierarchy}");
                    _localKicked = false;
                    yield return ClientJoinWithRetry();
                    FreezeGameMenu();
                    if (LobbyRoster.Instance != null)
                        LobbyRoster.Instance.RequestReady(true);
                }

                if (sawMatch && _race != null && _race.Floor == 1 && MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running)
                {
                    if (Briefcase.Current != null && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                        && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                        FirmMember.Local.RequestInteract();

                    if (_localKicked || !_lobby.IsActive)
                    {
                        yield return WaitUntil(() => !_lobby.IsActive && FirmMember.Local == null, 8f, $"s06_c{_slot}_midmatch_kick_clean");
                        yield return new WaitForSecondsRealtime(2.5f);
                        Capture($"s06_c{_slot}_after_midmatch_kick.png");
                        var title = FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
                        var problem = FindAnyObjectByType<ProblemPanel>(FindObjectsInactive.Include);
                        bool backOnTitle = title != null && title.gameObject.activeInHierarchy && (problem == null || !problem.gameObject.activeInHierarchy);
                        Check($"s06_c{_slot}_midmatch_title_visible", backOnTitle, $"kicked={_localKicked} title={title?.gameObject.activeInHierarchy} problem={problem?.gameObject.activeInHierarchy}");
                        Check($"s06_c{_slot}_notified_kick", _localKicked, $"kicked={_localKicked}");
                        yield return FinishAndQuit();
                        yield break;
                    }
                }

                if (MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Ended)
                    break;
                yield return new WaitForSecondsRealtime(0.2f);
            }

            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s06_c{_slot}_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S07: BRIEFCASE TUG-OF-WAR & KILL-ON-PICKUP RACE (3 Players Hammering Same Frame)
        // =========================================================================
        IEnumerator HostS07()
        {
            yield return WaitLobbyReadyAndHost(3, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 2, 20f, "s07_clients_ready");
            yield return HostLaunchAndWaitFloor1("s07");
            yield return WaitUntil(() => Briefcase.Current != null, 8f, "s07_briefcase_present");

            // Pack all 3 around the Briefcase
            Vector3 casePos = Briefcase.Current.Position;
            for (int i = 0; i < FirmMember.All.Count; i++)
                FirmMember.All[i].ServerTeleport(casePos + new Vector3(i * 0.4f - 0.4f, 0.1f, 0.4f));

            float endChaos = Time.unscaledTime + 6.5f;
            float deadCarryTimer = 0f;
            int maxSimultaneousCarriers = 0;
            bool invalidCasePos = false;
            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            float nextKill = Time.unscaledTime + 0.8f;

            while (Time.unscaledTime < endChaos)
            {
                if (!MatchDirector.Instance.IsCarrying(FirmMember.Local))
                    FirmMember.Local.RequestInteract();
                else if (UnityEngine.Random.value < 0.35f)
                    FirmMember.Local.RequestDrop();

                if (UnityEngine.Random.value < 0.25f) weapons.PullTrigger();
                else weapons.ReleaseTrigger();

                // Kill whoever currently carries it periodically to test atomic drop-on-death
                if (Time.unscaledTime >= nextKill)
                {
                    nextKill = Time.unscaledTime + 0.9f;
                    FirmMember curCarrier = MatchDirector.Instance.Carrier();
                    if (curCarrier != null && curCarrier != FirmMember.Local)
                    {
                        Health hp = curCarrier.GetComponent<Health>();
                        hp?.ApplyDamage(1000f, curCarrier.Position, Vector3.down, -1);
                    }
                }

                // Every frame invariant check!
                int carryingCount = 0;
                for (int i = 0; i < FirmMember.All.Count; i++)
                {
                    if (MatchDirector.Instance.IsCarrying(FirmMember.All[i]))
                        carryingCount++;
                }
                if (carryingCount > maxSimultaneousCarriers) maxSimultaneousCarriers = carryingCount;

                FirmMember active = MatchDirector.Instance.Carrier();
                if (active != null)
                {
                    Health ah = active.GetComponent<Health>();
                    if (ah != null && (ah.IsDead || ah.IsKnockedOut))
                    {
                        deadCarryTimer += Time.unscaledDeltaTime;
                        if (deadCarryTimer > 0.5f)
                            Bug("DEAD_PLAYER_CARRYING", $"Dead/knocked carrier kept Briefcase for {deadCarryTimer:0.2f}s");
                    }
                    else deadCarryTimer = 0f;
                }
                else deadCarryTimer = 0f;

                if (Briefcase.Current == null || float.IsNaN(Briefcase.Current.Position.x))
                    invalidCasePos = true;

                yield return null;
            }
            weapons.ReleaseTrigger();

            Check("s07_single_carrier_invariant", maxSimultaneousCarriers <= 1, $"maxCarriers={maxSimultaneousCarriers}");
            Check("s07_briefcase_intact", !invalidCasePos && Briefcase.Current != null, $"pos={Briefcase.Current?.Position}");
            if (maxSimultaneousCarriers > 1)
                Bug("DOUBLE_BRIEFCASE_CARRIER", $"Simultaneous carriers observed: {maxSimultaneousCarriers}");

            // Ensure everyone alive before climbing
            for (int i = 0; i < FirmMember.All.Count; i++)
            {
                Health h = FirmMember.All[i].GetComponent<Health>();
                if (h != null && (h.IsDead || h.IsKnockedOut)) h.Restore();
            }
            yield return new WaitForSecondsRealtime(0.5f);

            FirmMember winnerCarrier = FindRemoteMember();
            yield return EnsureMemberHasBriefcase(winnerCarrier, "s07_postchaos");
            yield return AscendAllFloorsAndFinish("s07", winnerCarrier);
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s07_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS07()
        {
            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            _sampling = true;
            LobbyRoster.Instance.RequestReady(true);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing, 45f, $"s07_c{_slot}_f1");
            float endChaos = Time.unscaledTime + 7.5f;
            var weapons = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<WeaponHolder>() : null;
            while (Time.unscaledTime < endChaos && _race.Floor == 1)
            {
                if (FirmMember.Local != null && Briefcase.Current != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 3.0f)
                {
                    if (!MatchDirector.Instance.IsCarrying(FirmMember.Local)) FirmMember.Local.RequestInteract();
                    else if (_slot == 1) FirmMember.Local.RequestDrop();
                }
                if (weapons != null && Time.frameCount % 9 == 0) weapons.Reload();
                yield return new WaitForSecondsRealtime(0.05f);
            }

            float deadline = Time.unscaledTime + 110f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.2f);
            }
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s07_c{_slot}_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S08: HIGH-LATENCY 200ms RTT CHAOS (Movement, Stairs, Glass, Combat, Ascent)
        // =========================================================================
        IEnumerator HostS08()
        {
            yield return WaitLobbyReadyAndHost(3, 35f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            yield return DriveMovementCheck("s08_reception", 0.8f, 0.5f, 0.5f);
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 2, 25f, "s08_clients_ready");
            yield return HostLaunchAndWaitFloor1("s08");

            yield return DriveMovementCheck("s08_f1", 0.7f, 0.4f, 0.4f);

            // Shoot breakable glass under 200ms RTT
            GlassPane pane = FindClearGlassPane();
            if (pane != null)
            {
                Vector3 n = pane.Normal.normalized;
                Vector3 stand = pane.Centre + n * 2.2f - Vector3.up * 0.6f;
                if (Physics.Raycast(stand + Vector3.up, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    stand.y = hit.point.y + 0.1f;
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return FaceWorld(pane.Centre);
                var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
                weapons.PullTrigger();
                yield return new WaitForSecondsRealtime(0.15f);
                weapons.ReleaseTrigger();
                yield return new WaitForSecondsRealtime(0.5f);
                Check("s08_glass_broken_200ms", pane.IsBroken, $"pane={pane.name}");
            }

            // Combat vs rival under 200ms RTT
            List<FirmMember> rivals = FindAllMembers(sameFirm: false);
            FirmMember rival = rivals.Count > 0 ? rivals[0] : FindRemoteMember();
            if (rival != null)
            {
                Vector3 stand = FindClearStandNear(rival.Position, rival.transform);
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.35f);
                yield return FaceWorld(rival.Position + Vector3.up * 1.15f);
                Health hp = rival.GetComponent<Health>();
                float before = hp.Current;
                var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
                for (int i = 0; i < 4; i++)
                {
                    yield return FaceWorld(rival.Position + Vector3.up * 1.15f);
                    weapons.PullTrigger();
                    yield return new WaitForSecondsRealtime(0.08f);
                    weapons.ReleaseTrigger();
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                float after = hp.Current;
                Check("s08_combat_200ms", after < before, $"HP {before:0.0}->{after:0.0}");
            }

            yield return EnsureMemberHasBriefcase(rival, "s08");
            yield return AscendAllFloorsAndFinish("s08", rival);
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 25f, "s08_reception");
            yield return FinishAndQuit();
        }

        IEnumerator ClientS08()
        {
            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            _sampling = true;
            LobbyRoster.Instance.RequestReady(true);
            yield return DriveMovementCheck($"s08_c{_slot}_reception", 0.7f, 0.4f, 0.4f);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                50f, $"s08_c{_slot}_f1");
            yield return DriveMovementCheck($"s08_c{_slot}_f1", 0.7f, 0.4f, 0.4f);

            float deadline = Time.unscaledTime + 120f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 25f, $"s08_c{_slot}_reception");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S09: UI LOCKOUT STRESS (Fitting Room & GameMenu Held Across Launch/Lift/End/HostKill)
        // =========================================================================
        IEnumerator HostS09()
        {
            yield return WaitLobbyReadyAndHost(3, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            // Wait briefly for C1 to open FittingRoom and C2 to open GameMenu, then force-launch via RequestLaunch!
            yield return new WaitForSecondsRealtime(2.5f);
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                25f, "s09_m1_floor1");

            FirmMember c1 = FindRemoteMember();
            yield return EnsureMemberHasBriefcase(c1, "s09_m1");
            yield return AscendAllFloorsAndFinish("s09_m1", c1);
            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, "s09_m1_reception");

            // Match 2: launch and let C2 hold GameMenu open on Floor 1 when Host abruptly SIGKILLs!
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 15f, "s09_m2_ready");
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                25f, "s09_m2_floor1");
            yield return new WaitForSecondsRealtime(2.5f);
            Check("s09_host_killed_in_m2", true, "killing host mid-match");
            WriteReportImmediate("intentionally_killed_host_m2_f1");
            Process.GetCurrentProcess().Kill();
        }

        IEnumerator ClientS09()
        {
            yield return ClientJoinWithRetry();
            _sampling = true;

            if (_slot == 1)
            {
                // Ready first, then open FittingRoom and stay inside when Host launches!
                LobbyRoster.Instance.RequestReady(true);
                yield return new WaitForSecondsRealtime(0.4f);
                var mirror = FindAnyObjectByType<FittingRoomMirror>();
                if (mirror != null && FittingRoom.Instance != null)
                {
                    FittingRoom.Instance.Enter(mirror);
                    yield return WaitUntil(() => FittingRoom.Instance.IsOpen, 5f, "s09_c1_fitting_opened");
                }

                yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                    40f, "s09_c1_m1_f1");
                yield return new WaitForSecondsRealtime(0.5f);
                bool forcedOut = FittingRoom.Instance == null || !FittingRoom.Instance.IsOpen;
                Check("s09_fitting_forced_closed_on_launch", forcedOut, $"isOpen={FittingRoom.Instance?.IsOpen}");
                if (!forcedOut)
                {
                    Bug("FITTING_LOCKED_IN_MATCH", "FittingRoom stayed open after match launched on Floor 1.");
                    Capture("FAIL_s09_fitting_locked.png");
                }
                yield return DriveMovementCheck("s09_c1_after_fitting", 0.5f, 0.3f, 0.3f);
            }
            else
            {
                // Slot 2: open GameMenu across Launch, Lift transition, End, and Host Kill!
                LobbyRoster.Instance.RequestReady(true);
                yield return new WaitForSecondsRealtime(0.3f);
                var menu = FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include);
                menu?.Open();
                yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                    40f, "s09_c2_m1_f1");
                menu?.Resume();
                yield return new WaitForSecondsRealtime(0.2f);
                Check("s09_c2_resumed_cleanly_f1", !GameMenu.OpenInGame, $"open={GameMenu.OpenInGame}");
                yield return DriveMovementCheck("s09_c2_after_menu", 0.5f, 0.3f, 0.3f);
            }

            // Pick up briefcase in M1
            float deadline = Time.unscaledTime + 110f;
            while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
            {
                if (_race.Floor == 1 && Briefcase.Current != null
                    && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                    && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                    FirmMember.Local.RequestInteract();

                // Slot 2 opens GameMenu as match reaches top floor victory transition
                if (_slot == 2 && _race.Floor == _race.FloorCount && MatchDirector.Instance.Phase == MatchPhase.Running)
                    FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include)?.Open();
                yield return new WaitForSecondsRealtime(0.2f);
            }

            yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s09_c{_slot}_m1_reception");
            if (_slot == 2)
                FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include)?.Resume();
            LobbyRoster.Instance?.RequestReady(true);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1, 30f, $"s09_c{_slot}_m2_f1");
            if (_slot == 2)
                FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include)?.Open();

            // Wait for Host SIGKILL recovery to Title
            yield return WaitUntil(() => !_lobby.IsActive && FirmMember.Local == null, 25f, $"s09_c{_slot}_recovered_host_kill");
            yield return new WaitForSecondsRealtime(2.5f);
            Capture($"s09_c{_slot}_after_host_kill.png");
            var title = FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
            var problem = FindAnyObjectByType<ProblemPanel>(FindObjectsInactive.Include);
            bool backOnTitle = (title != null && title.gameObject.activeInHierarchy) || (problem != null && problem.gameObject.activeInHierarchy);
            bool menuClosedOnTitle = !GameMenu.OpenInGame && (FittingRoom.Instance == null || !FittingRoom.Instance.IsOpen);
            Check($"s09_c{_slot}_clean_title_after_host_kill", backOnTitle && menuClosedOnTitle,
                $"titleActive={title?.gameObject.activeInHierarchy} problemActive={problem?.gameObject.activeInHierarchy} openInGame={GameMenu.OpenInGame} fitting={FittingRoom.Instance?.IsOpen}");
            if (!menuClosedOnTitle)
                Bug("STALE_OVERLAY_AFTER_HOST_KILL", $"Overlay stuck after host kill: menu={GameMenu.OpenInGame} fitting={FittingRoom.Instance?.IsOpen}");
            yield return FinishAndQuit();
        }

        // =========================================================================
        // S10: 3-PLAYER DESTRUCTION STORM & 3-MATCH ENDURANCE (15 Floors + Leak Watch)
        // =========================================================================
        IEnumerator HostS10()
        {
            yield return WaitLobbyReadyAndHost(3, 30f);
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            FreezeGameMenu();
            _sampling = true;

            for (int m = 1; m <= 3; m++)
            {
                yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 2, 20f, $"s10_m{m}_ready");
                yield return HostLaunchAndWaitFloor1($"s10_m{m}");

                // Host shatters up to 5 panes + throws 2 props + tests gadget/weapon on Floor 1
                yield return ShatterAndThrowStorm(m, maxPanes: 5, maxProps: 2);
                VerifyAllMembersOnFloor($"s10_m{m}_after_storm");

                FirmMember carrier = FindRemoteMember();
                yield return EnsureMemberHasBriefcase(carrier, $"s10_m{m}");
                yield return AscendAllFloorsAndFinish($"s10_m{m}", carrier);
                yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && AllMembersInReception(), 20f, $"s10_m{m}_reception");
                LogSoakSnapshot($"S10_Match{m}");
            }
            yield return FinishAndQuit();
        }

        IEnumerator ClientS10()
        {
            yield return ClientJoinWithRetry();
            FreezeGameMenu();
            _sampling = true;

            for (int m = 1; m <= 3; m++)
            {
                LobbyRoster.Instance.RequestReady(true);
                yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running && _race.Floor == 1 && _race.Stage == RaceStage.Playing,
                    45f, $"s10_c{_slot}_m{m}_f1");

                // Clients shoot nearby panes & carry Briefcase
                var weapons = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<WeaponHolder>() : null;
                if (weapons != null)
                {
                    weapons.PullTrigger();
                    yield return new WaitForSecondsRealtime(0.18f);
                    weapons.ReleaseTrigger();
                }

                float deadline = Time.unscaledTime + 85f;
                while (Time.unscaledTime < deadline && MatchDirector.Instance != null && MatchDirector.Instance.Phase != MatchPhase.Ended)
                {
                    if (_race.Floor == 1 && Briefcase.Current != null
                        && MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried
                        && FirmMember.Local != null && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 2.6f)
                        FirmMember.Local.RequestInteract();
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                yield return WaitUntil(() => !LobbyRoster.Instance.RunInProgress && InReception(), 20f, $"s10_c{_slot}_m{m}_reception");
                LogSoakSnapshot($"S10_Client{_slot}_Match{m}");
            }
            yield return FinishAndQuit();
        }

        // =========================================================================
        // SHARED CHAOS HELPERS
        // =========================================================================
        IEnumerator WaitLobbyReadyAndHost(int expectedCount, float timeout)
        {
            yield return WaitUntil(() => _lobby != null && _lobby.Ready, 15f, "lobby_ready");
            if (_failures > 0) yield break;
            _lobby.Host();
            yield return WaitUntil(() => PlayerMotor.Local != null && FirmMember.Local != null
                && LobbyRoster.Instance != null && LobbyRoster.Instance.Count == expectedCount,
                timeout, $"host_wait_{expectedCount}_players");
        }

        IEnumerator ClientJoinWithRetry()
        {
            yield return WaitUntil(() => _lobby != null && _lobby.Ready, 15f, "lobby_ready");
            if (_failures > 0) yield break;

            bool connected = false;
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                _lobby.JoinLocal();
                float wait = Time.unscaledTime + 8f;
                while (Time.unscaledTime < wait)
                {
                    if (PlayerMotor.Local != null && FirmMember.Local != null && LobbyRoster.Instance != null)
                    {
                        connected = true;
                        break;
                    }
                    if (!_lobby.IsActive && _lobby.Problem != LobbyProblem.None)
                        break;
                    yield return null;
                }
                if (connected) break;
                Note($"JoinLocal attempt {attempt} ended ({_lobby.Problem}), retrying...");
                yield return new WaitForSecondsRealtime(0.6f);
            }
            Check($"client_{_slot}_joined", connected, $"role={_role} members={FirmMember.All.Count}");
        }

        IEnumerator HostLaunchAndWaitFloor1(string tag)
        {
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running
                && _race != null && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                25f, $"{tag}_f1_running");
            yield return new WaitForSecondsRealtime(0.35f);
        }

        IEnumerator EnsureMemberHasBriefcase(FirmMember member, string tag)
        {
            yield return WaitUntil(() => Briefcase.Current != null, 10f, $"{tag}_case_present");
            if (member == null) yield break;

            float deadline = Time.unscaledTime + 12f;
            while (Time.unscaledTime < deadline && !MatchDirector.Instance.IsCarrying(member))
            {
                if (MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried)
                {
                    FirmMember other = MatchDirector.Instance.Carrier();
                    if (other != null && other != member)
                        MatchDirector.Instance.ServerDrop(other, DropCause.Manual);
                }
                if (Briefcase.Current != null)
                {
                    Vector3 spot = Briefcase.Current.Position + Vector3.up * 0.25f;
                    Health h = member.GetComponent<Health>();
                    if (h != null && (h.IsDead || h.IsKnockedOut)) h.Restore();
                    member.ServerTeleport(spot);
                    if (member == FirmMember.Local)
                        FirmMember.Local.RequestInteract();
                }
                yield return new WaitForSecondsRealtime(0.35f);
            }
            Check($"{tag}_carrying_case", MatchDirector.Instance.IsCarrying(member), $"carrier={MatchDirector.Instance.Carrier()}");
        }

        IEnumerator AscendAllFloorsAndFinish(string tag, FirmMember carrier)
        {
            for (int f = 1; f < _race.FloorCount; f++)
            {
                yield return WaitUntil(() => _race.Floor == f && _race.Stage == RaceStage.Playing, 25f, $"{tag}_wait_f{f}");
                TeleportToExitLiftCar(carrier);
                yield return WaitUntil(() => _race.Floor == f + 1, 25f, $"{tag}_ascend_{f}_{f + 1}");
            }
            yield return WaitUntil(() => _race.Floor == _race.FloorCount && _race.IsTopFloor && _race.Stage == RaceStage.Playing, 15f, $"{tag}_top");
            TeleportToOffice(carrier);
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, $"{tag}_ended");
        }

        void TeleportToExitLiftCar(FirmMember carrier)
        {
            if (carrier == null || _race.Current == null) return;
            BuiltFloor built = _race.Current;
            FloorLayout layout = built.Layout;
            Vector3 liftPos = built.World(layout.ExitLift.CarX, layout.ExitLift.CarY, layout.ExitLift.Level * FloorLayout.StoreyHeight + 0.1f);
            Health h = carrier.GetComponent<Health>();
            if (h != null && (h.IsDead || h.IsKnockedOut)) h.Restore();
            carrier.ServerTeleport(liftPos);
        }

        void TeleportToOffice(FirmMember carrier)
        {
            if (carrier == null || _race.Current == null) return;
            FloorLayout top = _race.Current.Layout;
            Vector3 officeCenter = _race.Current.World((top.OfficeX0 + top.OfficeX1) * 0.5f, (top.OfficeY0 + top.OfficeY1) * 0.5f, 0.1f);
            Health h = carrier.GetComponent<Health>();
            if (h != null && (h.IsDead || h.IsKnockedOut)) h.Restore();
            carrier.ServerTeleport(officeCenter);
        }

        void VerifyAllMembersOnFloor(string tag)
        {
            if (_race.Current == null) return;
            float floorY = _race.Current.Root.transform.position.y;
            int bad = 0;
            for (int i = 0; i < FirmMember.All.Count; i++)
            {
                Vector3 p = FirmMember.All[i].Position;
                bool inRec = LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(p);
                if (inRec || !InsideCurrentFloorOrMargin(p, 3f) || p.y < floorY - 1.5f || float.IsNaN(p.x))
                    bad++;
            }
            Check($"{tag}_all_on_floor", bad == 0, $"bad={bad}/{FirmMember.All.Count}");
            if (bad > 0)
                Bug("BAD_FLOOR_SPAWN", $"[{tag}] {bad}/{FirmMember.All.Count} players outside floor bounds.");
        }

        bool InsideCurrentFloorOrMargin(Vector3 worldPos, float margin)
        {
            if (_race == null || _race.Current == null || _race.Current.Root == null) return true;
            Vector3 local = worldPos - _race.Current.Root.transform.position;
            return local.x >= -margin && local.x <= 40f + margin && local.z <= margin && local.z >= -32f - margin;
        }

        IEnumerator ShatterAndThrowStorm(int match, int maxPanes, int maxProps)
        {
            GlassPane[] panes = _race.Current.Root.GetComponentsInChildren<GlassPane>(true);
            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            int shattered = 0;
            for (int i = 0; i < panes.Length && shattered < maxPanes; i++)
            {
                GlassPane gp = panes[i];
                if (gp == null || gp.IsBroken || Mathf.Abs(gp.Centre.y - _race.Current.Root.transform.position.y) >= 3f) continue;
                Vector3 stand = gp.Centre + gp.Normal.normalized * 2.0f - Vector3.up * 0.6f;
                if (!Physics.Raycast(stand + Vector3.up, Vector3.down, out RaycastHit fh, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                stand.y = fh.point.y + 0.1f;
                if (!InsideCurrentFloorOrMargin(stand, -1f)) continue;
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.15f);
                yield return FaceWorld(gp.Centre, 0.8f);
                weapons.PullTrigger();
                yield return new WaitForSecondsRealtime(0.08f);
                weapons.ReleaseTrigger();
                yield return new WaitForSecondsRealtime(0.15f);
                if (gp.IsBroken) shattered++;
            }
            Note($"S10_M{match}: Host shattered {shattered} panes");

            var carrier = PlayerMotor.Local.GetComponent<ItemCarrier>();
            Pickup[] pickups = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            int thrown = 0;
            for (int i = 0; i < pickups.Length && thrown < maxProps; i++)
            {
                Pickup p = pickups[i];
                if (p == null || p.State != PickupState.InWorld || !p.Offered || p.Definition == null || p.Definition.WeightKg >= 40f) continue;
                Vector3 stand = FindClearStandNear(p.transform.position, p.transform);
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.15f);
                yield return FaceWorld(p.transform.position, 0.8f);
                carrier.LocalTake(p);
                yield return new WaitForSecondsRealtime(0.25f);
                if (p.State == PickupState.Held)
                {
                    if (p.Definition.Kind == ItemKind.Gadget)
                        carrier.LocalUse();
                    else
                        carrier.LocalThrow(PlayerCamera.Instance != null ? PlayerCamera.Instance.transform.forward : Vector3.forward);
                    thrown++;
                    yield return new WaitForSecondsRealtime(1.1f);
                    float fy = _race.Current.Root.transform.position.y;
                    if (p != null && p.State != PickupState.Away && p.transform.position.y < fy - 0.8f)
                        Bug("S10_PROP_TUNNEL", $"M{match}: {p.name} fell below floor {p.transform.position.y:0.2}m < {fy:0.2}m");
                }
            }
            Note($"S10_M{match}: Host threw/used {thrown} pickups");
        }

        GlassPane FindClearGlassPane()
        {
            if (_race.Current == null) return null;
            GlassPane[] panes = _race.Current.Root.GetComponentsInChildren<GlassPane>(true);
            foreach (GlassPane gp in panes)
            {
                if (gp.IsBroken || Mathf.Abs(gp.Centre.y - PlayerMotor.Local.transform.position.y) >= 3f) continue;
                Vector3 stand = gp.Centre + gp.Normal.normalized * 2.2f - Vector3.up * 0.6f;
                if (InsideCurrentFloorOrMargin(stand, -1.5f)
                    && Physics.Raycast(stand + Vector3.up, Vector3.down, out _, 3f, ~0, QueryTriggerInteraction.Ignore))
                    return gp;
            }
            return panes.Length > 0 ? panes[0] : null;
        }

        FirmMember FindRemoteMember()
        {
            for (int i = 0; i < FirmMember.All.Count; i++)
                if (FirmMember.All[i] != FirmMember.Local) return FirmMember.All[i];
            return null;
        }

        FirmMember FindMember(bool sameFirm, int skipIndex)
        {
            int localFirm = FirmMember.Local != null ? FirmMember.Local.Firm : 0;
            int found = 0;
            for (int i = 0; i < FirmMember.All.Count; i++)
            {
                FirmMember m = FirmMember.All[i];
                if (m == FirmMember.Local) continue;
                if ((m.Firm == localFirm) != sameFirm) continue;
                if (found++ == skipIndex) return m;
            }
            return null;
        }

        List<FirmMember> FindAllMembers(bool sameFirm)
        {
            var list = new List<FirmMember>();
            int localFirm = FirmMember.Local != null ? FirmMember.Local.Firm : 0;
            for (int i = 0; i < FirmMember.All.Count; i++)
            {
                FirmMember m = FirmMember.All[i];
                if (m != FirmMember.Local && (m.Firm == localFirm) == sameFirm)
                    list.Add(m);
            }
            return list;
        }

        int FirstRemoteClientId()
        {
            if (LobbyRoster.Instance == null) return -1;
            int localId = FirmMember.Local != null && FirmMember.Local.Owner != null ? FirmMember.Local.Owner.ClientId : -99;
            for (int i = 0; i < LobbyRoster.Instance.Count; i++)
                if (LobbyRoster.Instance[i].ClientId != localId)
                    return LobbyRoster.Instance[i].ClientId;
            return -1;
        }

        bool InReception() => PlayerMotor.Local != null && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position);

        bool AllMembersInReception()
        {
            if (LobbyRoom.Instance == null) return false;
            for (int i = 0; i < FirmMember.All.Count; i++)
                if (!LobbyRoom.Instance.Contains(FirmMember.All[i].Position)) return false;
            return true;
        }

        Vector3 FindClearStandNear(Vector3 pos, Transform targetRoot)
        {
            Vector3[] dirs = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right };
            foreach (Vector3 d in dirs)
            {
                Vector3 cand = pos + d * 1.4f;
                if (!InsideCurrentFloorOrMargin(cand, -1.5f)) continue;
                if (!Physics.Raycast(cand + Vector3.up * 1.2f, Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (fh.normal.y < 0.9f || Mathf.Abs(fh.point.y - pos.y) > 0.6f) continue;
                cand.y = fh.point.y + 0.05f;
                if (!Physics.Linecast(cand + Vector3.up * 1.4f, pos + Vector3.up * 1.0f, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                    || hit.transform.IsChildOf(targetRoot))
                    return cand;
            }
            return pos + Vector3.back * 1.2f;
        }

        void MoveMouse(Vector2 counts)
        {
            if (_mouse != null) InputSystem.QueueStateEvent(_mouse, new MouseState { delta = counts });
        }

        bool AimStep(float yaw, float pitchDeg)
        {
            PlayerCamera cam = PlayerCamera.Instance;
            if (cam == null) return false;
            MovementProfile profile = PlayerMotor.Local != null ? PlayerMotor.Local.Profile : null;
            float turn = Mathf.DeltaAngle(cam.Yaw, yaw);
            float tilt = Mathf.Clamp(pitchDeg, -85f, 85f) - cam.Pitch;
            if (Mathf.Abs(turn) < 1.0f && Mathf.Abs(tilt) < 1.0f) { MoveMouse(Vector2.zero); return false; }
            float perCount = (profile != null ? profile.MouseSensitivity : 0.12f) * Mathf.Max(InputPrefs.LookSensitivity, 0.05f);
            MoveMouse(new Vector2(turn, -tilt) * (0.5f / perCount));
            return true;
        }

        IEnumerator FaceWorld(Vector3 targetWorld, float timeout = 1.2f)
        {
            PlayerCamera cam = PlayerCamera.Instance;
            Vector3 from = cam != null ? cam.transform.position : PlayerMotor.Local.transform.position + Vector3.up * 1.5f;
            Vector3 dir = targetWorld - from;
            if (dir.sqrMagnitude < 1e-6f) yield break;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-6f) yield break;
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float until = Time.unscaledTime + timeout;
            int settled = 0;
            while (Time.unscaledTime < until)
            {
                settled = AimStep(yaw, pitch) ? 0 : settled + 1;
                if (settled >= 3) break;
                yield return null;
            }
            MoveMouse(Vector2.zero);
        }

        IEnumerator DriveMovementCheck(string label, float leg1, float leg2, float leg3)
        {
            PlayerMotor motor = PlayerMotor.Local;
            if (motor == null) yield break;
            int corrBefore = motor.CorrectionCount;
            Vector3 startPos = motor.transform.position;
            float peakSpeed = 0f, worstCorr = 0f;

            for (float end = Time.unscaledTime + leg1; Time.unscaledTime < end;)
            {
                SendKeys(Key.W, Key.LeftShift);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstCorr = Mathf.Max(worstCorr, motor.LastCorrectionMetres);
                yield return null;
            }
            for (float end = Time.unscaledTime + leg2; Time.unscaledTime < end;)
            {
                SendKeys(Key.D, Key.Space);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstCorr = Mathf.Max(worstCorr, motor.LastCorrectionMetres);
                yield return null;
            }
            for (float end = Time.unscaledTime + leg3; Time.unscaledTime < end;)
            {
                SendKeys(Key.S);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstCorr = Mathf.Max(worstCorr, motor.LastCorrectionMetres);
                yield return null;
            }
            SendKeys();
            float disp = Vector3.Distance(startPos, motor.transform.position);
            int deltaCorr = motor.CorrectionCount - corrBefore;
            Note($"Move[{label}]: disp={disp:0.00}m peak={peakSpeed:0.00}m/s corr={deltaCorr} worst={worstCorr:0.000}m");
            if (deltaCorr > 0 && worstCorr > 0.6f)
                Bug("NET_CORRECTION_SPIKE", $"Movement[{label}] suffered {deltaCorr} corrections (worst={worstCorr:0.00}m)");
            Check($"move_{label}", disp >= 0.5f || peakSpeed >= 1.8f, $"disp={disp:0.00}m");
        }

        void SendKeys(params Key[] keys)
        {
            if (_keyboard != null)
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        }

        void FreezeGameMenu()
        {
            var menu = FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include);
            if (menu == null) return;
            menu.Resume();
        }

        void LogSoakSnapshot(string tag)
        {
            long managedMb = GC.GetTotalMemory(false) / (1024 * 1024);
            long totalMb = Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            int props = FindObjectsByType<Prop>(FindObjectsSortMode.None).Length;
            int glass = FindObjectsByType<GlassPane>(FindObjectsSortMode.None).Length;
            int netObjs = FindObjectsByType<NetworkObject>(FindObjectsSortMode.None).Length;
            Note($"Soak[{tag}]: Managed={managedMb}MB UnityAlloc={totalMb}MB Props={props} Glass={glass} NetObjs={netObjs}");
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
            Capture($"FAIL_{label}_{_role}_s{_slot}.png");
        }

        bool Check(string name, bool ok, string detail)
        {
            if (!ok) _failures++;
            string line = $"{(ok ? "PASS" : "FAIL")}  {name}: {detail}";
            _checks.Add(line);
            Debug.Log($"[ChaosS{_scenario:00}:{_role}{_slot}] {line}");
            return ok;
        }

        void Bug(string code, string detail)
        {
            string line = $"{code} | {detail}";
            _bugs.Add(line);
            Debug.LogWarning($"[ChaosS{_scenario:00}:{_role}{_slot}] BUG {line}");
        }

        void Note(string text)
        {
            _notes.Add(text);
            Debug.Log($"[ChaosS{_scenario:00}:{_role}{_slot}] {text}");
        }

        void Capture(string fileName) => ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));

        void WriteReportImmediate(string exitNote)
        {
            Note($"Intentional exit: {exitNote}");
            string path = Path.Combine(_outDir, $"{_role}_slot{_slot}_chaos.txt");
            File.WriteAllText(path, BuildReport(), Encoding.UTF8);
        }

        IEnumerator FinishAndQuit()
        {
            if (_done) yield break;
            _done = true;
            _sampling = false;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.35f);
            string path = Path.Combine(_outDir, $"{_role}_slot{_slot}_chaos.txt");
            File.WriteAllText(path, BuildReport(), Encoding.UTF8);
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit(_failures == 0 && _errors.Count == 0 ? 0 : 1);
        }

        string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== CHAOS S{_scenario:00} ({_role.ToUpperInvariant()} SLOT {_slot}) ===");
            sb.AppendLine($"Duration: {Time.unscaledTime - _startedAt:0.00} s | Latency: {_latencyMs * 2} ms RTT");
            sb.AppendLine($"Checks Failed: {_failures} | Bugs Flagged: {_bugs.Count} | Unity Errors: {_errors.Count}");
            if (_fpsSamples.Count > 0)
            {
                _fpsSamples.Sort();
                float sum = 0f;
                for (int i = 0; i < _fpsSamples.Count; i++) sum += _fpsSamples[i];
                sb.AppendLine($"FPS ({_fpsSamples.Count} frames): avg={sum / _fpsSamples.Count:0.0} p5={_fpsSamples[Mathf.Clamp((int)(_fpsSamples.Count * 0.05f), 0, _fpsSamples.Count - 1)]:0.0} min={_fpsSamples[0]:0.0}");
            }
            if (_pingSamples.Count > 0)
            {
                _pingSamples.Sort();
                long sum = 0;
                for (int i = 0; i < _pingSamples.Count; i++) sum += _pingSamples[i];
                sb.AppendLine($"Ping RTT (ms): avg={sum / (float)_pingSamples.Count:0.0} min={_pingSamples[0]} p95={_pingSamples[Mathf.Clamp((int)(_pingSamples.Count * 0.95f), 0, _pingSamples.Count - 1)]} max={_pingSamples[^1]}");
            }
            sb.AppendLine("\n--- BUGS / ANOMALIES ---");
            if (_bugs.Count == 0) sb.AppendLine("(none flagged)");
            for (int i = 0; i < _bugs.Count; i++) sb.AppendLine(_bugs[i]);
            sb.AppendLine("\n--- CHECKS ---");
            for (int i = 0; i < _checks.Count; i++) sb.AppendLine(_checks[i]);
            sb.AppendLine("\n--- NOTES ---");
            for (int i = 0; i < _notes.Count; i++) sb.AppendLine(_notes[i]);
            if (_errors.Count > 0)
            {
                sb.AppendLine("\n--- UNITY ERRORS ---");
                for (int i = 0; i < _errors.Count; i++) sb.AppendLine(_errors[i]);
            }
            return sb.ToString();
        }
    }
}
#endif
