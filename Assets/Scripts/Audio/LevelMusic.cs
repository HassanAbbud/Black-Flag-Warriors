using UnityEngine;
using UnityEngine.Audio;

namespace Ahoy.Audio
{
    // The level's background music. Coming from the main menu, the persistent AudioMgr's music
    // source switches to this track, so the settings panel's music volume and mute keep working.
    // With no AudioMgr (the level started straight from the editor) it plays on its own source.
    [RequireComponent(typeof(AudioSource))]
    public sealed class LevelMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip music;
        [Tooltip("Optional. The Music group of the audio mixer, used when there is no AudioMgr.")]
        [SerializeField] private AudioMixerGroup output;
        [Tooltip("Volume when there is no AudioMgr (settings) in play.")]
        [SerializeField] private float fallbackVolume = 0.35f;

        private void Start()
        {
            Debug.Assert(music != null, "LevelMusic needs a music clip", this);
            AudioSource own = GetComponent<AudioSource>();
            AudioMgr mgr = AudioMgr.Instance;
            AudioSource source = mgr != null && mgr.musicSource != null ? mgr.musicSource : own;
            if (source == own)
            {
                own.volume = fallbackVolume;
                own.outputAudioMixerGroup = output;
            }
            source.clip = music;
            source.loop = true;
            source.spatialBlend = 0f;
            source.Play();
        }
    }
}
