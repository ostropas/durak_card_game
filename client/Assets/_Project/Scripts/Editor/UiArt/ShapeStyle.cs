using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    // Sizes are canvas units at the 1080-wide reference resolution: about 2.77 units per point of a 390-point-wide design.
    internal sealed class ShapeStyle
    {
        public string Name { get; }
        public int Width { get; }
        public int Height { get; }
        public float Radius { get; }
        public ColorRamp Fill { get; }
        public Color Border { get; }
        public float BorderWidth { get; }
        public Color Highlight { get; }
        public float HighlightWidth { get; }
        public MetalRim Rim { get; }
        public float RimGap { get; }
        public Color Shadow { get; }
        public int ShadowOffset { get; }
        public int ShadowBlur { get; }
        public int Slice { get; }

        public ShapeStyle(
            string name,
            int width,
            int height,
            float radius,
            ColorRamp fill,
            Color border = default,
            float borderWidth = 0f,
            Color highlight = default,
            float highlightWidth = 0f,
            MetalRim rim = null,
            float rimGap = 0f,
            Color shadow = default,
            int shadowOffset = 0,
            int shadowBlur = 0,
            int slice = 0)
        {
            Name = name;
            Width = width;
            Height = height;
            Radius = radius;
            Fill = fill;
            Border = border;
            BorderWidth = borderWidth;
            Highlight = highlight;
            HighlightWidth = highlightWidth;
            Rim = rim;
            RimGap = rimGap;
            Shadow = shadow;
            ShadowOffset = shadowOffset;
            ShadowBlur = shadowBlur;
            Slice = slice;
        }

        public int Padding => ShadowBlur;
        public int TextureWidth => Width + 2 * Padding;
        public int TextureHeight => Height + ShadowOffset + 2 * Padding;

        public Vector4 SpriteBorder => Slice == 0
            ? Vector4.zero
            : new Vector4(Slice + Padding, Slice + Padding + ShadowOffset, Slice + Padding, Slice + Padding);
    }
}
