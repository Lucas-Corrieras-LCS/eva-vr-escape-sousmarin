using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Contenu procédural du projet : sons (WAV) et textures (PNG) générés par code.
    /// Reproductible (graine fixe), aucun asset externe ni licence à gérer. Relancé par <see cref="AbyssesBuilder.BuildAll"/>.
    /// </summary>
    public static class AbyssesContent
    {
        const string AudioDir = "Assets/_Project/Audio";
        const string ArtDir = "Assets/_Project/Art";
        const int Rate = 22050;
        const float Tau = Mathf.PI * 2f;

        public const int CausticFrames = 16;
        /// <summary>Formes du digicode, dans l'ordre des symboles (ROUGE, VERT, BLEU, JAUNE, BLANC, VIOLET).</summary>
        public static readonly string[] GlyphNames = { "Cercle", "Triangle", "Carre", "Etoile", "Losange", "Croix" };

        public class Content
        {
            public AudioClip AmbienceStation, AmbienceHabitat, AmbienceLabo, AmbienceCoeur;
            public AudioClip Bubbles, Rumble, ZoneAlarm, Key, Error, Success, FuseInsert, Hatch, LeverFail, ReactorTone, ReactorFail, FloorSolved, Finale;
            public AudioClip CreakLow, CreakHigh, Drip, SteamHiss, NeonBuzz, PowerUp, Knock, HintChime, RadioStatic;
            /// <summary>Surface et plongée, nouvelles énigmes.</summary>
            public AudioClip Waves, Winch, Splash, Gull, MorseTone, SimonTone, Spark, Click;
            public Texture2D[] Caustics;
            public Texture2D[] Glyphs;
            public Texture2D Dot, ShaftGradient;
            /// <summary>Silhouettes vues par les hublots : poisson (banc) et créature géante.</summary>
            public Texture2D Fish, Leviathan;
            public Mesh ShaftCone;
        }

        public static Content Build()
        {
            EnsureFolder(AudioDir);
            EnsureFolder(ArtDir);
            var c = new Content
            {
                AmbienceStation = Loop("AMB_Station", 12f, AmbienceStation),
                AmbienceHabitat = Loop("AMB_Habitat", 16f, AmbienceHabitat),
                AmbienceLabo = Loop("AMB_Labo", 16f, AmbienceLabo),
                AmbienceCoeur = Loop("AMB_Coeur", 16f, AmbienceCoeur),
                Rumble = Loop("SFX_Rumble", 6f, Rumble),
                ZoneAlarm = Loop("SFX_ZoneAlarm", 2f, ZoneAlarm),
                Bubbles = OneShot("SFX_Bubbles", 1.4f, Bubbles),
                Key = OneShot("SFX_Key", 0.12f, Key),
                Error = OneShot("SFX_Error", 0.6f, Error),
                Success = OneShot("SFX_Success", 1.2f, Success),
                FuseInsert = OneShot("SFX_FuseInsert", 0.9f, FuseInsert),
                Hatch = OneShot("SFX_Hatch", 1.6f, Hatch),
                LeverFail = OneShot("SFX_LeverFail", 1.2f, LeverFail),
                ReactorTone = OneShot("SFX_ReactorTone", 0.9f, ReactorTone),
                ReactorFail = OneShot("SFX_ReactorFail", 0.9f, ReactorFail),
                FloorSolved = OneShot("SFX_FloorSolved", 2.5f, FloorSolved),
                Finale = OneShot("SFX_Finale", 8f, Finale),
                CreakLow = OneShot("SFX_CreakLow", 2.2f, CreakLow),
                CreakHigh = OneShot("SFX_CreakHigh", 1.4f, CreakHigh),
                Drip = OneShot("SFX_Drip", 0.35f, Drip),
                SteamHiss = Loop("SFX_SteamHiss", 3f, SteamHiss),
                NeonBuzz = OneShot("SFX_NeonBuzz", 0.5f, NeonBuzz),
                PowerUp = OneShot("SFX_PowerUp", 2.6f, PowerUp),
                Knock = OneShot("SFX_Knock", 0.3f, Knock),
                HintChime = OneShot("SFX_HintChime", 1.4f, HintChime),
                RadioStatic = Loop("SFX_RadioStatic", 4f, RadioStatic),
                Waves = Loop("AMB_Surface", 10f, Waves),
                Winch = OneShot("SFX_Winch", 1.8f, Winch),
                Splash = OneShot("SFX_Splash", 1.6f, Splash),
                Gull = OneShot("SFX_Gull", 0.9f, Gull),
                MorseTone = Loop("SFX_MorseTone", 1f, MorseTone),
                SimonTone = OneShot("SFX_SimonTone", 0.5f, SimonTone),
                Spark = OneShot("SFX_Spark", 0.8f, Spark),
                Click = OneShot("SFX_Click", 0.08f, Click),
            };

            c.Caustics = new Texture2D[CausticFrames];
            for (int i = 0; i < CausticFrames; i++)
                c.Caustics[i] = Png("T_Caustics_" + i.ToString("00"), CausticsFrame(128, i / (float)CausticFrames), 128, 128, true, false);
            c.Glyphs = new Texture2D[GlyphNames.Length];
            for (int i = 0; i < GlyphNames.Length; i++)
                c.Glyphs[i] = Png("T_Glyph_" + GlyphNames[i], Glyph(128, i), 128, 128, false, true);
            c.Dot = Png("T_Dot", SoftDot(64), 64, 64, false, true);
            c.ShaftGradient = Png("T_ShaftGradient", ShaftGradient(8, 128), 8, 128, false, true);
            c.ShaftCone = ShaftConeMesh();

            c.Fish = Png("T_Fish", Silhouette(128, 64, FishShape), 128, 64, false, true);
            c.Leviathan = Png("T_Leviathan", Silhouette(256, 128, LeviathanShape), 256, 128, false, true);
            return c;
        }

        // ------------------------------------------------------------------ Sons

        delegate float Synth(float t, float duration, System.Random random);

        /// <summary>Boucle sans couture : on synthétise un peu plus long et on fond la queue dans le début.</summary>
        static AudioClip Loop(string name, float duration, Synth synth)
        {
            int length = Mathf.RoundToInt(duration * Rate);
            int fade = Rate / 2;
            float[] raw = Render(length + fade, duration, synth);
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                samples[i] = raw[i];
                if (i < fade)
                {
                    float k = i / (float)fade;
                    samples[i] = raw[i] * k + raw[length + i] * (1f - k);
                }
            }
            return SaveWav(name, samples, true);
        }

        static AudioClip OneShot(string name, float duration, Synth synth)
        {
            float[] samples = Render(Mathf.RoundToInt(duration * Rate), duration, synth);
            // Micro-fondus pour éviter les clics.
            int edge = Mathf.Min(64, samples.Length / 4);
            for (int i = 0; i < edge; i++)
            {
                float k = i / (float)edge;
                samples[i] *= k;
                samples[samples.Length - 1 - i] *= k;
            }
            return SaveWav(name, samples, false);
        }

        static float[] Render(int count, float duration, Synth synth)
        {
            var random = new System.Random(SeedOf(synth.Method.Name));
            var samples = new float[count];
            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                samples[i] = synth(i / (float)Rate, duration, random);
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }
            // Normalisation à -3 dB.
            float gain = 0.7f / peak;
            for (int i = 0; i < count; i++) samples[i] *= gain;
            return samples;
        }

        /// <summary>Graine stable (string.GetHashCode n'est pas garanti identique d'une exécution à l'autre).</summary>
        static int SeedOf(string text)
        {
            int seed = 17;
            foreach (char ch in text) seed = seed * 31 + ch;
            return seed;
        }

        // État des filtres (les synthés sont appelés échantillon par échantillon, dans l'ordre).
        static float lp1, lp2, lp3, bp1, bp2;

        static float Brown(System.Random r, ref float state, float amount)
        {
            state = Mathf.Clamp(state + ((float)r.NextDouble() * 2f - 1f) * amount, -1f, 1f);
            state *= 0.998f;
            return state;
        }

        static float White(System.Random r) => (float)r.NextDouble() * 2f - 1f;

        static float LowPass(ref float state, float input, float k)
        {
            state += (input - state) * k;
            return state;
        }

        static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

        /// <summary>Une bulle : sinus dont la fréquence monte, très courte.</summary>
        static float Bubble(float t, float start, float freq)
        {
            float u = t - start;
            if (u < 0f || u > 0.08f) return 0f;
            float f = freq * (1f + u * 18f);
            return Mathf.Sin(Tau * f * u) * Mathf.Exp(-u * 55f);
        }

        // Positions de bulles tirées une fois par son (reproductibles).
        static float[] BubbleStarts(int seed, int count, float duration, float minFreq, float maxFreq, out float[] freqs)
        {
            var r = new System.Random(seed);
            var starts = new float[count];
            freqs = new float[count];
            for (int i = 0; i < count; i++)
            {
                starts[i] = (float)r.NextDouble() * duration;
                freqs[i] = Mathf.Lerp(minFreq, maxFreq, (float)r.NextDouble());
            }
            return starts;
        }

        static float BubbleField(float t, float[] starts, float[] freqs)
        {
            float s = 0f;
            for (int i = 0; i < starts.Length; i++) s += Bubble(t, starts[i], freqs[i]);
            return s;
        }

        static float[] stationBubbles, stationFreqs, habitatBubbles, habitatFreqs, sfxBubbles, sfxFreqs, hatchBubbles, hatchFreqs, finaleBubbles, finaleFreqs;

        // Les fréquences des boucles sont des multiples de 1/durée : la boucle reste juste même sans le fondu.
        static float AmbienceStation(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; stationBubbles = BubbleStarts(11, 18, d, 300f, 900f, out stationFreqs); }
            float hum = 0.35f * Mathf.Sin(Tau * 50f * t) + 0.15f * Mathf.Sin(Tau * 100f * t) + 0.25f * Mathf.Sin(Tau * 36f * t);
            float water = LowPass(ref lp1, Brown(r, ref lp2, 0.02f), 0.05f) * 6f;
            float ping = SonarPing(t, 3f, 1150f) + 0.35f * SonarPing(t, 3.45f, 1150f);
            return hum * 0.4f + water * 0.5f + ping * 0.25f + BubbleField(t, stationBubbles, stationFreqs) * 0.08f;
        }

        static float SonarPing(float t, float at, float freq)
        {
            float u = t - at;
            if (u < 0f || u > 2.5f) return 0f;
            return Mathf.Sin(Tau * freq * u) * Env(u, 0.005f, 0.45f);
        }

        static readonly float[] CreakTimes = { 4.2f, 11.5f };
        static readonly float[] FinaleNotes = { 130.81f, 196f, 261.63f, 329.63f, 392f, 523.25f };

        static float AmbienceHabitat(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = lp3 = 0f; habitatBubbles = BubbleStarts(21, 40, d, 250f, 800f, out habitatFreqs); }
            float swell = 0.6f + 0.4f * Mathf.Sin(Tau * t / d * 2f);
            float drone = Mathf.Sin(Tau * 55f * t) * 0.5f + Mathf.Sin(Tau * 82.5f * t) * 0.25f * swell + Mathf.Sin(Tau * 110.0625f * t) * 0.1f;
            float water = LowPass(ref lp1, Brown(r, ref lp2, 0.03f), 0.04f) * 7f * swell;
            // Grincement lointain de la coque, deux fois par boucle.
            float creak = 0f;
            foreach (float at in CreakTimes)
            {
                float u = t - at;
                if (u > 0f && u < 1.4f)
                    creak += LowPass(ref lp3, White(r), 0.12f) * Mathf.Sin(Tau * (90f + 40f * u) * u) * Env(u, 0.3f, 0.4f);
            }
            return drone * 0.35f + water * 0.6f + creak * 0.9f + BubbleField(t, habitatBubbles, habitatFreqs) * 0.12f;
        }

        static float AmbienceLabo(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float drone = Mathf.Sin(Tau * 41.25f * t) * 0.5f + Mathf.Sin(Tau * 61.875f * t) * 0.2f;
            float electric = (Mathf.Sin(Tau * 50f * t) + 0.5f * Mathf.Sin(Tau * 150f * t) + 0.25f * Mathf.Sin(Tau * 250f * t)) * 0.12f;
            float water = LowPass(ref lp1, Brown(r, ref lp2, 0.03f), 0.03f) * 6f;
            // Alarme de secours très lointaine : deux tons, toutes les 4 s.
            float phase = t % 4f;
            float alarm = phase < 1.2f ? Mathf.Sin(Tau * (phase < 0.6f ? 440f : 330f) * t) * Env(phase % 0.6f, 0.05f, 0.25f) : 0f;
            return drone * 0.4f + electric + water * 0.55f + alarm * 0.08f;
        }

        static float AmbienceCoeur(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float drone = Mathf.Sin(Tau * 32.5f * t) * 0.6f + Mathf.Sin(Tau * 48.75f * t) * 0.3f;
            // Nappe aiguë qui scintille (bioluminescence).
            float shimmer = 0f;
            for (int k = 0; k < 4; k++)
            {
                float f = 520f + 130f * k;
                shimmer += Mathf.Sin(Tau * f * t) * (0.5f + 0.5f * Mathf.Sin(Tau * t / d * (k + 1) + k));
            }
            float water = LowPass(ref lp1, Brown(r, ref lp2, 0.02f), 0.025f) * 6f;
            // Chant lointain (glissando lent, façon baleine).
            float u = t - 6f;
            float whale = u > 0f && u < 4f ? Mathf.Sin(Tau * (180f * u + 25f * u * u)) * Mathf.Sin(Mathf.PI * u / 4f) : 0f;
            float ping = SonarPing(t, 1.5f, 900f) + SonarPing(t, 10f, 900f) * 0.6f;
            return drone * 0.4f + shimmer * 0.025f + water * 0.5f + whale * 0.12f + ping * 0.15f;
        }

        static float Rumble(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = lp3 = 0f; }
            float wobble = 1f + 0.1f * Mathf.Sin(Tau * t / d * 3f);
            float low = LowPass(ref lp1, Brown(r, ref lp2, 0.05f), 0.08f) * 8f * wobble;
            float motor = Mathf.Sin(Tau * 35f * t) * 0.4f + Mathf.Sin(Tau * 70f * t) * 0.2f + Mathf.Sin(Tau * 120f * t) * 0.06f;
            float rattle = LowPass(ref lp3, White(r), 0.3f) * (0.5f + 0.5f * Mathf.Sin(Tau * 7f * t)) * 0.1f;
            return low * 0.6f + motor * 0.5f + rattle;
        }

        static float ZoneAlarm(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            // Coque qui gémit (bruit filtré résonant) + bip d'alerte de pression.
            float groan = LowPass(ref lp1, White(r), 0.05f) * Mathf.Sin(Tau * (70f + 10f * Mathf.Sin(Tau * t / d)) * t) * 4f;
            float phase = t % 0.5f;
            float beep = phase < 0.18f ? Mathf.Sign(Mathf.Sin(Tau * 660f * t)) * 0.3f * Env(phase, 0.01f, 0.1f) : 0f;
            return groan * 0.6f + beep;
        }

        static float Bubbles(float t, float d, System.Random r)
        {
            if (t == 0f) sfxBubbles = BubbleStarts(31, 45, d * 0.8f, 350f, 1300f, out sfxFreqs);
            return BubbleField(t, sfxBubbles, sfxFreqs) * (1f - t / d);
        }

        static float Key(float t, float d, System.Random r)
        {
            float click = t < 0.004f ? White(r) * (1f - t / 0.004f) : 0f;
            return click * 0.5f + Mathf.Sin(Tau * 1320f * t) * Env(t, 0.002f, 0.03f);
        }

        static float Error(float t, float d, System.Random r)
        {
            float phase = t % 0.25f;
            if (t > 0.5f || phase > 0.18f) return 0f;
            float wave = Mathf.Sign(Mathf.Sin(Tau * 150f * t)) * 0.6f + Mathf.Sin(Tau * 75f * t) * 0.4f;
            return wave * Env(phase, 0.005f, 0.12f);
        }

        static float Chime(float t, float start, float freq, float decay)
        {
            float u = t - start;
            if (u < 0f) return 0f;
            float e = Env(u, 0.004f, decay);
            return (Mathf.Sin(Tau * freq * u) + 0.4f * Mathf.Sin(Tau * freq * 2f * u) + 0.15f * Mathf.Sin(Tau * freq * 3.01f * u)) * e;
        }

        static float Success(float t, float d, System.Random r)
        {
            // Arpège montant do-mi-sol-do.
            return Chime(t, 0f, 523.25f, 0.4f) + Chime(t, 0.1f, 659.25f, 0.4f) + Chime(t, 0.2f, 783.99f, 0.45f) + Chime(t, 0.3f, 1046.5f, 0.6f);
        }

        static float FuseInsert(float t, float d, System.Random r)
        {
            if (t == 0f) lp1 = 0f;
            float thump = Mathf.Sin(Tau * (120f - 60f * t) * t) * Env(t, 0.002f, 0.06f);
            float click = LowPass(ref lp1, White(r), 0.6f) * Env(t, 0.001f, 0.015f);
            // Montée en tension électrique.
            float u = t - 0.12f;
            float hum = u > 0f ? Mathf.Sin(Tau * (100f + 200f * Mathf.Min(u, 0.4f)) * u) * Mathf.Min(1f, u * 6f) * Env(u, 0.3f, 0.25f) * 0.5f : 0f;
            return thump + click * 0.7f + hum;
        }

        static float Hatch(float t, float d, System.Random r)
        {
            if (t == 0f) { bp1 = bp2 = 0f; hatchBubbles = BubbleStarts(41, 25, d, 400f, 1200f, out hatchFreqs); }
            // Souffle pneumatique : bruit filtré dont la bande descend.
            float k = Mathf.Lerp(0.5f, 0.05f, t / d);
            float hp = White(r) - LowPass(ref bp1, White(r), 0.02f);
            float whoosh = LowPass(ref bp2, hp, k) * Env(t, 0.08f, 0.35f);
            return whoosh * 1.5f + BubbleField(t, hatchBubbles, hatchFreqs) * 0.3f;
        }

        static float LeverFail(float t, float d, System.Random r)
        {
            // Chute de tension : sinus qui descend + bourdonnement.
            float f = Mathf.Lerp(380f, 60f, Mathf.Sqrt(t / d));
            return (Mathf.Sin(Tau * f * t) * 0.6f + Mathf.Sign(Mathf.Sin(Tau * f * 0.5f * t)) * 0.2f) * Env(t, 0.01f, 0.5f);
        }

        static float ReactorTone(float t, float d, System.Random r) => Chime(t, 0f, 440f, 0.35f) + 0.3f * Chime(t, 0f, 880f * 1.002f, 0.2f);

        static float ReactorFail(float t, float d, System.Random r)
        {
            // Intervalle dissonant (triton).
            return (Mathf.Sin(Tau * 233f * t) + Mathf.Sin(Tau * 329.6f * t) + 0.5f * Mathf.Sign(Mathf.Sin(Tau * 116.5f * t))) * Env(t, 0.01f, 0.35f);
        }

        static float FloorSolved(float t, float d, System.Random r)
        {
            // Remise sous tension : montée d'un accord + « clac » final.
            float rise = Mathf.Clamp01(t / 1.2f);
            float f = Mathf.Lerp(110f, 220f, rise * rise);
            float sweep = (Mathf.Sin(Tau * f * t) + 0.5f * Mathf.Sin(Tau * f * 1.5f * t) + 0.3f * Mathf.Sin(Tau * f * 2f * t)) * Mathf.Min(1f, t * 3f) * (t < 1.2f ? 1f : Mathf.Exp(-(t - 1.2f) * 4f));
            return sweep * 0.5f + Chime(t, 1.2f, 523.25f, 0.6f) + Chime(t, 1.2f, 783.99f, 0.6f) * 0.7f;
        }

        /// <summary>Instants des trois paliers de la remontée (s), partagés avec FloorFinale : son et lumière restent calés.</summary>
        internal static readonly float[] FinaleSteps = { 0.8f, 2.3f, 3.8f };

        static float Finale(float t, float d, System.Random r)
        {
            if (t == 0f) finaleBubbles = BubbleStarts(51, 120, d, 300f, 1500f, out finaleFreqs);
            // Trois paliers : à chacun, un choc sourd de coque (la station se libère) et l'accord s'enrichit de deux notes,
            // jusqu'au grand accord majeur. Puis tout s'éteint doucement avec les bulles.
            float tail = t > d * 0.8f ? Mathf.Clamp01((d - t) / (d * 0.2f)) : 1f;
            float pad = 0f, boom = 0f;
            for (int s = 0; s < FinaleSteps.Length; s++)
            {
                float since = t - FinaleSteps[s];
                if (since < 0f) continue;
                boom += Mathf.Sin(Tau * (48f - s * 4f) * since) * Mathf.Exp(-since * 5f) * Mathf.Min(1f, since * 60f);
                float grow = Mathf.Clamp01(since * 2.5f);
                for (int i = s * 2; i < Mathf.Min(s * 2 + 2, FinaleNotes.Length); i++)
                    pad += grow * Mathf.Sin(Tau * FinaleNotes[i] * t + 0.3f * Mathf.Sin(Tau * 0.2f * t + i)) / (1f + i * 0.4f);
            }
            float rumble = t < FinaleSteps[0] ? Mathf.Sin(Tau * 38f * t) * (t / FinaleSteps[0]) * 0.25f : 0f;
            return (pad * 0.5f + boom * 0.7f + rumble) * tail + BubbleField(t, finaleBubbles, finaleFreqs) * 0.2f;
        }

        // ---------- Ambiance de coque, fuites, électricité, interface

        /// <summary>Grincement de coque : frottement à basse fréquence qui glisse, avec résonance métallique.</summary>
        static float CreakLow(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float f = 55f + 25f * Mathf.Sin(Tau * 0.35f * t) + 18f * t;
            float stick = 0.5f + 0.5f * Mathf.Sign(Mathf.Sin(Tau * f * t));
            float grain = LowPass(ref lp1, White(r) * stick, 0.12f);
            float ring = Mathf.Sin(Tau * 180f * t) * 0.25f + Mathf.Sin(Tau * 263f * t) * 0.15f;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)) * Env(t, 0.3f, 1.4f);
            return (grain * 1.8f + ring * grain * 3f) * env;
        }

        static float CreakHigh(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = 0f; }
            float f = 240f - 90f * (t / d) + 30f * Mathf.Sin(Tau * 3f * t);
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Tau * f * t)), 6f);
            float body = LowPass(ref lp1, pulse + White(r) * 0.15f, 0.35f);
            return body * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)) * 2f;
        }

        /// <summary>Goutte qui tombe dans une flaque : « ploc » dont la hauteur remonte.</summary>
        static float Drip(float t, float d, System.Random r)
        {
            float f = 900f + 1400f * Mathf.Min(t, 0.05f) / 0.05f;
            return Mathf.Sin(Tau * f * t) * Env(t, 0.001f, 0.035f) + 0.3f * Bubble(t, 0.02f, 700f);
        }

        /// <summary>Jet de vapeur : bruit blanc filtré passe-haut, qui fluctue.</summary>
        static float SteamHiss(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float n = White(r);
            float hp = n - LowPass(ref lp1, n, 0.25f);
            float flutter = 0.8f + 0.2f * Mathf.Sin(Tau * (7f / d) * t);
            return LowPass(ref lp2, hp, 0.7f) * flutter;
        }

        static float NeonBuzz(float t, float d, System.Random r)
        {
            float hum = Mathf.Sign(Mathf.Sin(Tau * 100f * t)) * 0.4f + Mathf.Sin(Tau * 200f * t) * 0.3f;
            float crackle = r.NextDouble() < 0.004 ? White(r) * 2f : 0f;
            return (hum + crackle) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d));
        }

        /// <summary>Remise sous tension : gros contacteur, puis transformateur qui monte en régime.</summary>
        static float PowerUp(float t, float d, System.Random r)
        {
            if (t == 0f) lp1 = 0f;
            float clunk = (Mathf.Sin(Tau * (70f - 30f * t) * t) + LowPass(ref lp1, White(r), 0.4f)) * Env(t, 0.002f, 0.12f);
            float u = Mathf.Max(0f, t - 0.15f);
            float ramp = Mathf.Clamp01(u / 1.6f);
            float f = 25f + 25f * ramp;
            float whine = Mathf.Sin(Tau * f * 2f * u) * 0.4f + Mathf.Sin(Tau * f * 4f * u) * 0.25f + Mathf.Sin(Tau * (300f + 900f * ramp) * u) * 0.08f;
            return clunk * 1.2f + whine * Mathf.Min(1f, u * 4f) * (1f - Mathf.Clamp01((t - d + 0.6f) / 0.6f));
        }

        /// <summary>Coup frappé sur une cloison métallique.</summary>
        static float Knock(float t, float d, System.Random r)
        {
            if (t == 0f) lp1 = 0f;
            float thud = Mathf.Sin(Tau * 95f * t) * Env(t, 0.001f, 0.05f);
            float ring = (Mathf.Sin(Tau * 410f * t) * 0.5f + Mathf.Sin(Tau * 623f * t) * 0.3f) * Env(t, 0.001f, 0.08f);
            float hit = LowPass(ref lp1, White(r), 0.5f) * Env(t, 0.0005f, 0.006f);
            return thud + ring * 0.5f + hit;
        }

        static float HintChime(float t, float d, System.Random r) =>
            Chime(t, 0f, 880f, 0.35f) * 0.7f + Chime(t, 0.14f, 1318.5f, 0.5f) * 0.6f + 0.2f * SonarPing(t, 0f, 1760f);

        /// <summary>Surface : ressac (houle lente), vent léger.</summary>
        static float Waves(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = lp3 = 0f; }
            float swell = 0.55f + 0.45f * Mathf.Sin(Tau * t / d * 2f) * Mathf.Sin(Tau * t / d * 3f + 0.7f);
            float surf = LowPass(ref lp1, White(r), 0.08f) * swell;
            float hiss = (White(r) - LowPass(ref lp2, White(r), 0.3f)) * 0.08f * swell * swell;
            float wind = LowPass(ref lp3, White(r), 0.01f) * (0.6f + 0.4f * Mathf.Sin(Tau * t / d));
            return surf * 1.2f + hiss + wind * 2f;
        }

        /// <summary>Treuil qui se libère : claquement métallique puis cliquets qui ralentissent.</summary>
        static float Winch(float t, float d, System.Random r)
        {
            if (t == 0f) lp1 = 0f;
            float clank = (Mathf.Sin(Tau * 180f * t) * 0.6f + Mathf.Sin(Tau * 517f * t) * 0.4f + Mathf.Sin(Tau * 1210f * t) * 0.2f) * Env(t, 0.001f, 0.25f);
            float ratchet = 0f;
            for (int i = 1; i < 14; i++)
            {
                float start = 0.25f + i * (0.05f + i * 0.008f);
                ratchet += Mathf.Sin(Tau * 2400f * (t - start)) * Env(Mathf.Max(0f, t - start), 0.0005f, 0.012f) * (t >= start ? 1f : 0f);
            }
            float groan = Mathf.Sin(Tau * (70f + 30f * t) * t) * Env(t, 0.05f, 0.8f) * 0.4f;
            return clank + ratchet * 0.35f + groan + LowPass(ref lp1, White(r), 0.3f) * Env(t, 0.001f, 0.04f);
        }

        /// <summary>La cabine traverse la surface : gerbe d'eau, puis bulles.</summary>
        static float Splash(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float crash = LowPass(ref lp1, White(r), 0.35f) * Env(t, 0.01f, 0.35f);
            float body = LowPass(ref lp2, White(r), 0.05f) * Env(t, 0.02f, 0.6f) * 2f;
            float bubbles = 0f;
            for (int i = 0; i < 9; i++) bubbles += Bubble(t, 0.3f + i * 0.11f, 380f + i * 70f);
            return crash + body + bubbles * 0.25f;
        }

        /// <summary>Cri de mouette : glissando descendant, un peu rauque.</summary>
        static float Gull(float t, float d, System.Random r)
        {
            float call = 0f;
            for (int k = 0; k < 2; k++)
            {
                float u = t - k * 0.38f;
                if (u < 0f || u > 0.32f) continue;
                float f = 1900f - 900f * (u / 0.32f);
                call += (Mathf.Sin(Tau * f * u) + 0.4f * Mathf.Sin(Tau * f * 2.01f * u)) * Env(u, 0.02f, 0.12f);
            }
            return call * (0.85f + 0.15f * White(r));
        }

        /// <summary>Bip morse (boucle jouée pendant chaque signal de la balise).</summary>
        static float MorseTone(float t, float d, System.Random r) => Mathf.Sin(Tau * 660f * t) * 0.8f + Mathf.Sin(Tau * 1320f * t) * 0.1f;

        /// <summary>Note de la console sonar (la hauteur change avec le pitch de la source).</summary>
        static float SimonTone(float t, float d, System.Random r) =>
            (Mathf.Sin(Tau * 523.25f * t) + 0.3f * Mathf.Sin(Tau * 1046.5f * t)) * Env(t, 0.01f, 0.25f);

        /// <summary>Court-circuit : crépitement d'étincelles.</summary>
        static float Spark(float t, float d, System.Random r)
        {
            float crackle = r.NextDouble() < 0.02 * Env(t, 0.001f, 0.3f) ? White(r) * 3f : 0f;
            float buzz = Mathf.Sign(Mathf.Sin(Tau * 120f * t)) * 0.25f * Env(t, 0.001f, 0.2f);
            return crackle + buzz + White(r) * 0.3f * Env(t, 0.001f, 0.05f);
        }

        /// <summary>Clic mécanique d'un bouton.</summary>
        static float Click(float t, float d, System.Random r) =>
            (Mathf.Sin(Tau * 2200f * t) * 0.6f + White(r) * 0.4f) * Env(t, 0.0003f, 0.008f);

        /// <summary>Grésillement radio (lecture du journal de bord).</summary>
        static float RadioStatic(float t, float d, System.Random r)
        {
            if (t == 0f) { lp1 = lp2 = 0f; }
            float n = White(r);
            float band = LowPass(ref lp1, n - LowPass(ref lp2, n, 0.05f), 0.4f);
            float crackle = r.NextDouble() < 0.002 ? White(r) * 1.5f : 0f;
            float fade = 0.6f + 0.4f * Mathf.Sin(Tau * (3f / d) * t);
            return band * fade + crackle;
        }

        static AudioClip SaveWav(string name, float[] samples, bool loop)
        {
            string path = AudioDir + "/" + name + ".wav";
            using (var stream = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(stream))
            {
                int dataSize = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataSize);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(Rate);
                w.Write(Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataSize);
                for (int i = 0; i < samples.Length; i++)
                    w.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue));
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            importer.loadInBackground = loop;
            // Boucles longues : Vorbis compressé en mémoire. Effets courts : ADPCM décompressé (latence minimale).
            importer.defaultSampleSettings = new AudioImporterSampleSettings
            {
                loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM,
                quality = 0.6f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
            };
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // ------------------------------------------------------------------ Textures

        /// <summary>
        /// Caustiques : deux réseaux de Voronoï (bords F2 - F1) d'échelles différentes, qui tournent en sens contraires,
        /// superposés et adoucis. Une seule couche très contrastée se lisait comme un carrelage hexagonal ; deux couches
        /// floues qui se croisent se lisent comme de la lumière qui ondule. Pavable (tore) et cyclique (phase 0 à 1).
        /// </summary>
        static Color[] CausticsFrame(int size, float phase)
        {
            Vector2[] large = CausticPoints(5, phase, 7);
            Vector2[] fine = CausticPoints(8, -2f * phase, 11);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float a = CausticEdge(p, large, 5, 1.5f);
                float b = CausticEdge(p, fine, 8, 1.7f);
                // Fond lumineux faible partout + liserés doux ; là où les deux réseaux se croisent, ça s'intensifie.
                float v = Mathf.Clamp01(0.22f + 0.45f * a + 0.3f * b + 0.35f * a * b);
                pixels[y * size + x] = new Color(v, v, v, v);
            }
            return pixels;
        }

        static Vector2[] CausticPoints(int cells, float phase, int seed)
        {
            var r = new System.Random(seed);
            var points = new Vector2[cells * cells];
            for (int i = 0; i < points.Length; i++)
            {
                var basePoint = new Vector2((i % cells + (float)r.NextDouble()) / cells, (i / cells + (float)r.NextDouble()) / cells);
                float angle = Tau * (phase * (r.Next(2) == 0 ? 1 : -1) + (float)r.NextDouble());
                points[i] = basePoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.35f / cells);
            }
            return points;
        }

        /// <summary>Intensité du liseré de Voronoï au point p (0..1), bord adouci par <paramref name="softness"/>.</summary>
        static float CausticEdge(Vector2 p, Vector2[] points, int cells, float softness)
        {
            float f1 = 9f, f2 = 9f;
            for (int i = 0; i < points.Length; i++)
            {
                float dx = Mathf.Abs(p.x - points[i].x); dx = Mathf.Min(dx, 1f - dx);
                float dy = Mathf.Abs(p.y - points[i].y); dy = Mathf.Min(dy, 1f - dy);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < f1) { f2 = f1; f1 = dist; }
                else if (dist < f2) f2 = dist;
            }
            float edge = (f2 - f1) * cells;
            return Mathf.Pow(Mathf.Clamp01(1f - edge * softness), 3f);
        }

        static Color[] Glyph(int size, int shape)
        {
            const int super = 4;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < super; sy++)
                for (int sx = 0; sx < super; sx++)
                {
                    // Coordonnées centrées dans [-1, 1].
                    float u = ((x + (sx + 0.5f) / super) / size) * 2f - 1f;
                    float v = ((y + (sy + 0.5f) / super) / size) * 2f - 1f;
                    if (InsideGlyph(shape, u, v)) inside++;
                }
                float a = inside / (float)(super * super);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            return pixels;
        }

        static bool InsideGlyph(int shape, float u, float v)
        {
            const float s = 0.8f;
            switch (shape)
            {
                case 0: return u * u + v * v <= s * s;
                case 1: return v >= -0.62f && Mathf.Abs(u) <= (0.78f - v) * 0.62f && v <= 0.78f;
                case 2: return Mathf.Abs(u) <= 0.66f && Mathf.Abs(v) <= 0.66f;
                case 3: return InsideStar(u, v + 0.06f, 0.88f, 0.38f);
                case 4: return Mathf.Abs(u) / 0.68f + Mathf.Abs(v) / 0.88f <= 1f;
                case 5: return (Mathf.Abs(u) <= 0.26f && Mathf.Abs(v) <= 0.82f) || (Mathf.Abs(v) <= 0.26f && Mathf.Abs(u) <= 0.82f);
                default: return false;
            }
        }

        static bool InsideStar(float u, float v, float outer, float inner)
        {
            var poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? outer : inner;
                poly[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            }
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > v) != (poly[j].y > v) &&
                    u < (poly[j].x - poly[i].x) * (v - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        static Color[] SoftDot(int size)
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Exp(-(u * u + v * v) * 5f) * Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            return pixels;
        }

        /// <summary>Dégradé vertical du rayon de lumière : intense au sommet (v = 1), nul en bas.</summary>
        static Color[] ShaftGradient(int width, int height)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                float a = Mathf.Pow(v, 1.6f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) * 12f));
                for (int x = 0; x < width; x++) pixels[y * width + x] = new Color(1f, 1f, 1f, a);
            }
            return pixels;
        }

        // ---------- Textures de la coque (motifs pavables)

        /// <summary>Hachage entier → [0, 1[ (bruit reproductible).</summary>
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Bruit de valeur lissé, pavable sur une période donnée (en cellules).</summary>
        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int v) => ((v % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), e = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, e, fx), fy);
        }

        static float Fbm(float u, float v, int baseCells, int seed)
        {
            float sum = 0f, amp = 0.5f;
            for (int o = 0, cells = baseCells; o < 4; o++, cells *= 2, amp *= 0.5f)
                sum += ValueNoise(u * cells, v * cells, cells, seed + o) * amp;
            return sum / 0.9375f;
        }

        delegate float Shape(float u, float v);

        /// <summary>Silhouette sombre à bords doux (alpha), dessinée par une fonction de distance signée approximative.</summary>
        static Color[] Silhouette(int width, int height, Shape shape)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f, v = (y + 0.5f) / height * 2f - 1f;
                float inside = shape(u, v);
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(inside));
            }
            return pixels;
        }

        /// <summary>Poisson tourné vers la droite (+u) : corps en fuseau, queue fourchue.</summary>
        static float FishShape(float u, float v)
        {
            float body = 1f - ((u - 0.1f) * (u - 0.1f) / 0.55f + v * v / 0.12f);
            float tailX = -(u + 0.55f);
            float tail = tailX > 0f && tailX < 0.4f ? (tailX * 1.3f - Mathf.Abs(v)) * 6f : -1f;
            return Mathf.Max(body * 6f, tail);
        }

        /// <summary>Créature géante (raie / léviathan) : grand corps ovale, nageoires, longue queue.</summary>
        static float LeviathanShape(float u, float v)
        {
            float body = 1f - ((u - 0.15f) * (u - 0.15f) / 0.3f + v * v / 0.09f);
            float fin = 1f - ((u - 0.1f) * (u - 0.1f) / 0.05f + (Mathf.Abs(v) - 0.35f) * (Mathf.Abs(v) - 0.35f) / 0.03f);
            float tailX = -(u + 0.35f);
            float tail = tailX > 0f && tailX < 0.65f ? (0.06f * (1f - tailX / 0.65f) - Mathf.Abs(v + 0.08f * Mathf.Sin(tailX * 6f))) * 25f : -1f;
            return Mathf.Max(Mathf.Max(body * 5f, fin * 4f), tail);
        }

        /// <summary>Diffuseur de plafonnier (émission) : tube clair au centre, verre strié, bords et bouts plus sombres.</summary>
        internal static Color[] DiffuserPixels(int width, int height)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / width * 2f - 1f), v = Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                float tube = 0.5f + 0.5f * Mathf.Exp(-u * u * 5f);
                float ends = 1f - 0.45f * Mathf.SmoothStep(0f, 1f, (v - 0.75f) / 0.25f);
                float ribs = 0.94f + 0.06f * Mathf.Sin((y + 0.5f) / height * Tau * 48f);
                float k = tube * ends * ribs;
                pixels[y * width + x] = new Color(k, k, k, 1f);
            }
            return pixels;
        }

        /// <summary>Liquide des cuves (émission) : clair au milieu, sombre au fond et en haut, traînées et bulles.</summary>
        internal static Color[] TankPixels(int width, int height)
        {
            var random = new System.Random(77);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                float glow = 0.3f + 0.6f * Mathf.Exp(-(v - 0.42f) * (v - 0.42f) * 9f);
                float swirl = 0.07f * Mathf.Sin(Tau * (u * 2f + 0.35f * Mathf.Sin(v * 7f))) + 0.05f * Mathf.Sin(Tau * (u * 5f - v * 1.5f));
                float k = Mathf.Clamp01(glow + swirl * glow);
                pixels[y * width + x] = new Color(k * 0.92f, k, k * 0.96f, 1f);
            }
            for (int i = 0; i < 70; i++)
            {
                float cx = (float)random.NextDouble() * width, cy = (float)random.NextDouble() * height, radius = 0.8f + 2.4f * (float)random.NextDouble();
                for (int y = Mathf.Max(0, (int)(cy - radius - 1)); y <= Mathf.Min(height - 1, (int)(cy + radius + 1)); y++)
                for (int x = (int)(cx - radius - 1); x <= (int)(cx + radius + 1); x++)
                {
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude / radius;
                    if (d > 1f) continue;
                    // Bulle : anneau clair, cœur transparent.
                    int index = y * width + ((x % width) + width) % width;
                    pixels[index] = Color.Lerp(pixels[index], Color.white, 0.15f + 0.45f * d * d);
                }
            }
            return pixels;
        }

        /// <summary>Densité des nuages : bruit fractal raccordable, étalé sur toute la plage 0..1.</summary>
        internal static Color[] CloudPixels(int size)
        {
            var random = new System.Random(2027);
            var values = new float[size * size];
            float amplitude = 1f, min = float.MaxValue, max = float.MinValue;
            for (int cells = 4; cells <= 64; cells *= 2, amplitude *= 0.52f)
            {
                var lattice = new float[cells * cells];
                for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)random.NextDouble();
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)size * cells, fy = y / (float)size * cells;
                    int ix = (int)fx, iy = (int)fy;
                    float tx = Mathf.SmoothStep(0f, 1f, fx - ix), ty = Mathf.SmoothStep(0f, 1f, fy - iy);
                    float At(int a, int b) => lattice[(b % cells) * cells + a % cells];
                    values[y * size + x] += amplitude * Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), tx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), tx), ty);
                }
            }
            foreach (float v in values) { min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
            var pixels = new Color[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                float k = (values[i] - min) / (max - min);
                pixels[i] = new Color(k, k, k, 1f);
            }
            return pixels;
        }

        /// <summary>Forme d'interface (blanc + alpha lissé), importée en sprite 9 tranches. <paramref name="distance"/> : bord signé, en pixels, négatif à l'intérieur.</summary>
        internal static Sprite UiSprite(string name, int size, int border, Func<float, float, float> distance)
        {
            string path = ArtDir + "/" + name + ".png";
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance(x + 0.5f, y + 0.5f)));
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * border;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            // Interface vue en VR, à distance variable : mipmaps, sinon les bords scintillent.
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Distance signée à un carré arrondi centré, de <paramref name="size"/> pixels de côté.</summary>
        internal static float RoundedBox(float x, float y, float size, float radius)
        {
            float qx = Mathf.Abs(x - size / 2f) - (size / 2f - 1f - radius), qy = Mathf.Abs(y - size / 2f) - (size / 2f - 1f - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        internal static Texture2D Png(string name, Color[] pixels, int width, int height, bool linearGray, bool clamp, bool normalMap = false, int maxSize = 256)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string path = ArtDir + "/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !linearGray;
            importer.alphaSource = normalMap ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !linearGray && !normalMap;
            importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = normalMap || maxSize > 256 ? 2 : 1;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ Maillage

        /// <summary>Cône ouvert (sans base) : sommet en (0,0,0), base de rayon 1 en y = -1. UV v = 1 au sommet.</summary>
        static Mesh ShaftConeMesh()
        {
            const string path = ArtDir + "/ShaftCone.asset";
            const int segments = 24;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = "ShaftCone" };
            mesh.Clear();

            var vertices = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float angle = Tau * i / segments;
                var ring = new Vector3(Mathf.Cos(angle), -1f, Mathf.Sin(angle));
                vertices[i * 2] = new Vector3(ring.x * 0.08f, 0f, ring.z * 0.08f);
                vertices[i * 2 + 1] = ring;
                uvs[i * 2] = new Vector2(i / (float)segments, 1f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 0f);
                if (i == segments) break;
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
