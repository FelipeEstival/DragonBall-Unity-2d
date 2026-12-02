using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Gera efeitos visuais leves de impacto em estilo pixel art (faíscas quadradas nítidas)
    /// usando o ParticleSystem nativo da Unity, sem depender de assets externos.
    /// </summary>
    public static class HitEffectSpawner
    {
        private static Material cachedPixelMaterial;
        private static Texture2D cachedPixelTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            cachedPixelMaterial = null;
            cachedPixelTexture = null;
        }

        /// <summary>
        /// Faíscas douradas/brancas ao conectar golpes corpo a corpo (leve ou finalizador pesado).
        /// </summary>
        public static void SpawnMeleeHit(Vector2 worldPosition, bool isHeavy = false)
        {
            Color primary = isHeavy ? new Color(1f, 0.72f, 0.16f, 1f) : new Color(1f, 0.94f, 0.55f, 1f);
            Color secondary = Color.white;
            SpawnBurst(
                worldPosition,
                count: isHeavy ? 16 : 9,
                minSpeed: isHeavy ? 4.2f : 2.8f,
                maxSpeed: isHeavy ? 9.5f : 6.2f,
                minSize: isHeavy ? 0.12f : 0.08f,
                maxSize: isHeavy ? 0.24f : 0.16f,
                lifetime: isHeavy ? 0.26f : 0.18f,
                colorA: primary,
                colorB: secondary
            );
        }

        /// <summary>
        /// Explosão ciano/branca ao acertar um Ki Blast.
        /// </summary>
        public static void SpawnKiHit(Vector2 worldPosition)
        {
            SpawnBurst(
                worldPosition,
                count: 14,
                minSpeed: 3.5f,
                maxSpeed: 8.5f,
                minSize: 0.10f,
                maxSize: 0.22f,
                lifetime: 0.24f,
                colorA: new Color(0.35f, 0.88f, 1f, 1f),
                colorB: Color.white
            );
        }

        /// <summary>
        /// Explosão intensa dourada/laranja no golpe final de KO.
        /// </summary>
        public static void SpawnKoBurst(Vector2 worldPosition)
        {
            SpawnBurst(
                worldPosition,
                count: 26,
                minSpeed: 5.0f,
                maxSpeed: 12.0f,
                minSize: 0.14f,
                maxSize: 0.30f,
                lifetime: 0.42f,
                colorA: new Color(1f, 0.55f, 0.12f, 1f),
                colorB: new Color(1f, 0.96f, 0.62f, 1f)
            );
        }

        private static void SpawnBurst(
            Vector2 position,
            int count,
            float minSpeed,
            float maxSpeed,
            float minSize,
            float maxSize,
            float lifetime,
            Color colorA,
            Color colorB)
        {
            GameObject fxObj = new GameObject("HitSparkFX");
            fxObj.transform.position = new Vector3(position.x, position.y, -0.5f);

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = lifetime;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f;

            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.18f;
            drag.limit = 0.5f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            ParticleSystemRenderer renderer = fxObj.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = 25;
            renderer.sharedMaterial = GetOrCreatePixelMaterial();

            ps.Play();
        }

        private static Material GetOrCreatePixelMaterial()
        {
            if (cachedPixelMaterial != null)
            {
                return cachedPixelMaterial;
            }

            if (cachedPixelTexture == null)
            {
                cachedPixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                cachedPixelTexture.SetPixel(0, 0, Color.white);
                cachedPixelTexture.Apply();
            }

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
                ?? Shader.Find("Sprites/Default");

            if (shader != null)
            {
                cachedPixelMaterial = new Material(shader)
                {
                    mainTexture = cachedPixelTexture
                };
            }

            return cachedPixelMaterial;
        }
    }
}
