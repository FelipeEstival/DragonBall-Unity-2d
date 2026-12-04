using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonBall.Core
{
    /// <summary>
    /// Fases musicais para os cenários e batalhas de Namekusei.
    /// </summary>
    public enum NamekMusicPhase
    {
        Exploration,
        Battle,
        GinyuForce,
        FriezaBoss,
        Victory,
        Defeat,
        Opening,
        StageIntro
    }

    /// <summary>
    /// Efeitos sonoros globais compartilhados entre cenas, itens e interface.
    /// </summary>
    public enum GlobalSfxType
    {
        DragonBallFound,
        DragonBallRadarPing,
        DragonBallSummon,
        Teleport,
        MenuNavigate,
        MenuConfirm,
        MenuCancel,
        Pause
    }

    [Serializable]
    public struct NamekMusicTrack
    {
        public NamekMusicPhase phase;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
        public bool loop;
    }

    [Serializable]
    public struct GlobalSfxEntry
    {
        public GlobalSfxType type;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
    }

    /// <summary>
    /// Singleton persistente responsável pela trilha sonora das fases de Namekusei,
    /// efeitos sonoros globais (Esferas do Dragão, teleporte, menus) e controle de volumes.
    /// </summary>
    [DisallowMultipleComponent]
    public class SoundManager : MonoBehaviour
    {
        private const string MasterVolumePrefKey = "DBZ_MasterVolume";
        private const string MusicVolumePrefKey = "DBZ_MusicVolume";
        private const string SfxVolumePrefKey = "DBZ_SfxVolume";
        private const string MasterMutedPrefKey = "DBZ_MasterMuted";
        private const string MusicMutedPrefKey = "DBZ_MusicMuted";
        private const string SfxMutedPrefKey = "DBZ_SfxMuted";

        private static SoundManager instance;

        public static SoundManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<SoundManager>();
                }
                return instance;
            }
        }

        public static bool HasInstance => Instance != null;

        [Header("Fontes de Áudio")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource musicFadeSource;
        [SerializeField] private AudioSource globalSfxSource;

        [Header("Música das Fases de Namekusei")]
        [SerializeField] private bool playMusicOnStart = true;
        [SerializeField] private NamekMusicPhase initialMusicPhase = NamekMusicPhase.Battle;
        [SerializeField, Min(0f)] private float defaultMusicFadeDuration = 0.65f;
        [SerializeField] private AudioClip openingClip;
        [SerializeField] private AudioClip stageIntroClip;
        [SerializeField] private AudioClip namekExplorationClip;
        [SerializeField] private AudioClip namekBattleClip;
        [SerializeField] private AudioClip ginyuForceClip;
        [SerializeField] private AudioClip friezaBossClip;
        [SerializeField] private AudioClip victoryClip;
        [SerializeField] private AudioClip defeatClip;
        [SerializeField] private NamekMusicTrack[] customMusicTracks;

        [Header("SFX Globais (Esferas, Teleporte, Menus)")]
        [SerializeField] private AudioClip dragonBallFoundClip;
        [SerializeField] private AudioClip dragonBallRadarPingClip;
        [SerializeField] private AudioClip dragonBallSummonClip;
        [SerializeField] private AudioClip teleportClip;
        [SerializeField] private AudioClip menuNavigateClip;
        [SerializeField] private AudioClip menuConfirmClip;
        [SerializeField] private AudioClip menuCancelClip;
        [SerializeField] private AudioClip pauseClip;
        [SerializeField] private GlobalSfxEntry[] customGlobalSfx;

        [Header("Controle de Volume")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.9f;
        [SerializeField] private bool masterMuted;
        [SerializeField] private bool musicMuted;
        [SerializeField] private bool sfxMuted;
        [SerializeField] private bool persistVolumeSettings = true;

        private readonly Dictionary<NamekMusicPhase, NamekMusicTrack> musicMap = new Dictionary<NamekMusicPhase, NamekMusicTrack>();
        private readonly Dictionary<GlobalSfxType, GlobalSfxEntry> globalSfxMap = new Dictionary<GlobalSfxType, GlobalSfxEntry>();

        private Coroutine musicTransitionRoutine;
        private float currentTrackVolumeScale = 1f;
        private NamekMusicPhase currentMusicPhase;

        public float MasterVolume => masterVolume;
        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;
        public bool IsMasterMuted => masterMuted;
        public bool IsMusicMuted => musicMuted;
        public bool IsSfxMuted => sfxMuted;

        public float EffectiveMusicVolume => (masterMuted || musicMuted) ? 0f : masterVolume * musicVolume;
        public float EffectiveSfxVolume => (masterMuted || sfxMuted) ? 0f : masterVolume * sfxVolume;
        public NamekMusicPhase CurrentMusicPhase => currentMusicPhase;
        public bool IsMusicPlaying => musicSource != null && musicSource.isPlaying;

        public event Action OnVolumeChanged;
        public event Action<NamekMusicPhase, AudioClip> OnMusicChanged;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            if (transform.parent != null)
            {
                transform.SetParent(null);
            }
            DontDestroyOnLoad(gameObject);

            EnsureAudioSources();
            ResolveDefaultAudioClips();
            LoadVolumeSettings();
            RebuildAudioMaps();
            ApplyVolumes();

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            if (playMusicOnStart)
            {
                PlayMusicForScene(SceneManager.GetActiveScene(), 0f);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (playMusicOnStart)
            {
                PlayMusicForScene(scene, defaultMusicFadeDuration);
            }
        }

        private void PlayMusicForScene(Scene scene, float fadeDuration)
        {
            if (musicMap.Count == 0)
            {
                RebuildAudioMaps();
            }

            string sceneName = scene.name ?? string.Empty;
            bool isMenuScene = !string.IsNullOrEmpty(sceneName) &&
                               sceneName.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isMenuScene && openingClip != null)
            {
                PlayNamekMusic(NamekMusicPhase.Opening, fadeDuration);
            }
            else if (IsFinalBattleScene(scene) && musicMap.ContainsKey(NamekMusicPhase.FriezaBoss))
            {
                PlayNamekMusic(NamekMusicPhase.FriezaBoss, fadeDuration);
            }
            else
            {
                PlayNamekMusic(initialMusicPhase, fadeDuration);
            }
        }

        private static bool IsFinalBattleScene(Scene scene)
        {
            string sceneName = scene.name != null ? scene.name.Trim() : string.Empty;
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.Equals("Fase FInal", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.Equals("FaseFinal", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.Equals("Fase Final", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.IndexOf("Final", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Freeza", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Frieza", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return scene.buildIndex == 6;
        }

        private void OnValidate()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);

            ResolveDefaultAudioClips();

            if (Application.isPlaying && instance == this)
            {
                RebuildAudioMaps();
                ApplyVolumes();
                OnVolumeChanged?.Invoke();
            }
        }

        private void ResolveDefaultAudioClips()
        {
            if (friezaBossClip == null)
            {
                friezaBossClip = Resources.Load<AudioClip>("BATALHA FINAL");
#if UNITY_EDITOR
                if (friezaBossClip == null)
                {
                    friezaBossClip = FindProjectAudioClip("BATALHA FINAL");
                }
#endif
            }

            if (teleportClip == null)
            {
                teleportClip = Resources.Load<AudioClip>("SOM DE TELEPORTE");
#if UNITY_EDITOR
                if (teleportClip == null)
                {
                    teleportClip = FindProjectAudioClip("SOM DE TELEPORTE");
                }
#endif
            }
        }

#if UNITY_EDITOR
        private static AudioClip FindProjectAudioClip(string exactName)
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets($"{exactName} t:AudioClip");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null && string.Equals(clip.name, exactName, StringComparison.OrdinalIgnoreCase))
                {
                    return clip;
                }
            }

            if (guids.Length > 0)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            return null;
        }
#endif

        #region Música de Namekusei

        public void PlayOpeningMusic(float fadeDuration = -1f) => PlayNamekMusic(NamekMusicPhase.Opening, fadeDuration);
        public void PlayStageIntroMusic(float fadeDuration = 0f) => PlayNamekMusic(NamekMusicPhase.StageIntro, fadeDuration);
        public void PlayPreFightMusic(float fadeDuration = -1f) => PlayNamekMusic(NamekMusicPhase.Exploration, fadeDuration);
        public void PlayBattleMusic(float fadeDuration = -1f) => PlayNamekMusic(NamekMusicPhase.Battle, fadeDuration);
        public void PlayFriezaBossMusic(float fadeDuration = -1f) => PlayNamekMusic(NamekMusicPhase.FriezaBoss, fadeDuration);

        public void PlayNamekMusic(NamekMusicPhase phase, float fadeDuration = -1f)
        {
            if (musicMap.Count == 0)
            {
                RebuildAudioMaps();
            }

            if (!musicMap.TryGetValue(phase, out NamekMusicTrack track) || track.clip == null)
            {
                return;
            }

            currentMusicPhase = phase;
            float trackScale = track.volume > 0f ? track.volume : 1f;
            PlayMusic(track.clip, track.loop, trackScale, fadeDuration);
            OnMusicChanged?.Invoke(phase, track.clip);
        }

        public void PlayMusic(AudioClip clip, bool loop = true, float volumeScale = 1f, float fadeDuration = -1f)
        {
            if (clip == null)
            {
                return;
            }

            EnsureAudioSources();
            float targetScale = Mathf.Clamp01(volumeScale);
            float duration = fadeDuration < 0f ? defaultMusicFadeDuration : fadeDuration;

            if (musicSource.clip == clip && musicSource.isPlaying)
            {
                musicSource.loop = loop;
                currentTrackVolumeScale = targetScale;
                musicSource.volume = EffectiveMusicVolume * currentTrackVolumeScale;
                return;
            }

            if (musicTransitionRoutine != null)
            {
                StopCoroutine(musicTransitionRoutine);
                musicTransitionRoutine = null;
            }

            if (duration <= 0.01f || !isActiveAndEnabled)
            {
                StopFadeSourceImmediate();
                currentTrackVolumeScale = targetScale;
                musicSource.clip = clip;
                musicSource.loop = loop;
                musicSource.volume = EffectiveMusicVolume * currentTrackVolumeScale;
                musicSource.Play();
                return;
            }

            musicTransitionRoutine = StartCoroutine(CrossfadeMusicRoutine(clip, loop, targetScale, duration));
        }

        public void StopMusic(float fadeDuration = -1f)
        {
            if (musicSource == null)
            {
                return;
            }

            float duration = fadeDuration < 0f ? defaultMusicFadeDuration : fadeDuration;
            if (musicTransitionRoutine != null)
            {
                StopCoroutine(musicTransitionRoutine);
                musicTransitionRoutine = null;
            }

            if (duration <= 0.01f || !isActiveAndEnabled || !musicSource.isPlaying)
            {
                StopFadeSourceImmediate();
                musicSource.Stop();
                musicSource.clip = null;
                return;
            }

            musicTransitionRoutine = StartCoroutine(FadeOutMusicRoutine(duration));
        }

        public void PauseMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Pause();
            }
        }

        public void ResumeMusic()
        {
            if (musicSource != null && musicSource.clip != null && !musicSource.isPlaying)
            {
                musicSource.UnPause();
            }
        }

        private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip, bool loop, float nextTrackScale, float duration)
        {
            bool hasPrevious = musicSource.isPlaying && musicSource.clip != null;
            float previousScale = currentTrackVolumeScale;

            if (hasPrevious && musicFadeSource != null)
            {
                musicFadeSource.clip = musicSource.clip;
                musicFadeSource.loop = musicSource.loop;
                musicFadeSource.time = musicSource.time;
                musicFadeSource.volume = EffectiveMusicVolume * previousScale;
                musicFadeSource.Play();
            }

            currentTrackVolumeScale = nextTrackScale;
            musicSource.Stop();
            musicSource.clip = nextClip;
            musicSource.loop = loop;
            musicSource.volume = 0f;
            musicSource.Play();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float maxVol = EffectiveMusicVolume;

                musicSource.volume = maxVol * currentTrackVolumeScale * t;
                if (hasPrevious && musicFadeSource != null)
                {
                    musicFadeSource.volume = maxVol * previousScale * (1f - t);
                }

                yield return null;
            }

            StopFadeSourceImmediate();
            musicSource.volume = EffectiveMusicVolume * currentTrackVolumeScale;
            musicTransitionRoutine = null;
        }

        private IEnumerator FadeOutMusicRoutine(float duration)
        {
            float startScale = currentTrackVolumeScale;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                musicSource.volume = EffectiveMusicVolume * startScale * (1f - t);
                yield return null;
            }

            StopFadeSourceImmediate();
            musicSource.Stop();
            musicSource.clip = null;
            musicSource.volume = EffectiveMusicVolume * currentTrackVolumeScale;
            musicTransitionRoutine = null;
        }

        private void StopFadeSourceImmediate()
        {
            if (musicFadeSource != null && musicFadeSource.isPlaying)
            {
                musicFadeSource.Stop();
                musicFadeSource.clip = null;
            }
        }

        #endregion

        #region SFX Globais

        public bool HasGlobalSfxClip(GlobalSfxType type)
        {
            if (globalSfxMap.Count == 0)
            {
                RebuildAudioMaps();
            }

            return globalSfxMap.TryGetValue(type, out GlobalSfxEntry entry) && entry.clip != null;
        }

        public void PlayGlobalSfx(GlobalSfxType type, float volumeScale = 1f, float pitch = 1f)
        {
            if (globalSfxMap.Count == 0)
            {
                RebuildAudioMaps();
            }

            if (!globalSfxMap.TryGetValue(type, out GlobalSfxEntry entry) || entry.clip == null)
            {
                return;
            }

            float entryVolume = entry.volume > 0f ? entry.volume : 1f;
            PlayGlobalSfx(entry.clip, entryVolume * volumeScale, pitch);
        }

        public void PlayGlobalSfx(AudioClip clip, float volumeScale = 1f, float pitch = 1f)
        {
            if (clip == null)
            {
                return;
            }

            float finalVolume = EffectiveSfxVolume * Mathf.Clamp01(volumeScale);
            if (finalVolume <= 0f)
            {
                return;
            }

            EnsureAudioSources();
            globalSfxSource.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            globalSfxSource.PlayOneShot(clip, finalVolume);
        }

        public void PlayDragonBallFound() => PlayGlobalSfx(GlobalSfxType.DragonBallFound);
        public void PlayDragonBallRadarPing() => PlayGlobalSfx(GlobalSfxType.DragonBallRadarPing);
        public void PlayDragonBallSummon() => PlayGlobalSfx(GlobalSfxType.DragonBallSummon);
        public void PlayTeleport() => PlayGlobalSfx(GlobalSfxType.Teleport, 1f, UnityEngine.Random.Range(0.96f, 1.04f));
        public void PlayMenuNavigate() => PlayGlobalSfx(GlobalSfxType.MenuNavigate);
        public void PlayMenuConfirm() => PlayGlobalSfx(GlobalSfxType.MenuConfirm);
        public void PlayMenuCancel() => PlayGlobalSfx(GlobalSfxType.MenuCancel);
        public void PlayPause() => PlayGlobalSfx(GlobalSfxType.Pause);

        #endregion

        #region Controle de Volume

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            ApplyAndPersistVolumes();
        }

        public void SetMusicVolume(float volume)
        {
            musicVolume = Mathf.Clamp01(volume);
            ApplyAndPersistVolumes();
        }

        public void SetSfxVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            ApplyAndPersistVolumes();
        }

        public void SetMasterMuted(bool muted)
        {
            masterMuted = muted;
            ApplyAndPersistVolumes();
        }

        public void SetMusicMuted(bool muted)
        {
            musicMuted = muted;
            ApplyAndPersistVolumes();
        }

        public void SetSfxMuted(bool muted)
        {
            sfxMuted = muted;
            ApplyAndPersistVolumes();
        }

        public void ToggleMasterMute() => SetMasterMuted(!masterMuted);
        public void ToggleMusicMute() => SetMusicMuted(!musicMuted);
        public void ToggleSfxMute() => SetSfxMuted(!sfxMuted);

        public void ResetVolumeSettings()
        {
            masterVolume = 1f;
            musicVolume = 0.7f;
            sfxVolume = 0.9f;
            masterMuted = false;
            musicMuted = false;
            sfxMuted = false;
            ApplyAndPersistVolumes();
        }

        private void ApplyAndPersistVolumes()
        {
            ApplyVolumes();
            SaveVolumeSettings();
            OnVolumeChanged?.Invoke();
        }

        private void ApplyVolumes()
        {
            if (musicSource != null)
            {
                musicSource.volume = EffectiveMusicVolume * currentTrackVolumeScale;
            }

            if (globalSfxSource != null)
            {
                globalSfxSource.volume = 1f;
            }
        }

        private void LoadVolumeSettings()
        {
            if (!persistVolumeSettings)
            {
                return;
            }

            if (PlayerPrefs.HasKey(MasterVolumePrefKey))
            {
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefKey, masterVolume));
            }

            if (PlayerPrefs.HasKey(MusicVolumePrefKey))
            {
                int legacyInt = PlayerPrefs.GetInt(MusicVolumePrefKey, -1);
                if (legacyInt >= 0)
                {
                    musicVolume = Mathf.Clamp01(legacyInt / 100f);
                    PlayerPrefs.SetFloat(MusicVolumePrefKey, musicVolume);
                    PlayerPrefs.Save();
                }
                else
                {
                    musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumePrefKey, musicVolume));
                }
            }

            if (PlayerPrefs.HasKey(SfxVolumePrefKey))
            {
                sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePrefKey, sfxVolume));
            }

            masterMuted = PlayerPrefs.GetInt(MasterMutedPrefKey, masterMuted ? 1 : 0) == 1;
            musicMuted = PlayerPrefs.GetInt(MusicMutedPrefKey, musicMuted ? 1 : 0) == 1;
            sfxMuted = PlayerPrefs.GetInt(SfxMutedPrefKey, sfxMuted ? 1 : 0) == 1;
        }

        private void SaveVolumeSettings()
        {
            if (!persistVolumeSettings)
            {
                return;
            }

            PlayerPrefs.SetFloat(MasterVolumePrefKey, masterVolume);
            PlayerPrefs.SetFloat(MusicVolumePrefKey, musicVolume);
            PlayerPrefs.SetFloat(SfxVolumePrefKey, sfxVolume);
            PlayerPrefs.SetInt(MasterMutedPrefKey, masterMuted ? 1 : 0);
            PlayerPrefs.SetInt(MusicMutedPrefKey, musicMuted ? 1 : 0);
            PlayerPrefs.SetInt(SfxMutedPrefKey, sfxMuted ? 1 : 0);
            PlayerPrefs.Save();
        }

        #endregion

        #region Setup Interno

        private void EnsureAudioSources()
        {
            if (musicSource == null)
            {
                musicSource = CreateChildAudioSource("MusicSource", loop: true, ignoreListenerPause: true);
            }

            if (musicFadeSource == null)
            {
                musicFadeSource = CreateChildAudioSource("MusicFadeSource", loop: true, ignoreListenerPause: true);
            }

            if (globalSfxSource == null)
            {
                globalSfxSource = CreateChildAudioSource("GlobalSfxSource", loop: false, ignoreListenerPause: true);
            }
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop, bool ignoreListenerPause)
        {
            Transform existing = transform.Find(childName);
            GameObject childObj = existing != null ? existing.gameObject : new GameObject(childName);
            childObj.transform.SetParent(transform, false);

            AudioSource source = childObj.GetComponent<AudioSource>();
            if (source == null)
            {
                source = childObj.AddComponent<AudioSource>();
            }

            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = ignoreListenerPause;
            return source;
        }

        private void RebuildAudioMaps()
        {
            musicMap.Clear();
            RegisterDefaultMusic(NamekMusicPhase.Opening, openingClip, loop: true);
            RegisterDefaultMusic(NamekMusicPhase.StageIntro, stageIntroClip, loop: false);
            RegisterDefaultMusic(NamekMusicPhase.Exploration, namekExplorationClip, loop: true);
            RegisterDefaultMusic(NamekMusicPhase.Battle, namekBattleClip, loop: true);
            RegisterDefaultMusic(NamekMusicPhase.GinyuForce, ginyuForceClip, loop: true);
            RegisterDefaultMusic(NamekMusicPhase.FriezaBoss, friezaBossClip, loop: true);
            RegisterDefaultMusic(NamekMusicPhase.Victory, victoryClip, loop: false);
            RegisterDefaultMusic(NamekMusicPhase.Defeat, defeatClip, loop: false);

            if (customMusicTracks != null)
            {
                foreach (NamekMusicTrack track in customMusicTracks)
                {
                    if (track.clip != null)
                    {
                        musicMap[track.phase] = track;
                    }
                }
            }

            globalSfxMap.Clear();
            RegisterDefaultGlobalSfx(GlobalSfxType.DragonBallFound, dragonBallFoundClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.DragonBallRadarPing, dragonBallRadarPingClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.DragonBallSummon, dragonBallSummonClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.Teleport, teleportClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.MenuNavigate, menuNavigateClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.MenuConfirm, menuConfirmClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.MenuCancel, menuCancelClip);
            RegisterDefaultGlobalSfx(GlobalSfxType.Pause, pauseClip);

            if (customGlobalSfx != null)
            {
                foreach (GlobalSfxEntry entry in customGlobalSfx)
                {
                    if (entry.clip != null)
                    {
                        globalSfxMap[entry.type] = entry;
                    }
                }
            }
        }

        private void RegisterDefaultMusic(NamekMusicPhase phase, AudioClip clip, bool loop)
        {
            if (clip == null)
            {
                return;
            }

            musicMap[phase] = new NamekMusicTrack
            {
                phase = phase,
                clip = clip,
                volume = 1f,
                loop = loop
            };
        }

        private void RegisterDefaultGlobalSfx(GlobalSfxType type, AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            globalSfxMap[type] = new GlobalSfxEntry
            {
                type = type,
                clip = clip,
                volume = 1f
            };
        }

        #endregion
    }
}