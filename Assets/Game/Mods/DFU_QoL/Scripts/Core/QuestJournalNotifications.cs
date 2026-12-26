using System;
using System.Collections.Generic;
using System.Linq;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class QuestJournalNotifications : MonoBehaviour
    {
        readonly Dictionary<ulong, string> snapshots = new Dictionary<ulong, string>();
        bool initialized;
        float nextCheck;

        void Awake()
        {
            SaveLoadManager.OnStartLoad += BeginLoad;
            SaveLoadManager.OnLoad += FinishLoad;
            StartGameBehaviour.OnNewGame += Reset;
        }

        void OnDestroy()
        {
            SaveLoadManager.OnStartLoad -= BeginLoad;
            SaveLoadManager.OnLoad -= FinishLoad;
            StartGameBehaviour.OnNewGame -= Reset;
        }

        void BeginLoad(SaveData_v1 data) => Reset();
        void FinishLoad(SaveData_v1 data) => CheckJournal(false);

        void Reset()
        {
            snapshots.Clear();
            initialized = false;
        }

        void Update()
        {
            if (!GameManager.HasInstance || !GameManager.Instance.IsPlayingGame() || Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + 0.4f;
            CheckJournal(initialized);
        }

        void CheckJournal(bool notify)
        {
            var machine = QuestMachine.Instance;
            var tracker = QuestObjectiveTracker.Instance;
            var letters = tracker.GetSupplementalJournalMessages().ToLookup(message => message.ParentQuest.UID);
            var live = new HashSet<ulong>();
            foreach (ulong uid in machine.GetAllActiveQuests())
            {
                var quest = machine.GetQuest(uid);
                var logs = quest?.GetLogMessages();
                if (logs == null || (logs.Length == 0 && !letters.Contains(uid)))
                    continue;

                live.Add(uid);
                string state = string.Join(",", logs.OrderBy(log => log.stepID)
                    .Select(log => log.stepID + ":" + log.messageID + ":" + log.dateTime?.ToSeconds())) +
                    "|" + string.Join(",", letters[uid].Select(message => message.ID).OrderBy(id => id)) +
                    "|" + string.Join(",", tracker.GetObjectives(quest)
                        .Select(objective => objective.Rule.id + ":" + objective.Completed).OrderBy(value => value, StringComparer.Ordinal));
                string previous;
                bool changed = !snapshots.TryGetValue(uid, out previous) || previous != state;
                snapshots[uid] = state;
                if (notify && changed && ModSettings.EnhancedJournalEnabled)
                {
                    string title = string.IsNullOrEmpty(quest.DisplayName) ? quest.QuestName : quest.DisplayName;
                    DaggerfallUI.AddHUDText("Journal updated: " + title);
                }
            }

            foreach (ulong uid in snapshots.Keys.Where(uid => !live.Contains(uid)).ToArray())
                snapshots.Remove(uid);
            initialized = true;
        }
    }
}
