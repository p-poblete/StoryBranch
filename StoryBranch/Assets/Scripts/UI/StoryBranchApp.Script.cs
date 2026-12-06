using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace StoryBranch
{
    // Escenas con guion (narración + diálogo): el texto aparece línea a línea, quien habla pasa al frente
    // y el plano cambia cuando la narración cambia de lugar. El body completo sigue siendo la fuente para
    // preguntas, glosario, señales y lectura en voz alta; aquí solo cambia cómo se presenta.
    public partial class StoryBranchApp
    {
        static readonly Color Dimmed = new(0.55f, 0.55f, 0.62f, 1f);

        string scriptNode, scriptLevel;
        int scriptShown;

        List<ScriptLine> CurrentScript()
        {
            var e = session.Engine;
            if (e?.CurrentNode == null) return new List<ScriptLine>();
            var lines = e.CurrentNode.GetLines(e.CurrentLevel);
            if (scriptNode != e.CurrentNode.id || scriptLevel != e.CurrentLevel)
            {
                scriptNode = e.CurrentNode.id;
                scriptLevel = e.CurrentLevel;
                scriptShown = 1;
                showTranscript = false;
            }
            return lines;
        }

        bool ScriptedScene => inStory && CurrentScript().Count > 0;

        /// <summary>Quedan líneas por mostrar en la primera lectura de la escena.</summary>
        bool ScriptPending
        {
            get
            {
                var e = session.Engine;
                if (e.State != StoryStateId.Reading || e.AttemptsOnCurrentQuestion > 0) return false;
                var lines = CurrentScript();
                return lines.Count > 0 && scriptShown < lines.Count;
            }
        }

        int ScriptVisibleCount => ScriptPending ? scriptShown : CurrentScript().Count;

        void NextScriptLine()
        {
            scriptShown++;
            showTranscript = false;
            RenderStory();
        }

        void ShowWholeScript()
        {
            scriptShown = int.MaxValue;
            RenderStory();
        }

        void ToggleTranscript()
        {
            showTranscript = !showTranscript;
            bodyText.text = StoryBody();
            Canvas.ForceUpdateCanvases();
            bodyScroll.verticalNormalizedPosition = showTranscript ? 1f : 0f;
            dialogueHistory.GetComponentInChildren<TMPro.TextMeshProUGUI>().text =
                showTranscript ? "Hide history" : "History";
        }

        /// <summary>Guion con formato: nombre de quien habla y líneas anteriores atenuadas.</summary>
        string ScriptTranscript()
        {
            var lines = CurrentScript();
            int count = Mathf.Min(ScriptVisibleCount, lines.Count);
            var sb = new StringBuilder();
            int first = ScriptPending && !showTranscript ? Mathf.Max(0, count - 1) : 0;
            for (int i = first; i < count; i++)
            {
                var line = lines[i];
                bool current = i == count - 1 && ScriptPending;
                if (i > first) sb.Append("\n\n");
                if (!current && ScriptPending) sb.Append("<alpha=#A0>");
                if (line.IsNarration) sb.Append($"<i>{line.text}</i>");
                else sb.Append($"<color={Accent}><b>{line.speaker}</b></color>\n“{line.text}”");
                if (!current && ScriptPending) sb.Append("<alpha=#FF>");
            }
            return sb.ToString();
        }

        /// <summary>Aplica el plano, las expresiones y el foco de la última línea visible.</summary>
        void ApplyScriptStaging()
        {
            var lines = CurrentScript();
            if (lines.Count == 0 || displayedNode == null || !sceneViews.TryGetValue(displayedNode, out var views)) return;
            int count = Mathf.Min(ScriptVisibleCount, lines.Count);

            int view = 0;
            var expressions = new Dictionary<string, string>();
            for (int i = 0; i < count; i++)
            {
                if (lines[i].view >= 0 && lines[i].view < views.Length) view = lines[i].view;
                if (!string.IsNullOrEmpty(lines[i].who) && !string.IsNullOrEmpty(lines[i].sprite))
                    expressions[lines[i].who] = lines[i].sprite;
            }
            if (view != displayedView)
            {
                displayedView = view;
                RefreshSceneImage(false);
            }

            var placements = views[displayedView].characters;
            if (placements == null) return;
            var speaker = lines[count - 1].who;
            for (int i = 0; i < placements.Length && i < characterImages.Count; i++)
            {
                var image = characterImages[i];
                if (!image.gameObject.activeSelf) continue;
                string owner = null;
                foreach (var who in expressions.Keys)
                    if (placements[i].sprite.StartsWith(who + "_")) owner = who;
                if (owner != null && expressions[owner] != placements[i].sprite)
                {
                    var texture = Resources.Load<Texture2D>("StoryCharacters/" + expressions[owner]);
                    if (texture != null)
                    {
                        image.texture = texture;
                        RegisterBlink(i, expressions[owner], texture);
                    }
                }
                // Narración: todos a color. Diálogo: quien habla a color; si hablas tú, todos atenuados.
                bool speaking = !string.IsNullOrEmpty(speaker) && placements[i].sprite.StartsWith(speaker + "_");
                image.color = !ScriptPending || lines[count - 1].IsNarration || speaking ? Color.white : Dimmed;
            }
        }
    }
}
