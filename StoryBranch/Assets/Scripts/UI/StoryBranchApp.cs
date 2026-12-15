using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace StoryBranch
{
    /// <summary>Interfaz construida por código: menús (R14), lectura, preguntas, retroalimentación con cita (R10),
    /// lectura en voz alta (R9), finales, galería, logros con panel MCER, registro y glosario.
    /// Una sola plantilla de pantalla: cabecera, cuerpo desplazable y columna de botones.</summary>
    public partial class StoryBranchApp : MonoBehaviour
    {
        static readonly Color Background = new(.10f, .07f, .12f);
        static readonly Color PanelColor = new(.13f, .105f, .16f, .86f);
        static readonly Color ButtonColor = new(.19f, .145f, .22f, .82f);
        static readonly Color ButtonSelected = new(.31f, .22f, .34f, .94f);
        const string DefaultAccent = "#F2B494";
        /// <summary>Dirección gráfica: cada episodio tiene su propio tono de acento (plan-equipo.md, semana 2).
        /// E1 cálido (nostalgia), E2 frío (vínculo digital), E3 verdoso (puntuación social).</summary>
        static readonly Dictionary<string, string> EpisodeAccents = new()
        {
            ["e1"] = "#F2B494",
            ["e2"] = "#8FC7E8",
            ["e3"] = "#9FE0B8"
        };
        /// <summary>Color de acento activo. Cambia con el episodio en curso; fuera de una partida usa el tono por defecto.</summary>
        string Accent => EpisodeAccents.TryGetValue(session?.Engine?.Episode?.id ?? string.Empty, out var hex) ? hex : DefaultAccent;
        const string Muted = "#E4D4E1";
        const string Good = "#BCE8B2";
        const string Bad = "#FFC0AB";
        const string MarkFragment = "#F2B49466";

        GameSession session;
        AudioSource narrator;
        TextMeshProUGUI headerText;
        TextMeshProUGUI bodyText;
        ScrollRect bodyScroll;
        RectTransform buttonColumn;
        TextMeshProUGUI toastText;
        GameObject toastPanel;
        CanvasGroup toastGroup;
        Coroutine toastAnim;
        TextMeshProUGUI scrollHint;
        RectTransform bodyViewport;
        float toastUntil;
        Action backAction;
        bool inStory;
        string wordPopup;
        string pendingPopup;
        Coroutine readAlong;
        AudioClip stretchedNarration;
        string lastChoiceNode;
        int lastChoiceIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInstance()
        {
            if (FindAnyObjectByType<StoryBranchApp>() == null)
                new GameObject("StoryBranchApp").AddComponent<StoryBranchApp>();
        }

        void Awake()
        {
            string captureDir = CaptureDirFromArgs();
            ISaveStore store = OpenSaveStore(captureDir);
            session = new GameSession(StoryRepository.LoadAll(), store);
            if (classroomDemo)
            {
                persistDisplay = false;
                Debug.Log($"[Classroom demo] Loaded profile: continue={session.CanContinue}, endings={session.Endings.Unlocked.Count}, achievements={session.Achievements.Unlocked.Count}, signals={session.Signals.Found.Count}.");
            }
            narrator = gameObject.AddComponent<AudioSource>();
            narrator.playOnAwake = false;
            BuildMusic();
            session.Events.StateChanged += _ => { if (inStory) RenderStory(); };
            session.Events.AchievementUnlocked += id => Toast($"Achievement unlocked: {session.Achievements.Get(id)?.Title}");
            session.Signals.SignalFound += _ => Toast($"You noticed something in the background ({session.Signals.Found.Count}/{SignalTracker.TotalSignals}).");
            if (captureDir == null) RestoreDisplaySettings();
            LoadFonts();
            BuildLayout();
            ShowMainMenu();
            if (demoProfileMissing) Toast("Demo profile missing. Keep the Demo profiles folder next to StoryBranch.exe.");
            if (captureDir != null) StartCoroutine(CaptureTour(captureDir));
        }

        void OnDestroy()
        {
            if (stretchedNarration != null) Destroy(stretchedNarration);
            if (sliderKnob != null) Destroy(sliderKnob);
            if (sliderKnobTexture != null) Destroy(sliderKnobTexture);
            if (titleGradient != null) Destroy(titleGradient);
            if (titleFontAsset != null) Destroy(titleFontAsset);
            if (bodyFont != null) Destroy(bodyFont);
        }

        // ───────────────────────── Menús ─────────────────────────

        void ShowMainMenu()
        {
            LeaveStory();
            pauseScene = null;
            var buttons = new List<(string, Action)>();
            if (session.CanContinue) buttons.Add(("Continue", () => { ResetInterfaceRun(); session.ContinueSaved(); EnterStory(); }));
            buttons.Add(("Choose a story", ShowEpisodeSelect));
            buttons.Add(("Endings gallery", ShowGallery));
            buttons.Add(("Achievements", ShowAchievements));
            buttons.Add(("Options", ShowOptions));
            buttons.Add(("Quit", () => Application.Quit()));

            Render("<size=160%>StoryBranch</size>\n<size=55%><color=" + Accent + (classroomDemo ? ">D E M O N S T R A T I O N</color></size>" : ">R E F L E C T I O N S</color></size>"),
                "", buttons, null, layout: ScreenLayout.Title);
        }

        void ConfirmNewStory(EpisodeData ep)
        {
            void Begin()
            {
                ResetInterfaceRun();
                session.StartEpisode(ep.id);
                EnterStory();
            }

            if (!session.Data.hasCurrent)
            {
                Begin();
                return;
            }
            ShowNewStoryConfirmation(ep, Begin);
        }

        void ConfirmReset()
        {
            Render("Erase all progress?", "You will lose the current story, endings, achievements and your reading profile.",
                new()
                {
                    ("No, go back", ShowOptions),
                    ("Yes, erase", () => { session.ResetProgress(); Toast("Progress erased."); ShowMainMenu(); })
                }, ShowOptions);
        }

        string Bar(float v)
        {
            int filled = Mathf.RoundToInt(Mathf.Clamp01(v) * 10);
            return $"<color={Accent}>{new string('█', filled)}</color><color=#333A44>{new string('█', 10 - filled)}</color>";
        }

        // ───────────────────────── Historia ─────────────────────────

        void EnterStory()
        {
            inStory = true;
            RenderStory();
        }

        void LeaveStory()
        {
            inStory = false;
            StopReadAloud();
        }

        void RenderStory()
        {
            StopReadAloud();
            var e = session.Engine;
            UpdateEpisodeStatus();
            if (e.State != StoryStateId.Question) markedAnswer = -1;
            wordPopup = pendingPopup;
            pendingPopup = null;

            if (e.IsStuck || e.State == StoryStateId.Idle)
            {
                Render(e.Episode != null && e.CurrentNode != null ? Header() : "StoryBranch",
                    "This scene has no way forward. It is a content error: run StoryBranch ▸ Validar historias.",
                    new() { ("Main menu", ShowMainMenu) }, ShowMainMenu);
                return;
            }

            switch (e.State)
            {
                case StoryStateId.Reading:
                {
                    var buttons = ScriptPending
                        ? new List<(string, Action)> { ("Next  ›", NextScriptLine), ("Skip dialogue", ShowWholeScript) }
                        : new List<(string, Action)> { (e.HasPendingQuestion ? "Continue to the question" : "Continue", e.Continue) };
                    Render("", StoryBody(), buttons, PauseMenu, cinematic: true, sceneNode: e.CurrentNode.id);
                    if (ScriptPending)
                    {
                        // La línea nueva queda a la vista, al final del guion.
                        Canvas.ForceUpdateCanvases();
                        bodyScroll.verticalNormalizedPosition = 0f;
                    }
                    break;
                }

                case StoryStateId.Question:
                {
                    var q = e.CurrentQuestion;
                    var order = AnswerOrder(q);
                    var buttons = order.Select((optIndex, slot) =>
                        (AnswerLabel(q.options[optIndex], slot), (Action)(() => MarkAnswer(optIndex)))).ToList();
                    string attempt = e.AttemptsOnCurrentQuestion > 0 ? " · Last try" : "";
                    Render("", $"<size=76%><color={Accent}>READING QUESTION  /  {q.level}{attempt}</color></size>\n<b>{q.prompt}</b>",
                        buttons, PauseMenu, cinematic: true, sceneNode: e.CurrentNode.id);
                    break;
                }

                case StoryStateId.Feedback:
                    Render("", FeedbackBody(e.LastFeedback),
                        new() { (e.LastFeedback.MustReread ? "Reread the scene" : "Continue", e.Continue) }, PauseMenu, cinematic: true, sceneNode: e.CurrentNode.id);
                    break;

                case StoryStateId.Choice:
                {
                    var available = e.GetAvailableChoices();
                    var buttons = available.Select(c =>
                    {
                        int remaining = c.maxUses - e.UsesOf(c);
                        string label = c.maxUses > 1
                            ? $"{c.text}  <color={Muted}>· {remaining} {(remaining == 1 ? "use" : "uses")} left</color>"
                            : c.text;
                        return (label, (Action)(() =>
                        {
                            markedChoice = available.IndexOf(c);
                            RefreshDecisionButtons();
                        }));
                    }).ToList();
                    Render("", $"<size=76%><color={Accent}>YOUR DECISION</color></size>\n{StoryBody()}", buttons, PauseMenu, cinematic: true, sceneNode: e.CurrentNode.id);
                    // Tras una opción repetible, el foco se queda donde estaba.
                    if (lastChoiceNode == e.CurrentNode.id) SelectButton(lastChoiceIndex);
                    break;
                }

                case StoryStateId.Ending:
                    RenderEnding();
                    break;
            }
            ApplyScriptStaging();
            if (e.State == StoryStateId.Reading && e.HasPendingQuestion && e.AttemptsOnCurrentQuestion > 0
                && session.Comprehension.NeedsSupport)
                ScrollToFragment(e.CurrentQuestion.GetFragment(e.CurrentLevel));
        }

        /// <summary>Coloca a la vista el pasaje resaltado.</summary>
        void ScrollToFragment(string fragment)
        {
            if (string.IsNullOrEmpty(fragment)) return;
            Canvas.ForceUpdateCanvases();
            int at = bodyText.GetParsedText().IndexOf(fragment, StringComparison.Ordinal);
            if (at < 0) return;
            KeepInView(at);
            KeepInView(at + fragment.Length - 1);
        }

        string Header() => $"<b>{session.Engine.Episode.title}</b>";

        /// <summary>Texto de la escena. En la relectura con apoyo (dominio bajo, R6) se resalta el pasaje relevante.</summary>
        string StoryBody()
        {
            var e = session.Engine;
            string body = e.CurrentText;
            bool rereading = e.State == StoryStateId.Reading && e.HasPendingQuestion && e.AttemptsOnCurrentQuestion > 0;
            if (!rereading && CurrentScript().Count > 0) body = ScriptTranscript();
            if (rereading)
            {
                if (session.Comprehension.NeedsSupport)
                    body = MarkFragmentIn(body, e.CurrentQuestion.GetFragment(e.CurrentLevel));
                body = $"<color={Muted}>Reread with the question in mind: <i>{e.CurrentQuestion.prompt}</i></color>\n\n" + body;
            }
            if (!string.IsNullOrEmpty(wordPopup)) body += $"\n\n<color={Accent}>{wordPopup}</color>";
            return body;
        }

        static string MarkFragmentIn(string text, string fragment)
        {
            if (string.IsNullOrEmpty(fragment)) return text;
            int i = text.IndexOf(fragment, StringComparison.Ordinal);
            return i < 0 ? text : ReadAlong.Highlight(text, i, fragment.Length, MarkFragment);
        }

        string FeedbackBody(FeedbackInfo f)
        {
            var e = session.Engine;
            var q = f.Question;
            var sb = new StringBuilder();
            if (f.Correct) sb.AppendLine($"<color={Good}><b>Correct.</b></color>");
            else if (f.MustReread) sb.AppendLine($"<color={Accent}><b>Not quite.</b></color> Read the scene again with the question in mind:\n\n<i>{q.prompt}</i>");
            else sb.AppendLine($"<color={Bad}><b>Incorrect.</b></color> The answer was {(char)('A' + DisplaySlotOf(q, q.correct))}) {q.options[q.correct]}");

            sb.AppendLine($"<size=82%><color={Muted}>Your answer · {(char)('A' + DisplaySlotOf(q, f.Chosen))}</color></size> {q.options[f.Chosen]}");
            if (f.Correct)
                sb.AppendLine($"<size=80%><color={Good}>+{(f.FinalOutcome == AnswerOutcome.FirstTry ? GlossaryService.PointsFirstTry : GlossaryService.PointsAfterReread)} reading points</color></size>");
            if (f.ShowExplanation)
            {
                sb.AppendLine();
                sb.AppendLine(q.explanation);
                string fragment = q.GetFragment(e.CurrentLevel);
                if (!string.IsNullOrEmpty(fragment))
                {
                    // R10: el pasaje exacto, resaltado dentro de su párrafo para que se vea sin desplazar.
                    sb.AppendLine($"\n<color={Muted}>Where the text says it:</color>");
                    sb.AppendLine($"<size=90%>{MarkFragmentIn(ParagraphOf(e.CurrentText, fragment), fragment)}</size>");
                }
            }
            return sb.ToString();
        }

        /// <summary>Los párrafos que contienen el fragmento; el texto completo si no se encuentra.</summary>
        static string ParagraphOf(string text, string fragment)
        {
            int at = text.IndexOf(fragment, StringComparison.Ordinal);
            if (at < 0) return text;
            int start = text.LastIndexOf('\n', at) + 1;
            int end = text.IndexOf('\n', at + fragment.Length);
            return text.Substring(start, (end < 0 ? text.Length : end) - start);
        }

        void RenderEnding()
        {
            var e = session.Engine;
            var end = e.Episode.GetEnding(e.CurrentNode.endingId);
            string body = $"<size=76%><color={Accent}>{Capitalize(AchievementTracker.ToneName(end?.tone))} ending</color></size>" +
                          $"\n<size=140%><b>{end?.title}</b></size>\n\n{e.CurrentText}" +
                          $"\n\n<size=80%><color={Muted}>{e.Episode.score.label}: {session.Score.LastScore:0.##}</color></size>";
            inStory = false;
            Render("", body, new()
            {
                ("See your decision log", () => ShowLog(RenderEnding)),
                ("Endings gallery", ShowGallery),
                ("Main menu", ShowMainMenu)
            }, ShowMainMenu, cinematic: true, sceneNode: e.CurrentNode.id);
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        void PauseMenu()
        {
            if (inStory)
            {
                pauseScene = displayedNode;
                pausedBodyScroll = bodyScroll.verticalNormalizedPosition;
                pausedChoiceScroll = choicesScroll.verticalNormalizedPosition;
                pausedButton = EventSystem.current.currentSelectedGameObject == confirmAnswer.gameObject ? -1 : SelectedButtonIndex();
            }
            LeaveStory();
            Render("Paused", "",
                new()
                {
                    ("Resume game", ResumeFromMenu),
                    ("Episode status", ShowEpisodeStatus),
                    ("Glossary", ShowGlossary),
                    ("Decision log", () => ShowLog(PauseMenu)),
                    ("Display", () => ShowDisplay(PauseMenu)),
                    ("Main menu", ShowMainMenu)
                }, ResumeFromMenu, layout: ScreenLayout.Pause);
        }

        void ResumeFromMenu()
        {
            pauseScene = null;
            EnterStory();
            Canvas.ForceUpdateCanvases();
            bodyScroll.verticalNormalizedPosition = pausedBodyScroll;
            choicesScroll.verticalNormalizedPosition = pausedChoiceScroll;
            if (pausedButton < 0 && confirmAnswer.interactable && confirmAnswer.gameObject.activeSelf)
                EventSystem.current.SetSelectedGameObject(confirmAnswer.gameObject);
            else
                SelectButton(pausedButton);
        }

        // ───────────────────────── Lectura en voz alta (R9) ─────────────────────────

        void StartReadAloud()
        {
            StopReadAloud();
            var e = session.Engine;
            var clip = Narration.Find(e.CurrentNode.id, e.CurrentLevel, e.CurrentText);
            var audio = clip == null ? null : Narration.LoadAudio(clip);
            if (audio == null)
            {
                Toast("This scene has no narration.");
                return;
            }
            readAlong = StartCoroutine(ReadAloudRoutine(clip, audio, session.Data.options.speechRate));
            if (readAloudButton.gameObject.activeSelf) SetReadAloudLabel("Stop audio");
        }

        IEnumerator ReadAloudRoutine(NarrationClip clip, AudioClip audio, float rate)
        {
            if (!Mathf.Approximately(rate, 1f))
            {
                var samples = new float[audio.samples];
                audio.GetData(samples, 0);
                samples = Narration.Stretch(samples, audio.frequency, rate);
                audio = stretchedNarration = AudioClip.Create(clip.id, samples.Length, 1, audio.frequency, false);
                audio.SetData(samples, 0);
            }
            narrator.clip = audio;
            narrator.volume = session.Data.options.speechVolume;
            narrator.Play();

            // El resaltado sale de la posición real del audio, así que no puede desfasarse.
            var words = ReadAlong.Words(clip.text);
            int shown = -1;
            while (narrator.isPlaying)
            {
                int word = ReadAlong.WordAt(clip.starts, narrator.time * rate);
                if (word != shown)
                {
                    shown = word;
                    bodyText.text = ReadAlong.HighlightSpoken(clip.text, words[word].Index, words[word].Length);
                    KeepInView(words[word].Index);
                }
                yield return null;
            }
            StopReadAloud();
            bodyText.text = StoryBody();
        }

        /// <summary>Desplaza el texto para que la línea que se está narrando quede a la vista.</summary>
        void KeepInView(int charIndex)
        {
            Canvas.ForceUpdateCanvases();
            var content = bodyScroll.content;
            float view = bodyViewport.rect.height, hidden = content.rect.height - view;
            if (hidden <= 0 || charIndex >= bodyText.textInfo.characterCount) return;
            var line = bodyText.textInfo.lineInfo[bodyText.textInfo.characterInfo[charIndex].lineNumber];
            float Depth(float y) => content.rect.yMax -
                content.InverseTransformPoint(bodyText.transform.TransformPoint(new Vector3(0, y))).y;
            float top = Depth(line.ascender), bottom = Depth(line.descender);
            float scrolled = (1 - bodyScroll.verticalNormalizedPosition) * hidden;
            if (top < scrolled || bottom > scrolled + view - 44)
                bodyScroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((top - view * .2f) / hidden);
        }

        void StopReadAloud()
        {
            if (readAlong == null) return;
            StopCoroutine(readAlong);
            readAlong = null;
            narrator.Stop();
            narrator.clip = null;
            if (stretchedNarration != null) Destroy(stretchedNarration);
            SetReadAloudLabel("Read aloud");
        }

        // ───────────────────────── Plantilla de pantalla ─────────────────────────

        void Render(string header, string body, List<(string label, Action action)> buttons, Action back, bool cinematic = false, string sceneNode = null, ScreenLayout layout = ScreenLayout.Standard)
        {
            CloseSecondary();
            bool question = cinematic && session.Engine.State == StoryStateId.Question;
            SetSceneNode(sceneNode ?? pauseScene, cinematic);
            LayoutScreen(cinematic, question, buttons.Count, layout);
            buttonColumn.GetComponent<VerticalLayoutGroup>().enabled = layout != ScreenLayout.Title;
            buttonColumn.GetComponent<ContentSizeFitter>().enabled = layout != ScreenLayout.Title;
            bodyScroll.StopMovement();
            choicesScroll.StopMovement();
            headerText.text = header;
            bodyText.text = body;
            bodyScroll.verticalNormalizedPosition = 1f;
            backAction = back;
            Canvas.ForceUpdateCanvases();

            for (int i = buttonColumn.childCount - 1; i >= 0; i--)
            {
                var child = buttonColumn.GetChild(i);
                child.SetParent(null);
                Destroy(child.gameObject);
            }
            foreach (var (label, action) in buttons) CreateButton(buttonColumn, label, action);
            bool decision = cinematic && session.Engine.State == StoryStateId.Choice;
            if (buttons.Count > 0 && (layout == ScreenLayout.Title || layout == ScreenLayout.Pause || cinematic && !question && !decision))
                    StylePrimary(buttonColumn.GetChild(0).GetComponent<Button>());
            if (layout == ScreenLayout.Title)
            {
                ArrangeTitleButtons();
                buttonColumn.GetChild(0).GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
            }
            Canvas.ForceUpdateCanvases();
            choicesScroll.verticalNormalizedPosition = 1f;
            trackedChoice = null;
            if (question) RefreshAnswerButtons();
            if (cinematic && session.Engine.State == StoryStateId.Choice) RefreshDecisionButtons();
            ConnectNavigation();
            SelectButton(0);
        }

        int SelectedButtonIndex()
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null || selected.transform.parent != buttonColumn) return 0;
            return selected.transform.GetSiblingIndex();
        }

        void SelectButton(int index)
        {
            if (buttonColumn.childCount == 0)
            {
                EventSystem.current.SetSelectedGameObject(null);
                return;
            }
            index = Mathf.Clamp(index, 0, buttonColumn.childCount - 1);
            EventSystem.current.SetSelectedGameObject(buttonColumn.GetChild(index).gameObject);
        }

        void BuildLayout()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = Panel(canvasGo.transform, "Background", Background);
            secondaryRoot = root;
            Stretch(root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildSceneFrame(root);
            BuildGlassFrame(root);

            headerText = Label(root, "Header", 52);
            Stretch(headerText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -110), new Vector2(-60, -30));
            headerText.alignment = TextAlignmentOptions.Left;

            var bodyPanel = Panel(root, "Body", PanelColor, rounded: true);
            storyBodyPanel = bodyPanel;
            Stretch(bodyPanel, new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(60, 110), new Vector2(-20, -130));
            bodyScroll = bodyPanel.gameObject.AddComponent<ScrollRect>();
            bodyScroll.horizontal = false;
            bodyScroll.scrollSensitivity = 30;
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(bodyPanel, false);
            Stretch(viewport, Vector2.zero, Vector2.one, new Vector2(40, 30), new Vector2(-40, -30));
            bodyViewport = viewport;
            bodyText = Label(viewport, "Text", session.Data.options.textSize);
            bodyText.rectTransform.anchorMin = new Vector2(0, 1);
            bodyText.rectTransform.anchorMax = new Vector2(1, 1);
            bodyText.rectTransform.pivot = new Vector2(0.5f, 1);
            bodyText.rectTransform.offsetMin = Vector2.zero;
            bodyText.rectTransform.offsetMax = Vector2.zero;
            bodyText.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            bodyText.lineSpacing = 8;
            bodyText.paragraphSpacing = 4;
            bodyScroll.viewport = viewport;
            bodyScroll.content = bodyText.rectTransform;

            choicesViewport = Panel(root, "Choice viewport", new Color(0, 0, 0, 0));
            choicesViewport.gameObject.AddComponent<RectMask2D>();
            choicesScroll = choicesViewport.gameObject.AddComponent<ScrollRect>();
            choicesScroll.viewport = choicesViewport;
            choicesScroll.horizontal = false;
            choicesScroll.movementType = ScrollRect.MovementType.Clamped;
            choicesScroll.scrollSensitivity = 32;
            buttonColumn = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            buttonColumn.SetParent(choicesViewport, false);
            buttonColumn.pivot = new Vector2(.5f, 1);
            Stretch(buttonColumn, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
            buttonColumn.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            choicesScroll.content = buttonColumn;
            var layout = buttonColumn.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;

            BuildSceneActions(root);

            var toast = Panel(root, "Toast", PanelColor, rounded: true);
            Stretch(toast, new Vector2(.66f, 0), new Vector2(1, 0), new Vector2(8, 125), new Vector2(-44, 208));
            toastPanel = toast.gameObject;
            toast.GetComponent<Image>().raycastTarget = false;
            toastText = Label(toast, "Text", 24);
            Stretch(toastText.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 8), new Vector2(-20, -8));
            toastText.alignment = TextAlignmentOptions.Left;
            toastText.color = new Color(0.95f, 0.75f, 0.45f);
            toastText.text = string.Empty;
            toastGroup = toastPanel.AddComponent<CanvasGroup>();
            toastPanel.SetActive(false);

            AddScrollFade(bodyPanel, bodyScroll, 33, 44);
            scrollHint = Label(bodyPanel, "ScrollHint", 20);
            Stretch(scrollHint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 2), new Vector2(-40, 30));
            scrollHint.alignment = TextAlignmentOptions.Right;
            scrollHint.text = $"<color={Muted}>More below · mouse wheel, PgDn or right stick</color>";
            scrollHint.gameObject.SetActive(false);
            scrollHint.raycastTarget = false;
        }

        void ApplyTextSize() => bodyText.fontSize = session.Data.options.textSize;

        Button CreateButton(Transform parent, string label, Action onClick, float width = -1)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(StoryFocusRing));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = Color.white;
            FrameBorder((RectTransform)go.transform, new Color(.68f, .57f, .70f, .75f));
            go.GetComponent<StoryFocusRing>().Build();

            var button = go.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = Color.Lerp(ButtonColor, ButtonSelected, 0.65f);
            colors.selectedColor = ButtonSelected;
            colors.pressedColor = new Color(.39f, .26f, .38f, .95f);
            colors.disabledColor = new Color(.13f, .11f, .17f, .72f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            var text = Label(go.transform, "Label", parent == buttonColumn && confirmAnswer != null && confirmAnswer.gameObject.activeSelf ? 25 : 27);
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 8), new Vector2(-20, -8));
            text.text = label;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;

            var le = go.GetComponent<LayoutElement>();
            if (width > 0) le.preferredWidth = width;
            var availableWidth = width > 0 ? width : ((RectTransform)parent).rect.width;
            le.minHeight = Mathf.Max(60, text.GetPreferredValues(label, Mathf.Max(240, availableWidth - 46), 0).y + 20);
            return button;
        }

        static RectTransform Panel(Transform parent, string name, Color color, bool rounded = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            if (rounded)
            {
                image.sprite = RoundedPanelSprite();
                image.type = Image.Type.Sliced;
                // Sombra suave: da sensación de profundidad/producción sin tocar el estilo pixel art.
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
                shadow.effectDistance = new Vector2(0f, -6f);
                shadow.useGraphicAlpha = true;
            }
            return go.GetComponent<RectTransform>();
        }

        static Sprite roundedPanelSprite;

        /// <summary>Dirección gráfica: esquinas suaves para los paneles principales (lectura, cuadro de diálogo
        /// emergente), generadas en código para no depender de ningún archivo de arte adicional.
        /// No se usa en botones ni tarjetas que ya llevan un borde propio (<see cref="FrameBorder"/>),
        /// para no mezclar un marco recto con una esquina redonda.</summary>
        static Sprite RoundedPanelSprite()
        {
            if (roundedPanelSprite != null) return roundedPanelSprite;
            const int size = 64;
            const float radius = 20f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                float dx = fx < radius ? radius - fx : (fx > size - radius ? fx - (size - radius) : 0f);
                float dy = fy < radius ? radius - fy : (fy > size - radius ? fy - (size - radius) : 0f);
                float alpha = dx == 0f || dy == 0f ? 1f : Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 1f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            const float border = radius + 4;
            roundedPanelSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            roundedPanelSprite.name = "StoryBranchRoundedPanel";
            return roundedPanelSprite;
        }

        static TextMeshProUGUI Label(Transform parent, string name, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = bodyFont;
            t.fontSize = size;
            t.color = new Color(0.92f, 0.92f, 0.90f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = true;
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        void Toast(string message)
        {
            toastText.text = message;
            toastPanel.SetActive(true);
            toastUntil = Time.unscaledTime + 3.5f;
            if (toastAnim != null) StopCoroutine(toastAnim);
            toastAnim = StartCoroutine(PopIn(toastPanel.transform, toastGroup));
        }

        /// <summary>Entrada suave (escala + fundido) para notificaciones puntuales: una señal de "producido"
        /// barata de lograr que no requiere arte nuevo ni cambia el estilo pixel art del resto de la interfaz.</summary>
        static IEnumerator PopIn(Transform t, CanvasGroup group)
        {
            const float duration = 0.16f;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < duration)
            {
                float p = Mathf.Clamp01((Time.unscaledTime - start) / duration);
                float eased = 1f - (1f - p) * (1f - p); // ease-out cuadrático
                t.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, eased);
                if (group != null) group.alpha = eased;
                yield return null;
            }
            t.localScale = Vector3.one;
            if (group != null) group.alpha = 1f;
        }

        // ───────────────────────── Entrada ─────────────────────────

        void Update()
        {
            if (toastPanel.activeSelf && Time.unscaledTime > toastUntil) toastPanel.SetActive(false);
            TickSceneAnimation();
            TickMusic();
            TickSceneFade();
            if (FullscreenShortcutPressed()) ToggleFullscreen();
#if ENABLE_INPUT_SYSTEM
            if ((Keyboard.current?.vKey.wasPressedThisFrame ?? false) ||
                (Gamepad.current?.rightShoulder.wasPressedThisFrame ?? false)) AdvanceSceneView();
#else
            if (Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.JoystickButton5)) AdvanceSceneView();
#endif
            if (secondaryScreen == null) RevealSelectedChoice();
            bool overflow = storyBodyPanel.gameObject.activeSelf && bodyText.rectTransform.rect.height > bodyViewport.rect.height + 4f;
            scrollHint.gameObject.SetActive(overflow && bodyScroll.verticalNormalizedPosition > 0.02f);
            if (CancelPressed() || MenuPressed())
            {
                if (!CloseOptionsDropdown()) backAction?.Invoke();
                return;
            }

            CycleKeyboardFocus();
            if (secondaryScreen != null)
            {
                UpdateSecondaryFocus();
                return;
            }
            float scroll = ScrollInput();
            if (Mathf.Abs(scroll) > 0.1f)
                bodyScroll.verticalNormalizedPosition = Mathf.Clamp01(bodyScroll.verticalNormalizedPosition + scroll * Time.unscaledDeltaTime);

            if (inStory && readAlong == null && PointerClicked(out var pos)) OnTextClicked(pos);

            // Si la selección se pierde (clic en el vacío), el teclado o el mando recuperan el primer botón.
            if (EventSystem.current.currentSelectedGameObject == null && buttonColumn.childCount > 0 && NavigationPressed())
                SelectButton(0);
        }

        void OnTextClicked(Vector2 screenPos)
        {
            var state = session.Engine.State;
            if (state != StoryStateId.Reading && state != StoryStateId.Choice) return;
            int index = TMP_TextUtilities.FindIntersectingWord(bodyText, screenPos, null);
            if (index < 0) return;
            string word = bodyText.textInfo.wordInfo[index].GetWord();

            if (session.Signals.TryNotice(session.Engine.CurrentNode, word)) return;

            var entry = session.Glossary.Find(word);
            if (entry == null)
            {
                Toast($"“{word}” is not in this story's glossary.");
                return;
            }
            PauseMenu();
            OpenGlossary(entry, ResumeFromMenu);
        }

#if ENABLE_INPUT_SYSTEM
        static bool CancelPressed() =>
            (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
            (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false);

        static bool NavigationPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                               kb.tabKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.25f || pad.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                                   pad.buttonSouth.wasPressedThisFrame);
        }

        static float ScrollInput()
        {
            float v = Gamepad.current?.rightStick.ReadValue().y ?? 0f;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.pageUpKey.isPressed) v += 1f;
                if (Keyboard.current.pageDownKey.isPressed) v -= 1f;
            }
            return v;
        }

        static bool PointerClicked(out Vector2 pos)
        {
            pos = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            return Mouse.current?.leftButton.wasPressedThisFrame ?? false;
        }
#else
        static bool CancelPressed() => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1);
        static bool NavigationPressed() => Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.5f;
        static float ScrollInput() => (Input.GetKey(KeyCode.PageUp) ? 1f : 0f) - (Input.GetKey(KeyCode.PageDown) ? 1f : 0f);

        static bool PointerClicked(out Vector2 pos)
        {
            pos = Input.mousePosition;
            return Input.GetMouseButtonDown(0);
        }
#endif
    }
}
