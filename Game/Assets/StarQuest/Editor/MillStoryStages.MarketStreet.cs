using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static partial class MillStoryStages
{
    private static readonly string[] MarketNames = { "CANAL TICKETS", "CLOCK REPAIRS", "MILL SUPPLY" };
    private static (Texture2D color, Texture2D normal)? marketWood, marketCanvas;

    private static void MarketShop(Transform city, MillMeshKit kit, TerraceLook look, Material brick,
        Vector3 centre, Vector3 face, Vector3 along, float front, float halfWidth, int storeys, int shop)
    {
        marketWood ??= MillTextures.MakeWithRelief("Market joinery grain", 256, (u, v) =>
        {
            float stripes = MillTextures.Noise(u * 2.2f, v * .22f, 32, 823);
            float pores = MillTextures.Noise(u, v, 94, 43);
            float value = .64f + .24f * stripes + .10f * pores;
            return (new Color(value, value, value), .18f * stripes + .043f * pores);
        }, 1f);
        marketCanvas ??= MillTextures.MakeWithRelief("Market woven awning", 128, (u, v) =>
        {
            float weave = Mathf.Sin(u * 201f) * Mathf.Sin(v * 201f) * .5f + .5f;
            float value = .74f + .21f * weave + .04f * MillTextures.Noise(u, v, 12, 81);
            return (new Color(value, value, value), weave * .061f);
        }, .6f);
        var (wood, woodNormal) = marketWood.Value;
        var (canvas, canvasNormal) = marketCanvas.Value;
        Color paint = look.Doors[shop switch { 0 => 2, 1 => 1, _ => 0 }].GetColor("_BaseColor");
        var enamel = TexMaterial("Market painted joinery " + shop, paint, 0, .37f, wood, woodNormal, .4f);
        var oak = TexMaterial("Market dark display oak", new Color(.28f,.16f,.095f), 0, .34f, wood, woodNormal, .75f);
        var brass = Material("Market aged brass", new Color(.48f,.29f,.12f), .68f, .5f);
        var paper = Material("Market painted dials and ticket paper", new Color(.86f,.75f,.54f), 0, .35f);
        var backing = Material("Market display linen", new Color(.24f,.18f,.11f), 0, .25f);
        var stripe = TexMaterial("Market cream sailcloth", new Color(.68f,.58f,.43f), 0, .27f, canvas, canvasNormal, .65f);
        var cloth = TexMaterial("Market rust sailcloth", new Color(.44f,.13f,.09f), 0, .24f, canvas, canvasNormal, .65f);
        foreach (var material in new[] { cloth, stripe })
        {
            material.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(material);
        }
        Vector3 At(float x, float side, float y) => centre + face * x + along * side + Vector3.up * y;
        void Piece(Material material, float x, float side, float y, float d, float w, float h) =>
            Box(kit, material, centre, face, along, x, side, y, d, w, h);

        // Leave a real recess in the first storey. The door and display back sit behind the front jambs.
        const float depth = .27f, jamb = .13f, fascia = 1.64f;
        Piece(brick, -depth*.5f, 0, (PlinthH+Storey)*.5f, 2*front-depth, 2*halfWidth, PlinthH+Storey);
        if (storeys > 1)
            Piece(brick, 0, 0, PlinthH+Storey*1.5f, 2*front, 2*halfWidth, Storey);
        foreach (float side in new[] { -1f, 1f })
        {
            float end = side*(halfWidth-jamb*.5f);
            Piece(brick, front-depth*.5f, end, .84f, depth, jamb, 1.68f);
            Piece(look.Dressing, front+.018f, end, .76f, .063f, jamb*.94f, 1.48f);
        }
        Piece(look.Dressing, front-depth*.46f, 0, .055f, depth+.045f, 2*halfWidth, .11f);
        Piece(oak, front-depth+.022f, 0, .83f, .034f, 2*halfWidth-.23f, 1.42f);
        Piece(enamel, front+.036f, 0, fascia, .072f, 2*halfWidth-.10f, .23f);
        foreach (float edge in new[] { -.119f, .119f })
            Piece(brass, front+.076f, 0, fascia+edge, .018f, 2*halfWidth-.11f, .015f);

        float door = halfWidth - .43f;
        Piece(enamel, front-depth+.059f, door, .83f, .041f, .47f, 1.42f);
        foreach (float y in new[] { .43f, 1.03f })
            Piece(oak, front-depth+.088f, door, y, .027f, .33f, .43f);
        Piece(brass, front-depth+.105f, door-.14f, .80f, .048f, .027f, .039f);

        float display = -.31f, width = Mathf.Min(.91f, halfWidth + .08f);
        float displayFront = front + .31f;
        Piece(oak, front+.029f, display, .98f, .095f, width+.08f, .86f);
        Piece(backing, displayFront-depth+.05f, display, .98f, .034f, width, .80f);
        Piece(enamel, front+.073f, display, .38f, .36f, width+.12f, .42f);
        Piece(oak, front+.122f, display, .61f, .31f, width+.15f, .074f);
        foreach (float edge in new[] { -1f, 1f })
            Piece(enamel, front+.136f, display+edge*width*.53f, .99f, .28f, .054f, .80f);
        Piece(enamel, front+.136f, display, 1.40f, .28f, width+.11f, .065f);

        if (shop == 0)
        {
            for (int i = 0; i < 6; i++)
                Piece(brass, displayFront-.055f, display + (i-2.5f)*width/6, 1.04f, .024f, .018f, .61f);
            foreach (float y in new[] { .738f, 1.304f })
                Piece(brass, displayFront-.055f, display, y, .027f, width*.91f, .018f);
            for (int i = 0; i < 3; i++)
            {
                float side = display-.22f+i*.19f;
                Piece(paper, displayFront-.12f, side, .718f, .028f, .09f, .11f);
                Piece(enamel, displayFront-.102f, side, .704f, .011f, .061f, .011f);
                Piece(enamel, displayFront-.102f, side, .728f, .011f, .056f, .006f);
            }
            Clock(display, 1.21f, .097f);
        }
        else if (shop == 1)
        {
            Clock(display-.22f, 1.08f, .136f);
            Clock(display+.16f, 1.15f, .108f);
            Clock(display+.09f, .79f, .07f);
            Piece(oak, displayFront-.13f, display, .899f, .11f, .75f, .03f);
        }
        else
        {
            for (int i = 0; i < 4; i++)
            {
                Piece(brass, displayFront-.152f, display-.27f+i*.17f, 1.08f, .031f, .028f, .29f-i*.028f);
                Piece(oak, displayFront-.136f, display-.27f+i*.17f, .96f, .047f, .04f, .084f);
            }
            Piece(brass, displayFront-.111f, display-.27f, 1.215f, .031f, .073f, .041f);
            Piece(look.Iron, displayFront-.111f, display-.27f, 1.234f, .035f, .035f, .018f);
            Piece(look.Iron, displayFront-.123f, display-.10f, 1.21f, .05f, .075f, .03f);
            Piece(oak, displayFront-.099f, display+.18f, .75f, .12f, .24f, .17f);
            Piece(brass, displayFront-.036f, display+.18f, .76f, .017f, .12f, .02f);
        }

        void Clock(float side, float y, float radius)
        {
            void Disc(Material material, float x, float r)
            {
                var vertices = new Vector3[32];
                for (int i = 0; i < vertices.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / vertices.Length;
                    vertices[i] = At(x, side+Mathf.Sin(a)*r, y+Mathf.Cos(a)*r);
                }
                kit.Polygon(material, face, vertices);
            }
            Disc(brass, displayFront-.137f, radius);
            Disc(paper, displayFront-.134f, radius*.82f);
            for (int tick = 0; tick < 12; tick++)
            {
                float angle = tick * Mathf.PI / 6f;
                Piece(look.Iron, displayFront-.129f, side+Mathf.Sin(angle)*radius*.7f,
                    y+Mathf.Cos(angle)*radius*.7f, .008f, radius*.063f, radius*.063f);
            }
            void Hand(float angle, float length, float line)
            {
                Vector3 axis = along*Mathf.Sin(angle) + Vector3.up*Mathf.Cos(angle);
                var rotation = Quaternion.LookRotation(face, axis);
                kit.OrientedBox(look.Iron, At(displayFront-.125f,side,y)+axis*length*.5f,
                    rotation, new Vector3(line,length,.008f));
            }
            Hand(side < -.3f ? -.82f : 1.98f, radius*.56f, radius*.052f);
            Hand(.28f+y, radius*.42f, radius*.069f);
        }

        if (shop != 0)
        {
            // The shallow awning sits above head height at the wall and terminates well inside the shop apron.
            float radius = halfWidth-.085f;
            for (int band = 0; band < 10; band++)
            {
                float a = Mathf.Lerp(-radius, radius, band/10f);
                float b = Mathf.Lerp(-radius, radius, (band+1)/10f);
                var material = band % 2 == 0 ? stripe : cloth;
                kit.Polygon(material, Vector3.up, At(front+.075f,a,1.96f), At(front+.075f,b,1.96f),
                    At(front+.43f,b,1.84f), At(front+.43f,a,1.84f));
                kit.Polygon(material, face, At(front+.43f,a,1.84f), At(front+.43f,b,1.84f),
                    At(front+.43f,b,1.786f), At(front+.43f,(a+b)*.5f,1.766f), At(front+.43f,a,1.786f));
            }
            Piece(brass, front+.425f, 0, 1.853f, .025f, radius*2+.05f, .025f);
        }

        var sign = new GameObject(MarketNames[shop], typeof(TextMesh));
        sign.transform.SetParent(city, true);
        sign.transform.SetPositionAndRotation(At(front+.079f,0,fascia), Quaternion.LookRotation(-face, Vector3.up));
        var type = sign.GetComponent<TextMesh>();
        type.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        type.GetComponent<MeshRenderer>().sharedMaterial = type.font.material;
        type.text = MarketNames[shop];
        type.anchor = TextAnchor.MiddleCenter;
        type.alignment = TextAlignment.Center;
        type.fontSize = 72;
        type.fontStyle = FontStyle.Bold;
        type.characterSize = .028f;
        type.color = new Color(1f,.89f,.66f);

        Piece(brass, front+.14f, display, 1.53f, .16f,.052f,.055f);
        var glass = Material("Market amber lamp glass", new Color(.79f,.49f,.23f), 0, .45f, new Color(1f,.65f,.32f));
        Piece(glass, front+.19f, display, 1.46f, .085f,.075f,.09f);
        var lamp = new GameObject(MarketNames[shop] + " practical").AddComponent<Light>();
        lamp.transform.SetParent(city, true);
        lamp.transform.position = At(front+.56f, display, 1.58f);
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.color = new Color(1f,.73f,.43f);
        lamp.range = 3.1f;
        lamp.intensity = shop == 1 ? 1.6f : 1.3f;
    }
}
