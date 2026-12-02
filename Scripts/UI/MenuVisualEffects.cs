using UnityEngine;
using UnityEngine.UI;

public class MenuVisualEffects : MonoBehaviour
{
    [Header("Personagens (Respiração)")]
    public RectTransform charactersRect;
    public float breathSpeed = 2.2f;
    public float breathAmount = 0.015f; // 1.5% de expansão vertical sutil

    [Header("Logo (Flash a cada 5s)")]
    public Image logoImage;

    [Header("Estrelinha do Logo (Sparkle a cada 3s)")]
    public Image sparkleImage;

    [Header("Ícone da Esfera Selecionada")]
    public RectTransform activeDragonBallIcon;

    private Vector3 initialCharScale;
    private Vector2 initialCharPos;
    private Vector2 initialIconPos;
    private RectTransform lastIcon;

    void Start()
    {
        if (charactersRect != null)
        {
            initialCharScale = charactersRect.localScale;
            initialCharPos = charactersRect.anchoredPosition;
        }
    }

    void Update()
    {
        float t = Time.time;

        // 1. Respiração suave (escala Y + leve elevação mantendo a base fixa)
        if (charactersRect != null)
        {
            float wave = (Mathf.Sin(t * breathSpeed) + 1f) * 0.5f; // 0 a 1
            float scaleY = initialCharScale.y + (wave * breathAmount);
            charactersRect.localScale = new Vector3(initialCharScale.x, scaleY, initialCharScale.z);
            charactersRect.anchoredPosition = initialCharPos + new Vector2(0f, wave * 3f);
        }

        // 2. Flash de brilho no Logo (ciclo de 5s, pico em 96% -> igual @keyframes fl)
        if (logoImage != null)
        {
            float cycle5 = (t % 5f) / 5f;
            float brightness = (cycle5 > 0.92f && cycle5 < 0.99f)
                ? 1f + Mathf.Sin(((cycle5 - 0.92f) / 0.07f) * Mathf.PI) * 0.35f
                : 1f;
            logoImage.color = new Color(brightness, brightness, brightness, 1f);
        }

        // 3. Estrelinha pixelada piscando no Logo (ciclo de 3s -> igual @keyframes sp)
        if (sparkleImage != null)
        {
            float cycle3 = (t % 3f) / 3f;
            bool visible = cycle3 >= 0.65f && cycle3 <= 0.80f;
            Color c = sparkleImage.color;
            c.a = visible ? 1f : 0f;
            sparkleImage.color = c;
        }

        // 4. Pulso da Esfera do Dragão selecionada (2px a cada 0.5s -> igual @keyframes nd)
        if (activeDragonBallIcon != null)
        {
            if (activeDragonBallIcon != lastIcon)
            {
                if (lastIcon != null) lastIcon.anchoredPosition = initialIconPos;
                initialIconPos = activeDragonBallIcon.anchoredPosition;
                lastIcon = activeDragonBallIcon;
            }

            bool step = Mathf.FloorToInt(t / 0.25f) % 2 == 1;
            activeDragonBallIcon.anchoredPosition = initialIconPos + new Vector2(step ? 6f : 0f, 0f);
        }
    }
}