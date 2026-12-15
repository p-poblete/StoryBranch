using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StoryBranch
{
    public partial class StoryBranchApp
    {
        RectTransform secondaryRoot;
        RectTransform secondaryScreen;
        ScrollRect secondaryScroll;
        readonly Color secondaryPanel = new(.13f, .10f, .16f, .91f);
        readonly Color secondaryBorder = new(.57f, .46f, .56f, .87f);
        readonly Color routeColor = new(1f, .75f, .62f);
        readonly Color unexploredColor = new(.74f, .60f, .79f);

        RectTransform StartSecondary(string title, Action back, bool centered = false, string sceneNode = null)
        {
            LeaveStory();
            Render("", "", new(), back, sceneNode: sceneNode);
            toastPanel.SetActive(false);
            menuShade.SetActive(false);
            titleShade.gameObject.SetActive(true);
            titleShade.color = new Color(1, 1, 1, .76f);
            headerText.gameObject.SetActive(false);
            storyBodyPanel.gameObject.SetActive(false);
            choicesViewport.gameObject.SetActive(false);
            secondaryScreen = Panel(secondaryRoot, title, Color.clear);
            Stretch(secondaryScreen, new Vector2(.048f, .065f),
                new Vector2(.952f, .93f), Vector2.zero, Vector2.zero);
            var heading = SecondaryLabel(secondaryScreen, title, 62);
            if (titleFontAsset != null) heading.font = titleFontAsset;
            Stretch(heading.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -86),
                new Vector2(-153, 0));
            var close = SecondaryButton(secondaryScreen, "Back", back);
            Stretch((RectTransform)close.transform, Vector2.one, Vector2.one, new Vector2(-135, -64), Vector2.zero);
            var body = Panel(secondaryScreen, "Content", Color.clear);
            Stretch(body, new Vector2(centered ? .15f : 0, 0), new Vector2(centered ? .85f : 1, 1),
                Vector2.zero, new Vector2(0, -100));
            return body;
        }

        void CloseSecondary()
        {
            choicesViewport.gameObject.SetActive(true);
            if (secondaryScreen == null) return;
            secondaryScreen.gameObject.SetActive(false);
            Destroy(secondaryScreen.gameObject);
            secondaryScreen = null;
            secondaryScroll = null;
            modeControl = null;
            sizeControl = null;
        }

        TextMeshProUGUI SecondaryLabel(Transform parent, string text, int size)
        {
            var label = Label(parent, "Text", size);
            label.text = text;
            label.raycastTarget = false;
            return label;
        }

        TextMeshProUGUI CardLabel(RectTransform card, string text, int size, float top, float bottom = 10)
        {
            var label = SecondaryLabel(card, text, size);
            Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, bottom), new Vector2(-18, -top));
            return label;
        }

        Button SecondaryButton(Transform parent, string text, Action selected)
        {
            var button = CreateButton(parent, text, selected);
            focusOrder.Add(button);
            return button;
        }

        void FinishSecondary(Selectable selected = null)
        {
            for (int i = 0; i < focusOrder.Count; i++)
            {
                var button = focusOrder[i];
                var previous = focusOrder[(i + focusOrder.Count - 1) % focusOrder.Count];
                var next = focusOrder[(i + 1) % focusOrder.Count];
                button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = button is Slider ? null : previous,
                    selectOnRight = button is Slider ? null : next,
                    selectOnUp = previous, selectOnDown = next
                };
            }
            Canvas.ForceUpdateCanvases();
            EventSystem.current.SetSelectedGameObject((selected ?? focusOrder[0]).gameObject);
        }

        void UpdateSecondaryFocus()
        {
            var current = EventSystem.current.currentSelectedGameObject;
            if (current == null && NavigationPressed())
            {
                EventSystem.current.SetSelectedGameObject(focusOrder[0].gameObject);
                return;
            }
            if (secondaryScroll == null) return;
            float amount = ScrollInput() * Time.unscaledDeltaTime;
            if (Mathf.Abs(amount) > .0001f)
            {
                if (secondaryScroll.horizontal)
                    secondaryScroll.horizontalNormalizedPosition = Mathf.Clamp01(secondaryScroll.horizontalNormalizedPosition - amount);
                else
                    secondaryScroll.verticalNormalizedPosition = Mathf.Clamp01(secondaryScroll.verticalNormalizedPosition + amount);
                return;
            }
            if (current == null || !current.transform.IsChildOf(secondaryScroll.content)) return;
            // Let pointer scrolling work independently of keyboard focus.
            if (!NavigationPressed() && current == lastSecondaryFocus) return;
            lastSecondaryFocus = current;
            ScrollRect scroll = secondaryScroll;
            var rect = (RectTransform)current.transform;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rect);
            var view = scroll.viewport.rect;
            if (scroll.horizontal)
            {
                float hidden = scroll.content.rect.width - view.width;
                if (hidden <= 0) return;
                float offset = bounds.min.x < view.xMin ? bounds.min.x - view.xMin :
                    Mathf.Max(0, bounds.max.x - view.xMax);
                scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + offset / hidden);
            }
            else
            {
                float hidden = scroll.content.rect.height - view.height;
                if (hidden <= 0) return;
                float offset = bounds.max.y > view.yMax ? bounds.max.y - view.yMax :
                    Mathf.Min(0, bounds.min.y - view.yMin);
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + offset / hidden);
            }
        }

        GameObject lastSecondaryFocus;

        RectTransform SecondaryScroll(RectTransform area, float length, bool horizontal)
        {
            var frame = Panel(area, "Scroll frame", new Color(.10f, .07f, .14f, .50f));
            Stretch(frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var viewport = Panel(frame, "Viewport", Color.clear);
            Stretch(viewport, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Panel(viewport, "Scrollable content", Color.clear);
            content.GetComponent<Image>().raycastTarget = false;
            if (horizontal)
            {
                content.pivot = new Vector2(0, .5f);
                Stretch(content, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(length, 0));
            }
            else
            {
                content.pivot = new Vector2(.5f, 1f);
                Stretch(content, Vector2.up, Vector2.one, new Vector2(0, -length), Vector2.zero);
            }
            var scroll = frame.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.scrollSensitivity = 44;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            if (horizontal)
            {
                var track = Panel(frame, "Route scrollbar", new Color(.22f, .15f, .28f));
                Stretch(track, Vector2.zero, Vector2.right, new Vector2(10, 3), new Vector2(-10, 17));
                Stretch(viewport, Vector2.zero, Vector2.one, new Vector2(0, 21), Vector2.zero);
                var handle = Panel(track, "Thumb", unexploredColor);
                Stretch(handle, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.handleRect = handle;
                bar.targetGraphic = handle.GetComponent<Image>();
                bar.navigation = new Navigation { mode = Navigation.Mode.None };
                scroll.horizontalScrollbar = bar;
            }
            else
            {
                AddScrollFade(frame, scroll, 0, 56);
                var track = Panel(frame, "List scrollbar", new Color(.22f, .15f, .28f));
                Stretch(track, Vector2.right, Vector2.one, new Vector2(-12, 6), new Vector2(-4, -6));
                Stretch(viewport, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16, 0));
                var handle = Panel(track, "Thumb", routeColor);
                Stretch(handle, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.BottomToTop;
                bar.handleRect = handle;
                bar.targetGraphic = handle.GetComponent<Image>();
                bar.navigation = new Navigation { mode = Navigation.Mode.None };
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            secondaryScroll = scroll;
            Canvas.ForceUpdateCanvases();
            scroll.normalizedPosition = new Vector2(0, 1);
            return content;
        }

        RectTransform MenuCard(RectTransform container, int column, int columns, float top, float height)
        {
            var card = Panel(container, "Card", secondaryPanel);
            Stretch(card, new Vector2(column / (float)columns, 1), new Vector2((column + 1f) / columns, 1),
                new Vector2(8, -top - height), new Vector2(-8, -top));
            FrameBorder(card, secondaryBorder);
            return card;
        }

        void FrameBorder(RectTransform card, Color color)
        {
            FrameEdge(card, color, Vector2.up, Vector2.one, new Vector2(0, -2), Vector2.zero);
            FrameEdge(card, color, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 2));
            FrameEdge(card, color, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(2, 0));
            FrameEdge(card, color, Vector2.right, Vector2.one, new Vector2(-2, 0), Vector2.zero);
        }

        void FrameEdge(RectTransform card, Color color, Vector2 min, Vector2 max, Vector2 lower, Vector2 upper)
        {
            var edge = Panel(card, "Frame edge", color);
            edge.GetComponent<Image>().raycastTarget = false;
            Stretch(edge, min, max, lower, upper);
        }

        void TopRule(RectTransform card, Color color)
        {
            var rule = Panel(card, "Top rule", color);
            rule.GetComponent<Image>().raycastTarget = false;
            Stretch(rule, Vector2.up, Vector2.one, Vector2.zero, new Vector2(0, 3));
        }

        void CardButton(RectTransform card, string text, Action action, int row)
        {
            var button = SecondaryButton(card, text, action);
            float top = -154 - row * 75;
            Stretch((RectTransform)button.transform, Vector2.up, Vector2.one, new Vector2(18, top - 63), new Vector2(-18, top));
        }

        void ShowEpisodeSelect()
        {
            var body = StartSecondary("Choose a story", ShowMainMenu);
            var intro = SecondaryLabel(body, "Choose an episode. Each story stands alone and has three endings.", 28);
            Stretch(intro.rectTransform, Vector2.up, Vector2.one, new Vector2(8, -59), new Vector2(-8, -5));
            if (session.Episodes.Count == 0)
            {
                intro.text = "No stories found.";
                FinishSecondary();
                return;
            }

            var cardArea = Panel(body, "Episodes", Color.clear);
            Stretch(cardArea, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -70));
            const float height = 554;
            var content = SecondaryScroll(cardArea, Mathf.CeilToInt(session.Episodes.Count / 3f) * (height + 18), false);
            for (int i = 0; i < session.Episodes.Count; i++)
            {
                var episode = session.Episodes[i];
                var card = MenuCard(content, i % 3, 3, 5 + i / 3 * (height + 18), height);
                string cover = episode.id switch { "e1" => "E1-05", "e2" => "E2-03", "e3" => "E3-03", _ => episode.startNode };
                AddSceneThumbnail(card, cover, 224);
                CardBadge(card, $"Episode {i + 1:00}", 255);
                var title = CardLabel(card, episode.title, 41, 306, 165);
                if (titleFontAsset != null) title.font = titleFontAsset;
                int found = episode.endings.Count(e => session.Endings.Unlocked.Contains(e.id));
                CardLabel(card, $"<color={Muted}>{episode.subtitle}</color>\n<size=82%>{found} / {episode.endings.Count} endings discovered</size>", 27, 365, 81);
                var open = SecondaryButton(card, "Choose episode", () => ConfirmNewStory(episode));
                StylePrimary(open);
                open.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
                Stretch((RectTransform)open.transform, Vector2.zero, Vector2.right, new Vector2(18, 17), new Vector2(-18, 74));
            }
            FinishSecondary(focusOrder.Count > 1 ? focusOrder[1] : null);
        }

        void CardBadge(RectTransform card, string text, float top)
        {
            var badge = Panel(card, "Card status", new Color(.24f, .16f, .30f, .95f));
            Stretch(badge, Vector2.up, Vector2.up, new Vector2(18, -top - 35), new Vector2(179, -top));
            FrameBorder(badge, secondaryBorder);
            var label = SecondaryLabel(badge, text, 22);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(9, 0), new Vector2(-5, 0));
        }

        void ShowNewStoryConfirmation(EpisodeData episode, Action begin)
        {
            var body = StartSecondary("Choose a story", ShowEpisodeSelect, centered: true);
            menuShade.SetActive(true);
            titleShade.color = new Color(1, 1, 1, .35f);
            var card = Panel(body, "New story confirmation", secondaryPanel);
            Stretch(card, new Vector2(.5f, .54f), new Vector2(.5f, .54f),
                new Vector2(-440, -205), new Vector2(440, 205));
            FrameBorder(card, secondaryBorder);
            TopRule(card, routeColor);
            CardBadge(card, "New story", 25);
            var title = CardLabel(card, "Start a new story?", 53, 77, 251);
            if (titleFontAsset != null) title.font = titleFontAsset;
            CardLabel(card,
                $"Start <b>{episode.title}</b>? This will replace the story in progress. Your unlocked endings and achievements will be kept.",
                32, 176, 111);
            var no = SecondaryButton(card, "No, go back", ShowEpisodeSelect);
            var yes = SecondaryButton(card, "Yes, start story", begin);
            StylePrimary(yes);
            Stretch((RectTransform)no.transform, Vector2.zero, new Vector2(.5f, 0), new Vector2(20, 24), new Vector2(-7, 93));
            Stretch((RectTransform)yes.transform, new Vector2(.5f, 0), Vector2.right, new Vector2(7, 24), new Vector2(-20, 93));
            FinishSecondary(no);
        }

        void ShowGallery()
        {
            var body = StartSecondary("Endings gallery", ShowMainMenu);
            var endings = session.Episodes.SelectMany(ep => ep.endings.Select(end => (ep, end)))
                .OrderByDescending(pair => session.Endings.Unlocked.Contains(pair.end.id)).ToList();
            const float height = 369;
            var content = SecondaryScroll(body, Mathf.Max(1, Mathf.CeilToInt(endings.Count / 3f)) * (height + 12) + 8, false);
            for (int i = 0; i < endings.Count; i++)
            {
                var (episode, ending) = endings[i];
                bool unlocked = session.Endings.Unlocked.Contains(ending.id);
                var card = MenuCard(content, i % 3, 3, 8 + i / 3 * (height + 12), height);
                var endingNode = episode.nodes.Find(node => node.endingId == ending.id);
                string safeCover = episode.startNode;
                AddSceneThumbnail(card, unlocked && endingNode != null ? endingNode.id : safeCover, 154, dark: !unlocked);
                CardBadge(card, unlocked ? "Discovered" : "Locked", 178);
                string title = unlocked ? ending.title : "Locked ending";
                var titleLabel = CardLabel(card, title, 36, 221, 96);
                if (titleFontAsset != null) titleLabel.font = titleFontAsset;
                CardLabel(card, $"<color={Muted}>{episode.title}</color>", 26, 270, 65);
                if (!unlocked) continue;
                var button = SecondaryButton(card, "View ending", () => ShowEndingCard(episode, ending, endingNode?.id));
                Stretch((RectTransform)button.transform, Vector2.zero, Vector2.right, new Vector2(18, 12), new Vector2(-18, 66));
            }
            FinishSecondary();
        }

        void ShowEndingCard(EpisodeData episode, EndingData ending, string nodeId)
        {
            if (!session.Endings.Unlocked.Contains(ending.id))
            {
                ShowGallery();
                return;
            }
            var body = StartSecondary("Ending details", ShowGallery, sceneNode: nodeId ?? episode.startNode);
            characterLayer.gameObject.SetActive(false);
            menuShade.SetActive(true);
            titleShade.color = new Color(1, 1, 1, .43f);
            var card = Panel(body, "Ending detail card", secondaryPanel);
            Stretch(card, new Vector2(.06f, .18f), new Vector2(.94f, .91f), Vector2.zero, Vector2.zero);
            FrameBorder(card, secondaryBorder);
            TopRule(card, routeColor);
            var picture = Panel(card, "Ending illustration", Background);
            Stretch(picture, Vector2.zero, new Vector2(.53f, 1), new Vector2(15, 15), new Vector2(-8, -15));
            var source = nodeId ?? episode.startNode;
            if (sceneViews.TryGetValue(source, out var views) && views.Length > 0)
            {
                var texture = Resources.Load<Texture2D>(SceneResourcePath + views[0].image);
                AddEndingIllustration(picture, texture);
            }
            var info = Panel(card, "Ending text", Color.clear);
            Stretch(info, new Vector2(.53f, 0), Vector2.one, new Vector2(22, 25), new Vector2(-18, -24));
            CardBadge(info, "Discovered", 12);
            var title = CardLabel(info, ending.title, 55, 61, 230);
            if (titleFontAsset != null) title.font = titleFontAsset;
            title.enableAutoSizing = true;
            title.fontSizeMin = 36;
            title.fontSizeMax = 55;
            CardLabel(info, $"<color={Muted}>{episode.title} · {AchievementTracker.ToneName(ending.tone)}</color>", 27, 146, 210);
            var summary = Panel(info, "Ending summary", Color.clear);
            Stretch(summary, Vector2.zero, Vector2.one, new Vector2(18, 80), new Vector2(-18, -211));
            var text = SecondaryLabel(summary, ending.summary, 29);
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(summary.rect.height, text.GetPreferredValues(ending.summary, summary.rect.width - 12, 0).y + 24);
            var scroll = SecondaryScroll(summary, height, false);
            text.transform.SetParent(scroll, false);
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, 0));
            if (session.Score.Best.TryGetValue(episode.id, out float best))
            {
                var score = SecondaryLabel(info, $"<color={Accent}>Best balance</color>  {best:0.##}", 25);
                Stretch(score.rectTransform, Vector2.zero, Vector2.right, new Vector2(18, 8), new Vector2(-18, 57));
            }
            FinishSecondary();
        }

        void AddEndingIllustration(RectTransform picture, Texture2D texture)
        {
            if (texture == null) return;
            var art = new GameObject("Ending art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            art.transform.SetParent(picture, false);
            var image = art.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var aspect = art.GetComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = texture.width / (float)texture.height;
            picture.gameObject.AddComponent<RectMask2D>();
        }

        void AddSceneThumbnail(RectTransform card, string nodeId, float height, float inset = 16, bool dark = false)
        {
            if (!sceneViews.TryGetValue(nodeId, out var views) || views.Length == 0) return;
            var texture = Resources.Load<Texture2D>(SceneResourcePath + views[0].image);
            if (texture == null) return;
            var image = new GameObject("Scene art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(card, false);
            image.texture = texture;
            image.raycastTarget = false;
            if (dark) image.color = new Color(.31f, .27f, .33f);
            image.uvRect = new Rect(0, .18f, 1, .64f);
            Stretch(image.rectTransform, Vector2.up, Vector2.one, new Vector2(inset, -height - inset), new Vector2(-inset, -inset));
        }

        void ShowAchievements()
        {
            var body = StartSecondary("Achievements", ShowMainMenu);
            var mastery = session.Comprehension.Data;
            var definitions = session.Achievements.Definitions.OrderByDescending(a => session.Achievements.Unlocked.Contains(a.Id)).ToList();
            var content = SecondaryScroll(body, 289 + Mathf.CeilToInt(definitions.Count / 3f) * 201, false);
            var profile = MenuCard(content, 0, 1, 6, 246);
            TopRule(profile, routeColor);
            var profileTitle = CardLabel(profile, "Reading profile", 39, 20, 157);
            if (titleFontAsset != null) profileTitle.font = titleFontAsset;
            ReadingMeter(profile, 0, "B1", mastery.b1, mastery.answeredB1);
            ReadingMeter(profile, 1, "B2", mastery.b2, mastery.answeredB2);
            CardLabel(profile, $"<color={Muted}>Current level {mastery.textLevel} · {session.Glossary.Points} reading points · Hidden signals {session.Signals.Found.Count}/{SignalTracker.TotalSignals}</color>", 25, 196, 10);
            for (int i = 0; i < definitions.Count; i++)
            {
                var achievement = definitions[i];
                bool unlocked = session.Achievements.Unlocked.Contains(achievement.Id);
                var card = MenuCard(content, i % 3, 3, 271 + i / 3 * 201, 185);
                if (unlocked) TopRule(card, routeColor);
                CardBadge(card, unlocked ? "Unlocked" : "Pending", 13);
                var title = CardLabel(card, achievement.Title, 32, 60, 53);
                if (titleFontAsset != null) title.font = titleFontAsset;
                CardLabel(card, achievement.Description, 23, 120, 9);
            }
            FinishSecondary();
        }

        void ReadingMeter(RectTransform profile, int column, string label, float mastery, int answers)
        {
            float left = column * .5f;
            var text = SecondaryLabel(profile, $"<b>{label} reading</b>   {mastery:P0}  <color={Muted}>· {answers} questions</color>", 27);
            Stretch(text.rectTransform, new Vector2(left, 0), new Vector2(left + .5f, 0), new Vector2(18, 142), new Vector2(-18, 178));
            var bar = Panel(profile, "Reading progress", ButtonColor);
            Stretch(bar, new Vector2(left, 0), new Vector2(left + .5f, 0), new Vector2(18, 109), new Vector2(-18, 122));
            var fill = Panel(bar, "Reading fill", routeColor);
            Stretch(fill, Vector2.zero, new Vector2(Mathf.Clamp01(mastery), 1), Vector2.zero, Vector2.zero);
        }

        TMP_Dropdown modeControl;
        TMP_Dropdown sizeControl;
        Sprite sliderKnob;
        Texture2D sliderKnobTexture;

        static readonly Vector2Int[] OptionWindowSizes =
        {
            new(960, 540), new(1280, 720), new(1600, 900)
        };

        void ShowOptions()
        {
            var body = StartSecondary("Options", ShowMainMenu, sceneNode: "E1-05");
            characterLayer.gameObject.SetActive(false);
            menuShade.SetActive(true);
            titleShade.color = new Color(1, 1, 1, .39f);
            const float height = 498;
            var display = MenuCard(body, 0, 3, 12, height);
            var reading = MenuCard(body, 1, 3, 12, height);
            var data = MenuCard(body, 2, 3, 12, height);
            OptionsHeading(display, "Display");
            OptionsHeading(reading, "Reading");
            OptionsHeading(data, "Music and data");

            var options = session.Data.options;
            SettingText(display, "<b>Display mode</b>", 92, 23, .53f);
            modeControl = OptionsDropdown(display, "Display mode", 86, new[] { "Windowed", "Full screen" },
                selected => { if (fullscreen != (selected == 1)) ToggleFullscreen(); });
            SettingRule(display, 160);
            SettingText(display, "Window size", 175, 23, .53f);
            sizeControl = OptionsDropdown(display, "Window size", 168, new[] { "960 × 540", "1280 × 720", "1600 × 900", "Largest window", "Custom" },
                selected =>
                {
                    if (selected < OptionWindowSizes.Length)
                    {
                        var size = OptionWindowSizes[selected];
                        SetWindowSize(size.x, size.y);
                    }
                    else if (selected == OptionWindowSizes.Length) ChooseLargestWindow();
                    else RefreshOptionDisplay();
                });
            SettingRule(display, 242);
            SettingText(display, "F11 toggles full screen.", 263, 23);
            RefreshOptionDisplay();

            SettingText(reading, "<b>Read aloud</b>", 92, 24, .53f);
            Button speechButton = null;
            speechButton = SmallSettingButton(reading, options.readAloud ? "On" : "Off", 86, .76f,
                () =>
                {
                    options.readAloud = !options.readAloud;
                    speechButton.GetComponentInChildren<TextMeshProUGUI>().text = options.readAloud ? "On" : "Off";
                    session.Save();
                });
            SettingRule(reading, 160);

            var previewBox = Panel(reading, "Reading sample", new Color(.095f, .067f, .12f, .50f));
            Stretch(previewBox, Vector2.zero, Vector2.right, new Vector2(20, 10), new Vector2(-20, 70));
            FrameBorder(previewBox, secondaryBorder);
            var preview = SecondaryLabel(previewBox, "How are you, really?", Mathf.RoundToInt(options.textSize));
            preview.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(preview.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 5), new Vector2(-12, -5));

            var sizeValue = SettingText(reading, $"Text size\n{options.textSize:0}", 171, 22, .40f);
            AddOptionsSlider(reading, "Text size", 178, Mathf.RoundToInt((options.textSize - 24) / 2), 8, step =>
            {
                options.textSize = 24 + step * 2;
                sizeValue.text = $"Text size\n{options.textSize:0}";
                preview.fontSize = options.textSize;
                ApplyTextSize();
                session.Save();
            });
            SettingRule(reading, 242);
            var speedValue = SettingText(reading, $"Reading speed\n{options.speechRate:0.00}×", 253, 22, .40f);
            AddOptionsSlider(reading, "Reading speed", 260, Mathf.RoundToInt((options.speechRate - .75f) / .25f), 3, step =>
            {
                options.speechRate = .75f + step * .25f;
                speedValue.text = $"Reading speed\n{options.speechRate:0.00}×";
                session.Save();
            });
            SettingRule(reading, 332);
            var volumeValue = SettingText(reading, $"Voice volume\n{options.speechVolume * 100:0}%", 343, 22, .40f);
            AddOptionsSlider(reading, "Voice volume", 350, Mathf.RoundToInt(options.speechVolume / .25f), 4, step =>
            {
                options.speechVolume = step * .25f;
                volumeValue.text = $"Voice volume\n{options.speechVolume * 100:0}%";
                session.Save();
            });
            SettingRule(reading, 422);

            var musicValue = SettingText(data, $"Music volume\n{options.musicVolume * 100:0}%", 87, 22, .40f);
            AddOptionsSlider(data, "Music volume", 94, Mathf.RoundToInt(options.musicVolume / .25f), 4, step =>
            {
                options.musicVolume = step * .25f;
                musicValue.text = $"Music volume\n{options.musicVolume * 100:0}%";
                session.Save();
            });
            SettingRule(data, 166);
            SettingText(data, "Erases your story, endings and reading profile.", 185, 23);
            SettingText(data, "Erase all progress", 264, 23, .60f);
            SmallSettingButton(data, "Erase…", 256, .70f, ConfirmReset);
            FinishSecondary();
        }

        void OptionsHeading(RectTransform card, string title)
        {
            TopRule(card, routeColor);
            var label = SettingText(card, title, 20, 38);
            if (titleFontAsset != null) label.font = titleFontAsset;
        }

        TextMeshProUGUI SettingText(RectTransform card, string value, float top, int size, float right = 1)
        {
            var label = SecondaryLabel(card, value, size);
            Stretch(label.rectTransform, Vector2.up, new Vector2(right, 1), new Vector2(20, -top - 67), new Vector2(-18, -top));
            return label;
        }

        void SettingRule(RectTransform card, float top)
        {
            FrameEdge(card, new Color(.60f, .47f, .61f, .60f), Vector2.up, Vector2.one,
                new Vector2(20, -top - 2), new Vector2(-20, -top));
        }

        Button SmallSettingButton(RectTransform card, string label, float top, float left, Action action)
        {
            var button = SecondaryButton(card, label, action);
            var rect = (RectTransform)button.transform;
            Stretch(rect, new Vector2(left, 1), Vector2.one, new Vector2(0, -top - 55), new Vector2(-20, -top));

            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 23;
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(4, 1), new Vector2(-4, -1));
            return button;
        }

        TMP_Dropdown OptionsDropdown(RectTransform card, string label, float top, string[] values, Action<int> changed)
        {
            var field = Panel(card, label, Color.white);
            var drop = field.gameObject.AddComponent<TMP_Dropdown>();
            drop.targetGraphic = field.GetComponent<Image>();
            var colors = drop.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = ButtonSelected;
            colors.selectedColor = ButtonSelected;
            colors.disabledColor = new Color(.17f, .12f, .20f, .75f);
            drop.colors = colors;
            Stretch(field, new Vector2(.49f, 1), Vector2.one, new Vector2(0, -top - 55), new Vector2(-20, -top));
            FrameBorder(field, secondaryBorder);
            var caption = SecondaryLabel(field, "", 23);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(caption.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-31, 0));
            for (int i = 0; i < 2; i++)
            {
                var arrow = Panel(field, "Dropdown indicator", new Color(.90f, .78f, .86f));
                arrow.GetComponent<Image>().raycastTarget = false;
                var anchor = new Vector2(1, .5f);
                float x = -21 + i * 6;
                Stretch(arrow, anchor, anchor, new Vector2(x - 4, -1), new Vector2(x + 4, 1));
                arrow.localRotation = Quaternion.Euler(0, 0, i == 0 ? -45f : 45f);
            }

            const float rowHeight = 48;
            var popup = Panel(field, "Template", secondaryPanel);
            popup.pivot = new Vector2(.5f, 1);
            Stretch(popup, Vector2.zero, Vector2.right, new Vector2(0, -values.Length * rowHeight - 4), new Vector2(0, -4));
            FrameBorder(popup, secondaryBorder);
            var list = Panel(popup, "Dropdown rows", Color.clear);
            Stretch(list, Vector2.up, Vector2.one, new Vector2(0, -rowHeight), Vector2.zero);
            list.pivot = new Vector2(.5f, 1);
            var itemRect = Panel(list, "Dropdown row", Color.white);
            Stretch(itemRect, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -rowHeight / 2), new Vector2(0, rowHeight / 2));
            var item = itemRect.gameObject.AddComponent<Toggle>();
            item.targetGraphic = itemRect.GetComponent<Image>();
            item.colors = colors;
            var itemText = SecondaryLabel(itemRect, "", 22);
            itemText.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(itemText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-7, 0));

            drop.captionText = caption;
            drop.itemText = itemText;
            drop.template = popup;
            drop.AddOptions(values.ToList());
            drop.onValueChanged.AddListener(i => changed(i));
            popup.gameObject.SetActive(false);
            focusOrder.Add(drop);
            return drop;
        }

        void AddOptionsSlider(RectTransform parent, string name, float top, int initial, int max, Action<int> changed)
        {
            var rect = Panel(parent, name, Color.clear);
            Stretch(rect, new Vector2(.41f, 1), Vector2.one, new Vector2(0, -top - 52), new Vector2(-29, -top));
            var slider = rect.gameObject.AddComponent<Slider>();
            var track = Panel(rect, "Slider track", new Color(.30f, .24f, .32f));
            Stretch(track, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -5), new Vector2(0, 5));
            var fill = Panel(track, "Slider fill", routeColor);
            Stretch(fill, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            slider.fillRect = fill;
            var handleArea = Panel(rect, "Handle area", Color.clear);
            handleArea.GetComponent<Image>().raycastTarget = false;
            Stretch(handleArea, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(9, -10), new Vector2(-9, 10));
            var handle = Panel(handleArea, "Slider thumb", Color.white);
            Stretch(handle, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(-10, 0), new Vector2(10, 0));
            var thumb = handle.GetComponent<Image>();
            thumb.sprite = OptionsSliderKnob();
            slider.handleRect = handle;
            slider.targetGraphic = thumb;
            var colors = slider.colors;
            colors.normalColor = routeColor;
            colors.highlightedColor = new Color(1, .90f, .83f);
            colors.selectedColor = colors.highlightedColor;
            slider.colors = colors;
            slider.wholeNumbers = true;
            slider.minValue = 0;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(value => changed(Mathf.RoundToInt(value)));
            focusOrder.Add(slider);
        }

        Sprite OptionsSliderKnob()
        {
            if (sliderKnob != null) return sliderKnob;
            const int side = 24;
            sliderKnobTexture = new Texture2D(side, side, TextureFormat.RGBA32, false);
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(12, 12));
                    sliderKnobTexture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(12 - distance)));
                }
            sliderKnobTexture.Apply(false, true);
            sliderKnob = Sprite.Create(sliderKnobTexture, new Rect(0, 0, side, side), Vector2.one * .5f);
            return sliderKnob;
        }

        bool CloseOptionsDropdown()
        {
            if (modeControl != null && modeControl.IsExpanded) { modeControl.Hide(); return true; }
            if (sizeControl != null && sizeControl.IsExpanded) { sizeControl.Hide(); return true; }
            return false;
        }

        void RefreshOptionDisplay()
        {
            if (modeControl == null || sizeControl == null) return;
            modeControl.SetValueWithoutNotify(fullscreen ? 1 : 0);
            int size = Array.FindIndex(OptionWindowSizes, preset => preset.x == windowWidth && preset.y == windowHeight);
            sizeControl.SetValueWithoutNotify(size >= 0 ? size : largestWindow ? 3 : 4);
        }

        GlossaryEntry selectedGlossary;
        Action glossaryBack;
        NodeData glossaryNode;
        readonly HashSet<GlossaryEntry> revealedGlossary = new();
        string glossaryFeedback;
        string glossaryQuery = "";

        void ShowGlossary() => OpenGlossary(null, pauseScene != null ? PauseMenu : EnterStory);

        void OpenGlossary(GlossaryEntry entry, Action back)
        {
            if (glossaryNode != session.Engine.CurrentNode)
            {
                glossaryNode = session.Engine.CurrentNode;
                revealedGlossary.Clear();
            }
            selectedGlossary = entry;
            glossaryBack = back;
            glossaryFeedback = null;
            glossaryQuery = "";
            DrawGlossary();
        }

        void DrawGlossary(bool focusReveal = false)
        {
            var entries = session.Glossary.EntriesInCurrentText();
            if (selectedGlossary != null && !entries.Contains(selectedGlossary)) entries.Insert(0, selectedGlossary);
            var normalized = GlossaryService.Normalize(glossaryQuery);
            var filtered = entries.Where(g => GlossaryService.Normalize(g.word).Contains(normalized) ||
                GlossaryService.Normalize(g.translation ?? "").Contains(normalized)).ToList();
            if (filtered.Count > 0 && !filtered.Contains(selectedGlossary)) selectedGlossary = filtered[0];
            string result = glossaryFeedback;
            if (filtered.Count == 0) result = entries.Count == 0 ? "There are no glossary words in this scene." : "No matching words.";
            else if (revealedGlossary.Contains(selectedGlossary))
                result = $"<b>{selectedGlossary.word}</b> · {selectedGlossary.definition}\n<color={Muted}>ES · {selectedGlossary.translation}</color>";
            int rows = Mathf.CeilToInt(filtered.Count / 4f);
            float gridHeight = Mathf.Clamp(rows, 1, 3) * 89 + 6;
            float actionTop = 183 + gridHeight;
            float shellHeight = actionTop + 80 + (string.IsNullOrEmpty(result) ? 0 : 104);
            var body = StartSecondary("Glossary", glossaryBack, centered: true, sceneNode: glossaryNode?.id);
            var shell = Panel(body, "Glossary panel", secondaryPanel);
            Stretch(shell, new Vector2(0, .54f), new Vector2(1, .54f),
                new Vector2(0, -shellHeight / 2), new Vector2(0, shellHeight / 2));
            FrameBorder(shell, secondaryBorder);
            TopRule(shell, unexploredColor);
            CardLabel(shell, "<b>Words in this scene</b>\n<size=83%>Select a word to reveal its meaning and Spanish translation.</size>", 32, 16);
            var balance = SecondaryLabel(shell, $"{session.Glossary.Points} reading points", 27);
            balance.alignment = TextAlignmentOptions.Right;
            Stretch(balance.rectTransform, Vector2.up, Vector2.one, new Vector2(18, -54), new Vector2(-18, -17));
            BuildSearch(shell);
            var wordArea = Panel(shell, "Word cards", Color.clear);
            Stretch(wordArea, Vector2.up, Vector2.one, new Vector2(18, -175 - gridHeight), new Vector2(-18, -175));
            var wordGrid = SecondaryScroll(wordArea, rows * 89 + 6, false);
            Button activeWord = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                var word = filtered[i];
                int col = i % 4, row = i / 4;
                var button = SecondaryButton(wordGrid,
                    $"<b>{word.word}</b>\n<size=72%>{word.level} · {session.Glossary.CostOf(word)} pts{(revealedGlossary.Contains(word) ? " · Revealed" : "")}</size>",
                    () => { selectedGlossary = word; glossaryFeedback = null; DrawGlossary(true); });
                Stretch((RectTransform)button.transform, new Vector2(col * .25f, 1), new Vector2((col + 1) * .25f, 1),
                    new Vector2(4, -row * 89 - 82), new Vector2(-4, -row * 89));
                if (word == selectedGlossary)
                {
                    StylePrimary(button);
                    button.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
                    activeWord = button;
                }

            }

            bool canReveal = filtered.Contains(selectedGlossary) && !revealedGlossary.Contains(selectedGlossary);
            var reveal = SecondaryButton(shell, "Reveal definition", RevealGlossaryWord);
            reveal.interactable = canReveal;
            StylePrimary(reveal);
            Stretch((RectTransform)reveal.transform, new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(-150, -actionTop - 59), new Vector2(150, -actionTop));
            if (!canReveal) focusOrder.Remove(reveal);
            if (!string.IsNullOrEmpty(result))
                CardLabel(shell, result, 27, actionTop + 72);
            FinishSecondary(focusReveal && canReveal ? reveal : activeWord);
        }

        void BuildSearch(RectTransform parent)
        {
            var fieldRect = Panel(parent, "Word search", ButtonColor);
            Stretch(fieldRect, Vector2.up, Vector2.one, new Vector2(20, -158), new Vector2(-20, -106));
            var box = fieldRect.gameObject.AddComponent<TMP_InputField>();
            var viewport = Panel(fieldRect, "Search viewport", Color.clear);
            viewport.GetComponent<Image>().raycastTarget = false;
            Stretch(viewport, Vector2.zero, Vector2.one, new Vector2(12, 1), new Vector2(-139, -1));
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = SecondaryLabel(viewport, "", 25);
            var placeholder = SecondaryLabel(viewport, "Search a word…", 25);
            text.alignment = placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Stretch(placeholder.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            box.textViewport = viewport;
            box.textComponent = text;
            box.placeholder = placeholder;
            box.SetTextWithoutNotify(glossaryQuery);
            box.onSubmit.AddListener(SearchGlossary);
            var submit = SecondaryButton(fieldRect, "Search", () => SearchGlossary(box.text));
            Stretch((RectTransform)submit.transform, Vector2.right, Vector2.one, new Vector2(-130, 0), Vector2.zero);
        }

        void SearchGlossary(string query)
        {
            glossaryQuery = query;
            glossaryFeedback = null;
            DrawGlossary();
        }

        void RevealGlossaryWord()
        {
            if (selectedGlossary == null || revealedGlossary.Contains(selectedGlossary)) return;
            if (session.Glossary.TryLookUp(selectedGlossary, out int cost))
            {
                revealedGlossary.Add(selectedGlossary);
                glossaryFeedback = null;
                session.Save();
            }
            else glossaryFeedback = $"You need {cost} reading points to reveal this word.";
            DrawGlossary();
        }

        void ShowLog(Action back) => ShowRoute(back);

        void ShowRoute(Action back)
        {
            var episode = session.Engine.Episode;
            var body = StartSecondary("Route map", back, sceneNode: episode?.startNode);
            characterLayer.gameObject.SetActive(false);
            var legend = SecondaryLabel(body,
                $"{episode?.title}  ·  <color={Accent}>Your route</color>  /  <color={Muted}>Unexplored route</color>", 26);
            Stretch(legend.rectTransform, Vector2.up, Vector2.one, new Vector2(7, -51), new Vector2(-230, 0));
            var history = SecondaryButton(body, "Decision history", () => ShowDecisionHistory(back));
            Stretch((RectTransform)history.transform, Vector2.one, Vector2.one, new Vector2(-272, -56), Vector2.zero);
            if (episode == null || session.Route.Count == 0)
            {
                CardLabel(body, "Play this episode to reveal your route.", 27, 95);
                FinishSecondary();
                return;
            }

            var route = session.Route.Where(s => episode.GetNode(s.nodeId) != null).ToList();
            var mapArea = Panel(body, "Route area", Color.clear);
            Stretch(mapArea, Vector2.zero, Vector2.one, new Vector2(0, 134), new Vector2(0, -76));
            const float stride = 267, width = 218;
            var map = SecondaryScroll(mapArea, route.Count * stride + 24, true);
            var detail = Panel(body, "Route details", secondaryPanel);
            TopRule(detail, routeColor);
            Stretch(detail, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 119));
            var description = SecondaryLabel(detail, "", 27);
            Stretch(description.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 9), new Vector2(-302, -11));
            var first = SecondaryButton(detail, "Start", () =>
            {
                secondaryScroll.horizontalNormalizedPosition = 0;
                var item = focusOrder.OfType<Button>().FirstOrDefault(b => b.transform.parent == map && b.gameObject.name == "Played route node");
                if (item == null) return;
                EventSystem.current.SetSelectedGameObject(item.gameObject);
                item.onClick.Invoke();
            });
            Stretch((RectTransform)first.transform, Vector2.right, Vector2.one, new Vector2(-285, 31), new Vector2(-157, -31));
            var latest = SecondaryButton(detail, "Latest", () =>
            {
                secondaryScroll.horizontalNormalizedPosition = 1;
                var item = focusOrder.OfType<Button>().LastOrDefault(b => b.transform.parent == map && b.gameObject.name == "Played route node");
                if (item == null) return;
                EventSystem.current.SetSelectedGameObject(item.gameObject);
                item.onClick.Invoke();
            });
            Stretch((RectTransform)latest.transform, Vector2.right, Vector2.one, new Vector2(-147, 31), new Vector2(-12, -31));

            var selectedIds = route.Where(s => !string.IsNullOrEmpty(s.choiceId))
                .GroupBy(s => s.nodeId).ToDictionary(g => g.Key, g => new HashSet<string>(g.Select(s => s.choiceId)));
            Button firstPlayed = null;
            int branchIndex = 0;
            for (int i = 0; i < route.Count; i++)
            {
                var step = route[i];
                var node = episode.GetNode(step.nodeId);
                var choice = string.IsNullOrEmpty(step.choiceId) ? null : node.choices.Find(c => c.id == step.choiceId);
                string title = choice?.text ?? episode.GetEnding(node.endingId)?.title ?? node.heading;
                float x = 20 + i * stride;
                if (i + 1 < route.Count) RouteLine(map, x + width, -1, stride - width, 3, routeColor);
                var tile = SecondaryButton(map, "", () => description.text =
                    $"<b>{title}</b>\n<size=83%><color={Muted}>{node.id} · {(choice == null ? "Scene reached" : "Your decision")}</color></size>");
                tile.gameObject.name = "Played route node";
                PlaceRoute((RectTransform)tile.transform, x, -73, width, 146);
                TopRule((RectTransform)tile.transform, routeColor);
                if (choice == null) AddSceneThumbnail((RectTransform)tile.transform, node.id, 44, 7);
                CardLabel((RectTransform)tile.transform, $"<size=76%><color={Accent}>{node.id} · {(choice == null ? "Scene" : "Decision")}</color></size>\n<b>{title}</b>",
                    22, choice == null ? 56 : 17, 6);
                var tileText = tile.transform.GetChild(tile.transform.childCount - 1).GetComponent<TextMeshProUGUI>();
                tileText.overflowMode = TextOverflowModes.Ellipsis;
                firstPlayed ??= tile;

                if (choice == null || !selectedIds.TryGetValue(node.id, out var taken) || !node.choices.Any(c => !taken.Contains(c.id)))
                    continue;
                float y = branchIndex++ % 2 == 0 ? -204 : 126;
                float fork = x - 23;
                RouteDashes(map, fork, 0, y + 33);
                RouteLine(map, fork, y + 32, 23, 2, unexploredColor);
                var other = SecondaryButton(map, "Unexplored route", () => description.text =
                    "<b>Unexplored route</b>\n<size=83%>Its decision and outcome are revealed when you play it.</size>");
                PlaceRoute((RectTransform)other.transform, x, y, width, 66);
                var colors = other.colors;
                colors.normalColor = new Color(.17f, .13f, .21f, .96f);
                other.colors = colors;
                DashedBorder((RectTransform)other.transform, width, 66);
                if (!string.IsNullOrEmpty(choice.next) && node.choices.Any(c => !taken.Contains(c.id) && c.next == choice.next)
                    && i + 1 < route.Count && route[i + 1].nodeId == choice.next)
                {
                    float join = x + width + 23;
                    RouteLine(map, x + width, y + 32, 23, 2, unexploredColor);
                    RouteDashes(map, join, 0, y + 33);
                }
            }
            FinishSecondary(firstPlayed);
            firstPlayed?.onClick.Invoke();
        }

        void ShowDecisionHistory(Action back)
        {
            var body = StartSecondary("Reading & decisions", () => ShowRoute(back), centered: true);
            var entries = session.Log.Entries.OrderByDescending(e => e.isQuestion).ToList();
            var content = SecondaryScroll(body, Mathf.Max(1, entries.Count) * 127 + 20, false);
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var card = MenuCard(content, 0, 1, i * 127 + 5, 115);
                CardLabel(card, $"<size=70%><color={Accent}>{(entry.isQuestion ? "Reading" : "Story")} · {entry.nodeId}</color></size>\n<b>{entry.text}</b>\n<size=80%>{entry.detail}</size>", 26, 9);
            }
            if (entries.Count == 0) CardLabel(content, "No decisions yet.", 27, 12);
            FinishSecondary();
        }

        static void PlaceRoute(RectTransform rect, float x, float y, float width, float height)
        {
            Stretch(rect, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x, y), new Vector2(x + width, y + height));
        }

        void DashedBorder(RectTransform rect, float width, float height)
        {
            for (float x = 0; x < width; x += 11)
            {
                float end = Mathf.Min(x + 6, width);
                FrameEdge(rect, unexploredColor, Vector2.up, Vector2.up, new Vector2(x, -2), new Vector2(end, 0));
                FrameEdge(rect, unexploredColor, Vector2.zero, Vector2.zero, new Vector2(x, 0), new Vector2(end, 2));
            }
            for (float y = 0; y < height; y += 11)
            {
                float end = Mathf.Min(y + 6, height);
                FrameEdge(rect, unexploredColor, Vector2.zero, Vector2.zero, new Vector2(0, y), new Vector2(2, end));
                FrameEdge(rect, unexploredColor, Vector2.right, Vector2.right, new Vector2(-2, y), new Vector2(0, end));
            }
        }

        void RouteLine(RectTransform map, float x, float y, float width, float height, Color color)
        {
            var wire = Panel(map, "Route connector", color);
            wire.GetComponent<Image>().raycastTarget = false;
            PlaceRoute(wire, x, y, width, height);
            wire.SetAsFirstSibling();
        }

        void RouteDashes(RectTransform map, float x, float from, float to)
        {
            float end = Mathf.Max(from, to);
            for (float y = Mathf.Min(from, to); y < end; y += 11)
                RouteLine(map, x, y, 2, Mathf.Min(6, end - y), unexploredColor);
        }
    }
}
