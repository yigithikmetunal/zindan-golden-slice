using System;
using UnityEngine;

namespace Zindan.Audio
{
    /// <summary>
    /// Zero-dependency procedural AudioClip synthesizer using AudioClip.Create so every sound cue
    /// (ash-storm tavern ambience, heartbeat, dice clatter, Assist metallic chime, clock bell, scar impact)
    /// is audible immediately on Play without external WAV/MP3 assets.
    /// </summary>
    public static class ProceduralSfxFactory
    {
        private const int SampleRate = 22050;

        public static AudioClip CreateTavernStormAmbienceClip(float durationSeconds = 4f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];
            var rng = new System.Random(101);
            float brown = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = (brown + 0.03f * white) / 1.03f;
                float windLfo = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                float crackle = rng.NextDouble() > 0.996 ? (float)(rng.NextDouble() * 0.35) : 0f;
                // Seamless loop crossfade near ends
                float env = LoopEnvelope(i, count, 1500);
                data[i] = Mathf.Clamp((brown * 2.4f * windLfo + crackle) * 0.32f * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_TavernStormAmbience", data);
        }

        public static AudioClip CreateForestWindAmbienceClip(float durationSeconds = 4f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];
            var rng = new System.Random(109);
            float smooth = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-shaped cold pine wind whisper + faint eerie drone
                smooth = (smooth + 0.045f * white) / 1.045f;
                lp = (lp + 0.16f * (smooth - lp));
                float gust = 0.50f + 0.50f * Mathf.Sin(2f * Mathf.PI * 0.22f * t) * Mathf.Sin(2f * Mathf.PI * 0.09f * t + 0.8f);
                float eerie = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.03f * (0.4f + 0.6f * gust);
                float env = LoopEnvelope(i, count, 1800);
                data[i] = Mathf.Clamp((lp * 3.8f * gust + eerie) * 0.34f * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_ForestWindAmbience", data);
        }

        public static AudioClip CreateHeartbeatClip(float durationSeconds = 1.1f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float lub = PulseSine(t, 0.08f, 0.14f, 52f);
                float dub = PulseSine(t, 0.32f, 0.12f, 44f) * 0.72f;
                data[i] = Mathf.Clamp((lub + dub) * 0.75f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_ClutchHeartbeat", data);
        }

        public static AudioClip CreateDiceRollClip()
        {
            float duration = 0.42f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(202);
            float[] taps = { 0.02f, 0.09f, 0.17f, 0.26f, 0.33f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;
                for (int k = 0; k < taps.Length; k++)
                {
                    float dt = t - taps[k];
                    if (dt >= 0f && dt < 0.045f)
                    {
                        float decay = Mathf.Exp(-dt * 85f);
                        float knock = Mathf.Sin(2f * Mathf.PI * (420f + k * 55f) * dt) * 0.6f
                            + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                        sample += knock * decay;
                    }
                }
                data[i] = Mathf.Clamp(sample * 0.55f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_DiceRoll", data);
        }

        public static AudioClip CreateAssistChimeClip()
        {
            float duration = 0.65f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t * 80f) * Mathf.Exp(-t * 5.2f);
                float f1 = Mathf.Sin(2f * Mathf.PI * 587.33f * t); // D5
                float f2 = Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.65f; // A5
                float f3 = Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.45f; // D6 metallic shimmer
                data[i] = Mathf.Clamp((f1 + f2 + f3) * 0.34f * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_AssistChime", data);
        }

        public static AudioClip CreateClockBellClip()
        {
            float duration = 0.95f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(303);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float bellEnv = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 3.1f);
                float bell = Mathf.Sin(2f * Mathf.PI * 165f * t)
                    + Mathf.Sin(2f * Mathf.PI * 248f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 412f * t) * 0.25f;
                float stoneScrape = t < 0.16f ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.2f * (1f - t / 0.16f) : 0f;
                data[i] = Mathf.Clamp((bell * 0.35f * bellEnv) + stoneScrape, -0.9f, 0.9f);
            }

            return BuildClip("Proc_ClockBell", data);
        }

        public static AudioClip CreateScarImpactClip()
        {
            float duration = 1.05f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(404);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float thudEnv = Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(95f, 34f, Mathf.Clamp01(t * 6f));
                float thud = Mathf.Sin(2f * Mathf.PI * freq * t) * thudEnv * 0.9f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 20f) * 0.35f;
                float ringEnv = Mathf.Clamp01((t - 0.05f) * 5f) * Mathf.Exp(-t * 2.3f);
                float tinnitus = Mathf.Sin(2f * Mathf.PI * 1920f * t) * 0.12f * ringEnv;
                data[i] = Mathf.Clamp(thud + noise + tinnitus, -0.95f, 0.95f);
            }

            return BuildClip("Proc_ScarImpact", data);
        }

        private static float PulseSine(float t, float start, float length, float freq)
        {
            float dt = t - start;
            if (dt < 0f || dt > length) return 0f;
            float env = Mathf.Sin(Mathf.PI * (dt / length));
            return Mathf.Sin(2f * Mathf.PI * freq * dt) * env * env;
        }

        private static float LoopEnvelope(int index, int total, int fadeSamples)
        {
            if (index < fadeSamples) return index / (float)fadeSamples;
            if (index > total - fadeSamples) return (total - index) / (float)fadeSamples;
            return 1f;
        }

        private static AudioClip BuildClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
