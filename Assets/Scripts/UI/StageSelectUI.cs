using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using DragonBall.Core;

namespace DragonBall.UI
{
    /// <summary>
    /// Tela de Seleção de Fases do projeto Dragon Ball - Saga Freeza.
    /// Layout estruturado em 3 zonas fixas e independentes (Cabeçalho, Lista com RectMask2D e Rodapé)
    /// em Canvas 640x360 pixel-perfect sobre o cenário animado de Namekusei.
    /// </summary>
    [DisallowMultipleComponent]
    public class StageSelectUI : MonoBehaviour
    {
        [Serializable]
        public class FaseMenuConfig
        {
            public string nome;
            public string subtitulo;
            public string sceneName;
            public bool ativa = true;
        }

        [Header("Fases do Menu (Build Settings)")]
        [Tooltip("Quando marcado, carrega automaticamente a ordem oficial do StageCatalog (Guldo até Freeza).")]
        [SerializeField] private bool usarCatalogoPadrao = true;
        [SerializeField] private List<FaseMenuConfig> fasesConfiguradas = new List<FaseMenuConfig>
        {
            new FaseMenuConfig { nome = "FASE 1", subtitulo = "GULDO", sceneName = "Fase1", ativa = true },
            new FaseMenuConfig { nome = "FASE 2", subtitulo = "RECOOME", sceneName = "Fase2", ativa = true },
            new FaseMenuConfig { nome = "FASE 3", subtitulo = "JEICE", sceneName = "Fase3", ativa = true },
            new FaseMenuConfig { nome = "FASE 4", subtitulo = "BURTER", sceneName = "Fase4", ativa = true },
            new FaseMenuConfig { nome = "FASE 5", subtitulo = "CAPITÃO GINYU", sceneName = "Fase5", ativa = true },
            new FaseMenuConfig { nome = "FASE FINAL", subtitulo = "FREEZA", sceneName = "Fase Final", ativa = true }
        };

        // Paleta oficial (INTERFACE DO PROJETO.html) com alto contraste de leitura
        private static readonly Color32 BackdropScrimColor = new Color32(4, 14, 28, 128);
        private static readonly Color32 ModalBgColor = new Color32(5, 16, 46, 246);
        private static readonly Color32 FooterBgColor = new Color32(4, 12, 36, 190);
        private static readonly Color32 AccentGoldColor = new Color32(255, 214, 0, 255);
        private static readonly Color32 DefaultTextColor = new Color32(204, 218, 238, 255);
        private static readonly Color32 InactiveTextColor = new Color32(138, 154, 181, 255);
        private static readonly Color32 FooterTextColor = new Color32(232, 240, 250, 220);
        private static readonly Color32 PixelOutlineColor = new Color32(10, 22, 70, 255);
        private static readonly Color32 SelectedRowBgColor = new Color32(14, 42, 102, 224);
        private static readonly Color32 UnselectedRowBgColor = new Color32(6, 18, 50, 90);
        private static readonly Color32 LockedRowBgColor = new Color32(5, 14, 38, 80);
        private static readonly Color32 SelectedRowBorderColor = new Color32(255, 214, 0, 140);
        private static readonly Color32 DividerColor = new Color32(255, 214, 0, 115);

        private const float ReferenceWidth = 640f;
        private const float ReferenceHeight = 360f;

        private const float ModalWidth = 404f;
        private const float MaxModalHeight = 296f;
        private const float HeaderZoneHeight = 36f;
        private const float FooterZoneHeight = 28f;
        private const float ListVerticalMargin = 10f;
        private const float ListHorizontalPadding = 16f;
        private const float RowHeight = 28f;
        private const float RowSpacing = 6f;
        private const float CursorIconSize = 20f;
        private const float CursorBaseX = 8f;
        private const float CursorStepOffsetX = 2f;
        private const float CursorStepHalfPeriod = 0.25f;
        private const float InactiveRowOpacity = 0.45f;
        private const float StepFadeDuration = 0.6f;
        private const int StepFadeSteps = 6;

        private struct SelectableEntry
        {
            public string Label;
            public string RightSubtitle;
            public bool IsActive;
            public Action OnConfirm;
        }

        private class StageRowView
        {
            public GameObject Root;
            public RectTransform RootRect;
            public CanvasGroup CanvasGroup;
            public Image Background;
            public Image LeftAccent;
            public Image TopBorder;
            public Image BottomBorder;
            public Image IconImage;
            public RectTransform IconRect;
            public Text LabelText;
            public Text SubtitleText;
        }

        private readonly List<StageDefinition> stages = new List<StageDefinition>();
        private readonly List<SelectableEntry> entries = new List<SelectableEntry>();
        private readonly List<StageRowView> rowViews = new List<StageRowView>();
        private readonly List<Texture2D> generatedTextures = new List<Texture2D>();

        private Font pixelFont;
        private AudioClip navClip;
        private AudioClip confirmClip;
        private AudioClip backClip;
        private AudioSource localSfxSource;
        private AudioClip proceduralNavClip;
        private AudioClip proceduralConfirmClip;
        private AudioClip proceduralBackClip;

        private Sprite[] activeDragonBallSprites;
        private Sprite lockedStageIconSprite;
        private Texture2D notAllowedCursorTexture;

        private Canvas stageCanvas;
        private GameObject backdropScrimRoot;
        private GameObject modalRoot;
        private RectTransform modalRect;
        private RectTransform listContentRt;
        private ScrollRect listScrollRect;
        private Image fadeOverlayImage;

        private Action onCloseCallback;
        private bool isInitialized;
        private bool isOpen;
        private bool isTransitioning;
        private bool isShowingNotAllowedCursor;
        private int selectedIndex;
        private int openedFrame = -10;
        private Coroutine startStageRoutine;

        public bool IsOpen => isOpen;
        public bool IsTransitioning => isTransitioning;
        public IReadOnlyList<StageDefinition> Stages => stages;

        public void Initialize(
            List<StageDefinition> stageDefinitions,
            Font font,
            AudioClip navigateSfx,
            AudioClip confirmSfx,
            AudioClip backSfx,
            Action onClose)
        {
            stages.Clear();
            if (usarCatalogoPadrao || stageDefinitions == null || stageDefinitions.Count == 0)
            {
                Action onStart1 = (stageDefinitions != null && stageDefinitions.Count > 0) ? stageDefinitions[0]?.onStart : null;
                stages.AddRange(StageCatalog.CreateDefaultStages(null, onStart1));
            }
            else
            {
                stages.AddRange(stageDefinitions);
            }

            pixelFont = ResolveFont(font);
            navClip = navigateSfx;
            confirmClip = confirmSfx;
            backClip = backSfx;
            onCloseCallback = onClose;

            if (!isInitialized)
            {
                SetupLocalAudio();
                BuildPixelArtAssets();
                BuildCanvasAndModal();
                isInitialized = true;
            }

            RebuildEntriesAndRows();
            HideImmediate();
        }

        public void SetStages(List<StageDefinition> stageDefinitions)
        {
            stages.Clear();
            if (usarCatalogoPadrao || stageDefinitions == null || stageDefinitions.Count == 0)
            {
                stages.AddRange(StageCatalog.CreateDefaultStages());
            }
            else
            {
                stages.AddRange(stageDefinitions);
            }

            if (isInitialized)
            {
                RebuildEntriesAndRows();
                if (isOpen)
                {
                    selectedIndex = FindFirstActiveIndex();
                    RefreshRowsVisual();
                }
            }
        }

        public void Open()
        {
            if (!isInitialized || isTransitioning)
            {
                return;
            }

            isOpen = true;
            openedFrame = Time.frameCount;
            selectedIndex = FindFirstActiveIndex();

            if (backdropScrimRoot != null)
            {
                backdropScrimRoot.SetActive(true);
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
            }

            if (listScrollRect != null)
            {
                listScrollRect.verticalNormalizedPosition = 1f;
            }

            RefreshRowsVisual();
            PlayConfirmSfx();
        }

        public void Close(bool playBackSfx = true)
        {
            if (!isOpen || isTransitioning)
            {
                return;
            }

            isOpen = false;
            ResetCursorIfNeeded();

            if (backdropScrimRoot != null)
            {
                backdropScrimRoot.SetActive(false);
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            if (playBackSfx)
            {
                PlayBackSfx();
            }

            onCloseCallback?.Invoke();
        }

        private void Update()
        {
            if (!isOpen || isTransitioning)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            UpdateAnimatedCursor();

            if (Time.frameCount <= openedFrame + 1)
            {
                return;
            }

            HandleKeyboardInput();
        }

        private void OnDisable()
        {
            ResetCursorIfNeeded();
        }

        private void OnDestroy()
        {
            ResetCursorIfNeeded();

            if (stageCanvas != null)
            {
                Destroy(stageCanvas.gameObject);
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

        #region Construção Dinâmica da Lista de Fases

        private void RebuildEntriesAndRows()
        {
            entries.Clear();

            if (!usarCatalogoPadrao && fasesConfiguradas != null && fasesConfiguradas.Count > 0)
            {
                for (int i = 0; i < fasesConfiguradas.Count; i++)
                {
                    FaseMenuConfig fase = fasesConfiguradas[i];
                    if (fase == null)
                    {
                        continue;
                    }

                    string subtitle = !string.IsNullOrEmpty(fase.subtitulo)
                        ? fase.subtitulo
                        : (fase.ativa ? string.Empty : "EM BREVE");

                    FaseMenuConfig capturedFase = fase;
                    int fallbackBuildIndex = i + 1;
                    entries.Add(new SelectableEntry
                    {
                        Label = string.IsNullOrEmpty(fase.nome) ? $"FASE {i + 1}" : fase.nome,
                        RightSubtitle = subtitle,
                        IsActive = fase.ativa,
                        OnConfirm = () => StartConfiguredStage(capturedFase, fallbackBuildIndex)
                    });
                }
            }
            else
            {
                List<StageDefinition> sourceStages = stages.Count > 0
                    ? stages
                    : StageCatalog.CreateDefaultStages();

                for (int i = 0; i < sourceStages.Count; i++)
                {
                    StageDefinition stage = sourceStages[i];
                    if (stage == null)
                    {
                        continue;
                    }

                    string subtitle = !string.IsNullOrEmpty(stage.subtitulo)
                        ? stage.subtitulo
                        : (stage.ativa ? string.Empty : "EM BREVE");

                    StageDefinition capturedStage = stage;
                    entries.Add(new SelectableEntry
                    {
                        Label = string.IsNullOrEmpty(stage.nome) ? $"FASE {i + 1}" : stage.nome,
                        RightSubtitle = subtitle,
                        IsActive = stage.ativa,
                        OnConfirm = () => StartStage(capturedStage)
                    });
                }
            }

            entries.Add(new SelectableEntry
            {
                Label = "VOLTAR",
                RightSubtitle = string.Empty,
                IsActive = true,
                OnConfirm = () => Close(playBackSfx: true)
            });

            RebuildRowObjects();
        }

        private void RebuildRowObjects()
        {
            if (listContentRt == null || modalRoot == null)
            {
                return;
            }

            for (int i = 0; i < rowViews.Count; i++)
            {
                if (rowViews[i] != null && rowViews[i].Root != null)
                {
                    Destroy(rowViews[i].Root);
                }
            }
            rowViews.Clear();

            int uiLayer = modalRoot.layer;
            for (int i = 0; i < entries.Count; i++)
            {
                rowViews.Add(CreateRowView(listContentRt, i, uiLayer));
            }

            float contentHeight = entries.Count * RowHeight + Mathf.Max(0, entries.Count - 1) * RowSpacing;
            float idealModalHeight = HeaderZoneHeight + ListVerticalMargin + contentHeight + ListVerticalMargin + FooterZoneHeight;
            float clampedModalHeight = Mathf.Clamp(idealModalHeight, 140f, MaxModalHeight);

            if (modalRect != null)
            {
                modalRect.sizeDelta = new Vector2(ModalWidth, clampedModalHeight);
            }

            listContentRt.sizeDelta = new Vector2(0f, contentHeight);

            if (listScrollRect != null)
            {
                float visibleListHeight = clampedModalHeight - HeaderZoneHeight - FooterZoneHeight - (ListVerticalMargin * 2f);
                bool needsScroll = contentHeight > visibleListHeight + 1f;
                listScrollRect.vertical = needsScroll;
                listScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void RefreshRowsVisual()
        {
            for (int i = 0; i < rowViews.Count && i < entries.Count; i++)
            {
                StageRowView row = rowViews[i];
                SelectableEntry entry = entries[i];
                bool isSelected = entry.IsActive && i == selectedIndex;

                if (row.CanvasGroup != null)
                {
                    row.CanvasGroup.alpha = entry.IsActive ? 1f : InactiveRowOpacity;
                }

                if (row.LabelText != null)
                {
                    row.LabelText.text = entry.Label;
                    row.LabelText.color = !entry.IsActive
                        ? InactiveTextColor
                        : (isSelected ? AccentGoldColor : DefaultTextColor);
                }

                if (row.SubtitleText != null)
                {
                    bool hasSub = !string.IsNullOrEmpty(entry.RightSubtitle);
                    row.SubtitleText.gameObject.SetActive(hasSub);
                    if (hasSub)
                    {
                        row.SubtitleText.text = entry.RightSubtitle;
                        row.SubtitleText.color = !entry.IsActive
                            ? InactiveTextColor
                            : (isSelected ? AccentGoldColor : DefaultTextColor);
                    }
                }

                if (row.Background != null)
                {
                    if (!entry.IsActive)
                    {
                        row.Background.color = LockedRowBgColor;
                    }
                    else
                    {
                        row.Background.color = isSelected ? (Color)SelectedRowBgColor : (Color)UnselectedRowBgColor;
                    }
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
                    if (!entry.IsActive)
                    {
                        row.IconImage.sprite = lockedStageIconSprite;
                        row.IconImage.color = Color.white;
                    }
                    else
                    {
                        if (activeDragonBallSprites != null && activeDragonBallSprites.Length > 0)
                        {
                            row.IconImage.sprite = activeDragonBallSprites[i % activeDragonBallSprites.Length];
                        }

                        row.IconImage.color = isSelected
                            ? Color.white
                            : new Color(0.75f, 0.78f, 0.85f, 0.28f);
                    }
                }

                if (row.IconRect != null && !isSelected)
                {
                    row.IconRect.anchoredPosition = new Vector2(CursorBaseX, 0f);
                }
            }
        }

        private void UpdateAnimatedCursor()
        {
            if (selectedIndex < 0 || selectedIndex >= rowViews.Count || selectedIndex >= entries.Count)
            {
                return;
            }

            if (!entries[selectedIndex].IsActive)
            {
                return;
            }

            StageRowView row = rowViews[selectedIndex];
            if (row == null || row.IconRect == null)
            {
                return;
            }

            bool shifted = Mathf.FloorToInt(Time.unscaledTime / CursorStepHalfPeriod) % 2 == 1;
            row.IconRect.anchoredPosition = new Vector2(CursorBaseX + (shifted ? CursorStepOffsetX : 0f), 0f);
        }

        #endregion

        #region Navegação (Teclado e Mouse — pulando fases inativas)

        private int FindFirstActiveIndex()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].IsActive)
                {
                    return i;
                }
            }

            return 0;
        }

        private int FindNextActiveIndex(int fromIndex, int direction)
        {
            int count = entries.Count;
            if (count == 0)
            {
                return 0;
            }

            for (int step = 1; step <= count; step++)
            {
                int candidate = (fromIndex + step * direction + count * 4) % count;
                if (entries[candidate].IsActive)
                {
                    return candidate;
                }
            }

            return fromIndex;
        }

        private void HandleKeyboardInput()
        {
            ReadInputKeys(
                out bool upPressed,
                out bool downPressed,
                out bool confirmPressed,
                out bool backPressed
            );

            if (backPressed)
            {
                Close(playBackSfx: true);
                return;
            }

            if (entries.Count == 0)
            {
                return;
            }

            if (upPressed)
            {
                int next = FindNextActiveIndex(selectedIndex, -1);
                if (next != selectedIndex)
                {
                    selectedIndex = next;
                    PlayNavigateSfx();
                    RefreshRowsVisual();
                }
            }
            else if (downPressed)
            {
                int next = FindNextActiveIndex(selectedIndex, 1);
                if (next != selectedIndex)
                {
                    selectedIndex = next;
                    PlayNavigateSfx();
                    RefreshRowsVisual();
                }
            }
            else if (confirmPressed)
            {
                if (selectedIndex >= 0 && selectedIndex < entries.Count && entries[selectedIndex].IsActive)
                {
                    entries[selectedIndex].OnConfirm?.Invoke();
                }
            }
        }

        private void OnRowPointerEnter(int rowIndex)
        {
            if (!isOpen || isTransitioning || rowIndex < 0 || rowIndex >= entries.Count)
            {
                return;
            }

            if (!entries[rowIndex].IsActive)
            {
                SetNotAllowedCursor(true);
                return;
            }

            SetNotAllowedCursor(false);

            if (selectedIndex != rowIndex)
            {
                selectedIndex = rowIndex;
                PlayNavigateSfx();
                RefreshRowsVisual();
            }
        }

        private void OnRowPointerExit(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < entries.Count && !entries[rowIndex].IsActive)
            {
                SetNotAllowedCursor(false);
            }
        }

        private void OnRowPointerClick(int rowIndex, PointerEventData.InputButton button)
        {
            if (!isOpen || isTransitioning || button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (rowIndex < 0 || rowIndex >= entries.Count || !entries[rowIndex].IsActive)
            {
                return;
            }

            selectedIndex = rowIndex;
            RefreshRowsVisual();
            entries[rowIndex].OnConfirm?.Invoke();
        }

        private void SetNotAllowedCursor(bool active)
        {
            if (isShowingNotAllowedCursor == active)
            {
                return;
            }

            isShowingNotAllowedCursor = active;
            if (active && notAllowedCursorTexture != null)
            {
                Cursor.SetCursor(notAllowedCursorTexture, new Vector2(8f, 8f), CursorMode.Auto);
            }
            else
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        private void ResetCursorIfNeeded()
        {
            if (isShowingNotAllowedCursor)
            {
                isShowingNotAllowedCursor = false;
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        private static void ReadInputKeys(
            out bool upPressed,
            out bool downPressed,
            out bool confirmPressed,
            out bool backPressed)
        {
            upPressed = false;
            downPressed = false;
            confirmPressed = false;
            backPressed = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            upPressed = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
            downPressed = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            confirmPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame;
            backPressed = kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            upPressed = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            downPressed = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            confirmPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z);
            backPressed = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.X);
#endif
        }

        #endregion

        #region Transição de Início de Fase (Fade Preto em 6 Degraus)

        private void StartConfiguredStage(FaseMenuConfig fase, int fallbackBuildIndex)
        {
            if (fase == null || !fase.ativa || isTransitioning)
            {
                return;
            }

            PlayConfirmSfx();
            if (startStageRoutine != null)
            {
                StopCoroutine(startStageRoutine);
            }
            startStageRoutine = StartCoroutine(FadeAndLaunchConfiguredStageRoutine(fase.sceneName, fallbackBuildIndex));
        }

        private IEnumerator FadeAndLaunchConfiguredStageRoutine(string sceneName, int fallbackBuildIndex)
        {
            isTransitioning = true;
            ResetCursorIfNeeded();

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

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (!string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
            }
            else if (fallbackBuildIndex > 0 && fallbackBuildIndex < SceneManager.sceneCountInBuildSettings)
            {
                SceneManager.LoadScene(fallbackBuildIndex);
            }
            else
            {
                isTransitioning = false;
                if (fadeOverlayImage != null)
                {
                    fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
                    fadeOverlayImage.gameObject.SetActive(false);
                }
            }

            startStageRoutine = null;
        }

        private void StartStage(StageDefinition stage)
        {
            if (stage == null || !stage.ativa || isTransitioning)
            {
                return;
            }

            PlayConfirmSfx();
            if (startStageRoutine != null)
            {
                StopCoroutine(startStageRoutine);
            }
            startStageRoutine = StartCoroutine(FadeAndLaunchStageRoutine(stage));
        }

        private IEnumerator FadeAndLaunchStageRoutine(StageDefinition stage)
        {
            isTransitioning = true;
            ResetCursorIfNeeded();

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

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (stage.onStart != null)
            {
                stage.onStart.Invoke();
                startStageRoutine = null;
                yield break;
            }

            if (!string.IsNullOrEmpty(stage.sceneName) && Application.CanStreamedLevelBeLoaded(stage.sceneName))
            {
                SceneManager.LoadScene(stage.sceneName);
            }
            else if (Application.CanStreamedLevelBeLoaded(StageCatalog.DefaultStage1Scene))
            {
                SceneManager.LoadScene(StageCatalog.DefaultStage1Scene);
            }
            else
            {
                int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
                if (nextIndex < SceneManager.sceneCountInBuildSettings)
                {
                    SceneManager.LoadScene(nextIndex);
                }
                else
                {
                    isTransitioning = false;
                    if (fadeOverlayImage != null)
                    {
                        fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
                        fadeOverlayImage.gameObject.SetActive(false);
                    }
                }
            }

            startStageRoutine = null;
        }

        private void HideImmediate()
        {
            isOpen = false;
            isTransitioning = false;
            ResetCursorIfNeeded();

            if (backdropScrimRoot != null)
            {
                backdropScrimRoot.SetActive(false);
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
        }

        #endregion

        #region Construção do Canvas 640x360 em 3 Zonas Fixas (#pn e #fd)

        private void BuildCanvasAndModal()
        {
            int uiLayer = LayerMask.NameToLayer("UI");

            GameObject canvasObj = new GameObject(
                "StageSelectCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );
            if (uiLayer != -1) canvasObj.layer = uiLayer;

            stageCanvas = canvasObj.GetComponent<Canvas>();
            stageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            stageCanvas.pixelPerfect = true;
            stageCanvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            backdropScrimRoot = new GameObject("StageSelectBackdropScrim", typeof(RectTransform), typeof(Image));
            backdropScrimRoot.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) backdropScrimRoot.layer = uiLayer;
            RectTransform scrimRt = backdropScrimRoot.GetComponent<RectTransform>();
            scrimRt.anchorMin = Vector2.zero;
            scrimRt.anchorMax = Vector2.one;
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;
            Image scrimImg = backdropScrimRoot.GetComponent<Image>();
            scrimImg.color = BackdropScrimColor;
            scrimImg.raycastTarget = true;

            GameObject stageObj = new GameObject("StageSelectStage_640x360", typeof(RectTransform));
            stageObj.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) stageObj.layer = uiLayer;
            RectTransform stageRt = stageObj.GetComponent<RectTransform>();
            stageRt.anchorMin = new Vector2(0.5f, 0.5f);
            stageRt.anchorMax = new Vector2(0.5f, 0.5f);
            stageRt.pivot = new Vector2(0.5f, 0.5f);
            stageRt.anchoredPosition = Vector2.zero;
            stageRt.sizeDelta = new Vector2(ReferenceWidth, ReferenceHeight);

            modalRoot = new GameObject("StageSelectModalPanel", typeof(RectTransform), typeof(Image));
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

            GameObject headerZone = new GameObject("HeaderZone", typeof(RectTransform));
            headerZone.transform.SetParent(modalRoot.transform, false);
            if (uiLayer != -1) headerZone.layer = uiLayer;
            RectTransform headerRt = headerZone.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, HeaderZoneHeight);

            GameObject titleObj = new GameObject("StageSelectTitle", typeof(RectTransform), typeof(Text));
            titleObj.transform.SetParent(headerZone.transform, false);
            if (uiLayer != -1) titleObj.layer = uiLayer;
            RectTransform titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(16f, 3f);
            titleRt.offsetMax = new Vector2(-16f, -3f);

            Text titleTxt = titleObj.GetComponent<Text>();
            titleTxt.text = "SELECIONE A FASE";
            titleTxt.font = pixelFont;
            titleTxt.fontSize = 10;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.color = AccentGoldColor;
            titleTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            titleTxt.verticalOverflow = VerticalWrapMode.Overflow;
            titleTxt.raycastTarget = false;
            ApplyPixelTextOutline(titleObj);

            CreateEdgeImage(
                headerZone.transform, "HeaderDivider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(-28f, 1f), DividerColor, uiLayer
            );

            GameObject listZone = new GameObject("ListZone", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
            listZone.transform.SetParent(modalRoot.transform, false);
            if (uiLayer != -1) listZone.layer = uiLayer;
            RectTransform listZoneRt = listZone.GetComponent<RectTransform>();
            listZoneRt.anchorMin = Vector2.zero;
            listZoneRt.anchorMax = Vector2.one;
            listZoneRt.offsetMin = new Vector2(ListHorizontalPadding, FooterZoneHeight + ListVerticalMargin);
            listZoneRt.offsetMax = new Vector2(-ListHorizontalPadding, -(HeaderZoneHeight + ListVerticalMargin));

            GameObject listContentObj = new GameObject("StageListContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listContentObj.transform.SetParent(listZone.transform, false);
            if (uiLayer != -1) listContentObj.layer = uiLayer;
            listContentRt = listContentObj.GetComponent<RectTransform>();
            listContentRt.anchorMin = new Vector2(0f, 1f);
            listContentRt.anchorMax = new Vector2(1f, 1f);
            listContentRt.pivot = new Vector2(0.5f, 1f);
            listContentRt.anchoredPosition = Vector2.zero;
            listContentRt.sizeDelta = new Vector2(0f, 130f);

            VerticalLayoutGroup vlg = listContentObj.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = RowSpacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            listScrollRect = listZone.GetComponent<ScrollRect>();
            listScrollRect.viewport = listZoneRt;
            listScrollRect.content = listContentRt;
            listScrollRect.horizontal = false;
            listScrollRect.vertical = false;
            listScrollRect.movementType = ScrollRect.MovementType.Clamped;
            listScrollRect.scrollSensitivity = 20f;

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

            GameObject footerObj = new GameObject("FooterHelp", typeof(RectTransform), typeof(Text));
            footerObj.transform.SetParent(footerZone.transform, false);
            if (uiLayer != -1) footerObj.layer = uiLayer;
            RectTransform footerTxtRt = footerObj.GetComponent<RectTransform>();
            footerTxtRt.anchorMin = Vector2.zero;
            footerTxtRt.anchorMax = Vector2.one;
            footerTxtRt.offsetMin = new Vector2(10f, 2f);
            footerTxtRt.offsetMax = new Vector2(-10f, -2f);

            Text footerTxt = footerObj.GetComponent<Text>();
            footerTxt.text = "SETAS: NAVEGAR | ENTER: INICIAR | ESC: VOLTAR";
            footerTxt.font = pixelFont;
            footerTxt.fontSize = 7;
            footerTxt.alignment = TextAnchor.MiddleCenter;
            footerTxt.color = FooterTextColor;
            footerTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            footerTxt.verticalOverflow = VerticalWrapMode.Overflow;
            footerTxt.raycastTarget = false;
            ApplyPixelTextOutline(footerObj);

            CreateEdgeImage(modalRoot.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2f, 0f), AccentGoldColor, uiLayer);
            CreateEdgeImage(modalRoot.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(2f, 0f), AccentGoldColor, uiLayer);

            GameObject fadeObj = new GameObject("StageStepFadeOverlay", typeof(RectTransform), typeof(Image));
            fadeObj.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1) fadeObj.layer = uiLayer;
            RectTransform fadeRt = fadeObj.GetComponent<RectTransform>();
            fadeRt.anchorMin = Vector2.zero;
            fadeRt.anchorMax = Vector2.one;
            fadeRt.offsetMin = Vector2.zero;
            fadeRt.offsetMax = Vector2.zero;

            fadeOverlayImage = fadeObj.GetComponent<Image>();
            fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlayImage.raycastTarget = false;
            fadeObj.SetActive(false);
        }

        private StageRowView CreateRowView(Transform parent, int index, int uiLayer)
        {
            GameObject rowObj = new GameObject(
                $"StageRow_{index}",
                typeof(RectTransform),
                typeof(Image),
                typeof(LayoutElement),
                typeof(CanvasGroup)
            );
            rowObj.transform.SetParent(parent, false);
            if (uiLayer != -1) rowObj.layer = uiLayer;

            RectTransform rowRt = rowObj.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, RowHeight);

            LayoutElement layout = rowObj.GetComponent<LayoutElement>();
            layout.minHeight = RowHeight;
            layout.preferredHeight = RowHeight;
            layout.flexibleHeight = 0f;

            CanvasGroup cg = rowObj.GetComponent<CanvasGroup>();
            cg.alpha = 1f;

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

            GameObject iconObj = new GameObject("StageCursorIcon", typeof(RectTransform), typeof(Image));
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

            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObj.transform.SetParent(rowObj.transform, false);
            if (uiLayer != -1) labelObj.layer = uiLayer;
            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(36f, 0f);
            labelRt.offsetMax = new Vector2(-130f, 0f);

            Text labelText = labelObj.GetComponent<Text>();
            labelText.font = pixelFont;
            labelText.fontSize = 11;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = DefaultTextColor;
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
            labelText.raycastTarget = false;
            ApplyPixelTextOutline(labelObj);

            GameObject subObj = new GameObject("Subtitle", typeof(RectTransform), typeof(Text));
            subObj.transform.SetParent(rowObj.transform, false);
            if (uiLayer != -1) subObj.layer = uiLayer;
            RectTransform subRt = subObj.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(1f, 0f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(1f, 0.5f);
            subRt.anchoredPosition = new Vector2(-8f, 0f);
            subRt.sizeDelta = new Vector2(150f, 0f);

            Text subText = subObj.GetComponent<Text>();
            subText.font = pixelFont;
            subText.fontSize = 8;
            subText.alignment = TextAnchor.MiddleRight;
            subText.color = DefaultTextColor;
            subText.horizontalOverflow = HorizontalWrapMode.Overflow;
            subText.verticalOverflow = VerticalWrapMode.Overflow;
            subText.raycastTarget = false;
            ApplyPixelTextOutline(subObj);

            StageRowInteraction interact = rowObj.AddComponent<StageRowInteraction>();
            interact.owner = this;
            interact.rowIndex = index;

            return new StageRowView
            {
                Root = rowObj,
                RootRect = rowRt,
                CanvasGroup = cg,
                Background = bg,
                LeftAccent = leftAccent,
                TopBorder = topBorder,
                BottomBorder = bottomBorder,
                IconImage = iconImg,
                IconRect = iconRt,
                LabelText = labelText,
                SubtitleText = subText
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

        #region Sprites Pixel Art (Point Filter), Cursor Not-Allowed e Áudio

        private void BuildPixelArtAssets()
        {
            activeDragonBallSprites = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                activeDragonBallSprites[i] = CreatePixelDragonBallSprite(starCount: i + 1);
            }

            lockedStageIconSprite = CreatePixelLockedIconSprite();
            notAllowedCursorTexture = CreatePixelNotAllowedCursorTexture();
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

        private Sprite CreatePixelLockedIconSprite()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outline = new Color32(22, 32, 54, 255);
            Color32 grayDark = new Color32(76, 88, 110, 255);
            Color32 grayMid = new Color32(118, 132, 156, 255);
            Color32 grayLight = new Color32(168, 182, 204, 255);
            Color32 lockDark = new Color32(30, 42, 66, 255);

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
                        tex.SetPixel(x, y, light > 0.25f ? grayMid : grayDark);
                    }
                }
            }

            for (int x = 6; x <= 9; x++) tex.SetPixel(x, 11, grayLight);
            for (int y = 8; y <= 10; y++)
            {
                tex.SetPixel(5, y, grayLight);
                tex.SetPixel(10, y, grayLight);
            }

            for (int y = 4; y <= 8; y++)
            {
                for (int x = 4; x <= 11; x++)
                {
                    bool edge = x == 4 || x == 11 || y == 4 || y == 8;
                    tex.SetPixel(x, y, edge ? outline : grayLight);
                }
            }

            tex.SetPixel(7, 6, lockDark);
            tex.SetPixel(8, 6, lockDark);
            tex.SetPixel(7, 5, lockDark);
            tex.SetPixel(8, 5, lockDark);

            tex.Apply();
            generatedTextures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }

        private Texture2D CreatePixelNotAllowedCursorTexture()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 red = new Color32(235, 78, 78, 255);
            Color32 border = new Color32(28, 12, 18, 255);

            float cx = 7.5f;
            float cy = 7.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool onRing = dist >= 4.7f && dist <= 6.6f;
                    bool onSlash = dist <= 5.8f && Mathf.Abs(dx + dy) <= 1.15f;
                    bool onRingBorder = (dist >= 3.9f && dist <= 7.4f) && !onRing;

                    if (onRing || onSlash) tex.SetPixel(x, y, red);
                    else if (onRingBorder) tex.SetPixel(x, y, border);
                    else tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply();
            generatedTextures.Add(tex);
            return tex;
        }

        private static Font ResolveFont(Font preferred)
        {
            Font resolved = preferred;
            if (resolved == null)
            {
                resolved = Resources.Load<Font>("Fonts/PressStart2P-Regular");
            }
            if (resolved == null)
            {
                Font[] all = Resources.FindObjectsOfTypeAll<Font>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name.IndexOf("PressStart2P", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        resolved = all[i];
                        break;
                    }
                }
            }
            if (resolved == null)
            {
                resolved = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (resolved != null && resolved.material != null && resolved.material.mainTexture != null)
            {
                resolved.material.mainTexture.filterMode = FilterMode.Point;
            }
            return resolved;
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

            proceduralNavClip = CreateRetroBeepClip("StageNavBeep", 660f, 880f, 0.045f, 0.16f);
            proceduralConfirmClip = CreateRetroBeepClip("StageConfirmBeep", 523.25f, 1046.5f, 0.085f, 0.20f);
            proceduralBackClip = CreateRetroBeepClip("StageBackBeep", 520f, 330f, 0.075f, 0.18f);
        }

        private void PlayNavigateSfx() => PlaySfx(GlobalSfxType.MenuNavigate, navClip, proceduralNavClip);
        private void PlayConfirmSfx() => PlaySfx(GlobalSfxType.MenuConfirm, confirmClip, proceduralConfirmClip);
        private void PlayBackSfx() => PlaySfx(GlobalSfxType.MenuCancel, backClip, proceduralBackClip);

        private void PlaySfx(GlobalSfxType type, AudioClip menuClip, AudioClip proceduralFallback)
        {
            if (menuClip != null)
            {
                if (SoundManager.HasInstance) SoundManager.Instance.PlayGlobalSfx(menuClip);
                else PlayLocal(menuClip);
                return;
            }

            if (SoundManager.HasInstance && SoundManager.Instance.HasGlobalSfxClip(type))
            {
                SoundManager.Instance.PlayGlobalSfx(type);
                return;
            }

            if (proceduralFallback != null)
            {
                if (SoundManager.HasInstance) SoundManager.Instance.PlayGlobalSfx(proceduralFallback);
                else PlayLocal(proceduralFallback);
            }
        }

        private void PlayLocal(AudioClip clip)
        {
            if (clip == null || localSfxSource == null) return;
            float vol = GameSettings.MasterVolume * GameSettings.SfxVolume;
            if (vol > 0.001f) localSfxSource.PlayOneShot(clip, vol);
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

        #endregion

        #region Handlers de Mouse

        private sealed class StageRowInteraction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public StageSelectUI owner;
            public int rowIndex;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (owner != null) owner.OnRowPointerEnter(rowIndex);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (owner != null) owner.OnRowPointerExit(rowIndex);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (owner != null) owner.OnRowPointerClick(rowIndex, eventData.button);
            }
        }

        #endregion
    }
}