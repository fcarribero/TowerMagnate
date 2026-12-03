// Font sources (all under the SIL Open Font License 1.1, license files next to the fonts):
//   ArchivoBlack-Regular.ttf, IBMPlexMono-SemiBold.ttf and their OFL.txt: google/fonts at commit
//     ea38d571f5afd617cab890d5e86377c75ced3e99 (ofl/archivoblack, ofl/ibmplexmono).
//   SpaceGrotesk-Medium.ttf, SpaceGrotesk-Bold.ttf and OFL.txt: floriankarsten/space-grotesk at tag 2.0.0
//     (commit 7220f5d04813fe83babe76d4fd23e02275021280), fonts/ttf/static. google/fonts ships Space Grotesk
//     only as a variable font.
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Makes the UI font assets from the committed TTF files. An existing font asset is kept so its GUID does not
    /// change; delete the .asset file to make it again.
    /// Run: scripts/unity/ui-setup.ps1, or Unity.exe -batchmode -nographics -projectPath apps/unity
    /// -executeMethod TowerMagnate.Client.Editor.UiSetup.Run -logFile apps/unity/Logs/ui-setup.log -quit
    /// </summary>
    public static class UiSetup
    {
        private const string FontsFolder = "Assets/TowerMagnate/Ui/Fonts";
        private const string TokensUssPath = "Assets/TowerMagnate/Ui/Resources/Uss/tokens.uss";

        /// <summary>Each face: the TTF file and the font asset name USS refers to.</summary>
        private static readonly (string Ttf, string Asset)[] Faces =
        {
            ("ArchivoBlack-Regular.ttf", "ArchivoBlack"),
            ("SpaceGrotesk-Medium.ttf", "SpaceGrotesk500"),
            ("SpaceGrotesk-Bold.ttf", "SpaceGrotesk700"),
            ("IBMPlexMono-SemiBold.ttf", "IBMPlexMono600"),
        };

        public static void Run()
        {
            ApplyImportSettings();
            CreateFontAssets();
            AssetDatabase.SaveAssets();
            // tokens.uss refers to the font assets; importing it again resolves the URLs of assets made just now.
            if (System.IO.File.Exists(TokensUssPath)) AssetDatabase.ImportAsset(TokensUssPath, ImportAssetOptions.ForceUpdate);
            Debug.Log("UiSetup: done");
        }

        /// <summary>The TTF importers keep the font data, which dynamic font assets read at runtime.</summary>
        public static void ApplyImportSettings()
        {
            foreach (var face in Faces)
            {
                var path = FontsFolder + "/" + face.Ttf;
                if (!(AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer))
                {
                    throw new System.InvalidOperationException("UiSetup: no font importer for " + path);
                }
                if (importer.includeFontData && importer.fontTextureCase == FontTextureCase.Dynamic) continue;
                importer.includeFontData = true;
                importer.fontTextureCase = FontTextureCase.Dynamic;
                importer.SaveAndReimport();
            }
        }

        /// <summary>One dynamic SDF font asset per face: sampling size 64, padding 8, atlas 1024 x 1024, multi-atlas on.</summary>
        public static void CreateFontAssets()
        {
            foreach (var face in Faces)
            {
                var path = FontsFolder + "/" + face.Asset + ".asset";
                if (AssetDatabase.LoadAssetAtPath<FontAsset>(path) != null)
                {
                    Debug.Log("UiSetup: kept " + path);
                    continue;
                }
                var ttfPath = FontsFolder + "/" + face.Ttf;
                var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
                if (font == null) throw new System.InvalidOperationException("UiSetup: cannot load " + ttfPath);

                var asset = FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (asset == null) throw new System.InvalidOperationException("UiSetup: cannot make a font asset from " + ttfPath);
                asset.name = face.Asset;
                AssetDatabase.CreateAsset(asset, path);
                var atlas = asset.atlasTextures[0];
                atlas.name = face.Asset + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, asset);
                asset.material.name = face.Asset + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);

                // Glyphs are added when a text first needs them; the committed asset starts empty and small.
                asset.ClearFontAssetData(true);
                var serialized = new SerializedObject(asset);
                var clearOnBuild = serialized.FindProperty("m_ClearDynamicDataOnBuild");
                if (clearOnBuild != null)
                {
                    clearOnBuild.boolValue = true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(asset);
                Debug.Log("UiSetup: made " + path);
            }
        }
    }
}
