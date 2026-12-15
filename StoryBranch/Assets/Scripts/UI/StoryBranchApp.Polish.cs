using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StoryBranch
{
    // Detalles visuales compartidos: fuentes incluidas en el juego, fundido entre escenas,
    // aviso de texto que continúa y marca de la opción elegida.
    public partial class StoryBranchApp
    {
        const float SceneFadeSeconds = .45f;
        static readonly Color ChosenColor = new(.52f, .33f, .33f, .97f);

        static TMP_FontAsset bodyFont;
        static Sprite fadeSprite;
        RawImage previousScene;
        CanvasGroup characterGroup;

        void LoadFonts()
        {
            bodyFont = BundledFont("AtkinsonHyperlegible");
            titleFontAsset = BundledFont("Gelasio");
        }

        static TMP_FontAsset BundledFont(string name)
        {
            var asset = TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("Fonts/" + name));
            asset.fallbackFontAssetTable = new() { TMP_Settings.defaultFontAsset }; // flechas y bloques
            return asset;
        }

        void BuildSceneFade(RectTransform picture)
        {
            previousScene = new GameObject("Previous scene", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            previousScene.transform.SetParent(picture, false);
            previousScene.raycastTarget = false;
            previousScene.color = Color.clear;
            Stretch(previousScene.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        /// <summary>Cambia el fondo dejando el anterior encima, que se desvanece; los personajes entran a la vez.</summary>
        void ShowSceneTexture(Texture next, string image)
        {
            if (image == shownScene) return;
            shownScene = image;
            if (sceneImage.texture != null)
            {
                previousScene.texture = sceneImage.texture;
                previousScene.color = Color.white;
                characterGroup.alpha = 0;
            }
            sceneImage.texture = next;
        }

        string shownScene;

        void TickSceneFade()
        {
            if (previousScene.color.a <= 0) return;
            float alpha = Mathf.MoveTowards(previousScene.color.a, 0, Time.unscaledDeltaTime / SceneFadeSeconds);
            previousScene.color = new Color(1, 1, 1, alpha);
            characterGroup.alpha = 1 - alpha;
        }

        /// <summary>Oscurece el borde inferior de una zona desplazable mientras quede contenido debajo.</summary>
        static void AddScrollFade(RectTransform parent, ScrollRect scroll, float bottom, float height)
        {
            if (fadeSprite == null)
            {
                var texture = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++) texture.SetPixel(0, y, new Color(1, 1, 1, 1 - y / 31f));
                texture.Apply(false, true);
                fadeSprite = Sprite.Create(texture, new Rect(0, 0, 1, 32), new Vector2(.5f, .5f));
            }
            var fade = Panel(parent, "More below", new Color(.13f, .105f, .16f, .97f));
            Stretch(fade, Vector2.zero, Vector2.right, new Vector2(0, bottom), new Vector2(0, bottom + height));
            var image = fade.GetComponent<Image>();
            image.sprite = fadeSprite;
            image.raycastTarget = false;
            var toggle = parent.gameObject.AddComponent<ScrollFade>();
            toggle.scroll = scroll;
            toggle.image = image;
        }

        /// <summary>Opción elegida: relleno cálido y barra lateral, para no depender solo del color.</summary>
        static void MarkChosen(Transform option, bool chosen)
        {
            var button = option.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = chosen ? ChosenColor : ButtonColor;
            colors.highlightedColor = chosen ? ChosenColor : Color.Lerp(ButtonColor, ButtonSelected, .65f);
            colors.selectedColor = chosen ? ChosenColor : ButtonSelected;
            button.colors = colors;
            var bar = option.Find("Chosen bar");
            if (bar == null)
            {
                if (!chosen) return;
                var rect = Panel(option, "Chosen bar", new Color(1f, .75f, .62f));
                rect.GetComponent<Image>().raycastTarget = false;
                Stretch(rect, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(14, 0));
                bar = rect;
            }
            bar.gameObject.SetActive(chosen);
        }
    }

    public sealed class ScrollFade : MonoBehaviour
    {
        public ScrollRect scroll;
        public Image image;

        void LateUpdate() =>
            image.enabled = scroll.content.rect.height > scroll.viewport.rect.height + 4 && scroll.verticalNormalizedPosition > .02f;
    }
}
