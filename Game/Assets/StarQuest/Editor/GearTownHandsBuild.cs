using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static partial class GearTownScene
{
    static void StageDesktopHands(string townExport)
    {
        // Windows can build without the PICO loader installed in the review project.
        // Resolve the installed SDK from the authoring project or a local build argument.
        const string target = "Assets/StarQuest/Resources/StarQuestHands";
        string package = Option("-picoHandPackage") ??
            PackageInfo.FindForAssetPath("Packages/com.bytedance.pico.xr/package.json")?.resolvedPath;
        if (string.IsNullOrEmpty(package))
        {
            string cache = Path.GetFullPath(Path.Combine(townExport, "../../../../Game/Library/PackageCache"));
            string[] candidates = Directory.Exists(cache)
                ? Directory.GetDirectories(cache, "com.bytedance.pico.xr@*") : Array.Empty<string>();
            if (candidates.Length == 1) package = candidates[0];
        }
        if (string.IsNullOrEmpty(package))
        {
            Require(new[] { "L", "R" }.All(side => File.Exists($"{target}/Hand_{side}.fbx")),
                "Supply -picoHandPackage with an installed PICO XR package or stage both SDK hand models locally.");
            return;
        }
        Directory.CreateDirectory(target);
        foreach (var side in new[] { "L", "R" })
        {
            string src = Path.Combine(package,"Resources","Hand","Models",$"Hand_{side}.fbx");
            string dst = $"{target}/Hand_{side}.fbx";
            Require(File.Exists(src) && File.Exists(src+".meta"), $"Installed PICO hand model unavailable: {src}");
            if (!File.Exists(dst) || !File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dst)))
                File.Copy(src,dst,true);
            string guid = side == "L" ? "229bbfc7f43245fda91c1a76cef6b4de" : "a5b255ae41d746bbb0ebab9b29db6b54";
            string metadata = Regex.Replace(File.ReadAllText(src+".meta"), @"(?m)^guid: [a-fA-F0-9]{32}", "guid: "+guid);
            if (!File.Exists(dst+".meta") || File.ReadAllText(dst+".meta") != metadata)
                File.WriteAllText(dst+".meta",metadata);
            AssetDatabase.ImportAsset(dst,ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
