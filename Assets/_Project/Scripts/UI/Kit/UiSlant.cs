using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.UI
{
    /// <summary>A flat colour block with hard slanted cuts (leaning like /): the graphic-cut HUD's slabs, strips and tags.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiSlant : MaskableGraphic
    {
        [Tooltip("How far a cut edge leans across, as a share of the block's height. 0.27 moves the edge 27 px across for every 100 px of height.")]
        [Range(0f, 1f)] [SerializeField] float _slope = 0.267f;

        [Tooltip("Cut the left edge on the slant.")]
        [SerializeField] bool _cutLeft;

        [Tooltip("Cut the right edge on the slant.")]
        [SerializeField] bool _cutRight = true;

        /// <summary>Sets the cut: slope as a share of height, and which edges are cut.</summary>
        public void SetCut(float slope, bool cutLeft, bool cutRight)
        {
            _slope = slope;
            _cutLeft = cutLeft;
            _cutRight = cutRight;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float lean = Mathf.Min(r.height * _slope, r.width * 0.5f);
            Color32 c = color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin + (_cutLeft ? lean : 0f), r.yMax), c, Vector2.up);
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, Vector2.one);
            vh.AddVert(new Vector3(r.xMax - (_cutRight ? lean : 0f), r.yMin), c, Vector2.right);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
