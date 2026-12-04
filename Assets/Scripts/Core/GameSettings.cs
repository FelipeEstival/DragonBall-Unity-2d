using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using DragonBall.Combat;
using DragonBall.Enemy;

namespace DragonBall.Core
{
    public enum GameDifficulty
    {
        Facil = 0,
        Normal = 1,
        Dificil = 2
    }

    /// <summary>
    /// Identificadores das opções compartilhadas entre o Menu Principal e o Menu de Pausa in-game.
    /// </summary>
    public enum GameOptionId
    {
        MusicVolume = 0,
        SfxVolume = 1,
        Difficulty = 2
    }

    /// <summary>
    /// Estado global e gerenciador compartilhado de configurações e pausa entre o Menu Principal
    /// e o Menu de Pausa in-game. Qualquer alteração é persistida, notificada via evento e
    /// aplicada em tempo real na cena ativa.
    /// </summary>
    public static class GameSettings
    {
        public const string DifficultyKey = "DBZ_Difficulty";
        public const string MasterVolumeKey = "DBZ_MasterVolume";
        public const string MusicVolumeKey = "DBZ_MusicVolume";
        public const string SfxVolumeKey = "DBZ_SfxVolume";

        public static readonly GameOptionId[] SharedMenuOptions =
        {
            GameOptionId.MusicVolume,
            GameOptionId.SfxVolume,
            GameOptionId.Difficulty
        };

        /// <summary>
        /// Opções exibidas no menu de pausa durante a partida (sem alteração de dificuldade).
        /// </summary>
        public static readonly GameOptionId[] PauseMenuOptions =
        {
            GameOptionId.MusicVolume,
            GameOptionId.SfxVolume
        };

        public static int SharedOptionCount => SharedMenuOptions.Length;

        /// <summary>
        /// Indica se a partida está atualmente pausada pelo menu de pausa in-game.
        /// Consultado por sistemas que usam tempo não-escalado (câmera, hitstop, HUD).
        /// </summary>
        public static bool IsGamePaused { get; private set; }

        public static event Action OnSettingsChanged;
        public static event Action<bool> OnPauseStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsGamePaused = false;
            OnSettingsChanged = null;
            OnPauseStateChanged = null;
        }

        public static void SetGamePaused(bool paused)
        {
            if (IsGamePaused == paused)
            {
                return;
            }

            IsGamePaused = paused;
            OnPauseStateChanged?.Invoke(paused);
        }

        public static GameDifficulty Difficulty
        {
            get => (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)GameDifficulty.Normal), 0, 2);
            set
            {
                GameDifficulty clamped = (GameDifficulty)Mathf.Clamp((int)value, 0, 2);
                PlayerPrefs.SetInt(DifficultyKey, (int)clamped);
                PlayerPrefs.Save();
                ApplyDifficultyToGinyu(restoreFullHealth: false);
                OnSettingsChanged?.Invoke();
            }
        }

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MasterVolumeKey, clamped);
                PlayerPrefs.Save();
                if (SoundManager.HasInstance)
                {
                    SoundManager.Instance.SetMasterVolume(clamped);
                }
                ApplyAudioVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicVolumeKey, clamped);
                PlayerPrefs.Save();
                if (SoundManager.HasInstance)
                {
                    SoundManager.Instance.SetMusicVolume(clamped);
                }
                ApplyAudioVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 0.9f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxVolumeKey, clamped);
                PlayerPrefs.Save();
                if (SoundManager.HasInstance)
                {
                    SoundManager.Instance.SetSfxVolume(clamped);
                }
                ApplyAudioVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static string GetDifficultyLabel(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Facil: return "FÁCIL";
                case GameDifficulty.Dificil: return "DIFÍCIL";
                default: return "NORMAL";
            }
        }

        public static string GetOptionLabel(GameOptionId option)
        {
            switch (option)
            {
                case GameOptionId.MusicVolume: return "MÚSICA";
                case GameOptionId.SfxVolume: return "SONS ESPECIAIS";
                case GameOptionId.Difficulty: return "DIFICULDADE";
                default: return string.Empty;
            }
        }

        public static string FormatPercentBar(float value01, int segments = 10)
        {
            int total = Mathf.Max(1, segments);
            int filled = Mathf.RoundToInt(Mathf.Clamp01(value01) * total);
            int pct = Mathf.RoundToInt(Mathf.Clamp01(value01) * 100f);
            return $"[{new string('=', filled)}{new string('-', total - filled)}] {pct}%";
        }

        public static string GetOptionValueText(GameOptionId option, bool includeBar = true)
        {
            switch (option)
            {
                case GameOptionId.MusicVolume:
                    return includeBar
                        ? FormatPercentBar(MusicVolume)
                        : $"<{Mathf.RoundToInt(MusicVolume * 100f)}%>";
                case GameOptionId.SfxVolume:
                    return includeBar
                        ? FormatPercentBar(SfxVolume)
                        : $"<{Mathf.RoundToInt(SfxVolume * 100f)}%>";
                case GameOptionId.Difficulty:
                    return $"<{GetDifficultyLabel(Difficulty)}>";
                default:
                    return string.Empty;
            }
        }

        public static void AdjustOption(GameOptionId option, int delta)
        {
            int step = delta >= 0 ? 1 : -1;
            switch (option)
            {
                case GameOptionId.MusicVolume:
                    MusicVolume = Mathf.Clamp01(Mathf.Round((MusicVolume + step * 0.1f) * 10f) / 10f);
                    break;
                case GameOptionId.SfxVolume:
                    SfxVolume = Mathf.Clamp01(Mathf.Round((SfxVolume + step * 0.1f) * 10f) / 10f);
                    break;
                case GameOptionId.Difficulty:
                    int next = ((int)Difficulty + step + 3) % 3;
                    Difficulty = (GameDifficulty)next;
                    break;
            }
        }

        public static void AdjustOptionByIndex(int optionIndex, int delta)
        {
            if (optionIndex < 0 || optionIndex >= SharedMenuOptions.Length)
            {
                return;
            }

            AdjustOption(SharedMenuOptions[optionIndex], delta);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            IsGamePaused = false;
            ApplyToCurrentScene(restoreEnemyFullHealth: true);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            IsGamePaused = false;
            ApplyToCurrentScene(restoreEnemyFullHealth: true);
        }

        public static void ApplyToCurrentScene(bool restoreEnemyFullHealth = true)
        {
            ApplyAudioVolumes();
            ApplyDifficultyToGinyu(restoreEnemyFullHealth);
        }

        public static void ApplyAudioVolumes()
        {
            float effectiveSfx = SoundManager.HasInstance
                ? SoundManager.Instance.EffectiveSfxVolume
                : MasterVolume * SfxVolume;

            MatchIntroManager introManager = UnityEngine.Object.FindFirstObjectByType<MatchIntroManager>();
            if (introManager != null)
            {
                foreach (AudioSource src in introManager.GetComponentsInChildren<AudioSource>(true))
                {
                    src.volume = effectiveSfx;
                }
            }

            MatchEndManager endManager = UnityEngine.Object.FindFirstObjectByType<MatchEndManager>();
            if (endManager != null)
            {
                foreach (AudioSource src in endManager.GetComponentsInChildren<AudioSource>(true))
                {
                    src.volume = effectiveSfx;
                }
            }
        }

        private static void ApplyDifficultyToGinyu(bool restoreFullHealth)
        {
            GameObject ginyuObj = GameObject.Find("CaptainGinyu");
            if (ginyuObj == null)
            {
                return;
            }

            float hpMultiplier = 1f;
            float damageMultiplier = 1f;
            float cooldownMultiplier = 1f;

            switch (Difficulty)
            {
                case GameDifficulty.Facil:
                    hpMultiplier = 0.75f;
                    damageMultiplier = 0.75f;
                    cooldownMultiplier = 1.30f;
                    break;
                case GameDifficulty.Dificil:
                    hpMultiplier = 1.40f;
                    damageMultiplier = 1.35f;
                    cooldownMultiplier = 0.75f;
                    break;
            }

            if (ginyuObj.TryGetComponent(out HealthSystem health))
            {
                health.SetMaxHealth(Mathf.Round(health.BaseMaxHealth * hpMultiplier), restoreFullHealth);
            }

            if (ginyuObj.TryGetComponent(out EnemyCombat combat))
            {
                combat.ConfigureDifficulty(
                    Mathf.Round(combat.BaseAttackDamage * damageMultiplier),
                    combat.BaseAttackCooldown * cooldownMultiplier);
            }
        }
    }
}