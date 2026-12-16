#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

namespace CloseTheDeal.FloorRace.Dev
{
    /// <summary>
    /// Exhaustive hands-free 2-player background QA soak & mechanic probe for Seal the Deal.
    /// Activated strictly by "-qaSoak host|client" in Development builds.
    /// </summary>
    public sealed class FloorRaceDeepQaSession : MonoBehaviour
    {
        const float HardTimeoutSeconds = 540f;
        const ushort DefaultPort = 17784;

        string _role;
        string _outDir;
        ushort _port = DefaultPort;

        Keyboard _keyboard;
        Mouse _mouse;
        InputSettings.BackgroundBehavior _savedBackground;
        int _failures;
        bool _sampling;
        bool _done;
        float _startedAt;

        readonly List<string> _checks = new(96);
        readonly List<string> _bugs = new(64);
        readonly List<string> _notes = new(96);
        readonly List<string> _errors = new(32);
        readonly List<float> _fpsSamples = new(16384);
        readonly List<int> _pingSamples = new(16384);
        readonly List<string> _cashLog = new(32);

        SteamLobby _lobby;
        FloorRaceDirector _race;
        int _totalCash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string role = Arg("-qaSoak");
            if (string.IsNullOrEmpty(role))
                return;

            string normalized = role.Trim().ToLowerInvariant();
            if (normalized != "host" && normalized != "client")
                return;

            var go = new GameObject("FloorRaceDeepQaSession");
            DontDestroyOnLoad(go);
            var session = go.AddComponent<FloorRaceDeepQaSession>();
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
            _keyboard = InputSystem.AddDevice<Keyboard>("FloorRaceDeepQaKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("FloorRaceDeepQaMouse");

            Application.logMessageReceived += OnLog;
            yield return null;

            var tugboat = FindAnyObjectByType<Tugboat>();
            if (tugboat != null)
                tugboat.SetPort(_port);

            _lobby = FindAnyObjectByType<SteamLobby>();
            _race = FloorRaceDirector.Instance;
            if (_race != null)
                _race.OnCashEarned += OnCashEarned;

            Note($"Started deep QA {_role} on port {_port}; out={_outDir}");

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
                Bug("P0_SOFTLOCK", $"Deep QA exceeded {HardTimeoutSeconds:0}s hard timeout at match={MatchDirector.Instance?.Phase} race={_race?.Stage} floor={_race?.Floor}");
                Check("hard_timeout", false, $"Exceeded {HardTimeoutSeconds:0}s");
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
            if (_mouse != null && _mouse.added)
                InputSystem.RemoveDevice(_mouse);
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

        // =========================================================================
        // HOST ROUTINE: UI -> Reception -> Deep Floor 1-5 Physics/Combat -> Matches 2 & 3
        // =========================================================================
        IEnumerator HostRoutine()
        {
            yield return WaitUntil(() => _lobby != null && _lobby.Ready, 15f, "lobby_ready");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            // 0. Title -> Join -> Settings Menu Sweep (Host captures before hosting)
            yield return SweepTitleMenus();

            _lobby.Host();
            yield return WaitUntil(() => PlayerMotor.Local != null && FirmMember.Local != null
                && LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 2, 25f, "host_client_in_reception");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            FreezeGameMenu();
            _sampling = true;
            yield return new WaitForSecondsRealtime(1.0f);

            // 1. Reception Visuals, Directory Sign Clip, Secretary & Weapon-in-Lobby Probe
            AuditUiTextTruncation("Reception");
            Capture("03_reception_wide_host.png");

            // Point camera at Reception Desk & Secretary
            yield return FaceWorld(new Vector3(0f, 1.4f, 6f));
            yield return new WaitForSecondsRealtime(0.2f);
            Capture("04_reception_desk_host.png");

            // Probe Firing Weapon in Reception!
            yield return ProbeWeaponInReception();

            // Probe Fitting Room if available
            yield return ProbeFittingRoom();

            // Probe In-Game Pause Menu via Esc
            yield return ProbeInGameMenu();

            // Wait for Client to test Firm Sign-In + Ready Up
            yield return DriveMovementCheck("reception", 1.0f, 0.7f, 0.8f);
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 20f, "client_readied_m1");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            // Test Host Ready -> Cancel -> Re-Launch!
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => LobbyRoster.Instance.Launching, 5f, "launch_countdown_started");
            yield return new WaitForSecondsRealtime(0.6f);
            LobbyRoster.Instance.RequestCancelLaunch();
            yield return WaitUntil(() => !LobbyRoster.Instance.Launching, 5f, "launch_cancelled_cleanly");
            Check("cancel_launch_returned_idle", MatchDirector.Instance.Phase == MatchPhase.Waiting, $"phase={MatchDirector.Instance.Phase}");

            // Now actually launch Match 1
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running
                && _race != null && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                25f, "m1_floor1_running");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);

            // Wait briefly while Client tests Reception/Floor 1 movement
            yield return DriveMovementCheck("m1_floor1", 0.5f, 0.35f, 0.4f);

            var localHealth = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<Health>() : null;
            yield return WaitUntil(() => PlayerMotor.Local != null && PlayerMotor.Local.State != MoveState.Knocked
                && (localHealth == null || (!localHealth.IsDead && !localHealth.IsKnockedOut)), 10f, "host_grounded_before_probes");

            // 2. Stair Climbing & Physics Audit on Floor 1
            yield return ProbeStairsOnFloor1();

            // 3. Breakable Glass Physics & Walkthrough Audit
            yield return ProbeBreakableGlass();

            // 4. Props & Pickups Physics & Sync Audit
            yield return ProbePropsAndPickups();

            // 4b. AR-15 Pickup/Slot-Swap/Burst & Usable Gadgets Audit
            yield return ProbeWeaponsAndGadgets();

            // 5. Networked Combat, Ammo, Reload, Knockout & Briefcase Drop Audit
            yield return ProbeCombatVsClient();

            // 6. Host picks & drops Briefcase, then Client picks it up and ascends Floors 1 -> 5
            FirmMember clientMember = FindRemoteMember();
            Check("remote_member_found", clientMember != null, $"count={FirmMember.All.Count}");
            if (clientMember == null) { yield return FinishAndQuit(); yield break; }

            yield return ProbeBriefcaseDropAndClientCarry(clientMember);
            yield return DriveThroughRemainingFloors(1, _race.FloorCount, clientMember, captureLiftAndOffice: true);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, "m1_ended_win");
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("12_match1_win_host.png");

            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress
                && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position),
                18f, "m1_returned_to_reception");
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("13_match2_reception_host.png");
            LogSoakSnapshot("After_Match1");

            // =========================================================================
            // MATCH 2 SOAK (5 MORE FLOORS) + MATCH 3 ACTIVE MID-MATCH DISCONNECT TEST
            // =========================================================================
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 15f, "client_readied_m2");
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running
                && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                25f, "m2_floor1_running");
            yield return new WaitForSecondsRealtime(0.4f);

            AuditUiTextTruncation("Match2_Floor1");

            yield return EnsureClientHasBriefcase(clientMember);
            yield return DriveThroughRemainingFloors(1, _race.FloorCount, clientMember, captureLiftAndOffice: false);

            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 12f, "m2_ended_win");
            yield return new WaitForSecondsRealtime(0.4f);

            yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress
                && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position),
                18f, "m2_returned_to_reception");
            yield return new WaitForSecondsRealtime(0.5f);

            bool staleMenu = GameMenu.OpenInGame;
            Check("m2_menu_closed", !staleMenu, $"open={staleMenu}");
            LogSoakSnapshot("After_Match2");

            // Launch Match 3 and verify live Floor 1 before Host drops mid-match!
            yield return WaitUntil(() => LobbyRoster.Instance.ReadyCount >= 1, 15f, "client_readied_m3");
            LobbyRoster.Instance.RequestLaunch();
            yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running
                && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                25f, "m3_floor1_running");
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("14_match3_floor1_host.png");
            Note("Quitting Host mid-match on Match 3 Floor 1 to verify Client disconnect recovery...");

            yield return FinishAndQuit();
        }

        // =========================================================================
        // CLIENT ROUTINE
        // =========================================================================
        IEnumerator ClientRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            yield return WaitUntil(() => _lobby != null && _lobby.Ready, 15f, "lobby_ready");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            for (int attempt = 1; attempt <= 4; attempt++)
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
                && LobbyRoster.Instance != null && LobbyRoster.Instance.Count == 2, 20f, "client_in_reception");
            if (_failures > 0) { yield return FinishAndQuit(); yield break; }

            FreezeGameMenu();
            _sampling = true;
            yield return new WaitForSecondsRealtime(1.0f);

            // Verify Firm Sign-In imbalance protection (in 2p balanced 1v1, trying to stack 2v0 is refused cleanly)
            int initialFirm = FirmMember.Local.Firm;
            int otherFirm = 1 - initialFirm;
            FirmSignIn[] stands = FindObjectsByType<FirmSignIn>(FindObjectsSortMode.None);
            FirmSignIn targetStand = null;
            foreach (FirmSignIn st in stands) if (st.Firm == otherFirm) targetStand = st;
            if (targetStand != null && LobbyRoster.Instance != null)
            {
                bool refused = false;
                void OnRefused(int f) { if (f == otherFirm) refused = true; }
                LobbyRoster.Instance.OnFirmRefused += OnRefused;
                targetStand.OnPress();
                yield return WaitUntil(() => refused || (FirmMember.Local != null && FirmMember.Local.Firm == otherFirm), 4f, "client_firm_switch_response");
                LobbyRoster.Instance.OnFirmRefused -= OnRefused;
                Note($"2p Firm Sign-In attempt to switch {initialFirm}->{otherFirm}: refusedByBalanceRule={refused}, currentFirm={FirmMember.Local?.Firm}");
                if (FirmMember.Local != null && FirmMember.Local.Firm == otherFirm)
                {
                    foreach (FirmSignIn st in stands) if (st.Firm == initialFirm) st.OnPress();
                    yield return WaitUntil(() => FirmMember.Local != null && FirmMember.Local.Firm == initialFirm, 4f, "client_firm_restore");
                }
            }

            yield return DriveMovementCheck("reception", 1.0f, 0.7f, 0.8f);
            LobbyRoster.Instance.RequestReady(true);

            // Match 1
            yield return WaitUntil(() => MatchDirector.Instance != null && MatchDirector.Instance.Phase == MatchPhase.Running
                && _race != null && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                30f, "m1_floor1_running");
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("03b_floor1_client.png");

            yield return DriveMovementCheck("m1_floor1", 1.2f, 0.8f, 0.8f);

            // Client monitors Floor 1-5 -> Win -> Reception across all 3 matches
            for (int match = 1; match <= 3; match++)
            {
                if (match > 1)
                {
                    yield return WaitUntil(() => PlayerMotor.Local != null && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position), 20f, $"m{match}_wait_reception");
                    LobbyRoster.Instance.RequestReady(true);
                    yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Running
                        && _race.Floor == 1 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen,
                        30f, $"m{match}_floor1_running");
                    yield return new WaitForSecondsRealtime(0.3f);
                }

                if (match == 3)
                {
                    // Host intentionally quits mid-match during Match 3 Floor 1: verify Client recovers cleanly to Title + ProblemPanel!
                    yield return WaitUntil(() => _lobby != null && !_lobby.IsActive && _lobby.Problem != LobbyProblem.None && PlayerMotor.Local == null,
                        18f, "midmatch_host_disconnect_recovered");
                    yield return new WaitForSecondsRealtime(0.5f);
                    Capture("17_midmatch_disconnect_client.png");
                    break;
                }

                // Wait for Briefcase teleported by Host, then pick up cleanly via RPC
                float waitCase = Time.unscaledTime + 45f;
                while (Time.unscaledTime < waitCase && _race.Floor == 1 && MatchDirector.Instance.Phase == MatchPhase.Running)
                {
                    if (Briefcase.Current != null && !MatchDirector.Instance.IsCarrying(FirmMember.Local)
                        && Vector3.Distance(FirmMember.Local.Position, Briefcase.Current.Position) <= 3.2f)
                    {
                        FirmMember.Local.RequestInteract();
                    }
                    yield return new WaitForSecondsRealtime(0.2f);
                }

                // Wait for Floor 2 movement check cleanly in Match 1
                if (match == 1)
                {
                    yield return WaitUntil(() => _race.Floor >= 2 && _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen, 35f, "m1_floor2_playing");
                    yield return DriveMovementCheck("m1_floor2", 0.5f, 0.3f, 0.3f);
                }

                yield return WaitUntil(() => MatchDirector.Instance.Phase == MatchPhase.Ended, 120f, $"m{match}_ended_win");
                yield return new WaitForSecondsRealtime(0.5f);
                if (match == 1) Capture("12_match1_win_client.png");

                yield return WaitUntil(() => LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress
                    && PlayerMotor.Local != null && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(PlayerMotor.Local.transform.position),
                    20f, $"m{match}_returned_to_reception");
                yield return new WaitForSecondsRealtime(0.4f);
                LogSoakSnapshot($"Client_After_Match{match}");
                if (match == 2) Capture("16_match2_returned_client.png");
            }

            yield return FinishAndQuit();
        }

        // =========================================================================
        // DEEP MECHANIC PROBES (HOST)
        // =========================================================================
        IEnumerator SweepTitleMenus()
        {
            var title = FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
            var join = FindAnyObjectByType<JoinPanel>(FindObjectsInactive.Include);
            var settings = FindAnyObjectByType<SettingsScreen>(FindObjectsInactive.Include);
            if (title == null)
            {
                Note("TitleScreen not found (skipped menu sweep)");
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.4f);
            AuditUiTextTruncation("TitleScreen");
            Capture("00_title.png");

            if (title.Stack != null && join != null)
            {
                title.Stack.Push(join);
                yield return new WaitForSecondsRealtime(0.4f);
                AuditUiTextTruncation("JoinPanel");
                Capture("01_join.png");
                title.Stack.Pop();
                yield return new WaitForSecondsRealtime(0.3f);
            }

            if (title.Stack != null && settings != null)
            {
                title.Stack.Push(settings);
                yield return new WaitForSecondsRealtime(1.0f);
                AuditUiTextTruncation("SettingsScreen_Controls");
                Capture("02_settings.png");
                yield return new WaitForEndOfFrame();
                yield return null;

                var tabs = settings.GetComponentInChildren<UiTabPages>(true);
                if (tabs != null)
                {
                    string[] tabShots = { "02_settings.png", "02b_settings_video.png", "02c_settings_audio.png", "02d_settings_access.png" };
                    for (int t = 1; t <= 3; t++)
                    {
                        tabs.Select(t, false);
                        yield return new WaitForSecondsRealtime(0.25f);
                        AuditUiTextTruncation($"SettingsScreen_Tab{t}");
                        Capture(tabShots[t]);
                        yield return new WaitForEndOfFrame();
                        yield return null;
                    }
                    tabs.Select(0, false);
                    yield return null;
                }

                title.Stack.Pop();
                yield return new WaitForSecondsRealtime(0.6f);
            }

            Check("menu_sweep_completed", title.Stack == null || title.Stack.Top == title, "returned to TitleScreen");
        }

        IEnumerator ProbeWeaponInReception()
        {
            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            if (weapons == null || weapons.ActiveWeapon == null)
            {
                Note("Reception weapon: player has no equipped weapon in Reception.");
                yield break;
            }

            int beforeAmmo = weapons.AmmoInMagazine;
            bool heldByRule = WeaponHolder.FireHeld != null && WeaponHolder.FireHeld(weapons);
            weapons.PullTrigger();
            yield return new WaitForSecondsRealtime(0.25f);
            weapons.ReleaseTrigger();
            int afterAmmo = weapons.AmmoInMagazine;

            Note($"Reception weapon probe: Active={weapons.ActiveWeapon.name}, FireHeld={heldByRule}, AmmoBefore={beforeAmmo}, AmmoAfter={afterAmmo}");
            if (heldByRule || afterAmmo == beforeAmmo)
                Check("reception_fire_blocked", true, $"weapon held in Reception ({beforeAmmo}->{afterAmmo})");
            else
                Bug("UX_LOBBY_FIRE", $"Player can fire live ammo in Reception lobby ({beforeAmmo}->{afterAmmo})");
        }

        IEnumerator ProbeFittingRoom()
        {
            var fitting = FittingRoom.Instance;
            var mirror = FindAnyObjectByType<FittingRoomMirror>();
            if (fitting == null || mirror == null || !fitting.IsUsable)
            {
                Note($"FittingRoom unavailable in Reception (fitting={fitting != null}, mirror={mirror != null}, usable={fitting?.IsUsable})");
                yield break;
            }

            fitting.Enter(mirror);
            yield return new WaitForSecondsRealtime(0.7f);
            bool opened = fitting.IsOpen;
            Capture("05_fitting_room.png");
            AuditUiTextTruncation("FittingRoom");

            // Exit via Escape / Cancel
            SendKeys(Key.Escape);
            yield return null;
            yield return null;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.7f);
            if (fitting.IsOpen)
            {
                // Try direct put-back via FittingRoomScreen if Escape opened GameMenu instead
                Bug("UX_FITTING_ESC", "Pressing Escape inside FittingRoom did not close FittingRoom cleanly.");
                fitting.SendMessage("Leave", false, SendMessageOptions.DontRequireReceiver);
                yield return new WaitForSecondsRealtime(0.6f);
            }

            Check("fitting_room_roundtrip", opened && !fitting.IsOpen, $"opened={opened} closed={!fitting.IsOpen}");
        }

        IEnumerator ProbeInGameMenu()
        {
            SendKeys(Key.Escape);
            yield return null;
            yield return null;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.55f);
            bool opened = GameMenu.OpenInGame;
            if (opened)
            {
                AuditUiTextTruncation("InGameMenu");
                Capture("04b_ingame_menu.png");
            }
            SendKeys(Key.Escape);
            yield return null;
            yield return null;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.55f);
            bool closed = !GameMenu.OpenInGame;
            if (!closed)
                FindAnyObjectByType<GameMenu>()?.Resume();
            Check("ingame_menu_roundtrip", opened && closed, $"opened={opened} closed={closed}");
        }

        IEnumerator ProbeStairsOnFloor1()
        {
            BuiltFloor built = _race.Current;
            if (built == null || built.Layout.Stairs.Count == 0)
            {
                Note("Floor 1 has 0 stairs on this seed; skipping stair probe.");
                yield break;
            }

            FloorStair st = built.Layout.Stairs[0];
            // Place player right at foot of flight before PivotX/PivotY along the stair centerline
            float dx = Side.Dx[st.Dir], dy = Side.Dy[st.Dir];
            float cx = dx != 0 ? st.PivotX - dx * 0.55f : (st.X0 + st.X1) * 0.5f;
            float cy = dy != 0 ? st.PivotY - dy * 0.55f : (st.Y0 + st.Y1) * 0.5f;
            Vector3 startPos = built.World(cx, cy, 0.1f);
            if (Physics.Raycast(startPos + Vector3.up * 1.5f, Vector3.down, out RaycastHit fh, 3f, ~0, QueryTriggerInteraction.Ignore))
                startPos.y = fh.point.y + 0.05f;
            FirmMember.Local.ServerTeleport(startPos);
            yield return new WaitForSecondsRealtime(0.25f);

            Vector3 dirWorld = built.World(cx + dx * 6f, cy + dy * 6f, FloorLayout.StoreyHeight) - startPos;
            Vector3 flatDir = new Vector3(dirWorld.x, 0f, dirWorld.z);
            if (flatDir.sqrMagnitude > 0.01f)
            {
                flatDir.Normalize();
                yield return FaceDirection(flatDir, -10f);
            }

            yield return new WaitForSecondsRealtime(0.15f);
            Capture("06_floor1_stairs.png");

            float y0 = PlayerMotor.Local.transform.position.y;
            float maxY = y0;
            float climbYaw = flatDir.sqrMagnitude > 0.01f ? Mathf.Atan2(flatDir.x, flatDir.z) * Mathf.Rad2Deg : 0f;
            float end = Time.unscaledTime + 3.0f;
            while (Time.unscaledTime < end)
            {
                AimStep(climbYaw, -10f);
                SendKeys(Key.W, Key.LeftShift);
                maxY = Mathf.Max(maxY, PlayerMotor.Local.transform.position.y);
                yield return null;
            }
            MoveMouse(Vector2.zero);
            SendKeys();
            float gainY = maxY - y0;
            Note($"Stair climb probe: startY={y0:0.00}m maxY={maxY:0.00}m gain={gainY:0.00}m (target StoreyHeight={FloorLayout.StoreyHeight:0.00}m) dir=({dx},{dy}) pivot=({st.PivotX:0.2},{st.PivotY:0.2})");
            Check("stair_climb_works", gainY >= 2.2f, $"gained {gainY:0.00}m");
            if (gainY < 2.2f)
                Bug("PHYSICS_STAIR_BLOCKED", $"Player could not climb Floor 1 stairs cleanly via W+Sprint (gain={gainY:0.00}m).");
        }

        IEnumerator ProbeBreakableGlass()
        {
            GlassPane[] panes = _race.Current.Root.GetComponentsInChildren<GlassPane>(true);
            int totalRegistry = GlassRegistry.Instance != null ? GlassRegistry.Instance.PaneCount : 0;
            Note($"Glass probe on Floor 1: floorPanes={panes.Length}, GlassRegistry.PaneCount={totalRegistry}");
            if (panes.Length == 0)
            {
                Bug("PHYSICS_FLOOR_GLASS_UNINDEXED", $"Floor 1 has 0 GlassPane components (GlassRegistry total={totalRegistry}; procedural floors are never indexed by GlassRegistry).");
                Check("floor_glass_indexed", false, $"floorPanes=0, registryTotal={totalRegistry}");
                yield break;
            }

            GlassPane target = null;
            GlassPane fallback = null;
            foreach (GlassPane gp in panes)
            {
                if (gp.IsBroken || Mathf.Abs(gp.Centre.y - PlayerMotor.Local.transform.position.y) >= 3.0f)
                    continue;
                if (fallback == null)
                    fallback = gp;
                Vector3 pn = gp.Normal.normalized;
                Vector3 sideA = gp.Centre + pn * 1.6f;
                Vector3 sideB = gp.Centre - pn * 1.6f;
                if (!Physics.Raycast(sideA, Vector3.down, out RaycastHit hitA, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(sideB, Vector3.down, out RaycastHit hitB, 3f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                Vector3 standA = new Vector3(sideA.x, hitA.point.y + 1.45f, sideA.z);
                Vector3 standB = new Vector3(sideB.x, hitB.point.y + 1.45f, sideB.z);
                bool losA = Physics.Linecast(standA, gp.Centre, out RaycastHit lha, ~0, QueryTriggerInteraction.Ignore)
                    && GlassPane.TryFind(lha.collider, out GlassPane pa) && pa == gp;
                bool losB = Physics.Linecast(standB, gp.Centre, out RaycastHit lhb, ~0, QueryTriggerInteraction.Ignore)
                    && GlassPane.TryFind(lhb.collider, out GlassPane pb) && pb == gp;
                if (!losA || !losB)
                    continue;
                // Prefer full-height walkable clear glass (Partition_Glass / Glass_Door) whose waist height has no bench or knee-wall behind it.
                bool fullHeight = !gp.name.Contains("Frost") && !gp.name.Contains("Louvre") && !gp.name.Contains("Fluted");
                Vector3 waistA = new Vector3(sideA.x, hitA.point.y + 0.55f, sideA.z);
                Vector3 waistB = new Vector3(sideB.x, hitB.point.y + 0.55f, sideB.z);
                bool waistClear = (!Physics.SphereCast(waistA, 0.28f, (waistB - waistA).normalized, out RaycastHit wh, (waistB - waistA).magnitude, ~0, QueryTriggerInteraction.Ignore)
                    || (GlassPane.TryFind(wh.collider, out GlassPane pw) && pw == gp))
                    && (!Physics.SphereCast(waistA + Vector3.up * 0.55f, 0.28f, (waistB - waistA).normalized, out RaycastHit wh2, (waistB - waistA).magnitude, ~0, QueryTriggerInteraction.Ignore)
                    || (GlassPane.TryFind(wh2.collider, out GlassPane pw2) && pw2 == gp));
                if (fullHeight && waistClear)
                {
                    target = gp;
                    break;
                }
                if (target == null)
                    target = gp;
            }
            if (target == null)
                target = fallback ?? panes[0];

            Vector3 n = target.Normal.normalized;
            Vector3 standPos = target.Centre + n * 2.2f - Vector3.up * 0.6f;
            if (Physics.Raycast(standPos + Vector3.up, Vector3.down, out RaycastHit floorHit, 4f, ~0, QueryTriggerInteraction.Ignore))
                standPos.y = floorHit.point.y + 0.1f;
            else
                standPos = new Vector3(standPos.x, _race.Current.Root.transform.position.y + 0.1f, standPos.z);

            FirmMember.Local.ServerTeleport(standPos);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return FaceWorld(target.Centre);
            yield return new WaitForSecondsRealtime(0.1f);

            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            weapons.PullTrigger();
            yield return new WaitForSecondsRealtime(0.15f);
            weapons.ReleaseTrigger();
            yield return new WaitForSecondsRealtime(0.35f);

            bool broken = target.IsBroken;
            Capture("07_glass_broken.png");
            Check("glass_breaks_on_shot", broken, $"IsBroken={broken} at {target.Centre}");
            if (!broken)
            {
                Bug("PHYSICS_GLASS_UNBROKEN", $"Shooting directly at GlassPane {target.name} from 2.2m did not break it.");
                yield break;
            }

            // Now walk forward through the broken pane to ensure no phantom collider remains
            Vector3 beforeWalk = PlayerMotor.Local.transform.position;
            yield return FaceWorld(target.Centre - n * 2.0f);
            float walkYaw = Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg;
            float endWalk = Time.unscaledTime + 1.0f;
            while (Time.unscaledTime < endWalk)
            {
                AimStep(walkYaw, 0f);
                SendKeys(Key.W);
                yield return null;
            }
            MoveMouse(Vector2.zero);
            SendKeys();
            float sideBefore = Vector3.Dot(beforeWalk - target.Centre, n);
            float sideAfter = Vector3.Dot(PlayerMotor.Local.transform.position - target.Centre, n);
            bool crossed = sideBefore * sideAfter < 0f;
            Note($"Glass walkthrough probe: sideBefore={sideBefore:0.00} sideAfter={sideAfter:0.00} crossed={crossed}");
            if (!crossed)
                Bug("PHYSICS_GLASS_PHANTOM_WALL", $"Player blocked from walking through broken GlassPane {target.name} (side {sideBefore:0.2}->{sideAfter:0.2}).");
        }

        IEnumerator ProbePropsAndPickups()
        {
            Pickup[] pickups = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            Pickup target = null;
            Vector3 clearStand = Vector3.zero;
            Vector3[] dirs = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right };
            foreach (Pickup p in pickups)
            {
                if (p.State != PickupState.InWorld || !p.Offered || p.Definition == null || p.Definition.Kind == ItemKind.Gun || p.Definition.WeightKg >= 40f)
                    continue;
                foreach (Vector3 d in dirs)
                {
                    Vector3 cand = p.transform.position + d * 1.15f;
                    if (!Physics.Raycast(cand + Vector3.up * 1.2f, Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                        continue;
                    cand.y = fh.point.y + 0.05f;
                    Vector3 eye = cand + Vector3.up * 1.4f;
                    Vector3 toItem = p.transform.position + Vector3.up * 0.08f;
                    if (!Physics.Linecast(eye, toItem, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(p.transform))
                    {
                        target = p;
                        clearStand = cand;
                        break;
                    }
                }
                if (target != null)
                    break;
            }
            if (target == null)
            {
                Note("No unobstructed pickable Pickup found on Floor 1.");
                yield break;
            }

            FirmMember.Local.ServerTeleport(clearStand);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return FaceWorld(target.transform.position);

            var carrier = PlayerMotor.Local.GetComponent<ItemCarrier>();
            if (carrier != null)
            {
                carrier.LocalTake(target);
                yield return WaitUntil(() => target.State == PickupState.Held, 3f, "pickup_taken");
                yield return new WaitForSecondsRealtime(0.2f);
                Capture("08_props_items.png");

                if (target.State == PickupState.Held)
                {
                    Vector3 aim = PlayerCamera.Instance != null ? PlayerCamera.Instance.transform.forward : Vector3.forward;
                    carrier.LocalThrow(aim);
                    yield return new WaitForSecondsRealtime(1.8f);
                    float restY = target.transform.position.y;
                    float floorY = _race.Current.Root.transform.position.y;
                    Note($"Thrown pickup '{target.name}' restY={restY:0.00}m vs floorY={floorY:0.00}m State={target.State}");
                    if (restY < floorY - 0.5f && target.State != PickupState.Away)
                        Bug("PHYSICS_PROP_TUNNEL", $"Thrown pickup {target.name} fell below floor ({restY:0.2}m < {floorY:0.2}m) without going Away.");
                }
            }
        }

        IEnumerator ProbeWeaponsAndGadgets()
        {
            var carrier = PlayerMotor.Local.GetComponent<ItemCarrier>();
            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            if (carrier == null || weapons == null)
                yield break;

            Pickup[] pickups = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            Pickup arPickup = null;
            Pickup gadgetPickup = null;
            foreach (Pickup p in pickups)
            {
                if (p.State != PickupState.InWorld || !p.Offered)
                    continue;
                string nm = p.name;
                string def = p.Definition != null ? p.Definition.name : string.Empty;
                if (arPickup == null && (nm.Contains("AR15", StringComparison.OrdinalIgnoreCase) || def.Contains("AR", StringComparison.OrdinalIgnoreCase)))
                    arPickup = p;
                else if (gadgetPickup == null && (nm.Contains("Grenade", StringComparison.OrdinalIgnoreCase)
                    || nm.Contains("Extinguisher", StringComparison.OrdinalIgnoreCase)
                    || nm.Contains("WetFloor", StringComparison.OrdinalIgnoreCase)))
                    gadgetPickup = p;
            }

            if (arPickup != null)
            {
                Vector3 stand = FindClearStandNear(arPickup.transform.position, arPickup.transform);
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.25f);
                yield return FaceWorld(arPickup.transform.position);
                carrier.LocalTake(arPickup);
                yield return new WaitForSecondsRealtime(0.55f);
                bool hasTwo = weapons.WeaponInSlot(0) != null && weapons.WeaponInSlot(1) != null;
                SendKeys(Key.Digit2);
                yield return null;
                yield return null;
                SendKeys();
                yield return new WaitForSecondsRealtime(0.45f);
                int slot = weapons.ActiveSlot;
                int before = weapons.AmmoInMagazine;
                weapons.PullTrigger();
                yield return new WaitForSecondsRealtime(0.32f);
                weapons.ReleaseTrigger();
                yield return new WaitForSecondsRealtime(0.15f);
                int after = weapons.AmmoInMagazine;
                Capture("08b_ar15_equipped.png");
                Note($"AR15 probe: twoSlots={hasTwo}, activeSlot={slot}, active={weapons.ActiveWeapon?.name}, burstAmmo={before}->{after}");
                Check("ar15_pickup_and_burst", hasTwo && after < before, $"slot={slot} ammo={before}->{after}");
                SendKeys(Key.Digit1);
                yield return null;
                yield return null;
                SendKeys();
                yield return new WaitForSecondsRealtime(0.35f);
            }
            else
            {
                Note("No AR15 pickup spawned in Floor 1 random loot this seed.");
            }

            if (gadgetPickup != null)
            {
                Vector3 stand = FindClearStandNear(gadgetPickup.transform.position, gadgetPickup.transform);
                FirmMember.Local.ServerTeleport(stand);
                yield return new WaitForSecondsRealtime(0.25f);
                yield return FaceWorld(gadgetPickup.transform.position);
                carrier.LocalTake(gadgetPickup);
                yield return WaitUntil(() => gadgetPickup.State == PickupState.Held, 3f, "gadget_taken");
                if (gadgetPickup.State == PickupState.Held)
                {
                    carrier.LocalUse();
                    yield return new WaitForSecondsRealtime(0.25f);
                    Capture("08c_gadget_used.png");
                    if (gadgetPickup.State == PickupState.Held)
                        carrier.LocalDrop();
                    yield return new WaitForSecondsRealtime(0.25f);
                }
            }
            else
            {
                Note("No usable gadget spawned in Floor 1 random loot this seed.");
            }
        }

        bool InsideCurrentFloor(Vector3 worldPos)
        {
            if (_race == null || _race.Current == null || _race.Current.Root == null)
                return true;
            Vector3 local = worldPos - _race.Current.Root.transform.position;
            return local.x >= 1.5f && local.x <= 38.5f && local.z <= -1.5f && local.z >= -30.5f;
        }

        Vector3 FindClearStandNear(Vector3 pos, Transform targetRoot)
        {
            Vector3[] dirs = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right };
            foreach (Vector3 d in dirs)
            {
                Vector3 cand = pos + d * 1.15f;
                if (!InsideCurrentFloor(cand))
                    continue;
                if (!Physics.Raycast(cand + Vector3.up * 1.2f, Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (fh.normal.y < 0.9f || Mathf.Abs(fh.point.y - pos.y) > 0.6f)
                    continue;
                cand.y = fh.point.y + 0.05f;
                if (!Physics.Linecast(cand + Vector3.up * 1.4f, pos + Vector3.up * 0.08f, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                    || hit.transform.IsChildOf(targetRoot))
                    return cand;
            }
            Vector3 clamped = pos;
            if (_race != null && _race.Current != null && _race.Current.Root != null)
            {
                Vector3 origin = _race.Current.Root.transform.position;
                Vector3 local = clamped - origin;
                local.x = Mathf.Clamp(local.x, 2f, 38f);
                local.z = Mathf.Clamp(local.z, -30f, -2f);
                local.y = Mathf.Max(0.1f, local.y);
                return origin + local;
            }
            return new Vector3(pos.x, _race.Current.Root.transform.position.y + 0.1f, pos.z);
        }

        IEnumerator ProbeCombatVsClient()
        {
            FirmMember remote = FindRemoteMember();
            if (remote == null)
                yield break;

            // Find an unobstructed cardinal standoff spot near remote client on same storey
            Vector3 clientPos = remote.Position;
            Vector3 hostPos = clientPos + Vector3.forward * 3.0f;
            Vector3[] offsets = { Vector3.forward * 3.2f, Vector3.back * 3.2f, Vector3.right * 3.2f, Vector3.left * 3.2f,
                                  Vector3.forward * 2.0f, Vector3.back * 2.0f, Vector3.right * 2.0f, Vector3.left * 2.0f };
            foreach (Vector3 off in offsets)
            {
                Vector3 cand = clientPos + off;
                if (!InsideCurrentFloor(cand))
                    continue;
                if (!Physics.Raycast(cand + Vector3.up * 1.4f, Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (fh.normal.y < 0.9f || Mathf.Abs(fh.point.y - clientPos.y) > 0.6f)
                    continue;
                cand.y = fh.point.y + 0.05f;
                if (!Physics.Linecast(cand + Vector3.up * 1.45f, clientPos + Vector3.up * 1.15f, out RaycastHit los, ~0, QueryTriggerInteraction.Ignore)
                    || los.transform.IsChildOf(remote.transform))
                {
                    hostPos = cand;
                    break;
                }
            }

            FirmMember.Local.ServerTeleport(hostPos);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return FaceWorld(remote.Position + Vector3.up * 1.15f);
            yield return new WaitForSecondsRealtime(0.1f);

            var weapons = PlayerMotor.Local.GetComponent<WeaponHolder>();
            Health clientHealth = remote.GetComponent<Health>();
            float hpBefore = clientHealth != null ? clientHealth.Current : -1f;
            int ammoBefore = weapons.AmmoInMagazine;

            for (int shot = 0; shot < 4; shot++)
            {
                yield return FaceWorld(remote.Position + Vector3.up * 1.15f);
                weapons.PullTrigger();
                yield return new WaitForSecondsRealtime(0.08f);
                weapons.ReleaseTrigger();
                yield return new WaitForSecondsRealtime(0.22f);
            }

            float hpAfter = clientHealth != null ? clientHealth.Current : -1f;
            int ammoAfter = weapons.AmmoInMagazine;
            Note($"Combat probe: Ammo {ammoBefore}->{ammoAfter}, ClientHP {hpBefore:0.0}->{hpAfter:0.0}");
            Check("weapon_consumed_ammo", ammoAfter < ammoBefore, $"{ammoBefore}->{ammoAfter}");
            Check("combat_dealt_damage", hpAfter < hpBefore, $"HP {hpBefore:0.0}->{hpAfter:0.0}");
            if (hpAfter >= hpBefore)
                Bug("COMBAT_NO_HIT", $"4 direct chest shots at 4.5m did not reduce remote client HP ({hpBefore:0.0}->{hpAfter:0.0}).");

            // Probe Reload
            bool reloading = weapons.Reload();
            yield return new WaitForSecondsRealtime(2.2f);
            int ammoReloaded = weapons.AmmoInMagazine;
            Note($"Reload probe: started={reloading}, ammoAfterReload={ammoReloaded}");
            Check("weapon_reload_refills", ammoReloaded > ammoAfter, $"{ammoAfter}->{ammoReloaded}");

            // Lethal hit -> Client wipe/down capture
            if (clientHealth != null)
            {
                clientHealth.ApplyDamage(1000f, remote.Position, Vector3.down, -1);
                yield return WaitUntil(() => clientHealth.IsDead || clientHealth.IsKnockedOut, 3f, "client_downed");
                yield return new WaitForSecondsRealtime(0.35f);
                Capture("09_combat_down_host.png");
                yield return WaitUntil(() => !clientHealth.IsDead && !clientHealth.IsKnockedOut, 12f, "client_respawned");
            }
        }

        IEnumerator ProbeBriefcaseDropAndClientCarry(FirmMember clientMember)
        {
            yield return WaitUntil(() => Briefcase.Current != null, 8f, "briefcase_present");
            // Host picks up Briefcase, then drops it cleanly so drop + rival pickup are both exercised
            if (MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried)
            {
                FirmMember.Local.ServerTeleport(Briefcase.Current.Position + Vector3.up * 0.25f);
                yield return new WaitForSecondsRealtime(0.25f);
                FirmMember.Local.RequestInteract();
                yield return WaitUntil(() => MatchDirector.Instance.IsCarrying(FirmMember.Local), 6f, "host_picked_case");
            }
            if (MatchDirector.Instance.IsCarrying(FirmMember.Local))
            {
                FirmMember.Local.RequestDrop();
                yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State != BriefcaseState.Carried, 5f, "host_dropped_case");
                yield return new WaitForSecondsRealtime(0.3f);
            }

            if (!MatchDirector.Instance.IsCarrying(clientMember))
            {
                clientMember.ServerTeleport(Briefcase.Current.Position + Vector3.up * 0.25f);
                yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried
                    && MatchDirector.Instance.IsCarrying(clientMember), 12f, "client_carrying_case");
            }
        }

        IEnumerator EnsureClientHasBriefcase(FirmMember clientMember)
        {
            yield return WaitUntil(() => Briefcase.Current != null, 8f, "briefcase_present");
            if (MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried && MatchDirector.Instance.IsCarrying(FirmMember.Local))
            {
                FirmMember.Local.RequestDrop();
                yield return new WaitForSecondsRealtime(0.25f);
            }

            if (!MatchDirector.Instance.IsCarrying(clientMember))
            {
                clientMember.ServerTeleport(Briefcase.Current.Position + Vector3.up * 0.25f);
                yield return WaitUntil(() => MatchDirector.Instance.CaseStatus.State == BriefcaseState.Carried
                    && MatchDirector.Instance.IsCarrying(clientMember), 12f, "client_carrying_case");
            }
        }

        IEnumerator DriveThroughRemainingFloors(int startFloor, int totalFloors, FirmMember clientMember, bool captureLiftAndOffice)
        {
            for (int f = startFloor; f < totalFloors; f++)
            {
                yield return WaitUntil(() => _race.Floor == f && _race.Stage == RaceStage.Playing, 25f, $"wait_floor_{f}");

                BuiltFloor built = _race.Current;
                FloorLayout layout = built.Layout;

                if (captureLiftAndOffice && f == 1)
                {
                    Vector3 front = built.World(layout.ExitLift.FrontX, layout.ExitLift.FrontY, layout.ExitLift.Level * FloorLayout.StoreyHeight + 0.1f);
                    FirmMember.Local.ServerTeleport(front);
                    yield return new WaitForSecondsRealtime(0.25f);
                    Vector3 doorWorld = built.World(layout.ExitLift.DoorX, layout.ExitLift.DoorY, layout.ExitLift.Level * FloorLayout.StoreyHeight + 1.4f);
                    yield return FaceWorld(doorWorld);
                    yield return new WaitForSecondsRealtime(0.15f);
                    Capture("10_lift_doors_host.png");
                    AuditRuntimeFloorVisuals($"Floor{f}");
                }

                Vector3 liftPos = built.World(layout.ExitLift.CarX, layout.ExitLift.CarY, layout.ExitLift.Level * FloorLayout.StoreyHeight + 0.1f);
                clientMember.ServerTeleport(liftPos);

                float deadline = Time.unscaledTime + 25f;
                while (_race.Floor < f + 1 && Time.unscaledTime < deadline)
                    yield return null;

                bool arrived = _race.Floor == f + 1;
                Check($"ascend_{f}_to_{f + 1}", arrived, $"floor={_race.Floor}");
                if (!arrived)
                {
                    Bug("FLOOR_ASCEND_STUCK", $"Failed to ascend from floor {f} to {f + 1}");
                    yield break;
                }

                if (f == 1 && captureLiftAndOffice)
                {
                    yield return WaitUntil(() => _race.Stage == RaceStage.Playing && !PlayerInputReader.TransitionFrozen, 14f, "floor2_headstart_clear");
                    yield return new WaitForSecondsRealtime(2.8f); // let Client run Floor 2 movement check
                }
            }

            yield return WaitUntil(() => _race.Floor == totalFloors && _race.IsTopFloor && _race.Stage == RaceStage.Playing, 15f, "top_floor_playing");
            FloorLayout topLayout = _race.Current.Layout;
            Vector3 officeCenter = _race.Current.World((topLayout.OfficeX0 + topLayout.OfficeX1) * 0.5f, (topLayout.OfficeY0 + topLayout.OfficeY1) * 0.5f, 0.1f);
            if (captureLiftAndOffice)
            {
                FirmMember.Local.ServerTeleport(officeCenter + Vector3.back * 2f);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return FaceWorld(officeCenter + Vector3.up * 1.2f);
                yield return new WaitForSecondsRealtime(0.2f);
                Capture("11_floor5_office_host.png");
                yield return new WaitForSecondsRealtime(0.25f);
                AuditRuntimeFloorVisuals("Floor5");
            }

            clientMember.ServerTeleport(officeCenter);
        }

        // =========================================================================
        // RUNTIME VISUAL & LEAK AUDITS
        // =========================================================================
        void AuditUiTextTruncation(string context)
        {
            TMP_Text[] texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (TMP_Text t in texts)
            {
                if (t is TextMeshPro)
                    continue; // world space handled separately
                t.ForceMeshUpdate(true, true);
                if (t.isTextTruncated && !string.IsNullOrWhiteSpace(t.text))
                    Bug("UI_TRUNCATED", $"[{context}] UI text truncated: '{t.text}' on {t.gameObject.name}");
            }
        }

        void AuditRuntimeFloorVisuals(string context)
        {
            BuiltFloor built = _race.Current;
            if (built == null || built.Root == null)
                return;

            TMP_Text[] labels = built.Root.GetComponentsInChildren<TMP_Text>(false);
            foreach (TMP_Text t in labels)
            {
                t.ForceMeshUpdate(true, true);
                if (t.isTextTruncated)
                    Bug("WORLD_TEXT_TRUNCATED", $"[{context}] Sign truncated: '{t.text}'");
            }

            // Check any active Pickup that spawned or fell below floor
            Pickup[] pickups = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            float floorY = built.Root.transform.position.y;
            int below = 0;
            foreach (Pickup p in pickups)
            {
                if (p.State == PickupState.InWorld && p.transform.position.y < floorY - 1.0f)
                    below++;
            }
            if (below > 0)
                Bug("PROP_BELOW_FLOOR", $"[{context}] {below} InWorld pickups sit >1m below floor height {floorY:0.1}m");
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

        // =========================================================================
        // SHARED HELPERS
        // =========================================================================
        void MoveMouse(Vector2 counts)
        {
            if (_mouse != null)
                InputSystem.QueueStateEvent(_mouse, new MouseState { delta = counts });
        }

        bool AimStep(float yaw, float pitchDeg)
        {
            PlayerCamera cam = PlayerCamera.Instance;
            MovementProfile profile = PlayerMotor.Local != null ? PlayerMotor.Local.Profile : null;
            if (cam == null)
            {
                if (PlayerMotor.Local != null)
                    PlayerMotor.Local.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                return false;
            }

            float upLim = profile != null ? profile.LookUpLimit : 89f;
            float downLim = profile != null ? profile.LookDownLimit : 89f;
            float turn = Mathf.DeltaAngle(cam.Yaw, yaw);
            float tilt = Mathf.Clamp(pitchDeg, -upLim, downLim) - cam.Pitch;
            if (Mathf.Abs(turn) < 0.8f && Mathf.Abs(tilt) < 0.8f)
            {
                MoveMouse(Vector2.zero);
                return false;
            }

            float perCount = (profile != null ? profile.MouseSensitivity : 0.12f) * Mathf.Max(InputPrefs.LookSensitivity, 0.05f);
            MoveMouse(new Vector2(turn, -tilt) * (0.5f / perCount));
            return true;
        }

        IEnumerator FaceWorld(Vector3 targetWorld, float timeout = 1.5f)
        {
            PlayerCamera cam = PlayerCamera.Instance;
            Vector3 from = cam != null ? cam.transform.position : PlayerMotor.Local.transform.position + Vector3.up * 1.5f;
            Vector3 dir = targetWorld - from;
            if (dir.sqrMagnitude < 1e-6f)
                yield break;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            yield return FaceDirection(flat.normalized, pitch, timeout);
        }

        IEnumerator FaceDirection(Vector3 flatDir, float pitchDeg, float timeout = 1.5f)
        {
            if (flatDir.sqrMagnitude < 1e-6f)
                yield break;
            float yaw = Mathf.Atan2(flatDir.x, flatDir.z) * Mathf.Rad2Deg;
            float until = Time.unscaledTime + timeout;
            int settled = 0;
            while (Time.unscaledTime < until)
            {
                settled = AimStep(yaw, pitchDeg) ? 0 : settled + 1;
                if (settled >= 3)
                    break;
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
            float peakSpeed = 0f;
            float worstLegCorr = 0f;

            float end1 = Time.unscaledTime + leg1;
            while (Time.unscaledTime < end1)
            {
                SendKeys(Key.W, Key.LeftShift);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }
            float end2 = Time.unscaledTime + leg2;
            while (Time.unscaledTime < end2)
            {
                SendKeys(Key.D, Key.Space);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }
            float end3 = Time.unscaledTime + leg3;
            while (Time.unscaledTime < end3)
            {
                SendKeys(Key.S);
                peakSpeed = Mathf.Max(peakSpeed, motor.PlanarSpeed);
                if (motor.CorrectionCount > corrBefore) worstLegCorr = Mathf.Max(worstLegCorr, motor.LastCorrectionMetres);
                yield return null;
            }

            SendKeys();
            float displacement = Vector3.Distance(startPos, motor.transform.position);
            int deltaCorr = motor.CorrectionCount - corrBefore;
            Note($"Move[{label}]: disp={displacement:0.00}m peak={peakSpeed:0.00}m/s corr={deltaCorr} worst={worstLegCorr:0.000}m");
            if (deltaCorr > 0 && worstLegCorr > 0.25f)
                Bug("NET_CORRECTION", $"Movement[{label}] suffered {deltaCorr} host corrections (worst={worstLegCorr:0.00}m)");
            Check($"move_{label}", displacement >= 0.7f || peakSpeed >= 2.0f, $"disp={displacement:0.00}m");
        }

        void SendKeys(params Key[] keys)
        {
            if (_keyboard == null) return;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        }

        void FreezeGameMenu()
        {
            var menu = FindAnyObjectByType<GameMenu>();
            if (menu == null) return;
            menu.Resume();
        }

        static FirmMember FindRemoteMember()
        {
            for (int i = 0; i < FirmMember.All.Count; i++)
                if (FirmMember.All[i] != FirmMember.Local)
                    return FirmMember.All[i];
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
            if (!ok) _failures++;
            string line = $"{(ok ? "PASS" : "FAIL")}  {name}: {detail}";
            _checks.Add(line);
            Debug.Log($"[DeepQA:{_role}] {line}");
            return ok;
        }

        void Bug(string code, string detail)
        {
            string line = $"{code} | {detail}";
            _bugs.Add(line);
            Debug.LogWarning($"[DeepQA:{_role}] BUG {line}");
        }

        void Note(string text)
        {
            _notes.Add(text);
            Debug.Log($"[DeepQA:{_role}] {text}");
        }

        void Capture(string fileName)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
        }

        IEnumerator FinishAndQuit()
        {
            if (_done) yield break;
            _done = true;
            _sampling = false;
            SendKeys();
            yield return new WaitForSecondsRealtime(0.4f);

            string reportPath = Path.Combine(_outDir, $"{_role}_deep_qa.txt");
            File.WriteAllText(reportPath, BuildReport(), Encoding.UTF8);
            Debug.Log($"[DeepQA:{_role}] Wrote {reportPath} (failures={_failures}, bugs={_bugs.Count})");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit(_failures == 0 && _errors.Count == 0 ? 0 : 1);
        }

        string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== FLOOR RACE DEEP QA SOAK ({_role.ToUpperInvariant()}) ===");
            sb.AppendLine($"Duration: {Time.unscaledTime - _startedAt:0.00} s");
            sb.AppendLine($"Checks Failed: {_failures} | Bugs Flagged: {_bugs.Count} | Unity Errors: {_errors.Count}");

            if (_fpsSamples.Count > 0)
            {
                _fpsSamples.Sort();
                float sum = 0f;
                for (int i = 0; i < _fpsSamples.Count; i++) sum += _fpsSamples[i];
                sb.AppendLine($"FPS ({_fpsSamples.Count} frames): avg={sum / _fpsSamples.Count:0.0} p5={_fpsSamples[Mathf.Clamp((int)(_fpsSamples.Count * 0.05f), 0, _fpsSamples.Count - 1)]:0.0} min={_fpsSamples[0]:0.0} max={_fpsSamples[^1]:0.0}");
            }
            if (_pingSamples.Count > 0)
            {
                _pingSamples.Sort();
                long sum = 0;
                for (int i = 0; i < _pingSamples.Count; i++) sum += _pingSamples[i];
                sb.AppendLine($"Ping RTT (ms): avg={sum / (float)_pingSamples.Count:0.0} min={_pingSamples[0]} p95={_pingSamples[Mathf.Clamp((int)(_pingSamples.Count * 0.95f), 0, _pingSamples.Count - 1)]} max={_pingSamples[^1]}");
            }
            sb.AppendLine($"Total Cash Earned: {_totalCash} ({(_cashLog.Count == 0 ? "none" : string.Join(", ", _cashLog))})");

            sb.AppendLine();
            sb.AppendLine("--- BUGS / UX ANOMALIES ---");
            if (_bugs.Count == 0) sb.AppendLine("(none flagged)");
            for (int i = 0; i < _bugs.Count; i++) sb.AppendLine(_bugs[i]);

            sb.AppendLine();
            sb.AppendLine("--- CHECKS ---");
            for (int i = 0; i < _checks.Count; i++) sb.AppendLine(_checks[i]);

            sb.AppendLine();
            sb.AppendLine("--- NOTES & SOAK TELEMETRY ---");
            for (int i = 0; i < _notes.Count; i++) sb.AppendLine(_notes[i]);

            if (_errors.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- UNITY ERRORS / EXCEPTIONS ---");
                for (int i = 0; i < _errors.Count; i++) sb.AppendLine(_errors[i]);
            }
            return sb.ToString();
        }
    }
}
#endif
