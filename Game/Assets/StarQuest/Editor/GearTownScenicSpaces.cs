using StarQuest;
using UnityEditor;
using UnityEngine;

public static partial class GearTownScene
{
    static void BuildRoomSurround(Transform room, Material brick, Material oak)
    {
        var iron = Surface("Workshop · painted cast iron",new Color(.078f,.127f,.131f));
        var bronze = Surface("Workshop · warm trim",new Color(.48f,.27f,.10f));
        var lit = Surface("Workshop · opal globe",new Color(1f,.78f,.46f),unlit:true);
        Box(room,"Rear brick envelope",new Vector3(0,.75f,-2.2f),new Vector3(4.65f,2.7f,.18f),brick);
        Box(room,"Right brick envelope",new Vector3(2.31f,.75f,-.36f),new Vector3(.19f,2.7f,3.63f),brick);
        Box(room,"Left wall below the viewing aperture",new Vector3(-2.31f,-.235f,-.37f),new Vector3(.31f,.76f,3.63f),brick);
        Box(room,"Left wall above the viewing aperture",new Vector3(-2.31f,1.565f,-.37f),new Vector3(.31f,1.07f,3.63f),brick);
        Box(room,"Left window rear reveal",new Vector3(-2.31f,.59f,-1.63f),new Vector3(.31f,1.04f,1.10f),brick);
        Box(room,"Left window front reveal",new Vector3(-2.31f,.59f,1.045f),new Vector3(.31f,1.04f,.70f),brick);
        Box(room,"Hardwood subfloor",new Vector3(0,-.65f,-.40f),new Vector3(4.65f,.12f,3.68f),oak);
        for (int i=0;i<18;i++)
            Box(room,"Oiled floorboard",new Vector3(-2.23f+i*.264f,-.574f,-.40f),new Vector3(.262f,.034f,3.65f),oak);
        Box(room,"Rear work surface",new Vector3(-.54f,-.002f,-1.96f),new Vector3(2.28f,.064f,.52f),oak);
        Box(room,"Rear tool wall",new Vector3(-.61f,.46f,-2.070f),new Vector3(2.14f,.77f,.026f),iron);
        for(int i=0;i<6;i++)
        {
            float x=-1.47f+i*.34f;
            Box(room,"Hanging forged tool",new Vector3(x,.38f+(i%3)*.07f,-2.02f),new Vector3(.047f,.31f,.037f),bronze);
            Solid(room,PrimitiveType.Cylinder,"Spanner collar",new Vector3(x,.61f+(i%3)*.07f,-2.01f),
                new Vector3(.123f,.029f,.123f),iron).localRotation = Quaternion.Euler(90,0,0);
        }
        Box(room,"Right drawer cupboard",new Vector3(1.80f,-.158f,-1.67f),new Vector3(.62f,.78f,.82f),oak);
        for(int i=0;i<4;i++)
            Box(room,"Cupboard drawer pull",new Vector3(1.80f,-.406f+i*.16f,-1.244f),new Vector3(.17f,.035f,.034f),bronze);
        for(int i=0;i<2;i++)
        {
            var fixture=new Vector3(-.81f+i*1.62f,1.40f,-1.91f);
            Box(room,"Wall lantern bracket",fixture+new Vector3(0,.13f,-.10f),new Vector3(.045f,.054f,.29f),iron);
            Solid(room,PrimitiveType.Cylinder,"Dome lamp metal cap",fixture+Vector3.up*.107f,new Vector3(.19f,.071f,.19f),bronze);
            Solid(room,PrimitiveType.Sphere,"Dome lamp opal",fixture,new Vector3(.165f,.123f,.165f),lit);
        }
        Box(room,"Deep viewing aperture sill",new Vector3(-2.30f,.144f,-.20f),new Vector3(.48f,.079f,1.83f),bronze);
        var recess = new GameObject("Brass projection window").transform;
        recess.SetParent(room,false);
        recess.SetLocalPositionAndRotation(new Vector3(-2.487f,.615f,-.21f),Quaternion.Euler(0,-90,0));
        CreateInset(recess, "Workshop inset glass",new Vector2(1.55f,.872f),bronze);
    }

    static Renderer CreateInset(Transform recess, string name, Vector2 size, Material trim)
    {
        var material = Surface(name + " material",new Color(.046f,.071f,.079f),unlit:true);
        material.color = new Color(.046f,.071f,.079f);
        UnityEditor.EditorUtility.SetDirty(material);
        // Unity's Quad faces -Z. The frame sits in front of the film; the reveal blocks oblique sight lines.
        var screen = Solid(recess,PrimitiveType.Quad,name,new Vector3(0,0,.015f),new Vector3(size.x,size.y,1),material);
        for(int side=-1;side<=1;side+=2)
        {
            Box(recess,"Recessed vertical brass return",new Vector3(side*(size.x*.5f+.025f),0,-.11f),
                new Vector3(.064f,size.y+.13f,.25f),trim);
            Box(recess,"Recessed horizontal brass return",new Vector3(0,side*(size.y*.5f+.025f),-.11f),
                new Vector3(size.x+.12f,.064f,.25f),trim);
        }
        return screen.GetComponent<Renderer>();
    }

    static void BuildScenicStations(Transform town, Transform room, GearTownCampaign campaign)
    {
        var brass = Surface("Station architecture · yellow brass",new Color(.45f,.258f,.12f));
        var iron = Surface("Station architecture · blued steel",new Color(.077f,.133f,.156f));
        var wood = Surface("Station architecture · gallery wood",new Color(.20f,.103f,.065f));

        Transform FrameAt(string station, string name, Vector3 offset)
        {
            var stop=Find(town,"Stop_"+station);
            var direction=Vector3.ProjectOnPlane(Find(town,"LookTarget_"+station).position-stop.position,Vector3.up);
            var frame=new GameObject(name).transform;
            frame.SetParent(town,false);
            frame.SetPositionAndRotation(stop.position,Quaternion.LookRotation(direction));
            frame.position=frame.TransformPoint(offset);
            return frame;
        }

        var gallery=FrameAt("B","West transmission · escape gallery sightline",new Vector3(-1.02f,0,1.72f));
        for(int i=0;i<3;i++)
        {
            float z=i*.38f;
            Box(gallery,"Open guard pillar",new Vector3(0,.89f,z),new Vector3(.084f,1.78f,.091f),iron);
            Box(gallery,"Guard bearing socket",new Vector3(0,.49f,z),new Vector3(.142f,.126f,.106f),brass);
        }
        Box(gallery,"Sight rail · opening above the gears",new Vector3(0,.72f,.38f),new Vector3(.075f,.063f,.87f),brass);

        var optics=FrameAt("C","Optics · staggered calibration alcove",new Vector3(.86f,0,1.48f));
        Box(optics,"Alcove ear · off-axis",new Vector3(.41f,1.06f,0),new Vector3(.65f,2.12f,.20f),wood);
        Box(optics,"Recessed optical shelf",new Vector3(.41f,1.51f,-.17f),new Vector3(.68f,.062f,.38f),iron);
        for(int i=0;i<3;i++)
        {
            var lens=Solid(optics,PrimitiveType.Cylinder,"Demonstration lens cell",
                new Vector3(.20f+i*.19f,1.68f+i*.06f,-.16f),new Vector3(.146f+i*.027f,.034f,.146f+i*.027f),brass);
            lens.localRotation=Quaternion.Euler(90,0,0);
        }

        var photo=FrameAt("D","North market · photographer's viewing hatch",new Vector3(-1.16f,1.46f,2.22f));
        Box(photo,"Developing alcove lower masonry",new Vector3(0,-.98f,.12f),new Vector3(1.98f,.96f,.29f),wood);
        Box(photo,"Developing alcove left wall",new Vector3(-.92f,-.12f,.04f),new Vector3(.32f,2.43f,.47f),iron);
        Box(photo,"Developing alcove right wall",new Vector3(.92f,-.12f,.04f),new Vector3(.32f,2.43f,.47f),iron);
        Box(photo,"Developing alcove lintel",new Vector3(0,.54f,.05f),new Vector3(1.99f,.15f,.45f),wood);
        CreateInset(photo,"Photographer exposure glass",new Vector2(1.41f,.793f),brass);
        var night=PanoramicSky("DikhololoNight",.78f);
        var space=PanoramicSky("DeepStarMap",1f);
        RenderSettings.skybox=night;
        campaign.ConfigureScenicPresentation(night,space);
    }

    static Material PanoramicSky(string asset, float exposure)
    {
        string path="Assets/StarQuest/Sky/"+asset+".jpg";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        Require(importer != null,"Missing 8K sky photograph or atlas: "+path);
        importer.maxTextureSize=8192;
        importer.wrapModeU=TextureWrapMode.Repeat;
        importer.wrapModeV=TextureWrapMode.Clamp;
        importer.mipmapEnabled=true;
        importer.isReadable=false;
        var android=importer.GetPlatformTextureSettings("Android");
        android.overridden=true;
        android.maxTextureSize=8192;
        android.format=TextureImporterFormat.ASTC_6x6;
        importer.SetPlatformTextureSettings(android);
        if(AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Require(texture.width==8192 && texture.height==4096,"Unexpected sky import dimensions: "+asset);
        string matPath=Root+"/"+asset+"Sky.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat==null)
        {
            mat=new Material(Shader.Find("Skybox/Panoramic"));
            AssetDatabase.CreateAsset(mat,matPath);
        }
        mat.SetTexture("_MainTex",texture);
        mat.SetFloat("_Exposure",exposure);
        mat.SetFloat("_Mapping",1f);
        EditorUtility.SetDirty(mat);
        Debug.Log($"STARQUEST SKY {asset}: {texture.width}x{texture.height}, Android {android.format} / {android.maxTextureSize}.");
        return mat;
    }
}
