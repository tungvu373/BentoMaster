using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Bento.Editor
{
    /// <summary>
    /// Prebuild SpriteAtlas V2 manager following Unity's official SpriteAtlas V2 pattern:
    /// Enable SpritePackerMode.SpriteAtlasV2 -> Create/Save SpriteAtlasAsset -> Import -> Configure via SpriteAtlasImporter -> Verify.
    /// Excludes FoodTextures (which require WrapMode.Repeat tiling on procedural meshes).
    /// </summary>
    public sealed class BentoSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public const string GameplayAtlasPath = "Assets/Bento/Content/Atlases/Atlas_Bento_Gameplay.spriteatlasv2";
        public const string UiAtlasPath = "Assets/Bento/Content/Atlases/Atlas_Bento_UI.spriteatlasv2";
        public const string MyBentoAtlasPath = "Assets/Bento/Content/Atlases/Atlas_Bento_MyBento.spriteatlasv2";

        public void OnPreprocessBuild(BuildReport report)
        {
            BuildAndVerifyAllAtlases();
        }

        [MenuItem("Bento/Build & Verify Sprite Atlases (V2)")]
        public static string BuildAndVerifyAllAtlases()
        {
            // 1. Explicitly set & read back SpritePackerMode
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            var actualMode = EditorSettings.spritePackerMode;
            if (actualMode != SpritePackerMode.SpriteAtlasV2)
            {
                Debug.LogError($"[BentoSpriteAtlas] Expected SpriteAtlasV2, got {actualMode}");
            }

            EnsureFolder("Assets/Bento/Content/Atlases");

            // 2. Build Gameplay Atlas (Box frames/lids, VFX, TutorialPieces; exclude modal-only Dishes & Shop Previews to keep gameplay VRAM lean)
            var gpSprites = CollectSpritesInFolders(
                new[]
                {
                    "Assets/Bento/Content/Art/Box",
                    "Assets/Bento/Content/Art/VFX",
                    "Assets/Bento/Content/Art/TutorialPieces"
                },
                excludePathContains: new[] { "/Dishes/", "/Previews/" });
            BuildSingleAtlas(GameplayAtlasPath, gpSprites, allowRotation: false, tightPacking: false);

            // 3. Build UI Atlas (UI + HUD, excluding 1080x1920 Backgrounds and Boot-only logo emblem so Menu/Gameplay UI atlas stays lean)
            var uiSprites = CollectSpritesInFolders(
                new[]
                {
                    "Assets/Bento/Content/Art/UI",
                    "Assets/Bento/Content/Art/HUD"
                },
                excludePathContains: new[] { "/Backgrounds/", "ui_logo_emblem" });
            BuildSingleAtlas(UiAtlasPath, uiSprites, allowRotation: false, tightPacking: false);

            // 4. Build MyBento Atlas (Menu showcase & Decorate Studio stickers — only loaded in MenuScene)
            var myBentoSprites = CollectSpritesInFolders(new[] { "Assets/Bento/Content/Art/MyBento" });
            BuildSingleAtlas(MyBentoAtlasPath, myBentoSprites, allowRotation: false, tightPacking: false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Pack & verify runtime SpriteAtlas binding
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget, false);

            var gpAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(GameplayAtlasPath);
            var uiAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(UiAtlasPath);
            var mbAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(MyBentoAtlasPath);

            int gpCount = gpAtlas != null ? gpAtlas.spriteCount : -1;
            int uiCount = uiAtlas != null ? uiAtlas.spriteCount : -1;
            int mbCount = mbAtlas != null ? mbAtlas.spriteCount : -1;
            bool gpBind = gpAtlas != null && gpSprites.Count > 0 && gpAtlas.CanBindTo(gpSprites[0] as Sprite);
            bool uiBind = uiAtlas != null && uiSprites.Count > 0 && uiAtlas.CanBindTo(uiSprites[0] as Sprite);
            bool mbBind = mbAtlas != null && myBentoSprites.Count > 0 && mbAtlas.CanBindTo(myBentoSprites[0] as Sprite);

            string summary = $"PackerMode={actualMode} | GameplayAtlas={gpCount} (bind={gpBind}) | UiAtlas={uiCount} (bind={uiBind}) | MyBentoAtlas={mbCount} (bind={mbBind})";
            Debug.Log("[BentoSpriteAtlas] " + summary);
            return summary;
        }

        private static List<Object> CollectSpritesInFolders(string[] folders, string[] excludePathContains = null)
        {
            var result = new List<Object>();
            var existingFolders = new List<string>();
            foreach (var f in folders)
            {
                if (AssetDatabase.IsValidFolder(f)) existingFolders.Add(f);
            }
            if (existingFolders.Count == 0) return result;

            string[] guids = AssetDatabase.FindAssets("t:Sprite", existingFolders.ToArray());
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (excludePathContains != null)
                {
                    bool skip = false;
                    for (int i = 0; i < excludePathContains.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(excludePathContains[i]) && p.Contains(excludePathContains[i]))
                        {
                            skip = true;
                            break;
                        }
                    }
                    if (skip) continue;
                }
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp != null) result.Add(sp);
            }
            return result;
        }

        private static void BuildSingleAtlas(string atlasPath, List<Object> sprites, bool allowRotation, bool tightPacking)
        {
            var atlasAsset = new SpriteAtlasAsset();
            if (sprites.Count > 0)
            {
                atlasAsset.Add(sprites.ToArray());
            }

            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null) return;

            importer.includeInBuild = true;

            var packing = importer.packingSettings;
            packing.padding = 4;
            packing.enableRotation = allowRotation;
            packing.enableTightPacking = tightPacking;
            packing.enableAlphaDilation = false;
            importer.packingSettings = packing;

            var tex = importer.textureSettings;
            tex.readable = false;
            tex.generateMipMaps = false;
            tex.sRGB = true;
            tex.filterMode = FilterMode.Bilinear;
            importer.textureSettings = tex;

            // ASTC 5x5 (5.12 bpp, PSNR >44dB) preserves razor-sharp outlines while cutting VRAM by ~84% vs RGBA32
            var android = importer.GetPlatformSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.ASTC_5x5;
            android.compressionQuality = 100;
            importer.SetPlatformSettings(android);

            importer.SaveAndReimport();
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
