#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.IO;
using UnityEngine;

namespace StarQuest
{
    // Records only the Unity listener mix for the requested private gameplay recording.
    public sealed class StarQuestCaptureAudio : MonoBehaviour
    {
        short[] samples;
        volatile bool armed;
        int length, channelCount, rate;
        string outputPath;
        readonly object gate=new object();

        internal void Begin(string path)
        {
            outputPath=path;
            rate=AudioSettings.outputSampleRate;
            samples=new short[rate*2*425];
            armed=true;
        }

        void OnAudioFilterRead(float[] data,int channels)
        {
            if(!armed) return;
            lock(gate)
            {
                if(!armed) return;
                channelCount=channels;
                int count=Math.Min(data.Length,samples.Length-length);
                for(int i=0;i<count;i++) samples[length++]=(short)(Math.Max(-1,Math.Min(1,data[i]))*32767);
            }
        }

        void OnApplicationQuit()
        {
            lock(gate) { armed=false; }
            if(length==0 || channelCount==0) return;
            using var writer=new BinaryWriter(File.Create(outputPath));
            writer.Write(0x46464952); writer.Write(36+length*2); writer.Write(0x45564157);
            writer.Write(0x20746d66); writer.Write(16); writer.Write((short)1);
            writer.Write((short)channelCount); writer.Write(rate); writer.Write(rate*channelCount*2);
            writer.Write((short)(channelCount*2)); writer.Write((short)16);
            writer.Write(0x61746164); writer.Write(length*2);
            var block=new byte[16384];
            for(int offset=0;offset<length*2;offset+=block.Length)
            {
                int count=Math.Min(block.Length,length*2-offset);
                Buffer.BlockCopy(samples,offset,block,0,count);
                writer.Write(block,0,count);
            }
        }
    }
}
#endif
