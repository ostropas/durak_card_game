using System;
using System.Collections.Generic;
using System.IO;
using Durak.Client.UI.Theme;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Durak.Client.Editor.UiArt
{
    public static class UiArtGenerator
    {
        private const string ArtRoot = "Assets/_Project/Art/UI";
        private const string SpritesFolder = ArtRoot + "/Sprites";
        private const string TexturesFolder = ArtRoot + "/Textures";
        private const string IconsFolder = ArtRoot + "/Icons";
        private const string SuitsFolder = ArtRoot + "/Suits";
        private const string PaintingsFolder = ArtRoot + "/Paintings";
        private const string SvgSourceRoot = "ArtSource/UI";
        private const string IconsSourceFolder = SvgSourceRoot + "/Icons";
        private const string SuitsSourceFolder = SvgSourceRoot + "/Suits";
        private const string AtlasPath = ArtRoot + "/UI_Common.spriteatlasv2";
        private const string ClothPath = TexturesFolder + "/cloth.png";
        private const string ThemeFolder = "Assets/_Project/Configs/UI";
        private const string ThemePath = ThemeFolder + "/UiTheme.asset";
        private const int IconTextureSize = 128;
        private const int AtlasPadding = 4;
        private const int AtlasMaxSize = 2048;
        private const string AndroidPlatform = "Android";

        [MenuItem("Durak/UI/Generate Art")]
        public static void Generate()
        {
            var styles = UiSpriteCatalog.Create();
            foreach (var style in styles)
            {
                WritePng(SpritePath(style), style.TextureWidth, style.TextureHeight, ShapeRasterizer.Rasterize(style));
            }

            WriteFelts();
            var vectorSprites = new List<string>(RasterizeSvgs(IconsSourceFolder, IconsFolder));
            vectorSprites.AddRange(RasterizeSvgs(SuitsSourceFolder, SuitsFolder));
            AssetDatabase.Refresh();

            // Batched, so the atlas repacks once instead of after every sprite.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var style in styles)
                {
                    ConfigureSprite(SpritePath(style), style.SpriteBorder);
                }

                foreach (var felt in FeltTextures.ColorsFromTheLightOut.Keys)
                {
                    ConfigureFelt(FeltPath(felt));
                    ConfigureSprite(SwatchPath(felt), Vector4.zero);
                }

                foreach (var path in vectorSprites)
                {
                    ConfigureSprite(path, Vector4.zero);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AddMissingThemeColors(CreateThemeIfMissing());
            EnsureAtlas();
            AssetDatabase.SaveAssets();
        }

        private static string SpritePath(ShapeStyle style) => $"{SpritesFolder}/{style.Name}.png";

        private static string FeltPath(string felt) => $"{TexturesFolder}/felt_{felt}.png";

        private static string SwatchPath(string felt) => $"{SpritesFolder}/swatch_felt_{felt}.png";

        private static void WriteFelts()
        {
            var cloth = new Texture2D(2, 2);
            try
            {
                cloth.LoadImage(File.ReadAllBytes(ClothPath));
                foreach (var (felt, colors) in FeltTextures.ColorsFromTheLightOut)
                {
                    WritePng(FeltPath(felt), FeltTextures.FeltWidth, FeltTextures.FeltHeight, FeltTextures.Background(colors));
                    WritePng(SwatchPath(felt), FeltTextures.SwatchWidth, FeltTextures.SwatchHeight, FeltTextures.Swatch(colors, cloth));
                }
            }
            finally
            {
                Object.DestroyImmediate(cloth);
            }
        }

        private static void WritePng(string path, int width, int height, Color[] pixels)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static void ConfigureSprite(string path, Vector4 border)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = border;
            // Sources stay lossless: the atlas compresses once for each platform.
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsOutline = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void ConfigureFelt(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = AndroidPlatform,
                overridden = true,
                format = TextureImporterFormat.ASTC_6x6,
                maxTextureSize = AtlasMaxSize,
            });
            importer.SaveAndReimport();
        }

        // SVG sources live outside Assets and are not committed; only the rasterized PNGs are.
        // Without the sources (a fresh clone) the committed PNGs are kept as they are.
        private static IReadOnlyList<string> RasterizeSvgs(string sourceFolder, string targetFolder)
        {
            var written = new List<string>();
            if (!Directory.Exists(sourceFolder))
            {
                return written;
            }

            foreach (var source in Directory.GetFiles(sourceFolder, "*.svg"))
            {
                var target = $"{targetFolder}/{Path.GetFileNameWithoutExtension(source)}.png";
                var pixels = SvgRasterizer.Rasterize(File.ReadAllText(source), IconTextureSize);
                WritePng(target, IconTextureSize, IconTextureSize, pixels);
                written.Add(target);
            }

            return written;
        }

        private static UiTheme CreateThemeIfMissing()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme)
            {
                return theme;
            }

            Directory.CreateDirectory(ThemeFolder);
            theme = ScriptableObject.CreateInstance<UiTheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
            return theme;
        }

        private static void AddMissingThemeColors(UiTheme theme)
        {
            var defaults = new Dictionary<ThemeColor, Color>
            {
                [ThemeColor.TextPrimary] = Hex.Parse("#ffffff"),
                [ThemeColor.TextSecondary] = Hex.Parse("#e6efed"),
                [ThemeColor.Muted] = Hex.Parse("#a9bdb9"),
                [ThemeColor.Gold] = Hex.Parse("#f2c96a"),
                [ThemeColor.GoldLine] = Hex.Parse("#c9a24f", 0.35f),
                [ThemeColor.Dark] = Hex.Parse("#0c1b1a"),
                [ThemeColor.DarkHigh] = Hex.Parse("#152b29"),
                [ThemeColor.TabActive] = Hex.Parse("#1f3d3a"),
                [ThemeColor.Red] = Hex.Parse("#cc1f28"),
                [ThemeColor.ButtonInk] = Hex.Parse("#231a0c"),
                [ThemeColor.CardInk] = Hex.Parse("#1b1d24"),
                [ThemeColor.CardFace] = Hex.Parse("#ffffff"),
                [ThemeColor.CardFaceDimmed] = Hex.Parse("#b3bdbc"),
            };

            var added = false;
            foreach (ThemeColor token in Enum.GetValues(typeof(ThemeColor)))
            {
                if (theme.TryGet(token, out _))
                {
                    continue;
                }

                if (!defaults.TryGetValue(token, out var color))
                {
                    throw new InvalidOperationException($"{nameof(UiArtGenerator)} has no default colour for {nameof(ThemeColor)}.{token}.");
                }

                theme.Set(token, color);
                added = true;
            }

            if (added)
            {
                EditorUtility.SetDirty(theme);
                theme.NotifyChanged();
            }
        }

        private static void EnsureAtlas()
        {
            if (!AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath))
            {
                var atlas = new SpriteAtlasAsset();
                atlas.Add(new Object[]
                {
                    AssetDatabase.LoadAssetAtPath<DefaultAsset>(SpritesFolder),
                    AssetDatabase.LoadAssetAtPath<DefaultAsset>(IconsFolder),
                    AssetDatabase.LoadAssetAtPath<DefaultAsset>(SuitsFolder),
                    AssetDatabase.LoadAssetAtPath<DefaultAsset>(PaintingsFolder),
                });
                SpriteAtlasAsset.Save(atlas, AtlasPath);
                AssetDatabase.ImportAsset(AtlasPath);
            }

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.includeInBuild = true;
            importer.packingSettings = new SpriteAtlasPackingSettings
            {
                enableRotation = false,
                enableTightPacking = false,
                enableAlphaDilation = true,
                padding = AtlasPadding,
            };
            importer.textureSettings = new SpriteAtlasTextureSettings
            {
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
                readable = false,
            };
            importer.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = AndroidPlatform,
                overridden = true,
                format = TextureImporterFormat.ASTC_4x4,
                maxTextureSize = AtlasMaxSize,
            });
            importer.SaveAndReimport();
        }
    }
}
