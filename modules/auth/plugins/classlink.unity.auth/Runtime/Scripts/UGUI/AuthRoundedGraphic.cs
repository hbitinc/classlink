using UnityEngine;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.UGUI
{
    // Native UGUI geometry for Figma's solid rounded rectangles; no flattened screen textures.
    [AddComponentMenu("")]
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class AuthRoundedGraphic : MaskableGraphic
    {
        [SerializeField] private float radius = 14;
        public float Radius { get => radius; set { radius = value; SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            var rect = rectTransform.rect;
            var r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * .5f);
            helper.AddVert(rect.center, color, Vector2.zero);
            const int segments = 12;
            for (var corner = 0; corner < 4; corner++)
            {
                var center = new Vector2(corner < 2 ? rect.xMax - r : rect.xMin + r,
                    corner == 0 || corner == 3 ? rect.yMax - r : rect.yMin + r);
                for (var step = 0; step <= segments; step++)
                {
                    var angle = (90 - corner * 90 - step * 90f / segments) * Mathf.Deg2Rad;
                    helper.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r, color, Vector2.zero);
                }
            }
            var count = 4 * (segments + 1);
            for (var i = 0; i < count; i++) helper.AddTriangle(0, 1 + i, 1 + (i + 1) % count);
        }
    }
}
