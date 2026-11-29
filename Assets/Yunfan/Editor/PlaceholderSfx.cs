using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yunfan.EditorTools
{
    public static class PlaceholderSfx
    {
        public const string AudioFolder = "Assets/Yunfan/Audio";
        public const string ResourceFolder = "Assets/Yunfan/Resources/Yunfan";
        const int Rate = 44100;

        static System.Random rng;

        public static AudioClip Get(string name)
        {
            bool resource = name == "sfx_error" || name == "sfx_info";
            string path = (resource ? ResourceFolder : AudioFolder) + "/" + name + ".wav";
            // a recorded sound of the same name wins over the generated one
            foreach (var ext in new[] { ".ogg", ".mp3", ".aif", ".wav" })
            {
                string file = (resource ? ResourceFolder : AudioFolder) + "/" + name + ext;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(file);
                if (clip == null) continue;
                var importer = (AudioImporter)AssetImporter.GetAtPath(file);
                var settings = importer.defaultSampleSettings;
                if (clip.length > 20f && settings.loadType != AudioClipLoadType.Streaming)
                {
                    // long music is not unpacked into memory
                    settings.loadType = AudioClipLoadType.Streaming;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(file);
                }
                return clip;
            }

            rng = new System.Random(name.GetHashCode());
            float[] data = Synthesise(name);
            if (data == null)
            {
                Debug.LogError("[Sfx] unknown sound " + name);
                return null;
            }
            WriteWav(path, data);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var made = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (made == null) Debug.LogError("[Sfx] failed to import " + path);
            return made;
        }

        static float[] Synthesise(string name)
        {
            switch (name)
            {
                case "sfx_knock": return Mix(Tone(0.09f, 190f, 40f, 0.9f), Noise(0.04f, 80f, 0.5f, 0.6f));
                case "sfx_page": return Noise(0.18f, 16f, 0.3f, 0.5f);
                case "sfx_click": return Mix(Tone(0.05f, 1400f, 60f, 0.5f), Noise(0.03f, 90f, 0.5f, 1f));
                case "sfx_switch": return Mix(Tone(0.06f, 700f, 50f, 0.6f), Noise(0.04f, 70f, 0.6f, 0.6f));
                case "sfx_ding": return Mix(Tone(0.7f, 880f, 6f, 0.45f), Tone(0.7f, 1320f, 8f, 0.25f));
                case "sfx_done": return Concat(Tone(0.14f, 660f, 10f, 0.45f), Tone(0.14f, 880f, 10f, 0.45f), Tone(0.5f, 1320f, 6f, 0.45f));
                case "sfx_sparkle": return Concat(Tone(0.08f, 1568f, 14f, 0.35f), Tone(0.08f, 2093f, 14f, 0.35f), Tone(0.08f, 2637f, 14f, 0.35f), Tone(0.4f, 3136f, 8f, 0.35f));
                case "sfx_chop": return Mix(Tone(0.12f, 160f, 35f, 0.8f), Noise(0.06f, 60f, 0.5f, 0.5f));
                case "sfx_splash": return Noise(0.35f, 9f, 0.6f, 0.25f);
                case "sfx_scrub": return Noise(0.16f, 14f, 0.35f, 0.7f);
                case "sfx_stir": return Noise(0.3f, 8f, 0.4f, 0.12f);
                case "sfx_ignite": return Mix(Noise(0.45f, 5f, 0.6f, 0.08f), Tone(0.04f, 2000f, 80f, 0.4f));
                case "sfx_door": return Mix(Tone(0.25f, 90f, 14f, 0.8f), Noise(0.1f, 30f, 0.3f, 0.2f));
                case "sfx_error": return Concat(Buzz(0.12f, 196f, 0.35f), Buzz(0.2f, 147f, 0.35f));
                case "sfx_info": return Tone(0.25f, 740f, 12f, 0.35f);
                case "loop_water": return Loop(Noise(1.6f, 0f, 0.5f, 0.9f));
                case "loop_flame": return Loop(Noise(1.6f, 0f, 0.7f, 0.04f));
                case "loop_pour": return Loop(Noise(1.2f, 0f, 0.4f, 0.5f));
                case "loop_salt": return Loop(Grains(1.0f, 40, 0.5f));
                case "loop_whistle": return Whistle(1.0f, 2400f, 0.4f);
                case "sfx_strike": return Noise(0.25f, 14f, 0.6f, 0.9f);
                case "sfx_sweep": return Noise(0.3f, 9f, 0.35f, 0.5f);
                case "sfx_spray": return Noise(0.35f, 7f, 0.4f, 1f);
                case "sfx_slide": return Noise(1.4f, 1.5f, 0.6f, 0.03f);
                case "sfx_chime": return Mix(Tone(2.2f, 196f, 1.6f, 0.5f), Tone(2.2f, 392f, 2.2f, 0.25f), Tone(2.2f, 494f, 3f, 0.12f));
                case "loop_embers": return Loop(Grains(2.2f, 14, 0.5f));
                case "radio_tune_a": return Melody(0.3f, 392f, 494f, 587f, 494f, 440f, 523f, 659f, 523f);
                case "radio_tune_b": return Melody(0.45f, 330f, 262f, 294f, 247f, 262f, 220f);
                case "radio_static": return Mix(Loop(Noise(4.4f, 0f, 0.25f, 0.9f)), Concat(new float[Rate / 2],
                    Morse(0.1f), Morse(0.1f), Morse(0.1f), Morse(0.3f), Morse(0.3f), Morse(0.3f), Morse(0.1f), Morse(0.1f), Morse(0.1f)));
                case "sfx_unlock": return Concat(Mix(Tone(0.08f, 300f, 40f, 0.7f), Noise(0.05f, 60f, 0.5f, 0.8f)), new float[Rate / 12], Mix(Tone(0.2f, 120f, 18f, 0.9f), Noise(0.08f, 40f, 0.4f, 0.3f)));
                case "sfx_beep": return Buzz(0.08f, 1200f, 0.3f);
                case "sfx_creak": return Mix(Buzz(0.5f, 83f, 0.35f), Buzz(0.5f, 131f, 0.2f), Noise(0.5f, 3f, 0.25f, 0.05f));
                case "sfx_power": return Mix(Buzz(0.9f, 100f, 0.3f), Tone(0.9f, 200f, 2f, 0.2f), Noise(0.06f, 60f, 0.6f, 0.8f));
                case "music_box": return Melody(0.42f, 1047f, 1319f, 1568f, 1319f, 1175f, 1397f, 1760f, 1397f, 1047f, 1319f, 1568f, 2093f, 1760f, 1568f, 1319f, 1047f);
                case "music_calm": return Loop(Melody(0.6f, 262f, 330f, 392f, 330f, 349f, 440f, 392f, 330f, 294f, 349f, 330f, 262f, 247f, 294f, 262f, 262f, 262f));
                case "music_tense": return Loop(Mix(Buzz(9.8f, 55f, 0.3f), Buzz(9.8f, 58.3f, 0.25f),
                    Concat(new float[Rate], Tone(2f, 466f, 2f, 0.14f), new float[Rate], Tone(2f, 440f, 2f, 0.14f), new float[Rate / 2], Tone(2.2f, 311f, 1.5f, 0.14f))));
                default: return null;
            }
        }

        // ---------------------------------------------------------- generators

        static float[] Tone(float seconds, float hz, float decay, float gain)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-decay * t) * gain * Mathf.Min(1f, t * 400f);
            }
            return d;
        }

        static float[] Melody(float noteSeconds, params float[] notes)
        {
            var parts = new float[notes.Length][];
            for (int i = 0; i < notes.Length; i++)
                parts[i] = Mix(Tone(noteSeconds, notes[i], 5f, 0.3f), Tone(noteSeconds, notes[i] * 2f, 7f, 0.1f));
            return Concat(parts);
        }

        // one beep and the gap after it
        static float[] Morse(float seconds)
        {
            return Concat(Buzz(seconds, 700f, 0.3f), new float[Rate / 10]);
        }

        static float[] Buzz(float seconds, float hz, float gain)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float s = Mathf.Sin(2f * Mathf.PI * hz * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * hz * 3f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * hz * 5f * t);
                float env = Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (seconds - t) * 100f);
                d[i] = s * env * gain * 0.6f;
            }
            return d;
        }

        static float[] Noise(float seconds, float decay, float gain, float brightness)
        {
            var d = new float[(int)(seconds * Rate)];
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * Mathf.Clamp01(brightness);
                float level = brightness < 0.3f ? lp * (1f + (0.3f - brightness) * 12f) : lp;
                d[i] = Mathf.Clamp(level, -1f, 1f) * Mathf.Exp(-decay * t) * gain * Mathf.Min(1f, t * 300f);
            }
            return d;
        }

        static float[] Grains(float seconds, int count, float gain)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int g = 0; g < count; g++)
            {
                int start = rng.Next(0, d.Length - 400);
                float amp = gain * (0.4f + 0.6f * (float)rng.NextDouble());
                for (int i = 0; i < 300; i++)
                    d[start + i] += (float)(rng.NextDouble() * 2.0 - 1.0) * amp * Mathf.Exp(-i / 40f);
            }
            return d;
        }

        static float[] Whistle(float seconds, float hz, float gain)
        {
            var d = new float[(int)(seconds * Rate)];
            double phase = 0;
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                // Whole numbers of vibrato cycles so the loop point is seamless enough.
                float f = hz * (1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 6f * t));
                phase += 2.0 * Math.PI * f / Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.6f;
                d[i] = ((float)Math.Sin(phase) * 0.8f + (float)Math.Sin(phase * 2.0) * 0.15f + lp * 0.12f) * gain;
            }
            return Loop(d);
        }

        static float[] Loop(float[] d)
        {
            int fade = Rate / 5;
            int len = d.Length - fade;
            var o = new float[len];
            for (int i = 0; i < len; i++)
            {
                if (i < fade)
                {
                    float k = (float)i / fade;
                    o[i] = d[i] * k + d[len + i] * (1f - k);
                }
                else o[i] = d[i];
            }
            return o;
        }

        static float[] Mix(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n = Mathf.Max(n, p.Length);
            var o = new float[n];
            foreach (var p in parts)
                for (int i = 0; i < p.Length; i++) o[i] += p[i];
            return o;
        }

        static float[] Concat(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n += p.Length;
            var o = new float[n];
            int at = 0;
            foreach (var p in parts)
            {
                Array.Copy(p, 0, o, at, p.Length);
                at += p.Length;
            }
            return o;
        }

        static void WriteWav(string assetPath, float[] samples)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            using (var w = new BinaryWriter(File.Create(assetPath)))
            {
                int bytes = samples.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);      // PCM
                w.Write((short)1);      // mono
                w.Write(Rate);
                w.Write(Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                foreach (float s in samples)
                    w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32000f));
            }
        }
    }
}
