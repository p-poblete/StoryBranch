using System;
using System.Collections.Generic;

namespace StoryBranch
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public bool hasCurrent;
        public SessionState current = new();
        public List<string> unlockedEndings = new();
        public List<string> achievements = new();
        public List<EpisodeBest> bestScores = new();
        public List<int> foundSignals = new();
        public MasteryData mastery = new();
        public int readingPoints = 20;
        public OptionsData options = new();
    }

    /// <summary>Partida en curso: nodo, variables, preguntas respondidas, usos de opciones y registro.</summary>
    [Serializable]
    public class SessionState
    {
        public string episodeId;
        public int contentVersion;
        public string nodeId;
        public string level = "B1";
        public List<VarEntry> vars = new();
        public List<QuestionEntry> questions = new();
        public List<CounterEntry> attempts = new();
        public List<CounterEntry> choiceUses = new();
        public List<DecisionEntry> log = new();
        public List<RouteStep> route = new();
        public int runLookups;
    }

    [Serializable]
    public class QuestionEntry
    {
        public string id;
        public int outcome;
    }

    [Serializable]
    public class CounterEntry
    {
        public string key;
        public int count;
    }

    [Serializable]
    public class EpisodeBest
    {
        public string episodeId;
        public float score;
    }

    [Serializable]
    public class MasteryData
    {
        public float b1 = 0.5f;
        public float b2 = 0.5f;
        public int answeredB1;
        public int answeredB2;
        public string textLevel = "B1";
    }

    [Serializable]
    public class OptionsData
    {
        public bool readAloud;
        public float speechRate = 1f;
        public float speechVolume = 1f;
        public float musicVolume = .5f;
        public float textSize = 30f;
        public bool showHiddenVariables;
    }

    [Serializable]
    public class RouteStep
    {
        public string nodeId;
        public string choiceId;
    }

    [Serializable]
    public class DecisionEntry
    {
        public string nodeId;
        public string heading;
        public string text;
        public string detail;
        public bool isQuestion;
    }
}
