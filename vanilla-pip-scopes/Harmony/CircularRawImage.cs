using UnityEngine;
using UnityEngine.UI;

namespace VanillaPipScopes
{
    /// <summary>
    /// Draws the render texture as circular geometry instead of relying on a stencil mask.
    /// </summary>
    internal sealed class CircularRawImage : RawImage
    {
        private const int SegmentCount = 96;

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            PopulateCircle(vertexHelper, GetPixelAdjustedRect(), color);
        }

        internal static void PopulateCircle(VertexHelper vertexHelper, Rect rect, Color32 vertexColor)
        {
            vertexHelper.Clear();

            Vector2 center = rect.center;
            float radiusX = rect.width * 0.5f;
            float radiusY = rect.height * 0.5f;

            vertexHelper.AddVert(center, vertexColor, new Vector2(0.5f, 0.5f));

            for (int index = 0; index <= SegmentCount; index++)
            {
                float angle = -2f * Mathf.PI * index / SegmentCount;
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                vertexHelper.AddVert(
                    new Vector3(center.x + x * radiusX, center.y + y * radiusY),
                    vertexColor,
                    new Vector2(0.5f + x * 0.5f, 0.5f + y * 0.5f));
            }

            for (int index = 0; index < SegmentCount; index++)
            {
                vertexHelper.AddTriangle(0, index + 1, index + 2);
            }
        }
    }
}
