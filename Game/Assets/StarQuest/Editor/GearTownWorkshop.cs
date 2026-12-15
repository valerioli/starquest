using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class GearTownScene
{
    const string CinemaProps = "AigcUpgrade-20261207";

    static void FitWorkshopProps(Transform city, Transform lamp, string tripo)
    {
        string cinematic = Path.Combine(tripo, CinemaProps);
        var grip = Find(lamp, "ScaleLamp_GripPivot");
        var muzzle = Find(lamp, "ScaleLamp_BeamAxis");
        var forward = Vector3.ProjectOnPlane(muzzle.position - grip.position, lamp.up).normalized;
        HideVisuals(lamp);
        var lampBody = ImportVisual(lamp, cinematic, "AigcScaleLamp.glb");
        lampBody.rotation = Quaternion.LookRotation(forward, lamp.up);
        lampBody.localScale *= .286f / ModelBounds(lampBody, lampBody).size.y;
        lampBody.position += grip.position - lampBody.TransformPoint(new Vector3(0, -.28f, -.29f));
        muzzle.position = lampBody.TransformPoint(new Vector3(0, .13f, .44f));

        var bridge = Find(city, "Pivot_ServiceBridgeSpan");
        HideVisuals(bridge);
        // The earlier Tripo oak bridge has a flat walking surface. Align it to the authored seats.
        var bridgeArt = FitVisual(bridge, tripo, "BridgeSpan.glb", new Vector3(13.28f, .45f, 2.42f),
            Quaternion.Euler(0, 90, 0), new Vector3(0, -.12f, 0));
        bridgeArt.name = "Oak service span, Tripo";
        // The scanned outer plank narrows to a round nose near the east mortise. A bolted
        // side board carries the bookkeeper's foot through that gap along the entire span.
        var timber = Surface("Cradle stained walnut", new Color(.18f,.069f,.032f));
        var sideBoard = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        sideBoard.name = "Outer pedestrian plank";
        sideBoard.SetParent(bridge, false);
        sideBoard.localPosition = new Vector3(0, -.022f, .96f);
        sideBoard.localScale = new Vector3(13.20f,.104f,.46f);
        sideBoard.GetComponent<Renderer>().sharedMaterial = timber;
        Object.DestroyImmediate(sideBoard.GetComponent<Collider>());

        var dock = Find(city, "Calibration_LampDock");
        var ring = Find(city, "Pivot_GraduationRing");
        var seat = Find(city, "Stop_C");
        var towardSeat = Vector3.ProjectOnPlane(seat.position - dock.position, Vector3.up).normalized;
        dock.position += city.up * .092f;
        dock.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(-24, Vector3.up) * towardSeat);
        var lightOffset = Quaternion.Inverse(Quaternion.LookRotation(forward, lamp.up)) * (muzzle.position - grip.position);
        ring.position = dock.TransformPoint(lightOffset + Vector3.forward * .012f);
        ring.rotation = Quaternion.FromToRotation(Vector3.up, dock.forward);
        HideVisuals(ring);
        FitVisual(ring, cinematic, "OpticalGraduatedRing.glb", new Vector3(.18f, .032f, .18f),
            Quaternion.FromToRotation(Vector3.left, Vector3.up), Vector3.zero);
        var cradle = FitVisual(dock, cinematic, "AigcOpticalCradle.glb", new Vector3(.26f, .176f, .34f),
            Quaternion.identity, new Vector3(0, -.004f, .062f));
        cradle.name = "Two-post optical cradle, Tripo";

        var handwheel = Find(city, "Pivot_InspectionHandwheel");
        Vector3 intoHands = Find(city, "Stop_B").position - handwheel.position;
        float sideOfWheel = Mathf.Sign(Vector3.Dot(handwheel.right, intoHands));
        HideVisuals(handwheel);
        FitVisual(handwheel, cinematic, "BearingHandwheelV2.glb", new Vector3(.104f,.356f,.356f),
            Quaternion.Euler(0, sideOfWheel > 0 ? 180 : 0, 0), Vector3.right * (sideOfWheel * .019f));

        var exteriorFlag = Find(city, "Pivot_ExteriorInspectionFlag");
        Bounds pennant = ModelBounds(exteriorFlag, exteriorFlag);
        HideVisuals(exteriorFlag);
        FitVisual(exteriorFlag, cinematic, "InspectionSignalFlag.glb", pennant.size,
            Quaternion.Euler(0, pennant.size.x > pennant.size.z ? 90 : 0, 0), pennant.center);

        var key = Find(city, "Pivot_LocatorKey");
        HideVisuals(key);
        FitVisual(key, cinematic, "TransmissionLocatorKey.glb", new Vector3(.026f, .13f, .098f),
            Quaternion.identity, new Vector3(0, .026f, 0));
        var metal = Surface("Keeper rails, dark iron", new Color(.086f,.114f,.125f));
        metal.SetFloat("_Metallic", .63f);
        metal.SetFloat("_Smoothness", .53f);
        var keyseat = new GameObject("Fixed keeper guide").transform;
        keyseat.SetParent(key.parent, false);
        keyseat.SetPositionAndRotation(key.position, key.rotation);
        float intoMill = Mathf.Sign(Vector3.Dot(city.right, Find(city, "Pivot_ExternalDriveSeat").position - key.position));
        for (int side = -1; side <= 1; side += 2)
            Box(keyseat, "Machined groove side", new Vector3(intoMill * .048f, -.028f, side * .024f),
                new Vector3(.192f,.017f,.011f), metal);

        var wedge = Find(city, "Pivot_JamWedge");
        var wedgeSize = ModelBounds(wedge, wedge).size;
        HideVisuals(wedge);
        FitVisual(wedge, cinematic, "JammedFlywheelWedge.glb", wedgeSize,
            Quaternion.Euler(0, 90, 0), Vector3.zero);
        var objective = Find(city, "Pivot_ShortFocusObjectiveLens");
        HideVisuals(objective);
        FitVisual(objective, cinematic, "ShortFocusObjective.glb", new Vector3(.131f,.131f,.066f),
            Quaternion.FromToRotation(Vector3.left, Vector3.forward), Vector3.zero);

        var cameraTable = Find(city, "Negative_ComparisonTable");
        var tabletop = ModelBounds(cameraTable, cameraTable);
        const float cameraHeight = .29f;
        FitVisual(cameraTable, Path.Combine(tripo, "InteractionProps"), "Bellows-Camera.glb",
            new Vector3(.23f, cameraHeight, .25f), Quaternion.Euler(0, 45, 0),
            new Vector3(.29f, tabletop.max.y + cameraHeight * .5f, .17f));
        Debug.Log("STARQUEST TRIPO PROPS PASS: lamp, bridge, optical cradle and ring, handwheel, flag, keeper, wedge, objective, camera.");
    }

    static Transform BuildBridgeCradle()
    {
        var rack = new GameObject("Spare bridge cradle").transform;
        var oak = Surface("Cradle stained walnut", new Color(.18f,.069f,.032f));
        var brass = Surface("Cradle brass corners", new Color(.48f,.255f,.084f));
        brass.SetFloat("_Metallic", .72f);
        brass.SetFloat("_Smoothness", .55f);
        Box(rack, "Walnut tray", new Vector3(0,.007f,0), new Vector3(.202f,.014f,.082f), oak);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(rack, "Riser leg", new Vector3(side*.073f,.063f,0), new Vector3(.035f,.098f,.063f), oak);
            Box(rack, "Oak span rest", new Vector3(side*.073f,.118f,0), new Vector3(.042f,.018f,.07f), oak);
            for (int edge = -1; edge <= 1; edge += 2)
                Box(rack, "Brass corner plate", new Vector3(side*.093f,.013f,edge*.031f), new Vector3(.014f,.004f,.015f), brass);
        }
        rack.gameObject.SetActive(false);
        return rack;
    }

    static Transform BuildTabletopRoom(Transform city, string tripo)
    {
        var room = new GameObject("Tabletop workshop bay").transform;
        var wallMaterial = Surface("Workshop brick masonry", new Color(.61f,.51f,.43f));
        CopyRoomMasonry(city,wallMaterial,new Vector2(4.2f,3.1f));
        Box(room, "Courtyard parapet", new Vector3(0,-.12f,1.4f), new Vector3(4.6f,.97f,.21f), wallMaterial);
        var oak = Surface("Workshop shelving walnut", new Color(.12f,.056f,.03f));
        BuildRoomSurround(room,wallMaterial,oak);
        for (int side = -1; side <= 1; side += 2)
            Box(room, "Shelf upright", new Vector3(1.38f+side*.59f,.58f,1.22f), new Vector3(.07f,1.49f,.25f), oak);
        foreach (float y in new[] { -.08f, .38f, .82f, 1.25f })
            Box(room, "Wood shelf", new Vector3(1.38f,y,1.22f), new Vector3(1.25f,.045f,.28f), oak);
        FitVisual(room, Path.Combine(tripo,"WorkshopProps"), "ToolChest.glb", new Vector3(.29f,.20f,.18f),
            Quaternion.Euler(0,-18,0), new Vector3(1.06f,.50f,1.16f));
        FitVisual(room, Path.Combine(tripo,"WorkshopProps"), "BrassOiler.glb", new Vector3(.115f,.22f,.12f),
            Quaternion.Euler(0,28,0), new Vector3(1.71f,.51f,1.15f));
        var warm = new GameObject("Amber workbench lamp", typeof(Light)).GetComponent<Light>();
        warm.transform.SetParent(room, false);
        warm.transform.localPosition = new Vector3(-.85f,.68f,.36f);
        warm.type = LightType.Point;
        warm.range = 3.6f;
        warm.intensity = 3.1f;
        warm.color = new Color(1f,.61f,.33f);
        return room;
    }

    static void CopyRoomMasonry(Transform city, Material wallMaterial, Vector2 tiling)
    {
        var roomBrick = city.GetComponentsInChildren<MeshRenderer>(true).SelectMany(item => item.sharedMaterials)
            .FirstOrDefault(material => material != null && material.name.Contains("Brick", StringComparison.OrdinalIgnoreCase));
        if (roomBrick != null)
        {
            var baseMap = roomBrick.GetTexturePropertyNames().FirstOrDefault(p =>
                p.Contains("BaseColor", StringComparison.OrdinalIgnoreCase) || p is "_BaseMap" or "_MainTex");
            if (baseMap != null && roomBrick.GetTexture(baseMap) != null)
                wallMaterial.SetTexture("_BaseMap", roomBrick.GetTexture(baseMap));
            var normal = roomBrick.GetTexturePropertyNames().FirstOrDefault(p => p.Contains("Normal", StringComparison.OrdinalIgnoreCase));
            if (normal != null && roomBrick.GetTexture(normal) != null)
            {
                wallMaterial.SetTexture("_BumpMap", roomBrick.GetTexture(normal));
                wallMaterial.SetFloat("_BumpScale", .55f);
                wallMaterial.EnableKeyword("_NORMALMAP");
            }
        }
        wallMaterial.SetTextureScale("_BaseMap", tiling);
        wallMaterial.SetFloat("_Smoothness", .1f);
        EditorUtility.SetDirty(wallMaterial);
    }

    static void BuildStreetChildren(Transform city, string tripo)
    {
        var paths = city.GetComponentsInChildren<Transform>(true).Where(p => p.name.StartsWith("StreetRoute_", StringComparison.Ordinal))
            .GroupBy(p => p.name[..14]).OrderBy(path => path.Key)
            .Select(path => new MillStreetLife.Route { points = path.OrderBy(p => p.name)
                .Select(p => city.InverseTransformPoint(p.position)).ToArray(), loop = false })
            .Where(path => path.points.Length >= 2).ToArray();
        Require(paths.Length >= 2, "R4e needs at least two authored, ground-level pedestrian paths.");
        var street = new GameObject("Children on the borough streets").transform;
        street.SetParent(city, false);
        const string childFile = "VictorianChild-WalkIdle.glb";
        Import(Path.Combine(tripo, CinemaProps), childFile);
        var walkers = new List<MillStreetLife.Walker>();
        var random = new System.Random(271);
        for (int i = 0; i < paths.Length; i++)
        {
            for (int variant = 0; variant < 2; variant++)
            {
                var body = new GameObject("Sidewalk pedestrian").transform;
                body.SetParent(street, false);
                var figure = new GameObject("Tripo skinned figure").transform;
                figure.SetParent(body, false);
                var rig = variant == 0
                    ? MillStoryStages.RigActor(figure, "VictorianChild", 1.14f, random, assetPath: Root + "/" + childFile)
                    : MillStoryStages.RigActor(figure, "BasinAdmiral", 1.05f, random);
                Require(rig != null, "Missing the grounded Tripo child walking rig.");
                walkers.Add(new MillStreetLife.Walker
                {
                    body = body, figure = figure, rig = rig, route = i, distance = 1f + 1.6f * variant,
                    speed = .64f + .08f * variant, reverse = variant > 0, pauseChance = .12f,
                    side = variant == 0 ? -.11f : .13f, phase = (float)random.NextDouble()
                });
            }
        }
        var life = street.gameObject.AddComponent<MillStreetLife>();
        life.Configure(null, paths, walkers.ToArray(), Array.Empty<MillStreetLife.Vehicle>(), new Rect(), Vector3.zero);
        life.Settle();
        Debug.Log($"STARQUEST STREET LIFE PASS: {life.Walkers} grounded Tripo rigs on {paths.Length} walkable routes.");
    }

    static void HideVisuals(Transform part)
    {
        foreach (var renderer in part.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
    }

    static Transform ImportVisual(Transform parent, string exports, string file) =>
        Object.Instantiate(Import(exports, file), parent, false).transform;

    static Transform FitVisual(Transform parent, string exports, string file, Vector3 size, Quaternion rotation, Vector3 center)
    {
        var mount = new GameObject(Path.GetFileNameWithoutExtension(file)).transform;
        mount.SetParent(parent, false);
        var art = ImportVisual(mount, exports, file);
        art.localRotation = rotation;
        Bounds bounds = ModelBounds(mount, art);
        Require(bounds.size.x > .0001f && bounds.size.y > .0001f && bounds.size.z > .0001f,
            "Empty workshop mesh: " + file);
        mount.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
        mount.localPosition = center - Vector3.Scale(bounds.center, mount.localScale);
        return mount;
    }

    static Bounds ModelBounds(Transform local, Transform art)
    {
        var result = new Bounds();
        bool first = true;
        foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
        {
            Matrix4x4 matrix = local.worldToLocalMatrix * renderer.localToWorldMatrix;
            Bounds b = renderer.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                else result.Encapsulate(point);
            }
        }
        return result;
    }

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(box.GetComponent<Collider>());
        return box;
    }
}
