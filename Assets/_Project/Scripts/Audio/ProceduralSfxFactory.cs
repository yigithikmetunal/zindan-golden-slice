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

        public static AudioClip CreateMinesForgeAmbienceClip(float durationSeconds = 4.5f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];
            var rng = new System.Random(127);
            float brown = 0f;
            float[] hammerTimes = { 0.85f, 3.10f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = (brown + 0.025f * white) / 1.025f;

                // Deep volcanic cavern rumble
                float rumble = Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.14f + brown * 2.1f;

                // Faint ember crackle
                float crackle = rng.NextDouble() > 0.996 ? (float)(rng.NextDouble() * 0.28) : 0f;

                // Distant metallic forge hammer echo
                float anvil = 0f;
                for (int k = 0; k < hammerTimes.Length; k++)
                {
                    float dt = t - hammerTimes[k];
                    if (dt >= 0f && dt < 1.05f)
                    {
                        float decay = Mathf.Exp(-dt * 4.2f);
                        float ring = Mathf.Sin(2f * Mathf.PI * 520f * dt) * 0.50f
                            + Mathf.Sin(2f * Mathf.PI * 845f * dt) * 0.30f
                            + Mathf.Sin(2f * Mathf.PI * 1290f * dt) * 0.18f;
                        anvil += ring * decay * 0.28f;
                    }
                }

                float env = LoopEnvelope(i, count, 1800);
                data[i] = Mathf.Clamp((rumble * 0.34f + crackle * 0.25f + anvil) * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_MinesForgeAmbience", data);
        }

        public static AudioClip CreateUndercityAmbienceClip(float durationSeconds = 4.5f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];
            var rng = new System.Random(139);
            float smooth = 0f;
            float[] dripTimes = { 0.72f, 2.38f, 3.65f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smooth = (smooth + 0.03f * white) / 1.03f;

                // Cathedral cavern air + ethereal emerald chord shimmer
                float shimmer = Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.045f
                    + Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.032f
                    + Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.018f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.35f * t));

                float drip = 0f;
                for (int k = 0; k < dripTimes.Length; k++)
                {
                    float dt = t - dripTimes[k];
                    if (dt >= 0f && dt < 0.28f)
                    {
                        float f = 920f + dt * 620f;
                        drip += Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * 18f) * 0.14f;
                    }
                }

                float env = LoopEnvelope(i, count, 1800);
                data[i] = Mathf.Clamp((smooth * 1.4f + shimmer + drip) * 0.55f * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_UndercityAmbience", data);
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

        public static AudioClip CreateWarriorSlashClip()
        {
            float duration = 0.34f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(505);
            float lp = 0f;
            float prevWhite = 0f;
            float ringPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prevWhite * 0.86f;
                prevWhite = white;

                // Metallic air whoosh sweeping down on contact
                float whooshEnv = t < 0.09f
                    ? Mathf.Sin(Mathf.PI * (t / 0.09f))
                    : Mathf.Exp(-(t - 0.09f) * 18f) * 0.45f;
                float cutoff = Mathf.Lerp(0.18f, 0.55f, Mathf.Clamp01(t / 0.11f));
                lp += cutoff * (hp - lp);
                float whoosh = lp * whooshEnv * 0.65f;

                // Heavy steel impact thud + short metallic clang
                float hitT = t - 0.075f;
                float impact = 0f;
                if (hitT >= 0f)
                {
                    float thudFreq = Mathf.Lerp(175f, 58f, Mathf.Clamp01(hitT * 10f));
                    float thud = Mathf.Sin(2f * Mathf.PI * thudFreq * hitT) * Mathf.Exp(-hitT * 24f) * 0.85f;
                    float ringFreq = Mathf.Lerp(980f, 640f, Mathf.Clamp01(hitT * 6f));
                    ringPhase += 2f * Mathf.PI * ringFreq / SampleRate;
                    float clang = (Mathf.Sin(ringPhase) * 0.45f + Mathf.Sin(ringPhase * 2.31f) * 0.25f) * Mathf.Exp(-hitT * 16f);
                    float crunch = hp * Mathf.Exp(-hitT * 42f) * 0.35f;
                    impact = thud + clang + crunch;
                }

                data[i] = Mathf.Clamp((whoosh + impact) * 0.85f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_WarriorSlash", data);
        }

        public static AudioClip CreateMageBoltClip()
        {
            float duration = 0.48f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(606);
            float sweepPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;

                // Rising arcane hum prior to impact
                float humProgress = Mathf.Clamp01(t / 0.20f);
                float humFreq = Mathf.Lerp(210f, 760f, humProgress * humProgress);
                sweepPhase += 2f * Mathf.PI * humFreq / SampleRate;
                float humEnv = Mathf.Min(1f, t * 40f) * Mathf.Exp(-Mathf.Max(0f, t - 0.17f) * 14f);
                float hum = (Mathf.Sin(sweepPhase) * 0.65f + Mathf.Sin(sweepPhase * 1.5f) * 0.35f) * humEnv * 0.55f;

                // Crystal shatter burst on impact
                float burstT = t - 0.18f;
                float burst = 0f;
                if (burstT >= 0f)
                {
                    float shimmer = Mathf.Sin(2f * Mathf.PI * 1480f * burstT) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 2217f * burstT) * 0.32f
                        + Mathf.Sin(2f * Mathf.PI * 2960f * burstT) * 0.22f;
                    float shimmerEnv = Mathf.Min(1f, burstT * 120f) * Mathf.Exp(-burstT * 9.5f);
                    float crackle = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-burstT * 26f) * 0.32f;
                    float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 52f, Mathf.Clamp01(burstT * 8f)) * burstT)
                        * Mathf.Exp(-burstT * 18f) * 0.45f;
                    burst = shimmer * shimmerEnv + crackle + sub;
                }

                data[i] = Mathf.Clamp((hum + burst) * 0.78f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_MageBolt", data);
        }

        public static AudioClip CreateScoutArrowClip()
        {
            float duration = 0.30f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(707);
            float whistlePhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;

                // Bowstring twang
                float twang = Mathf.Sin(2f * Mathf.PI * 195f * t) * Mathf.Exp(-t * 32f) * 0.50f
                    + Mathf.Sin(2f * Mathf.PI * 390f * t) * Mathf.Exp(-t * 45f) * 0.22f;

                // Fast arrow air whistle
                float whFreq = Mathf.Lerp(2650f, 1180f, Mathf.Clamp01(t / 0.14f));
                whistlePhase += 2f * Mathf.PI * whFreq / SampleRate;
                float whEnv = t < 0.15f ? Mathf.Sin(Mathf.PI * (t / 0.15f)) : 0f;
                float air = (float)(rng.NextDouble() * 2.0 - 1.0) * whEnv * 0.22f;
                float whistle = Mathf.Sin(whistlePhase) * whEnv * 0.20f + air;

                // Crisp piercing strike
                float hitT = t - 0.135f;
                float stick = 0f;
                if (hitT >= 0f)
                {
                    float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-hitT * 60f) * 0.55f;
                    float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 95f, Mathf.Clamp01(hitT * 22f)) * hitT)
                        * Mathf.Exp(-hitT * 38f) * 0.72f;
                    stick = snap + thump;
                }

                data[i] = Mathf.Clamp((twang + whistle + stick) * 0.88f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_ScoutArrow", data);
        }

        public static AudioClip CreateAlchemistFlaskClip()
        {
            float duration = 0.56f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(808);
            float[] shards = { 0.045f, 0.068f, 0.095f, 0.128f, 0.165f, 0.205f };
            float[] shardFreqs = { 3420f, 4180f, 2910f, 3860f, 4520f, 3190f };
            float prev = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.90f;
                prev = white;

                // Initial glass impact
                float impact = 0f;
                float crackT = t - 0.035f;
                if (crackT >= 0f)
                {
                    impact = hp * Mathf.Exp(-crackT * 42f) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * 220f * crackT) * Mathf.Exp(-crackT * 28f) * 0.30f;
                }

                // Glass shard tinkles
                float tinkles = 0f;
                for (int k = 0; k < shards.Length; k++)
                {
                    float st = t - shards[k];
                    if (st >= 0f && st < 0.08f)
                    {
                        tinkles += Mathf.Sin(2f * Mathf.PI * shardFreqs[k] * st) * Mathf.Exp(-st * 55f) * 0.24f;
                    }
                }

                // Chemical acid fizz / sizzle
                float fizzT = t - 0.06f;
                float fizz = 0f;
                if (fizzT >= 0f)
                {
                    float fizzEnv = Mathf.Min(1f, fizzT * 24f) * Mathf.Exp(-fizzT * 4.4f);
                    float mod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 19f * fizzT);
                    fizz = hp * fizzEnv * mod * 0.42f;
                }

                data[i] = Mathf.Clamp((impact + tinkles + fizz) * 0.85f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_AlchemistFlask", data);
        }

        public static AudioClip CreateEnemyCounterClip()
        {
            float duration = 0.38f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(909);
            float scrapePhase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.28f * (white - lp);

                // Dark heavy downward slash
                float subFreq = Mathf.Lerp(145f, 40f, Mathf.Clamp01(t * 5.2f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * Mathf.Exp(-t * 11f) * 0.88f;

                // Gritty claw/steel rasp with dissonant interval
                float scrapeFreq = Mathf.Lerp(430f, 165f, Mathf.Clamp01(t * 3.8f));
                scrapePhase += 2f * Mathf.PI * scrapeFreq / SampleRate;
                float scrapeEnv = Mathf.Min(1f, t * 70f) * Mathf.Exp(-t * 9.5f);
                float scrape = (Mathf.Sin(scrapePhase) * 0.45f + Mathf.Sin(scrapePhase * 1.414f) * 0.30f) * scrapeEnv * 0.50f;
                float grit = lp * Mathf.Exp(-t * 12f) * 0.65f;

                data[i] = Mathf.Clamp((sub + scrape + grit) * 0.85f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_EnemyCounter", data);
        }

        public static AudioClip CreateDungeonAmbienceClip(float durationSeconds = 4.5f)
        {
            int count = (int)(SampleRate * durationSeconds);
            float[] data = new float[count];
            var rng = new System.Random(151);
            float brown = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = (brown + 0.02f * white) / 1.02f;

                float lavaRumble = Mathf.Sin(2f * Mathf.PI * 38f * t) * 0.16f
                                   + Mathf.Sin(2f * Mathf.PI * 57f * t) * 0.08f
                                   + brown * 2.2f;
                float breath = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.22f * t);
                float emberPop = rng.NextDouble() > 0.997 ? (float)(rng.NextDouble() * 0.30) : 0f;
                float env = LoopEnvelope(i, count, 1800);
                data[i] = Mathf.Clamp((lavaRumble * breath * 0.38f + emberPop * 0.22f) * env, -0.9f, 0.9f);
            }

            return BuildClip("Proc_DungeonAmbience", data);
        }

        public static AudioClip CreateBossRoarClip()
        {
            float duration = 1.25f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(977);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t * 18f) * Mathf.Exp(-t * 1.9f);
                float freq = Mathf.Lerp(118f, 46f, Mathf.Clamp01(t * 0.9f));
                phase += 2f * Mathf.PI * freq / SampleRate;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.14f * (white - lp);

                float growl = Mathf.Sin(phase) * 0.55f
                              + Mathf.Sin(phase * 1.52f) * 0.32f
                              + lp * 0.95f;
                float bellHit = t < 0.32f
                    ? Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 9f) * 0.35f
                    : 0f;
                data[i] = Mathf.Clamp((growl * env + bellHit) * 0.85f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_BossRoar", data);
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
