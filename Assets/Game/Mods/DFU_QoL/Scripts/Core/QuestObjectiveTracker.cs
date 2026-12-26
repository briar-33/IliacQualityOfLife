using System;
using System.Collections.Generic;
using System.Linq;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace DFU_QoL
{
    internal sealed class QuestObjectiveTracker : IHasModSaveData
    {
        internal static readonly QuestObjectiveTracker Instance = new QuestObjectiveTracker();

        [Serializable]
        class Catalog
        {
            public int version;
            public QuestRules[] quests;
        }

        [Serializable]
        internal class QuestRules
        {
            public string questCode;
            public string category;
            public string previousTitle;
            public ObjectiveRule[] objectives;
            public Evidence[] noFurtherObjectives;
            public JournalLetter[] journalLetters;
            public string previewTitle;
            public PreviewMessage[] previewMessages;
            public PreviewStage[] previewStages;
        }

        [Serializable]
        internal class PreviewMessage
        {
            public int id;
            public string text;
        }

        [Serializable]
        internal class PreviewStage
        {
            public string label;
            public Evidence facts;
        }

        [Serializable]
        internal class JournalLetter
        {
            public int message;
            public Evidence when;
        }

        [Serializable]
        internal class ObjectiveRule
        {
            public string id;
            public string title;
            public string descriptionTask;
            public string mapRegion;
            public string mapLocation;
            public string mapSymbol;
            public Evidence[] reveal;
            public Evidence[] complete;
            public Evidence[] cancel;
        }

        // Alternatives are ORed. All conditions inside an alternative must hold.
        [Serializable]
        internal class Evidence
        {
            public int message;
            public string[] tasks;
            public string[] withoutTasks;
            public string item;
            public int[] previewLogs;
        }

        public enum ObjectiveStatus
        {
            Active,
            Completed,
            Cancelled,
        }

        [Serializable]
        public class SavedObjective
        {
            public string id;
            public ObjectiveStatus status;
        }

        [Serializable]
        public class SavedQuest
        {
            public ulong uid;
            public string code;
            public List<SavedObjective> objectives = new List<SavedObjective>();
        }

        [Serializable]
        public class SaveData
        {
            public List<SavedQuest> quests = new List<SavedQuest>();
            public List<ulong> trackedQuests;
            public bool trackedMarkersOnly;
        }
        internal readonly HashSet<ulong> TrackedQuests = new HashSet<ulong>();
        internal bool TrackedMarkersOnly;


        internal class VisibleObjective
        {
            public ObjectiveRule Rule;
            public bool Completed;
        }

        readonly Dictionary<string, QuestRules> catalog = new Dictionary<string, QuestRules>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<ulong, SavedQuest> progress = new Dictionary<ulong, SavedQuest>();

        internal void Initialize(Mod mod)
        {
            catalog.Clear();
            try
            {
                var asset = mod.GetAsset<TextAsset>("quest_objectives.json");
                if (asset == null)
                    throw new InvalidOperationException("quest_objectives.json is missing from the mod bundle.");

                Catalog data = null;
                var serializer = new FullSerializer.fsSerializer();
                serializer.TryDeserialize(FullSerializer.fsJsonParser.Parse(asset.text.TrimStart('\uFEFF')), ref data)
                    .AssertSuccessWithoutWarnings();
                if (data == null || data.version != 2 || data.quests == null)
                    throw new InvalidOperationException("Unsupported quest_objectives.json format.");

                foreach (var quest in data.quests)
                {
                    if (quest != null && !string.IsNullOrEmpty(quest.questCode) && quest.objectives != null)
                        catalog[quest.questCode] = quest;
                }
                Debug.Log("[DFU_QoL] Loaded objective catalog for " + catalog.Count + " quests.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DFU_QoL] Could not load quest objectives: " + ex.Message);
            }

            QuestMachine.OnTick -= UpdateActiveQuests;
            QuestMachine.OnTick += UpdateActiveQuests;
            QuestMachine.OnQuestEnded -= ForgetQuest;
            QuestMachine.OnQuestEnded += ForgetQuest;
            StartGameBehaviour.OnNewGame -= ClearProgress;
            StartGameBehaviour.OnNewGame += ClearProgress;
        }

        void ClearProgress()
        {
            progress.Clear();
            TrackedQuests.Clear();
            TrackedMarkersOnly = false;
        }

        void ForgetQuest(Quest quest)
        {
            progress.Remove(quest.UID);
        }

        void UpdateActiveQuests()
        {
            var machine = QuestMachine.Instance;
            foreach (ulong uid in machine.GetAllActiveQuests())
            {
                var quest = machine.GetQuest(uid);
                if (quest == null)
                    continue;
                if (quest.QuestComplete)
                    ForgetQuest(quest);
                else
                    UpdateQuest(quest, GetPlayerItems());
            }
        }

        static ItemCollection GetPlayerItems()
        {
            return GameManager.HasInstance ? GameManager.Instance.PlayerEntity?.Items : null;
        }

        SavedQuest UpdateQuest(Quest quest, ItemCollection items)
        {
            QuestRules rules;
            if (string.IsNullOrEmpty(quest.QuestName) || !catalog.TryGetValue(quest.QuestName, out rules) ||
                rules.objectives.Length == 0)
                return null;

            SavedQuest saved;
            if (!progress.TryGetValue(quest.UID, out saved) || saved.code != quest.QuestName)
                saved = new SavedQuest { uid = quest.UID, code = quest.QuestName };

            var logs = quest.GetLogMessages() ?? new Quest.LogEntry[0];
            bool published = logs.Length != 0 || FindJournalLetter(quest, rules, logs, items) != 0;
            Evaluate(rules.objectives, saved, published, evidence => Matches(quest, logs, items, evidence));
            if (saved.objectives.Count != 0)
                progress[quest.UID] = saved;
            return saved;
        }

        static void Evaluate(ObjectiveRule[] rules, SavedQuest saved, bool published, Func<Evidence, bool> matches)
        {
            foreach (var rule in rules)
            {
                var previous = saved.objectives.Find(objective => objective.id == rule.id);
                if (previous != null && previous.status != ObjectiveStatus.Active)
                    continue;

                // Completion can establish a historical objective in a pre-mod save.
                // The catalog must use an outcome specific to that objective.
                bool completed = Matches(rule.complete, matches);
                bool cancelled = !completed && Matches(rule.cancel, matches);
                if (previous == null)
                {
                    if (!completed && (cancelled || !published || !Matches(rule.reveal, matches)))
                        continue;

                    previous = new SavedObjective { id = rule.id };
                    saved.objectives.Add(previous);
                }

                if (completed)
                    previous.status = ObjectiveStatus.Completed;
                else if (cancelled)
                    previous.status = ObjectiveStatus.Cancelled;
            }

        }

        static bool Matches(Evidence[] alternatives, Func<Evidence, bool> matches)
        {
            return alternatives != null && alternatives.Any(matches);
        }

        internal QuestRules[] GetPreviewQuests()
        {
            return catalog.Values.OrderBy(quest => quest.previewTitle ?? quest.questCode).ToArray();
        }

        internal string GetCategory(string questCode)
        {
            QuestRules rules;
            return !string.IsNullOrEmpty(questCode) && catalog.TryGetValue(questCode, out rules)
                ? rules.category : null;
        }

        internal static IEnumerable<VisibleObjective> GetPreviewObjectives(QuestRules rules, Evidence facts)
        {
            var saved = new SavedQuest { code = rules.questCode };
            Evaluate(rules.objectives, saved, true, evidence => MatchesPreview(facts, evidence));
            return GetVisibleObjectives(rules.objectives, saved);
        }

        internal static bool HasPreviewFallback(QuestRules rules, Evidence facts)
        {
            return !Matches(rules.noFurtherObjectives, evidence => MatchesPreview(facts, evidence));
        }

        static bool MatchesPreview(Evidence facts, Evidence evidence)
        {
            return evidence != null &&
                (evidence.message == 0 || evidence.message == facts.message ||
                    facts.previewLogs != null && facts.previewLogs.Contains(evidence.message)) &&
                (evidence.tasks == null || evidence.tasks.All(task => HasPreviewSymbol(facts.tasks, task))) &&
                (evidence.withoutTasks == null || !evidence.withoutTasks.Any(task => HasPreviewSymbol(facts.tasks, task))) &&
                (string.IsNullOrEmpty(evidence.item) || HasPreviewSymbol(new[] { facts.item }, evidence.item));
        }

        static bool HasPreviewSymbol(string[] symbols, string expected)
        {
            return symbols != null && symbols.Any(symbol => !string.IsNullOrEmpty(symbol) &&
                string.Equals(symbol.Trim('_'), expected.Trim('_'), StringComparison.OrdinalIgnoreCase));
        }

        static bool Matches(Quest quest, Quest.LogEntry[] logs, ItemCollection items, Evidence[] alternatives)
        {
            return alternatives != null && alternatives.Any(evidence => Matches(quest, logs, items, evidence));
        }

        static bool Matches(Quest quest, Quest.LogEntry[] logs, ItemCollection items, Evidence evidence)
        {
            if (evidence == null ||
                evidence.message != 0 && !logs.Any(log => log.messageID == evidence.message) ||
                evidence.tasks != null && !evidence.tasks.All(task => IsTaskSet(quest, task)) ||
                evidence.withoutTasks != null && evidence.withoutTasks.Any(task => IsTaskSet(quest, task)))
                return false;

            if (string.IsNullOrEmpty(evidence.item))
                return true;

            var item = quest.GetItem(new Symbol(evidence.item));
            return item != null && items != null && items.Contains(item);
        }

        static int FindJournalLetter(Quest quest, QuestRules rules, Quest.LogEntry[] logs, ItemCollection items)
        {
            if (rules.journalLetters == null)
                return 0;

            foreach (var letter in rules.journalLetters)
            {
                if (Matches(quest, logs, items, letter.when))
                    return letter.message;
            }
            return 0;
        }

        internal IEnumerable<Message> GetSupplementalJournalMessages()
        {
            var machine = QuestMachine.Instance;
            var items = GetPlayerItems();
            foreach (ulong uid in machine.GetAllActiveQuests())
            {
                var quest = machine.GetQuest(uid);
                QuestRules rules;
                if (quest == null || quest.QuestComplete || string.IsNullOrEmpty(quest.QuestName) ||
                    !catalog.TryGetValue(quest.QuestName, out rules) || rules.journalLetters == null)
                    continue;

                var logs = quest.GetLogMessages();
                if (logs == null || logs.Length != 0)
                    continue;

                int letterId = FindJournalLetter(quest, rules, logs, items);
                if (letterId != 0)
                {
                    var letter = quest.GetMessage(letterId);
                    if (letter != null)
                        yield return letter;
                }
            }
        }

        static bool IsTaskSet(Quest quest, string symbol)
        {
            var task = quest.GetTask(new Symbol(symbol));
            return task != null && !task.IsDropped && task.IsTriggered;
        }

        internal IEnumerable<VisibleObjective> GetObjectives(Quest quest)
        {
            var saved = UpdateQuest(quest, GetPlayerItems());
            if (saved == null)
                yield break;

            foreach (var objective in GetVisibleObjectives(catalog[saved.code].objectives, saved))
                yield return objective;
        }

        static IEnumerable<VisibleObjective> GetVisibleObjectives(ObjectiveRule[] rules, SavedQuest saved)
        {
            foreach (var objective in saved.objectives)
            {
                if (objective.status == ObjectiveStatus.Cancelled)
                    continue;

                var rule = Array.Find(rules, candidate => candidate.id == objective.id);
                if (rule != null)
                    yield return new VisibleObjective { Rule = rule, Completed = objective.status == ObjectiveStatus.Completed };
            }
        }

        internal bool HasUnspecifiedObjective(Quest quest)
        {
            var logs = quest.GetLogMessages();
            if (logs == null || logs.Length == 0)
                return false;

            QuestRules rules;
            return !catalog.TryGetValue(quest.QuestName, out rules) || !Matches(quest, logs, GetPlayerItems(), rules.noFurtherObjectives);
        }

        public Type SaveDataType { get { return typeof(SaveData); } }

        public object NewSaveData()
        {
            return new SaveData();
        }

        public object GetSaveData()
        {
            UpdateActiveQuests();
            var machine = QuestMachine.Instance;
            return new SaveData
            {
                quests = progress.Values.Where(quest => machine.GetQuest(quest.uid) != null).ToList(),
                trackedQuests = TrackedQuests.Where(uid => machine.GetQuest(uid) != null && !machine.GetQuest(uid).QuestComplete).ToList(),
                trackedMarkersOnly = TrackedMarkersOnly,
            };
        }

        public void RestoreSaveData(object saveData)
        {
            ClearProgress();
            var data = saveData as SaveData;
            if (data == null || data.quests == null)
                return;
            TrackedMarkersOnly = data.trackedMarkersOnly;
            if (data.trackedQuests != null)
                TrackedQuests.UnionWith(data.trackedQuests);

            foreach (var quest in data.quests)
            {
                if (quest != null && quest.objectives != null && !string.IsNullOrEmpty(quest.code))
                    progress[quest.uid] = quest;
            }
        }
    }
}
