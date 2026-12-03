using UnityEngine;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.UGUI
{
    // Native UGUI power mark; independent of font glyph coverage on Quest.
    [AddComponentMenu("")]
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class AuthPowerGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            var rect = rectTransform.rect;
            var outer = Mathf.Min(rect.width, rect.height) * .45f;
            if (outer <= 0) return;
            var inner = outer * .72f;
            const int segments = 48;
            for (var i = 0; i <= segments; i++)
            {
                var angle = (135 + 270f * i / segments) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                helper.AddVert(rect.center + direction * outer, color, Vector2.zero);
                helper.AddVert(rect.center + direction * inner, color, Vector2.zero);
                if (i == 0) continue;
                var vertex = i * 2;
                helper.AddTriangle(vertex - 2, vertex, vertex - 1);
                helper.AddTriangle(vertex - 1, vertex, vertex + 1);
            }
            var start = helper.currentVertCount;
            var halfWidth = outer * .14f;
            helper.AddVert(rect.center + new Vector2(-halfWidth, 0), color, Vector2.zero);
            helper.AddVert(rect.center + new Vector2(-halfWidth, outer), color, Vector2.zero);
            helper.AddVert(rect.center + new Vector2(halfWidth, outer), color, Vector2.zero);
            helper.AddVert(rect.center + new Vector2(halfWidth, 0), color, Vector2.zero);
            helper.AddTriangle(start, start + 1, start + 2);
            helper.AddTriangle(start, start + 2, start + 3);
        }
    }
}
