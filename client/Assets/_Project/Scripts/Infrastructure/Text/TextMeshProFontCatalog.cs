using System;
using System.Collections.Generic;
using TMPro;

namespace Durak.Client.Infrastructure.Text
{
    // Answers <font="Name"> tags from the preloaded fonts, so TMP never searches Resources for them.
    public sealed class TextMeshProFontCatalog
    {
        private readonly Dictionary<string, TMP_FontAsset> _fonts = new(StringComparer.OrdinalIgnoreCase);

        public TextMeshProFontCatalog(IEnumerable<TMP_FontAsset> fonts)
        {
            foreach (var font in fonts)
            {
                _fonts[font.name] = font;
            }
        }

        public TMP_FontAsset Find(int nameHashCode, string name) => _fonts.TryGetValue(name, out var font) ? font : null;
    }
}
