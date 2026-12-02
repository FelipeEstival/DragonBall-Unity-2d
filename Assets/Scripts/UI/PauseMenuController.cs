using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using DragonBall.Combat;
using DragonBall.Core;
using DragonBall.Player;

namespace DragonBall.UI
{
    public enum PauseMenuTab
    {
        Root,
        Options
    }

    /// <summary>
    /// Controlador do Menu de Pausa / Opções in-game para Dragon Ball - Saga Freeza.
    /// Layout estruturado em 3 zonas fixas e independentes (Cabeçalho, Lista com RectMask2D e Rodapé)
    /// em Canvas 640x360 pixel-perfect, seguindo a identidade visual de INTERFACE DO PROJETO.html.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    [DisallowMultipleComponent]
    public class PauseMenuController : MonoBehaviour
    {
        private static PauseMenuController instance;

        // Paleta oficial (INTERFACE DO PROJETO.html) com alto contraste de leitura
        private static readonly Color32 DimOverlayColor = new Color32(4, 18, 26, 190);          // rgba(4, 18, 26, 0.75)
        private static readonly Color32 ModalBgColor = new Color32(5, 16, 46, 246);             // rgba(5, 16, 46, 0.96)
        private static readonly Color32 FooterBgColor = new Color32(4, 12, 36, 190);            // barra discreta do rodapé
        private static readonly Color32 AccentGoldColor = new Color32(255, 214, 0, 255);        // #ffd600
        private static readonly Color32 DefaultTextColor = new Color32(204, 218, 238, 255);     // discreto quando não focado
        private static readonly Color32 FooterTextColor = new Color32(232, 240, 250, 220);      // #e8f0fa @ ~0.86
        private static readonly Color32 PixelOutlineColor = new Color32(10, 22, 70, 255);       // #0a1646
        private static readonly Color32 SelectedRowBgColor = new Color32(14, 42, 102, 224);     // destaque nítido focado
        private static readonly Color32 UnselectedRowBgColor = new Color32(6, 18, 50, 90);      // card discreto não focado
        private static readonly Color32 SelectedRowBorderColor = new Color32(255, 214, 0, 140); // borda amarela sutil
        private static readonly Color32 HudBtnNormalBg = new Color32(6, 20, 56, 228);
        private static readonly Color32 HudBtnHoverBg = new Color32(12, 38, 96, 248);
        private static readonly Color32 DividerColor = new Color32(255, 214, 0, 115);

        private const int MaxMenuRows = 4;
        private const float ReferenceWidth = 640f;
        private const float ReferenceHeight = 360f;

        // Dimensões exatas das 3 zonas independentes do modal
        private const float ModalWidth = 404f;
        private const float HeaderZoneHeight = 36f;
        private const float FooterZoneHeight = 28f;
        private const float ListVerticalMargin = 10f;
        private const float ListHorizontalPadding = 16f;
        private const float RowHeight = 28f;
        private const float RowSpacing = 6f;
        private const float CursorIconSize = 20f;
        private const float CursorBaseX = 8f;
        private const float CursorStepOffsetX = 2f;
        private const float CursorStepHalfPeriod = 0.25f; // .5s steps(1) infinite

        private const float StepFadeDuration = 0.6f;      // opacity .6s steps(6)
        private const int StepFadeSteps = 6;

        [Header("Cenas")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("Tipografia e Ícones Pixel Art (Opcional)")]
        [SerializeField] private Font pixelFont;
        [SerializeField] private Sprite[] customDragonBallSprites;

        [Header("Áudio Opcional (Fallback caso SoundManager não possua clips de menu)")]
        [SerializeField] private AudioClip navigateSfxClip;
        [SerializeField] private AudioClip confirmSfxClip;
        [SerializeField] private AudioClip backSfxClip;
        [SerializeField] private AudioClip pauseSfxClip;

        private struct MenuItemEntry
        {
            public string Label;
            public Func<string> GetValue;
            public Action<int> OnActivate;
            public bool IsAdjustableOption;
        }

        private class MenuRowView
        {
            public GameObject Root;
            public RectTransform RootRect;
            public Image Background;
            public Image LeftAccent;
            public Image TopBorder;
            public Image BottomBorder;
            public Image IconImage;
            public RectTransform IconRect;
            public Text LabelText;
            public Text ValueText;
        }

        private readonly List<MenuItemEntry> currentItems = new List<MenuItemEntry>(MaxMenuRows);
        private readonly MenuRowView[] rowViews = new MenuRowView[MaxMenuRows];
        private readonly List<Texture2D> generatedTextures = new List<Texture2D>();
        private Sprite[] runtimeDragonBallSprites;
        private Sprite hudPauseIconSprite;

        private Canvas pauseCanvas;
        private GameObject hudPauseButtonRoot;
        private Image hudPauseButtonBg;
        private Text hudPauseButtonLabel;
        private Image hudPauseButtonIcon;
        private GameObject dimOverlayRoot;
        private GameObject modalRoot;
        private RectTransform modalRect;
        private Text titleText;
        private Text footerHelpText;
        private Image fadeOverlayImage;

        private AudioSource localSfxSource;
        private AudioClip proceduralNavClip;
        private AudioClip proceduralConfirmClip;
        private AudioClip proceduralBackClip;

        private MatchIntroManager matchIntroManager;
        private MatchEndManager matchEndManager;
        private PlayerInputHandler playerInputHandler;

        private bool isPaused;
        private bool isTransitioning;
        private bool wasPlayerInputLockedBeforePause;
        private PauseMenuTab currentTab = PauseMenuTab.Root;
        private int selectedIndex;
        private int savedRootSelectedIndex;
        private Coroutine deferredInputUnlockRoutine;
        private Coroutine sceneTransitionRoutine;

        public static PauseMenuController Instance => instance;
        public bool IsPaused => isPaused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnGameplayScene()
        {
            SceneManager.sceneLoaded -= HandleSceneLoadedBootstrap;
            SceneManager.sceneLoaded += HandleSceneLoadedBootstrap;
            EnsureInstanceInGameplayScene(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureInstanceInGameplayScene(scene);
        }

        private static void EnsureInstanceInGameplayScene(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.name))
            {
                return;
            }

            if (scene.name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            if (FindFirstObjectByType<PauseMenuController>() != null)
            {
                return;
            }

            bool isGameplayScene =
                FindFirstObjectByType<MatchIntroManager>() != null ||
                FindFirstObjectByType<GokuController>() != null;

            if (!isGameplayScene)
            {
                return;
            }

            GameObject go = new GameObject("PauseMenuManager");
            go.AddComponent<PauseMenuController>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            ResolveSceneReferences();
            ResolvePixelFont();
            EnsureEventSystem();
            SetupLocalAudio();
            BuildProceduralDragonBalls();
            BuildPauseUI();
            ApplyInitialClosedState();
        }

        private void OnEnable()
        {
            GameSettings.OnSettingsChanged += HandleSettingsChanged;
        }

        private void OnDisable()
        {
            GameSettings.OnSettingsChanged -= HandleSettingsChanged;

            if (isPaused)
            {
                ForceRestoreUnpausedState();
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            if (isPaused)
            {
                ForceRestoreUnpausedState();
            }

            if (pauseCanvas != null)
            {
                Destroy(pauseCanvas.gameObject);
            }

            for (int i = 0; i < generatedTextures.Count; i++)
            {
                if (generatedTextures[i] != null)
                {
                    Destroy(generatedTextures[i]);
                }
            }
            generatedTextures.Clear();

            if (proceduralNavClip != null) Destroy(proceduralNavClip);
            if (proceduralConfirmClip != null) Destroy(proceduralConfirmClip);
            if (proceduralBackClip != null) Destroy(proceduralBackClip);
        }

        private void Update()
        {
            if (isTransitioning)
            {
                return;
            }

            UpdateHudPauseButtonVisibility();

            if (isPaused)
            {
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }

                UpdateAnimatedCursor();
                HandlePausedKeyboardInput();
            }
            else
            {
                if (WasEscapePressed() && CanOpenPauseMenu())
                {
                    OpenPauseMenu();
                }
            }
        }

        #region API Pública de Pausa

        public bool CanOpenPauseMenu()
        {
            if (isTransitioning)
            {
                return false;
            }

            if (matchEndManager != null && matchEndManager.HasMatchEnded)
            {
                return false;
            }

            if (matchIntroManager != null && matchIntroManager.CurrentState != MatchFlowState.Fighting)
            {
                return false;
            }

            return true;
        }

        public void OpenPauseMenu()
        {
            if (isPaused || !CanOpenPauseMenu())
            {
                return;
            }

            if (deferredInputUnlockRoutine != null)
            {
                StopCoroutine(deferredInputUnlockRoutine);
                deferredInputUnlockRoutine = null;
            }

            ResolveSceneReferences();
            isPaused = true;
            GameSettings.SetGamePaused(true);

            HitstopController.CancelForPause();
            Time.timeScale = 0f;
            AudioListener.pause = true;

            if (playerInputHandler != null)
            {
                wasPlayerInputLockedBeforePause = playerInputHandler.IsInputLocked;
                playerInputHandler.SetInputLocked(true);
            }

            if (hudPauseButtonRoot != null)
            {
                hudPauseButtonRoot.SetActive(false);
            }

            if (dimOverlayRoot != null)
            {
                dimOverlayRoot.SetActive(true);
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
            }

            savedRootSelectedIndex = 0;
            OpenTab(PauseMenuTab.Root, initialSelection: 0);
            PlayPauseOpenSfx();
        }

        public void ResumeGame()
        {
            if (!isPaused || isTransitioning)
            {
                return;
            }

            PlayBackSfx();
            isPaused = false;
            GameSettings.SetGamePaused(false);

            if (dimOverlayRoot != null)
            {
                dimOverlayRoot.SetActive(false);
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (deferredInputUnlockRoutine != null)
            {
                StopCoroutine(deferredInputUnlockRoutine);
            }
            deferredInputUnlockRoutine = StartCoroutine(UnlockPlayerInputNextFrameRoutine());

            UpdateHudPauseButtonVisibility();
        }

        public void RestartCurrentStage()
        {
            if (isTransitioning)
            {
                return;
            }

            PlayConfirmSfx();
            StartSceneTransition(() =>
            {
                Scene active = SceneManager.GetActiveScene();
                SceneManager.LoadScene(active.buildIndex);
            });
        }

        public void ReturnToMainMenu()
        {
            if (isTransitioning)
            {
                return;
            }

            PlayConfirmSfx();
            StartSceneTransition(() =>
            {
                if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
                {
                    SceneManager.LoadScene(mainMenuSceneName);
                }
                else if (SceneManager.sceneCountInBuildSettings > 0)
                {
                    SceneManager.LoadScene(0);
                }
            });
        }

        #endregion

        #region Fluxo de Abas e Renderização

        private void OpenTab(PauseMenuTab tab, int initialSelection)
        {
            currentTab = tab;
            RebuildCurrentItems();
            selectedIndex = currentItems.Count > 0
                ? Mathf.Clamp(initialSelection, 0, currentItems.Count - 1)
                : 0;
            ResizeModalToFitItems(currentItems.Count);
            RefreshMenuView();
        }

        private void RebuildCurrentItems()
        {
            currentItems.Clear();

            if (currentTab == PauseMenuTab.Root)
            {
                currentItems.Add(new MenuItemEntry
                {
                    Label = "CONTINUAR",
                    OnActivate = _ => ResumeGame(),
                    IsAdjustableOption = false
                });
                currentItems.Add(new MenuItemEntry
                {
                    Label = "OPÇÕES",
                    OnActivate = _ =>
                    {
                        savedRootSelectedIndex = selectedIndex;
                        PlayConfirmSfx();
                        OpenTab(PauseMenuTab.Options, initialSelection: 0);
                    },
                    IsAdjustableOption = false
                });
                currentItems.Add(new MenuItemEntry
                {
                    Label = "REINICIAR",
                    OnActivate = _ => RestartCurrentStage(),
                    IsAdjustableOption = false
                });
                currentItems.Add(new MenuItemEntry
                {
                    Label = "VOLTAR AO MENU",
                    OnActivate = _ => ReturnToMainMenu(),
                    IsAdjustableOption = false
                });
            }
            else
            {
                for (int i = 0; i < GameSettings.SharedMenuOptions.Length; i++)
                {
                    GameOptionId optionId = GameSettings.SharedMenuOptions[i];
                    currentItems.Add(new MenuItemEntry
                    {
                        Label = GameSettings.GetOptionLabel(optionId),
                        GetValue = () => GameSettings.GetOptionValueText(optionId, includeBar: true),
                        OnActivate = delta =>
                        {
                            GameSettings.AdjustOption(optionId, delta);
                            PlayNavigateSfx();
                            RefreshMenuView();
                        },
                        IsAdjustableOption = true
                    });
                }

                currentItems.Add(new MenuItemEntry
                {
                    Label = "VOLTAR",
                    OnActivate = _ =>
                    {
                        PlayBackSfx();
                        OpenTab(PauseMenuTab.Root, initialSelection: savedRootSelectedIndex);
                    },
                    IsAdjustableOption = false
                });
            }
        }

        /// <summary>
        /// Calcula a altura exata do modal com base nas 3 zonas fixas (Cabeçalho + Lista + Rodapé),
        /// garantindo margem segura e impedindo qualquer sobreposição ou corte na borda inferior.
        /// </summary>
        private void ResizeModalToFitItems(int itemCount)
        {
            if (modalRect == null)
            {
                return;
            }

            int count = Mathf.Max(1, itemCount);
            float listContentHeight = count * RowHeight + Mathf.Max(0, count - 1) * RowSpacing;
            float totalHeight = HeaderZoneHeight + ListVerticalMargin + listContentHeight + ListVerticalMargin + FooterZoneHeight;
            totalHeight = Mathf.Clamp(totalHeight, 140f, ReferenceHeight - 48f);
            modalRect.sizeDelta = new Vector2(ModalWidth, totalHeight);
        }

        private void RefreshMenuView()
        {
            bool isOptions = currentTab == PauseMenuTab.Options;

            if (titleText != null)
            {
                titleText.text = isOptions ? "OPÇÕES" : "PAUSA";
            }

            if (footerHelpText != null)
            {
                footerHelpText.text = isOptions
                    ? "SETAS: AJUSTAR | ENTER: OK | ESC: VOLTAR"
                    : "SETAS: NAVEGAR | ENTER: OK | ESC: VOLTAR";
            }

            int labelFontSize = isOptions ? 10 : 11;

            for (int i = 0; i < rowViews.Length; i++)
            {
                MenuRowView row = rowViews[i];
                if (row == null || row.Root == null)
                {
                    continue;
                }

                bool hasItem = i < currentItems.Count;
                row.Root.SetActive(hasItem);
                if (!hasItem)
                {
                    continue;
                }

                MenuItemEntry item = currentItems[i];
                bool isSelected = i == selectedIndex;

                if (row.LabelText != null)
                {
                    row.LabelText.text = item.Label;
                    row.LabelText.fontSize = labelFontSize;
                    row.LabelText.color = isSelected ? AccentGoldColor : DefaultTextColor;
                }

                if (row.ValueText != null)
                {
                    bool hasValue = item.GetValue != null;
                    row.ValueText.gameObject.SetActive(hasValue);
                    if (hasValue)
                    {
                        row.ValueText.text = item.GetValue();
                        row.ValueText.color = isSelected ? AccentGoldColor : DefaultTextColor;
                    }
                }

                if (row.Background != null)
                {
                    row.Background.color = isSelected ? (Color)SelectedRowBgColor : (Color)UnselectedRowBgColor;
                }

                if (row.LeftAccent != null)
                {
                    row.LeftAccent.enabled = isSelected;
                }

                if (row.TopBorder != null)
                {
                    row.TopBorder.enabled = isSelected;
                }

                if (row.BottomBorder != null)
                {
                    row.BottomBorder.enabled = isSelected;
                }

                if (row.IconImage != null)
                {
                    if (runtimeDragonBallSprites != null && runtimeDragonBallSprites.Length > 0)
                    {
                        row.IconImage.sprite = runtimeDragonBallSprites[i % runtimeDragonBallSprites.Length];
                    }

                    row.IconImage.color = isSelected
                        ? Color.white
                        : new Color(0.75f, 0.78f, 0.85f, 0.35f);
                }

                if (row.IconRect != null && !isSelected)
                {
                    row.IconRect.anchoredPosition = new Vector2(CursorBaseX, 0f);
                }
            }
        }

        private void UpdateAnimatedCursor()
        {
            if (selectedIndex < 0 || selectedIndex >= rowViews.Length)
            {
                return;
            }

            MenuRowView row = rowViews[selectedIndex];
            if (row == null || row.IconRect == null)
            {
                return;
            }

            bool shifted = Mathf.FloorToInt(Time.unscaledTime / CursorStepHalfPeriod) % 2 == 1;
            row.IconRect.anchoredPosition = new Vector2(CursorBaseX + (shifted ? CursorStepOffsetX : 0f), 0f);
        }

        private void HandleSettingsChanged()
        {
            if (isPaused && currentTab == PauseMenuTab.Options)
            {
                RefreshMenuView();
            }
        }

        #endregion

        #region Entrada de Teclado e Mouse

        private void HandlePausedKeyboardInput()
        {
            ReadMenuKeys(
                out bool upPressed,
                out bool downPressed,
                out bool leftPressed,
                out bool rightPressed,
                out bool confirmPressed,
                out bool escPressed
            );

            if (escPressed)
            {
                if (currentTab == PauseMenuTab.Options)
                {
                    PlayBackSfx();
                    OpenTab(PauseMenuTab.Root, initialSelection: savedRootSelectedIndex);
                }
                else
                {
                    ResumeGame();
                }
                return;
            }

            int count = currentItems.Count;
            if (count == 0)
            {
                return;
            }

            if (upPressed)
            {
                selectedIndex = (selectedIndex - 1 + count) % count;
                PlayNavigateSfx();
                RefreshMenuView();
            }
            else if (downPressed)
            {
                selectedIndex = (selectedIndex + 1) % count;
                PlayNavigateSfx();
                RefreshMenuView();
            }
            else if (leftPressed && currentItems[selectedIndex].IsAdjustableOption)
            {
                currentItems[selectedIndex].OnActivate?.Invoke(-1);
            }
            else if (rightPressed && currentItems[selectedIndex].IsAdjustableOption)
            {
                currentItems[selectedIndex].OnActivate?.Invoke(1);
            }
            else if (confirmPressed)
            {
                currentItems[selectedIndex].OnActivate?.Invoke(1);
            }
        }

        private void OnRowPointerEnter(int rowIndex)
        {
            if (!isPaused || isTransitioning || rowIndex < 0 || rowIndex >= currentItems.Count)
            {
                return;
            }

            if (selectedIndex != rowIndex)
            {
                selectedIndex = rowIndex;
                PlayNavigateSfx();
                RefreshMenuView();
            }
        }

        private void OnRowPointerClick(int rowIndex, PointerEventData.InputButton button)
        {
            if (!isPaused || isTransitioning || rowIndex < 0 || rowIndex >= currentItems.Count)
            {
                return;
            }

            selectedIndex = rowIndex;
            int delta = button == PointerEventData.InputButton.Right ? -1 : 1;
            currentItems[rowIndex].OnActivate?.Invoke(delta);
        }

        private void OnHudPauseButtonHover(bool hovered)
        {
            if (hudPauseButtonBg != null)
            {
                hudPauseButtonBg.color = hovered ? (Color)HudBtnHoverBg : (Color)HudBtnNormalBg;
            }

            if (hudPauseButtonLabel != null)
            {
                hudPauseButtonLabel.color = hovered ? (Color)AccentGoldColor : (Color)DefaultTextColor;
            }

            if (hudPauseButtonIcon != null)
            {
                hudPauseButtonIcon.color = hovered ? (Color)AccentGoldColor : Color.white;
            }

            if (hovered)
            {
                PlayNavigateSfx();
            }
        }

        private void OnHudPauseButtonClick()
        {
            if (!isPaused && CanOpenPauseMenu())
            {
                OpenPauseMenu();
            }
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        private static void ReadMenuKeys(
            out bool upPressed,
            out bool downPressed,
            out bool leftPressed,
            out bool rightPressed,
            out bool confirmPressed,
            out bool escPressed)
        {
            upPressed = false;
            downPressed = false;
            leftPressed = false;
            rightPressed = false;
            confirmPressed = false;
            escPressed = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            upPressed = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
            downPressed = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            leftPressed = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
            rightPressed = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
            confirmPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            escPressed = kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            upPressed = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            downPressed = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            leftPressed = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            rightPressed = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            confirmPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            escPressed = Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        #endregion

        #region Transições e Restauração de Estado

        private void StartSceneTransition(Action onFadeCompleted)
        {
            if (sceneTransitionRoutine != null)
            {
                StopCoroutine(sceneTransitionRoutine);
            }
            sceneTransitionRoutine = StartCoroutine(StepFadeAndExecuteRoutine(onFadeCompleted));
        }

        private IEnumerator StepFadeAndExecuteRoutine(Action onFadeCompleted)
        {
            isTransitioning = true;

            if (fadeOverlayImage != null)
            {
                fadeOverlayImage.gameObject.SetActive(true);
                fadeOverlayImage.raycastTarget = true;

                float elapsed = 0f;
                while (elapsed < StepFadeDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float rawT = Mathf.Clamp01(elapsed / StepFadeDuration);
                    float steppedAlpha = Mathf.Floor(rawT * StepFadeSteps) / StepFadeSteps;
                    fadeOverlayImage.color = new Color(0f, 0f, 0f, steppedAlpha);
                    yield return null;
                }

                fadeOverlayImage.color = Color.black;
            }

            ForceRestoreUnpausedState();
            onFadeCompleted?.Invoke();
            sceneTransitionRoutine = null;
        }

        private IEnumerator UnlockPlayerInputNextFrameRoutine()
        {
            yield return null;

            if (!isPaused && playerInputHandler != null)
            {
                bool shouldStayLocked =
                    wasPlayerInputLockedBeforePause ||
                    (matchIntroManager != null && matchIntroManager.CurrentState != MatchFlowState.Fighting) ||
                    (matchEndManager != null && matchEndManager.HasMatchEnded);

                playerInputHandler.SetInputLocked(shouldStayLocked);
            }

            deferredInputUnlockRoutine = null;
        }

        private void ForceRestoreUnpausedState()
        {
            isPaused = false;
            GameSettings.SetGamePaused(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void UpdateHudPauseButtonVisibility()
        {
            if (hudPauseButtonRoot == null)
            {
                return;
            }

            bool shouldShow = !isPaused && !isTransitioning && CanOpenPauseMenu();
            if (hudPauseButtonRoot.activeSelf != shouldShow)
            {
                hudPauseButtonRoot.SetActive(shouldShow);
                if (shouldShow)
                {
                    if (hudPauseButtonBg != null) hudPauseButtonBg.color = HudBtnNormalBg;
                    if (hudPauseButtonLabel != null) hudPauseButtonLabel.color = DefaultTextColor;
                    if (hudPauseButtonIcon != null) hudPauseButtonIcon.color = Color.white;
                }
            }
        }

        private void ApplyInitialClosedState()
        {
            isPaused = false;
            isTransitioning = false;
            GameSettings.SetGamePaused(false);

            if (dimOverlayRoot != null)
            {
                dimOverlayRoot.SetActive(false);
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            if (fadeOverlayImage != null)
            {
                fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
                fadeOverlayImage.raycastTarget = false;
                fadeOverlayImage.gameObject.SetActive(false);
            }

            UpdateHudPauseButtonVisibility();
        }

        #endregion

        #region Construção da Interface em 3 Zonas Fixas (640x360)

        private void BuildPauseUI()
        {
            int uiLayer = LayerMask.NameToLayer("UI");

            GameObject canvasObj = new GameObject(
                "PauseMenuCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );
            if (uiLayer != -1) canvasObj.layer = uiLayer;

            pauseCanvas = canvasObj.GetComponent<Canvas>();
            pauseCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            pauseCanvas.pixelPerfect = true;
            pauseCanvas.sortingOrder = 200;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Botão discreto de Opções / Pausa na HUD (canto inferior direito)
            BuildHudPauseButton(canvasObj.transform, uiLayer);

            // 2. Overlay escurecido cobrindo 100% da tela
            dimOverlayRoot = new GameObject("PauseDimOverlay", typeof(RectTransform), typeof(Image));
            dimOverlayRoot.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) dimOverlayRoot.layer = uiLayer;
            StretchFullRect(dimOverlayRoot.GetComponent<RectTransform>());
            Image dimImg = dimOverlayRoot.GetComponent<Image>();
            dimImg.color = DimOverlayColor;
            dimImg.raycastTarget = true;

            // 3. Palco central 640x360 com Modal dividido em 3 zonas independentes
            GameObject stageObj = new GameObject("PauseStage_640x360", typeof(RectTransform));
            stageObj.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) stageObj.layer = uiLayer;
            RectTransform stageRt = stageObj.GetComponent<RectTransform>();
            stageRt.anchorMin = new Vector2(0.5f, 0.5f);
            stageRt.anchorMax = new Vector2(0.5f, 0.5f);
            stageRt.pivot = new Vector2(0.5f, 0.5f);
            stageRt.anchoredPosition = Vector2.zero;
            stageRt.sizeDelta = new Vector2(ReferenceWidth, ReferenceHeight);

            BuildThreeZoneModal(stageRt, uiLayer);

            // 4. Overlay preto de fade em 6 degraus (#fd) acima de tudo
            GameObject fadeObj = new GameObject("StepFadeOverlay", typeof(RectTransform), typeof(Image));
            fadeObj.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) fadeObj.layer = uiLayer;
            StretchFullRect(fadeObj.GetComponent<RectTransform>());
            fadeOverlayImage = fadeObj.GetComponent<Image>();
            fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlayImage.raycastTarget = false;
            fadeObj.SetActive(false);
        }

        private void BuildHudPauseButton(Transform parent, int uiLayer)
        {
            hudPauseButtonRoot = new GameObject("HUD_PauseButton", typeof(RectTransform), typeof(Image));
            hudPauseButtonRoot.transform.SetParent(parent, false);
            if (uiLayer != -1) hudPauseButtonRoot.layer = uiLayer;

            RectTransform rt = hudPauseButtonRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-10f, 8f);
            rt.sizeDelta = new Vector2(88f, 20f);

            hudPauseButtonBg = hudPauseButtonRoot.GetComponent<Image>();
            hudPauseButtonBg.color = HudBtnNormalBg;
            hudPauseButtonBg.raycastTarget = true;

            CreateEdgeImage(hudPauseButtonRoot.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f), AccentGoldColor, uiLayer);
            CreateEdgeImage(hudPauseButtonRoot.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f), AccentGoldColor, uiLayer);
            CreateEdgeImage(hudPauseButtonRoot.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f), AccentGoldColor, uiLayer);
            CreateEdgeImage(hudPauseButtonRoot.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f), AccentGoldColor, uiLayer);

            hudPauseIconSprite = CreatePixelPauseIconSprite();
            GameObject iconObj = new GameObject("PauseIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(hudPauseButtonRoot.transform, false);
            if (uiLayer != -1) iconObj.layer = uiLayer;
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(6f, 0f);
            iconRt.sizeDelta = new Vector2(10f, 10f);
            hudPauseButtonIcon = iconObj.GetComponent<Image>();
            hudPauseButtonIcon.sprite = hudPauseIconSprite;
            hudPauseButtonIcon.preserveAspect = true;
            hudPauseButtonIcon.raycastTarget = false;

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblObj.transform.SetParent(hudPauseButtonRoot.transform, false);
            if (uiLayer != -1) lblObj.layer = uiLayer;
            RectTransform lblRt = lblObj.GetComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(19f, 0f);
            lblRt.offsetMax = new Vector2(-4f, 0f);

            hudPauseButtonLabel = lblObj.GetComponent<Text>();
            hudPauseButtonLabel.text = "PAUSA";
            hudPauseButtonLabel.font = pixelFont;
            hudPauseButtonLabel.fontSize = 7;
            hudPauseButtonLabel.alignment = TextAnchor.MiddleLeft;
            hudPauseButtonLabel.color = DefaultTextColor;
            hudPauseButtonLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            hudPauseButtonLabel.verticalOverflow = VerticalWrapMode.Overflow;
            hudPauseButtonLabel.raycastTarget = false;
            ApplyPixelTextOutline(lblObj);

            GameObject escObj = new GameObject("EscTag", typeof(RectTransform), typeof(Text));
            escObj.transform.SetParent(hudPauseButtonRoot.transform, false);
            if (uiLayer != -1) escObj.layer = uiLayer;
            RectTransform escRt = escObj.GetComponent<RectTransform>();
            escRt.anchorMin = new Vector2(1f, 0f);
            escRt.anchorMax = new Vector2(1f, 1f);
            escRt.pivot = new Vector2(1f, 0.5f);
            escRt.anchoredPosition = new Vector2(-5f, 0f);
            escRt.sizeDelta = new Vector2(26f, 0f);

            Text escTxt = escObj.GetComponent<Text>();
            escTxt.text = "ESC";
            escTxt.font = pixelFont;
            escTxt.fontSize = 6;
            escTxt.alignment = TextAnchor.MiddleRight;
            escTxt.color = new Color32(255, 214, 0, 215);
            escTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            escTxt.verticalOverflow = VerticalWrapMode.Overflow;
            escTxt.raycastTarget = false;
            ApplyPixelTextOutline(escObj);

            HudButtonInteraction interact = hudPauseButtonRoot.AddComponent<HudButtonInteraction>();
            interact.owner = this;
        }

        private void BuildThreeZoneModal(RectTransform stageRt, int uiLayer)
        {
            modalRoot = new GameObject("PauseModalPanel", typeof(RectTransform), typeof(Image));
            modalRoot.transform.SetParent(stageRt, false);
            if (uiLayer != -1) modalRoot.layer = uiLayer;

            modalRect = modalRoot.GetComponent<RectTransform>();
            modalRect.anchorMin = new Vector2(0.5f, 0.5f);
            modalRect.anchorMax = new Vector2(0.5f, 0.5f);
            modalRect.pivot = new Vector2(0.5f, 0.5f);
            modalRect.anchoredPosition = Vector2.zero;
            modalRect.sizeDelta = new Vector2(ModalWidth, 214f);

            Image modalBg = modalRoot.GetComponent<Image>();
            modalBg.color = ModalBgColor;
            modalBg.raycastTarget = true;

            // === ZONA 1: CABEÇALHO (Topo fixo — nunca colide com a lista) ===
            GameObject headerZone = new GameObject("HeaderZone", typeof(RectTransform));
            headerZone.transform.SetParent(modalRoot.transform, false);
            if (uiLayer != -1) headerZone.layer = uiLayer;
            RectTransform headerRt = headerZone.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, HeaderZoneHeight);

            GameObject titleObj = new GameObject("ModalTitle", typeof(RectTransform), typeof(Text));
            titleObj.transform.SetParent(headerZone.transform, false);
            if (uiLayer != -1) titleObj.layer = uiLayer;
            RectTransform titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(16f, 3f);
            titleRt.offsetMax = new Vector2(-16f, -3f);

            titleText = titleObj.GetComponent<Text>();
            titleText.text = "PAUSA";
            titleText.font = pixelFont;
            titleText.fontSize = 10;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = AccentGoldColor;
            titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            titleText.verticalOverflow = VerticalWrapMode.Overflow;
            titleText.raycastTarget = false;
            ApplyPixelTextOutline(titleObj);

            CreateEdgeImage(
                headerZone.transform, "HeaderDivider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(-28f, 1f), DividerColor, uiLayer
            );

            // === ZONA 2: ÁREA DA LISTA (Centro isolado com RectMask2D — nunca invade topo/rodapé) ===
            GameObject listZone = new GameObject("ListZone", typeof(RectTransform), typeof(RectMask2D));
            listZone.transform.SetParent(modalRoot.transform, false);
            if (uiLayer != -1) listZone.layer = uiLayer;
            RectTransform listZoneRt = listZone.GetComponent<RectTransform>();
            listZoneRt.anchorMin = Vector2.zero;
            listZoneRt.anchorMax = Vector2.one;
            listZoneRt.offsetMin = new Vector2(ListHorizontalPadding, FooterZoneHeight + ListVerticalMargin);
            listZoneRt.offsetMax = new Vector2(-ListHorizontalPadding, -(HeaderZoneHeight + ListVerticalMargin));

            GameObject listContent = new GameObject("MenuListContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listContent.transform.SetParent(listZone.transform, false);
            if (uiLayer != -1) listContent.layer = uiLayer;
            RectTransform listContentRt = listContent.GetComponent<RectTransform>();
            StretchFullRect(listContentRt);

            VerticalLayoutGroup vlg = listContent.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = RowSpacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true; // Garante que LayoutElement.preferredHeight (28px) seja rigorosamente respeitado!
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            for (int i = 0; i < MaxMenuRows; i++)
            {
                rowViews[i] = CreateMenuRow(listContent.transform, i, uiLayer);
            }

            // === ZONA 3: RODAPÉ (Base fixa separada por divisória sutil) ===
            GameObject footerZone = new GameObject("FooterZone", typeof(RectTransform), typeof(Image));
            footerZone.transform.SetParent(modalRoot.transform, false);
            if (uiLayer != -1) footerZone.layer = uiLayer;
            RectTransform footerRt = footerZone.GetComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.anchoredPosition = Vector2.zero;
            footerRt.sizeDelta = new Vector2(0f, FooterZoneHeight);

            Image footerBg = footerZone.GetComponent<Image>();
            footerBg.color = FooterBgColor;
            footerBg.raycastTarget = false;

            CreateEdgeImage(
                footerZone.transform, "FooterDivider",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(-28f, 1f), DividerColor, uiLayer
            );

            GameObject footerTxtObj = new GameObject("FooterHelp", typeof(RectTransform), typeof(Text));
            footerTxtObj.transform.SetParent(footerZone.transform, false);
            if (uiLayer != -1) footerTxtObj.layer = uiLayer;
            RectTransform footerTxtRt = footerTxtObj.GetComponent<RectTransform>();
            footerTxtRt.anchorMin = Vector2.zero;
            footerTxtRt.anchorMax = Vector2.one;
            footerTxtRt.offsetMin = new Vector2(10f, 2f);
            footerTxtRt.offsetMax = new Vector2(-10f, -2f);

            footerHelpText = footerTxtObj.GetComponent<Text>();
            footerHelpText.text = "SETAS: NAVEGAR | ENTER: OK | ESC: VOLTAR";
            footerHelpText.font = pixelFont;
            footerHelpText.fontSize = 7;
            footerHelpText.alignment = TextAnchor.MiddleCenter;
            footerHelpText.color = FooterTextColor;
            footerHelpText.horizontalOverflow = HorizontalWrapMode.Overflow;
            footerHelpText.verticalOverflow = VerticalWrapMode.Overflow;
            footerHelpText.raycastTarget = false;
            ApplyPixelTextOutline(footerTxtObj);

            // Borda externa amarela 2px solid #ffd600 por cima das zonas
            CreateEdgeImage(modalRoot.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2f, 0f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(2f, 0f), AccentGoldColor, uiLayer);
        }

        private MenuRowView CreateMenuRow(Transform parent, int index, int uiLayer)
        {
            GameObject rowObj = new GameObject($"PauseMenuRow_{index}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowObj.transform.SetParent(parent, false);
            if (uiLayer != -1) rowObj.layer = uiLayer;

            RectTransform rowRt = rowObj.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, RowHeight);

            LayoutElement layout = rowObj.GetComponent<LayoutElement>();
            layout.minHeight = RowHeight;
            layout.preferredHeight = RowHeight;
            layout.flexibleHeight = 0f;

            Image bg = rowObj.GetComponent<Image>();
            bg.color = UnselectedRowBgColor;
            bg.raycastTarget = true;

            Image leftAccent = CreateEdgeImage(
                rowObj.transform, "LeftAccent",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(2f, 0f), AccentGoldColor, uiLayer
            );
            leftAccent.enabled = false;

            Image topBorder = CreateEdgeImage(
                rowObj.transform, "TopBorder",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), SelectedRowBorderColor, uiLayer
            );
            topBorder.enabled = false;

            Image bottomBorder = CreateEdgeImage(
                rowObj.transform, "BottomBorder",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1f), SelectedRowBorderColor, uiLayer
            );
            bottomBorder.enabled = false;

            // Cursor pixel art Esfera do Dragão
            GameObject iconObj = new GameObject("CursorIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(rowObj.transform, false);
            if (uiLayer != -1) iconObj.layer = uiLayer;
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(CursorBaseX, 0f);
            iconRt.sizeDelta = new Vector2(CursorIconSize, CursorIconSize);

            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // Label do item à esquerda
            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObj.transform.SetParent(rowObj.transform, false);
            if (uiLayer != -1) labelObj.layer = uiLayer;
            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(36f, 0f);
            labelRt.offsetMax = new Vector2(-10f, 0f);

            Text labelText = labelObj.GetComponent<Text>();
            labelText.font = pixelFont;
            labelText.fontSize = 11;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = DefaultTextColor;
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
            labelText.raycastTarget = false;
            ApplyPixelTextOutline(labelObj);

            // Valor da opção alinhado à direita (margin-right: 8px; font-size: 8px)
            GameObject valueObj = new GameObject("Value", typeof(RectTransform), typeof(Text));
            valueObj.transform.SetParent(rowObj.transform, false);
            if (uiLayer != -1) valueObj.layer = uiLayer;
            RectTransform valueRt = valueObj.GetComponent<RectTransform>();
            valueRt.anchorMin = new Vector2(1f, 0f);
            valueRt.anchorMax = new Vector2(1f, 1f);
            valueRt.pivot = new Vector2(1f, 0.5f);
            valueRt.anchoredPosition = new Vector2(-8f, 0f);
            valueRt.sizeDelta = new Vector2(170f, 0f);

            Text valueText = valueObj.GetComponent<Text>();
            valueText.font = pixelFont;
            valueText.fontSize = 8;
            valueText.alignment = TextAnchor.MiddleRight;
            valueText.color = DefaultTextColor;
            valueText.horizontalOverflow = HorizontalWrapMode.Overflow;
            valueText.verticalOverflow = VerticalWrapMode.Overflow;
            valueText.raycastTarget = false;
            ApplyPixelTextOutline(valueObj);
            valueObj.SetActive(false);

            PauseRowInteraction interact = rowObj.AddComponent<PauseRowInteraction>();
            interact.owner = this;
            interact.rowIndex = index;

            return new MenuRowView
            {
                Root = rowObj,
                RootRect = rowRt,
                Background = bg,
                LeftAccent = leftAccent,
                TopBorder = topBorder,
                BottomBorder = bottomBorder,
                IconImage = iconImg,
                IconRect = iconRt,
                LabelText = labelText,
                ValueText = valueText
            };
        }

        private static Image CreateEdgeImage(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color color,
            int uiLayer)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            if (uiLayer != -1) obj.layer = uiLayer;
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = obj.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void StretchFullRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplyPixelTextOutline(GameObject textObj)
        {
            Outline outline = textObj.GetComponent<Outline>() ?? textObj.AddComponent<Outline>();
            outline.effectColor = PixelOutlineColor;
            outline.effectDistance = new Vector2(1f, -1f);

            Shadow shadow = textObj.GetComponent<Shadow>() ?? textObj.AddComponent<Shadow>();
            shadow.effectColor = PixelOutlineColor;
            shadow.effectDistance = new Vector2(0f, -2f);
        }

        #endregion

        #region Sprites Pixel Art (Point Filter), Fonte e Áudio

        private void BuildProceduralDragonBalls()
        {
            if (customDragonBallSprites != null && customDragonBallSprites.Length > 0)
            {
                bool anyAssigned = false;
                for (int i = 0; i < customDragonBallSprites.Length; i++)
                {
                    if (customDragonBallSprites[i] != null)
                    {
                        anyAssigned = true;
                        break;
                    }
                }

                if (anyAssigned)
                {
                    runtimeDragonBallSprites = customDragonBallSprites;
                    return;
                }
            }

            runtimeDragonBallSprites = new Sprite[MaxMenuRows];
            for (int i = 0; i < MaxMenuRows; i++)
            {
                runtimeDragonBallSprites[i] = CreatePixelDragonBallSprite(starCount: i + 1);
            }
        }

        private Sprite CreatePixelDragonBallSprite(int starCount)
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outline = new Color32(62, 18, 0, 255);
            Color32 darkOrange = new Color32(226, 114, 0, 255);
            Color32 midOrange = new Color32(255, 162, 14, 255);
            Color32 brightYellow = new Color32(255, 218, 56, 255);
            Color32 specHighlight = new Color32(255, 252, 214, 255);
            Color32 starRed = new Color32(198, 22, 18, 255);

            float cx = 7.5f;
            float cy = 7.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist > 7.35f)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (dist > 6.15f)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else
                    {
                        float light = (-dx * 0.65f + dy * 0.75f) / 6.2f;
                        if (dist > 5.0f && dx > 1f && dy < -1f)
                        {
                            tex.SetPixel(x, y, brightYellow);
                        }
                        else if (light > 0.35f)
                        {
                            tex.SetPixel(x, y, brightYellow);
                        }
                        else if (light > -0.25f)
                        {
                            tex.SetPixel(x, y, midOrange);
                        }
                        else
                        {
                            tex.SetPixel(x, y, darkOrange);
                        }
                    }
                }
            }

            tex.SetPixel(4, 11, specHighlight);
            tex.SetPixel(5, 11, specHighlight);
            tex.SetPixel(4, 10, specHighlight);

            Vector2Int[] starCenters;
            switch (starCount)
            {
                case 1:
                    starCenters = new[] { new Vector2Int(8, 7) };
                    break;
                case 2:
                    starCenters = new[] { new Vector2Int(6, 9), new Vector2Int(10, 6) };
                    break;
                case 3:
                    starCenters = new[] { new Vector2Int(8, 10), new Vector2Int(5, 6), new Vector2Int(10, 6) };
                    break;
                default:
                    starCenters = new[] { new Vector2Int(6, 10), new Vector2Int(10, 9), new Vector2Int(6, 5), new Vector2Int(10, 5) };
                    break;
            }

            for (int i = 0; i < starCenters.Length; i++)
            {
                Vector2Int c = starCenters[i];
                tex.SetPixel(c.x, c.y, starRed);
                tex.SetPixel(c.x - 1, c.y, starRed);
                tex.SetPixel(c.x + 1, c.y, starRed);
                tex.SetPixel(c.x, c.y - 1, starRed);
                tex.SetPixel(c.x, c.y + 1, starRed);
            }

            tex.Apply();
            generatedTextures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }

        private Sprite CreatePixelPauseIconSprite()
        {
            const int size = 10;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 fill = AccentGoldColor;
            Color32 border = PixelOutlineColor;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inBar1 = x >= 1 && x <= 3 && y >= 1 && y <= 8;
                    bool inBar2 = x >= 6 && x <= 8 && y >= 1 && y <= 8;
                    bool inBorder1 = x >= 0 && x <= 4 && y >= 0 && y <= 9;
                    bool inBorder2 = x >= 5 && x <= 9 && y >= 0 && y <= 9;

                    if (inBar1 || inBar2)
                    {
                        tex.SetPixel(x, y, fill);
                    }
                    else if (inBorder1 || inBorder2)
                    {
                        tex.SetPixel(x, y, border);
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            tex.Apply();
            generatedTextures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 10f);
        }

        private void ResolvePixelFont()
        {
            if (pixelFont == null)
            {
                pixelFont = Resources.Load<Font>("Fonts/PressStart2P-Regular");
            }

            if (pixelFont == null)
            {
                Font[] loadedFonts = Resources.FindObjectsOfTypeAll<Font>();
                for (int i = 0; i < loadedFonts.Length; i++)
                {
                    if (loadedFonts[i] != null &&
                        loadedFonts[i].name.IndexOf("PressStart2P", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        pixelFont = loadedFonts[i];
                        break;
                    }
                }
            }

            if (pixelFont == null)
            {
                pixelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (pixelFont != null && pixelFont.material != null && pixelFont.material.mainTexture != null)
            {
                pixelFont.material.mainTexture.filterMode = FilterMode.Point;
            }
        }

        private void SetupLocalAudio()
        {
            localSfxSource = GetComponent<AudioSource>();
            if (localSfxSource == null)
            {
                localSfxSource = gameObject.AddComponent<AudioSource>();
            }

            localSfxSource.playOnAwake = false;
            localSfxSource.loop = false;
            localSfxSource.spatialBlend = 0f;
            localSfxSource.ignoreListenerPause = true;

            proceduralNavClip = CreateRetroBeepClip("PauseNavBeep", 660f, 880f, 0.045f, 0.16f);
            proceduralConfirmClip = CreateRetroBeepClip("PauseConfirmBeep", 523.25f, 1046.5f, 0.085f, 0.20f);
            proceduralBackClip = CreateRetroBeepClip("PauseBackBeep", 520f, 330f, 0.075f, 0.18f);
        }

        private void PlayNavigateSfx() => PlayMenuSfx(GlobalSfxType.MenuNavigate, navigateSfxClip, proceduralNavClip);
        private void PlayConfirmSfx() => PlayMenuSfx(GlobalSfxType.MenuConfirm, confirmSfxClip, proceduralConfirmClip);
        private void PlayBackSfx() => PlayMenuSfx(GlobalSfxType.MenuCancel, backSfxClip, proceduralBackClip);
        private void PlayPauseOpenSfx() => PlayMenuSfx(GlobalSfxType.Pause, pauseSfxClip, proceduralConfirmClip);

        private void PlayMenuSfx(GlobalSfxType sfxType, AudioClip overrideClip, AudioClip proceduralFallback)
        {
            if (overrideClip != null)
            {
                if (SoundManager.HasInstance) SoundManager.Instance.PlayGlobalSfx(overrideClip);
                else PlayLocalFallbackClip(overrideClip);
                return;
            }

            if (SoundManager.HasInstance && SoundManager.Instance.HasGlobalSfxClip(sfxType))
            {
                SoundManager.Instance.PlayGlobalSfx(sfxType);
                return;
            }

            if (proceduralFallback != null)
            {
                if (SoundManager.HasInstance) SoundManager.Instance.PlayGlobalSfx(proceduralFallback);
                else PlayLocalFallbackClip(proceduralFallback);
            }
        }

        private void PlayLocalFallbackClip(AudioClip clip)
        {
            if (clip == null || localSfxSource == null) return;
            float vol = GameSettings.MasterVolume * GameSettings.SfxVolume;
            if (vol <= 0.001f) return;
            localSfxSource.PlayOneShot(clip, vol);
        }

        private static AudioClip CreateRetroBeepClip(string name, float startFreq, float endFreq, float duration, float amplitude)
        {
            const int sampleRate = 22050;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            float[] samples = new float[sampleCount];

            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float square = Mathf.Sin(phase) >= 0f ? 1f : -1f;
                samples[i] = square * amplitude * (1f - t);
            }

            AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void ResolveSceneReferences()
        {
            if (matchIntroManager == null)
            {
                matchIntroManager = FindFirstObjectByType<MatchIntroManager>();
            }

            if (matchEndManager == null)
            {
                matchEndManager = FindFirstObjectByType<MatchEndManager>();
            }

            if (playerInputHandler == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    playerInputHandler = playerObj.GetComponent<PlayerInputHandler>();
                }
                if (playerInputHandler == null)
                {
                    playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();
                }
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            GameObject esObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        #endregion

        #region Handlers de Mouse (Hover / Clique)

        private sealed class PauseRowInteraction : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
        {
            public PauseMenuController owner;
            public int rowIndex;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (owner != null) owner.OnRowPointerEnter(rowIndex);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (owner != null) owner.OnRowPointerClick(rowIndex, eventData.button);
            }
        }

        private sealed class HudButtonInteraction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public PauseMenuController owner;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (owner != null) owner.OnHudPauseButtonHover(true);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (owner != null) owner.OnHudPauseButtonHover(false);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (owner != null && eventData.button == PointerEventData.InputButton.Left)
                {
                    owner.OnHudPauseButtonClick();
                }
            }
        }

        #endregion
    }
}
