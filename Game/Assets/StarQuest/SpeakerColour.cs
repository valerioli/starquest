using System;
using UnityEngine;

namespace StarQuest
{
    // This component belongs on a dedicated voice source only. All sources keep
    // their original clips, sample rates, pitch and playback clocks.
    public sealed class SpeakerColour : MonoBehaviour
    {
        sealed class Profile
        {
            internal readonly float low, body, articulation, air, rumble, upper, ceiling;
            internal Profile(int rate, float bass, float core, float presence, float sparkle,
                float gainDb, bool telegraph, bool line)
            {
                static float Gain(float db) => (float)Math.Pow(10, db * .05);
                float Alpha(float hz) => (float)(1.0 - Math.Exp(-2.0 * Math.PI * hz / rate));
                low = Gain(bass + gainDb - (telegraph ? 8 : line ? 3 : 0));
                body = Gain(core + gainDb);
                articulation = Gain(presence + gainDb + (telegraph ? 2.5f : line ? 1f : 0));
                air = Gain(sparkle + gainDb - (telegraph ? 13 : line ? 4 : 0));
                rumble = Alpha(telegraph ? 210 : line ? 112 : 57);
                upper = Alpha(telegraph ? 3950 : line ? 6450 : 15100);
                ceiling = telegraph ? .58f : .74f;
            }
        }

        struct Channel
        {
            float low, mid, high, dc, top;
            internal float Process(float x, Profile mix, float bass, float presence, float air)
            {
                dc += mix.rumble * (x - dc);
                x -= dc;
                low += bass * (x - low);
                mid += presence * (x - mid);
                high += air * (x - high);
                float color = low * mix.low + (mid - low) * mix.body +
                              (high - mid) * mix.articulation + (x - high) * mix.air;
                top += mix.upper * (color - top);
                float excess = Math.Abs(top) - mix.ceiling;
                if (excess <= 0) return top;
                float room = .98f - mix.ceiling;
                float limited = mix.ceiling + room * excess / (room + excess);
                return top >= 0 ? limited : -limited;
            }
        }

        volatile Profile configured;
        Profile active;
        readonly Channel[] state = new Channel[8];
        int rate;
        float bass, presence, air;
        internal volatile float signal;

        void Awake()
        {
            rate = Math.Max(8000, AudioSettings.outputSampleRate);
            float Alpha(float hz) => (float)(1.0 - Math.Exp(-2.0 * Math.PI * hz / rate));
            bass = Alpha(315); presence = Alpha(1560); air = Alpha(5050);
        }

        internal void SetVoice(string role, bool line)
        {
            if (rate == 0) Awake();
            // Measured kitchen and Ines takes are 6-8 dB below the worksite voices.
            // Keep the high, dry mechanic separate from the softer clockmaker.
            var eq = role switch
            {
                "Rafael"          => (2.4f, -.7f, 1.4f, -.8f, .2f),
                "Sebastian"       => (-2.4f, -.3f, 2.9f, .8f, -1.1f),
                "Clockmaker"      => (3f, .7f, -.8f, -3.2f, .1f),
                "Photographer"    => (-1f, -.5f, 1.6f, 2.2f, .2f),
                "Ines"            => (.8f, .6f, .8f, -1.3f, 6.2f),
                "Wu"              => (1.1f, .3f, .9f, -.5f, 6.4f),
                "Luz"             => (-1.2f, -.2f, 1.3f, 1.1f, -1.8f),
                "WeatherClerk"    => (-1f, -.1f, 1.9f, 2f, .8f),
                "WeatherBookkeeper" => (1.1f, .5f, -.6f, -.9f, -.3f),
                _                 => (0f, .1f, .4f, .2f, .5f)
            };
            configured = new Profile(rate, eq.Item1, eq.Item2, eq.Item3, eq.Item4, eq.Item5,
                role == "Warning", line);
        }

        // No Unity API, locking or managed allocations on the audio thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            var mix = configured;
            if (mix == null || channels < 1 || channels > state.Length) return;
            if (!ReferenceEquals(active, mix))
            {
                active = mix;
                Array.Clear(state, 0, state.Length);
            }
            float peak = 0;
            for (int i = 0, c = 0; i < data.Length; i++)
            {
                float result = state[c].Process(data[i], mix, bass, presence, air);
                data[i] = result;
                peak = Math.Max(peak, Math.Abs(result));
                if (++c == channels) c = 0;
            }
            signal = peak;
        }
    }
}
