using UnityEngine;

namespace StarQuest
{
    // The cook carries the ladle through a narrow opening. Generate his serving pose from the same
    // bone matrices as the grip so the visible vertices and utensil always reach the render together.
    internal sealed class MillServingMesh
    {
        readonly SkinnedMeshRenderer source;
        readonly Transform[] bones;
        readonly Matrix4x4[] bindPoses, pose;
        readonly BoneWeight[] weights;
        readonly Vector3[] rest, restNormals, vertices, normals;
        readonly Vector4[] restTangents, tangents;
        readonly Mesh mesh;
        readonly MeshRenderer surface;
        readonly int speechIndex=-1;
        readonly Vector3[] speechDelta;

        internal MillServingMesh(SkinnedMeshRenderer skin)
        {
            source=skin;
            bones=skin.bones;
            bindPoses=skin.sharedMesh.bindposes;
            weights=skin.sharedMesh.boneWeights;
            rest=skin.sharedMesh.vertices;
            // This CPU-skinned serving pass replaces the regular face renderer
            // while Wu ladles soup. Preserve just the new desk speech channel.
            var shape=skin.sharedMesh.GetBlendShapeIndex("Speech • mandarin");
            if(shape>=0 && skin.sharedMesh.GetBlendShapeFrameCount(shape)==1 &&
                Mathf.Approximately(skin.sharedMesh.GetBlendShapeFrameWeight(shape,0),100f))
            {
                speechIndex=shape;
                speechDelta=new Vector3[rest.Length];
                skin.sharedMesh.GetBlendShapeFrameVertices(shape,0,speechDelta,null,null);
            }
            restNormals=skin.sharedMesh.normals;
            pose=new Matrix4x4[bones.Length];
            vertices=new Vector3[rest.Length];
            normals=new Vector3[rest.Length];
            restTangents=skin.sharedMesh.tangents;
            tangents=restTangents.Length == rest.Length ? new Vector4[rest.Length] : null;
            mesh=Object.Instantiate(skin.sharedMesh);
            mesh.name="Wu · live physical serving pose";
            mesh.MarkDynamic();
            var objectMesh=new GameObject("Wu's visible serving mesh",typeof(MeshFilter),typeof(MeshRenderer));
            objectMesh.transform.SetParent(skin.transform,false);
            objectMesh.GetComponent<MeshFilter>().sharedMesh=mesh;
            surface=objectMesh.GetComponent<MeshRenderer>();
            surface.sharedMaterials=skin.sharedMaterials;
            surface.shadowCastingMode=skin.shadowCastingMode;
            surface.receiveShadows=skin.receiveShadows;
            surface.lightProbeUsage=skin.lightProbeUsage;
            surface.reflectionProbeUsage=skin.reflectionProbeUsage;
            surface.renderingLayerMask=skin.renderingLayerMask;
            surface.enabled=false;
        }

        internal bool CanSample => rest.Length == weights.Length && rest.Length == restNormals.Length &&
            bones.Length == bindPoses.Length && bones.Length > 0;

        internal void Sample()
        {
            float mouth=speechDelta!=null && source && source.sharedMesh &&
                speechIndex>=0 && speechIndex<source.sharedMesh.blendShapeCount
                ? Mathf.Clamp01(source.GetBlendShapeWeight(speechIndex)*.01f) : 0;
            Matrix4x4 meshFromWorld=source.transform.worldToLocalMatrix;
            for (int i=0;i<pose.Length;i++)
                pose[i]=bones[i] == null ? Matrix4x4.identity : meshFromWorld*bones[i].localToWorldMatrix*bindPoses[i];

            for (int i=0;i<rest.Length;i++)
            {
                var w=weights[i];
                Vector3 v=rest[i], n=restNormals[i];
                if(mouth>0)v+=speechDelta[i]*mouth;
                Matrix4x4 a=pose[w.boneIndex0], b=pose[w.boneIndex1], c=pose[w.boneIndex2], d=pose[w.boneIndex3];
                vertices[i] = a.MultiplyPoint3x4(v)*w.weight0 + b.MultiplyPoint3x4(v)*w.weight1 +
                    c.MultiplyPoint3x4(v)*w.weight2 + d.MultiplyPoint3x4(v)*w.weight3;
                normals[i] = (a.MultiplyVector(n)*w.weight0 + b.MultiplyVector(n)*w.weight1 +
                    c.MultiplyVector(n)*w.weight2 + d.MultiplyVector(n)*w.weight3).normalized;
                if(tangents != null)
                {
                    Vector3 t=restTangents[i];
                    t=(a.MultiplyVector(t)*w.weight0+b.MultiplyVector(t)*w.weight1+
                       c.MultiplyVector(t)*w.weight2+d.MultiplyVector(t)*w.weight3).normalized;
                    tangents[i]=new Vector4(t.x,t.y,t.z,restTangents[i].w);
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            if(tangents != null) mesh.SetTangents(tangents);
            mesh.RecalculateBounds();
            source.enabled=false;
            surface.enabled=true;
        }

        internal void Restore()
        {
            source.enabled=true;
            surface.enabled=false;
        }

        internal Vector3[] VisibleVerticesFor(SkinnedMeshRenderer skin) => skin == source && surface.enabled ? vertices : null;

        internal void Release()
        {
            Restore();
            Object.Destroy(surface.gameObject);
            Object.Destroy(mesh);
        }
    }
}
