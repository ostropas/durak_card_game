using UnityEngine;

namespace Durak.Client.UI.Layout
{
    public readonly struct SafeAreaAnchors
    {
        public Vector2 Min { get; }
        public Vector2 Max { get; }

        private SafeAreaAnchors(Vector2 min, Vector2 max)
        {
            Min = min;
            Max = max;
        }

        public static SafeAreaAnchors Compute(Rect safeArea, Vector2 screenSize, SafeAreaEdges edges)
        {
            var min = new Vector2(
                Has(edges, SafeAreaEdges.Left) ? safeArea.xMin / screenSize.x : 0f,
                Has(edges, SafeAreaEdges.Bottom) ? safeArea.yMin / screenSize.y : 0f);
            var max = new Vector2(
                Has(edges, SafeAreaEdges.Right) ? safeArea.xMax / screenSize.x : 1f,
                Has(edges, SafeAreaEdges.Top) ? safeArea.yMax / screenSize.y : 1f);
            return new SafeAreaAnchors(min, max);
        }

        private static bool Has(SafeAreaEdges edges, SafeAreaEdges edge) => (edges & edge) != 0;
    }
}
