using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBall.UI
{
    public class MainMenuUI : MonoBehaviour
    {
        [System.Serializable]
        public class MenuRowView
        {
            public RectTransform root;
            public Image selectionBackground;
            public Image goldAccentLeft;
            public Image goldLineTop;
            public Image goldLineBottom;
            public Image dragonBallIcon;
            public Text labelText;
            public Text valueText;
        }

        [Header("UI References")]
        public Image logoImage;
        public Image sparkleImage;
        public Image fadeOverlay;
        public Text menuHeaderText;

        [Header("Modal")]
        public GameObject modalPanel;
        public Text modalTitleText;
        public Text modalBodyText;
        public Text modalBlinkPromptText;

        [Header("Audio")]
        public AudioClip openingMusicClip;
        public AudioClip moveSfxClip;
        public AudioClip confirmSfxClip;
        public AudioClip backSfxClip;

        [Header("Scene & Visuals")]
        public string gameplaySceneName = "";
        public RectTransform charactersRect;
        public List<MenuRowView> menuRows = new List<MenuRowView>();

        private readonly string[] mainLabels = { "JOGAR", "OPÇÕES", "CRÉDITOS", "SAIR" };
        private readonly string[] optionLabels = { "DIFICULDADE", "MÚSICA", "VOLTAR" };
        private readonly string[] difficulties = { "FÁCIL", "NORMAL", "DIFÍCIL" };

        private int selectedIndex;
        private bool isOptionsOpen;
        private bool isModalOpen;
        private bool isTransitioning;

        private int difficultyIndex = 1;
        private int musicVolumePercent = 80;
        private string defaultHeaderText = "";

        private AudioSource musicSource;
        private AudioSource sfxSource;

        private Vector3 initialCharScale;
        private Vector2 initialCharPos;
        private readonly Dictionary<RectTransform, Vector2> initialIconPositions = new Dictionary<RectTransform, Vector2>();

        private void Awake()
        {
            AutoBindMissingReferences();

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;

            difficultyIndex = PlayerPrefs.GetInt("DBZ_Difficulty", 1);
            musicVolumePercent = PlayerPrefs.GetInt("DBZ_MusicVolume", 80);
            musicSource.volume = musicVolumePercent / 100f;

            if (menuHeaderText != null)
                defaultHeaderText = menuHeaderText.text;

            if (charactersRect != null)
            {
                initialCharScale = charactersRect.localScale;
                initialCharPos = charactersRect.anchoredPosition;
            }

            foreach (var row in menuRows)
            {
                if (row != null && row.dragonBallIcon != null)
                {
                    RectTransform rt = row.dragonBallIcon.rectTransform;
                    if (!initialIconPositions.ContainsKey(rt))
                        initialIconPositions[rt] = rt.anchoredPosition;
                }
            }
        }

        private void Start()
        {
            if (modalPanel != null)
                modalPanel.SetActive(false);

            if (fadeOverlay != null)
            {
                Color c = fadeOverlay.color;
                c.a = 0f;
                fadeOverlay.color = c;
                fadeOverlay.gameObject.SetActive(false);
            }

            if (openingMusicClip != null)
            {
                musicSource.clip = openingMusicClip;
                musicSource.Play();
            }

            RefreshMenuView();
        }

        private void Update()
        {
            AnimateVisuals();

            if (isTransitioning) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (isModalOpen)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                    kb.escapeKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame)
                {
                    PlaySfx(backSfxClip);
                    CloseModal();
                }
                return;
            }

            int itemCount = isOptionsOpen ? optionLabels.Length : mainLabels.Length;

            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
            {
                selectedIndex = (selectedIndex - 1 + itemCount) % itemCount;
                PlaySfx(moveSfxClip);
                RefreshMenuView();
            }
            else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
            {
                selectedIndex = (selectedIndex + 1) % itemCount;
                PlaySfx(moveSfxClip);
                RefreshMenuView();
            }

            if (isOptionsOpen)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    AdjustOption(-1);
                }
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    AdjustOption(1);
                }
                else if (kb.escapeKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                {
                    PlaySfx(backSfxClip);
                    CloseOptions();
                }
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                kb.zKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                ConfirmSelection();
            }
        }

        private void ConfirmSelection()
        {
            if (!isOptionsOpen)
            {
                switch (selectedIndex)
                {
                    case 0: // JOGAR
                        PlaySfx(confirmSfxClip);
                        StartCoroutine(FadeAndLoadGame());
                        break;
                    case 1: // OPÇÕES
                        PlaySfx(confirmSfxClip);
                        isOptionsOpen = true;
                        selectedIndex = 0;
                        RefreshMenuView();
                        break;
                    case 2: // CRÉDITOS
                        PlaySfx(confirmSfxClip);
                        OpenCreditsModal();
                        break;
                    case 3: // SAIR
                        PlaySfx(backSfxClip);
                        Application.Quit();
                        break;
                }
            }
            else
            {
                if (selectedIndex == 0 || selectedIndex == 1)
                {
                    AdjustOption(1);
                }
                else if (selectedIndex == 2) // VOLTAR
                {
                    PlaySfx(backSfxClip);
                    CloseOptions();
                }
            }
        }

        private void AdjustOption(int delta)
        {
            if (selectedIndex == 0)
            {
                difficultyIndex = (difficultyIndex + delta + difficulties.Length) % difficulties.Length;
                PlayerPrefs.SetInt("DBZ_Difficulty", difficultyIndex);
                PlaySfx(moveSfxClip);
                RefreshMenuView();
            }
            else if (selectedIndex == 1)
            {
                musicVolumePercent = Mathf.Clamp(musicVolumePercent + (delta * 10), 0, 100);
                musicSource.volume = musicVolumePercent / 100f;
                PlayerPrefs.SetInt("DBZ_MusicVolume", musicVolumePercent);
                PlaySfx(moveSfxClip);
                RefreshMenuView();
            }
        }

        private void CloseOptions()
        {
            PlayerPrefs.Save();
            isOptionsOpen = false;
            selectedIndex = 1;
            RefreshMenuView();
        }

        private void OpenCreditsModal()
        {
            isModalOpen = true;
            if (modalPanel != null) modalPanel.SetActive(true);
            if (modalTitleText != null) modalTitleText.text = "CRÉDITOS";
            if (modalBodyText != null) modalBodyText.text = "DRAGON BALL Z - SAGA FREEZA\nPROJETO DE DESENVOLVIMENTO DE JOGOS";
        }

        private void CloseModal()
        {
            isModalOpen = false;
            if (modalPanel != null) modalPanel.SetActive(false);
        }

        private void RefreshMenuView()
        {
            if (menuHeaderText != null)
                menuHeaderText.text = isOptionsOpen ? "OPÇÕES" : defaultHeaderText;

            string[] labels = isOptionsOpen ? optionLabels : mainLabels;

            for (int i = 0; i < menuRows.Count; i++)
            {
                MenuRowView row = menuRows[i];
                if (row == null || row.root == null) continue;

                bool activeRow = i < labels.Length;
                row.root.gameObject.SetActive(activeRow);
                if (!activeRow) continue;

                bool isSelected = (i == selectedIndex);

                if (row.labelText != null)
                    row.labelText.text = labels[i];

                if (row.valueText != null)
                {
                    if (!isOptionsOpen)
                    {
                        row.valueText.text = "";
                    }
                    else if (i == 0)
                    {
                        row.valueText.text = difficulties[difficultyIndex];
                    }
                    else if (i == 1)
                    {
                        row.valueText.text = musicVolumePercent + "%";
                    }
                    else
                    {
                        row.valueText.text = "";
                    }
                }

                if (row.selectionBackground != null) row.selectionBackground.enabled = isSelected;
                if (row.goldAccentLeft != null) row.goldAccentLeft.enabled = isSelected;
                if (row.goldLineTop != null) row.goldLineTop.enabled = isSelected;
                if (row.goldLineBottom != null) row.goldLineBottom.enabled = isSelected;

                if (!isSelected && row.dragonBallIcon != null)
                {
                    RectTransform rt = row.dragonBallIcon.rectTransform;
                    if (initialIconPositions.TryGetValue(rt, out Vector2 basePos))
                        rt.anchoredPosition = basePos;
                }
            }
        }

        private void AnimateVisuals()
        {
            float t = Time.time;

            if (charactersRect != null)
            {
                float wave = (Mathf.Sin(t * 2.2f) + 1f) * 0.5f;
                charactersRect.localScale = new Vector3(initialCharScale.x, initialCharScale.y + wave * 0.015f, initialCharScale.z);
                charactersRect.anchoredPosition = initialCharPos + new Vector2(0f, wave * 3f);
            }

            if (logoImage != null)
            {
                float cycle5 = (t % 5f) / 5f;
                float brightness = (cycle5 > 0.92f && cycle5 < 0.99f)
                    ? 1f + Mathf.Sin(((cycle5 - 0.92f) / 0.07f) * Mathf.PI) * 0.35f
                    : 1f;
                logoImage.color = new Color(brightness, brightness, brightness, 1f);
            }

            if (sparkleImage != null)
            {
                float cycle3 = (t % 3f) / 3f;
                Color c = sparkleImage.color;
                c.a = (cycle3 >= 0.65f && cycle3 <= 0.80f) ? 1f : 0f;
                sparkleImage.color = c;
            }

            if (selectedIndex >= 0 && selectedIndex < menuRows.Count)
            {
                MenuRowView activeRow = menuRows[selectedIndex];
                if (activeRow != null && activeRow.dragonBallIcon != null)
                {
                    RectTransform rt = activeRow.dragonBallIcon.rectTransform;
                    if (initialIconPositions.TryGetValue(rt, out Vector2 basePos))
                    {
                        bool step = Mathf.FloorToInt(t / 0.25f) % 2 == 1;
                        rt.anchoredPosition = basePos + new Vector2(step ? 6f : 0f, 0f);
                    }
                }
            }
        }

        private IEnumerator FadeAndLoadGame()
        {
            isTransitioning = true;

            if (fadeOverlay != null)
            {
                fadeOverlay.gameObject.SetActive(true);
                float elapsed = 0f;
                const float duration = 0.5f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    Color c = fadeOverlay.color;
                    c.a = Mathf.Clamp01(elapsed / duration);
                    fadeOverlay.color = c;
                    yield return null;
                }
            }

            if (!string.IsNullOrEmpty(gameplaySceneName))
            {
                SceneManager.LoadScene(gameplaySceneName);
            }
            else
            {
                int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
                if (nextIndex < SceneManager.sceneCountInBuildSettings)
                    SceneManager.LoadScene(nextIndex);
                else
                    isTransitioning = false;
            }
        }

        private void PlaySfx(AudioClip clip)
        {
            if (clip != null && sfxSource != null)
                sfxSource.PlayOneShot(clip);
        }

        private void AutoBindMissingReferences()
        {
            if (charactersRect == null)
            {
                Transform t = transform.Find("GokuAndFreeza");
                if (t != null) charactersRect = t.GetComponent<RectTransform>();
            }
            if (logoImage == null)
            {
                Transform t = transform.Find("TitleLogo");
                if (t != null) logoImage = t.GetComponent<Image>();
            }
            if (sparkleImage == null)
            {
                Transform t = transform.Find("LogoSparkle");
                if (t != null) sparkleImage = t.GetComponent<Image>();
            }
            if (fadeOverlay == null)
            {
                Transform t = transform.Find("FadeOverlay");
                if (t != null) fadeOverlay = t.GetComponent<Image>();
            }
            if (menuHeaderText == null)
            {
                Transform t = transform.Find("MenuHeader");
                if (t != null) menuHeaderText = t.GetComponent<Text>();
            }
            if (modalPanel == null)
            {
                Transform t = transform.Find("ModalPanel");
                if (t != null) modalPanel = t.gameObject;
            }

            if (menuRows.Count == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    Transform item = transform.Find("MenuItem_" + i);
                    if (item == null) continue;

                    MenuRowView row = new MenuRowView { root = item.GetComponent<RectTransform>() };
                    foreach (Image img in item.GetComponentsInChildren<Image>(true))
                    {
                        string n = img.name.ToLower();
                        if (n.Contains("background") || n.Contains("bg")) row.selectionBackground = img;
                        else if (n.Contains("accent") || n.Contains("left")) row.goldAccentLeft = img;
                        else if (n.Contains("top")) row.goldLineTop = img;
                        else if (n.Contains("bottom")) row.goldLineBottom = img;
                        else if (n.Contains("dragon") || n.Contains("ball") || n.Contains("icon")) row.dragonBallIcon = img;
                    }

                    Text[] texts = item.GetComponentsInChildren<Text>(true);
                    if (texts.Length > 0) row.labelText = texts[0];
                    if (texts.Length > 1) row.valueText = texts[1];

                    menuRows.Add(row);
                }
            }
        }
    }
}