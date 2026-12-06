using System.Collections.Generic;
using UnityEngine;

namespace StoryBranch
{
    // Animación ligera de la capa visual (pixel art lofi):
    // - Fondo: si existen "<imagen>_anim_0..N" en StoryBackgrounds, se reproducen en bucle.
    // - Personajes: si existe "<sprite>_parpadeo" en StoryCharacters, el personaje parpadea cada pocos segundos.
    // No toca la historia ni el estado de la partida.
    public partial class StoryBranchApp
    {
        const float BackgroundFps = 8f;
        const float BlinkDuration = 0.13f;

        sealed class BlinkState
        {
            public Texture2D open, closed;
            public float next, until;
        }

        readonly List<Texture2D> backgroundFrames = new();
        readonly List<BlinkState> blinks = new();

        void PrepareBackgroundAnimation(string image)
        {
            backgroundFrames.Clear();
            if (string.IsNullOrEmpty(image)) return;
            for (int i = 0; ; i++)
            {
                var frame = Resources.Load<Texture2D>(SceneResourcePath + image + "_anim_" + i);
                if (frame == null) break;
                backgroundFrames.Add(frame);
            }
        }

        void RegisterBlink(int index, string sprite, Texture2D open)
        {
            while (blinks.Count <= index) blinks.Add(new BlinkState());
            var blink = blinks[index];
            blink.open = open;
            blink.closed = Resources.Load<Texture2D>("StoryCharacters/" + sprite + "_parpadeo");
            blink.until = 0;
            blink.next = Time.unscaledTime + Random.Range(1.5f, 4f);
        }

        void TickSceneAnimation()
        {
            float now = Time.unscaledTime;
            if (backgroundFrames.Count > 0 && sceneImage != null)
                sceneImage.texture = backgroundFrames[(int)(now * BackgroundFps) % backgroundFrames.Count];

            for (int i = 0; i < blinks.Count && i < characterImages.Count; i++)
            {
                var blink = blinks[i];
                var image = characterImages[i];
                if (blink.closed == null || !image.gameObject.activeSelf) continue;
                if (blink.until > 0 && now >= blink.until)
                {
                    image.texture = blink.open;
                    blink.until = 0;
                    blink.next = now + Random.Range(2.5f, 5.5f);
                }
                else if (blink.until == 0 && now >= blink.next)
                {
                    image.texture = blink.closed;
                    blink.until = now + BlinkDuration;
                }
            }
        }
    }
}
