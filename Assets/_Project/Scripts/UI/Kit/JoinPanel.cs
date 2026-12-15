using System.Collections.Generic;
using CloseTheDeal.Net;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CloseTheDeal.UI
{
    /// <summary>Title-screen panel for joining a Steam friend lobby, entering a room code, or joining locally.</summary>
    [AddComponentMenu("Seal the Deal/UI/Join Panel")]
    public sealed class JoinPanel : UiScreen
    {
        public override CloseTheDeal.UI.Title.UiTransitionKind? Through => CloseTheDeal.UI.Title.UiTransitionKind.CloudWipe;

        [Header("Parts")]
        [SerializeField] TMP_Text _state;
        [SerializeField] GameObject _onlineGroup;
        [SerializeField] UiButton[] _friendRows = new UiButton[0];
        [SerializeField] GameObject _localGroup;
        [SerializeField] UiButton _joinLocal;
        [SerializeField] TMP_Text _emptyText;
        [SerializeField] TMP_InputField _codeInput;
        [SerializeField] UiButton _joinCode;
        [SerializeField] UiStatusLine _codeStatus;
        [SerializeField] UiButton _openFriends;
        [SerializeField] UiButton _back;

        const float FriendRefreshSeconds = 3f;

        readonly List<FriendLobby> _friends = new(8);
        readonly System.Action[] _friendHandlers = new System.Action[3];

        SteamLobby _lobby;
        TitleScreen _title;
        string _codeError;
        float _nextAutoRefresh;
        bool _wasInputFocused;

        internal void Bind(SteamLobby lobby, TitleScreen title)
        {
            _lobby = lobby;
            _title = title;
        }

        protected override void Awake()
        {
            base.Awake();
            _firstFocus = _back;
            if (_back != null)
                _back.ConfirmSound = UiSoundEvent.Back;
            for (int i = 0; i < _friendHandlers.Length; i++)
            {
                int index = i;
                _friendHandlers[i] = () => OnFriendClicked(index);
            }
        }

        void OnEnable()
        {
            for (int i = 0; i < _friendRows.Length && i < _friendHandlers.Length; i++)
            {
                if (_friendRows[i] != null)
                    _friendRows[i].Clicked += _friendHandlers[i];
            }

            if (_joinLocal != null)
                _joinLocal.Clicked += OnJoinLocal;
            if (_joinCode != null)
                _joinCode.Clicked += OnJoinCode;
            if (_openFriends != null)
                _openFriends.Clicked += OnOpenFriends;
            if (_back != null)
                _back.Clicked += OnBack;
            if (_codeInput != null)
            {
                _codeInput.onValueChanged.AddListener(OnCodeChanged);
                _codeInput.onSubmit.AddListener(OnCodeSubmitted);
            }

            if (_lobby != null)
            {
                _lobby.OnChanged += Refresh;
                _lobby.OnCodeSearchFailed += OnCodeSearchFailed;
            }
        }

        protected override void OnDisable()
        {
            for (int i = 0; i < _friendRows.Length && i < _friendHandlers.Length; i++)
            {
                if (_friendRows[i] != null)
                    _friendRows[i].Clicked -= _friendHandlers[i];
            }

            if (_joinLocal != null)
                _joinLocal.Clicked -= OnJoinLocal;
            if (_joinCode != null)
                _joinCode.Clicked -= OnJoinCode;
            if (_openFriends != null)
                _openFriends.Clicked -= OnOpenFriends;
            if (_back != null)
                _back.Clicked -= OnBack;
            if (_codeInput != null)
            {
                _codeInput.onValueChanged.RemoveListener(OnCodeChanged);
                _codeInput.onSubmit.RemoveListener(OnCodeSubmitted);
            }

            if (_lobby != null)
            {
                _lobby.OnChanged -= Refresh;
                _lobby.OnCodeSearchFailed -= OnCodeSearchFailed;
            }

            ReleaseTextCapture();
            base.OnDisable();
        }

        protected override void OnShowing()
        {
            if (_title != null)
                _title.MakeRoom(true);
            _codeError = null;
            if (_codeInput != null)
                _codeInput.SetTextWithoutNotify(string.Empty);
            _nextAutoRefresh = Time.unscaledTime + FriendRefreshSeconds;
            Refresh();
        }

        protected override void OnHiding()
        {
            ReleaseTextCapture();
            if (_lobby != null)
                _lobby.CancelCodeSearch();
            if (_title != null)
                _title.MakeRoom(false);
        }

        void Update()
        {
            bool focused = _codeInput != null && _codeInput.isFocused;
            if (focused)
            {
                UiInput.Capturing = true;
                _wasInputFocused = true;
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    UnfocusCodeInput();
                    return;
                }
            }
            else if (_wasInputFocused)
            {
                _wasInputFocused = false;
                UiInput.ReleaseCapture();
            }

            if (_lobby != null && !_lobby.LocalMode && Time.unscaledTime >= _nextAutoRefresh)
            {
                _nextAutoRefresh = Time.unscaledTime + FriendRefreshSeconds;
                Refresh();
            }
        }

        public override void OnCancel()
        {
            if (_codeInput != null && _codeInput.isFocused)
            {
                UnfocusCodeInput();
                return;
            }

            UiSound.Play(UiSoundEvent.Back);
            base.OnCancel();
        }

        void UnfocusCodeInput()
        {
            if (_codeInput != null)
                _codeInput.DeactivateInputField();
            ReleaseTextCapture();
            if (EventSystem.current != null && _back != null)
                EventSystem.current.SetSelectedGameObject(_back.gameObject);
        }

        void ReleaseTextCapture()
        {
            if (!_wasInputFocused)
                return;
            _wasInputFocused = false;
            UiInput.ReleaseCapture();
        }

        void Refresh()
        {
            if (_lobby == null)
                return;

            bool local = _lobby.LocalMode;
            bool ready = _lobby.Ready;
            if (local)
            {
                SetText(_state, SteamService.IsReady ? "local mode" : "offline");
                if (_localGroup != null)
                    _localGroup.SetActive(true);
                if (_onlineGroup != null)
                    _onlineGroup.SetActive(false);
                if (_openFriends != null)
                    _openFriends.gameObject.SetActive(false);
                if (_joinLocal != null)
                    _joinLocal.interactable = ready;
                _firstFocus = _joinLocal != null ? (Selectable)_joinLocal : _back;
            }
            else
            {
                bool searching = _lobby.SearchingCode;
                SetText(_state, searching ? "searching" : "online");
                if (_localGroup != null)
                    _localGroup.SetActive(false);
                if (_onlineGroup != null)
                    _onlineGroup.SetActive(true);
                if (_openFriends != null)
                {
                    _openFriends.gameObject.SetActive(true);
                    _openFriends.interactable = _lobby.CanOpenFriends;
                    _openFriends.RefusalReason = "Steam's overlay is off. Use Steam's desktop window to check your friends list.";
                }

                _lobby.GetFriendLobbies(_friends);
                for (int i = 0; i < _friendRows.Length; i++)
                {
                    UiButton row = _friendRows[i];
                    if (row == null)
                        continue;
                    bool show = i < _friends.Count;
                    row.gameObject.SetActive(show);
                    if (!show)
                        continue;
                    row.interactable = ready && !searching;
                    if (row.Fx.Label != null)
                        row.Fx.Label.text = _friends[i].FriendName + "   ·   Join";
                }

                if (_emptyText != null)
                {
                    _emptyText.gameObject.SetActive(_friends.Count == 0);
                    _emptyText.text = "No friends hosting.";
                }

                if (_codeInput != null)
                    _codeInput.interactable = ready && !searching;
                if (_joinCode != null)
                {
                    _joinCode.interactable = ready && !searching;
                    _joinCode.RefusalReason = searching ? "Already looking up a room code." : "Join opens once the network is ready.";
                }

                if (_codeStatus != null)
                {
                    if (searching)
                    {
                        _codeStatus.gameObject.SetActive(true);
                        _codeStatus.Set("Looking up room code...", UiStatusKind.Busy);
                    }
                    else if (!string.IsNullOrEmpty(_codeError))
                    {
                        _codeStatus.gameObject.SetActive(true);
                        _codeStatus.Set(_codeError, UiStatusKind.Refusal);
                    }
                    else
                    {
                        _codeStatus.gameObject.SetActive(false);
                    }
                }

                _firstFocus = _friends.Count > 0 && _friendRows.Length > 0
                    ? (Selectable)_friendRows[0]
                    : (_lobby.CanOpenFriends && _openFriends != null ? (Selectable)_openFriends : _back);
            }

            LinkNavigation(local);
        }

        void LinkNavigation(bool local)
        {
            if (local)
            {
                if (_joinLocal != null)
                {
                    _joinLocal.navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnDown = _back
                    };
                }
                if (_back != null)
                {
                    _back.navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = _joinLocal
                    };
                }
                return;
            }

            var leftOrder = new List<Selectable>(4);
            for (int i = 0; i < _friendRows.Length; i++)
            {
                UiButton row = _friendRows[i];
                if (row != null && row.gameObject.activeSelf && row.IsInteractable())
                    leftOrder.Add(row);
            }
            if (_back != null && _back.IsInteractable())
                leftOrder.Add(_back);

            Selectable rightPrimary = _codeInput != null && _codeInput.IsInteractable()
                ? _codeInput
                : (_joinCode != null && _joinCode.IsInteractable() ? _joinCode : null);

            for (int i = 0; i < leftOrder.Count; i++)
            {
                Selectable current = leftOrder[i];
                current.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? leftOrder[i - 1] : null,
                    selectOnDown = i + 1 < leftOrder.Count ? leftOrder[i + 1] : null,
                    selectOnRight = current == _back && _openFriends != null && _openFriends.gameObject.activeSelf && _openFriends.IsInteractable()
                        ? (Selectable)_openFriends
                        : rightPrimary
                };
            }

            if (_openFriends != null && _openFriends.gameObject.activeSelf && _openFriends.IsInteractable())
            {
                _openFriends.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = leftOrder.Count > 1 ? leftOrder[leftOrder.Count - 2] : null,
                    selectOnLeft = _back,
                    selectOnRight = _joinCode != null && _joinCode.IsInteractable() ? _joinCode : null
                };
            }

            if (_codeInput != null)
            {
                _codeInput.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = leftOrder.Count > 0 ? leftOrder[0] : _back,
                    selectOnRight = _joinCode != null && _joinCode.IsInteractable() ? _joinCode : null,
                    selectOnDown = _back
                };
            }

            if (_joinCode != null)
            {
                _joinCode.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = _codeInput != null && _codeInput.IsInteractable() ? _codeInput : (leftOrder.Count > 0 ? leftOrder[0] : _back),
                    selectOnDown = _back
                };
            }
        }

        void OnFriendClicked(int index)
        {
            if (_lobby == null || index < 0 || index >= _friends.Count)
                return;
            _lobby.JoinSteamLobby(_friends[index].LobbyId);
        }

        void OnJoinLocal()
        {
            if (_lobby != null)
                _lobby.JoinLocal();
        }

        void OnCodeChanged(string raw)
        {
            string clean = SteamLobby.NormalizeRoomCode(raw);
            if (_codeInput != null && clean != raw)
                _codeInput.SetTextWithoutNotify(clean);
            if (!string.IsNullOrEmpty(_codeError))
            {
                _codeError = null;
                Refresh();
            }
        }

        void OnCodeSubmitted(string _)
        {
            OnJoinCode();
        }

        void OnJoinCode()
        {
            if (_lobby == null)
                return;
            _codeError = null;
            string code = _codeInput != null ? _codeInput.text : string.Empty;
            _lobby.JoinByCode(code);
            Refresh();
        }

        void OnCodeSearchFailed(string reason)
        {
            _codeError = reason;
            UiSound.Play(UiSoundEvent.Error);
            Refresh();
        }

        void OnOpenFriends()
        {
            if (_lobby != null)
                _lobby.OpenFriends();
        }

        void OnBack()
        {
            if (Stack != null)
                Stack.Pop();
        }

        static void SetText(TMP_Text label, string text)
        {
            if (label != null)
                label.text = text;
        }
    }
}
