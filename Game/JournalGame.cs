using Reflash.Hijack;
using Reflash.Wire;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Quests;

namespace Reflash.Game
{
    /// <summary>
    /// Reads the quest log the way the vanilla journal does.
    ///
    /// The list to read is <c>Quest.Quests</c>, not <c>Quest.ActiveQuests</c>. The second one is a leftover: nothing
    /// in the game ever adds to it, only removes and clears - so the journal came up empty on a save with a running
    /// quest. Whether a quest is listed is decided by its vanilla journal row - see <see cref="ShowsInJournal"/>.
    ///
    /// The two actions the journal offers change no save state. Showing a step on the map is a UI navigation through
    /// the same cross-open the vanilla journal uses; tracking a quest is the player's own HUD choice.
    /// </summary>
    internal sealed class JournalGame : IJournalSource
    {
        public List<QuestView> ActiveQuests()
        {
            var views = new List<QuestView>();

            Il2CppSystem.Collections.Generic.List<Quest> active = Quest.Quests;
            if (active == null) return views;

            for (int i = 0; i < active.Count; i++)
            {
                Quest q = active[i];
                if (q == null || !ShowsInJournal(q)) continue;

                var view = new QuestView
                {
                    Id = QuestId(q, i),
                    Title = Text.Clean(GameVersion.QuestTitle(q)),
                    Subtitle = Text.Clean(GameVersion.QuestSubtitle(q)),
                    Description = Text.Clean(GameVersion.QuestDescription(q)),
                    Tracked = q.IsTracked,
                };

                if (q.Expires)
                {
                    int minsLeft = 0;

                    // The same threshold vanilla colours red - two hours, expressed in minutes as the game counts.
                    try
                    {
                        minsLeft = q.GetMinsUntilExpiry();
                        view.Critical = minsLeft <= 120;
                    }
                    catch (Exception e)
                    {
                        view.Critical = false;
                        Core.Log.Warning($"[Reflash/journal] expiry of '{view.Title}' unreadable, shown as not critical: {e.Message}");
                    }

                    view.ExpiresIn = Text.Clean(GameVersion.QuestExpiry(q, minsLeft));
                }

                Il2CppSystem.Collections.Generic.List<QuestEntry> entries = q.Entries;
                if (entries != null)
                {
                    for (int e = 0; e < entries.Count; e++)
                    {
                        QuestEntry entry = entries[e];
                        if (entry == null || entry.State == EQuestState.Inactive) continue;

                        view.Steps.Add(new QuestStepView
                        {
                            Title = Text.Clean(GameVersion.EntryTitle(entry)),
                            State = StateName(entry.State),
                            HasPoi = entry.PoI != null,
                        });
                    }
                }

                views.Add(view);
            }

            return views;
        }

        public RankView Rank()
        {
            var view = new RankView();
            if (!NetworkSingleton<LevelManager>.InstanceExists) return view;

            LevelManager level = NetworkSingleton<LevelManager>.Instance;
            view.Name = Text.Clean(level.Rank.ToString());
            view.Tier = level.Tier;
            view.Xp = level.XP;
            view.XpForNext = (int)level.XPToNextTier;
            return view;
        }

        public string ShowStepOnMap(string questId, int stepIndex)
        {
            Quest quest = FindQuest(questId);
            if (quest == null) return Reply.NotFound;

            Il2CppSystem.Collections.Generic.List<QuestEntry> entries = quest.Entries;
            if (entries == null) return Reply.NotFound;

            // The index counts the steps the page was shown, which skips inactive ones - so it is resolved the same
            // way rather than used against the raw list.
            int shown = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                QuestEntry entry = entries[i];
                if (entry == null || entry.State == EQuestState.Inactive) continue;

                if (++shown != stepIndex) continue;
                if (entry.PoI == null) return Reply.Refused;

                // Handed over as a position rather than a POI id: the map then has nothing to resolve, and the same
                // argument works for the contacts screen, where there is no POI to name at all.
                string focus = MapSpace.FocusArg(entry.PoI.transform.position);
                if (focus.Length == 0) return Reply.Refused;

                return AppHijack.Open(VanillaApp.Map, focus) ? Reply.Ok : Reply.Refused;
            }

            return Reply.NotFound;
        }

        /// <summary>
        /// Flips whether a quest is tracked, through <c>Quest.SetIsTracked</c> - the call behind a click on a vanilla
        /// journal row. It also shows or hides the HUD entry and the compass marker, so nothing else needs doing.
        /// Tracking is per player and never leaves this machine.
        /// </summary>
        public string ToggleTracked(string questId)
        {
            Quest quest = FindQuest(questId);
            if (quest == null)
            {
                Core.Log.Warning($"[Reflash/journal] track: no quest '{questId}'");
                return Reply.NotFound;
            }

            bool tracked = !quest.IsTracked;
            quest.SetIsTracked(tracked);
            Core.Log.Msg($"[Reflash/journal] {(tracked ? "tracking" : "untracked")} '{Text.Clean(GameVersion.QuestTitle(quest))}'");
            return Reply.Ok;
        }

        /// <summary>
        /// Changes when a quest is added or removed, when any step changes state, or when the rank moves. Cheap on
        /// purpose - the pulse reads it four times a second for every app.
        /// </summary>
        public int Revision
        {
            get
            {
                unchecked
                {
                    int hash = 17;

                    Il2CppSystem.Collections.Generic.List<Quest> active = Quest.Quests;
                    hash = hash * 31 + (active?.Count ?? 0);

                    if (active != null)
                    {
                        for (int i = 0; i < active.Count; i++)
                        {
                            Quest q = active[i];
                            if (q == null) continue;

                            hash = hash * 31 + (int)q.State;
                            hash = hash * 31 + (q.IsTracked ? 1 : 0);

                            Il2CppSystem.Collections.Generic.List<QuestEntry> entries = q.Entries;
                            if (entries == null) continue;

                            for (int e = 0; e < entries.Count; e++)
                                if (entries[e] != null) hash = hash * 31 + (int)entries[e].State;
                        }
                    }

                    if (NetworkSingleton<LevelManager>.InstanceExists)
                    {
                        LevelManager level = NetworkSingleton<LevelManager>.Instance;
                        hash = hash * 31 + level.TotalXP;
                    }

                    return hash;
                }
            }
        }

        /// <summary>
        /// Whether the vanilla journal lists this quest: it has a row there and the row is switched on.
        ///
        /// The row is read rather than the rule behind it restated. <c>Quest.ShouldShowJournalEntry</c> switches it
        /// (a deal a dealer handles is hidden), but some quests never get a visible row at all - a dead drop
        /// collection is one - and a restated rule listed those while the vanilla journal said "Nothing to do".
        /// </summary>
        private static bool ShowsInJournal(Quest quest)
        {
            if (quest.State != EQuestState.Active) return false;

            UnityEngine.RectTransform row = quest.journalEntry;
            return row != null && row.gameObject.activeSelf;
        }

        /// <summary>
        /// A stable id for a quest. The GUID is the real one, but a quest whose GUID has not been assigned yet would
        /// collide with every other such quest, so the list position is the fallback - stable enough for the moment
        /// between a page rendering and the player pressing something on it.
        /// </summary>
        private static string QuestId(Quest quest, int index)
        {
            try
            {
                string guid = quest.GUID.ToString();
                if (!string.IsNullOrEmpty(guid) && guid != System.Guid.Empty.ToString()) return guid;
            }
            catch { /* not registered yet */ }

            return "#" + index;
        }

        private static Quest FindQuest(string id)
        {
            Il2CppSystem.Collections.Generic.List<Quest> active = Quest.Quests;
            if (active == null || string.IsNullOrEmpty(id)) return null;

            for (int i = 0; i < active.Count; i++)
                if (active[i] != null && QuestId(active[i], i) == id) return active[i];

            return null;
        }

        private static string StateName(EQuestState state) => state switch
        {
            EQuestState.Completed => "completed",
            EQuestState.Failed => "failed",
            EQuestState.Expired => "failed",
            EQuestState.Cancelled => "failed",
            _ => "active",
        };
    }
}
