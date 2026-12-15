using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        const int CompareWidth=480, CompareHeight=270;

        Color32[] ReadABFrame(string file=null)
        {
            int width=file==null ? CompareWidth : 1280, height=file==null ? CompareHeight : 720;
            RenderTexture previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest {destination=target});
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,width,height),0,0);
                image.Apply(false);
                if (file==null) return image.GetPixels32();
                int arg=Array.IndexOf(ClockworkArgs,"-starquest-captures");
                if (arg>=0 && arg+1<ClockworkArgs.Length)
                {
                    string dir=Path.GetFullPath(ClockworkArgs[arg+1]);
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(Path.Combine(dir,file+".png"),image.EncodeToPNG());
                }
                return null;
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }

        Vector2Int FeaturePixel(Vector3 local)
        {
            Vector3 p=view.WorldToViewportPoint(clockwork.Anchor.TransformPoint(local));
            return new Vector2Int(Mathf.RoundToInt(p.x*(CompareWidth-1)),Mathf.RoundToInt(p.y*(CompareHeight-1)));
        }

        static int Gray(Color32 c) => (54*c.r+183*c.g+19*c.b)>>8;

        static double Percentile(List<double> samples,float fraction)
        {
            if (samples.Count==0) return double.NaN;
            samples.Sort();
            return samples[Mathf.Clamp(Mathf.CeilToInt(samples.Count*fraction)-1,0,samples.Count-1)];
        }

        // Only a patch whose texture visibly changes when the middle relief is hidden
        // can measure that relief. Reject cabinet, backing and mixed silhouette windows.
        static bool ShowsMiddle(Color32[] full,Color32[] omitted,Vector2Int p)
        {
            if(p.x<4 || p.y<4 || p.x>=CompareWidth-4 || p.y>=CompareHeight-4) return false;
            int changed=0;
            for(int y=-3;y<=3;y++) for(int x=-3;x<=3;x++)
            {
                int k=(p.y+y)*CompareWidth+p.x+x;
                var a=full[k]; var b=omitted[k];
                if(Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)))>=5) changed++;
            }
            return changed>=32;
        }

        bool PhotometricLean(bool gaussian)
        {
            string arm=gaussian ? "B" : "A";
            var points=clockwork.Landmarks;
            var first=new Vector2Int[points.Count];
            clockwork.SetLean(new Vector2(-.10f,0));
            Color32[] left=ReadABFrame();
            ReadABFrame("Clockwork"+arm+"Left10cm");
            clockwork.HideComparisonBand();
            Color32[] omittedLeft=ReadABFrame();
            clockwork.SetArm(gaussian);
            for (int i=0;i<points.Count;i++) first[i]=FeaturePixel(points[i]);
            clockwork.SetLean(new Vector2(.10f,0));
            Color32[] right=ReadABFrame();
            ReadABFrame("Clockwork"+arm+"Right10cm");
            clockwork.HideComparisonBand();
            Color32[] omittedRight=ReadABFrame();
            clockwork.SetArm(gaussian);
            var horizontalBias=new List<double>();var verticalBias=new List<double>();
            var observed=new List<double>();var expected=new List<double>();
            int sameDirection=0;
            var motion=new List<double>();
            var residual=new List<double>();
            // Independent integer block match. Geometry supplies the left feature and a
            // prediction to validate after searching; it does not locate the right patch.
            for (int i=0;i<points.Count;i++)
            {
                var a=first[i]; var predicted=FeaturePixel(points[i]);
                if (a.x<44 || a.x>=CompareWidth-44 || a.y<12 || a.y>=CompareHeight-12) continue;
                int lo=255,hi=0;
                for (int y=-3;y<=3;y++)
                for (int x=-3;x<=3;x++)
                {
                    int g=Gray(left[(a.y+y)*CompareWidth+a.x+x]); lo=Math.Min(lo,g); hi=Math.Max(hi,g);
                }
                if (hi-lo<36) continue;
                int best=int.MaxValue, dxBest=0,dyBest=0;
                for (int dy=-7;dy<=7;dy++)
                for (int dx=-38;dx<=38;dx++)
                {
                    int cost=0;
                    for (int y=-3;y<=3 && cost<best;y++)
                    for (int x=-3;x<=3;x++)
                        cost+=Math.Abs(Gray(left[(a.y+y)*CompareWidth+a.x+x])-Gray(right[(a.y+y+dy)*CompareWidth+a.x+x+dx]));
                    if (cost<best) {best=cost;dxBest=dx;dyBest=dy;}
                }
                if (best>49*16) continue;
                motion.Add(dxBest);
                var matched=a+new Vector2Int(dxBest,dyBest);
                residual.Add(Vector2.Distance(matched,predicted));
                if (!ShowsMiddle(left,omittedLeft,a) || !ShowsMiddle(right,omittedRight,matched)
                    || !ShowsMiddle(right,omittedRight,predicted)) continue;
                int projectedX=predicted.x-a.x, projectedY=predicted.y-a.y;
                if (Math.Abs(projectedX)<2) continue;
                observed.Add(dxBest); expected.Add(projectedX);
                horizontalBias.Add(dxBest-projectedX); verticalBias.Add(dyBest-projectedY);
                if (Math.Sign(dxBest)==Math.Sign(projectedX)) sameDirection++;
            }
            double dx50=Percentile(motion,.5f), err50=Percentile(residual,.5f);
            Debug.Log($"STARQUEST AB PARALLAX {arm}: 20cm baseline, {motion.Count} textured 7x7 matches, measured median dx={dx50:F2}px, median 3D reprojection residual={err50:F2}px at 480x270.");
            double actual=Percentile(observed,.5f), projected=Percentile(expected,.5f);
            double biasX=Percentile(horizontalBias,.5f),biasY=Percentile(verticalBias,.5f);
            Debug.Log($"STARQUEST AB BAND PARALLAX {arm}: {observed.Count} doubly visible 7x7 patches, middle removal affects >=32/49 pixels per patch; observed dx={actual:F2}px, projected dx={projected:F2}px, paired signed median error=({biasX:F2},{biasY:F2})px, direction agrees {sameDirection}/{observed.Count}.");
            bool registrationQuality=Math.Abs(actual-projected)<=2 && Math.Abs(biasX)<=2 && Math.Abs(biasY)<=2;
            Debug.Log($"STARQUEST AB REGISTRATION {arm}: {(registrationQuality?"PASS":"QUALITY LIMIT")} (2 px tolerance), raw median residual={err50:F2}px.");
            return observed.Count>=12 && Math.Abs(actual)>=2 && sameDirection>=.8*observed.Count;
        }

        bool ProbeMiddleDepth(bool gaussian)
        {
            var box=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit")) {color=Color.magenta};
            try
            {
                // Draw the probe after the splats. The behind test therefore requires the
                // candidate's real depth writes, in addition to its alpha compositing.
                mat.renderQueue=(int)RenderQueue.Transparent+100;
                mat.SetInt("_ZWrite",0);
                box.GetComponent<Renderer>().sharedMaterial=mat;
                box.transform.localScale=new Vector3(.036f,.036f,.002f);
                box.transform.rotation=view.transform.rotation;
                var points=new List<Vector3>(clockwork.Landmarks);
                Vector2 center=new Vector2(CompareWidth*.5f,CompareHeight*.48f);
                points.Sort((p,q)=>Vector2.Distance(FeaturePixel(p),center).CompareTo(Vector2.Distance(FeaturePixel(q),center)));
                int Pink(Color32[] frame,Vector2Int px)
                {
                    int count=0;
                    for (int y=-1;y<=1;y++) for (int x=-1;x<=1;x++)
                    {
                        var c=frame[(px.y+y)*CompareWidth+px.x+x];
                        if (c.r>150&&c.b>150&&c.g+55<c.b&&c.g+55<c.r) count++;
                    }
                    return count;
                }
                for (int i=0;i<Math.Min(points.Count,12);i++)
                {
                    Vector3 world=clockwork.Anchor.TransformPoint(points[i]);
                    Vector3 ray=(world-view.transform.position).normalized;
                    Vector2Int pixel=FeaturePixel(points[i]);
                    box.transform.position=world+ray*.03f;
                    clockwork.HideComparisonBand();
                    int clear=Pink(ReadABFrame(),pixel);
                    clockwork.SetArm(gaussian);
                    if (clear<7) continue;
                    int behind=Pink(ReadABFrame(),pixel);
                    box.transform.position=world-ray*.03f;
                    int front=Pink(ReadABFrame(),pixel);
                    if (behind<=2 && front>=7)
                    {
                        Debug.Log($"STARQUEST AB DEPTH {(gaussian?"B":"A")}: middle omitted={clear}/9 pink, probe 3cm behind={behind}/9, 3cm in front={front}/9, local point={points[i]}.");
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                clockwork.SetArm(gaussian);
                box.SetActive(false); Destroy(box); Destroy(mat);
            }
        }

        bool CompareClockworkPictures()
        {
            var pinch=new ActionFrame {Right=clockwork.CompareContact,Held=true,Press=true};
            clockwork.Step(pinch);
            if (clockwork.GaussianArm) return false;
            pinch.Tracked=true;
            clockwork.Step(pinch);
            if (!clockwork.GaussianArm) return false;
            clockwork.Step(default);
            clockwork.SetArm(false);
            Color32[] original=null;
            for (int arm=0;arm<2;arm++)
            {
                bool gaussian=arm==1;
                clockwork.SetLean(Vector2.zero);
                clockwork.SetArm(gaussian);
                Color32[] frame=ReadABFrame();
                ReadABFrame(gaussian?"ClockworkBOriginalEye":"ClockworkAOriginalEye");
                if (!gaussian) original=frame;
                else
                {
                    int changed=0, lit=0; long absoluteError=0;
                    for (int y=CompareHeight/4;y<CompareHeight*3/4;y++)
                    for (int x=CompareWidth/4;x<CompareWidth*3/4;x++)
                    {
                        int i=y*CompareWidth+x;
                        int d=Math.Abs(Gray(frame[i])-Gray(original[i]));
                        absoluteError+=d; if (d>5) changed++; if (Gray(frame[i])>25) lit++;
                    }
                    Debug.Log($"STARQUEST AB IMAGE: center region {changed} changed, {lit} illuminated pixels, mean absolute luma error={absoluteError/(CompareWidth*CompareHeight*.25):F2}.");
                    if (changed<40 || lit<750) return false;
                }
                if (!ProbeMiddleDepth(gaussian) || !PhotometricLean(gaussian)) return false;
            }
            return true;
        }

        IEnumerator MeasureClockworkAB()
        {
            const int width=1280,height=720,warm=8,count=30;
            var arms=new[] {false,true,true,false};
            var csv=new List<string>(121) {"phase,arm,sample,render_and_sync_ms,probe_r,probe_g,probe_b"};
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
            var request=new RenderPipeline.StandardRequest {destination=target};
            var watch=new System.Diagnostics.Stopwatch();
            var region=new Rect(width/2,height/2,1,1);
            clockwork.SetLean(Vector2.zero);
            Debug.Log($"STARQUEST AB TIMING DEVICE: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, fixed explicit render {width}x{height}, synchronous ReadPixels(1x1), {warm} warm + {count} timed renders per phase. Elapsed time includes CPU submission, GPU completion and readback.");
            try
            {
                for (int phase=0;phase<arms.Length;phase++)
                {
                    string arm=arms[phase]?"B":"A";
                    clockwork.SetArm(arms[phase]);
                    var samples=new List<double>(count);
                    for(int i=-warm;i<count;i++)
                    {
                        yield return null;
                        RenderTexture previous=RenderTexture.active;
                        try
                        {
                            watch.Restart();
                            RenderPipeline.SubmitRenderRequest(view,request);
                            RenderTexture.active=target;
                            pixel.ReadPixels(region,0,0,false);
                            watch.Stop();
                        }
                        finally {RenderTexture.active=previous;}
                        if(i<0) continue;
                        Color32 rgb=pixel.GetPixel(0,0);
                        double ms=watch.Elapsed.TotalMilliseconds;
                        samples.Add(ms);
                        csv.Add(FormattableString.Invariant($"{phase+1},{arm},{i+1},{ms:F5},{rgb.r},{rgb.g},{rgb.b}"));
                    }
                    Debug.Log($"STARQUEST AB SYNC TIMING {phase+1}/{arm} n={samples.Count} render+sync ms p50={Percentile(samples,.5f):F3} p95={Percentile(samples,.95f):F3} max={Percentile(samples,1):F3}.");
                }
            }
            finally {RenderTexture.ReleaseTemporary(target); Destroy(pixel);}
            int arg=Array.IndexOf(ClockworkArgs,"-starquest-captures");
            if (arg>=0 && arg+1<ClockworkArgs.Length)
                File.WriteAllLines(Path.Combine(Path.GetFullPath(ClockworkArgs[arg+1]),"Clockwork-ABBA-frame-times.csv"),csv);
        }
    }
}
