using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;
using DragonBall.Core;
using DragonBall.UI;

public class MenuVivoController : MonoBehaviour
{
    [Header("1. Áudio (Sincronizado com SoundManager)")]
    public AudioSource bgmSource;
    [Range(0f, 1f)] public float volumeMaximoMusica = 0.70f;
    public AudioSource sfxSource;
    public AudioClip somNavegar;
    public AudioClip somConfirmar;
    public AudioClip somVoltar;

    [Header("2. Fonte Pixelada (Press Start 2P)")]
    public Font fontePixelTTF;
    public TMP_FontAsset fontePixelTMP;

    [Header("3. Personagens e Logo")]
    public RectTransform gokuTransform;
    public RectTransform freezaTransform;
    public RectTransform logoTransform;
    public Image logoImage;

    [Header("4. Atmosfera e Luzes de Namekusei")]
    public bool ativarFolhasVento = true;
    public bool ativarRaiosDeLuz = true;
    public bool ativarParticulasKi = true;

    private Canvas targetCanvas;
    private MainMenuUI legacyMenu;
    private float uiScaleFactor = 1f;
    private int menuSelecionadoIndex = 0;

    private RectTransform sagaSubtituloContainer;
    private Vector2 sagaSubtituloPosBase;

    private GameObject painelCreditosExato;
    private GameObject painelOpcoesExato;
    private GameObject modalPanelAntigo;
    private GameObject footerControlBarObj;
    private GameObject footerHintTextObj;
    private StageSelectUI stageSelectUI;
    private Text textoPiscanteVoltar;

    private Text txtValorMusica;
    private Text txtValorSonsEspeciais;
    private Text txtValorDificuldade;
    private Text txtOpcaoVoltar;
    private readonly List<Image> opcoesRowHighlights = new List<Image>();
    private int opcaoSelecionadaIndex = 0;

    private RectTransform camadaEfeitosFundo;
    private RectTransform camadaEfeitosFrente;

    private readonly List<RectTransform> menuItemRects = new List<RectTransform>();
    private readonly List<Vector2> menuItemBasePositions = new List<Vector2>();
    private readonly List<Image> dragonBallIcons = new List<Image>();
    private readonly List<Image> dragonBallGlows = new List<Image>();
    private readonly List<Image> dragonBallPulseRings = new List<Image>();
    private readonly List<Image> customHighlightBgs = new List<Image>();
    private readonly List<Image> customLeftAccents = new List<Image>();
    private readonly List<Image> customTopLines = new List<Image>();
    private readonly List<Image> customBottomLines = new List<Image>();
    private readonly List<RectTransform> customButtonShimmers = new List<RectTransform>();
    private readonly List<Text> menuItemLabels = new List<Text>();
    private readonly List<Text> menuItemArrows = new List<Text>();

    private Vector2 gokuPosBase;
    private Vector3 gokuEscalaBase;
    private Vector2 freezaPosBase;
    private Vector3 freezaEscalaBase;
    private Vector2 logoPosBase;
    private Vector3 logoEscalaBase;

    private Image auraGokuImg;
    private Image auraFreezaImg;
    private Image haloLogoImg;
    private Image logoFlashGlintImg;
    private RectTransform logoFlashGlintRt;

    private float tempoInicioMenu;
    private int frameAbriuSubtela = -10;
    private bool iniciandoJogo = false;

    private class ParticulaVento
    {
        public RectTransform rect;
        public Image img;
        public float velocidadeX;
        public float velocidadeY;
        public float freqOnda;
        public float ampOnda;
        public float fase;
        public float velRotacao;
        public bool ehKi;
    }

    private readonly List<ParticulaVento> particulas = new List<ParticulaVento>();
    private readonly List<Image> raiosDeLuz = new List<Image>();

    void OnEnable()
    {
        GameSettings.OnSettingsChanged += AtualizarVisualOpcoes;
    }

    void OnDisable()
    {
        GameSettings.OnSettingsChanged -= AtualizarVisualOpcoes;
    }

    void Awake()
    {
        Time.timeScale = 1f;
        legacyMenu = FindFirstObjectByType<MainMenuUI>();
        if (legacyMenu != null)
            legacyMenu.enabled = false;
    }

    void Start()
    {
        tempoInicioMenu = Time.time;

        targetCanvas = GetComponentInParent<Canvas>();
        if (targetCanvas == null)
            targetCanvas = FindFirstObjectByType<Canvas>();

        if (legacyMenu == null)
            legacyMenu = FindFirstObjectByType<MainMenuUI>();
        if (legacyMenu != null)
            legacyMenu.enabled = false;

        CalcularFatorEscalaCanvas();
        ConfigurarAudioUnificado();
        CriarCamadasDeEfeitos();

        if (ativarRaiosDeLuz)
        {
            CriarVinhetaCinematic();
            CriarRaiosDeLuz();
        }

        OrganizarLayoutPolido();
        CriarLuzesDeDestaquePersonagensELogo();
        CarregarEAplicarFonteEmTudo();
        SalvarPosicoesBase();

        if (ativarFolhasVento) CriarFolhasDeNamekusei(24);
        if (ativarParticulasKi) CriarParticulasDeKi(26);

        ConstruirCreditosIdenticosAoPrint();
        ConstruirPainelOpcoes();
        ConectarBotoesDoMenu();
        ConfigurarSelecaoDeFases();
    }

    void CalcularFatorEscalaCanvas()
    {
        if (targetCanvas == null) return;
        RectTransform canvasRt = targetCanvas.GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.rect.height > 0f)
        {
            uiScaleFactor = Mathf.Clamp(canvasRt.rect.height / 360f, 1f, 4f);
        }
    }

    void ConfigurarAudioUnificado()
    {
        float volMusica = GameSettings.MusicVolume;

        if (legacyMenu != null)
        {
            foreach (AudioSource src in legacyMenu.GetComponents<AudioSource>())
            {
                if (src.loop)
                {
                    if (SoundManager.HasInstance)
                        src.Stop();
                    else
                        src.volume = volMusica;
                }
            }
        }

        if (bgmSource != null)
        {
            if (SoundManager.HasInstance)
            {
                // Só para bgmSource se NÃO for o próprio MusicSource do SoundManager ativo
                if (!bgmSource.transform.IsChildOf(SoundManager.Instance.transform))
                    bgmSource.Stop();
            }
            else
            {
                bgmSource.volume = Mathf.Min(volumeMaximoMusica, volMusica);
                if (!bgmSource.isPlaying) bgmSource.Play();
            }
        }
    }

    void CentralizarPreservandoTamanho(RectTransform rt, Vector2 novaPosicao)
    {
        if (rt == null) return;

        Vector2 tamanhoAtual = rt.rect.size;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localRotation = Quaternion.identity;

        if (tamanhoAtual.x > 1f && tamanhoAtual.y > 1f)
            rt.sizeDelta = tamanhoAtual;

        rt.anchoredPosition = novaPosicao;
    }

    void AncorarBasePreservandoTamanho(RectTransform rt, Vector2 novaPosicaoBase)
    {
        if (rt == null) return;

        Vector2 tamanhoAtual = rt.rect.size;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.localRotation = Quaternion.identity;

        if (tamanhoAtual.x > 1f && tamanhoAtual.y > 1f)
            rt.sizeDelta = tamanhoAtual;

        rt.anchoredPosition = novaPosicaoBase;
    }

    void OrganizarLayoutPolido()
    {
        if (targetCanvas == null) return;

        if (logoTransform == null)
        {
            Transform t = targetCanvas.transform.Find("TitleLogo");
            if (t != null) logoTransform = t.GetComponent<RectTransform>();
        }

        if (logoTransform != null)
        {
            if (logoImage == null) logoImage = logoTransform.GetComponent<Image>();
            CentralizarPreservandoTamanho(logoTransform, new Vector2(0f, 114f * uiScaleFactor));

            Vector3 sc = logoTransform.localScale;
            float fatorLogo = 1.10f;
            logoTransform.localScale = new Vector3(
                Mathf.Sign(sc.x) * Mathf.Abs(sc.x) * fatorLogo,
                Mathf.Abs(sc.y) * fatorLogo,
                1f
            );
        }

        Transform headerTr = targetCanvas.transform.Find("MenuHeader");
        if (headerTr != null)
            headerTr.gameObject.SetActive(false);

        foreach (Text txt in targetCanvas.GetComponentsInChildren<Text>(true))
        {
            if (txt.text.Trim().ToUpper() == "SAGA FREEZA")
                txt.gameObject.SetActive(false);
        }

        CriarSubtituloSagaFreeza();

        Transform gokuObj = targetCanvas.transform.Find("GokuAndFreeza");
        if (gokuTransform == null && gokuObj != null)
            gokuTransform = gokuObj.GetComponent<RectTransform>();

        float escalaPersonagens = 1.02f;

        if (gokuTransform != null)
        {
            if (gokuTransform.TryGetComponent(out Animator anim))
                anim.enabled = false;

            AncorarBasePreservandoTamanho(gokuTransform, new Vector2(-12f * uiScaleFactor, -2f * uiScaleFactor));
            Vector3 sc = gokuTransform.localScale;
            gokuTransform.localScale = new Vector3(
                Mathf.Sign(sc.x) * Mathf.Abs(sc.x) * escalaPersonagens,
                Mathf.Abs(sc.y) * escalaPersonagens,
                1f
            );
        }

        if (freezaTransform != null && freezaTransform != gokuTransform)
        {
            if (freezaTransform.TryGetComponent(out Animator animF))
                animF.enabled = false;

            AncorarBasePreservandoTamanho(freezaTransform, new Vector2(24f * uiScaleFactor, -2f * uiScaleFactor));
            Vector3 scF = freezaTransform.localScale;
            freezaTransform.localScale = new Vector3(
                Mathf.Sign(scF.x) * Mathf.Abs(scF.x) * escalaPersonagens,
                Mathf.Abs(scF.y) * escalaPersonagens,
                1f
            );
        }

        Transform modalTr = targetCanvas.transform.Find("ModalPanel");
        if (modalTr != null)
        {
            modalPanelAntigo = modalTr.gameObject;
            modalPanelAntigo.SetActive(false);
        }

        foreach (Text txt in targetCanvas.GetComponentsInChildren<Text>(true))
        {
            if (txt.text.Contains("ENTER") && txt.text.Contains("ESC"))
            {
                txt.text = "[W/S] MOVER   [ENTER] CONFIRMAR   [ESC] VOLTAR";
                txt.fontSize = Mathf.RoundToInt(7.5f * uiScaleFactor);
                txt.color = new Color32(235, 245, 255, 250);
                txt.alignment = TextAnchor.MiddleCenter;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;

                RectTransform rt = txt.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(440f * uiScaleFactor, 18f * uiScaleFactor);
                rt.anchoredPosition = new Vector2(0f, 14f * uiScaleFactor);

                GameObject footerBar = new GameObject("FooterControlBar", typeof(RectTransform), typeof(Image));
                footerBar.transform.SetParent(targetCanvas.transform, false);
                RectTransform barRt = footerBar.GetComponent<RectTransform>();
                barRt.anchorMin = new Vector2(0.5f, 0f);
                barRt.anchorMax = new Vector2(0.5f, 0f);
                barRt.pivot = new Vector2(0.5f, 0.5f);
                barRt.sizeDelta = new Vector2(440f * uiScaleFactor, 19f * uiScaleFactor);
                barRt.anchoredPosition = rt.anchoredPosition;

                Image barImg = footerBar.GetComponent<Image>();
                barImg.color = new Color32(5, 16, 42, 210);
                barImg.raycastTarget = false;
                CriarBordaFina(barRt, "FooterTopLine", true, new Color32(90, 195, 255, 175));

                footerBar.transform.SetAsLastSibling();
                txt.transform.SetAsLastSibling();
                footerControlBarObj = footerBar;
                footerHintTextObj = txt.gameObject;
                break;
            }
        }
    }

    void CriarSubtituloSagaFreeza()
    {
        if (targetCanvas == null) return;

        GameObject container = new GameObject("SubtituloSagaFreeza_Oficial", typeof(RectTransform));
        container.transform.SetParent(targetCanvas.transform, false);

        sagaSubtituloContainer = container.GetComponent<RectTransform>();
        sagaSubtituloContainer.anchorMin = new Vector2(0.5f, 0.5f);
        sagaSubtituloContainer.anchorMax = new Vector2(0.5f, 0.5f);
        sagaSubtituloContainer.pivot = new Vector2(0.5f, 0.5f);
        sagaSubtituloContainer.sizeDelta = new Vector2(200f * uiScaleFactor, 20f * uiScaleFactor);
        sagaSubtituloContainer.anchoredPosition = new Vector2(0f, 55f * uiScaleFactor);

        if (logoTransform != null)
            sagaSubtituloContainer.SetSiblingIndex(logoTransform.GetSiblingIndex() + 1);

        GameObject txtObj = new GameObject("TextoSagaFreeza", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(sagaSubtituloContainer, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.sizeDelta = new Vector2(180f * uiScaleFactor, 20f * uiScaleFactor);
        txtRt.anchoredPosition = Vector2.zero;

        Text txt = txtObj.GetComponent<Text>();
        txt.text = "SAGA FREEZA";
        txt.font = fontePixelTTF != null ? fontePixelTTF : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = Mathf.RoundToInt(9.5f * uiScaleFactor);
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.raycastTarget = false;
        AdicionarContornoPixel(txtObj);
    }

    void CriarBordaFina(RectTransform parent, string name, bool topo, Color32 cor)
    {
        if (parent == null) return;
        GameObject line = new GameObject(name, typeof(RectTransform), typeof(Image));
        line.transform.SetParent(parent, false);
        RectTransform rt = line.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, topo ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, topo ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0f, Mathf.Max(1.5f, 1.15f * uiScaleFactor));
        rt.anchoredPosition = Vector2.zero;

        Image img = line.GetComponent<Image>();
        img.color = cor;
        img.raycastTarget = false;
    }

    void CriarDetalhesEstiloMenuNoPainel(RectTransform painelRt, float yLinhaTitulo, float? yLinhaRodape = null)
    {
        CriarBordaFina(painelRt, "TopGoldLine", true, new Color32(255, 214, 40, 245));
        CriarBordaFina(painelRt, "BottomGoldLine", false, new Color32(255, 214, 40, 245));

        GameObject leftBar = new GameObject("LeftGoldAccent", typeof(RectTransform), typeof(Image));
        leftBar.transform.SetParent(painelRt, false);
        RectTransform leftRt = leftBar.GetComponent<RectTransform>();
        leftRt.anchorMin = new Vector2(0f, 0f);
        leftRt.anchorMax = new Vector2(0f, 1f);
        leftRt.pivot = new Vector2(0f, 0.5f);
        leftRt.sizeDelta = new Vector2(4f * uiScaleFactor, 0f);
        leftRt.anchoredPosition = Vector2.zero;
        Image leftImg = leftBar.GetComponent<Image>();
        leftImg.color = new Color32(255, 214, 36, 255);
        leftImg.raycastTarget = false;

        GameObject rightBar = new GameObject("RightCyanAccent", typeof(RectTransform), typeof(Image));
        rightBar.transform.SetParent(painelRt, false);
        RectTransform rightRt = rightBar.GetComponent<RectTransform>();
        rightRt.anchorMin = new Vector2(1f, 0f);
        rightRt.anchorMax = new Vector2(1f, 1f);
        rightRt.pivot = new Vector2(1f, 0.5f);
        rightRt.sizeDelta = new Vector2(2f * uiScaleFactor, 0f);
        rightRt.anchoredPosition = Vector2.zero;
        Image rightImg = rightBar.GetComponent<Image>();
        rightImg.color = new Color32(80, 200, 255, 165);
        rightImg.raycastTarget = false;

        GameObject divTop = new GameObject("DivisorTitulo", typeof(RectTransform), typeof(Image));
        divTop.transform.SetParent(painelRt, false);
        RectTransform divTopRt = divTop.GetComponent<RectTransform>();
        divTopRt.sizeDelta = new Vector2(painelRt.sizeDelta.x - (36f * uiScaleFactor), Mathf.Max(1.2f, 1f * uiScaleFactor));
        divTopRt.anchoredPosition = new Vector2(0f, yLinhaTitulo * uiScaleFactor);
        Image divTopImg = divTop.GetComponent<Image>();
        divTopImg.color = new Color32(95, 185, 255, 110);
        divTopImg.raycastTarget = false;

        if (yLinhaRodape.HasValue)
        {
            GameObject divBot = new GameObject("DivisorRodape", typeof(RectTransform), typeof(Image));
            divBot.transform.SetParent(painelRt, false);
            RectTransform divBotRt = divBot.GetComponent<RectTransform>();
            divBotRt.sizeDelta = new Vector2(painelRt.sizeDelta.x - (36f * uiScaleFactor), Mathf.Max(1.2f, 1f * uiScaleFactor));
            divBotRt.anchoredPosition = new Vector2(0f, yLinhaRodape.Value * uiScaleFactor);
            Image divBotImg = divBot.GetComponent<Image>();
            divBotImg.color = new Color32(95, 185, 255, 110);
            divBotImg.raycastTarget = false;
        }
    }

    void ConectarBotoesDoMenu()
    {
        if (targetCanvas == null) return;

        menuItemRects.Clear();
        menuItemBasePositions.Clear();
        dragonBallIcons.Clear();
        dragonBallGlows.Clear();
        dragonBallPulseRings.Clear();
        customHighlightBgs.Clear();
        customLeftAccents.Clear();
        customTopLines.Clear();
        customBottomLines.Clear();
        customButtonShimmers.Clear();
        menuItemLabels.Clear();
        menuItemArrows.Clear();

        float posXMenu = 205f * uiScaleFactor;
        float larguraItem = 184f * uiScaleFactor;
        float alturaItem = 29f * uiScaleFactor;
        float[] posYItens = { 34f, -2f, -38f, -74f };

        for (int i = 0; i < 4; i++)
        {
            Transform item = targetCanvas.transform.Find("MenuItem_" + i);
            if (item == null) continue;

            foreach (LayoutGroup lg in item.GetComponentsInChildren<LayoutGroup>(true))
                lg.enabled = false;

            foreach (Button oldBtn in item.GetComponentsInChildren<Button>(true))
                Destroy(oldBtn);

            RectTransform itemRt = item.GetComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0.5f, 0.5f);
            itemRt.anchorMax = new Vector2(0.5f, 0.5f);
            itemRt.pivot = new Vector2(0.5f, 0.5f);
            itemRt.sizeDelta = new Vector2(larguraItem, alturaItem);

            Vector2 basePos = new Vector2(posXMenu, posYItens[i] * uiScaleFactor);
            itemRt.anchoredPosition = basePos;
            menuItemRects.Add(itemRt);
            menuItemBasePositions.Add(basePos);

            if (item.TryGetComponent(out Image rootImg))
            {
                rootImg.color = Color.clear;
                rootImg.raycastTarget = false;
            }

            Image ballImg = null;

            foreach (Image img in item.GetComponentsInChildren<Image>(true))
            {
                if (img.gameObject == item.gameObject) continue;
                img.raycastTarget = false;
                string n = img.name.ToLower();

                if (n.Contains("dragon") || n.Contains("ball") || n.Contains("icon"))
                    ballImg = img;
                else
                    img.color = Color.clear;
            }

            GameObject bgObj = new GameObject("ModernSlotBg", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            bgObj.transform.SetParent(item, false);
            bgObj.transform.SetAsFirstSibling();
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color32(8, 22, 56, 125);
            bgImg.raycastTarget = true;
            customHighlightBgs.Add(bgImg);

            GameObject shimmerObj = new GameObject("ButtonShimmer", typeof(RectTransform), typeof(Image));
            shimmerObj.transform.SetParent(bgObj.transform, false);
            RectTransform shimmerRt = shimmerObj.GetComponent<RectTransform>();
            shimmerRt.sizeDelta = new Vector2(38f * uiScaleFactor, 54f * uiScaleFactor);
            shimmerRt.localRotation = Quaternion.Euler(0f, 0f, -20f);
            Image shimmerImg = shimmerObj.GetComponent<Image>();
            shimmerImg.sprite = GerarSpriteRaioDeLuz();
            shimmerImg.color = new Color(1f, 0.92f, 0.55f, 0.28f);
            shimmerImg.raycastTarget = false;
            shimmerObj.SetActive(false);
            customButtonShimmers.Add(shimmerRt);

            int index = i;
            MenuItemInteraction slotInteract = bgObj.AddComponent<MenuItemInteraction>();
            slotInteract.controller = this;
            slotInteract.itemIndex = index;

            GameObject leftBarObj = new GameObject("LeftAccentBar", typeof(RectTransform), typeof(Image));
            leftBarObj.transform.SetParent(item, false);
            RectTransform leftBarRt = leftBarObj.GetComponent<RectTransform>();
            leftBarRt.anchorMin = new Vector2(0f, 0f);
            leftBarRt.anchorMax = new Vector2(0f, 1f);
            leftBarRt.pivot = new Vector2(0f, 0.5f);
            leftBarRt.sizeDelta = new Vector2(3.5f * uiScaleFactor, 0f);
            leftBarRt.anchoredPosition = Vector2.zero;
            Image leftBarImg = leftBarObj.GetComponent<Image>();
            leftBarImg.color = new Color32(255, 214, 36, 255);
            leftBarImg.raycastTarget = false;
            leftBarImg.enabled = false;
            customLeftAccents.Add(leftBarImg);

            Image topLine = CriarFileteDourado(item, "TopGoldLine", true);
            Image bottomLine = CriarFileteDourado(item, "BottomGoldLine", false);
            customTopLines.Add(topLine);
            customBottomLines.Add(bottomLine);

            if (ballImg != null)
            {
                RectTransform ballRt = ballImg.rectTransform;
                ballRt.anchorMin = new Vector2(0f, 0.5f);
                ballRt.anchorMax = new Vector2(0f, 0.5f);
                ballRt.pivot = new Vector2(0.5f, 0.5f);
                float tamEsfera = 23f * uiScaleFactor;
                ballRt.sizeDelta = new Vector2(tamEsfera, tamEsfera);
                ballRt.anchoredPosition = new Vector2(20f * uiScaleFactor, 0f);

                GameObject glowObj = new GameObject("DragonBallGlow", typeof(RectTransform), typeof(Image));
                glowObj.transform.SetParent(item, false);
                glowObj.transform.SetSiblingIndex(ballRt.GetSiblingIndex());
                RectTransform glowRt = glowObj.GetComponent<RectTransform>();
                glowRt.anchorMin = new Vector2(0f, 0.5f);
                glowRt.anchorMax = new Vector2(0f, 0.5f);
                glowRt.pivot = new Vector2(0.5f, 0.5f);
                glowRt.sizeDelta = new Vector2(38f * uiScaleFactor, 38f * uiScaleFactor);
                glowRt.anchoredPosition = ballRt.anchoredPosition;

                Image glowImg = glowObj.GetComponent<Image>();
                glowImg.sprite = GerarSpriteBrilhoRadial();
                glowImg.color = new Color(1f, 0.78f, 0.15f, 0f);
                glowImg.raycastTarget = false;
                dragonBallGlows.Add(glowImg);

                GameObject ringObj = new GameObject("DragonBallPulseRing", typeof(RectTransform), typeof(Image));
                ringObj.transform.SetParent(item, false);
                ringObj.transform.SetSiblingIndex(ballRt.GetSiblingIndex());
                RectTransform ringRt = ringObj.GetComponent<RectTransform>();
                ringRt.anchorMin = new Vector2(0f, 0.5f);
                ringRt.anchorMax = new Vector2(0f, 0.5f);
                ringRt.pivot = new Vector2(0.5f, 0.5f);
                ringRt.sizeDelta = new Vector2(26f * uiScaleFactor, 26f * uiScaleFactor);
                ringRt.anchoredPosition = ballRt.anchoredPosition;

                Image ringImg = ringObj.GetComponent<Image>();
                ringImg.sprite = GerarSpriteAnelEnergia();
                ringImg.color = new Color(1f, 0.85f, 0.25f, 0f);
                ringImg.raycastTarget = false;
                dragonBallPulseRings.Add(ringImg);
            }
            else
            {
                dragonBallGlows.Add(null);
                dragonBallPulseRings.Add(null);
            }
            dragonBallIcons.Add(ballImg);

            Text label = item.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = label.text.Trim();
                RectTransform lblRt = label.rectTransform;
                lblRt.anchorMin = new Vector2(0f, 0.5f);
                lblRt.anchorMax = new Vector2(1f, 0.5f);
                lblRt.pivot = new Vector2(0f, 0.5f);
                lblRt.offsetMin = new Vector2(39f * uiScaleFactor, -13f * uiScaleFactor);
                lblRt.offsetMax = new Vector2(-18f * uiScaleFactor, 13f * uiScaleFactor);

                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = Mathf.RoundToInt(10f * uiScaleFactor);
                label.raycastTarget = false;
                menuItemLabels.Add(label);

                GameObject arrowObj = new GameObject("ActiveArrow", typeof(RectTransform), typeof(Text));
                arrowObj.transform.SetParent(item, false);
                RectTransform arrowRt = arrowObj.GetComponent<RectTransform>();
                arrowRt.anchorMin = new Vector2(1f, 0.5f);
                arrowRt.anchorMax = new Vector2(1f, 0.5f);
                arrowRt.pivot = new Vector2(1f, 0.5f);
                arrowRt.sizeDelta = new Vector2(18f * uiScaleFactor, 20f * uiScaleFactor);
                arrowRt.anchoredPosition = new Vector2(-6f * uiScaleFactor, 0f);

                Text arrowTxt = arrowObj.GetComponent<Text>();
                arrowTxt.text = ">";
                arrowTxt.font = fontePixelTTF != null ? fontePixelTTF : label.font;
                arrowTxt.fontSize = Mathf.RoundToInt(9f * uiScaleFactor);
                arrowTxt.color = new Color32(255, 214, 36, 255);
                arrowTxt.alignment = TextAnchor.MiddleCenter;
                arrowTxt.raycastTarget = false;
                arrowTxt.enabled = false;
                AdicionarContornoPixel(arrowObj);
                menuItemArrows.Add(arrowTxt);
            }
            else
            {
                menuItemLabels.Add(null);
                menuItemArrows.Add(null);
            }
        }
    }

    Image CriarFileteDourado(Transform parent, string objName, bool topo)
    {
        GameObject lineObj = new GameObject(objName, typeof(RectTransform), typeof(Image));
        lineObj.transform.SetParent(parent, false);
        RectTransform rt = lineObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, topo ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, topo ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0f, Mathf.Max(1.5f, 1.15f * uiScaleFactor));
        rt.anchoredPosition = Vector2.zero;

        Image img = lineObj.GetComponent<Image>();
        img.color = new Color32(255, 214, 40, 240);
        img.raycastTarget = false;
        img.enabled = false;
        return img;
    }

    public void AoPassarMouseNoItem(int index)
    {
        if (stageSelectUI != null && (stageSelectUI.IsOpen || stageSelectUI.IsTransitioning)) return;
        if (index < 0 || index >= 4) return;
        if (menuSelecionadoIndex != index)
        {
            menuSelecionadoIndex = index;
            TocarSfx(somNavegar);
        }
    }

    public void ExecutarAcaoPorIndice(int index)
    {
        if (iniciandoJogo) return;
        if (stageSelectUI != null && (stageSelectUI.IsOpen || stageSelectUI.IsTransitioning)) return;
        if ((painelCreditosExato != null && painelCreditosExato.activeSelf) ||
            (painelOpcoesExato != null && painelOpcoesExato.activeSelf))
            return;

        menuSelecionadoIndex = index;

        switch (index)
        {
            case 0:
                AbrirSelecaoDeFases();
                break;
            case 1:
                AbrirOpcoes();
                break;
            case 2:
                AbrirCreditos();
                break;
            case 3:
                TocarSfx(somVoltar);
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
                break;
        }
    }

    void ConfigurarSelecaoDeFases()
    {
        stageSelectUI = GetComponent<StageSelectUI>();
        if (stageSelectUI == null)
        {
            stageSelectUI = gameObject.AddComponent<StageSelectUI>();
        }

        string cenaFase1 = (legacyMenu != null && !string.IsNullOrEmpty(legacyMenu.gameplaySceneName) &&
                            Application.CanStreamedLevelBeLoaded(legacyMenu.gameplaySceneName))
            ? legacyMenu.gameplaySceneName
            : StageCatalog.DefaultStage1Scene;

        List<StageDefinition> fases = StageCatalog.CreateDefaultStages(cenaFase1);
        stageSelectUI.Initialize(
            fases,
            fontePixelTTF,
            somNavegar,
            somConfirmar,
            somVoltar,
            AoFecharSelecaoDeFases
        );
    }

    public void AbrirSelecaoDeFases()
    {
        if (stageSelectUI == null)
        {
            ConfigurarSelecaoDeFases();
        }

        FecharSubtelas(tocarSom: false);
        DefinirVisibilidadeItensMenuPrincipal(false);
        frameAbriuSubtela = Time.frameCount;
        stageSelectUI.Open();
    }

    void AoFecharSelecaoDeFases()
    {
        DefinirVisibilidadeItensMenuPrincipal(true);
        frameAbriuSubtela = Time.frameCount;
    }

    void DefinirVisibilidadeItensMenuPrincipal(bool visivel)
    {
        for (int i = 0; i < menuItemRects.Count; i++)
        {
            if (menuItemRects[i] != null)
            {
                menuItemRects[i].gameObject.SetActive(visivel);
            }
        }

        if (footerControlBarObj != null)
        {
            footerControlBarObj.SetActive(visivel);
        }

        if (footerHintTextObj != null)
        {
            footerHintTextObj.SetActive(visivel);
        }
    }

    IEnumerator IniciarJogoRotina()
    {
        iniciandoJogo = true;
        Time.timeScale = 1f;
        yield return new WaitForSecondsRealtime(0.25f);

        if (legacyMenu != null && !string.IsNullOrEmpty(legacyMenu.gameplaySceneName) &&
            Application.CanStreamedLevelBeLoaded(legacyMenu.gameplaySceneName))
        {
            SceneManager.LoadScene(legacyMenu.gameplaySceneName);
        }
        else if (Application.CanStreamedLevelBeLoaded("SampleScene"))
        {
            SceneManager.LoadScene("SampleScene");
        }
        else
        {
            int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
            if (nextIndex < SceneManager.sceneCountInBuildSettings)
                SceneManager.LoadScene(nextIndex);
            else
                iniciandoJogo = false;
        }
    }

    void SalvarPosicoesBase()
    {
        if (gokuTransform != null)
        {
            gokuPosBase = gokuTransform.anchoredPosition;
            gokuEscalaBase = gokuTransform.localScale;
        }
        if (freezaTransform != null)
        {
            freezaPosBase = freezaTransform.anchoredPosition;
            freezaEscalaBase = freezaTransform.localScale;
        }
        if (logoTransform != null)
        {
            logoPosBase = logoTransform.anchoredPosition;
            logoEscalaBase = logoTransform.localScale;
        }
        if (sagaSubtituloContainer != null)
        {
            sagaSubtituloPosBase = sagaSubtituloContainer.anchoredPosition;
        }
    }

    void CarregarEAplicarFonteEmTudo()
    {
        if (fontePixelTTF == null)
            fontePixelTTF = Resources.Load<Font>("Fonts/PressStart2P-Regular");

        if (fontePixelTTF != null && fontePixelTTF.material != null && fontePixelTTF.material.mainTexture != null)
            fontePixelTTF.material.mainTexture.filterMode = FilterMode.Point;

        Text[] todosTextos = FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Text t in todosTextos)
        {
            if (fontePixelTTF != null) t.font = fontePixelTTF;
            AdicionarContornoPixel(t.gameObject);
        }

        if (fontePixelTMP != null)
        {
            TextMeshProUGUI[] todosTMP = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (TextMeshProUGUI tmp in todosTMP)
            {
                tmp.font = fontePixelTMP;
                tmp.outlineWidth = 0.25f;
                tmp.outlineColor = new Color32(10, 22, 70, 255);
            }
        }
    }

    void AdicionarContornoPixel(GameObject obj)
    {
        float dist = Mathf.Max(1.5f, 1.15f * uiScaleFactor);

        Outline outline = obj.GetComponent<Outline>();
        if (outline == null) outline = obj.AddComponent<Outline>();
        outline.effectColor = new Color32(8, 18, 58, 255);
        outline.effectDistance = new Vector2(dist, -dist);

        Shadow shadow = obj.GetComponent<Shadow>();
        if (shadow == null) shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color32(5, 10, 30, 255);
        shadow.effectDistance = new Vector2(0f, -dist * 1.4f);
    }

    void Update()
    {
        float t = Time.time;
        float tempoDesdeAbertura = t - tempoInicioMenu;

        float offsetFlutuacaoLogo = Mathf.Sin(t * 2.6f) * 2.2f * uiScaleFactor;
        float entradaOffsetY = 0f;
        float entradaEscala = 1f;

        if (tempoDesdeAbertura < 0.65f)
        {
            float p = tempoDesdeAbertura / 0.65f;
            float quique = Mathf.Sin(p * Mathf.PI * 2.5f) * (1f - p);
            entradaOffsetY = (1f - p) * 24f * uiScaleFactor - quique * 8f * uiScaleFactor;
            entradaEscala = 1f + quique * 0.07f;
        }

        float cicloFlash = t % 3.2f;
        bool emFlash = cicloFlash > 2.80f;
        float fatorFlash = emFlash ? Mathf.Sin(((cicloFlash - 2.80f) / 0.40f) * Mathf.PI) : 0f;

        if (logoTransform != null)
        {
            float pulsoLogo = 1f + Mathf.Sin(t * 3.2f) * 0.012f;
            logoTransform.anchoredPosition = logoPosBase + new Vector2(0f, entradaOffsetY + offsetFlutuacaoLogo);
            logoTransform.localScale = logoEscalaBase * (entradaEscala * pulsoLogo + fatorFlash * 0.035f);

            if (logoImage != null)
            {
                float brilho = 1f + fatorFlash * 0.48f;
                logoImage.color = new Color(brilho, brilho, 1f + fatorFlash * 0.22f, 1f);
            }
        }

        if (sagaSubtituloContainer != null)
        {
            sagaSubtituloContainer.anchoredPosition = sagaSubtituloPosBase + new Vector2(0f, entradaOffsetY + offsetFlutuacaoLogo);
            sagaSubtituloContainer.localScale = Vector3.one * (entradaEscala + fatorFlash * 0.025f);
        }

        for (int i = 0; i < raiosDeLuz.Count; i++)
        {
            if (raiosDeLuz[i] == null) continue;
            float alfa = 0.14f + Mathf.Sin(t * 1.1f + i * 1.6f) * 0.055f;
            Color c = raiosDeLuz[i].color;
            c.a = Mathf.Clamp(alfa, 0.06f, 0.22f);
            raiosDeLuz[i].color = c;
        }

        if (auraGokuImg != null)
        {
            float alfaGoku = 0.24f + Mathf.Sin(t * 3.1f) * 0.08f;
            auraGokuImg.color = new Color(1f, 0.85f, 0.32f, alfaGoku);
        }

        if (auraFreezaImg != null)
        {
            float alfaFreeza = 0.22f + Mathf.Sin(t * 2.7f + 1.4f) * 0.08f;
            auraFreezaImg.color = new Color(0.76f, 0.42f, 1f, alfaFreeza);
        }

        if (haloLogoImg != null)
        {
            float alfaHalo = 0.18f + fatorFlash * 0.25f + Mathf.Sin(t * 2.2f) * 0.04f;
            haloLogoImg.color = new Color(1f, 0.88f, 0.35f, alfaHalo);
        }

        if (logoFlashGlintRt != null && logoFlashGlintImg != null)
        {
            if (emFlash)
            {
                float progresso = (cicloFlash - 2.80f) / 0.40f;
                float posXVarredura = Mathf.Lerp(-120f, 120f, progresso) * uiScaleFactor;
                logoFlashGlintRt.anchoredPosition = new Vector2(posXVarredura, 0f);
                logoFlashGlintImg.color = new Color(1f, 1f, 0.92f, fatorFlash * 0.65f);
            }
            else
            {
                logoFlashGlintImg.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        AtualizarParticulas(t);
    }

    void TravaPosicaoPersonagens(float t)
    {
        if (gokuTransform != null)
        {
            gokuTransform.anchorMin = new Vector2(0.5f, 0f);
            gokuTransform.anchorMax = new Vector2(0.5f, 0f);
            gokuTransform.pivot = new Vector2(0.5f, 0f);

            float cicloGoku = Mathf.Sin(t * 2.2f);
            gokuTransform.anchoredPosition = gokuPosBase + new Vector2(0f, cicloGoku * 1.1f * uiScaleFactor);
            float pulsoUniforme = 1f + cicloGoku * 0.004f;
            gokuTransform.localScale = new Vector3(
                gokuEscalaBase.x * pulsoUniforme,
                gokuEscalaBase.y * pulsoUniforme,
                gokuEscalaBase.z
            );
        }

        if (freezaTransform != null && freezaTransform != gokuTransform)
        {
            freezaTransform.anchorMin = new Vector2(0.5f, 0f);
            freezaTransform.anchorMax = new Vector2(0.5f, 0f);
            freezaTransform.pivot = new Vector2(0.5f, 0f);

            float cicloFreeza = Mathf.Sin(t * 2.0f + 1.2f);
            freezaTransform.anchoredPosition = freezaPosBase + new Vector2(0f, cicloFreeza * 1.1f * uiScaleFactor);
            float pulsoUniforme = 1f + cicloFreeza * 0.004f;
            freezaTransform.localScale = new Vector3(
                freezaEscalaBase.x * pulsoUniforme,
                freezaEscalaBase.y * pulsoUniforme,
                freezaEscalaBase.z
            );
        }
    }

    void AtualizarVisualPolidoDoMenu(float t)
    {
        float cicloAnel = (t * 0.9f) % 1f;
        float cicloBrilhoBotao = ((t * 0.65f) % 1f);

        for (int i = 0; i < menuItemRects.Count; i++)
        {
            bool ativo = (i == menuSelecionadoIndex);

            if (menuItemRects[i] != null && i < menuItemBasePositions.Count)
            {
                Vector2 alvo = menuItemBasePositions[i] + new Vector2(ativo ? -6f * uiScaleFactor : 0f, 0f);
                menuItemRects[i].anchoredPosition = Vector2.Lerp(menuItemRects[i].anchoredPosition, alvo, Time.unscaledDeltaTime * 18f);
            }

            if (i < customHighlightBgs.Count && customHighlightBgs[i] != null)
            {
                if (ativo)
                {
                    byte alphaPulso = (byte)(210 + Mathf.RoundToInt(Mathf.Sin(t * 5f) * 20f));
                    customHighlightBgs[i].color = new Color32(14, 58, 145, alphaPulso);
                }
                else
                {
                    customHighlightBgs[i].color = new Color32(8, 22, 56, 125);
                }
            }

            if (i < customButtonShimmers.Count && customButtonShimmers[i] != null)
            {
                customButtonShimmers[i].gameObject.SetActive(ativo);
                if (ativo)
                {
                    float posX = Mathf.Lerp(-110f, 110f, cicloBrilhoBotao) * uiScaleFactor;
                    customButtonShimmers[i].anchoredPosition = new Vector2(posX, 0f);
                }
            }

            if (i < customLeftAccents.Count && customLeftAccents[i] != null)
                customLeftAccents[i].enabled = ativo;

            if (i < customTopLines.Count && customTopLines[i] != null)
            {
                customTopLines[i].enabled = true;
                customTopLines[i].color = ativo ? new Color32(255, 214, 40, 245) : new Color32(95, 185, 255, 75);
            }

            if (i < customBottomLines.Count && customBottomLines[i] != null)
            {
                customBottomLines[i].enabled = true;
                customBottomLines[i].color = ativo ? new Color32(255, 214, 40, 245) : new Color32(95, 185, 255, 75);
            }

            if (i < dragonBallIcons.Count && dragonBallIcons[i] != null)
            {
                Image ball = dragonBallIcons[i];
                ball.rectTransform.anchoredPosition = new Vector2(20f * uiScaleFactor, 0f);

                if (ativo)
                {
                    float pulso = 1.06f + Mathf.Sin(t * 6.5f) * 0.08f;
                    ball.color = Color.white;
                    ball.rectTransform.localScale = Vector3.one * pulso;
                }
                else
                {
                    ball.color = new Color(0.78f, 0.72f, 0.60f, 0.62f);
                    ball.rectTransform.localScale = Vector3.one * 0.92f;
                }
            }

            if (i < dragonBallGlows.Count && dragonBallGlows[i] != null)
            {
                dragonBallGlows[i].color = ativo
                    ? new Color(1f, 0.80f, 0.18f, 0.48f + Mathf.Sin(t * 6.5f) * 0.14f)
                    : new Color(1f, 0.80f, 0.18f, 0f);
            }

            if (i < dragonBallPulseRings.Count && dragonBallPulseRings[i] != null)
            {
                Image ring = dragonBallPulseRings[i];
                if (ativo)
                {
                    float escalaAnel = Mathf.Lerp(0.85f, 1.75f, cicloAnel);
                    ring.rectTransform.localScale = Vector3.one * escalaAnel;
                    ring.color = new Color(1f, 0.88f, 0.30f, (1f - cicloAnel) * 0.75f);
                }
                else
                {
                    ring.color = new Color(1f, 0.88f, 0.30f, 0f);
                }
            }

            if (i < menuItemLabels.Count && menuItemLabels[i] != null)
            {
                Text lbl = menuItemLabels[i];
                string limpo = lbl.text.Trim();
                if (lbl.text != limpo) lbl.text = limpo;

                RectTransform lblRt = lbl.rectTransform;
                lblRt.offsetMin = new Vector2(39f * uiScaleFactor, -13f * uiScaleFactor);
                lblRt.offsetMax = new Vector2(-18f * uiScaleFactor, 13f * uiScaleFactor);
                lbl.color = ativo ? new Color32(255, 224, 48, 255) : new Color32(240, 245, 255, 240);
            }

            if (i < menuItemArrows.Count && menuItemArrows[i] != null)
            {
                menuItemArrows[i].enabled = ativo;
                if (ativo)
                {
                    float offsetSeta = Mathf.Sin(t * 8f) * 2.2f * uiScaleFactor;
                    menuItemArrows[i].rectTransform.anchoredPosition = new Vector2((-6f * uiScaleFactor) + offsetSeta, 0f);
                }
            }
        }
    }

    void LateUpdate()
    {
        if (legacyMenu != null && legacyMenu.enabled)
            legacyMenu.enabled = false;

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            EventSystem.current.SetSelectedGameObject(null);

        TravaPosicaoPersonagens(Time.time);

        if (stageSelectUI != null && (stageSelectUI.IsOpen || stageSelectUI.IsTransitioning))
            return;

        AtualizarVisualPolidoDoMenu(Time.time);

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool enterPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame;
        bool escPressed = kb.escapeKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
        bool upPressed = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
        bool downPressed = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
        bool leftPressed = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
        bool rightPressed = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;

        bool creditosAberto = painelCreditosExato != null && painelCreditosExato.activeSelf;
        bool opcoesAberto = painelOpcoesExato != null && painelOpcoesExato.activeSelf;

        if (!creditosAberto && !opcoesAberto)
        {
            if (Time.frameCount <= frameAbriuSubtela + 1)
                return;
            if (upPressed)
            {
                menuSelecionadoIndex = (menuSelecionadoIndex + 3) % 4;
                TocarSfx(somNavegar);
            }
            else if (downPressed)
            {
                menuSelecionadoIndex = (menuSelecionadoIndex + 1) % 4;
                TocarSfx(somNavegar);
            }
            else if (enterPressed)
            {
                ExecutarAcaoPorIndice(menuSelecionadoIndex);
            }
            return;
        }

        if (creditosAberto)
        {
            if (modalPanelAntigo != null && modalPanelAntigo.activeSelf)
                modalPanelAntigo.SetActive(false);

            if (textoPiscanteVoltar != null)
            {
                Color c = textoPiscanteVoltar.color;
                c.a = (Time.time % 1.0f) < 0.65f ? 1f : 0.25f;
                textoPiscanteVoltar.color = c;
            }

            if (Time.frameCount > frameAbriuSubtela + 2 && (enterPressed || escPressed))
                FecharSubtelas();
        }

        if (opcoesAberto && Time.frameCount > frameAbriuSubtela + 2)
        {
            if (upPressed)
            {
                opcaoSelecionadaIndex = (opcaoSelecionadaIndex + 3) % 4;
                TocarSfx(somNavegar);
                AtualizarVisualOpcoes();
            }
            else if (downPressed)
            {
                opcaoSelecionadaIndex = (opcaoSelecionadaIndex + 1) % 4;
                TocarSfx(somNavegar);
                AtualizarVisualOpcoes();
            }
            else if (leftPressed)
            {
                AlterarOpcao(-1);
            }
            else if (rightPressed)
            {
                AlterarOpcao(1);
            }
            else if (enterPressed)
            {
                if (opcaoSelecionadaIndex == 3) FecharSubtelas();
                else AlterarOpcao(1);
            }
            else if (escPressed)
            {
                FecharSubtelas();
            }
        }
    }

    public void AoInteragirOpcao(int index, bool clicar)
    {
        opcaoSelecionadaIndex = index;
        AtualizarVisualOpcoes();

        if (!clicar)
        {
            TocarSfx(somNavegar);
            return;
        }

        if (index == 3)
            FecharSubtelas();
        else
            AlterarOpcao(1);
    }

    void AlterarOpcao(int delta)
    {
        // Reutiliza o gerenciador compartilhado GameSettings (mesma lógica do menu de pausa in-game)
        GameSettings.AdjustOptionByIndex(opcaoSelecionadaIndex, delta);

        if (opcaoSelecionadaIndex == (int)GameOptionId.MusicVolume &&
            !SoundManager.HasInstance && bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.volume = GameSettings.MusicVolume;
        }

        TocarSfx(somNavegar);
        AtualizarVisualOpcoes();
    }

    void AtualizarVisualOpcoes()
    {
        Color32 amarelo = new Color32(255, 224, 48, 255);
        Color32 branco = new Color32(245, 250, 255, 255);

        for (int i = 0; i < opcoesRowHighlights.Count; i++)
        {
            if (opcoesRowHighlights[i] == null) continue;
            opcoesRowHighlights[i].color = (i == opcaoSelecionadaIndex)
                ? new Color32(16, 62, 152, 175)
                : new Color32(10, 28, 72, 70);
        }

        if (txtValorMusica != null)
        {
            string sel = opcaoSelecionadaIndex == 0 ? "> " : "  ";
            txtValorMusica.text = $"{sel}{GameSettings.GetOptionLabel(GameOptionId.MusicVolume),-15} {GameSettings.GetOptionValueText(GameOptionId.MusicVolume, includeBar: true)}";
            txtValorMusica.color = opcaoSelecionadaIndex == 0 ? amarelo : branco;
        }
        if (txtValorSonsEspeciais != null)
        {
            string sel = opcaoSelecionadaIndex == 1 ? "> " : "  ";
            txtValorSonsEspeciais.text = $"{sel}{GameSettings.GetOptionLabel(GameOptionId.SfxVolume),-15} {GameSettings.GetOptionValueText(GameOptionId.SfxVolume, includeBar: true)}";
            txtValorSonsEspeciais.color = opcaoSelecionadaIndex == 1 ? amarelo : branco;
        }
        if (txtValorDificuldade != null)
        {
            string sel = opcaoSelecionadaIndex == 2 ? "> " : "  ";
            txtValorDificuldade.text = $"{sel}{GameSettings.GetOptionLabel(GameOptionId.Difficulty),-15} {GameSettings.GetOptionValueText(GameOptionId.Difficulty, includeBar: true)}";
            txtValorDificuldade.color = opcaoSelecionadaIndex == 2 ? amarelo : branco;
        }
        if (txtOpcaoVoltar != null)
        {
            string sel = opcaoSelecionadaIndex == 3 ? "> " : "  ";
            txtOpcaoVoltar.text = $"{sel}VOLTAR";
            txtOpcaoVoltar.color = opcaoSelecionadaIndex == 3 ? amarelo : branco;
        }
    }

    void ConstruirPainelOpcoes()
    {
        if (targetCanvas == null) return;

        opcoesRowHighlights.Clear();

        painelOpcoesExato = new GameObject("PainelOpcoes_Oficial", typeof(RectTransform), typeof(Image));
        painelOpcoesExato.transform.SetParent(targetCanvas.transform, false);
        EsticarTelaInteira(painelOpcoesExato.GetComponent<RectTransform>());
        painelOpcoesExato.GetComponent<Image>().color = new Color32(4, 10, 26, 65);

        GameObject caixa = new GameObject("PainelAzulTransparente", typeof(RectTransform), typeof(Image));
        caixa.transform.SetParent(painelOpcoesExato.transform, false);
        RectTransform caixaRt = caixa.GetComponent<RectTransform>();
        caixaRt.sizeDelta = new Vector2(490f * uiScaleFactor, 226f * uiScaleFactor);
        caixa.GetComponent<Image>().color = new Color32(8, 24, 64, 185);

        CriarDetalhesEstiloMenuNoPainel(caixaRt, 56f);

        Color32 amarelo = new Color32(255, 220, 42, 255);

        CriarLinhaTexto(caixa.transform, "OPÇÕES", 13, amarelo, 80f);

        txtValorMusica = CriarLinhaTextoOpcao(caixa.transform, 28f, 0);
        txtValorSonsEspeciais = CriarLinhaTextoOpcao(caixa.transform, -6f, 1);
        txtValorDificuldade = CriarLinhaTextoOpcao(caixa.transform, -40f, 2);
        txtOpcaoVoltar = CriarLinhaTextoOpcao(caixa.transform, -74f, 3);

        AtualizarVisualOpcoes();
        painelOpcoesExato.SetActive(false);
    }

    Text CriarLinhaTextoOpcao(Transform pai, float posYBase, int indexOpcao)
    {
        GameObject rowBg = new GameObject("RowBg_" + indexOpcao, typeof(RectTransform), typeof(Image));
        rowBg.transform.SetParent(pai, false);
        RectTransform rowRt = rowBg.GetComponent<RectTransform>();
        rowRt.sizeDelta = new Vector2(448f * uiScaleFactor, 26f * uiScaleFactor);
        rowRt.anchoredPosition = new Vector2(0f, posYBase * uiScaleFactor);
        Image rowImg = rowBg.GetComponent<Image>();
        rowImg.color = new Color32(10, 28, 72, 70);
        rowImg.raycastTarget = true;
        opcoesRowHighlights.Add(rowImg);

        OptionItemInteraction optInt = rowBg.AddComponent<OptionItemInteraction>();
        optInt.controller = this;
        optInt.optionIndex = indexOpcao;

        Text txt = CriarLinhaTexto(pai, "", 8.5f, Color.white, posYBase);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.raycastTarget = false;

        RectTransform rt = txt.rectTransform;
        rt.sizeDelta = new Vector2(424f * uiScaleFactor, 26f * uiScaleFactor);
        rt.anchoredPosition = new Vector2(6f * uiScaleFactor, posYBase * uiScaleFactor);

        return txt;
    }

    void ConstruirCreditosIdenticosAoPrint()
    {
        if (targetCanvas == null) return;

        painelCreditosExato = new GameObject("PainelCreditos_Oficial", typeof(RectTransform), typeof(Image));
        painelCreditosExato.transform.SetParent(targetCanvas.transform, false);
        EsticarTelaInteira(painelCreditosExato.GetComponent<RectTransform>());
        painelCreditosExato.GetComponent<Image>().color = new Color32(4, 10, 26, 65);

        GameObject caixa = new GameObject("PainelAzulTransparente", typeof(RectTransform), typeof(Image));
        caixa.transform.SetParent(painelCreditosExato.transform, false);
        RectTransform caixaRt = caixa.GetComponent<RectTransform>();
        caixaRt.anchoredPosition = new Vector2(0f, 4f * uiScaleFactor);
        caixaRt.sizeDelta = new Vector2(460f * uiScaleFactor, 294f * uiScaleFactor);
        caixa.GetComponent<Image>().color = new Color32(8, 24, 64, 185);

        CriarDetalhesEstiloMenuNoPainel(caixaRt, 104f, -96f);

        Color32 corBranca = new Color32(255, 255, 255, 255);
        Color32 corAmarela = new Color32(255, 220, 42, 255);

        CriarLinhaTexto(caixa.transform, "CRÉDITOS", 12, corBranca, 122f);

        CriarLinhaTexto(caixa.transform, "INTERFACES E ÁUDIOS", 8, corAmarela, 88f);
        CriarLinhaTexto(caixa.transform, "DURAN JUNIOR", 10, corBranca, 69f);

        CriarLinhaTexto(caixa.transform, "CENÁRIO E SPRITES", 8, corAmarela, 39f);
        CriarLinhaTexto(caixa.transform, "FELIPE ESTIVAL", 10, corBranca, 20f);

        CriarLinhaTexto(caixa.transform, "DIFICULDADES E MOVESET", 8, corAmarela, -10f);
        CriarLinhaTexto(caixa.transform, "GABRIEL MARTINS", 10, corBranca, -29f);

        CriarLinhaTexto(caixa.transform, "TRANSIÇÕES E ACABAMENTOS", 8, corAmarela, -59f);
        CriarLinhaTexto(caixa.transform, "ARTHUR GOULART", 10, corBranca, -78f);

        textoPiscanteVoltar = CriarLinhaTexto(caixa.transform, "ENTER PARA VOLTAR", 8, corAmarela, -114f);
        painelCreditosExato.SetActive(false);
    }

    Text CriarLinhaTexto(Transform pai, string conteudo, float tamanhoFonteBase, Color32 cor, float posYBase)
    {
        GameObject go = new GameObject("Txt_" + conteudo, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(pai, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = new Vector2(0f, posYBase * uiScaleFactor);
        rt.sizeDelta = new Vector2(440f * uiScaleFactor, 24f * uiScaleFactor);

        Text txt = go.GetComponent<Text>();
        txt.text = conteudo;
        txt.font = fontePixelTTF != null ? fontePixelTTF : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = Mathf.RoundToInt(tamanhoFonteBase * uiScaleFactor);
        txt.color = cor;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        AdicionarContornoPixel(go);
        return txt;
    }

    public void AbrirOpcoes()
    {
        FecharSubtelas(tocarSom: false);

        opcaoSelecionadaIndex = 0;
        AtualizarVisualOpcoes();
        if (painelOpcoesExato != null)
        {
            painelOpcoesExato.SetActive(true);
            painelOpcoesExato.transform.SetAsLastSibling();
            frameAbriuSubtela = Time.frameCount;
        }
        TocarSfx(somConfirmar);
    }

    public void AbrirCreditos()
    {
        FecharSubtelas(tocarSom: false);

        if (painelCreditosExato != null)
        {
            painelCreditosExato.SetActive(true);
            painelCreditosExato.transform.SetAsLastSibling();
            frameAbriuSubtela = Time.frameCount;
        }
        TocarSfx(somConfirmar);
    }

    public void FecharSubtelas(bool tocarSom = true)
    {
        if (painelCreditosExato != null) painelCreditosExato.SetActive(false);
        if (painelOpcoesExato != null) painelOpcoesExato.SetActive(false);
        if (modalPanelAntigo != null) modalPanelAntigo.SetActive(false);
        if (tocarSom) TocarSfx(somVoltar);
    }

    void TocarSfx(AudioClip clip)
    {
        if (clip != null)
        {
            if (SoundManager.HasInstance)
            {
                SoundManager.Instance.PlayGlobalSfx(clip);
                return;
            }
            if (sfxSource != null)
                sfxSource.PlayOneShot(clip, GameSettings.SfxVolume);
        }
        else if (SoundManager.HasInstance)
        {
            SoundManager.Instance.PlayMenuNavigate();
        }
    }

    void CriarCamadasDeEfeitos()
    {
        if (targetCanvas == null) return;

        GameObject fundoObj = new GameObject("EfeitosLuzFundo", typeof(RectTransform));
        fundoObj.transform.SetParent(targetCanvas.transform, false);
        fundoObj.transform.SetSiblingIndex(1);
        camadaEfeitosFundo = fundoObj.GetComponent<RectTransform>();
        EsticarTelaInteira(camadaEfeitosFundo);

        GameObject frenteObj = new GameObject("EfeitosVentoFrente", typeof(RectTransform));
        frenteObj.transform.SetParent(targetCanvas.transform, false);
        camadaEfeitosFrente = frenteObj.GetComponent<RectTransform>();
        EsticarTelaInteira(camadaEfeitosFrente);
    }

    void CriarVinhetaCinematic()
    {
        Sprite spriteGrad = GerarSpriteGradienteVertical();

        GameObject topVig = new GameObject("VinhetaTopo", typeof(RectTransform), typeof(Image));
        topVig.transform.SetParent(camadaEfeitosFundo, false);
        RectTransform topRt = topVig.GetComponent<RectTransform>();
        topRt.anchorMin = new Vector2(0f, 1f);
        topRt.anchorMax = new Vector2(1f, 1f);
        topRt.pivot = new Vector2(0.5f, 1f);
        topRt.sizeDelta = new Vector2(0f, 95f * uiScaleFactor);
        topRt.anchoredPosition = Vector2.zero;
        Image topImg = topVig.GetComponent<Image>();
        topImg.sprite = spriteGrad;
        topImg.color = new Color(0.02f, 0.08f, 0.18f, 0.42f);
        topImg.raycastTarget = false;

        GameObject botVig = new GameObject("VinhetaBase", typeof(RectTransform), typeof(Image));
        botVig.transform.SetParent(camadaEfeitosFundo, false);
        RectTransform botRt = botVig.GetComponent<RectTransform>();
        botRt.anchorMin = new Vector2(0f, 0f);
        botRt.anchorMax = new Vector2(1f, 0f);
        botRt.pivot = new Vector2(0.5f, 0f);
        botRt.sizeDelta = new Vector2(0f, 65f * uiScaleFactor);
        botRt.anchoredPosition = Vector2.zero;
        botRt.localScale = new Vector3(1f, -1f, 1f);
        Image botImg = botVig.GetComponent<Image>();
        botImg.sprite = spriteGrad;
        botImg.color = new Color(0.01f, 0.05f, 0.14f, 0.55f);
        botImg.raycastTarget = false;
    }

    void CriarRaiosDeLuz()
    {
        Sprite spriteLuz = GerarSpriteRaioDeLuz();
        float[] posicoesX = { -210f, -75f, 55f, 195f };
        float[] larguras = { 145f, 190f, 135f, 120f };

        for (int i = 0; i < posicoesX.Length; i++)
        {
            GameObject raio = new GameObject("RaioLuz_" + i, typeof(RectTransform), typeof(Image));
            raio.transform.SetParent(camadaEfeitosFundo, false);

            RectTransform rt = raio.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(posicoesX[i] * uiScaleFactor, 35f * uiScaleFactor);
            rt.sizeDelta = new Vector2(larguras[i] * uiScaleFactor, 500f * uiScaleFactor);
            rt.localRotation = Quaternion.Euler(0f, 0f, -26f);

            Image img = raio.GetComponent<Image>();
            img.sprite = spriteLuz;
            img.color = new Color(0.85f, 1f, 0.90f, 0.15f);
            img.raycastTarget = false;
            raiosDeLuz.Add(img);
        }
    }

    void CriarLuzesDeDestaquePersonagensELogo()
    {
        Sprite brilhoRadial = GerarSpriteBrilhoRadial();

        if (gokuTransform != null)
        {
            GameObject auraGokuObj = new GameObject("AuraKiGoku", typeof(RectTransform), typeof(Image));
            auraGokuObj.transform.SetParent(targetCanvas.transform, false);
            auraGokuObj.transform.SetSiblingIndex(gokuTransform.GetSiblingIndex());

            RectTransform rtG = auraGokuObj.GetComponent<RectTransform>();
            rtG.anchorMin = new Vector2(0.5f, 0f);
            rtG.anchorMax = new Vector2(0.5f, 0f);
            rtG.pivot = new Vector2(0.5f, 0f);
            rtG.sizeDelta = new Vector2(170f * uiScaleFactor, 220f * uiScaleFactor);
            rtG.anchoredPosition = new Vector2(-32f * uiScaleFactor, 6f * uiScaleFactor);

            auraGokuImg = auraGokuObj.GetComponent<Image>();
            auraGokuImg.sprite = brilhoRadial;
            auraGokuImg.color = new Color(1f, 0.85f, 0.32f, 0.24f);
            auraGokuImg.raycastTarget = false;

            GameObject auraFreezaObj = new GameObject("AuraKiFreeza", typeof(RectTransform), typeof(Image));
            auraFreezaObj.transform.SetParent(targetCanvas.transform, false);
            auraFreezaObj.transform.SetSiblingIndex(gokuTransform.GetSiblingIndex());

            RectTransform rtF = auraFreezaObj.GetComponent<RectTransform>();
            rtF.anchorMin = new Vector2(0.5f, 0f);
            rtF.anchorMax = new Vector2(0.5f, 0f);
            rtF.pivot = new Vector2(0.5f, 0f);
            rtF.sizeDelta = new Vector2(150f * uiScaleFactor, 195f * uiScaleFactor);
            rtF.anchoredPosition = new Vector2(20f * uiScaleFactor, 6f * uiScaleFactor);

            auraFreezaImg = auraFreezaObj.GetComponent<Image>();
            auraFreezaImg.sprite = brilhoRadial;
            auraFreezaImg.color = new Color(0.76f, 0.42f, 1f, 0.22f);
            auraFreezaImg.raycastTarget = false;
        }

        if (logoTransform != null)
        {
            GameObject haloObj = new GameObject("HaloLuzLogo", typeof(RectTransform), typeof(Image));
            haloObj.transform.SetParent(targetCanvas.transform, false);
            haloObj.transform.SetSiblingIndex(logoTransform.GetSiblingIndex());

            RectTransform rt = haloObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(300f * uiScaleFactor, 130f * uiScaleFactor);
            rt.anchoredPosition = logoTransform.anchoredPosition;

            haloLogoImg = haloObj.GetComponent<Image>();
            haloLogoImg.sprite = brilhoRadial;
            haloLogoImg.color = new Color(1f, 0.88f, 0.35f, 0.18f);
            haloLogoImg.raycastTarget = false;

            GameObject glintObj = new GameObject("LogoReflexoLuz", typeof(RectTransform), typeof(Image));
            glintObj.transform.SetParent(logoTransform, false);
            logoFlashGlintRt = glintObj.GetComponent<RectTransform>();
            logoFlashGlintRt.sizeDelta = new Vector2(36f * uiScaleFactor, 110f * uiScaleFactor);
            logoFlashGlintRt.localRotation = Quaternion.Euler(0f, 0f, -22f);

            logoFlashGlintImg = glintObj.GetComponent<Image>();
            logoFlashGlintImg.sprite = GerarSpriteRaioDeLuz();
            logoFlashGlintImg.color = new Color(1f, 1f, 1f, 0f);
            logoFlashGlintImg.raycastTarget = false;
        }
    }

    void CriarFolhasDeNamekusei(int quantidade)
    {
        Sprite spriteFolha = GerarSpriteFolhaPixel();
        Color[] tonsNamek = {
            new Color32(56, 232, 152, 225),
            new Color32(34, 196, 126, 215),
            new Color32(150, 255, 200, 210)
        };

        for (int i = 0; i < quantidade; i++)
        {
            GameObject folha = new GameObject("FolhaVento_" + i, typeof(RectTransform), typeof(Image));
            folha.transform.SetParent(camadaEfeitosFrente, false);

            RectTransform rt = folha.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(Random.Range(-340f, 340f) * uiScaleFactor, Random.Range(-190f, 190f) * uiScaleFactor);
            float escala = Random.Range(0.9f, 1.6f) * uiScaleFactor;
            rt.sizeDelta = new Vector2(6f * escala, 3f * escala);

            Image img = folha.GetComponent<Image>();
            img.sprite = spriteFolha;
            img.color = tonsNamek[i % tonsNamek.Length];
            img.raycastTarget = false;

            particulas.Add(new ParticulaVento
            {
                rect = rt,
                img = img,
                velocidadeX = Random.Range(38f, 75f) * uiScaleFactor,
                velocidadeY = Random.Range(-14f, -4f) * uiScaleFactor,
                freqOnda = Random.Range(1.8f, 3.5f),
                ampOnda = Random.Range(10f, 24f) * uiScaleFactor,
                fase = Random.Range(0f, 6.28f),
                velRotacao = Random.Range(-140f, 140f),
                ehKi = false
            });
        }
    }

    void CriarParticulasDeKi(int quantidade)
    {
        Sprite spritePonto = GerarSpriteBrilhoPixel();
        Color[] coresKi = {
            new Color32(255, 224, 64, 230),
            new Color32(140, 255, 225, 210),
            new Color32(215, 145, 255, 200)
        };

        for (int i = 0; i < quantidade; i++)
        {
            GameObject ki = new GameObject("ParticulaKi_" + i, typeof(RectTransform), typeof(Image));
            ki.transform.SetParent(camadaEfeitosFrente, false);

            RectTransform rt = ki.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(Random.Range(-310f, 310f) * uiScaleFactor, Random.Range(-180f, 180f) * uiScaleFactor);
            float tam = Random.Range(2f, 4f) * uiScaleFactor;
            rt.sizeDelta = new Vector2(tam, tam);

            Image img = ki.GetComponent<Image>();
            img.sprite = spritePonto;
            img.color = coresKi[i % coresKi.Length];
            img.raycastTarget = false;

            particulas.Add(new ParticulaVento
            {
                rect = rt,
                img = img,
                velocidadeX = Random.Range(-8f, 12f) * uiScaleFactor,
                velocidadeY = Random.Range(16f, 34f) * uiScaleFactor,
                freqOnda = Random.Range(2f, 4f),
                ampOnda = Random.Range(6f, 14f) * uiScaleFactor,
                fase = Random.Range(0f, 6.28f),
                velRotacao = 0f,
                ehKi = true
            });
        }
    }

    void AtualizarParticulas(float t)
    {
        float dt = Time.deltaTime;
        float limiteX = 345f * uiScaleFactor;
        float limiteY = 195f * uiScaleFactor;

        for (int i = 0; i < particulas.Count; i++)
        {
            ParticulaVento p = particulas[i];
            if (p.rect == null) continue;

            Vector2 pos = p.rect.anchoredPosition;

            if (p.ehKi)
            {
                pos.y += p.velocidadeY * dt;
                pos.x += Mathf.Sin(t * p.freqOnda + p.fase) * p.ampOnda * dt;

                Color c = p.img.color;
                c.a = 0.35f + Mathf.Abs(Mathf.Sin(t * 2.5f + p.fase)) * 0.55f;
                p.img.color = c;

                if (pos.y > limiteY)
                {
                    pos.y = -limiteY;
                    pos.x = Random.Range(-limiteX, limiteX);
                }
            }
            else
            {
                pos.x += p.velocidadeX * dt;
                pos.y += (p.velocidadeY + Mathf.Sin(t * p.freqOnda + p.fase) * p.ampOnda) * dt;
                p.rect.Rotate(0f, 0f, p.velRotacao * dt);

                if (pos.x > limiteX)
                {
                    pos.x = -limiteX;
                    pos.y = Random.Range(-limiteY, limiteY);
                }
                if (pos.y < -limiteY) pos.y = limiteY;
            }

            p.rect.anchoredPosition = pos;
        }
    }

    void EsticarTelaInteira(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    Sprite GerarSpriteFolhaPixel()
    {
        Texture2D tex = new Texture2D(6, 3, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color t = Color.clear;
        Color w = Color.white;
        Color[] pixels = {
            t, w, w, w, t, t,
            w, w, w, w, w, t,
            t, t, w, w, w, w
        };
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 6, 3), new Vector2(0.5f, 0.5f));
    }

    Sprite GerarSpriteBrilhoPixel()
    {
        Texture2D tex = new Texture2D(3, 3, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color t = Color.clear;
        Color w = Color.white;
        Color[] pixels = {
            t, w, t,
            w, w, w,
            t, w, t
        };
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 3, 3), new Vector2(0.5f, 0.5f));
    }

    Sprite GerarSpriteRaioDeLuz()
    {
        int w = 32, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < h; y++)
        {
            float fadeVertical = 1f - ((float)y / h);
            for (int x = 0; x < w; x++)
            {
                float distCentro = Mathf.Abs((x / (float)(w - 1)) - 0.5f) * 2f;
                float fadeHorizontal = Mathf.SmoothStep(1f, 0f, distCentro);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, fadeHorizontal * fadeVertical));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    Sprite GerarSpriteBrilhoRadial()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 centro = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxDist = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), centro) / maxDist;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    Sprite GerarSpriteAnelEnergia()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 centro = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxDist = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), centro) / maxDist;
                float ring = 1f - Mathf.Abs(dist - 0.72f) / 0.22f;
                float alpha = Mathf.Clamp01(ring);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    Sprite GerarSpriteGradienteVertical()
    {
        int h = 32;
        Texture2D tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < h; y++)
        {
            float alpha = (float)y / (h - 1);
            tex.SetPixel(0, y, new Color(1f, 1f, 1f, alpha));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f));
    }

    private class MenuItemInteraction : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public MenuVivoController controller;
        public int itemIndex;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (controller != null)
                controller.AoPassarMouseNoItem(itemIndex);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (controller != null)
                controller.ExecutarAcaoPorIndice(itemIndex);
        }
    }

    private class OptionItemInteraction : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public MenuVivoController controller;
        public int optionIndex;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (controller != null)
                controller.AoInteragirOpcao(optionIndex, clicar: false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (controller != null)
                controller.AoInteragirOpcao(optionIndex, clicar: true);
        }
    }
}