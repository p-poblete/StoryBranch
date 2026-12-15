using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace StoryBranch
{
    /// <summary>Narración pregrabada de una escena, con el segundo en que empieza cada palabra del texto.</summary>
    [Serializable]
    public class NarrationClip
    {
        /// <summary>Nodo y nivel, p. ej. «E1-01_B1»: también es el nombre del archivo de audio.</summary>
        public string id;
        /// <summary>Texto que se grabó. Si la escena cambia, la grabación deja de usarse.</summary>
        public string text;
        public float[] starts;
    }

    /// <summary>Lectura en voz alta (R9). Una sola voz neuronal para todo el juego, igual en cualquier
    /// plataforma y sin voces instaladas. El audio lo genera <c>tools/generar_voz.py</c>.</summary>
    public static class Narration
    {
        [Serializable]
        class Catalog { public List<NarrationClip> clips = new(); }

        static Dictionary<string, NarrationClip> clips;

        /// <summary>La grabación de la escena, o null si no existe o se hizo con otro texto.</summary>
        public static NarrationClip Find(string nodeId, string level, string text)
        {
            if (clips == null)
            {
                clips = new Dictionary<string, NarrationClip>();
                var json = Resources.Load<TextAsset>("Narration/timings");
                if (json != null)
                    foreach (var c in JsonUtility.FromJson<Catalog>(json.text).clips) clips[c.id] = c;
            }
            return clips.TryGetValue($"{nodeId}_{level}", out var clip) && clip.text == text ? clip : null;
        }

        public static AudioClip LoadAudio(NarrationClip clip) => Resources.Load<AudioClip>("Narration/" + clip.id);

        /// <summary>Cambia la velocidad sin cambiar el tono: solapa fragmentos de la onda eligiendo, para
        /// cada uno, el desplazamiento que mejor continúa el anterior (WSOLA). Audio mono.</summary>
        public static float[] Stretch(float[] input, int sampleRate, float rate)
        {
            int half = sampleRate / 50, seek = sampleRate / 100; // ventanas de 40 ms, búsqueda de ±10 ms
            if (Mathf.Approximately(rate, 1f) || input.Length < 4 * half) return input;

            var output = new float[(int)(input.Length / rate)];
            Array.Copy(input, output, half);
            int previous = 0;
            for (int at = half; at + half <= output.Length; at += half)
            {
                int natural = previous + half; // continuación exacta del fragmento anterior
                int target = (int)(at * rate);
                if (natural + half > input.Length || target + half > input.Length) break;

                int best = target;
                float bestScore = float.NegativeInfinity;
                int last = Math.Min(target + seek, input.Length - half);
                for (int candidate = Math.Max(0, target - seek); candidate <= last; candidate += 2)
                {
                    float dot = 0, energy = 1e-6f;
                    for (int i = 0; i < half; i += 4)
                    {
                        dot += input[natural + i] * input[candidate + i];
                        energy += input[candidate + i] * input[candidate + i];
                    }
                    float score = dot / Mathf.Sqrt(energy);
                    if (score > bestScore) { bestScore = score; best = candidate; }
                }
                for (int i = 0; i < half; i++)
                {
                    float mix = .5f - .5f * Mathf.Cos(Mathf.PI * i / half);
                    output[at + i] = input[natural + i] * (1 - mix) + input[best + i] * mix;
                }
                previous = best;
            }
            return output;
        }
    }

    public static class ReadAlong
    {
        static readonly Regex Word = new(@"\S+", RegexOptions.Compiled);

        public static MatchCollection Words(string text) => Word.Matches(text ?? string.Empty);

        /// <summary>Índice de la palabra que suena en ese segundo de la grabación (a velocidad 1).</summary>
        public static int WordAt(float[] starts, float time)
        {
            int i = Array.BinarySearch(starts, time);
            if (i < 0) i = ~i - 1;
            while (i + 1 < starts.Length && starts[i + 1] <= time) i++;
            return Math.Max(0, i);
        }

        /// <summary>Palabra que se está narrando: letra amarilla subrayada, para que destaque sobre el panel oscuro.</summary>
        public static string HighlightSpoken(string text, int start, int length) =>
            text.Substring(0, start) + "<mark=#FFC83C48><color=#FFE14D><u>" + text.Substring(start, length) +
            "</u></color></mark>" + text.Substring(start + length);

        public static string Highlight(string text, int start, int length, string color) =>
            text.Substring(0, start) + $"<mark={color}>" + text.Substring(start, length) + "</mark>" + text.Substring(start + length);
    }
}
