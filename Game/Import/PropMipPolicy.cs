// This file is included only in the embedded glTFast Editor assembly of XR1213c.
// Keep the original texture object and all of its material bindings.
using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Collections.Generic;

internal static class PropMipPolicy
{
    const string Folder = "Assets/StarQuest/GearTownR4e/";
    static readonly HashSet<string> Props = new HashSet<string>(StringComparer.Ordinal) {
        "AigcOpticalCradle", "AigcScaleLamp", "BearingHandwheelV2", "Bellows-Camera",
        "BrassOiler", "BridgeSpan", "CaneHandcart", "ClayTeaCup", "InspectionSignalFlag",
        "JammedFlywheelWedge", "OpticalGraduatedRing", "ShortFocusObjective",
        "ToolChest", "TransmissionLocatorKey"
    };

    internal static bool Select(string path)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return false;
        string stem = Path.GetFileNameWithoutExtension(path);
        return path == Folder + stem + ".glb" && Props.Contains(stem);
    }

    internal static void KeepExistingMips(string path, Texture2D texture)
    {
        string id = path + " " + texture.name;
        if (!texture.isReadable || texture.width != 4096 || texture.height != 4096 ||
            texture.mipmapCount != 13 || !(texture.name.StartsWith("NormalGL_") ||
            texture.name.StartsWith("ORM_") || texture.name.StartsWith("Color_")))
            throw new InvalidDataException("Unexpected prop texture " + id + " " + texture.width +
                "x" + texture.height + " levels=" + texture.mipmapCount + " CPU=" + texture.isReadable);

        var format = texture.format;
        var graphics = texture.graphicsFormat;
        bool srgb = texture.isDataSRGB;
        var source = texture.GetRawTextureData();
        int stride = source.Length == 89478484 ? 4 : source.Length == 67108863 ? 3 : 0;
        if (stride == 0) throw new InvalidDataException("Unexpected texture layout " + id + " " + source.Length);
        int leading = 4096 * 4096 * stride;
        var tail = new byte[source.Length - leading];
        Buffer.BlockCopy(source, leading, tail, 0, tail.Length);

        if (!texture.Reinitialize(2048,2048) || texture.mipmapCount != 12 ||
            texture.format != format || texture.graphicsFormat != graphics || texture.isDataSRGB != srgb)
            throw new InvalidDataException("Unexpected mip layout " + id);
        texture.LoadRawTextureData(tail);
        // Do not generate mips: the normal map and packed channels retain their existing data.
        texture.Apply(false,true);
        Debug.Log($"PROP MIPS {id} {format} {graphics} srgb={srgb} bytes={tail.Length}");
    }
}
