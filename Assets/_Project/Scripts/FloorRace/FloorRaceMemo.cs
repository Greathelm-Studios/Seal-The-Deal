using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.FloorRace
{
    /// <summary>The event band that wipes across the upper third with a stamp: one at a time, the latest fact wins. Design: docs/systems/MENU_AND_HUD.md.</summary>
    [DisallowMultipleComponent]
    public sealed class FloorRaceMemo : MonoBehaviour, IUiAnimated
    {
        public enum Stamp : byte { Priority, Acquired }

        [Header("Parts (wired by the scene builder)")]
        [SerializeField] UiTokens _tokens;
        [Tooltip("The whole band: its fade.")]
        [SerializeField] CanvasGroup _group;
        [Tooltip("The colour block that wipes across from the left (pivot on its left edge).")]
        [SerializeField] RectTransform _band;
        [Tooltip("The words and the stamp: they follow the block in.")]
        [SerializeField] RectTransform _content;
        [SerializeField] CanvasGroup _contentGroup;
        [SerializeField] TMP_Text _title;
        [SerializeField] TMP_Text _line;
        [SerializeField] Image _stamp;
        [SerializeField] Sprite _priorityStamp;
        [SerializeField] Sprite _acquiredStamp;

        [Header("Timing")]
        [Tooltip("Seconds the band stays up before it leaves, counted from when it starts to wipe in.")]
        [Range(0.8f, 6f)] [SerializeField] float _holdSeconds = 2.2f;

        [Tooltip("Seconds the band takes to wipe across.")]
        [Range(0.05f, 1f)] [SerializeField] float _wipeSeconds = 0.26f;

        [Tooltip("Seconds after the band lands that the stamp slams down.")]
        [Range(0f, 1f)] [SerializeField] float _stampAfterLanding = 0.14f;

        const float TextLag = 0.06f, TextSeconds = 0.2f, TextFrom = -60f, StampSeconds = 0.14f, LeaveSeconds = 0.18f, FadeSeconds = 0.2f;
        const float StampFrom = 1.35f, StampInk = 0.94f;

        float _age = float.MaxValue;
        bool _stamped;
        Vector2 _contentRest;
        bool _restKnown;

        /// <summary>True from the moment a band starts to wipe in until it has gone.</summary>
        public bool Showing => _age < _holdSeconds + LeaveSeconds;

        float StampAt => _wipeSeconds + _stampAfterLanding;

        void Awake()
        {
            HideNow();
        }

        void OnDisable()
        {
            UiMotion.Sleep(this);
            HideNow();
        }

        /// <summary>Wipes in a band, replacing any band already up. Pass cached strings: this runs on events, not per frame.</summary>
        public void Show(string title, string line, Stamp stamp)
        {
            if (!_restKnown)
            {
                _contentRest = _content.anchoredPosition;
                _restKnown = true;
            }

            _title.text = title;
            _line.text = line;
            _stamp.sprite = stamp == Stamp.Priority ? _priorityStamp : _acquiredStamp;
            _stamp.enabled = false;
            _stamped = false;
            _age = 0f;
            Apply();
            UiSound.Play(UiSoundEvent.Notification);
            UiMotion.Wake(this);
        }

        /// <summary>Takes the band away at once: the termination notice interrupts it.</summary>
        public void HideNow()
        {
            _age = float.MaxValue;
            if (_group != null)
                _group.alpha = 0f;
            if (_stamp != null)
                _stamp.enabled = false;
        }

        public bool Tick(float dt)
        {
            if (!Showing)
                return false;

            _age += dt;
            Apply();
            if (Showing)
                return true;

            HideNow();
            return false;
        }

        void Apply()
        {
            bool reduced = UiMotion.Reduced;
            float leave = UiMotion.Bezier(_tokens.EaseIn, Mathf.Clamp01((_age - _holdSeconds) / LeaveSeconds));
            float wipe = reduced ? 1f : UiMotion.Bezier(_tokens.EaseOut, Mathf.Clamp01(_age / _wipeSeconds));
            float text = reduced ? 1f : UiMotion.Bezier(_tokens.EaseOut, Mathf.Clamp01((_age - TextLag) / TextSeconds));
            float fadeIn = reduced ? UiMotion.Bezier(_tokens.EaseOut, Mathf.Clamp01(_age / FadeSeconds)) : 1f;

            _group.alpha = fadeIn * (1f - leave);
            _band.localScale = new Vector3(reduced ? 1f : wipe * (1f - leave), 1f, 1f);
            _contentGroup.alpha = text;
            _content.anchoredPosition = _contentRest + new Vector2((1f - text) * TextFrom, 0f);
            ApplyStamp(reduced);
        }

        void ApplyStamp(bool reduced)
        {
            float since = _age - StampAt;
            if (since < 0f || _stamp.sprite == null)
                return;

            if (!_stamped)
            {
                _stamped = true;
                _stamp.enabled = true;
                UiSound.Play(UiSoundEvent.Confirm);
            }

            float t = UiMotion.Bezier(_tokens.EaseOutExpo, Mathf.Clamp01(since / StampSeconds));
            Color ink = _tokens != null ? _tokens.Electric : Color.white;
            ink.a = (reduced ? StampInk * t : StampInk) * 0.42f;
            _stamp.color = ink;
            float scale = reduced ? 1f : Mathf.LerpUnclamped(StampFrom, 1f, t);
            _stamp.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
