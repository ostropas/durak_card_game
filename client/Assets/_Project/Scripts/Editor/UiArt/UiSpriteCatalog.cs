using System.Collections.Generic;
using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class UiSpriteCatalog
    {
        private const float Line = 3f;

        public static IReadOnlyList<ShapeStyle> Create()
        {
            var goldRim = new MetalRim(10f,
                (1.5f, "#3a2710"), (2.5f, "#94692c"), (4f, "#f5da98"), (5f, "#f0cd80"), (6.5f, "#cfa352"), (7.5f, "#8d6630"), (8.5f, "#3f2b12"));

            var thinRim = new MetalRim(5f,
                (0.5f, "#4a3214"), (1.5f, "#d9b269"), (3.5f, "#c9a05a"), (4.5f, "#4a3214"));

            var buttonRim = new MetalRim(11f,
                (1.5f, "#3b2609"), (2.5f, "#8a5f1e"), (6.5f, "#8a5f1e"), (7.5f, "#fff0c8"), (9.5f, "#fff0c8cc"), (11f, "#fff0c800"));

            var feltDoubleLine = new MetalRim(7f,
                (1.6f, "#d9b26999"), (2.4f, "#d9b26900"), (5f, "#d9b26900"), (5.6f, "#d9b26966"), (6.2f, "#d9b26966"), (7f, "#d9b26900"));

            var transferPlaceLine = new MetalRim(17f,
                (0f, "#e2bd66cc"), (4.5f, "#e2bd66cc"), (5.5f, "#e2bd6600"), (11.5f, "#e2bd6600"), (12.5f, "#e2bd6666"), (14f, "#e2bd6666"), (15f, "#e2bd6600"));

            var transferTargetLine = new MetalRim(17f,
                (0f, "#ffd976"), (8.5f, "#ffd976"), (9.5f, "#ffd97600"), (11.5f, "#ffd97600"), (12.5f, "#ffd976cc"), (14f, "#ffd976cc"), (15f, "#ffd97600"));

            return new[]
            {
                new ShapeStyle("panel", 128, 128, 39f,
                    Vertical((0f, "#152b29"), (1f, "#0c1b1a")),
                    rim: goldRim,
                    shadow: Hex.Parse("#050d0c"), shadowOffset: 8, slice: 42),
                new ShapeStyle("panel_large", 160, 160, 50f,
                    Vertical((0f, "#152b29"), (1f, "#0c1b1a")),
                    rim: goldRim,
                    shadow: Hex.Parse("#050d0c"), shadowOffset: 8, slice: 54),
                new ShapeStyle("panel_inset", 128, 128, 39f,
                    Solid("#0a1716"),
                    border: Hex.Parse("#c9a24f", 0.25f), borderWidth: Line, slice: 42),
                new ShapeStyle("button_primary", 160, 160, 39f,
                    GoldFace(),
                    rim: buttonRim,
                    shadow: Hex.Parse("#3b2609"), shadowOffset: 8, slice: 44),
                new ShapeStyle("button_secondary", 112, 112, 56f,
                    Solid("#142826"),
                    rim: thinRim, slice: 55),
                new ShapeStyle("button_round", 128, 128, 64f,
                    Vertical((0f, "#1b3532"), (1f, "#0c1b1a")),
                    rim: thinRim),
                new ShapeStyle("button_square_gold", 105, 105, 28f,
                    GoldFace(),
                    rim: buttonRim, slice: 32),
                new ShapeStyle("badge", 62, 62, 31f,
                    Solid("#cc1f28"),
                    border: Hex.Parse("#ffffff"), borderWidth: 6f, slice: 30),
                new ShapeStyle("tab_active", 96, 96, 33f,
                    Vertical((0f, "#264a45"), (1f, "#16302d")),
                    rim: thinRim, slice: 36),
                new ShapeStyle("tab_bar", 16, 64, 0f,
                    Vertical((0f, "#152b29"), (1f, "#0a1716")),
                    highlight: Hex.Parse("#c9a05a"), highlightWidth: 5f, slice: 7),
                new ShapeStyle("avatar_frame", 155, 155, 33f,
                    Vertical((0f, "#24423f"), (1f, "#152b29")),
                    rim: goldRim,
                    shadow: Hex.Parse("#050d0c"), shadowOffset: 8),
                new ShapeStyle("progress_track", 28, 28, 14f,
                    Solid("#071211"),
                    border: Hex.Parse("#6b4c22"), borderWidth: Line, slice: 13),
                new ShapeStyle("progress_fill", 28, 28, 14f,
                    Vertical((0f, "#f5da98"), (1f, "#bf8a30")), slice: 13),
                new ShapeStyle("slider_track", 22, 22, 11f,
                    Solid("#071211"),
                    border: Hex.Parse("#6b4c22"), borderWidth: 2f, slice: 10),
                new ShapeStyle("slider_fill", 22, 22, 11f,
                    Vertical((0f, "#f5da98"), (1f, "#bf8a30")), slice: 10),
                new ShapeStyle("slider_thumb", 78, 78, 39f,
                    GoldFace(),
                    rim: buttonRim,
                    shadow: Hex.Parse("#000000", 0.5f), shadowOffset: 4, shadowBlur: 6),
                new ShapeStyle("switch_off", 155, 89, 44.5f,
                    Vertical((0f, "#071211"), (1f, "#152b29")),
                    rim: thinRim, slice: 44),
                new ShapeStyle("switch_on", 155, 89, 44.5f,
                    Vertical((0f, "#bf8a30"), (1f, "#e4bb62")),
                    rim: thinRim, slice: 44),
                new ShapeStyle("switch_knob", 66, 66, 33f,
                    Solid("#ffffff"),
                    shadow: Hex.Parse("#000000", 0.5f), shadowOffset: 3, shadowBlur: 4),
                new ShapeStyle("card_highlight", 128, 128, 32f,
                    Solid("#f2c96a", 0f),
                    border: Hex.Parse("#f2c96a"), borderWidth: 9f, slice: 42),
                new ShapeStyle("felt_highlight", 246, 246, 123f,
                    Solid("#f2c96a", 0f),
                    border: Hex.Parse("#f2c96a"), borderWidth: 9f, slice: 122),
                new ShapeStyle("price_tag", 72, 72, 36f,
                    Solid("#0c1b1ae6"),
                    border: Hex.Parse("#c9a24f", 0.35f), borderWidth: 2f, slice: 35),
                new ShapeStyle("transfer_place", 128, 128, 24f,
                    Solid("#06231a", 0.3f),
                    rim: transferPlaceLine, slice: 42),
                new ShapeStyle("transfer_place_target", 128, 128, 24f,
                    Solid("#f2c96a", 0f),
                    rim: transferTargetLine,
                    shadow: Hex.Parse("#f2c96a", 0.14f), shadowBlur: 26, slice: 42),
                new ShapeStyle("soft_shadow", 96, 96, 25f,
                    Solid("#000000", 0f),
                    shadow: Hex.Parse("#000000", 0.45f), shadowBlur: 24, slice: 30),
                new ShapeStyle("felt_line", 300, 300, 148f,
                    Solid("#000000", 0f),
                    rim: feltDoubleLine, rimGap: 74f, slice: 150),
                new ShapeStyle("picture_cloth", 96, 96, 28f,
                    Vertical((0f, "#ffffff"), (1f, "#8c8c8c")), slice: 30),
                new ShapeStyle("picture_strip", 96, 96, 28f,
                    Vertical((0.31f, "#0c1b1a00"), (0.315f, "#0c1b1ae0")), slice: 30),
                new ShapeStyle("picture_frame", 96, 96, 28f,
                    Solid("#000000", 0f),
                    rim: thinRim, slice: 30),
                new ShapeStyle("pill", 64, 64, 32f, Solid("#ffffff"), slice: 31),
                new ShapeStyle("rounded", 64, 64, 24f, Solid("#ffffff"), slice: 26),
                new ShapeStyle("circle", 128, 128, 64f, Solid("#ffffff")),
            };
        }

        private static ColorRamp GoldFace() => Vertical((0f, "#f9e3a4"), (0.48f, "#e4bb62"), (0.52f, "#d6a548"), (1f, "#bf8a30"));

        private static ColorRamp Vertical(params (float Position, string Hex)[] stops) => ColorRamp.Of(stops);

        private static ColorRamp Solid(string hex, float alpha = 1f) => ColorRamp.Solid(Hex.Parse(hex, alpha));
    }
}
