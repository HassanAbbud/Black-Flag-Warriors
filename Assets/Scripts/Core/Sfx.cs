using UnityEngine;

namespace Ahoy.Core
{
    // Plays one sound effect. The scene's SfxPlayer (Ahoy.Audio) implements it with a pool of sources.
    public interface ISfxPlayer
    {
        void Play(AudioClip clip, Vector3 position, float pitch, float volume);
    }

    // Any assembly can play a sound through here without knowing about the audio system
    // (the same service-locator shape as BattleContext). No player registered = silence.
    public static class Sfx
    {
        static ISfxPlayer player;

        public static void Register(ISfxPlayer p) => player = p;
        public static void Unregister(ISfxPlayer p) { if (player == p) player = null; }

        public static void Play(AudioClip clip, Vector3 position, float pitch = 1f, float volume = 1f)
        {
            if (clip != null) player?.Play(clip, position, pitch, volume);
        }
    }
}
