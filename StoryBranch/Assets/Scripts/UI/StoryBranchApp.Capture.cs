using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace StoryBranch
{
    /// <summary>Recorrido automático para revisar la interfaz sin intervención:
    /// <c>StoryBranch.x86_64 -capturas /ruta/carpeta</c> guarda capturas de cada pantalla y cierra.
    /// Usa un guardado propio dentro de esa carpeta, así no toca la partida del jugador.</summary>
    public partial class StoryBranchApp
    {
        static string CaptureDirFromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-capturas");
            if (i < 0 || i + 1 >= args.Length) return null;
            Directory.CreateDirectory(args[i + 1]);
            return args[i + 1];
        }

        IEnumerator CaptureTour(string dir)
        {
            session.ResetProgress();
            session.Data.options.readAloud = true;
            int n = 0;
            const int width = 1280, height = 720;
            var renderCamera = new GameObject("Preview capture camera", typeof(Camera)).GetComponent<Camera>();
            renderCamera.enabled = false;
            renderCamera.clearFlags = CameraClearFlags.SolidColor;
            renderCamera.backgroundColor = Color.black;
            var frame = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            renderCamera.targetTexture = frame;
            var canvas = GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = renderCamera;
            canvas.planeDistance = 10;
            IEnumerator Shot(string name, float wait = 0.6f)
            {
                yield return new WaitForSecondsRealtime(wait);
                Canvas.ForceUpdateCanvases();
                renderCamera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = frame;
                var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(dir, $"{++n:00}_{name}.png"), pixels.EncodeToPNG());
                Destroy(pixels);
                yield return null;
            }

            void Require(bool condition, string message)
            {
                if (condition) return;
                Debug.LogError("[UI review] " + message);
                Application.Quit(2);
                throw new InvalidOperationException(message);
            }

            var e = session.Engine;
            yield return Shot("main_menu");
            ShowEpisodeSelect();
            yield return Shot("episode_select");
            session.StartEpisode("e1");
            ConfirmNewStory(session.GetEpisode("e2"));
            yield return Shot("new_story_confirmation");
            Require(EventSystem.current.currentSelectedGameObject == focusOrder[1].gameObject,
                "The safer No action should be selected first.");
            ((UnityEngine.UI.Button)focusOrder[1]).onClick.Invoke();
            Require(e.Episode.id == "e1" && session.Data.hasCurrent, "No should keep the original story.");
            ConfirmNewStory(session.GetEpisode("e2"));
            ((UnityEngine.UI.Button)focusOrder[2]).onClick.Invoke();
            Require(e.Episode.id == "e2", "Yes should start the requested episode.");
            LeaveStory();
            session.ResetProgress();
            ShowOptions();
            yield return Shot("options");
            var sliders = secondaryScreen.GetComponentsInChildren<UnityEngine.UI.Slider>();
            Require(sliders.Length == 4 && modeControl.options.Count == 2 && sizeControl.options.Count == 5,
                "Options should use four sliders and two dropdowns.");
            float originalSize = session.Data.options.textSize;
            float originalSpeed = session.Data.options.speechRate;
            sliders[0].value = 8;
            sliders[1].value = 0;
            Require(session.Data.options.textSize == 40 && session.Data.options.speechRate == .75f,
                "Reading sliders did not apply their values.");
            session.Data.options.textSize = originalSize;
            session.Data.options.speechRate = originalSpeed;
            ApplyTextSize();
            ShowOptions();
            yield return null; // TMP initializes its dropdown animation in Start.
            sizeControl.Show();
            yield return Shot("options_window_sizes");
            Require(sizeControl.IsExpanded && sizeControl.GetComponentsInChildren<UnityEngine.UI.Toggle>().Length == 5,
                "The window size dropdown did not open with all choices.");
            sizeControl.Hide();
            ShowDisplay(ShowOptions);
            yield return Shot("display");
#if UNITY_STANDALONE_WIN
            persistDisplay = false;
            int savedWidth = Screen.width;
            int savedHeight = Screen.height;
            ToggleFullscreen();
            yield return new WaitForSecondsRealtime(.6f);
            Require(Screen.fullScreenMode == FullScreenMode.FullScreenWindow, "Full screen mode was not applied.");
            SetWindowSize(960, 540);
            yield return new WaitForSecondsRealtime(.6f);
            Require(Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width <= 960 && Screen.height <= 540,
                "The selected window size was not applied.");
            SetWindowSize(savedWidth, savedHeight);
            yield return new WaitForSecondsRealtime(.4f);
            persistDisplay = true;
#endif
            CloseDisplay();
            ConfirmReset();
            yield return Shot("reset_confirmation");
            ShowGallery();
            yield return Shot("gallery_locked");

#if ENABLE_INPUT_SYSTEM
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();

            IEnumerator KeyPress(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return new WaitForSecondsRealtime(.08f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
            }

            IEnumerator PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton button)
            {
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button));
                yield return new WaitForSecondsRealtime(.08f);
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;
                yield return null;
            }
#endif
            foreach (var key in new[] { "e1", "e2", "e3" })
            {
                ResetInterfaceRun();
                session.StartEpisode(key);
                session.Data.options.readAloud = true;
                session.Data.options.textSize = key == "e3" ? 38 : 28;
                ApplyTextSize();
                EnterStory();
                yield return Shot(key + "_opening");
                var glossaryLabel = dialogueGlossary.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                glossaryLabel.ForceMeshUpdate();
                Require(!glossaryLabel.isTextOverflowing, "Glossary label exceeds its button.");
                if (key == "e3")
                {
                    // Guion de E3-01 a mitad de la conversación: habla Marta y luego la agente.
                    for (int step = 0; step < 3; step++) NextScriptLine();
                    yield return Shot("e3_script_marta");
                    for (int step = 0; step < 3; step++) NextScriptLine();
                    yield return Shot("e3_script_agent");
                }
                ShowWholeScript();   // las escenas con guion se revisan con todas sus líneas a la vista
                Require(!headerText.gameObject.activeSelf && !menuShade.activeSelf, "The story header must stay hidden.");
                if (key == "e3")
                {
                    Require(bodyText.rectTransform.rect.height > bodyViewport.rect.height, "Large text should scroll.");
                    bodyScroll.verticalNormalizedPosition = .45f;
                    // E3-01 tiene guion: el plano pasa solo de la estación al apartamento, sin botón.
                    Require(displayedView == 1 && !nextSceneView.gameObject.activeSelf, "The script should end in the apartment, with no view button.");
                    Require(characterImages.Count == 2 && characterImages.TrueForAll(image =>
                        image.gameObject.activeSelf && image.texture != null), "Apartment characters missing.");
                    yield return Shot("e3_apartment_view");
                    PauseMenu();
                    ShowEpisodeStatus();
                    PauseMenu();
                    ResumeFromMenu();
                    Require(displayedView == 1 && Mathf.Abs(bodyScroll.verticalNormalizedPosition - .45f) < .08f,
                        "Returning from episode status lost the shot or reading position.");
                    session.Data.options.textSize = 28;
                    ApplyTextSize();
                    Canvas.ForceUpdateCanvases();
                    bodyScroll.verticalNormalizedPosition = 0;
                    yield return Shot("e3_apartment_dialogue", 3.6f);
                    Require(bodyText.text.Contains("We need 4.9 per applicant."), "Agent dialogue missing.");
                    buttonColumn.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Require(e.State == StoryStateId.Question, "Continue did not open the apartment question.");
                }

                if (key == "e1")
                {
                    session.Data.options.textSize = 40; // obliga a desplazar el texto durante la lectura
                    ApplyTextSize();
                    foreach (float rate in new[] { 1f, 1.5f })
                    {
                        session.Data.options.speechRate = rate;
                        StartReadAloud();
                        yield return new WaitForSecondsRealtime(12f);
                        var clip = Narration.Find(e.CurrentNode.id, e.CurrentLevel, e.CurrentText);
                        Require(clip != null && narrator.isPlaying && narrator.time > 10f, "The narration is not playing.");
                        Require(music.isPlaying && musicTrack == "e1" && music.volume > 0 && music.volume < session.Data.options.musicVolume * .5f,
                            "The episode music should play softly under the narration.");
                        var word = ReadAlong.Words(clip.text)[ReadAlong.WordAt(clip.starts, narrator.time * rate)];
                        Debug.Log($"[Tour] x{rate}: {narrator.time:0.00}s «{word.Value}» scroll={bodyScroll.verticalNormalizedPosition:0.00}");
                        Require(bodyText.text == ReadAlong.HighlightSpoken(clip.text, word.Index, word.Length),
                            "The highlighted word is not the one being spoken.");
                        if (rate == 1f) yield return Shot("read_aloud");
                        StopReadAloud();
                    }
                    session.Data.options.speechRate = 1f;
                    session.Data.options.textSize = 28;
                    ApplyTextSize();
                    RenderStory();
#if ENABLE_INPUT_SYSTEM
                    yield return KeyPress(Key.Enter);
                    Require(e.State == StoryStateId.Question, "Enter did not open the question.");
                    yield return PadPress(GamepadButton.DpadDown);
                    Require(SelectedButtonIndex() == 1, "D-pad did not move focus to the second answer.");
                    yield return PadPress(GamepadButton.South);
                    Require(markedAnswer == AnswerOrder(e.CurrentQuestion)[1] && e.State == StoryStateId.Question,
                        "A should mark an answer without applying it.");
                    yield return PadPress(GamepadButton.Start);
#else
                    e.Continue();
                    MarkAnswer(AnswerOrder(e.CurrentQuestion)[1]);
                    PauseMenu();
#endif
                    Require(!inStory && pauseScene != null, "Opening the menu did not pause the story.");
                    yield return Shot("menu_open");
                    ShowEpisodeStatus();
                    yield return Shot("episode_status");
                    PauseMenu();
                    ShowGlossary();
                    yield return Shot("glossary");
                    var entry = session.Glossary.Find("operating");
                    if (entry != null)
                    {
                        OpenGlossary(entry, PauseMenu);
                        int before = session.Glossary.Points;
                        int cost = session.Glossary.CostOf(entry);
                        RevealGlossaryWord();
                        Require(session.Glossary.Points == before - cost && revealedGlossary.Contains(entry),
                            "The glossary reveal did not use the selected word's cost.");
                    }
                    yield return Shot("glossary_definition");
                    PauseMenu();
                    ShowLog(PauseMenu);
                    yield return Shot("log_empty");
                    PauseMenu();
#if ENABLE_INPUT_SYSTEM
                    yield return KeyPress(Key.Escape);
#else
                    ResumeFromMenu();
#endif
                    Require(inStory && markedAnswer == AnswerOrder(e.CurrentQuestion)[1] && SelectedButtonIndex() == 1,
                        "The menu lost the selected answer or focus.");
                    yield return Shot("answer_selected");
#if ENABLE_INPUT_SYSTEM
                    for (int i = 0; i < 3; i++) yield return KeyPress(Key.Tab);
                    Require(EventSystem.current.currentSelectedGameObject == confirmAnswer.gameObject, "Tab could not reach confirmation.");
                    yield return PadPress(GamepadButton.South);
#else
                    ConfirmSelection();
#endif
                    Require(e.State == StoryStateId.Feedback && e.LastFeedback.Chosen == AnswerOrder(e.LastFeedback.Question)[1],
                        "The answer was not confirmed.");
                    yield return Shot("answer_feedback");
                }

                bool miss = key == "e2";
                var repeat = new System.Collections.Generic.Dictionary<string, int>();
                for (int step = 0; step < 240 && e.State != StoryStateId.Ending; step++)
                {
                    switch (e.State)
                    {
                        case StoryStateId.Reading:
                        {
                            if (e.CurrentText.Length <= 240 && !repeat.ContainsKey("short"))
                            {
                                repeat["short"] = 1;
                                yield return Shot(key + "_short_passage");
                            }
                            e.Continue();
                            break;
                        }
                        case StoryStateId.Question:
                        {
                            var q = e.CurrentQuestion;
                            MarkAnswer(miss ? (q.correct + 1) % q.options.Count : q.correct);
                            ConfirmSelection();
                            if (miss)
                            {
                                yield return Shot(e.LastFeedback.MustReread ? "first_miss" : "second_miss");
                                miss = e.LastFeedback.MustReread;
                            }
                            break;
                        }
                        case StoryStateId.Feedback:
                            e.Continue();
                            break;
                        case StoryStateId.Choice:
                        {
                            var id = e.CurrentNode.id;
                            repeat.TryGetValue(id, out var used);
                            repeat[id] = used + 1;
                            if (repeat.Count <= 2) yield return Shot(key + "_decision");
                            var choices = e.GetAvailableChoices();
                            if (id == "E2-01" && used == 0)
                            {
                                var close = buttonColumn.GetChild(1).GetComponent<UnityEngine.UI.Button>();
                                Require(close.interactable && close.GetComponentInChildren<TMPro.TextMeshProUGUI>().text.Contains("2 uses left"),
                                    "Closing the ad should be available and display two remaining uses.");
                            }
                            if (id == "E3-01")
                            {
                                buttonColumn.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                                confirmAnswer.onClick.Invoke();
                                Require(e.CurrentNode.id == "E3-02" && characterImages.TrueForAll(image =>
                                    !image.gameObject.activeSelf), "Unable to advance cleanly to E3-02.");
                                Debug.Log("[UI review] Apartment dialogue visible in E3-01; advanced to E3-02 and cleared its sprites.");
                            }
                            else e.Choose(choices[Math.Min(used, choices.Count - 1)]);
                            break;
                        }
                    }
                    Require(!e.IsStuck, "No route available in " + key);
                }
                Require(e.State == StoryStateId.Ending, "Route did not finish in " + key);
                Debug.Log("[UI review] Reached " + e.CurrentNode.id + " " + e.CurrentNode.endingId);
                yield return Shot(key + "_ending");
                ShowLog(RenderEnding);
                yield return Shot(key + "_decision_log");
            }
            ShowGallery();
            yield return Shot("gallery_unlocked");
            var galleryEpisode = session.GetEpisode("e2");
            var galleryEnding = galleryEpisode.endings.Find(end => session.Endings.Unlocked.Contains(end.id));
            Require(galleryEnding != null, "The completed ending should appear in the gallery.");
            ShowEndingCard(galleryEpisode, galleryEnding, galleryEpisode.nodes.Find(node => node.endingId == galleryEnding.id)?.id);
            yield return Shot("view_ending");
            ShowAchievements();
            yield return Shot("achievements");
#if ENABLE_INPUT_SYSTEM
            InputSystem.RemoveDevice(gamepad);
            InputSystem.RemoveDevice(keyboard);
#endif
            int castViews = 0;
            session.Data.options.textSize = 28;
            ApplyTextSize();
            foreach (var episode in session.Episodes)
            {
                session.StartEpisode(episode.id);
                var snapshot = e.Capture();
                snapshot.level = "B2";
                foreach (var node in episode.nodes)
                {
                    if (node.type == NodeTypes.Cut || !sceneViews.TryGetValue(node.id, out var views)
                        || !Array.Exists(views, view => view.characters?.Length > 0)) continue;
                    snapshot.nodeId = node.id;
                    LeaveStory();
                    ResetInterfaceRun();
                    e.Resume(episode, snapshot);
                    if (node.type == NodeTypes.Ending)
                    {
                        e.AdvanceAfterReading();
                        RenderEnding();
                    }
                    else EnterStory();
                    toastPanel.SetActive(false);
                    if (CurrentScript().Count > 0)
                    {
                        // Escena con guion: el plano y las expresiones los decide el guion, no el botón de vistas.
                        ShowWholeScript();
                        toastPanel.SetActive(false);
                        Require(!nextSceneView.gameObject.activeSelf, "Scripted scenes must not show the view button: " + node.id);
                        var finalCast = views[displayedView].characters ?? Array.Empty<SceneCharacter>();
                        Require(characterImages.FindAll(image => image.gameObject.activeSelf).Count == finalCast.Length,
                            "Unexpected cast size in " + node.id);
                        Canvas.ForceUpdateCanvases();
                        yield return Shot($"cast_{node.id}_script");
                        castViews++;
                        continue;
                    }
                    for (int i = 0; i < views.Length; i++)
                    {
                        Require(displayedView == i, "View selection failed in " + node.id);
                        var expected = views[i].characters ?? Array.Empty<SceneCharacter>();
                        var active = characterImages.FindAll(image => image.gameObject.activeSelf);
                        Require(active.Count == expected.Length, "Unexpected cast size in " + node.id);
                        for (int j = 0; j < expected.Length; j++)
                            Require(active[j].texture != null && active[j].texture.name == expected[j].sprite,
                                "Unexpected expression in " + node.id);
                        if (expected.Length > 0)
                        {
                            Canvas.ForceUpdateCanvases();
                            bodyScroll.verticalNormalizedPosition = node.id == "E1-12" ? .46f : 0;
                            yield return Shot($"cast_{node.id}_{i + 1}");
                            castViews++;
                        }
                        if (i + 1 < views.Length) nextSceneView.onClick.Invoke();
                    }
                }
            }
            // Pantallas del manual de usuario que no aparecen antes.
            LeaveStory();
            session.ResetProgress();
            session.Data.options.readAloud = true;
            ResetInterfaceRun();
            session.StartEpisode("e1");
            EnterStory();
            ShowWholeScript();
            session.Signals.TryNotice(e.CurrentNode, "citizen");
            yield return Shot("manual_signal");
            toastPanel.SetActive(false);
            e.Continue();
            yield return Shot("manual_question");
            e.Answer((e.CurrentQuestion.correct + 1) % e.CurrentQuestion.options.Count);
            Require(e.LastFeedback.MustReread, "A first wrong answer should ask for a second reading.");
            yield return Shot("manual_not_quite");
            session.Comprehension.Data.b1 = .2f; // dominio bajo: la relectura resalta el pasaje
            e.Continue();
            yield return Shot("manual_reread");
            e.Continue();
            e.Answer(e.CurrentQuestion.correct);
            yield return Shot("manual_feedback");
            e.Continue();
            e.Choose(e.GetAvailableChoices()[0]);
            toastPanel.SetActive(false);
            ShowDecisionHistory(ShowMainMenu);
            yield return Shot("manual_decision_log");

            Debug.Log($"[UI review] Checked {castViews} composed views in the Windows player.");
            Debug.Log("[UI review] Passed overview, choices, pause, shots, short and large text.");
            session.ResetProgress();
            renderCamera.targetTexture = null;
            frame.Release();
            Destroy(frame);
            Application.Quit();
        }
    }
}
