using System;
using System.Collections.Generic;

namespace DragonBall.Core
{
    /// <summary>
    /// Modelo de configuração de uma fase na tela de Seleção de Fases.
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
    /// Catálogo central de fases da Saga Freeza (ordem crescente de poder até o Freeza).
    /// </summary>
    public static class StageCatalog
    {
        public const string DefaultStage1Scene = "Fase1";

        /// <summary>
        /// Retorna a sequência completa: Guldo -> Recoome -> Jeice -> Burter -> Capitão Ginyu -> Freeza.
        /// </summary>
        public static List<StageDefinition> CreateDefaultStages(string stage1SceneName = null, Action onStartStage1 = null)
        {
            string resolvedScene = string.IsNullOrEmpty(stage1SceneName)
                ? DefaultStage1Scene
                : stage1SceneName;

            return new List<StageDefinition>
            {
                new StageDefinition(
                    id: "fase-1-guldo",
                    nome: "FASE 1",
                    subtitulo: "GULDO",
                    ativa: true,
                    sceneName: resolvedScene,
                    onStart: onStartStage1
                ),
                new StageDefinition(
                    id: "fase-2-recoome",
                    nome: "FASE 2",
                    subtitulo: "RECOOME",
                    ativa: true,
                    sceneName: "Fase2",
                    onStart: null
                ),
                new StageDefinition(
                    id: "fase-3-jeice",
                    nome: "FASE 3",
                    subtitulo: "JEICE",
                    ativa: true,
                    sceneName: "Fase3",
                    onStart: null
                ),
                new StageDefinition(
                    id: "fase-4-burter",
                    nome: "FASE 4",
                    subtitulo: "BURTER",
                    ativa: true,
                    sceneName: "Fase4",
                    onStart: null
                ),
                new StageDefinition(
                    id: "fase-5-ginyu",
                    nome: "FASE 5",
                    subtitulo: "CAPITÃO GINYU",
                    ativa: true,
                    sceneName: "Fase5",
                    onStart: null
                ),
                new StageDefinition(
                    id: "fase-final-freeza",
                    nome: "FASE FINAL",
                    subtitulo: "FREEZA",
                    ativa: true,
                    sceneName: "Fase Final",
                    onStart: null
                )
            };
        }
    }
}