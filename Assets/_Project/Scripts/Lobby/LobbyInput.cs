using UnityEngine;
using UnityEngine.InputSystem;

namespace CloseTheDeal.Lobby
{
    /// <summary>InputActionMap for reception interactions, host panel, and fitting room controls.</summary>
    public static class LobbyInput
    {
        static InputActionMap _map;

        public static InputAction Interact { get; private set; }
        public static InputAction Confirm { get; private set; }
        public static InputAction Cancel { get; private set; }
        /// <summary>The host opens the reception's player list (to remove someone).</summary>
        public static InputAction HostPanel { get; private set; }
        /// <summary>Turn the character in the fitting room: keys and stick give -1..1, the mouse gives its movement.</summary>
        public static InputAction Rotate { get; private set; }
        public static InputAction RotatePointer { get; private set; }
        /// <summary>Opens Steam's invite overlay from Reception when online.</summary>
        public static InputAction Invite { get; private set; }
        /// <summary>Copies the active lobby's room code to clipboard from Reception.</summary>
        public static InputAction CopyCode { get; private set; }
        /// <summary>Ready up / toggle ready or host-start match from anywhere in Reception.</summary>
        public static InputAction QuickReady { get; private set; }

        /// <summary>
        /// True while the mouse is captured, which is exactly while no menu is open (GameMenu owns
        /// that). Everything in this lane asks here instead of reading the cursor itself.
        /// </summary>
        public static bool Captured
        {
            get
            {
#if UNITY_EDITOR
                if (EditorForceCaptured)
                    return true;
#endif
                return Cursor.lockState == CursorLockMode.Locked;
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor test runs only: a headless Editor has no window to capture the mouse in, so a test driver sets this. Never set by the game.</summary>
        public static bool EditorForceCaptured;
#endif

        /// <summary>True when the last lane input came from a gamepad, so prompts can name pad buttons.</summary>
        public static bool UsingGamepad { get; private set; }

        public static void Enable()
        {
            Build();
            _map.Enable();
        }

        static void Build()
        {
            if (_map != null)
                return;

            _map = new InputActionMap("LobbyLane");

            Interact = _map.AddAction("Interact", InputActionType.Button);
            Interact.AddBinding("<Keyboard>/f");
            Interact.AddBinding("<Gamepad>/buttonNorth");

            Confirm = _map.AddAction("Confirm", InputActionType.Button);
            Confirm.AddBinding("<Keyboard>/enter");
            Confirm.AddBinding("<Keyboard>/numpadEnter");
            Confirm.AddBinding("<Keyboard>/space");
            Confirm.AddBinding("<Gamepad>/buttonSouth");

            Cancel = _map.AddAction("Cancel", InputActionType.Button);
            Cancel.AddBinding("<Keyboard>/backspace");
            Cancel.AddBinding("<Keyboard>/escape");
            Cancel.AddBinding("<Gamepad>/buttonEast");

            // Moving through a form is the UI kit's navigation (the UI map), not lane actions.
            HostPanel = _map.AddAction("HostPanel", InputActionType.Button);
            HostPanel.AddBinding("<Keyboard>/tab");
            // Every pad button is taken in play; reception has nothing on slot 1, so a held d-pad up opens it.
            HostPanel.AddBinding("<Gamepad>/dpad/up", interactions: "hold(duration=0.5)");

            Rotate = _map.AddAction("Rotate", InputActionType.Value);
            Rotate.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/r");
            Rotate.AddBinding("<Gamepad>/rightStick/x");

            RotatePointer = _map.AddAction("RotatePointer", InputActionType.PassThrough);
            RotatePointer.AddBinding("<Mouse>/delta/x");

            Invite = _map.AddAction("Invite", InputActionType.Button);
            Invite.AddBinding("<Keyboard>/i");

            CopyCode = _map.AddAction("CopyCode", InputActionType.Button);
            CopyCode.AddBinding("<Keyboard>/k");

            QuickReady = _map.AddAction("QuickReady", InputActionType.Button);
            QuickReady.AddBinding("<Keyboard>/enter");
            QuickReady.AddBinding("<Keyboard>/numpadEnter");
            QuickReady.AddBinding("<Gamepad>/buttonWest");

            _map.actionTriggered += OnTriggered;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (_map != null)
            {
                _map.actionTriggered -= OnTriggered;
                _map.Disable();
                _map.Dispose();
                _map = null;
            }

            Interact = null;
            Confirm = null;
            Cancel = null;
            HostPanel = null;
            Rotate = null;
            RotatePointer = null;
            Invite = null;
            CopyCode = null;
            QuickReady = null;
            UsingGamepad = false;
#if UNITY_EDITOR
            EditorForceCaptured = false;
#endif
        }

        static void OnTriggered(InputAction.CallbackContext context)
        {
            if (context.action == RotatePointer)
                return;
            UsingGamepad = context.control != null && context.control.device is Gamepad;
        }
    }
}
