using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("背景音乐")]
    public AudioClip bgmClip;

    [Header("音效")]
    public AudioClip pullClip;      // 拉动小球
    public AudioClip landClip;      // 小球落地
    public AudioClip failClip;      // 游戏失败
    public AudioClip winClip;       // 游戏成功

    AudioSource bgmSource;
    AudioSource sfxSource;

    void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
    }

    void Start()
    {
        PlayBGM();
    }

    public void PlayBGM()
    {
        if (bgmClip == null || bgmSource.isPlaying) return;
        bgmSource.clip = bgmClip;
        bgmSource.Play();
    }

    public void StopBGM()
    {
        bgmSource.Stop();
    }

    public void PlayPull()
    {
        if (pullClip == null) return;
        sfxSource.PlayOneShot(pullClip);
    }

    public void PlayLand()
    {
        if (landClip == null) return;
        sfxSource.PlayOneShot(landClip);
    }

    public void PlayFail()
    {
        if (failClip == null) return;
        sfxSource.PlayOneShot(failClip);
    }

    public void PlayWin()
    {
        if (winClip == null) return;
        sfxSource.PlayOneShot(winClip);
    }
}