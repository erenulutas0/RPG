using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Cryptforge.Editor
{
    // The name under the icon, and the icon, put into the Player settings by one command once the owner has chosen them (docs/61 section 7):
    // Tools/Set-AppIdentity.ps1 runs it, nothing else does. The package is not its business: ReleaseSettings holds that.
    public static class AppIdentity
    {
        const string Folder = "Assets/_Project/AppIcon", Source = "StoreListing/graphics";

        public static void Apply()
        {
            string name = Environment.GetEnvironmentVariable("CRYPTFORGE_APP_NAME");
            if (!string.IsNullOrWhiteSpace(name))
                PlayerSettings.productName = name.Trim();
            if (Environment.GetEnvironmentVariable("CRYPTFORGE_APP_ICON") == "on")
            {
                Directory.CreateDirectory(Folder);
                // Android 8 and later, so every phone the game runs on, cuts its own shape out of the two layers; the whole picture is for the
                // few places that still ask for a flat one.
                Put(AndroidPlatformIconKind.Adaptive, Import("adaptive-background-432.png"), Import("adaptive-foreground-432.png"));
                Texture2D whole = Import("icon-512.png");
                Put(AndroidPlatformIconKind.Round, whole);
                Put(AndroidPlatformIconKind.Legacy, whole);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"App identity: name \"{PlayerSettings.productName}\", icon {(File.Exists(Folder + "/icon-512.png") ? "set" : "Unity's own")}.");
        }

        static void Put(PlatformIconKind kind, params Texture2D[] layers)
        {
            PlatformIcon[] sizes = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            if (sizes.Length == 0)
                throw new BuildFailedException($"Unity offers no {kind} icon; is the Android module there?");
            foreach (PlatformIcon size in sizes)
                size.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, sizes);
        }

        // The layer at its sharpest size, uncompressed: Unity scales the smaller ones from it as it builds, and none goes into the game's data.
        static Texture2D Import(string picture)
        {
            string path = Folder + "/" + picture;
            File.Copy(Source + "/" + picture, path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
