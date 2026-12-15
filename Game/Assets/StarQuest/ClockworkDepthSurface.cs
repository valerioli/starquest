using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    // The layers align to the same camera at the centre seat and separate as the eye moves.
    internal sealed class ClockworkDepthSurface
    {
        internal const float OpeningDistance = .93f;
        internal const float OpeningWidth = 1.05f;
        internal const float OpeningHeight = OpeningWidth * 9f / 16f;
        internal const float OpeningCenterY = -.105f;
        internal const float BackDistance = 1.58f;
        const int LayerCount = 3;
        const float ImageOverscan = 1.09f;
        const float DepthBreak = .12f;

        internal static Vector3 Project(float u, float v, float distance)
        {
            float scale = distance / OpeningDistance;
            return new Vector3((u - .5f) * OpeningWidth * ImageOverscan * scale,
                (OpeningCenterY + (v - .5f) * OpeningHeight * ImageOverscan) * scale, distance);
        }

        internal static Mesh MakeRelief(Texture2D depthImage, out int[] triangleCounts)
        {
            int width = depthImage.width;
            int height = depthImage.height;
            Color32[] values = depthImage.GetPixels32();
            var vertices = new Vector3[values.Length];
            var uv = new Vector2[values.Length];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float near = values[i].r / 255f;
                float metres = Mathf.Lerp(BackDistance - .035f, OpeningDistance + .020f, near);
                Vector2 coord = new Vector2((float)x / (width - 1), (float)y / (height - 1));
                vertices[i] = Project(coord.x, coord.y, metres);
                uv[i] = coord;
            }

            var bands = new List<int>[LayerCount];
            for (int i = 0; i < bands.Length; i++) bands[i] = new List<int>();
            for (int y = 0; y < height - 1; y++)
            for (int x = 0; x < width - 1; x++)
            {
                int a = y * width + x;
                int b = a + 1;
                int c = a + width;
                int d = c + 1;
                bool splitBC = Mathf.Abs(vertices[b].z - vertices[c].z) <= Mathf.Abs(vertices[a].z - vertices[d].z);
                if (splitBC)
                {
                    Add(a, c, b);
                    Add(b, c, d);
                }
                else
                {
                    Add(a, c, d);
                    Add(a, d, b);
                }
            }

            var mesh = new Mesh { name = "Clockwork city depth layers" };
            if (vertices.Length > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.subMeshCount = LayerCount;
            mesh.vertices = vertices;
            mesh.uv = uv;
            triangleCounts = new int[LayerCount];
            for (int i = 0; i < LayerCount; i++)
            {
                mesh.SetTriangles(bands[i], i, false);
                triangleCounts[i] = bands[i].Count / 3;
            }
            mesh.RecalculateBounds();
            return mesh;

            void Add(int a, int b, int c)
            {
                float low = Mathf.Min(vertices[a].z, Mathf.Min(vertices[b].z, vertices[c].z));
                float high = Mathf.Max(vertices[a].z, Mathf.Max(vertices[b].z, vertices[c].z));
                // Leave silhouettes open so the filled backing plate can be revealed by head motion.
                if (high - low > DepthBreak) return;
                float mean = (vertices[a].z + vertices[b].z + vertices[c].z) / 3f;
                float portion = Mathf.InverseLerp(OpeningDistance, BackDistance, mean);
                var band = bands[Mathf.Min((int)(portion * LayerCount), LayerCount - 1)];
                band.Add(a);
                band.Add(b);
                band.Add(c);
            }
        }

        internal static Mesh MakeBacking()
        {
            return new Mesh
            {
                name = "Clockwork disocclusion plate",
                vertices = new[] { Project(0, 0, BackDistance), Project(1, 0, BackDistance),
                    Project(0, 1, BackDistance), Project(1, 1, BackDistance) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
        }

        // Three samples per retained source triangle. Its tangent-plane covariance supplies
        // the two principal directions; a smaller, nonzero normal axis gives each sample volume.
        internal static Mesh MakeGaussians(Mesh relief, int[] indices, out List<Vector3> landmarks)
        {
            var vertices = relief.vertices;
            var texcoords = relief.uv;
            var centers = new List<Vector3>();
            var colors = new List<Vector2>();
            var major = new List<Vector3>();
            var minor = new List<Vector3>();
            var normal = new List<Vector3>();
            var uvAxes = new List<Vector4>();
            landmarks = new List<Vector3>();
            Vector3[] bary = { new Vector3(4,1,1)/6f,new Vector3(1,4,1)/6f,new Vector3(1,1,4)/6f };
            for (int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i], b=indices[i+1], c=indices[i+2];
                Vector3 ab=vertices[b]-vertices[a], ac=vertices[c]-vertices[a];
                Vector3 n=Vector3.Cross(ab,ac).normalized, u=ab.normalized, v=Vector3.Cross(n,u);
                if (n.sqrMagnitude < .9f) continue;
                float x=ab.magnitude, y=Vector3.Dot(ac,u), z=Vector3.Dot(ac,v);
                // Covariance of the three triangle vertices around their centroid, in (u,v).
                float xx=2f*(x*x+y*y-x*y)/9f, yy=2f*z*z/9f, xy=(2f*y-x)*z/9f;
                float angle=.5f*Mathf.Atan2(2*xy,xx-yy);
                float span=Mathf.Sqrt((xx-yy)*(xx-yy)+4*xy*xy);
                float s1=Mathf.Sqrt(Mathf.Max(.00000001f,(xx+yy+span)*.5f))*1.15f;
                float s2=Mathf.Sqrt(Mathf.Max(.00000001f,(xx+yy-span)*.5f))*1.15f;
                Vector3 ax=(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*s1;
                Vector3 ay=(-u*Mathf.Sin(angle)+v*Mathf.Cos(angle))*s2;
                Vector2 uvU=(texcoords[b]-texcoords[a])/x;
                Vector2 uvV=(texcoords[c]-texcoords[a]-y*uvU)/z;
                Vector2 du=Vector3.Dot(ax,u)*uvU+Vector3.Dot(ax,v)*uvV;
                Vector2 dv=Vector3.Dot(ay,u)*uvU+Vector3.Dot(ay,v)*uvV;
                foreach (Vector3 w in bary)
                {
                    centers.Add(w.x*vertices[a]+w.y*vertices[b]+w.z*vertices[c]);
                    colors.Add(w.x*texcoords[a]+w.y*texcoords[b]+w.z*texcoords[c]);
                    uvAxes.Add(new Vector4(du.x,du.y,dv.x,dv.y));
                    major.Add(ax); minor.Add(ay); normal.Add(n*Mathf.Max(.00025f,s2*.28f));
                }
                if ((i/3)%29==0)
                {
                    Vector2 uv=(texcoords[a]+texcoords[b]+texcoords[c])/3;
                    if (uv.x>.12f&&uv.x<.88f&&uv.y>.15f&&uv.y<.85f)
                        landmarks.Add((vertices[a]+vertices[b]+vertices[c])/3f);
                }
            }
            int count=centers.Count;
            var order=new int[count];
            for (int i=0;i<count;i++) order[i]=i;
            System.Array.Sort(order,(a,b)=>centers[b].z.CompareTo(centers[a].z));
            var p=new Vector3[count*4]; var uvCorner=new Vector4[count*4];
            var ax1=new Vector3[count*4]; var ax2=new Vector3[count*4]; var ax3=new Vector3[count*4];
            var uvGradient=new Vector4[count*4];
            var faces=new int[count*6];
            for (int k=0;k<count;k++)
            {
                int j=order[k], start=k*4;
                for (int q=0;q<4;q++)
                {
                    int t=start+q;
                    uvGradient[t]=uvAxes[j];
                    p[t]=centers[j]; ax1[t]=major[j]; ax2[t]=minor[j]; ax3[t]=normal[j];
                    uvCorner[t]=new Vector4(colors[j].x,colors[j].y,(q&1)==0?-1:1,q<2?-1:1);
                }
                int f=k*6;
                faces[f]=start; faces[f+1]=start+2; faces[f+2]=start+1;
                faces[f+3]=start+1; faces[f+4]=start+2; faces[f+5]=start+3;
            }
            var mesh=new Mesh {name="Middle relief anisotropic Gaussians",indexFormat=IndexFormat.UInt32};
            mesh.vertices=p; mesh.SetUVs(0,uvCorner); mesh.SetUVs(1,ax1); mesh.SetUVs(2,ax2); mesh.SetUVs(3,ax3); mesh.SetUVs(4,uvGradient);
            mesh.triangles=faces;
            Bounds bounds=relief.bounds; bounds.Expand(.3f); mesh.bounds=bounds;
            return mesh;
        }
    }
}
