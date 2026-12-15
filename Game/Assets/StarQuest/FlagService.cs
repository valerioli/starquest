using UnityEngine;
using static UnityEngine.Mathf;
using static StarQuest.Finishes;

namespace StarQuest {
 public sealed partial class GearTownCampaign {
    Transform serviceBail,serviceTray,serviceSignal;

    Vector3 traySeat;
    const float OffsetHeel=10.8f;

    // All dimensions are actual desktop millimetres, measured from the existing
    // vertical hinge. The operating rod, blade and tray retain the game's pivots.
    void ServiceStation(Beat beat){

        Quiet(hatch); Quiet(wedge); Quiet(wedgeTray); Quiet(exteriorFlag);
        var box=Stock(hatch.parent,hatch.position,BenchFacing,"Service / port and feed case");
        Plinth(box);
        Bracing(box);
        LiftTray(box);
        box.Bake();
        var jaw=Stock(hatch.parent,hatch.position-BenchFacing*X*(OffsetHeel*.001f),BenchFacing,"Service / wedge seat");
        BladeSocket(jaw);
        jaw.Bake();

        // Derive the cover from the original hatch angle on every station change.
        // Its rolled flange rides OVER the aperture instead of through a solid block.
        var face=hatch.rotation*Quaternion.Inverse(city.rotation)*BenchFacing;
        var lid=Stock(hatch,hatch.position,face,"Service / side-swing shutter");
        Vector3 lever=lid.Point(hatchPull.position);
        lid.Plate(V(0,-1.95f,-12),V(20,3.2f,26),Old,3.4f);
        lid.Plate(V(0,-.26f,-12),V(19.3f,.74f,25),Brass,3.1f);
        lid.Plate(V(0,.15f,-12),V(17.1f,.72f,22.5f),Sea,2.4f);
        for(int i=-2;i<=2;i++){
            float z=-12+i*2.5f;
            lid.Plate(V(0,.51f,z),V(12.2f,.69f,1.65f),Dark,.7f);
            lid.Plate(V(0,.82f,z-.4f),V(12,.42f,.68f),Jade,.34f);
        }
        for(int i=-1;i<=1;i+=2) for(int j=0;j<2;j++) lid.Pin(V(i*7,.55f,-3.3f-j*17.4f),U,.87f);
        lid.Tube(V(0,-3.6f,0),U*1.5f,4.4f,Brass,28);
        lid.Tube(O,U*2.25f,3.2f,Old,28);
        lid.Pin(U*2.25f,U,2.23f,Gold);
        lid.Plate(V(lever.x,-1,-24),V(6,3,10.8f),Brass,2.4f);
        lid.Tube(lever-U*10,lever-U*6.7f,2.7f,Old,18);
        lid.Bake();
        // A journal allows the transverse roller to stay horizontal to the hand.
        // Two cheeks support the ends, leaving the pinch clear at the centre.
        var handle=Stock(hatch,hatchPull.position,BenchFacing,"Service / floating-bearing pull");
        serviceBail=handle.root;
        handle.Tube(-U*7,-U*5.8f,2.35f,Brass,16);
        handle.Plate(-U*5.72f,V(14.5f,1.4f,3),Brass,1.35f);
        foreach(int sign in new[]{-1,1}){
            Vector3 axle=X*(sign*6.3f);
            handle.Tube(axle-U*5.94f,axle,1.2f,Old,12);
            handle.Band(axle,X,3.05f,1.6f,1.6f,Gold,20);
        }
        Batten(handle,O,X,9.2f,3.0f,Red);
        handle.Bake();
        Tongue();
        var flagPlate=Stock(hatch.parent,hatch.position,BenchFacing,"Service / inspection pennant");
        serviceSignal=flagPlate.root;
        flagPlate.Plate(V(39.6f,27,1.1f),V(12,7.5f,.91f),Red,.54f);
        flagPlate.Plate(V(39.6f,29.72f,.55f),V(11.1f,.42f,.28f),Gold,.1f);
        flagPlate.Plate(V(39.6f,24.28f,.55f),V(11.1f,.42f,.28f),Gold,.1f);
        for(int i=0;i<2;i++)flagPlate.Band(V(33.35f,24.6f+i*4.8f,1.1f),U,1.42f,.9f,1.6f,Brass,14);
        flagPlate.Bake();
    }

    static void Plinth(Work g){
        // Below the swing path: cast frame, gasket, genuine recess and the pawl.
        g.Plate(V(5,-22.8f,-4),V(68,7,55),Iron,4);
        g.Plate(V(5,-19.3f,-4),V(65,1,52),Brass,3);
        g.Plate(V(0,-17,-13),V(24,3.8f,29),Ink,2);
        g.Plate(V(0,-15,-13),V(23,2.1f,27),Dark,2);
        foreach(int i in new[]{-1,1}){
            g.Plate(V(i*10.25f,-11.45f,-13),V(3.9f,14.4f,28),Sea,1.1f);
            g.Plate(V(i*9.8f,-4.23f,-13),V(3.6f,.92f,28),Brass,1);
            int k=i>0?0:-26;
            g.Plate(V(0,-11.45f,k),V(17,14.4f,3),Sea,.84f);
            g.Plate(V(0,-4.23f,k),V(16.2f,.92f,3),Brass,.84f);
        }
        g.Tube(-U*11,U*-3.5f,2.9f,Old);
        var centre=V(0,-10,-13);
        g.Tube(centre-U*4.4f,centre+U*1.6f,6.4f,Old,24);
        g.Band(centre+U*1.8f,U,5.9f,4.8f,1.2f,Brass,26);
        for(int k=0;k<12;k++){
            var q=Q(k*30);
            g.Plate(centre+q*X*6.75f,V(1.96f,3.35f,1.75f),Brass,.34f,q);
        }
        g.Pin(centre+U*2,U,2.8f);
        // The inspection flag has a visible flagstaff on the far side of the box.
        g.Plate(V(24,-4.5f,5),V(23,28,26),Sea,3);
        g.Plate(V(24,9.6f,5),V(25,2.8f,28),Old,3.7f);
        g.Plate(V(24,11,5),V(24.4f,1.2f,27.4f),Brass,3);
        g.Plate(V(24,11.65f,5),V(21.5f,1,24.5f),Sea,2);
        for(int i=-2;i<=2;i++)g.Plate(V(22+i*3.1f,12.1f,6),V(1.5f,.7f,15),Ink,.7f);
        var tube=V(33.35f,11.6f,1.1f);
        g.Tube(tube,tube+U*3.4f,2,Old);
        g.Tube(tube,tube+U*20.5f,.85f,Brass,14);
        g.Tube(tube+U*20,tube+U*22,1.41f,Gold,16,1.61f);
        for(int sign=-1;sign<=1;sign+=2) {
            g.Tube(V(24+8.4f*sign,-18,-6),V(24+8.4f*sign,9,-6),1.8f,Brass,12);
            g.Pin(V(24+8.4f*sign,12.1f,14.6f),U,1.1f);
            g.Tube(V(24+6.4f*sign,-18,-11),V(24+6.4f*sign,-1,-11),1.5f,Copper,12);
            g.Tube(V(24+6.4f*sign,-2,-11),V(24+6.4f*sign,-2,-7.6f),1.58f,Old,12);
        }
        Vector3 dial=V(24,0,-8.2f);
        g.Tube(dial+F,dial-F,5.25f,Old,26);
        g.Tube(dial-F,dial-F*1.7f,4.71f,Paper,28);
        g.Band(dial-F*1.7f,F,5.45f,4.4f,1.04f,Brass,32);
        g.Rule(dial-F*1.82f,F,U,4,.18f,30,Ink,5);
        g.Tube(dial-F*2,dial-F*2+V(1.91f,2.36f,0),.29f,Red,7);
        g.Pin(dial-F*2,-F,.78f,Iron);
    }

    static void BladeSocket(Work g){
        g.Plate(V(-39,-22.8f,-10),V(45,7,25),Iron,2.1f);
        g.Plate(V(-39,-18.96f,-10),V(42,1.1f,24),Brass,1.8f);
        g.Plate(V(-49,-3.5f,-15.3f),V(21,30.6f,14),Sea,2);
        g.Plate(V(-49,11.65f,-15.4f),V(22,1.43f,15.2f),Old,2);
        g.Plate(V(-49,12.47f,-15.4f),V(21.4f,.46f,15),Brass,.7f);
        foreach(int i in new[]{-1,1}){
            var p=V(-49+i*8.5f,-19,-21);
            g.Tube(p,p+U*30.7f,1.55f,Old,12);
            g.Pin(V(-49+i*8.7f,12.65f,-21.63f),U,.71f,Iron);
        }
        for(int i=-1;i<=1;i++)g.Plate(V(-49,-2+i*4,-22.19f),V(10,2,.78f),Ink,.29f);
        g.Plate(V(-54,14.4f,-15),V(2.2f,4.7f,12),Brass,.8f);
    }

    void Bracing(Work g){
        var site=Node(city,"Site_Quays_And_Ground").GetComponent<Renderer>();
        float y=(site.bounds.max.y-hatch.position.y)*1000;
        if(y> -45 || y< -350)return;
        var a=V(-26,-25.5f,1);var b=V(29,-25.5f,1);
        foreach(var p in new[]{a,b}){
            Vector3 bottom=V(p.x,y,p.z);
            g.Tube(bottom,p,3.12f,Iron,8,3.72f);
            g.Plate(p-U*1.3f,V(12,4.1f,18),Old,1.4f);
            g.Plate(bottom+U*2.2f,V(13,5,14),Iron,1.45f);
            g.Tube(bottom+U*4,bottom+U*8,4.4f,Brass,8);
            g.Tube(p-U*6,p-U*3,4.25f,Brass,8);
        }
        g.Tube(a-U*17,b-U*17,1.7f,Old,10);
        g.Tube(a-U*17,a+X*21,1.35f,Iron,10);
        g.Tube(b-U*17,b-X*21,1.35f,Iron,10);
    }

    void LiftTray(Work g){
        // Catch tray, anchored to the same plinth. The runner extends after the
        // tapered end has cleared the ledge and seats against the brass end stop.
        traySeat=wedgeTray.position+(wedgePull.position-wedge.position)-BenchFacing*X*(OffsetHeel*.001f);
        var at=g.Point(traySeat);
        Vector3 root=at+V(-34,-23,6);
        var foot=V(-57-OffsetHeel,-22,-15);
        var corner=V(root.x,-22,root.z);
        g.Tube(foot,corner,2.8f,Iron,12);
        g.Tube(corner,root,2.6f,Sea,16);
        g.Tube(foot,root-U*11,1.75f,Brass,12);
        g.Tube(root-U*6,root+U*2,3.3f,Old,16);
        g.Tube(root-X*6,root+X*12,2.45f,Iron,12);
        var tray=Stock(wedgeTray,traySeat,BenchFacing,"Service / sliding catch saddle");
        serviceTray=tray.root;
        tray.Tube(V(-29,-23,6),V(-8,-23,6),1.81f,Brass,14);
        tray.Plate(V(-11,-20.5f,6.5f),V(30,4,16.8f),Oak,1.9f);
        tray.Plate(V(-11,-18.68f,6.5f),V(29.7f,1,16.6f),Old,1.7f);
        tray.Plate(V(-11,-17.65f,6.5f),V(28.6f,1.3f,15.5f),Sea,1.35f);
        tray.Plate(V(-24.5f,-16,6.5f),V(2.8f,4.5f,16),Brass,1.1f);
        tray.Plate(V(-11,-16.46f,-.43f),V(28,2.2f,1.5f),Brass,.6f);
        foreach(int i in new[]{-1,1})tray.Pin(V(-24.5f,-13.74f,6.5f+i*5),U,.76f,Iron);
        tray.Bake();
    }

    void Tongue(){
        // Taper continuous rolled stock into a 2.1 to 11.2 mm shoe. Keep the
        // bottom plane exact so it lies on both cleats and on the catch saddle.
        var origin=wedgePull.position-BenchFacing*X*(OffsetHeel*.001f);
        var blade=Stock(wedge,origin,BenchFacing,"Brake / tapered bronze shoe");
        blade.Plate(V(-10,-11.4f,7.2f),V(25,11.2f,10.8f),Copper,1.35f);
        blade.Bake(shapeAfter:true);
        var m=blade.root.GetComponent<MeshFilter>().sharedMesh;
        var vertices=m.vertices;
        var normals=m.normals;
        for(int i=0;i<vertices.Length;i++){
            var v=vertices[i];
            float u=(v.x+22.5f)/25f,height=(v.y+17)/11.2f;
            float depth=2.1f+9.1f*u;
            v.y=-17+depth*height;
            vertices[i]=v;
            Vector3 n=normals[i];
            n.y*=11.2f/depth;
            n.x-=n.y*(9.1f/25f)*height;
            normals[i]=n.normalized;
        }
        m.vertices=vertices; m.normals=normals;m.RecalculateBounds();
        m.UploadMeshData(true);
        var grip=Stock(wedge,origin,BenchFacing,"Brake / walnut thumb cleat");
        var slope=Quaternion.AngleAxis(20f,F);
        grip.Plate(V(-10,-10.25f,7.2f),V(25.65f,.51f,9.9f),Brass,.35f,slope);
        grip.Plate(V(-10,-10.01f,7.2f),V(22.5f,.28f,8.6f),Oak,.4f,slope);
        grip.Plate(V(-10,-16.49f,1.76f),V(23.6f,.81f,.73f),Brass,.2f);
        for(int i=0;i<3;i++)grip.Pin(V(-15+i*7.2f,-14.28f+i*.62f,1.61f),-F,.77f,Gold);
        grip.Plate(V(-2,-6.88f,6.8f),V(6.3f,1.5f,8),Old,.75f,slope);
        var lug=V(OffsetHeel,-4.44f,2);
        grip.Plate(lug,V(13.8f,1.7f,3.8f),Old,1.2f);
        for(int i=-1;i<=1;i+=2){
            var foot=V(-2+i*2.1f,-6.9f+i*.75f,5.1f);
            var hook=lug+X*(i*5);
            grip.Tube(foot,hook,1.20f,Brass,14,1.52f);
            grip.Tube(hook,X*(OffsetHeel+i*5),1.22f,Brass,14);
            grip.Pin(hook-F*1.86f,-F,.68f,Gold);
        }
        Batten(grip,X*OffsetHeel,X,8.2f,3.35f,Oak);
        grip.Bake();
    }

    void RefreshBrake(){
        if(!serviceBail || !serviceBail.gameObject.activeInHierarchy) return;
        serviceBail.rotation=BenchFacing;
        float seated=wedgeParked||current==Beat.EnterC ? 1 : held==wedge ? Clamp01(refit) : 0;
        serviceTray.position=traySeat-BenchFacing*X*(.014f*(1-SmoothStep(0,1,InverseLerp(.57f,.91f,seated))));
        float lowered=current==Beat.EnterC?1:(held==hatch && current==Beat.CloseHatch?Clamp01(refit):0);
        serviceSignal.position=hatch.position-U*(.0095f*lowered);
    }
 }
}
