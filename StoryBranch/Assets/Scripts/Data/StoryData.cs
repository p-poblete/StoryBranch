using System;
using System.Collections.Generic;

namespace StoryBranch
{
    // Modelo de datos del contenido. Se serializa con JsonUtility: solo listas y campos públicos.

    [Serializable]
    public class EpisodeData
    {
        public string id;
        /// <summary>Se incrementa cuando un cambio del contenido invalida las partidas guardadas.</summary>
        public int contentVersion = 1;
        public string language = "en";
        public string title;
        public string subtitle;
        public string startNode;
        public List<VariableDef> variables = new();
        public List<NodeData> nodes = new();
        public List<QuestionData> questions = new();
        public List<EndingData> endings = new();
        public List<GlossaryEntry> glossary = new();
        public ScoreFormula score = new();

        [NonSerialized] Dictionary<string, NodeData> nodeIndex;
        [NonSerialized] Dictionary<string, QuestionData> questionIndex;

        public NodeData GetNode(string nodeId)
        {
            nodeIndex ??= BuildIndex(nodes, n => n.id);
            return nodeId != null && nodeIndex.TryGetValue(nodeId, out var n) ? n : null;
        }

        public QuestionData GetQuestion(string questionId)
        {
            questionIndex ??= BuildIndex(questions, q => q.id);
            return !string.IsNullOrEmpty(questionId) && questionIndex.TryGetValue(questionId, out var q) ? q : null;
        }

        public EndingData GetEnding(string endingId) => endings.Find(e => e.id == endingId);

        static Dictionary<string, T> BuildIndex<T>(List<T> items, Func<T, string> key)
        {
            var d = new Dictionary<string, T>();
            foreach (var item in items) d[key(item)] = item;
            return d;
        }
    }

    [Serializable]
    public class VariableDef
    {
        public string name;
        public float min;
        public float max = 10;
        public float initial;
        public bool visible = true;
        public int decimals;
        public string label;
    }

    public static class NodeTypes
    {
        public const string Text = "texto";
        public const string Decision = "decision";
        public const string Cut = "corte";
        public const string Ending = "final";
    }

    [Serializable]
    public class NodeData
    {
        public string id;
        public string type = NodeTypes.Text;
        public string heading;
        public List<TextVariant> texts = new();
        public string questionId;
        public List<Effect> onEnter = new();
        public List<ChoiceData> choices = new();
        public string next;
        public List<Gate> gates = new();
        public string endingId;
        /// <summary>Señal oculta de temporada (1–5) y el fragmento del texto que hay que pulsar para notarla.</summary>
        public int signal;
        public string signalText;

        public string GetText(string level)
        {
            if (texts.Count == 0) return string.Empty;
            var match = texts.Find(t => t.level == level);
            return (match ?? texts[0]).body;
        }

        public bool HasLevel(string level) => texts.Exists(t => t.level == level);

        public List<ScriptLine> GetLines(string level)
        {
            if (texts.Count == 0) return new List<ScriptLine>();
            var match = texts.Find(t => t.level == level) ?? texts[0];
            return match.lines ?? new List<ScriptLine>();
        }
    }

    [Serializable]
    public class TextVariant
    {
        public string level = "B1";
        public string body;
        /// <summary>Guion opcional: narración y diálogo línea a línea. Si existe, <see cref="body"/> es su composición
        /// (lo usan las preguntas, el glosario, las señales y la lectura en voz alta) y la interfaz lo muestra por partes.</summary>
        public List<ScriptLine> lines = new();

        public static string Compose(List<ScriptLine> lines) =>
            string.Join("\n\n", lines.ConvertAll(l => l.IsNarration ? l.text : $"{l.speaker}: “{l.text}”"));
    }

    /// <summary>Una línea del guion. Sin <see cref="speaker"/> es narración.</summary>
    [Serializable]
    public class ScriptLine
    {
        public string speaker;
        /// <summary>Personaje en escena que habla (prefijo de sus sprites, p. ej. «marta»).</summary>
        public string who;
        /// <summary>Expresión que pone el personaje desde esta línea (nombre del sprite).</summary>
        public string sprite;
        public string text;
        /// <summary>Plano del catálogo desde esta línea; −1 mantiene el anterior.</summary>
        public int view = -1;

        public bool IsNarration => string.IsNullOrEmpty(speaker);
    }

    public static class QuestionGates
    {
        public const string Any = "any";
        public const string Correct = "correct";
        public const string Wrong = "wrong";
    }

    [Serializable]
    public class ChoiceData
    {
        public string id;
        public string text;
        public string next;
        public bool stay;
        public int maxUses;
        public int quality;
        public List<Condition> conditions = new();
        public List<Effect> effects = new();
        public string requiresQuestion;
        public string questionGate = QuestionGates.Any;
    }

    [Serializable]
    public class Condition
    {
        public string variable;
        public string op = ">=";
        public float value;
    }

    [Serializable]
    public class Effect
    {
        public string variable;
        public float delta;
        public bool set;
        public float value;
        /// <summary>Si hay condiciones, el efecto solo se aplica cuando se cumplen todas (p. ej. la aceleración por soledad de E2).</summary>
        public List<Condition> conditions = new();
    }

    [Serializable]
    public class Gate
    {
        public string next;
        public List<Condition> conditions = new();
    }

    [Serializable]
    public class QuestionData
    {
        public string id;
        public string type;
        public string level = "B1";
        public string prompt;
        public List<string> options = new();
        public int correct;
        public string explanation;
        /// <summary>Cita exacta del texto de la escena, por nivel (R10). Debe aparecer literalmente en ese texto.</summary>
        public List<TextVariant> fragments = new();

        public string GetFragment(string level)
        {
            if (fragments.Count == 0) return string.Empty;
            return (fragments.Find(f => f.level == level) ?? fragments[0]).body;
        }
    }

    [Serializable]
    public class EndingData
    {
        public string id;
        public string title;
        public string tone;
        public string summary;
    }

    [Serializable]
    public class GlossaryEntry
    {
        public string word;
        /// <summary>Formas flexionadas que también se reconocen (lands, landed, landing...).</summary>
        public List<string> forms = new();
        public string definition;
        /// <summary>Traducción al español, apoyo para el estudiante.</summary>
        public string translation;
        public int cost = 2;
        public string level = "B1";
    }

    /// <summary>Saldo = suma de (peso × (variable − referencia)). Reproduce las fórmulas del doc 05 §4.2.</summary>
    [Serializable]
    public class ScoreFormula
    {
        public string label;
        public List<ScoreTerm> terms = new();
    }

    [Serializable]
    public class ScoreTerm
    {
        public string variable;
        public float weight;
        public float reference;
    }
}
