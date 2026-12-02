using UnityEngine;

namespace DragonBall.Core
{
    /// <summary>
    /// Câmera 2D dinâmica para luta de arena com enquadramento suave dos dois lutadores,
    /// limites rígidos de cenário (nunca exibe bordas vazias) e Screen Shake baseado em trauma
    /// em tempo não-escalado (continua responsivo durante hitstop).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController2D : MonoBehaviour
    {
        private static CameraController2D instance;

        [Header("Alvos da Arena")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform enemyTarget;

        [Header("Enquadramento e Zoom Dinâmico")]
        [SerializeField] private Vector2 focusOffset = new Vector2(0f, 0.85f);
        [SerializeField, Min(0.02f)] private float followSmoothTime = 0.14f;
        [SerializeField, Min(0.02f)] private float zoomSmoothTime = 0.22f;
        [SerializeField, Min(2f)] private float minOrthoSize = 4.55f;
        [SerializeField, Min(2f)] private float maxOrthoSize = 5.0f;
        [SerializeField, Min(0.5f)] private float horizontalPadding = 3.2f;
        [SerializeField, Min(0.5f)] private float verticalPadding = 2.4f;

        [Header("Limites da Arena (Mundo)")]
        [SerializeField] private float minWorldX = -9.35f;
        [SerializeField] private float maxWorldX = 9.35f;
        [SerializeField] private float minWorldY = -5.65f;
        [SerializeField] private float maxWorldY = 6.05f;

        [Header("Screen Shake (Trauma)")]
        [SerializeField] private Vector2 maxShakeOffset = new Vector2(0.36f, 0.24f);
        [SerializeField, Min(0.2f)] private float traumaDecayPerSecond = 2.4f;
        [SerializeField, Range(0f, 1f)] private float shakeStrength = 1f;

        private Camera targetCamera;
        private Vector3 baseFocusPosition;
        private Vector3 followVelocity;
        private float zoomVelocity;
        private float trauma;
        private float shakeClock;
        private float baseZ = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();
            baseZ = transform.position.z;
            baseFocusPosition = transform.position;

            if (instance == null)
            {
                instance = this;
            }
        }

        private void Start()
        {
            ResolveTargetsIfNeeded();
            SnapToTargetsImmediate();
        }

        private void OnDisable()
        {
            trauma = 0f;
            if (targetCamera != null)
            {
                transform.position = new Vector3(baseFocusPosition.x, baseFocusPosition.y, baseZ);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>
        /// Solicita tremor de câmera proporcional ao impacto (ex: 0.22 leve, 0.45 médio/Ki Blast, 0.85 KO).
        /// </summary>
        public static void RequestShake(float traumaAmount)
        {
            if (traumaAmount <= 0f)
            {
                return;
            }

            if (instance != null)
            {
                instance.AddTrauma(traumaAmount);
            }
        }

        /// <summary>
        /// Adiciona trauma acumulado (limitado em 0..1) que decai suavemente em tempo real.
        /// </summary>
        public void AddTrauma(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            trauma = Mathf.Clamp01(trauma + amount);
        }

        private void LateUpdate()
        {
            if (targetCamera == null || GameSettings.IsGamePaused)
            {
                return;
            }

            ResolveTargetsIfNeeded();

            // 1. Calcula ponto focal e zoom desejado mantendo os dois lutadores enquadrados
            Vector2 desiredCenter = CalculateDesiredFocus(out float desiredOrthoSize);

            // 2. Suaviza zoom primeiro para calcular o clamp da visão com o tamanho atual
            float nextOrtho = Mathf.SmoothDamp(
                targetCamera.orthographicSize,
                desiredOrthoSize,
                ref zoomVelocity,
                zoomSmoothTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime
            );
            targetCamera.orthographicSize = nextOrtho;

            // 3. Clampa a janela visível (centro +/- meia largura/altura) dentro dos limites do cenário
            Vector3 clampedTarget = ClampViewToBounds(desiredCenter, nextOrtho);

            baseFocusPosition = Vector3.SmoothDamp(
                baseFocusPosition,
                clampedTarget,
                ref followVelocity,
                followSmoothTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime
            );

            // 4. Soma o offset de Screen Shake por cima do follow (sem brigar com o SmoothDamp)
            Vector2 shakeOffset = EvaluateShakeOffset(Time.unscaledDeltaTime);
            transform.position = new Vector3(
                baseFocusPosition.x + shakeOffset.x,
                baseFocusPosition.y + shakeOffset.y,
                baseZ
            );
        }

        private Vector2 CalculateDesiredFocus(out float desiredOrtho)
        {
            bool hasPlayer = playerTarget != null;
            bool hasEnemy = enemyTarget != null;

            if (hasPlayer && hasEnemy)
            {
                Vector3 p = playerTarget.position;
                Vector3 e = enemyTarget.position;
                Vector2 midpoint = new Vector2((p.x + e.x) * 0.5f, (p.y + e.y) * 0.5f) + focusOffset;

                float spanX = Mathf.Abs(p.x - e.x) + horizontalPadding * 2f;
                float spanY = Mathf.Abs(p.y - e.y) + verticalPadding * 2f;
                float aspect = Mathf.Max(0.5f, targetCamera.aspect);

                float neededOrthoByX = (spanX * 0.5f) / aspect;
                float neededOrthoByY = spanY * 0.5f;
                desiredOrtho = Mathf.Clamp(Mathf.Max(neededOrthoByX, neededOrthoByY), minOrthoSize, maxOrthoSize);
                return midpoint;
            }

            desiredOrtho = maxOrthoSize;
            if (hasPlayer)
            {
                return (Vector2)playerTarget.position + focusOffset;
            }

            if (hasEnemy)
            {
                return (Vector2)enemyTarget.position + focusOffset;
            }

            return Vector2.zero;
        }

        private Vector3 ClampViewToBounds(Vector2 desiredCenter, float orthoSize)
        {
            float halfHeight = orthoSize;
            float halfWidth = orthoSize * Mathf.Max(0.5f, targetCamera.aspect);

            float minX = minWorldX + halfWidth;
            float maxX = maxWorldX - halfWidth;
            float clampedX = minX <= maxX
                ? Mathf.Clamp(desiredCenter.x, minX, maxX)
                : (minWorldX + maxWorldX) * 0.5f;

            float minY = minWorldY + halfHeight;
            float maxY = maxWorldY - halfHeight;
            float clampedY = minY <= maxY
                ? Mathf.Clamp(desiredCenter.y, minY, maxY)
                : (minWorldY + maxWorldY) * 0.5f;

            return new Vector3(clampedX, clampedY, baseZ);
        }

        private Vector2 EvaluateShakeOffset(float unscaledDt)
        {
            if (trauma <= 0f || shakeStrength <= 0f)
            {
                return Vector2.zero;
            }

            trauma = Mathf.Max(0f, trauma - traumaDecayPerSecond * unscaledDt);
            if (trauma <= 0f)
            {
                return Vector2.zero;
            }

            float shake = trauma * trauma * shakeStrength;
            shakeClock += unscaledDt * 42f;

            float waveX = 0.65f * Mathf.Sin(shakeClock * 1.7f) + 0.35f * Mathf.Sin(shakeClock * 2.9f);
            float waveY = 0.65f * Mathf.Cos(shakeClock * 2.3f) + 0.35f * Mathf.Sin(shakeClock * 3.1f);

            return new Vector2(
                waveX * maxShakeOffset.x * shake,
                waveY * maxShakeOffset.y * shake
            );
        }

        private void SnapToTargetsImmediate()
        {
            if (targetCamera == null)
            {
                return;
            }

            Vector2 center = CalculateDesiredFocus(out float ortho);
            targetCamera.orthographicSize = ortho;
            baseFocusPosition = ClampViewToBounds(center, ortho);
            transform.position = baseFocusPosition;
        }

        private void ResolveTargetsIfNeeded()
        {
            if (playerTarget == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    playerTarget = playerObj.transform;
                }
            }

            if (enemyTarget == null)
            {
                GameObject enemyObj = GameObject.FindGameObjectWithTag("Enemy");
                if (enemyObj != null)
                {
                    enemyTarget = enemyObj.transform;
                }
            }
        }
    }
}
