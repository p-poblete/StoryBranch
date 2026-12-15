using UnityEngine;

namespace StoryBranch
{
    // Música de fondo: un tema para los menús y uno por episodio (Resources/Music, con el id del episodio).
    public partial class StoryBranchApp
    {
        const float MusicFadeSeconds = 1.2f;
        const float MusicUnderVoice = .35f; // baja mientras se lee en voz alta, para no tapar la narración

        AudioSource music;
        string musicTrack;
        float musicFade;

        /// <summary>La pausa, sus pantallas y el final conservan la música del episodio.</summary>
        string WantedTrack => inStory || pauseScene != null ||
            session.Engine.State == StoryStateId.Ending && displayedNode == session.Engine.CurrentNode?.id ? session.Engine.Episode?.id ?? "menu" : "menu";

        void BuildMusic()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.volume = 0;
        }

        void TickMusic()
        {
            float step = Time.unscaledDeltaTime / MusicFadeSeconds;
            string wanted = WantedTrack;
            if (musicTrack != wanted)
            {
                musicFade = music.isPlaying ? Mathf.MoveTowards(musicFade, 0, step) : 0;
                if (musicFade <= 0)
                {
                    musicTrack = wanted;
                    music.clip = Resources.Load<AudioClip>("Music/" + wanted);
                    if (music.clip != null) music.Play();
                }
            }
            else musicFade = Mathf.MoveTowards(musicFade, 1, step);

            float target = session.Data.options.musicVolume * musicFade * (readAlong != null ? MusicUnderVoice : 1);
            music.volume = Mathf.MoveTowards(music.volume, target, step);
        }
    }
}
