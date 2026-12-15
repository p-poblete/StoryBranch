using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Debug = UnityEngine.Debug;

namespace StoryBranch
{
    /// <summary>Lectura en voz alta (R9). Cada plataforma usa la voz del sistema; si no hay ninguna,
    /// el juego hace igualmente la lectura guiada con resaltado, sin audio.
    /// Cuando la plataforma lo permite (<see cref="HasWordEvents"/>), el resaltado sigue el progreso
    /// real que reporta la propia voz palabra por palabra, en vez de un ritmo estimado.</summary>
    public interface ITextToSpeech
    {
        bool HasAudio { get; }
        string Name { get; }
        /// <summary>True si <see cref="TryDequeueEvent"/> entrega el progreso real de la voz (sin estimar).</summary>
        bool HasWordEvents { get; }
        void Speak(string text, float rate, float volume);
        void Stop();
        /// <summary>Saca el próximo evento de progreso encolado desde la voz, si hay alguno.
        /// <paramref name="charIndex"/> &lt; 0 señala que la narración terminó.</summary>
        bool TryDequeueEvent(out int charIndex, out int charLength);
    }

    public static class SpeechFactory
    {
        public static ITextToSpeech Create()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return new WindowsSapiSpeech();
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            return new CommandSpeech("say", "macOS say",
                (text, rate, volume) => $"-r {Math.Round(180 * rate)} {CommandSpeech.Quote(text)}", null);
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
            if (CommandSpeech.InPath("spd-say"))
                return new CommandSpeech("spd-say", "Speech Dispatcher",
                    (text, rate, volume) =>
                        $"-l en -r {Math.Round(Math.Clamp((rate - 1f) * 100f, -100f, 100f))} " +
                        $"-o {Math.Round(Math.Clamp((volume - 1f) * 100f, -100f, 100f))} {CommandSpeech.Quote(text)}", "-C");
            return new SilentSpeech();
#else
            return new SilentSpeech();
#endif
        }
    }

    public class SilentSpeech : ITextToSpeech
    {
        public bool HasAudio => false;
        public string Name => "read-along only (no voice installed)";
        public bool HasWordEvents => false;
        public void Speak(string text, float rate, float volume) { }
        public void Stop() { }
        public bool TryDequeueEvent(out int charIndex, out int charLength) { charIndex = charLength = 0; return false; }
    }

    /// <summary>Voz mediante un comando del sistema (spd-say en Linux, say en macOS). Ninguno de los dos
    /// informa el progreso por palabra desde un proceso externo, así que el resaltado sigue siendo estimado
    /// (<see cref="ReadAlong"/>) para estas plataformas.</summary>
    public class CommandSpeech : ITextToSpeech
    {
        readonly string command;
        readonly Func<string, float, float, string> buildArgs;
        readonly string cancelArgs;
        Process current;

        public CommandSpeech(string command, string name, Func<string, float, float, string> buildArgs, string cancelArgs)
        {
            this.command = command;
            Name = name;
            this.buildArgs = buildArgs;
            this.cancelArgs = cancelArgs;
        }

        public bool HasAudio => true;
        public string Name { get; }
        public bool HasWordEvents => false;

        public void Speak(string text, float rate, float volume)
        {
            Stop();
            current = Run(buildArgs(text, rate, volume));
        }

        public bool TryDequeueEvent(out int charIndex, out int charLength) { charIndex = charLength = 0; return false; }

        public void Stop()
        {
            try
            {
                if (current != null && !current.HasExited) current.Kill();
            }
            catch (Exception) { /* el proceso ya terminó */ }
            current = null;
            if (cancelArgs != null) Run(cancelArgs);
        }

        Process Run(string args)
        {
            try
            {
                return Process.Start(new ProcessStartInfo(command, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StoryBranch] TTS «{command}» failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>Comillas al estilo de Process.Arguments: se escapan comillas y barras.</summary>
        public static string Quote(string text) =>
            "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\"";

        public static bool InPath(string exe)
        {
            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var dir in path.Split(Path.PathSeparator))
                if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, exe))) return true;
            return false;
        }
    }

    /// <summary>Windows: System.Speech vía PowerShell. El texto entra por stdin para evitar problemas de
    /// comillas; la voz reporta su propio avance palabra por palabra mediante el evento <c>SpeakProgress</c>,
    /// que la secuencia de comandos reenvía por stdout («W posición longitud» por cada palabra, «DONE» al
    /// terminar). Eso permite un resaltado sincronizado real (R9), no estimado, y elige automáticamente
    /// una voz instalada en inglés si hay más de una disponible.</summary>
    public class WindowsSapiSpeech : ITextToSpeech
    {
        Process current;
        readonly ConcurrentQueue<(int index, int length)> pending = new();
        volatile bool finished;

        public bool HasAudio => true;
        public string Name => "Windows Speech";
        public bool HasWordEvents => true;

        public void Speak(string text, float rate, float volume)
        {
            Stop();
            int sapiRate = (int)Math.Round(Math.Clamp((rate - 1f) * 10f, -10f, 10f));
            int sapiVolume = (int)Math.Round(Math.Clamp(volume * 100f, 0f, 100f));
            try
            {
                const string script =
                    "Add-Type -AssemblyName System.Speech; " +
                    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                    "$en = $s.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Culture.TwoLetterISOLanguageName -eq 'en' -and $_.Enabled } | Select-Object -First 1; " +
                    "if ($en) { $s.SelectVoice($en.VoiceInfo.Name) }; " +
                    "$s.Rate = {0}; $s.Volume = {1}; " +
                    "$s.add_SpeakProgress({{ param($snd, $e) Write-Output (\"W {{0}} {{1}}\" -f $e.CharacterPosition, $e.CharacterCount) }}); " +
                    "$s.Speak([Console]::In.ReadToEnd()); Write-Output 'DONE'";
                string command = string.Format(script, sapiRate, sapiVolume);

                current = new Process
                {
                    StartInfo = new ProcessStartInfo("powershell", "-NoProfile -Command \"" + command.Replace("\"", "\\\"") + "\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true
                    },
                    EnableRaisingEvents = true
                };
                while (pending.TryDequeue(out _)) { }
                finished = false;
                current.OutputDataReceived += OnLine;
                current.Start();
                current.BeginOutputReadLine();
                current.StandardInput.Write(text);
                current.StandardInput.Close();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StoryBranch] Windows TTS failed: {ex.Message}");
                finished = true;
            }
        }

        void OnLine(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            if (e.Data == "DONE") { finished = true; return; }
            var parts = e.Data.Split(' ');
            if (parts.Length == 3 && parts[0] == "W" &&
                int.TryParse(parts[1], out var pos) && int.TryParse(parts[2], out var len))
                pending.Enqueue((pos, len));
        }

        public bool TryDequeueEvent(out int charIndex, out int charLength)
        {
            if (pending.TryDequeue(out var cue))
            {
                charIndex = cue.index;
                charLength = cue.length;
                return true;
            }
            if (finished)
            {
                charIndex = -1;
                charLength = 0;
                finished = false; // un solo aviso de fin por reproducción
                return true;
            }
            charIndex = charLength = 0;
            return false;
        }

        public void Stop()
        {
            try
            {
                if (current != null && !current.HasExited) current.Kill();
            }
            catch (Exception) { /* ya terminó */ }
            current = null;
            while (pending.TryDequeue(out _)) { }
            finished = false;
        }
    }

    /// <summary>Calcula los tiempos de cada palabra para el resaltado sincronizado cuando la plataforma
    /// no informa el progreso real (<see cref="ITextToSpeech.HasWordEvents"/> en falso): Linux, macOS o
    /// sin voz instalada. La sincronía se estima a partir de la velocidad (palabras por minuto) y las pausas.</summary>
    public static class ReadAlong
    {
        public const float WordsPerMinute = 165f;
        static readonly Regex Word = new(@"\S+", RegexOptions.Compiled);

        public readonly struct Cue
        {
            public readonly int Start;
            public readonly int Length;
            public readonly float Duration;

            public Cue(int start, int length, float duration)
            {
                Start = start;
                Length = length;
                Duration = duration;
            }
        }

        public static List<Cue> Build(string text, float rate)
        {
            var cues = new List<Cue>();
            if (string.IsNullOrEmpty(text)) return cues;
            float perWord = 60f / (WordsPerMinute * Math.Max(0.25f, rate));
            foreach (Match m in Word.Matches(text))
            {
                string w = m.Value;
                float d = perWord * (0.6f + 0.08f * Math.Min(w.Length, 12));
                char last = w[w.Length - 1];
                if (last is '.' or '!' or '?' or '»' or '"' or '”') d += 0.35f / rate;
                else if (last is ',' or ';' or ':' or '—') d += 0.15f / rate;
                cues.Add(new Cue(m.Index, m.Length, d));
            }
            return cues;
        }

        /// <summary>Busca, a partir de una posición de carácter reportada por la voz (que puede no coincidir
        /// exactamente con un límite de palabra de TextMeshPro), la palabra que la contiene.</summary>
        public static bool FindWordAt(string text, int charIndex, out int start, out int length)
        {
            start = length = 0;
            if (string.IsNullOrEmpty(text) || charIndex < 0 || charIndex >= text.Length) return false;
            foreach (Match m in Word.Matches(text))
            {
                if (charIndex >= m.Index && charIndex < m.Index + m.Length)
                {
                    start = m.Index;
                    length = m.Length;
                    return true;
                }
                if (m.Index > charIndex) break;
            }
            return false;
        }

        public static string Highlight(string text, int start, int length, string color) =>
            text.Substring(0, start) + $"<mark={color}>" + text.Substring(start, length) + "</mark>" + text.Substring(start + length);
    }
}
