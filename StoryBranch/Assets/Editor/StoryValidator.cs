using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StoryBranch.EditorTools
{
    public class ValidationReport
    {
        public readonly List<string> Errors = new();
        public readonly List<string> Warnings = new();
        public void Error(string m) => Errors.Add(m);
        public void Warn(string m) => Warnings.Add(m);
    }

    /// <summary>Valida las historias JSON. Los errores impiden publicar; las advertencias señalan contenido incompleto.</summary>
    public static class StoryValidator
    {
        public const string ContentFolder = "Assets/Resources/Historias";
        static readonly HashSet<string> Levels = new() { "B1", "B2" };
        static readonly HashSet<string> Gates = new() { QuestionGates.Any, QuestionGates.Correct, QuestionGates.Wrong };
        static readonly HashSet<string> Tones = new() { "agridulce", "trampa", "negro" };

        [MenuItem("StoryBranch/Validar historias")]
        public static void ValidateMenu()
        {
            int errors = ValidateAll(out string report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Validar historias", errors == 0 ? "Sin errores." : $"{errors} errores. Ver la consola.", "OK");
        }

        /// <summary>Uso en batch: -executeMethod StoryBranch.EditorTools.StoryValidator.RunBatch</summary>
        public static void RunBatch()
        {
            int errors = ValidateAll(out string report);
            Debug.Log(report);
            EditorApplication.Exit(errors == 0 ? 0 : 1);
        }

        public static List<EpisodeData> LoadFolder(out List<string> loadErrors)
        {
            loadErrors = new List<string>();
            var list = new List<EpisodeData>();
            foreach (var path in Directory.GetFiles(ContentFolder, "*.json").OrderBy(p => p))
            {
                var ep = StoryRepository.Parse(File.ReadAllText(path), path);
                if (ep == null) loadErrors.Add($"{path}: no se pudo leer");
                else list.Add(ep);
            }
            return list;
        }

        public static int ValidateAll(out string report)
        {
            var lines = new List<string>();
            var episodes = LoadFolder(out var loadErrors);
            int errors = loadErrors.Count;
            lines.AddRange(loadErrors.Select(e => "✗ " + e));

            var ids = new HashSet<string>();
            foreach (var ep in episodes)
            {
                var r = Validate(ep);
                if (!ids.Add(ep.id)) r.Error($"id de episodio repetido entre archivos: {ep.id}");
                errors += r.Errors.Count;
                string head = r.Errors.Count == 0
                    ? $"✓ {ep.id} «{ep.title}»: {ep.nodes.Count} nodos, {ep.questions.Count} preguntas, {ep.endings.Count} finales, {ep.glossary.Count} entradas de glosario"
                    : $"✗ {ep.id}: {r.Errors.Count} errores";
                lines.Add(head);
                lines.AddRange(r.Errors.Select(e => "  ERROR " + e));
                lines.AddRange(r.Warnings.Select(w => "  aviso " + w));
            }
            report = "[StoryBranch] Validación de historias\n" + string.Join("\n", lines);
            return errors;
        }

        public static ValidationReport Validate(EpisodeData ep)
        {
            var r = new ValidationReport();
            if (string.IsNullOrEmpty(ep.title)) r.Error("falta title");
            if (ep.contentVersion <= 0) r.Error("contentVersion debe ser ≥ 1");
            if (ep.language != "en") r.Warn($"language «{ep.language}»: el juego está en inglés");

            var vars = new HashSet<string>();
            foreach (var v in ep.variables)
            {
                if (!vars.Add(v.name)) r.Error($"variable repetida: {v.name}");
                if (v.min > v.max) r.Error($"variable {v.name}: min > max");
                if (v.initial < v.min || v.initial > v.max) r.Error($"variable {v.name}: valor inicial fuera de rango");
                if (v.visible && string.IsNullOrEmpty(v.label)) r.Warn($"variable visible {v.name} sin label");
            }

            var nodeIds = new HashSet<string>();
            foreach (var n in ep.nodes)
                if (!nodeIds.Add(n.id)) r.Error($"nodo repetido: {n.id}");

            var questionIds = new HashSet<string>();
            foreach (var q in ep.questions) ValidateQuestion(q, questionIds, r);

            var endingIds = new HashSet<string>();
            foreach (var e in ep.endings)
            {
                if (!endingIds.Add(e.id)) r.Error($"final repetido: {e.id}");
                if (!Tones.Contains(e.tone)) r.Error($"final {e.id}: tono desconocido «{e.tone}»");
                if (string.IsNullOrEmpty(e.title)) r.Error($"final {e.id}: sin título");
            }

            if (ep.GetNode(ep.startNode) == null) r.Error($"startNode inexistente: {ep.startNode}");

            foreach (var n in ep.nodes) ValidateNode(ep, n, vars, nodeIds, questionIds, r);
            ValidateFragments(ep, r);
            ValidateReachability(ep, nodeIds, r);
            ValidateGlossary(ep, r);
            ValidateScore(ep, vars, r);
            return r;
        }

        static void ValidateQuestion(QuestionData q, HashSet<string> ids, ValidationReport r)
        {
            if (!ids.Add(q.id)) r.Error($"pregunta repetida: {q.id}");
            if (string.IsNullOrWhiteSpace(q.prompt)) r.Error($"{q.id}: sin enunciado");
            if (q.options.Count < 2) r.Error($"{q.id}: menos de dos alternativas");
            if (q.options.Count != q.options.Distinct().Count()) r.Error($"{q.id}: alternativas repetidas");
            if (q.correct < 0 || q.correct >= q.options.Count) r.Error($"{q.id}: índice de respuesta correcta fuera de rango");
            if (!Levels.Contains(q.level)) r.Error($"{q.id}: nivel MCER desconocido «{q.level}»");
            if (string.IsNullOrWhiteSpace(q.explanation)) r.Error($"{q.id}: sin explicación (R10)");
            if (q.fragments.Count == 0) r.Error($"{q.id}: sin fragmento justificativo (R10)");
            foreach (var f in q.fragments)
                if (!Levels.Contains(f.level)) r.Error($"{q.id}: fragmento con nivel desconocido «{f.level}»");
        }

        static void ValidateNode(EpisodeData ep, NodeData n, HashSet<string> vars, HashSet<string> nodeIds,
            HashSet<string> questionIds, ValidationReport r)
        {
            void Target(string from, string target, string what)
            {
                if (string.IsNullOrEmpty(target)) r.Error($"{from}: {what} vacío");
                else if (!nodeIds.Contains(target)) r.Error($"{from}: {what} apunta a nodo inexistente «{target}»");
            }

            void Vars(string from, IEnumerable<Condition> conds, IEnumerable<Effect> effects)
            {
                foreach (var c in conds ?? Enumerable.Empty<Condition>())
                {
                    if (!vars.Contains(c.variable)) r.Error($"{from}: condición sobre variable no declarada «{c.variable}»");
                    if (!ConditionEvaluator.IsKnownOperator(c.op)) r.Error($"{from}: operador desconocido «{c.op}»");
                }
                foreach (var e in effects ?? Enumerable.Empty<Effect>())
                {
                    if (!vars.Contains(e.variable)) r.Error($"{from}: efecto sobre variable no declarada «{e.variable}»");
                    if (e.conditions != null && e.conditions.Count > 0) Vars(from + " (efecto condicional)", e.conditions, null);
                }
            }

            if (string.IsNullOrEmpty(n.heading)) r.Warn($"{n.id}: sin heading");
            if (!string.IsNullOrEmpty(n.questionId) && !questionIds.Contains(n.questionId)) r.Error($"{n.id}: pregunta inexistente {n.questionId}");
            Vars(n.id, null, n.onEnter);

            foreach (var t in n.texts)
            {
                if (!Levels.Contains(t.level)) r.Error($"{n.id}: texto con nivel desconocido «{t.level}»");
                if (string.IsNullOrWhiteSpace(t.body)) r.Error($"{n.id}: texto {t.level} vacío");
                if (t.body != null && (t.body.Contains('<') || t.body.Contains('>')))
                    r.Error($"{n.id}: el texto {t.level} contiene < o >, que se interpretarían como etiquetas");
                if (t.lines != null && t.lines.Count > 0)
                {
                    if (t.body != TextVariant.Compose(t.lines))
                        r.Error($"{n.id}: el body {t.level} no coincide con su guion (lines)");
                    foreach (var line in t.lines)
                        if (string.IsNullOrWhiteSpace(line.text)) r.Error($"{n.id}: línea vacía en el guion {t.level}");
                }
            }
            if (n.texts.Count != n.texts.Select(t => t.level).Distinct().Count()) r.Error($"{n.id}: nivel de texto repetido");
            if (n.type != NodeTypes.Cut)
            {
                if (!n.HasLevel("B1")) r.Error($"{n.id}: falta el texto B1 (es la versión de respaldo)");
                if (!n.HasLevel("B2")) r.Warn($"{n.id}: sin versión B2 (R7 usará B1)");
            }

            if (n.signal != 0)
            {
                if (n.signal < 1 || n.signal > SignalTracker.TotalSignals) r.Error($"{n.id}: señal {n.signal} fuera de 1–{SignalTracker.TotalSignals}");
                if (string.IsNullOrEmpty(n.signalText)) r.Error($"{n.id}: señal sin signalText");
                foreach (var t in n.texts)
                    if (!string.IsNullOrEmpty(n.signalText) && !t.body.Contains(n.signalText))
                        r.Error($"{n.id}: signalText no aparece en el texto {t.level}");
            }

            switch (n.type)
            {
                case NodeTypes.Text:
                    Target(n.id, n.next, "next");
                    if (n.choices.Count > 0) r.Error($"{n.id}: un nodo de texto no puede tener opciones");
                    break;

                case NodeTypes.Decision:
                {
                    if (n.choices.Count == 0) r.Error($"{n.id}: decisión sin opciones");
                    var choiceIds = new HashSet<string>();
                    foreach (var c in n.choices)
                    {
                        string from = $"{n.id}/{c.id}";
                        if (string.IsNullOrEmpty(c.id) || !choiceIds.Add(c.id)) r.Error($"{from}: id de opción vacío o repetido");
                        if (string.IsNullOrWhiteSpace(c.text)) r.Error($"{from}: opción sin texto");
                        if (c.stay)
                        {
                            if (c.maxUses <= 0) r.Error($"{from}: opción repetible sin maxUses (bucle infinito)");
                            if (!string.IsNullOrEmpty(c.next)) r.Warn($"{from}: stay=true ignora next");
                        }
                        else Target(from, c.next, "next");
                        Vars(from, c.conditions, c.effects);
                        if (!Gates.Contains(c.questionGate ?? "")) r.Error($"{from}: questionGate desconocido «{c.questionGate}»");
                        if (!string.IsNullOrEmpty(c.requiresQuestion))
                        {
                            if (!questionIds.Contains(c.requiresQuestion)) r.Error($"{from}: requiresQuestion inexistente {c.requiresQuestion}");
                            else if (!ep.nodes.Exists(x => x.questionId == c.requiresQuestion))
                                r.Error($"{from}: la pregunta llave {c.requiresQuestion} no se formula en ningún nodo");
                        }
                    }
                    // Debe quedar al menos una salida sin condiciones para no bloquear la historia.
                    if (!n.choices.Exists(c => !c.stay && c.conditions.Count == 0 && c.maxUses == 0 &&
                                               (string.IsNullOrEmpty(c.requiresQuestion) || c.questionGate == QuestionGates.Any)))
                        r.Error($"{n.id}: ninguna opción incondicional; la escena podría quedar sin salida");
                    // Una puerta «correct» debe tener su contraparte «wrong» para que R4 lleve a una rama subóptima.
                    foreach (var key in n.choices.Where(c => c.questionGate == QuestionGates.Correct).Select(c => c.requiresQuestion).Distinct())
                        if (!n.choices.Exists(c => c.requiresQuestion == key && c.questionGate == QuestionGates.Wrong))
                            r.Warn($"{n.id}: la pregunta llave {key} no tiene opción «wrong» (lectura errónea → rama subóptima)");
                    break;
                }

                case NodeTypes.Cut:
                    Target(n.id, n.next, "next (puerta por defecto)");
                    if (n.gates.Count == 0) r.Warn($"{n.id}: corte sin puertas");
                    if (!string.IsNullOrEmpty(n.questionId)) r.Error($"{n.id}: un corte no se lee, no puede tener pregunta");
                    foreach (var g in n.gates)
                    {
                        Target(n.id, g.next, "puerta");
                        Vars(n.id, g.conditions, null);
                        if (g.conditions.Count == 0) r.Warn($"{n.id}: puerta hacia {g.next} sin condiciones (las siguientes nunca se evaluarán)");
                    }
                    break;

                case NodeTypes.Ending:
                    if (ep.GetEnding(n.endingId) == null) r.Error($"{n.id}: endingId inexistente «{n.endingId}»");
                    // Un final puede llevar pregunta (doc 04: E1-10…E3-13); se responde antes de la pantalla final.
                    if (n.choices.Count > 0) r.Error($"{n.id}: un final no puede tener opciones");
                    break;

                default:
                    r.Error($"{n.id}: tipo desconocido «{n.type}»");
                    break;
            }
        }

        /// <summary>R10: cada fragmento debe ser una cita literal del texto que se ve en pantalla, en cada nivel.</summary>
        static void ValidateFragments(EpisodeData ep, ValidationReport r)
        {
            foreach (var q in ep.questions)
            {
                var asking = ep.nodes.Where(n => n.questionId == q.id).ToList();
                if (asking.Count == 0) r.Warn($"{q.id}: pregunta que ningún nodo formula");
                foreach (var n in asking)
                    foreach (var t in n.texts)
                    {
                        string fragment = q.GetFragment(t.level);
                        if (!string.IsNullOrEmpty(fragment) && !t.body.Contains(fragment))
                            r.Error($"{q.id}: el fragmento {t.level} no aparece literalmente en {n.id}");
                    }
            }
        }

        static void ValidateReachability(EpisodeData ep, HashSet<string> nodeIds, ValidationReport r)
        {
            var reached = new HashSet<string>();
            var stack = new Stack<string>();
            if (nodeIds.Contains(ep.startNode)) stack.Push(ep.startNode);
            while (stack.Count > 0)
            {
                var n = ep.GetNode(stack.Pop());
                if (n == null || !reached.Add(n.id)) continue;
                if (!string.IsNullOrEmpty(n.next)) stack.Push(n.next);
                foreach (var g in n.gates) stack.Push(g.next);
                foreach (var c in n.choices)
                    if (!c.stay && !string.IsNullOrEmpty(c.next)) stack.Push(c.next);
            }
            foreach (var n in ep.nodes)
                if (!reached.Contains(n.id)) r.Error($"{n.id}: inalcanzable desde {ep.startNode}");
            foreach (var end in ep.endings)
                if (!ep.nodes.Exists(n => n.endingId == end.id && reached.Contains(n.id)))
                    r.Error($"final «{end.id}» sin nodo alcanzable");

            // Todo nodo alcanzable debe poder llegar a algún final (sin callejones ni ciclos cerrados).
            var canEnd = new HashSet<string>(ep.nodes.Where(n => n.type == NodeTypes.Ending).Select(n => n.id));
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var n in ep.nodes)
                {
                    if (canEnd.Contains(n.id)) continue;
                    var nexts = new List<string> { n.next };
                    nexts.AddRange(n.gates.Select(g => g.next));
                    nexts.AddRange(n.choices.Where(c => !c.stay).Select(c => c.next));
                    if (nexts.Any(x => !string.IsNullOrEmpty(x) && canEnd.Contains(x)))
                    {
                        canEnd.Add(n.id);
                        changed = true;
                    }
                }
            }
            foreach (var id in reached)
                if (!canEnd.Contains(id)) r.Error($"{id}: no lleva a ningún final");
        }

        static void ValidateGlossary(EpisodeData ep, ValidationReport r)
        {
            var seen = new HashSet<string>();
            var allText = string.Join("\n", ep.nodes.SelectMany(n => n.texts).Select(t => t.body));
            foreach (var g in ep.glossary)
            {
                string key = GlossaryService.Normalize(g.word ?? "");
                if (key.Length == 0) r.Error("entrada de glosario sin palabra");
                else if (!seen.Add(key)) r.Error($"glosario: «{g.word}» repetida");
                if (string.IsNullOrWhiteSpace(g.definition)) r.Error($"glosario «{g.word}»: sin definición");
                if (string.IsNullOrWhiteSpace(g.translation)) r.Warn($"glosario «{g.word}»: sin traducción");
                if (g.cost < 0) r.Error($"glosario «{g.word}»: costo negativo");
                if (!Levels.Contains(g.level)) r.Error($"glosario «{g.word}»: nivel desconocido «{g.level}»");
                if (!GlossaryService.AppearsIn(g, allText)) r.Warn($"glosario «{g.word}»: no aparece en ningún texto");
            }
        }

        static void ValidateScore(EpisodeData ep, HashSet<string> vars, ValidationReport r)
        {
            if (ep.score == null || ep.score.terms.Count == 0) r.Warn("sin fórmula de puntuación (R11)");
            else
                foreach (var t in ep.score.terms)
                    if (!vars.Contains(t.variable)) r.Error($"puntuación: variable no declarada «{t.variable}»");
        }
    }
}
