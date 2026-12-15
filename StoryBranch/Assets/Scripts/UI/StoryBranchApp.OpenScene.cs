using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoryBranch
{
    public partial class StoryBranchApp
    {
        enum ScreenLayout { Standard, Title, Pause, Status }

        RectTransform glassFrame;
        RawImage titleShade;
        Texture2D titleGradient;
        TMP_FontAsset titleFontAsset;
        Button sceneStatus;
        RectTransform glassTrim;
        GameObject menuShade;
        Button sceneMenu;
        Button confirmAnswer;
        Button readAloudButton;
        int markedAnswer = -1;
        int markedChoice = -1;
        string shuffledQuestionId;
        List<int> answerOrder = new();
        Button dialogueHistory;
        Button dialogueGlossary;
        bool showTranscript;
        string pauseScene;
        float pausedBodyScroll;
        float pausedChoiceScroll;
        int pausedButton;
        string trackedEpisode;
        readonly Dictionary<string, float> visibleValues = new();
        readonly List<string> recentChanges = new();

        void BuildGlassFrame(RectTransform root)
        {
            var shade = Panel(root, "Menu shade", new Color(.095f, .065f, .12f, .43f));
            Stretch(shade, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            shade.GetComponent<Image>().raycastTarget = false;
            menuShade = shade.gameObject;
            var titleShadeObject = new GameObject("Title gradient", typeof(RectTransform), typeof(RawImage));
            titleShadeObject.transform.SetParent(root, false);
            titleShade = titleShadeObject.GetComponent<RawImage>();
            titleShade.raycastTarget = false;
            Stretch(titleShade.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            titleGradient = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < titleGradient.width; x++)
            {
                float fraction = x / (titleGradient.width - 1f);
                float opacity = fraction < .35f
                    ? Mathf.Lerp(.93f, .84f, fraction / .35f)
                    : .84f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .83f, fraction)));
                titleGradient.SetPixel(x, 0, new Color(.075f, .055f, .085f, opacity));
            }
            titleGradient.Apply(false, true);
            titleShade.texture = titleGradient;
            if (Array.Exists(Font.GetOSInstalledFontNames(), name => name == "Georgia"))
                titleFontAsset = TMP_FontAsset.CreateFontAsset("Georgia", "Regular");
            glassFrame = Panel(root, "Reading glass", PanelColor);
            glassFrame.GetComponent<Image>().raycastTarget = false;
            glassTrim = Panel(glassFrame, "Terracotta rule", new Color(.92f, .62f, .47f, .90f));
            Stretch(glassTrim, Vector2.up, Vector2.one, Vector2.zero, new Vector2(0, 5));
            glassTrim.GetComponent<Image>().raycastTarget = false;
        }

        void BuildSceneActions(RectTransform root)
        {
            BuildViewControl(root);
            sceneMenu = CreateButton(root, "", PauseMenu, 72);
            sceneMenu.gameObject.name = "Story menu";
            var menuRect = (RectTransform)sceneMenu.transform;
            Stretch(menuRect, Vector2.one, Vector2.one, new Vector2(-116, -108), new Vector2(-44, -36));
            for (int i = 0; i < 3; i++)
            {
                var bar = Panel(menuRect, "Menu line", new Color(.99f, .93f, .80f));
                bar.GetComponent<Image>().raycastTarget = false;
                float y = (i - 1) * 11;
                Stretch(bar, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-14, y - 1.5f), new Vector2(14, y + 1.5f));
            }
            sceneStatus = CreateButton(root, "", OpenStoryStatus, 350);
            Stretch((RectTransform)sceneStatus.transform, Vector2.one, Vector2.one,
                new Vector2(-475, -96), new Vector2(-127, -36));
            confirmAnswer = CreateButton(root, "Confirm answer", ConfirmSelection, 360);
            StylePrimary(confirmAnswer);
            dialogueHistory = CreateButton(root, "History", ToggleTranscript, 132);
            Stretch((RectTransform)dialogueHistory.transform, Vector2.zero, Vector2.zero,
                new Vector2(73, 51), new Vector2(205, 111));
            dialogueGlossary = CreateButton(root, "Glossary", ShowGlossary, 142);
            Stretch((RectTransform)dialogueGlossary.transform, Vector2.zero, Vector2.zero,
                new Vector2(215, 51), new Vector2(357, 111));
            readAloudButton = CreateButton(root, "Read aloud", () =>
            {
                if (readAlong == null) StartReadAloud();
                else { StopReadAloud(); bodyText.text = StoryBody(); }
            }, 185);
            Stretch((RectTransform)readAloudButton.transform, Vector2.zero, Vector2.zero,
                new Vector2(367, 51), new Vector2(552, 111));
            FitSceneButton(dialogueHistory);
            FitSceneButton(dialogueGlossary);
            FitSceneButton(readAloudButton);
        }

        static void FitSceneButton(Button button)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = 23;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(9, 4), new Vector2(-9, -4));
        }

        void LayoutScreen(bool cinematic, bool question, int actions, ScreenLayout layout)
        {
            bool canOpenMenu = cinematic && inStory;
            bool titleScreen = layout == ScreenLayout.Title;
            menuShade.SetActive(!cinematic && layout != ScreenLayout.Status && !titleScreen);
            titleShade.gameObject.SetActive(titleScreen);
            titleShade.color = Color.white;
            glassFrame.gameObject.SetActive(cinematic || layout == ScreenLayout.Pause);
            headerText.gameObject.SetActive(!cinematic);
            headerText.font = (titleScreen || layout == ScreenLayout.Pause) && titleFontAsset != null
                ? titleFontAsset : TMP_Settings.defaultFontAsset;
            headerText.enableAutoSizing = titleScreen;
            headerText.fontSizeMin = 43;
            headerText.fontSizeMax = 82;
            headerText.fontSize = titleScreen ? 82 : 52;
            sceneStatus.gameObject.SetActive(canOpenMenu);
            if (canOpenMenu)
                sceneStatus.GetComponentInChildren<TextMeshProUGUI>().text =
                    $"{session.Engine.CurrentLevel} · {session.Glossary.Points} reading points";
            sceneMenu.gameObject.SetActive(canOpenMenu);
            bool decision = cinematic && session.Engine.State == StoryStateId.Choice && actions > 0;
            confirmAnswer.gameObject.SetActive(question || decision);
            dialogueHistory.gameObject.SetActive(cinematic && ScriptPending);
            dialogueHistory.GetComponentInChildren<TextMeshProUGUI>().text = showTranscript ? "Hide history" : "History";
            dialogueGlossary.gameObject.SetActive(cinematic && session.Engine.State == StoryStateId.Reading);
            readAloudButton.gameObject.SetActive(cinematic && session.Engine.State == StoryStateId.Reading && session.Data.options.readAloud);
            var bodyImage = storyBodyPanel.GetComponent<Image>();
            bodyImage.color = cinematic ? Color.clear : PanelColor;
            storyBodyPanel.gameObject.SetActive(layout != ScreenLayout.Title && layout != ScreenLayout.Pause);

            if (layout == ScreenLayout.Title || layout == ScreenLayout.Pause)
            {
                bool title = layout == ScreenLayout.Title;
                float left = title ? .07f : .35f;
                float rightEdge = title ? .46f : .65f;
                float menuHeight = .071f * (title ? 1 + actions / 2 : actions);
                float menuBottom = title ? .28f : .50f - (menuHeight + .085f) / 2f;
                float menuTop = menuBottom + menuHeight;
                Stretch(headerText.rectTransform, new Vector2(left, menuTop),
                    new Vector2(rightEdge, menuTop + (title ? .23f : .085f)),
                    new Vector2(0, 12), Vector2.zero);
                Stretch(choicesViewport, new Vector2(left, menuBottom), new Vector2(rightEdge, menuTop),
                    Vector2.zero, Vector2.zero);
                if (!title)
                    Stretch(glassFrame, new Vector2(left, menuBottom), new Vector2(rightEdge, menuTop + .085f),
                        new Vector2(-18, -14), new Vector2(18, 10));
                bodyImage.color = Color.clear;
                Stretch(storyBodyPanel, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                return;
            }

            if (layout == ScreenLayout.Status)
            {
                Stretch(headerText.rectTransform, new Vector2(.72f, .83f), new Vector2(.965f, .95f),
                    new Vector2(18, 0), Vector2.zero);
                headerText.fontSize = 36;
                Stretch(storyBodyPanel, new Vector2(.72f, .21f), new Vector2(.966f, .85f), Vector2.zero, Vector2.zero);
                Stretch(bodyViewport, Vector2.zero, Vector2.one, new Vector2(18, 30), new Vector2(-16, -16));
                Stretch(choicesViewport, new Vector2(.72f, .12f), new Vector2(.966f, .20f), Vector2.zero, Vector2.zero);
                return;
            }

            if (!cinematic)
            {
                Stretch(headerText.rectTransform, new Vector2(.095f, 1), new Vector2(.91f, 1), new Vector2(0, -144), new Vector2(0, -45));
                Stretch(storyBodyPanel, new Vector2(.095f, .13f), new Vector2(.57f, .80f), Vector2.zero, new Vector2(-18, 0));
                Stretch(choicesViewport, new Vector2(.585f, .13f), new Vector2(.905f, .80f), Vector2.zero, Vector2.zero);
                Stretch(bodyViewport, Vector2.zero, Vector2.one, new Vector2(34, 42), new Vector2(-34, -34));
                return;
            }

            var state = session.Engine.State;
            float top = question ? .53f : state == StoryStateId.Reading ? .36f : .53f;
            bool compactActions = state == StoryStateId.Reading || state == StoryStateId.Feedback;
            float choiceTop = question ? .365f : compactActions ? 0 : Mathf.Min(.33f, (.065f * actions) + (decision ? .115f : .035f));
            const float right = .58f;
            Stretch(glassFrame, Vector2.zero, new Vector2(right, top), new Vector2(44, 34), Vector2.zero);
            Stretch(storyBodyPanel, new Vector2(0, choiceTop), new Vector2(right, top), new Vector2(44, compactActions ? 66 + 67 * actions : 6), Vector2.zero);
            Stretch(bodyViewport, Vector2.zero, Vector2.one, new Vector2(30, 33), new Vector2(-29, -23));

            if (compactActions)
                Stretch(choicesViewport, new Vector2(right, 0), new Vector2(right, 0), new Vector2(-350, 51), new Vector2(-29, 51 + 67 * actions));
            else
                Stretch(choicesViewport, Vector2.zero, new Vector2(right, choiceTop), new Vector2(73, question || decision ? 118 : 50), new Vector2(-29, 0));

            Stretch((RectTransform)confirmAnswer.transform, new Vector2(right, 0), new Vector2(right, 0), new Vector2(-450, 50), new Vector2(-29, 110));
        }

        void SetReadAloudLabel(string text)
        {
            if (readAloudButton != null) readAloudButton.GetComponentInChildren<TextMeshProUGUI>().text = text;
        }

        static void StylePrimary(Button button)
        {
            var colors = button.colors;
            colors.normalColor = new Color(1f, .75f, .62f, .95f);
            colors.highlightedColor = new Color(1f, .83f, .73f, .98f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.89f, .62f, .50f, .98f);
            button.colors = colors;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.color = button.interactable ? new Color(.07f, .15f, .12f) : new Color(.92f, .93f, .86f);
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>Orden de presentación de las opciones de la pregunta (R-UX: antes la respuesta correcta
        /// estaba casi siempre en el contenido fijada en la posición B; ahora se sortea una vez por pregunta
        /// y se mantiene igual mientras dure, incluida la relectura, para no desorientar al jugador entre
        /// intentos). El índice que recibe el motor (<see cref="StoryEngine.Answer"/>) sigue siendo el original
        /// del contenido: solo cambia el orden en que se muestran y sus letras A/B/C/D.</summary>
        List<int> AnswerOrder(QuestionData q)
        {
            if (shuffledQuestionId != q.id || answerOrder.Count != q.options.Count)
            {
                shuffledQuestionId = q.id;
                answerOrder = Enumerable.Range(0, q.options.Count).ToList();
                for (int i = answerOrder.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    (answerOrder[i], answerOrder[j]) = (answerOrder[j], answerOrder[i]);
                }
            }
            return answerOrder;
        }

        int DisplaySlotOf(QuestionData q, int optionIndex) => AnswerOrder(q).IndexOf(optionIndex);

        string AnswerLabel(string option, int optionIndex, int displaySlot) =>
            $"<color={Accent}><b>{(char)('A' + displaySlot)}</b></color>    {option}" +
            (markedAnswer == optionIndex ? $"  <size=80%><color={Accent}>[Selected]</color></size>" : "");

        void MarkAnswer(int index)
        {
            markedAnswer = index;
            RefreshAnswerButtons();
            ConnectNavigation();
        }

        void RefreshAnswerButtons()
        {
            var q = session.Engine.CurrentQuestion;
            var order = AnswerOrder(q);
            for (int slot = 0; slot < order.Count; slot++)
            {
                int optIndex = order[slot];
                var choice = buttonColumn.GetChild(slot);
                var text = choice.GetComponentInChildren<TextMeshProUGUI>();
                text.text = AnswerLabel(q.options[optIndex], optIndex, slot);
                choice.GetComponent<Image>().color = optIndex == markedAnswer ? new Color(1f, .94f, .79f) : Color.white;
                choice.GetComponent<LayoutElement>().minHeight = Mathf.Max(60, text.GetPreferredValues(text.text, buttonColumn.rect.width - 46, 0).y + 20);
            }
            confirmAnswer.interactable = markedAnswer >= 0;
            StylePrimary(confirmAnswer);
            confirmAnswer.GetComponentInChildren<TextMeshProUGUI>().text = markedAnswer < 0
                ? "Choose an answer" : $"Confirm answer  {(char)('A' + DisplaySlotOf(q, markedAnswer))}  ›";
        }

        void ConfirmSelection()
        {
            if (session.Engine.State == StoryStateId.Choice)
            {
                var choices = session.Engine.GetAvailableChoices();
                if (markedChoice < 0 || markedChoice >= choices.Count) return;
                lastChoiceNode = session.Engine.CurrentNode.id;
                lastChoiceIndex = markedChoice;
                var choice = choices[markedChoice];
                markedChoice = -1;
                session.Engine.Choose(choice);
                return;
            }

            if (markedAnswer >= 0 && session.Engine.State == StoryStateId.Question)
                session.Engine.Answer(markedAnswer);
        }

        void RefreshDecisionButtons()
        {
            for (int i = 0; i < buttonColumn.childCount; i++)
                buttonColumn.GetChild(i).GetComponent<Image>().color =
                    i == markedChoice ? new Color(1f, .76f, .90f) : Color.white;

            confirmAnswer.interactable = markedChoice >= 0 && markedChoice < buttonColumn.childCount;
            StylePrimary(confirmAnswer);
            confirmAnswer.GetComponentInChildren<TextMeshProUGUI>().text = "Confirm choice";
            ConnectNavigation();
        }

        void ArrangeTitleButtons()
        {
            float rowHeight = 73;
            int count = buttonColumn.childCount;
            Stretch(buttonColumn, Vector2.up, Vector2.one, new Vector2(0, -rowHeight * (1 + count / 2)), Vector2.zero);
            for (int i = 0; i < count; i++)
            {
                bool primary = i == 0;
                int column = (i - 1) % 2;
                int row = primary ? 0 : 1 + (i - 1) / 2;
                float left = primary ? 0 : column * .5f;
                float right = primary ? 1 : (column + 1) * .5f;
                Stretch((RectTransform)buttonColumn.GetChild(i), new Vector2(left, 1), new Vector2(right, 1),
                    new Vector2(column == 1 && !primary ? 5 : 0, -rowHeight * (row + 1) + 8),
                    new Vector2(column == 0 && !primary ? -5 : 0, -rowHeight * row));
            }
        }

        readonly List<Selectable> focusOrder = new();

        void ConnectNavigation()
        {
            focusOrder.Clear();
            for (int i = 0; i < buttonColumn.childCount; i++)
                focusOrder.Add(buttonColumn.GetChild(i).GetComponent<Button>());
            if (confirmAnswer.isActiveAndEnabled && confirmAnswer.interactable) focusOrder.Add(confirmAnswer);
            if (readAloudButton.isActiveAndEnabled) focusOrder.Add(readAloudButton);
            if (nextSceneView.isActiveAndEnabled) focusOrder.Add(nextSceneView);
            if (sceneMenu.isActiveAndEnabled) focusOrder.Add(sceneMenu);
            if (sceneStatus.isActiveAndEnabled) focusOrder.Add(sceneStatus);
            if (dialogueHistory.isActiveAndEnabled) focusOrder.Add(dialogueHistory);
            if (dialogueGlossary.isActiveAndEnabled) focusOrder.Add(dialogueGlossary);

            for (int i = 0; i < focusOrder.Count; i++)
            {
                var before = focusOrder[(i + focusOrder.Count - 1) % focusOrder.Count];
                var after = focusOrder[(i + 1) % focusOrder.Count];
                focusOrder[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = before,
                    selectOnDown = after,
                    selectOnLeft = before,
                    selectOnRight = after
                };
            }
        }

        void CycleKeyboardFocus()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.tabKey.wasPressedThisFrame) return;
            bool backward = keyboard.shiftKey.isPressed;
#else
            if (!Input.GetKeyDown(KeyCode.Tab)) return;
            bool backward = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            if (focusOrder.Count == 0) return;
            var current = EventSystem.current.currentSelectedGameObject;
            int i = focusOrder.FindIndex(button => button.gameObject == current);
            int next = i < 0 ? (backward ? focusOrder.Count - 1 : 0)
                : (i + (backward ? focusOrder.Count - 1 : 1)) % focusOrder.Count;
            EventSystem.current.SetSelectedGameObject(focusOrder[next].gameObject);
        }

        static bool MenuPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Gamepad.current?.startButton.wasPressedThisFrame ?? false;
#else
            return Input.GetKeyDown(KeyCode.JoystickButton7);
#endif
        }

        void ResetInterfaceRun()
        {
            pauseScene = null;
            markedAnswer = -1;
            lastChoiceNode = null;
            markedChoice = -1;
            trackedEpisode = null;
            recentChanges.Clear();
            visibleValues.Clear();
            displayedNode = null;
        }

        void UpdateEpisodeStatus()
        {
            var e = session.Engine;
            if (e.Episode == null) return;
            if (trackedEpisode != e.Episode.id)
            {
                visibleValues.Clear();
                recentChanges.Clear();
                trackedEpisode = e.Episode.id;
            }
            foreach (var def in e.Vars.Definitions)
            {
                if (!def.visible) continue;
                var now = e.Vars.Get(def.name);
                if (visibleValues.TryGetValue(def.name, out float previous) && !Mathf.Approximately(previous, now))
                {
                    string diff = (now > previous ? "+" : "−") + FormatMetric(Mathf.Abs(now - previous), def.decimals);
                    recentChanges.Add($"<color={Muted}>{e.CurrentNode?.heading}</color>\n{def.label}: {FormatMetric(previous, def.decimals)} → {FormatMetric(now, def.decimals)} ({diff})");
                    if (recentChanges.Count > 6) recentChanges.RemoveAt(0);
                }
                visibleValues[def.name] = now;
            }
        }

        static string FormatMetric(float value, int decimals) =>
            value.ToString("F" + decimals, System.Globalization.CultureInfo.InvariantCulture);

        void OpenStoryStatus()
        {
            PauseMenu();
            ShowEpisodeStatus(ResumeFromMenu);
        }

        void ShowEpisodeStatus() => ShowEpisodeStatus(PauseMenu);

        void ShowEpisodeStatus(Action back)
        {
            var e = session.Engine;
            var content = new StringBuilder();
            foreach (var def in e.Vars.Definitions)
            {
                if (!def.visible) continue;
                float value = e.Vars.Get(def.name);
                string label = def.label ?? def.name;
                string number = FormatMetric(value, def.decimals);
                content.AppendLine($"<size=82%><b>{label}</b></size>");
                if (def.max > def.min && def.name != "cierres")
                {
                    const int segments = 5;
                    int filled = Mathf.RoundToInt(Mathf.InverseLerp(def.min, def.max, value) * segments);
                    var battery = new string('■', filled) + "</color><color=#8A748E>" +
                        new string('□', segments - filled);
                    content.AppendLine($"<size=63%><color={Accent}>{battery}</color></size>  <size=77%>{number}</size>\n");
                }
                else
                    content.AppendLine($"<size=77%>{number}</size>\n");
            }
            content.AppendLine($"<b>Text {e.CurrentLevel}</b>  ·  {session.Glossary.Points} reading points");
            content.AppendLine($"<size=84%><color={Muted}>Reading points pay for glossary lookups. Text level adapts to reading comprehension.</color></size>");
            if (recentChanges.Count > 0)
                content.AppendLine("\n<b>Recent changes</b>\n" + string.Join("\n\n", recentChanges.AsEnumerable().Reverse()));
            Render("Episode status", content.ToString(), new() { ("Back", back) }, back, layout: ScreenLayout.Status);
        }


    }

    public sealed class StoryFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        GameObject ring;

        public void Build()
        {
            var frame = new GameObject("Focus contour", typeof(RectTransform));
            var rect = frame.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            ring = frame;
            AddEdge(rect, Vector2.zero, Vector2.right, new Vector2(0, 0), new Vector2(0, 3));
            AddEdge(rect, Vector2.up, Vector2.one, new Vector2(0, -3), new Vector2(0, 0));
            AddEdge(rect, Vector2.zero, Vector2.up, new Vector2(0, 0), new Vector2(3, 0));
            AddEdge(rect, Vector2.right, Vector2.one, new Vector2(-3, 0), new Vector2(0, 0));
            ring.SetActive(false);
        }

        static void AddEdge(RectTransform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var edge = new GameObject("Focus edge", typeof(RectTransform), typeof(Image));
            var rect = edge.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var image = edge.GetComponent<Image>();
            image.color = new Color(1f, .73f, .56f);
            image.raycastTarget = false;
        }

        public void OnSelect(BaseEventData _) => ring.SetActive(true);
        public void OnDeselect(BaseEventData _) => ring.SetActive(false);
    }
}
