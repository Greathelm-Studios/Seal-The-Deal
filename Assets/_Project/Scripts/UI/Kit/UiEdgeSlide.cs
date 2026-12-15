using UnityEngine;

namespace CloseTheDeal.UI
{
    /// <summary>Slides a HUD piece in from its screen edge each time it is shown; with reduced motion it fades in instead.</summary>
    [DisallowMultipleComponent]
    public sealed class UiEdgeSlide : MonoBehaviour, IUiAnimated
    {
        [Tooltip("Where the piece starts, relative to where it rests, in its parent's units (1080p pixels on the HUD). Point it at the piece's own screen edge.")]
        [SerializeField] Vector2 _from = new(-480f, 0f);

        [Tooltip("Seconds the slide takes.")]
        [Range(0.05f, 1f)] [SerializeField] float _seconds = 0.24f;

        [Tooltip("Seconds to wait before sliding, so pieces can follow one another.")]
        [Range(0f, 1f)] [SerializeField] float _delay;

        [Tooltip("Fades the piece with reduced motion. Optional.")]
        [SerializeField] CanvasGroup _group;

        static readonly Vector4 EaseOut = new(0.2f, 0f, 0f, 1f);

        RectTransform _rect;
        Vector2 _rest;
        bool _restKnown;
        float _age;

        void OnEnable()
        {
            _rect = (RectTransform)transform;
            if (!_restKnown)
            {
                _rest = _rect.anchoredPosition;
                _restKnown = true;
            }

            _age = 0f;
            Apply();
            UiMotion.Wake(this);
        }

        void OnDisable()
        {
            UiMotion.Sleep(this);
            if (_restKnown)
                _rect.anchoredPosition = _rest;
            if (_group != null)
                _group.alpha = 1f;
        }

        public bool Tick(float dt)
        {
            _age += dt;
            Apply();
            return _age < _delay + _seconds;
        }

        void Apply()
        {
            float t = UiMotion.Bezier(EaseOut, Mathf.Clamp01((_age - _delay) / _seconds));
            bool reduced = UiMotion.Reduced;
            _rect.anchoredPosition = reduced ? _rest : _rest + _from * (1f - t);
            if (_group != null)
                _group.alpha = reduced ? t : 1f;
        }
    }
}
