
using System;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Wwise Events")]
    [SerializeField] private Sound[] sounds;

    [Header("Wwise RTPC")]
    [SerializeField] private AK.Wwise.RTPC sfxVolumeRTPC;

    public float SFXVolume { get; private set; } = 1f;

    private Dictionary<string, Sound> soundDictionary;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        DontDestroyOnLoad(gameObject);

        SFXVolume = PlayerPrefs.GetFloat("SFXVolume", 1f);

        InitializeDictionary();
        ApplySFXVolume();
    }

    private void InitializeDictionary()
    {
        soundDictionary = new Dictionary<string, Sound>();

        foreach (Sound sound in sounds)
        {
            if (sound == null || string.IsNullOrEmpty(sound.name))
                continue;

            if (soundDictionary.ContainsKey(sound.name))
            {
                Debug.LogWarning($"Duplicate sound: {sound.name}");
                continue;
            }

            soundDictionary.Add(sound.name, sound);
        }
    }

    private Sound GetSound(string name)
    {
        if (soundDictionary.TryGetValue(name, out Sound sound))
            return sound;

        Debug.LogWarning($"Sound not found: {name}");
        return null;
    }

    public void Play(string name)
    {
        Play(name, gameObject);
    }

    public void Play(string name, GameObject emitter)
    {
        Sound sound = GetSound(name);

        if (sound == null || sound.playEvent == null || emitter == null)
            return;

        sound.playEvent.Post(emitter);
    }

    public void Play(Sound sound)
    {
        if (sound == null || sound.playEvent == null)
            return;

        sound.playEvent.Post(gameObject);
    }

    public void PlayOnScreen(string name, bool isOnScreen)
    {
        if (isOnScreen)
            Play(name);
    }

    public void Stop(string name)
    {
        Sound sound = GetSound(name);

        if (sound == null || sound.stopEvent == null)
            return;

        sound.stopEvent.Post(gameObject);
    }

    public void Stop(string name, GameObject emitter)
    {
        Sound sound = GetSound(name);

        if (sound == null || sound.stopEvent == null || emitter == null)
            return;

        sound.stopEvent.Post(emitter);
    }

    public void SetSFXVolume(float volume)
    {
        SFXVolume = Mathf.Clamp01(volume);

        PlayerPrefs.SetFloat("SFXVolume", SFXVolume);
        PlayerPrefs.Save();

        ApplySFXVolume();
    }

    private void ApplySFXVolume()
    {
        // Si el RTPC tiene un rango X de 0 a 100.
        sfxVolumeRTPC.SetGlobalValue(SFXVolume * 100f);
    }
}
