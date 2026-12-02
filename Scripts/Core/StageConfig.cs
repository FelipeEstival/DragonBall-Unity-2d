using System;
using System.Collections.Generic;

namespace DragonBall.Core
{
    /// <summary>
    /// Modelo de configuração de uma fase na tela de Seleção de Fases.
    /// Para habilitar novas fases no futuro, basta ajustar 'ativa = true', 'subtitulo' e 'sceneName'
    /// (ou atribuir 'onStart') sem alterar a interface.
    /// </summary>
    [Serializable]
    public class StageDefinition
    {
        public string id;
        public string nome;
        public string subtitulo;
        public bool ativa;
        public string sceneName;
        public Action onStart;

        public StageDefinition()
        {
        }

        public StageDefinition(
            string id,
            string nome,
            string subtitulo,
            bool ativa,
            string sceneName = "",
            Action onStart = null)
        {
            this.id = id;
            this.nome = nome;
            this.subtitulo = subtitulo;
            this.ativa = ativa;
            this.sceneName = sceneName;
            this.onStart = onStart;
        }
    }

    /// <summary>
    /// Catálogo central de fases da Saga Freeza.
    /// </summary>
    public static class StageCatalog
    {
        public const string DefaultStage1Scene = "SampleScene";

        /// <summary>
        /// Retorna a configuração padrão das fases (Fase 1 ativa; Fases 2 e 3 bloqueadas para expansão futura).
        /// </summary>
        public static List<StageDefinition> CreateDefaultStages(string stage1SceneName = null, Action onStartStage1 = null)
        {
            string resolvedScene = string.IsNullOrEmpty(stage1SceneName)
                ? DefaultStage1Scene
                : stage1SceneName;

            return new List<StageDefinition>
            {
                new StageDefinition(
                    id: "fase-1-ginyu",
                    nome: "FASE 1",
                    subtitulo: "CAPITÃO GINYU",
                    ativa: true,
                    sceneName: resolvedScene,
                    onStart: onStartStage1
                ),
                new StageDefinition(
                    id: "fase-2",
                    nome: "FASE 2",
                    subtitulo: "EM BREVE",
                    ativa: false,
                    sceneName: string.Empty,
                    onStart: null
                ),
                new StageDefinition(
                    id: "fase-3",
                    nome: "FASE 3",
                    subtitulo: "EM BREVE",
                    ativa: false,
                    sceneName: string.Empty,
                    onStart: null
                )
            };
        }
    }
}
