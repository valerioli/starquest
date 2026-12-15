using System.Linq;
using System.IO;
using System;
using UnityEditor;
using UnityEngine;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
public sealed class PropMipCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => -3100;
    public void OnPreprocessBuild(BuildReport report)
    {
        if(report.summary.platform!=BuildTarget.Android)return;
        string[] props = { "AigcOpticalCradle", "AigcScaleLamp", "BearingHandwheelV2", "Bellows-Camera",
            "BrassOiler", "BridgeSpan", "CaneHandcart", "ClayTeaCup", "InspectionSignalFlag",
            "JammedFlywheelWedge", "OpticalGraduatedRing", "ShortFocusObjective", "ToolChest", "TransmissionLocatorKey" };
        int count=0;
        foreach(var stem in props)
        {
            string name="Assets/StarQuest/GearTownR4e/"+stem+".glb";
            var tex=AssetDatabase.LoadAllAssetsAtPath(name).OfType<Texture2D>().ToArray();
            if(tex.Length!=3 || tex.Any(t=>t.width!=2048||t.height!=2048||t.mipmapCount!=12))
                throw new BuildFailedException("PROP ASSET CHECK failed "+stem+" "+string.Join(" ",tex.Select(t=>t.name+" "+t.width+"x"+t.height)));
            foreach (var t in tex)
                Debug.Log($"CHECK MIP {stem} {t.name} {t.width}x{t.height} mip={t.mipmapCount} {t.format} {t.graphicsFormat} srgb={t.isDataSRGB} readable={t.isReadable}");
            count+=tex.Length;
        }
        Debug.Log("PROP ASSET CHECK PASSED "+count);
    }
}
