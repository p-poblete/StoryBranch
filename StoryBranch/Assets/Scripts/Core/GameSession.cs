using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StoryBranch
{
    /// <summary>Carga las historias desde Resources/Historias (JSON).</summary>
    public static class StoryRepository
    {
        public const string Folder = "Historias";

        public static List<EpisodeData> LoadAll()
        {
            var list = new List<EpisodeData>();
            foreach (var asset in Resources.LoadAll<TextAsset>(Folder))
            {
                var ep = Parse(asset.text, asset.name);
                if (ep != null) list.Add(ep);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return list;
        }

        public static EpisodeData Parse(string json, string sourceName)
        {
            try
            {
                var ep = JsonUtility.FromJson<EpisodeData>(json);
                if (ep == null || string.IsNullOrEmpty(ep.id))
                {
                    Debug.LogError($"[StoryBranch] {sourceName}: falta el id del episodio.");
                    return null;
                }
                return ep;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[StoryBranch] {sourceName}: JSON inválido: {ex.Message}");
                return null;
            }
        }
    }

    /// <summary>Raíz de composición: crea el motor y conecta los sistemas al bus de eventos.
    /// La usan la UI y las herramientas de editor (simulador de rutas).</summary>
    public class GameSession
    {
        public StoryEvents Events { get; } = new();
        public StoryEngine Engine { get; }
        public ComprehensionModel Comprehension { get; } = new();
        public GlossaryService Glossary { get; }
        public EndingCollection Endings { get; } = new();
        public SignalTracker Signals { get; } = new();
        public ScoreKeeper Score { get; }
        public DecisionLog Log { get; }
        public List<RouteStep> Route { get; private set; } = new();
        public AchievementTracker Achievements { get; }
        public IReadOnlyList<EpisodeData> Episodes { get; }
        public SaveData Data { get; private set; }

        readonly SaveService saves;

        public GameSession(IReadOnlyList<EpisodeData> episodes, ISaveStore store)
        {
            Episodes = episodes;
            saves = store != null ? new SaveService(store) : null;
            Engine = new StoryEngine(Events, Comprehension);
            Glossary = new GlossaryService(Engine, Comprehension, Events);
            Score = new ScoreKeeper(Engine.Vars);
            Log = new DecisionLog(Engine.Vars);

            // El orden de suscripción importa: finales y puntuación antes que los logros.
            Comprehension.Bind(Events);
            Endings.Bind(Events);
            Score.Bind(Events);
            Log.Bind(Events);
            Events.NodeEntered += node => Route.Add(new RouteStep { nodeId = node.id });
            Events.ChoiceMade += (node, choice) => Route.Add(new RouteStep { nodeId = node.id, choiceId = choice.id });
            Achievements = new AchievementTracker(Events, Endings, Glossary, Signals, episodes);
            Signals.SignalFound += _ => Save();

            Events.EndingReached += (_, _) => Save(clearCurrent: true);
            // Se guarda al quedar estable (nodo nuevo o tras una opción repetible), nunca a mitad de una transición.
            Events.StateChanged += s =>
            {
                if (s == StoryStateId.Reading || s == StoryStateId.Choice) Save();
            };
            Events.QuestionAnswered += _ => Save();

            Data = saves?.Load() ?? new SaveData();
            ApplyLoadedData();
        }

        void ApplyLoadedData()
        {
            Comprehension.Load(Data.mastery);
            Glossary.Points = Data.readingPoints;
            Endings.Unlocked.UnionWith(Data.unlockedEndings);
            Signals.Found.UnionWith(Data.foundSignals);
            Achievements.Unlocked.UnionWith(Data.achievements);
            foreach (var b in Data.bestScores) Score.Best[b.episodeId] = b.score;
        }

        public EpisodeData GetEpisode(string id) => Episodes.FirstOrDefault(e => e.id == id);

        /// <summary>Solo se ofrece «Continue» si la partida guardada es compatible con el contenido actual.</summary>
        public bool CanContinue => Data.hasCurrent && StoryEngine.IsCompatible(GetEpisode(Data.current.episodeId), Data.current);

        public void StartEpisode(string episodeId)
        {
            var episode = GetEpisode(episodeId) ?? throw new ArgumentException($"Unknown episode «{episodeId}»");
            Log.Entries = new List<DecisionEntry>();
            Route = new List<RouteStep>();
            Glossary.RunLookups = 0;
            Achievements.ResetRun();
            Engine.StartEpisode(episode);
        }

        public void ContinueSaved()
        {
            if (!CanContinue) throw new InvalidOperationException("No compatible saved session.");
            var s = Data.current;
            Log.Entries = s.log ?? new List<DecisionEntry>();
            Glossary.RunLookups = s.runLookups;
            Achievements.ResetRun();
            Achievements.RestoreRun(
                s.questions.Where(q => q.outcome == (int)AnswerOutcome.FirstTry).Select(q => q.id),
                s.questions.Select(q => q.id));
            var episode = GetEpisode(s.episodeId);
            Route = s.route ?? new List<RouteStep>();
            if (Route.Count == 0)
            {
                foreach (var entry in Log.Entries)
                {
                    var node = entry.isQuestion ? null : episode.GetNode(entry.nodeId);
                    var choice = node?.choices.Find(c => c.text == entry.text);
                    if (choice != null) Route.Add(new RouteStep { nodeId = node.id, choiceId = choice.id });
                }
                Route.Add(new RouteStep { nodeId = s.nodeId });
            }
            Engine.Resume(episode, s);
        }

        public void Save(bool clearCurrent = false)
        {
            Data.mastery = Comprehension.Data;
            Data.readingPoints = Glossary.Points;
            Data.unlockedEndings = Endings.Unlocked.ToList();
            Data.foundSignals = Signals.Found.OrderBy(x => x).ToList();
            Data.achievements = Achievements.Unlocked.ToList();
            Data.bestScores = Score.Best.Select(kv => new EpisodeBest { episodeId = kv.Key, score = kv.Value }).ToList();

            if (clearCurrent || Engine.Episode == null || Engine.State == StoryStateId.Ending)
            {
                Data.hasCurrent = false;
            }
            else
            {
                Data.hasCurrent = true;
                Data.current = Engine.Capture();
                Data.current.log = Log.Entries;
                Data.current.route = Route;
                Data.current.runLookups = Glossary.RunLookups;
            }

            saves?.Save(Data);
        }

        public void ResetProgress()
        {
            saves?.DeleteAll();
            Data = new SaveData();
            Endings.Unlocked.Clear();
            Signals.Found.Clear();
            Achievements.Unlocked.Clear();
            Score.Best.Clear();
            ApplyLoadedData();
        }
    }
}
