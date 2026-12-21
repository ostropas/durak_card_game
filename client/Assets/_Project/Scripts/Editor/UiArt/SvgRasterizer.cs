using System;
using System.IO;
using Unity.VectorGraphics;
using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    // CPU rasterization of the tessellated SVG: VectorUtils.RenderSpriteToTexture2D returns an empty texture
    // when called from editor scripts outside a rendered frame.
    internal static class SvgRasterizer
    {
        private const int Supersampling = 4;

        public static Color[] Rasterize(string svg, int size)
        {
            SVGParser.SceneInfo scene;
            using (var reader = new StringReader(svg))
            {
                scene = SVGParser.ImportSVG(reader, ViewportOptions.PreserveViewport);
            }

            var tessellation = new VectorUtils.TessellationOptions
            {
                StepDistance = 0.05f,
                MaxCordDeviation = 0.01f,
                MaxTanAngleDeviation = 0.01f,
                SamplingStepSize = 0.01f,
            };
            var viewport = scene.SceneViewport;
            var samples = size * Supersampling;
            var scale = samples / Mathf.Max(viewport.width, viewport.height);
            var offset = new Vector2(
                (samples - viewport.width * scale) * 0.5f,
                (samples - viewport.height * scale) * 0.5f);

            var premultiplied = new Color[samples * samples];
            var covered = new bool[samples * samples];
            foreach (var geometry in VectorUtils.TessellateScene(scene.Scene, tessellation, scene.NodeOpacity))
            {
                Array.Clear(covered, 0, covered.Length);
                for (var i = 0; i < geometry.Indices.Length; i += 3)
                {
                    FillTriangle(
                        ToSamples(geometry, geometry.Indices[i], viewport, scale, offset, samples),
                        ToSamples(geometry, geometry.Indices[i + 1], viewport, scale, offset, samples),
                        ToSamples(geometry, geometry.Indices[i + 2], viewport, scale, offset, samples),
                        covered,
                        samples);
                }

                // Overlapping triangles of one shape must not stack its alpha, so the shape is masked first.
                var color = geometry.Color;
                for (var s = 0; s < covered.Length; s++)
                {
                    if (covered[s])
                    {
                        premultiplied[s] = Over(premultiplied[s], color);
                    }
                }
            }

            return Downsample(premultiplied, size);
        }

        // SVG is y-down; textures are y-up.
        private static Vector2 ToSamples(VectorUtils.Geometry geometry, int index, Rect viewport, float scale, Vector2 offset, int samples)
        {
            var point = geometry.WorldTransform.MultiplyPoint(geometry.Vertices[index]);
            var x = (point.x - viewport.x) * scale + offset.x;
            var y = (point.y - viewport.y) * scale + offset.y;
            return new Vector2(x, samples - y);
        }

        private static void FillTriangle(Vector2 a, Vector2 b, Vector2 c, bool[] covered, int samples)
        {
            var area = Edge(a, b, c);
            if (Mathf.Approximately(area, 0f))
            {
                return;
            }

            var minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            var maxX = Mathf.Min(samples - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            var minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            var maxY = Mathf.Min(samples - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            var sign = Mathf.Sign(area);

            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    if (Edge(a, b, p) * sign >= 0f && Edge(b, c, p) * sign >= 0f && Edge(c, a, p) * sign >= 0f)
                    {
                        covered[y * samples + x] = true;
                    }
                }
            }
        }

        private static float Edge(Vector2 from, Vector2 to, Vector2 point) =>
            (to.x - from.x) * (point.y - from.y) - (to.y - from.y) * (point.x - from.x);

        private static Color Over(Color below, Color straight)
        {
            var alpha = straight.a;
            return new Color(
                straight.r * alpha + below.r * (1f - alpha),
                straight.g * alpha + below.g * (1f - alpha),
                straight.b * alpha + below.b * (1f - alpha),
                alpha + below.a * (1f - alpha));
        }

        private static Color[] Downsample(Color[] premultiplied, int size)
        {
            var samples = size * Supersampling;
            var weight = 1f / (Supersampling * Supersampling);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var sum = Color.clear;
                    for (var sy = 0; sy < Supersampling; sy++)
                    {
                        for (var sx = 0; sx < Supersampling; sx++)
                        {
                            sum += premultiplied[(y * Supersampling + sy) * samples + x * Supersampling + sx];
                        }
                    }

                    sum *= weight;
                    pixels[y * size + x] = sum.a > 0f
                        ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a)
                        : Color.clear;
                }
            }

            return pixels;
        }
    }
}
