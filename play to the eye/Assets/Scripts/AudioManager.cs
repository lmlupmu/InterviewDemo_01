using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Mixer")]
    public AudioMixer gameMixer;
    public AudioMixerGroup bgmGroup;
    public AudioMixerGroup sfxGroup;

    [Header("背景音乐")]
    public AudioClip bgmClip;

    [Header("音效")]
    public AudioClip pullClip;      // 拉动小球
    public AudioClip landClip;      // 小球落地
    public AudioClip failClip;      // 游戏失败
    public AudioClip winClip;       // 游戏成功
    public AudioClip buttonClip;    // 按钮点击
    public AudioClip starPickupClip;// 星星拾取

    AudioSource bgmSource;
    AudioSource sfxSource;

    // Mixer 暴露参数名（必须与 Audio Mixer 窗口中 Exposed Parameters 的名称完全一致）
    const string PARAM_BGM_VOLUME = "BGM_Volume";
    const string PARAM_SFX_VOLUME = "SFX_Volume";

    // PlayerPrefs 保存键
    const string KEY_BGM_VOLUME = "Audio_BGM_Volume";
    const string KEY_SFX_VOLUME = "Audio_SFX_Volume";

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
        if (bgmGroup != null) bgmSource.outputAudioMixerGroup = bgmGroup;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        if (sfxGroup != null) sfxSource.outputAudioMixerGroup = sfxGroup;
    }

    void Start()
    {
        // 启动时加载保存的音量
        LoadVolume();
        PlayBGM();
    }

    // ==================== 音量控制（公开 API，供 UI Slider 调用） ====================

    /// <summary>
    /// 设置背景音乐音量（sliderValue 范围 0.0001 ~ 1）
    /// </summary>
    public void SetBGMVolume(float sliderValue)
    {
        if (gameMixer == null) return;
        // 线性值 0~1 → 对数 dB 值 -80~0
        float dB = Mathf.Log10(Mathf.Clamp(sliderValue, 0.0001f, 1f)) * 20f;
        gameMixer.SetFloat(PARAM_BGM_VOLUME, dB);
        PlayerPrefs.SetFloat(KEY_BGM_VOLUME, sliderValue);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 设置音效音量（sliderValue 范围 0.0001 ~ 1）
    /// </summary> 
    public void SetSFXVolume(float sliderValue)
    {
        if (gameMixer == null) return;
        float dB = Mathf.Log10(Mathf.Clamp(sliderValue, 0.0001f, 1f)) * 20f;
        gameMixer.SetFloat(PARAM_SFX_VOLUME, dB);
        PlayerPrefs.SetFloat(KEY_SFX_VOLUME, sliderValue);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 获取保存的 BGM 音量（Slider 初始化用）
    /// </summary>
    public float GetSavedBGMVolume()
    {
        return PlayerPrefs.GetFloat(KEY_BGM_VOLUME, 0.7f);
    }

    /// <summary>
    /// 获取保存的 SFX 音量（Slider 初始化用）
    /// </summary>
    public float GetSavedSFXVolume()
    {
        return PlayerPrefs.GetFloat(KEY_SFX_VOLUME, 0.7f);
    }

    void LoadVolume()
    {
        SetBGMVolume(GetSavedBGMVolume());
        SetSFXVolume(GetSavedSFXVolume());
    }

    // ==================== 播放控制 ====================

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

    public void PlayButton()
    {
        if (buttonClip == null) return;
        sfxSource.PlayOneShot(buttonClip);
    }

    public void PlayStarPickup()
    {
        if (starPickupClip == null) return;
        sfxSource.PlayOneShot(starPickupClip);
    }
}