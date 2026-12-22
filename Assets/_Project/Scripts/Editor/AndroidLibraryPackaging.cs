using System.IO;
using UnityEditor.Android;
using UnityEditor.Build;

namespace Cryptforge.Editor
{
    // How every Android build of the game packs its native libraries (docs/84 section 6 point 1; the owner's decision 26, docs/95).
    // Unity's own Gradle project says useLegacyPackaging true and android:extractNativeLibs "true": the libraries lie squeezed in the
    // APK and the phone unpacks them beside it at the install, so it holds them twice. Here they lie in the APK as they are, page
    // aligned, and the phone runs them from there: about 17 MB less on the phone for a bigger file to copy over. Unity's loader
    // (libmain.so, NativeLoader) asks for a library in the folder of the unpacked ones first and by its bare name after that, which the
    // system finds in the APK, from Android 6 on (the game's lowest is 8).
    //
    // Unity 6000.0 has no public setting for this and keeps its Gradle objects to itself (AndroidProjectFiles), so the generated words
    // are changed before Gradle reads them. Words that are no longer there fail the build: what is packed is read again then, not
    // guessed. Nothing in ProjectSettings/ says it either, so the built file is looked at too (Run-UnityTests.ps1, Check-Release.ps1).
    public sealed class AndroidLibraryPackaging : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        // path: the generated project's unityLibrary folder; the launcher's lies beside it.
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            const string legacy = "useLegacyPackaging true", asTheyAre = "useLegacyPackaging false";
            Say(Path.Combine(path, "build.gradle"), legacy, asTheyAre);
            Say(Path.Combine(path, "..", "launcher", "build.gradle"), legacy, asTheyAre);
            Say(Path.Combine(path, "src", "main", "AndroidManifest.xml"), "android:extractNativeLibs=\"true\"", "android:extractNativeLibs=\"false\"");
        }

        private static void Say(string file, string unitys, string ours)
        {
            string text = File.ReadAllText(file);
            if (text.Contains(unitys))
                File.WriteAllText(file, text.Replace(unitys, ours));
            // A build that found its project already generated finds these words already said.
            else if (!text.Contains(ours))
                throw new BuildFailedException($"{Path.GetFullPath(file)} does not say \"{unitys}\": this Unity packs its native libraries " +
                                               "another way. Read it and change AndroidLibraryPackaging (docs/84 section 6 point 1).");
        }
    }
}
