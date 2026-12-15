using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace StoryBranch
{
    /// <summary>Consulta de palabras con costo en puntos de lectura (R8).</summary>
    public class GlossaryService
    {
        public const int PointsFirstTry = 10;
        public const int PointsAfterReread = 5;

        readonly StoryEngine engine;
        readonly ComprehensionModel model;
        readonly StoryEvents events;

        public int Points { get; set; }
        public int RunLookups { get; set; }

        public GlossaryService(StoryEngine engine, ComprehensionModel model, StoryEvents events)
        {
            this.engine = engine;
            this.model = model;
            this.events = events;
            events.QuestionAnswered += r =>
            {
                if (r.Outcome == AnswerOutcome.FirstTry) Points += PointsFirstTry;
                else if (r.Outcome == AnswerOutcome.AfterReread) Points += PointsAfterReread;
            };
        }

        /// <summary>Busca la entrada para una palabra pulsada: primero por palabra o forma exacta;
        /// después, expresiones de varias palabras que contengan esa palabra y aparezcan en el texto actual.</summary>
        public GlossaryEntry Find(string rawWord)
        {
            if (engine.Episode == null || string.IsNullOrWhiteSpace(rawWord)) return null;
            string word = Normalize(rawWord);
            if (word.Length == 0) return null;

            foreach (var g in engine.Episode.glossary)
                foreach (var form in FormsOf(g))
                    if (form == word) return g;

            var textWords = Words(engine.CurrentText);
            foreach (var g in engine.Episode.glossary)
                foreach (var form in FormsOf(g))
                {
                    var phrase = form.Split(' ');
                    if (phrase.Length > 1 && Array.IndexOf(phrase, word) >= 0 && PhraseIn(textWords, phrase)) return g;
                }
            return null;
        }

        static IEnumerable<string> FormsOf(GlossaryEntry g)
        {
            yield return Normalize(g.word);
            if (g.forms == null) yield break;
            foreach (var f in g.forms) yield return Normalize(f);
        }

        /// <summary>True si alguna forma de la entrada aparece en el texto: palabra completa o expresión
        /// con hasta <see cref="MaxPhraseGap"/> palabras intercaladas («left you on read»).</summary>
        public static bool AppearsIn(GlossaryEntry g, string rawText)
        {
            var textWords = Words(rawText);
            foreach (var form in FormsOf(g))
                if (form.Length > 0 && PhraseIn(textWords, form.Split(' '))) return true;
            return false;
        }

        public const int MaxPhraseGap = 2;

        static string[] Words(string raw) => Normalize(raw ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        static bool PhraseIn(string[] text, string[] phrase)
        {
            if (phrase.Length == 0) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != phrase[0]) continue;
                int pos = i, k = 1;
                while (k < phrase.Length)
                {
                    int found = -1;
                    for (int j = pos + 1; j < text.Length && j <= pos + 1 + MaxPhraseGap; j++)
                        if (text[j] == phrase[k]) { found = j; break; }
                    if (found < 0) break;
                    pos = found;
                    k++;
                }
                if (k == phrase.Length) return true;
            }
            return false;
        }

        public int CostOf(GlossaryEntry g) => model.NeedsSupport ? Mathf.CeilToInt(g.cost / 2f) : g.cost;

        /// <summary>Entradas del glosario presentes en el texto actual (para la navegación con mando).</summary>
        public List<GlossaryEntry> EntriesInCurrentText()
        {
            var list = new List<GlossaryEntry>();
            if (engine.Episode == null) return list;
            foreach (var g in engine.Episode.glossary)
                if (AppearsIn(g, engine.CurrentText)) list.Add(g);
            return list;
        }

        public bool TryLookUp(GlossaryEntry g, out int cost)
        {
            cost = g == null ? 0 : CostOf(g);
            if (g == null) return false;
            if (Points < cost) return false;
            Points -= cost;
            RunLookups++;
            events.RaiseWordLookedUp(g, cost);
            return true;
        }

        public static string Normalize(string s)
        {
            var decomposed = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char ch in decomposed)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                else if (ch == '\'' || ch == '\u2019') continue; // don't → dont
                else sb.Append(' ');
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    /// <summary>Señales ocultas de temporada (doc 01 tabla 2): se notan pulsando su fragmento en el texto.
    /// Persisten entre partidas y alimentan el logro «Season detective».</summary>
    public class SignalTracker
    {
        public const int TotalSignals = 5;
        public HashSet<int> Found { get; } = new();
        public event Action<int> SignalFound;

        public bool TryNotice(NodeData node, string clickedWord)
        {
            if (node == null || node.signal <= 0 || string.IsNullOrEmpty(node.signalText)) return false;
            if (Found.Contains(node.signal)) return false;
            string word = GlossaryService.Normalize(clickedWord);
            if (word.Length == 0) return false;
            string phrase = " " + GlossaryService.Normalize(node.signalText) + " ";
            if (!phrase.Contains(" " + word + " ")) return false;
            Found.Add(node.signal);
            SignalFound?.Invoke(node.signal);
            return true;
        }
    }

    /// <summary>Galería de finales coleccionables (R11), suscrita al bus.</summary>
    public class EndingCollection
    {
        public HashSet<string> Unlocked { get; } = new();
        public event Action<EndingData> NewEnding;

        public void Bind(StoryEvents events) => events.EndingReached += (ep, end) =>
        {
            if (end != null && Unlocked.Add(end.id)) NewEnding?.Invoke(end);
        };

        public bool HasAll(EpisodeData ep) => ep.endings.TrueForAll(e => Unlocked.Contains(e.id));
    }

    /// <summary>Puntuación por calidad de decisiones (doc 05 §4.2), suscrita al bus.</summary>
    public class ScoreKeeper
    {
        readonly VariableStore vars;
        public Dictionary<string, float> Best { get; } = new();
        public float LastScore { get; private set; }

        public ScoreKeeper(VariableStore vars) => this.vars = vars;

        public void Bind(StoryEvents events) => events.EndingReached += (ep, end) =>
        {
            LastScore = Compute(ep.score, vars);
            if (!Best.TryGetValue(ep.id, out var best) || LastScore > best) Best[ep.id] = LastScore;
        };

        public static float Compute(ScoreFormula formula, VariableStore vars)
        {
            float total = 0;
            foreach (var t in formula.terms) total += t.weight * (vars.Get(t.variable) - t.reference);
            return Mathf.Round(total * 100f) / 100f;
        }
    }

    /// <summary>Registro visible de decisiones (R13): qué elegiste, qué cambió y qué entendiste.</summary>
    public class DecisionLog
    {
        public List<DecisionEntry> Entries { get; set; } = new();
        readonly VariableStore vars;
        readonly Dictionary<string, float> pendingChanges = new(); // suma por variable

        public DecisionLog(VariableStore vars) => this.vars = vars;

        string DescribeChanges() =>
            string.Join(", ", pendingChanges.Select(c => $"{c.Key} {(c.Value > 0 ? "+" : "")}{c.Value:0.##}"));

        /// <summary>Qué variables visibles decidieron un corte, con su valor y su límite. Si también intervino
        /// una variable oculta que no se cumplía, esa puerta se omite para no dar una explicación falsa.</summary>
        string DescribeCut(NodeData cut)
        {
            var reasons = new List<string>();
            foreach (var gate in cut.gates)
            {
                bool opens = ConditionEvaluator.All(gate.conditions, vars);
                var visible = gate.conditions.Where(c => vars.GetDef(c.variable) is { visible: true }).ToList();
                if (ConditionEvaluator.All(gate.conditions.Except(visible), vars))
                    reasons.AddRange(visible.Where(c => opens || !ConditionEvaluator.Evaluate(c, vars)).Select(c =>
                        $"{vars.GetDef(c.variable).label} was {vars.Get(c.variable):0.##} (the limit was {c.value:0.##})"));
                if (opens) break;
            }
            return string.Join(", ", reasons.Distinct());
        }

        public void Bind(StoryEvents events)
        {
            events.EpisodeStarted += _ => pendingChanges.Clear();
            events.VariableChanged += (name, before, after) =>
            {
                var def = vars.GetDef(name);
                if (def != null && !def.visible) return; // la conformidad se revela al final, no en el registro
                string label = def?.label ?? name;
                pendingChanges[label] = pendingChanges.GetValueOrDefault(label) + after - before;
            };
            events.ChoiceMade += (node, choice) =>
            {
                Entries.Add(new DecisionEntry
                {
                    nodeId = node.id,
                    heading = node.heading,
                    text = choice.text,
                    detail = pendingChanges.Count > 0 ? DescribeChanges() : "no visible changes"
                });
                pendingChanges.Clear();
            };
            events.NodeEntered += node =>
            {
                // Reglas que cobran sin que el jugador pulse nada (drenaje, cortes).
                if (pendingChanges.Count > 0)
                    Entries.Add(new DecisionEntry
                    {
                        nodeId = node.id,
                        heading = node.heading,
                        text = "Without any decision from you",
                        detail = DescribeChanges()
                    });
                pendingChanges.Clear();

                string reason = node.type == NodeTypes.Cut ? DescribeCut(node) : "";
                if (reason.Length > 0)
                    Entries.Add(new DecisionEntry
                    {
                        nodeId = node.id,
                        heading = node.heading,
                        text = "Your earlier choices decided what came next",
                        detail = reason
                    });
            };
            events.QuestionAnswered += r => Entries.Add(new DecisionEntry
            {
                nodeId = r.Question.id,
                heading = "Reading",
                text = r.Question.prompt,
                detail = r.Outcome switch
                {
                    AnswerOutcome.FirstTry => "understood on the first try",
                    AnswerOutcome.AfterReread => "understood after rereading",
                    _ => "misunderstood: this may close options later"
                },
                isQuestion = true
            });
        }
    }
}
