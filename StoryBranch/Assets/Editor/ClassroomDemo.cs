using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StoryBranch.EditorTools
{
    public static class ClassroomDemo
    {
        const string QuestionScene = "E2-09";

        public static void Generate()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-demoOutput");
            if (flag < 0 || flag + 1 >= args.Length)
                throw new ArgumentException("Provide -demoOutput with an output directory.");
            string directory = args[flag + 1];
            Directory.CreateDirectory(directory);
            var episodes = StoryValidator.LoadFolder(out var errors);
            if (errors.Count > 0 || episodes.Count != 3)
                throw new InvalidOperationException("Unable to load all three episodes: " + string.Join("; ", errors));

            var routes = RouteSimulator.Routes().ToList();
            var store = new RouteSimulator.MemoryStore();
            foreach (var route in routes.GroupBy(r => r.ExpectedEnding).Select(group => group.First()))
                Verify(RouteSimulator.Play(route, episodes, store, observe: DiscoverSignal));

            var complete = new GameSession(episodes, store);
            if (complete.Endings.Unlocked.Count != 9 || complete.Signals.Found.Count != SignalTracker.TotalSignals)
                throw new InvalidOperationException("The demo did not earn every ending and signal.");

            string portfolio = store.Payload;
            var good = routes.First(r => r.ExpectedEnding == "e2_agridulce" && r.WrongAnswers.Count == 0);
            var missed = routes.First(r => r.Episode == "e2" && r.WrongAnswers.Contains(QuestionScene));
            GenerateCheckpoint(episodes, portfolio, good, directory, "presentacion", StoryStateId.Reading);
            GenerateCheckpoint(episodes, portfolio, good, directory, "acierto", StoryStateId.Choice);
            GenerateCheckpoint(episodes, portfolio, missed, directory, "error", StoryStateId.Choice);
            Debug.Log($"[Classroom demo] {complete.Endings.Unlocked.Count} endings, " +
                      $"{complete.Achievements.Unlocked.Count} achievements, {complete.Signals.Found.Count} signals. Three profiles verified.");
        }

        static void GenerateCheckpoint(System.Collections.Generic.List<EpisodeData> episodes, string portfolio,
            RouteSimulator.Route route, string directory, string name, StoryStateId state)
        {
            var store = new RouteSimulator.MemoryStore { Payload = portfolio };
            bool usedGlossary = false;
            bool foundCheckpoint = false;
            Verify(RouteSimulator.Play(route, episodes, store,
                stop: session =>
                {
                    var engine = session.Engine;
                    if (engine.CurrentNode.id != QuestionScene || engine.State != state) return false;
                    foundCheckpoint = true;
                    if (state == StoryStateId.Choice)
                    {
                        bool cafe = engine.GetAvailableChoices().Any(c => c.id == "cafe");
                        bool late = engine.GetAvailableChoices().Any(c => c.id == "tarde");
                        if (cafe != (name == "acierto") || late != (name == "error"))
                            throw new InvalidOperationException($"The reading gate for {name} does not match the demo.");
                    }
                    session.Data.options.readAloud = true;
                    session.Save();
                    return true;
                },
                observe: session =>
                {
                    if (usedGlossary || session.Engine.State != StoryStateId.Reading || session.Engine.CurrentNode.id != "E2-07") return;
                    var word = session.Glossary.EntriesInCurrentText().FirstOrDefault();
                    usedGlossary = word != null && session.Glossary.TryLookUp(word, out _);
                }));
            if (!foundCheckpoint || !usedGlossary)
                throw new InvalidOperationException($"The demo checkpoint {name} was not reached with a glossary lookup.");

            var loaded = new GameSession(episodes, store);
            if (!loaded.CanContinue || loaded.Data.current.nodeId != QuestionScene ||
                loaded.Data.current.route.Count < 6 || loaded.Data.current.log.Count < 6)
                throw new InvalidOperationException($"The checkpoint {name} did not load with its history.");
            loaded.ContinueSaved();
            if (state == StoryStateId.Choice)
            {
                loaded.Engine.Continue();
                bool cafe = loaded.Engine.GetAvailableChoices().Any(c => c.id == "cafe");
                if (loaded.Engine.State != StoryStateId.Choice || cafe != (name == "acierto"))
                    throw new InvalidOperationException($"The saved answer for {name} did not survive reloading.");
            }
            File.WriteAllText(Path.Combine(directory, name + ".json"), store.Payload);
            Debug.Log($"[Classroom demo] {name}: {loaded.Data.current.route.Count} route steps, " +
                      $"{loaded.Data.current.log.Count} decisions and answers, {loaded.Glossary.Points} reading points.");
        }

        static void DiscoverSignal(GameSession session)
        {
            var node = session.Engine.CurrentNode;
            if (node.signal > 0 && !string.IsNullOrEmpty(node.signalText))
                session.Signals.TryNotice(node, GlossaryService.Normalize(node.signalText).Split(' ')[0]);
        }

        static void Verify(string error)
        {
            if (error != null) throw new InvalidOperationException(error);
        }
    }
}
