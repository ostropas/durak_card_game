using System;
using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class Hex
    {
        public static Color Parse(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var color))
            {
                throw new ArgumentException($"Not a colour: '{hex}'.", nameof(hex));
            }

            return color;
        }

        public static Color Parse(string hex, float alpha)
        {
            var color = Parse(hex);
            color.a = alpha;
            return color;
        }
    }
}
