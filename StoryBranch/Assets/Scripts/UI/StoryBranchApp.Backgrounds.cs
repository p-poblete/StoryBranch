using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StoryBranch
{
    public partial class StoryBranchApp
    {
        [Serializable] sealed class SceneView
        {
            public string image;
            public string title;
            public SceneCharacter[] characters;
        }

        [Serializable] sealed class SceneCharacter
        {
            public string sprite;
            public float centerX;
            public float top;
            public float scale;
            public float clipBottom;
            public bool flipX;   // espejo horizontal: el personaje mira hacia el centro
        }

        [Serializable] sealed class SceneEntry
        {
            public string id;
            public SceneView[] views;
        }

        [Serializable] sealed class SceneCatalog
        {
            public SceneEntry[] nodes;
        }

        const string SceneResourcePath = "StoryBackgrounds/";
        readonly Dictionary<string, SceneView[]> sceneViews = new();
        RectTransform sceneFrame;
        RectTransform storyBodyPanel;
        RectTransform choicesViewport;
        ScrollRect choicesScroll;
        RawImage sceneImage;
        RectTransform characterLayer;
        readonly List<RawImage> characterImages = new();
        Button nextSceneView;
        string displayedNode;
        int displayedView;
        GameObject trackedChoice;

        void BuildSceneFrame(RectTransform root)
        {
            var source = Resources.Load<TextAsset>(SceneResourcePath + "Catalog");
            if (source != null)
            {
                var catalog = JsonUtility.FromJson<SceneCatalog>(source.text);
                foreach (var node in catalog.nodes)
                    sceneViews.Add(node.id, node.views);
            }

            sceneFrame = Panel(root, "Scene art", Background);
            Stretch(sceneFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            sceneFrame.GetComponent<Image>().raycastTarget = false;
            var picture = new GameObject("Background texture", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            picture.transform.SetParent(sceneFrame, false);
            sceneImage = picture.GetComponent<RawImage>();
            sceneImage.raycastTarget = false;
            var fit = picture.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;

            BuildSceneFade((RectTransform)picture.transform);
            characterLayer = new GameObject("Characters", typeof(RectTransform), typeof(RectMask2D), typeof(CanvasGroup))
                .GetComponent<RectTransform>();
            characterLayer.SetParent(picture.transform, false);
            characterGroup = characterLayer.GetComponent<CanvasGroup>();
            characterGroup.blocksRaycasts = false;
            Stretch(characterLayer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        void BuildViewControl(RectTransform root)
        {
            nextSceneView = CreateButton(root, "View", AdvanceSceneView, 210);
            Stretch((RectTransform)nextSceneView.transform, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-270, 40), new Vector2(-44, 112));
            nextSceneView.gameObject.SetActive(false);
        }

        void SetSceneNode(string node, bool showControls)
        {
            if (node != displayedNode)
            {
                displayedNode = node;
                displayedView = 0;
            }
            characterLayer.gameObject.SetActive(true);
            RefreshSceneImage(showControls);
        }

        void RefreshSceneImage(bool showControls = true)
        {
            SceneView[] views = null;
            if (displayedNode != null) sceneViews.TryGetValue(displayedNode, out views);
            RefreshSceneCharacters(views != null && views.Length > 0 ? views[displayedView].characters : null);
            if (views == null || views.Length == 0)
            {
                ShowSceneTexture(sceneViews.TryGetValue("E3-03", out var cover) && cover.Length > 0
                    ? Resources.Load<Texture2D>(SceneResourcePath + cover[0].image) : null, "cover");
                PrepareBackgroundAnimation(null);
                nextSceneView.gameObject.SetActive(false);
                return;
            }

            ShowSceneTexture(Resources.Load<Texture2D>(SceneResourcePath + views[displayedView].image), views[displayedView].image);
            PrepareBackgroundAnimation(views[displayedView].image);
            nextSceneView.gameObject.SetActive(showControls && views.Length > 1 && !ScriptedScene);
            nextSceneView.GetComponentInChildren<TextMeshProUGUI>().text = $"View {displayedView + 1} / {views.Length}  ›";
        }

        void RefreshSceneCharacters(SceneCharacter[] characters)
        {
            int count = characters?.Length ?? 0;
            while (characterImages.Count < count)
            {
                var image = new GameObject("Character", typeof(RectTransform), typeof(RawImage))
                    .GetComponent<RawImage>();
                image.transform.SetParent(characterLayer, false);
                image.raycastTarget = false;
                characterImages.Add(image);
            }

            for (int i = 0; i < characterImages.Count; i++)
            {
                var image = characterImages[i];
                image.gameObject.SetActive(i < count);
                if (i >= count) continue;

                var placement = characters[i];
                var texture = Resources.Load<Texture2D>("StoryCharacters/" + placement.sprite);
                image.texture = texture;
                image.color = Color.white;
                image.gameObject.SetActive(texture != null);
                if (texture == null) continue;
                RegisterBlink(i, placement.sprite, texture);

                // Positions refer to the complete PNG on the 1920 × 1080 background.
                float halfWidth = texture.width * placement.scale / 3840f;
                float center = placement.centerX / 1920f;
                float top = 1 - placement.top / 1080f;
                float height = texture.height * placement.scale / 1080f;
                float bottom = top - height;
                if (placement.clipBottom > 0)
                    bottom = Mathf.Clamp(1 - placement.clipBottom / 1080f, bottom, top);
                float visibleHeight = (top - bottom) / height;
                image.uvRect = placement.flipX
                    ? new Rect(1, 1 - visibleHeight, -1, visibleHeight)
                    : new Rect(0, 1 - visibleHeight, 1, visibleHeight);
                Stretch(image.rectTransform, new Vector2(center - halfWidth, bottom),
                    new Vector2(center + halfWidth, top), Vector2.zero, Vector2.zero);
            }
        }

        void AdvanceSceneView()
        {
            if (!nextSceneView.gameObject.activeSelf) return;
            displayedView = (displayedView + 1) % sceneViews[displayedNode].Length;
            RefreshSceneImage();
        }

        void RevealSelectedChoice()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
            if (trackedChoice == selected) return;
            trackedChoice = selected;
            if (selected == null || selected.transform.parent != buttonColumn) return;
            Canvas.ForceUpdateCanvases();
            var viewport = choicesViewport.rect;
            var button = RectTransformUtility.CalculateRelativeRectTransformBounds(choicesViewport, selected.transform);
            var scrollable = buttonColumn.rect.height - viewport.height;
            if (scrollable <= 0) return;
            if (button.min.y < viewport.yMin)
                choicesScroll.verticalNormalizedPosition -= (viewport.yMin - button.min.y) / scrollable;
            else if (button.max.y > viewport.yMax)
                choicesScroll.verticalNormalizedPosition += (button.max.y - viewport.yMax) / scrollable;
            choicesScroll.verticalNormalizedPosition = Mathf.Clamp01(choicesScroll.verticalNormalizedPosition);
        }
    }
}
