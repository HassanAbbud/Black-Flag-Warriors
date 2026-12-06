using UnityEngine;
using UnityEngine.Audio;

public class AudioMgr : MonoBehaviour
{
    public static AudioMgr Instance { get; private set; }

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("SFX Settings")]
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private float minPitch = 0.95f;
    [SerializeField] private float maxPitch = 1.05f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SetSFXOpen(bool isOpen)
    {
        SetSFXVolume(isOpen ? 1f : 0f);
    }

    public void SetSFXVolume(float volume)
    {
        if (audioMixer == null) return;

        float db = volume <= 0.0001f
            ? -80f
            : Mathf.Log10(Mathf.Clamp01(volume)) * 20f;

        audioMixer.SetFloat("SFXVolume", db);
    }

    public void SetMusicVolume(float volume)
    {
        if (audioMixer == null) return;

        float db = volume <= 0.0001f
            ? -80f
            : Mathf.Log10(Mathf.Clamp01(volume)) * 20f;

        audioMixer.SetFloat("MusicVolume", db);
    }

    public void PlaySFX(AudioClip clip, Vector3 position)
    {
        if (clip == null) return;

        GameObject soundObject = new GameObject("SFX");
        soundObject.transform.position = position;

        AudioSource source = soundObject.AddComponent<AudioSource>();

        source.clip = clip;
        source.outputAudioMixerGroup = sfxGroup;
        source.pitch = Random.Range(minPitch, maxPitch);
        source.spatialBlend = 1f;
        source.Play();

        Destroy(soundObject, clip.length / Mathf.Abs(source.pitch));
    }

    public void PlayUISFX(AudioClip clip)
    {
        if (clip == null) return;

        GameObject soundObject = new GameObject("UI_SFX");
        AudioSource source = soundObject.AddComponent<AudioSource>();

        source.clip = clip;
        source.outputAudioMixerGroup = sfxGroup;
        source.spatialBlend = 0f;
        source.Play();

        Destroy(soundObject, clip.length);
    }
}