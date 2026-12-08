using System.Collections.Generic;
using Ahoy.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace Ahoy.Audio
{
    // The one place sound effects come out of. A fixed pool of AudioSources built once (never
    // created mid-battle), reused oldest-first. The same clip within minGap seconds is skipped, so a
    // crowd of thirty monsters dying at once is one thud, not thirty. Volume and on/off follow the
    // settings panel through AudioMgr's AudioData.
    public sealed class SfxPlayer : MonoBehaviour, ISfxPlayer
    {
        [SerializeField] private int voices = 24;
        [Tooltip("Optional. The SFX group of the audio mixer.")]
        [SerializeField] private AudioMixerGroup output;
        [Tooltip("Random pitch spread, so repeats never sound identical.")]
        [SerializeField] private float pitchJitter = 0.06f;
        [Tooltip("Seconds before the same clip may play again.")]
        [SerializeField] private float minGap = 0.05f;
        [Tooltip("Volume when no AudioMgr (settings) is in the scene, e.g. when the level is started directly.")]
        [SerializeField] private float fallbackVolume = 0.8f;

        private AudioSource[] sources;
        private int next;
        private readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

        private void Awake()
        {
            Debug.Assert(voices > 0, "SfxPlayer needs at least one voice", this);
            sources = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var go = new GameObject("SFX Voice " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.outputAudioMixerGroup = output;
                s.spatialBlend = 0.7f;                       // mostly 3D, never silent off-screen
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 8f;
                s.maxDistance = 90f;
                sources[i] = s;
            }
        }

        private void OnEnable() => Sfx.Register(this);
        private void OnDisable() => Sfx.Unregister(this);

        public void Play(AudioClip clip, Vector3 position, float pitch, float volume)
        {
            AudioData settings = AudioMgr.Instance != null ? AudioMgr.Instance.audioData : null;
            if (settings != null && !settings.isSFXOn) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(clip, out float at) && now - at < minGap) return;
            lastPlayed[clip] = now;

            AudioSource s = sources[next];
            next = (next + 1) % sources.Length;
            s.transform.position = position;
            s.pitch = pitch * Random.Range(1f - pitchJitter, 1f + pitchJitter);
            s.volume = volume * (settings != null ? settings.sfxVolume : fallbackVolume);
            s.clip = clip;
            s.Play();
        }
    }
}
