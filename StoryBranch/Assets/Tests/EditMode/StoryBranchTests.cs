using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StoryBranch.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace StoryBranch.Tests
{
    /// <summary>Episodio mínimo para probar el motor sin depender del contenido real.</summary>
    static class Mini
    {
        public static EpisodeData Episode()
        {
            var ep = new EpisodeData
            {
                id = "t", title = "Test", startNode = "n1", contentVersion = 1,
                variables =
                {
                    new VariableDef { name = "a", min = 0, max = 10, label = "A" },
                    new VariableDef { name = "nota", min = 1, max = 5, initial = 4.5f, decimals = 1, label = "Score" },
                    new VariableDef { name = "flag", min = 0, max = 1, visible = false }
                },
                questions =
                {
                    new QuestionData
                    {
                        id = "q1", level = "B1", prompt = "?", options = { "x", "y", "z" }, correct = 1, explanation = "because",
                        fragments = { new TextVariant { level = "B1", body = "key line" } }
                    }
                },
                endings =
                {
                    new EndingData { id = "good", title = "Good", tone = "agridulce" },
                    new EndingData { id = "bad", title = "Bad", tone = "trampa" }
                },
                score = new ScoreFormula { terms = { new ScoreTerm { variable = "a", weight = 10 } } }
            };
            ep.nodes.Add(new NodeData
            {
                id = "n1", type = NodeTypes.Decision, heading = "h",
                texts = { new TextVariant { level = "B1", body = "Read the key line here." }, new TextVariant { level = "B2", body = "B2 key line text." } },
                questionId = "q1",
                choices =
                {
                    new ChoiceData { id = "loop", text = "again", stay = true, maxUses = 2, effects = { new Effect { variable = "a", delta = 4 } } },
                    new ChoiceData { id = "smart", text = "informed", next = "cut", requiresQuestion = "q1", questionGate = QuestionGates.Correct,
                        effects = { new Effect { variable = "flag", set = true, value = 1 } } },
                    new ChoiceData { id = "naive", text = "misread", next = "cut", requiresQuestion = "q1", questionGate = QuestionGates.Wrong },
                    new ChoiceData { id = "plain", text = "plain", next = "cut" }
                }
            });
            ep.nodes.Add(new NodeData
            {
                id = "cut", type = NodeTypes.Cut, next = "end_bad",
                gates = { new Gate { next = "end_good", conditions = { new Condition { variable = "flag", op = "==", value = 1 } } } }
            });
            ep.nodes.Add(new NodeData { id = "end_good", type = NodeTypes.Ending, endingId = "good", texts = { new TextVariant { body = "good" } } });
            ep.nodes.Add(new NodeData { id = "end_bad", type = NodeTypes.Ending, endingId = "bad", texts = { new TextVariant { body = "bad" } } });
            return ep;
        }

        public static GameSession Session(EpisodeData ep, ISaveStore store = null) =>
            new(new List<EpisodeData> { ep }, store ?? new RouteSimulator.MemoryStore());

        public static void AnswerCurrent(StoryEngine e, bool correct)
        {
            if (e.State == StoryStateId.Reading) e.Continue();
            Assert.AreEqual(StoryStateId.Question, e.State);
            var q = e.CurrentQuestion;
            e.Answer(correct ? q.correct : (q.correct + 1) % q.options.Count);
        }
    }

    public class VariableStoreTests
    {
        [Test]
        public void ClampsToRangeAndRoundsDecimals()
        {
            var vars = new VariableStore();
            vars.Reset(Mini.Episode().variables);
            vars.Apply(new Effect { variable = "a", delta = 25 });
            Assert.AreEqual(10, vars.Get("a"));
            vars.Apply(new Effect { variable = "a", delta = -99 });
            Assert.AreEqual(0, vars.Get("a"));
            vars.Apply(new Effect { variable = "nota", delta = 0.04f });
            Assert.AreEqual(4.5f, vars.Get("nota"), 1e-4);
            vars.Apply(new Effect { variable = "nota", delta = 0.06f });
            Assert.AreEqual(4.6f, vars.Get("nota"), 1e-4);
        }

        [Test]
        public void ConditionalEffectAppliesOnlyWhenItsConditionsHold()
        {
            var vars = new VariableStore();
            vars.Reset(Mini.Episode().variables);
            var bonus = new Effect { variable = "a", delta = 1, conditions = { new Condition { variable = "nota", op = ">=", value = 4.5f } } };
            vars.Apply(bonus);
            Assert.AreEqual(1, vars.Get("a"));
            vars.Apply(new Effect { variable = "nota", delta = -1 });
            vars.Apply(bonus);
            Assert.AreEqual(1, vars.Get("a"), "con nota 3.5 el bono no se aplica");
        }

        [Test]
        public void RaisesChangedOnlyWhenValueChanges()
        {
            var vars = new VariableStore();
            vars.Reset(Mini.Episode().variables);
            int calls = 0;
            vars.Changed += (_, _, _) => calls++;
            vars.Apply(new Effect { variable = "a", delta = -1 }); // ya está en 0
            vars.Apply(new Effect { variable = "a", delta = 2 });
            Assert.AreEqual(1, calls);
        }
    }

    public class ConditionTests
    {
        [TestCase(">=", 5, true)]
        [TestCase(">", 5, false)]
        [TestCase("<=", 5, true)]
        [TestCase("<", 5, false)]
        [TestCase("==", 5, true)]
        [TestCase("!=", 5, false)]
        public void Operators(string op, float value, bool expected)
        {
            var vars = new VariableStore();
            vars.Reset(new[] { new VariableDef { name = "v", min = 0, max = 10, initial = 5 } });
            Assert.AreEqual(expected, ConditionEvaluator.Evaluate(new Condition { variable = "v", op = op, value = value }, vars));
        }

        [Test]
        public void DecimalComparisonsAreTolerant()
        {
            var vars = new VariableStore();
            vars.Reset(new[] { new VariableDef { name = "nota", min = 1, max = 5, initial = 4.5f, decimals = 1 } });
            for (int i = 0; i < 4; i++) vars.Apply(new Effect { variable = "nota", delta = 0.1f });
            Assert.IsTrue(ConditionEvaluator.Evaluate(new Condition { variable = "nota", op = ">=", value = 4.9f }, vars));
        }
    }

    public class EngineTests
    {
        [Test]
        public void CorrectAnswerUnlocksInformedChoiceOnly()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, true);
            Assert.IsTrue(s.Engine.LastFeedback.Correct);
            s.Engine.Continue();
            var ids = s.Engine.GetAvailableChoices().Select(c => c.id).ToList();
            CollectionAssert.Contains(ids, "smart");
            CollectionAssert.DoesNotContain(ids, "naive");
        }

        [Test]
        public void FailingTwiceShowsMisreadChoiceAndLeadsToWorseEnding()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, false);
            Assert.IsTrue(s.Engine.LastFeedback.MustReread);
            s.Engine.Continue(); // relectura
            Assert.AreEqual(StoryStateId.Reading, s.Engine.State);
            Mini.AnswerCurrent(s.Engine, false);
            Assert.AreEqual(AnswerOutcome.Failed, s.Engine.LastFeedback.FinalOutcome);
            s.Engine.Continue();
            var ids = s.Engine.GetAvailableChoices().Select(c => c.id).ToList();
            CollectionAssert.Contains(ids, "naive");
            CollectionAssert.DoesNotContain(ids, "smart");
            s.Engine.Choose(s.Engine.GetAvailableChoices().First(c => c.id == "naive"));
            s.Engine.Continue(); // el final también se lee antes de cerrarse
            Assert.AreEqual(StoryStateId.Ending, s.Engine.State);
            Assert.AreEqual("bad", s.Engine.CurrentNode.endingId);
        }

        [Test]
        public void RereadThenCorrectCountsAsAfterReread()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, false);
            s.Engine.Continue();
            Mini.AnswerCurrent(s.Engine, true);
            Assert.AreEqual(AnswerOutcome.AfterReread, s.Engine.LastFeedback.FinalOutcome);
        }

        [Test]
        public void RepeatableChoiceRespectsMaxUsesAndDoesNotReenterNode()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, true);
            s.Engine.Continue();
            ChoiceData Loop() => s.Engine.GetAvailableChoices().FirstOrDefault(c => c.id == "loop");
            s.Engine.Choose(Loop());
            s.Engine.Choose(Loop());
            Assert.IsNull(Loop());
            Assert.AreEqual(8, s.Engine.Vars.Get("a"));
            Assert.AreEqual(StoryStateId.Choice, s.Engine.State);
        }

        [Test]
        public void CutEvaluatesGatesInOrder()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, true);
            s.Engine.Continue();
            s.Engine.Choose(s.Engine.GetAvailableChoices().First(c => c.id == "smart"));
            s.Engine.Continue();
            Assert.AreEqual("good", s.Engine.CurrentNode.endingId);
            Assert.IsTrue(s.Endings.Unlocked.Contains("good"));
            Assert.AreEqual(0, s.Score.LastScore);
        }

        [Test]
        public void InvalidActionsAreIgnored()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no válida"));
            s.Engine.Choose(s.Engine.Episode.nodes[0].choices[0]); // todavía está leyendo
            Assert.AreEqual(StoryStateId.Reading, s.Engine.State);
        }

        [Test]
        public void DecisionWithoutChoicesIsReportedAsStuck()
        {
            var ep = Mini.Episode();
            var n1 = ep.GetNode("n1");
            n1.questionId = null;
            n1.choices.ForEach(c => c.conditions.Add(new Condition { variable = "a", op = ">", value = 99 }));
            var s = Mini.Session(ep);
            s.StartEpisode("t");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no available choices"));
            s.Engine.Continue();
            Assert.IsTrue(s.Engine.IsStuck);
        }

        [Test]
        public void TextLevelFollowsComprehensionModel()
        {
            var ep = Mini.Episode();
            var s = Mini.Session(ep);
            s.Comprehension.Data.textLevel = "B2";
            s.StartEpisode("t");
            Assert.AreEqual("B2", s.Engine.CurrentLevel);
            StringAssert.StartsWith("B2", s.Engine.CurrentText);
        }
    }

    public class SaveTests
    {
        [Test]
        public void ResumeKeepsVisitedScenesAndRepeatedChoicesInOrder()
        {
            var store = new RouteSimulator.MemoryStore();
            var episode = Mini.Episode();
            var first = Mini.Session(episode, store);
            first.StartEpisode("t");
            Mini.AnswerCurrent(first.Engine, true);
            first.Engine.Continue();
            var loop = first.Engine.GetAvailableChoices().First(c => c.id == "loop");
            first.Engine.Choose(loop);
            first.Engine.Choose(loop);
            var expected = first.Route.Select(step => step.nodeId + ":" + step.choiceId).ToList();

            var resumed = Mini.Session(episode, store);
            resumed.ContinueSaved();

            Assert.That(expected, Is.EqualTo(new[] { "n1:", "n1:loop", "n1:loop" }));
            Assert.That(resumed.Route.Select(step => step.nodeId + ":" + step.choiceId), Is.EqualTo(expected));
        }

        [Test]
        public void ResumeKeepsAttemptsSoARereadCannotBecomeFirstTry()
        {
            var store = new RouteSimulator.MemoryStore();
            var ep = Mini.Episode();
            var s1 = Mini.Session(ep, store);
            s1.StartEpisode("t");
            Mini.AnswerCurrent(s1.Engine, false);
            s1.Engine.Continue(); // relectura: se guarda aquí

            var s2 = Mini.Session(ep, store);
            Assert.IsTrue(s2.CanContinue);
            s2.ContinueSaved();
            Mini.AnswerCurrent(s2.Engine, true);
            Assert.AreEqual(AnswerOutcome.AfterReread, s2.Engine.LastFeedback.FinalOutcome);
        }

        [Test]
        public void ResumeDoesNotReapplyOnEnterEffects()
        {
            var ep = Mini.Episode();
            ep.GetNode("n1").onEnter.Add(new Effect { variable = "a", delta = 1 });
            var store = new RouteSimulator.MemoryStore();
            var s1 = Mini.Session(ep, store);
            s1.StartEpisode("t");
            Assert.AreEqual(1, s1.Engine.Vars.Get("a"));
            var s2 = Mini.Session(ep, store);
            s2.ContinueSaved();
            Assert.AreEqual(1, s2.Engine.Vars.Get("a"));
        }

        [Test]
        public void ContentVersionChangeInvalidatesSavedSession()
        {
            var store = new RouteSimulator.MemoryStore();
            var ep = Mini.Episode();
            Mini.Session(ep, store).StartEpisode("t");
            ep.contentVersion = 2;
            var s2 = Mini.Session(ep, store);
            Assert.IsFalse(s2.CanContinue);
        }

        [Test]
        public void CorruptMainSaveFallsBackToBackup()
        {
            var store = new RouteSimulator.MemoryStore();
            var ep = Mini.Episode();
            var s1 = Mini.Session(ep, store);
            s1.Glossary.Points = 77;
            s1.Save();
            s1.Save(); // ahora el respaldo también tiene 77
            store.Payload = "{ this is not json";
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("trying backup"));
            var s2 = Mini.Session(ep, store);
            Assert.AreEqual(77, s2.Glossary.Points);
        }

        [Test]
        public void JsonFileStoreWritesAtomicallyWithBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "storybranch-test-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new JsonFileSaveStore(Path.Combine(dir, "save.json"));
                store.Write("one");
                store.Write("two");
                Assert.AreEqual("two", store.Read());
                Assert.AreEqual("one", store.ReadBackup());
                Assert.IsFalse(File.Exists(Path.Combine(dir, "save.json.tmp")));
                store.Delete();
                Assert.IsFalse(store.Exists);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ProgressSurvivesAcrossSessions()
        {
            var store = new RouteSimulator.MemoryStore();
            var ep = Mini.Episode();
            var s1 = Mini.Session(ep, store);
            s1.StartEpisode("t");
            Mini.AnswerCurrent(s1.Engine, true);
            s1.Engine.Continue();
            s1.Engine.Choose(s1.Engine.GetAvailableChoices().First(c => c.id == "plain"));
            s1.Engine.Continue();
            var s2 = Mini.Session(ep, store);
            Assert.IsTrue(s2.Endings.Unlocked.Contains("bad"));
            Assert.IsFalse(s2.CanContinue, "una partida terminada no debe ofrecer Continue");
            Assert.AreEqual(1, s2.Comprehension.Data.answeredB1);
        }
    }

    public class ComprehensionTests
    {
        static QuestionResult Result(string level, AnswerOutcome o) =>
            new("t", new QuestionData { id = System.Guid.NewGuid().ToString(), level = level }, o);

        [Test]
        public void PromotesToB2AfterThreeGoodB1AnswersAndDemotesOnFailures()
        {
            var events = new StoryEvents();
            var model = new ComprehensionModel();
            model.Bind(events);
            events.RaiseQuestionAnswered(Result("B1", AnswerOutcome.FirstTry));
            events.RaiseQuestionAnswered(Result("B1", AnswerOutcome.FirstTry));
            Assert.AreEqual("B1", model.CurrentTextLevel);
            LogAssert.ignoreFailingMessages = true;
            events.RaiseQuestionAnswered(Result("B1", AnswerOutcome.FirstTry));
            Assert.AreEqual("B2", model.CurrentTextLevel);
            events.RaiseQuestionAnswered(Result("B2", AnswerOutcome.Failed));
            Assert.AreEqual("B1", model.CurrentTextLevel);
            Assert.IsTrue(model.Data.b2 < ComprehensionModel.DemoteThreshold);
        }
    }

    public class GlossaryTests
    {
        GameSession session;

        [SetUp]
        public void SetUp()
        {
            var ep = Mini.Episode();
            ep.GetNode("n1").texts[0].body = "Elena is landing soon. She left you on read in the waiting room.";
            ep.glossary.Add(new GlossaryEntry { word = "land", forms = { "landing" }, definition = "d", translation = "aterrizar", cost = 4 });
            ep.glossary.Add(new GlossaryEntry { word = "leave on read", forms = { "left on read" }, definition = "d", translation = "dejar en visto", cost = 2 });
            ep.glossary.Add(new GlossaryEntry { word = "waiting room", definition = "d", translation = "sala de espera", cost = 1 });
            session = Mini.Session(ep);
            session.StartEpisode("t");
        }

        [Test]
        public void MatchesInflectedFormsAndPhrases()
        {
            Assert.AreEqual("land", session.Glossary.Find("landing")?.word);
            Assert.AreEqual("land", session.Glossary.Find("Landing,")?.word);
            Assert.AreEqual("leave on read", session.Glossary.Find("read")?.word);
            Assert.AreEqual("waiting room", session.Glossary.Find("waiting")?.word);
            Assert.IsNull(session.Glossary.Find("Elena"));
            Assert.AreEqual(3, session.Glossary.EntriesInCurrentText().Count);
        }

        [Test]
        public void LookupCostsPointsAndFailsWithoutEnough()
        {
            session.Glossary.Points = 5;
            var land = session.Glossary.Find("landing");
            Assert.IsTrue(session.Glossary.TryLookUp(land, out int cost));
            Assert.AreEqual(1, session.Glossary.Points);
            Assert.IsFalse(session.Glossary.TryLookUp(land, out _));
            Assert.AreEqual(1, session.Glossary.RunLookups);
            Assert.AreEqual(4, cost);
        }

        [Test]
        public void LowMasteryHalvesTheCost()
        {
            session.Comprehension.Data.b1 = 0.1f;
            Assert.AreEqual(2, session.Glossary.CostOf(session.Glossary.Find("landing")));
        }
    }

    public class SignalAndAchievementTests
    {
        [Test]
        public void NoticingASignalCountsOnceAndUnlocksAchievement()
        {
            var ep = Mini.Episode();
            var n1 = ep.GetNode("n1");
            n1.signal = 1;
            n1.signalText = "key line";
            var s = Mini.Session(ep);
            s.StartEpisode("t");
            Assert.IsFalse(s.Signals.TryNotice(s.Engine.CurrentNode, "Read"));
            Assert.IsTrue(s.Signals.TryNotice(s.Engine.CurrentNode, "key"));
            Assert.IsFalse(s.Signals.TryNotice(s.Engine.CurrentNode, "line"));
            Assert.IsTrue(s.Achievements.Unlocked.Contains("primera_conexion"));
        }

        static void PlayToEnding(GameSession s, bool correct)
        {
            var e = s.Engine;
            Mini.AnswerCurrent(e, correct);
            if (!correct)
            {
                e.Continue(); // relectura guiada
                Mini.AnswerCurrent(e, false); // segundo intento: falla definitiva
            }
            e.Continue(); // retroalimentación → opciones
            e.Choose(e.GetAvailableChoices().Find(c => c.id == "plain"));
            e.Continue(); // lectura del final → pregunta del final (si la hay) o pantalla final
            if (e.State == StoryStateId.Question) { Mini.AnswerCurrent(e, true); e.Continue(); }
            Assert.AreEqual(StoryStateId.Ending, e.State);
        }

        [Test]
        public void CleanReadingNeedsAnEndingAndEveryQuestionOnThePathFirstTry()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            Mini.AnswerCurrent(s.Engine, true);
            Assert.IsFalse(s.Achievements.Unlocked.Contains("lectura_t"), "sin final todavía no cuenta");
            s.Engine.Continue();
            s.Engine.Choose(s.Engine.GetAvailableChoices().Find(c => c.id == "plain"));
            s.Engine.Continue();
            Assert.IsTrue(s.Achievements.Unlocked.Contains("lectura_t"));
        }

        [Test]
        public void CleanReadingFailsIfAnyQuestionWasMissed()
        {
            var s = Mini.Session(Mini.Episode());
            s.StartEpisode("t");
            PlayToEnding(s, false);
            Assert.IsFalse(s.Achievements.Unlocked.Contains("lectura_t"));
        }

        [Test]
        public void EndingNodeCanAskAQuestionBeforeTheEndingScreen()
        {
            var ep = Mini.Episode();
            ep.questions.Add(new QuestionData
            {
                id = "q_end", level = "B1", prompt = "?", options = { "a", "b" }, correct = 0, explanation = "e",
                fragments = { new TextVariant { level = "B1", body = "bad" } }
            });
            ep.GetNode("end_bad").questionId = "q_end";
            Assert.IsEmpty(StoryValidator.Validate(ep).Errors);
            var s = Mini.Session(ep);
            s.StartEpisode("t");
            PlayToEnding(s, true);
            Assert.IsTrue(s.Engine.TryGetQuestionResult("q_end", out _));
            Assert.IsTrue(s.Endings.Unlocked.Contains("bad"));
        }
    }

    public class DecisionLogTests
    {
        [Test]
        public void ChangesToTheSameVariableAreAddedUp()
        {
            var ep = StoryValidator.LoadFolder(out _).First(x => x.id == "e2");
            var s = Mini.Session(ep);
            s.StartEpisode("e2");
            Mini.AnswerCurrent(s.Engine, true);
            s.Engine.Continue();
            s.Engine.Choose(s.Engine.GetAvailableChoices().First(c => c.id == "instalar"));
            Assert.AreEqual("Bond with Sol +2, Loneliness -1", s.Log.Entries.Last(x => !x.isQuestion).detail);
        }

        [Test]
        public void CutExplainsWhichVisibleVariableDecided()
        {
            var ep = StoryValidator.LoadFolder(out _).First(x => x.id == "e2");
            var s = Mini.Session(ep);
            s.StartEpisode("e2");
            s.Events.RaiseNodeEntered(ep.GetNode("E2-10u"));
            Assert.AreEqual("Real connection was 0 (the limit was 5)", s.Log.Entries.Last().detail);

            int before = s.Log.Entries.Count;
            s.Events.RaiseNodeEntered(ep.GetNode("E2-10")); // depende de una variable oculta: no se cuenta
            Assert.AreEqual(before, s.Log.Entries.Count);
        }
    }

    public class SqliteSaveTests
    {
        [Test]
        public void OversizedSaveIsNotHiddenByAnOlderOne()
        {
            string dir = Path.Combine(Path.GetTempPath(), "storybranch_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SqliteSaveStore(Path.Combine(dir, "save.sqlite"));
                string big = new string('x', MiniSqlite.MaxPayloadBytes + 1), bigger = big + "y";

                store.Write("small");
                store.Write(big);
                Assert.AreEqual(big, store.Read(), "debe cargarse la partida más reciente");
                Assert.AreEqual("small", store.ReadBackup());

                store.Write(bigger);
                Assert.AreEqual(bigger, store.Read());
                Assert.AreEqual(big, store.ReadBackup());

                store.Write("small again");
                Assert.AreEqual("small again", store.Read());
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }

    public class SpeechTests
    {
        [Test]
        public void HighlightFollowsTheAudioPosition()
        {
            var starts = new[] { 0.2f, 0.5f, 0.5f, 1.4f };
            Assert.AreEqual(0, ReadAlong.WordAt(starts, 0f));
            Assert.AreEqual(0, ReadAlong.WordAt(starts, 0.4f));
            Assert.AreEqual(2, ReadAlong.WordAt(starts, 0.5f));
            Assert.AreEqual(3, ReadAlong.WordAt(starts, 99f));
            Assert.AreEqual("Hi <mark=#fff>there.</mark> You", ReadAlong.Highlight("Hi there. You", 3, 6, "#fff"));
        }

        [Test]
        public void StretchChangesDurationButNotPitch()
        {
            const int hz = 24000;
            var tone = new float[hz * 2];
            for (int i = 0; i < tone.Length; i++) tone[i] = Mathf.Sin(2 * Mathf.PI * 200 * i / hz);
            foreach (float rate in new[] { .75f, 1.25f, 1.5f })
            {
                var result = Narration.Stretch(tone, hz, rate);
                Assert.AreEqual(tone.Length / rate, result.Length, 2);
                int cycles = 0;
                for (int i = 1; i <= hz; i++) if (result[i - 1] < 0 && result[i] >= 0) cycles++;
                Assert.AreEqual(200, cycles, 4, $"tono a velocidad {rate}");
            }
        }

        /// <summary>Si falla, el texto de una escena cambió: ejecuta tools/generar_voz.py.</summary>
        [Test]
        public void NarrationMatchesEveryScene()
        {
            foreach (var ep in StoryValidator.LoadFolder(out _))
                foreach (var node in ep.nodes)
                    foreach (var t in node.texts)
                    {
                        string id = $"{node.id}_{t.level}";
                        var clip = Narration.Find(node.id, t.level, t.body);
                        Assert.IsNotNull(clip, $"{id}: sin narración o con otro texto");
                        Assert.AreEqual(ReadAlong.Words(t.body).Count, clip.starts.Length, id);
                        CollectionAssert.IsOrdered(clip.starts, id);
                        var audio = Narration.LoadAudio(clip);
                        Assert.IsNotNull(audio, id);
                        Assert.AreEqual(1, audio.channels, id);
                        Assert.Greater(audio.length, clip.starts[^1], id);
                    }
        }
    }

    public class ContentTests
    {
        [Test]
        public void AllStoriesValidateWithoutErrors()
        {
            int errors = StoryValidator.ValidateAll(out string report);
            Assert.AreEqual(0, errors, report);
        }

        [Test]
        public void ValidatorCatchesBrokenContent()
        {
            var ep = Mini.Episode();
            ep.GetNode("n1").choices[1].next = "nowhere";
            ep.questions[0].fragments[0].body = "not in the text";
            ep.GetNode("end_good").texts[0].body = "bad <b>tag";
            var r = StoryValidator.Validate(ep);
            Assert.IsTrue(r.Errors.Exists(e => e.Contains("nowhere")));
            Assert.IsTrue(r.Errors.Exists(e => e.Contains("no aparece literalmente")));
            Assert.IsTrue(r.Errors.Exists(e => e.Contains("etiquetas")));
        }

        [Test]
        public void MiniEpisodeIsValid()
        {
            var r = StoryValidator.Validate(Mini.Episode());
            Assert.IsEmpty(r.Errors, string.Join("\n", r.Errors));
        }

        static IEnumerable<TestCaseData> ReferenceRoutes() =>
            RouteSimulator.Routes().Select(r => new TestCaseData(r).SetName("Route: " + r.Name));

        [TestCaseSource(nameof(ReferenceRoutes))]
        public void ReferenceRouteReachesExpectedEnding(RouteSimulator.Route route)
        {
            LogAssert.ignoreFailingMessages = true;
            var episodes = StoryValidator.LoadFolder(out _);
            Assert.IsNull(RouteSimulator.Play(route, episodes));
        }
    }
}
