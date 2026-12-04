using System;
using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    [Serializable]
    public class Objective
    {
        public string id;
        public string text;
        public Transform target;
        public string targetName;
        public bool done;
        public int progress;
        public int required = 1;
        public bool optionalTarget;
        public string ProgressText => required > 1 ? $" ({progress}/{required})" : "";
    }

    public class Quest
    {
        public string title;
        public string description;
        public List<Objective> objectives = new List<Objective>();
        public bool Complete => objectives.TrueForAll(o => o.done);
        public int DoneCount { get { int c = 0; foreach (var o in objectives) if (o.done) c++; return c; } }
    }

    /// <summary>
    /// Scripted quest chain for Level 1. Gameplay objects call Notify("event") and this class advances the story.
    /// Events: camp_found, item:&lt;id&gt;, gate_reached, gate_opened, gate_passed, plaza_reached, riddle_read,
    /// guardian:&lt;n&gt;, puzzle_solved, key_taken, portal_entered
    /// </summary>
    public class QuestManager : MonoBehaviour
    {
        public static QuestManager I { get; private set; }

        [Header("Targets (filled by the builder)")]
        public Transform campTarget;
        public Transform gateTarget;
        public Transform plazaTarget;
        public Transform inscriptionTarget;
        public Transform centerTarget;
        public Transform portalTarget;

        [Header("Chapter (1 = Level 1, 2 = forest trail to the lake)")]
        public int chapter = 1;
        public Transform lakeTarget;
        public Transform riddleTarget;

        public Quest Current { get; private set; }
        public readonly List<Quest> Completed = new List<Quest>();
        public event Action<Quest> OnQuestChanged;
        public event Action<Objective> OnObjectiveDone;
        public event Action OnObjectivesUpdated;

        public Objective CurrentObjective => Current?.objectives.Find(o => !o.done);
        public Transform CurrentTarget { get; private set; }
        public string CurrentTargetName { get; private set; }
        public float TargetStartDistance { get; private set; }

        readonly HashSet<string> _fired = new HashSet<string>();
        int _stage = -1;
        bool _started;

        void Awake() { I = this; }

        public void Begin()
        {
            if (_started) return;
            _started = true;
            StartStage(0);
        }

        void StartStage(int stage)
        {
            if (Current != null && Current.Complete) Completed.Add(Current);
            _stage = stage;
            Current = BuildQuest(stage);
            if (Current == null) { RefreshTarget(); OnQuestChanged?.Invoke(null); return; }
            foreach (var o in Current.objectives) if (_fired.Contains(o.id)) o.done = true;
            RefreshTarget();
            OnQuestChanged?.Invoke(Current);
            if (stage > 0) GameUI.I?.Toast("New Quest", Current.title, "icon_map");
            if (Current.Complete) StartStage(stage + 1);
        }

        Quest BuildQuest(int stage)
        {
            var q = new Quest();
            if (chapter >= 2)
            {
                // rest areas between levels: camp for the night, then go on to the next level
                if (stage != 0) return null;
                bool lake = chapter == 2;
                q.title = lake ? "The Path to the Lake" : "Night in the Forest";
                q.description = lake
                    ? "The key of the four guardians hums in your pocket. Beyond the forest a crystal lake is waiting, but night is coming. Make camp, rest, and go on in the morning."
                    : "Two keys found. The forest grows quiet as the sun sets. Make camp, rest, and find the way to the next gate in the morning.";
                if (campTarget != null)
                {
                    q.objectives.Add(new Objective { id = "camp_reached", text = "Find a safe place to camp for the night", target = campTarget, targetName = "Camp Spot" });
                    q.objectives.Add(new Objective { id = "camp_slept", text = "Set up camp and sleep until morning", target = campTarget, targetName = "Camp" });
                }
                if (riddleTarget != null)
                    q.objectives.Add(new Objective { id = "gate_riddle", text = "Solve the riddle of the Lake Gate (press E)", target = riddleTarget, targetName = "Riddle Stone" });
                q.objectives.Add(lake
                    ? new Objective { id = "lake_reached", text = "Step through the gate to the lake", target = lakeTarget, targetName = "Crystal Lake" }
                    : new Objective { id = "next_gate", text = "Go through the gate to the next level", target = lakeTarget, targetName = "Next Gate" });
                return q;
            }
            switch (stage)
            {
                case 0:
                    q.title = "Lost in the Woods";
                    q.description = "You wake up alone on the mossy ground of a forest you have never seen. Smoke rises between the trees — someone must have camped nearby.";
                    q.objectives.Add(new Objective { id = "camp_found", text = "Find the abandoned camp", target = campTarget, targetName = "Abandoned Camp" });
                    return q;
                case 1:
                    q.title = "Gather Supplies";
                    q.description = "The camp is empty, but its owner left useful things behind. Gather everything you need for the journey. Look for the glowing markers.";
                    foreach (var item in ItemDB.All)
                    {
                        if (!item.supply) continue;
                        var col = FindCollectible(item.id);
                        q.objectives.Add(new Objective { id = "item:" + item.id, text = "Take the " + item.name, target = col ? col.transform : campTarget, targetName = item.name });
                    }
                    return q;
                case 2:
                    q.title = "The Ancient Gate";
                    q.description = "The map shows a stone gate deep in the forest, marked with a strange symbol. Maybe it is the way out.";
                    q.objectives.Add(new Objective { id = "gate_reached", text = "Follow the map to the ancient gate", target = gateTarget, targetName = "Ancient Gate" });
                    q.objectives.Add(new Objective { id = "gate_opened", text = "Open the ancient gate (press E)", target = gateTarget, targetName = "Ancient Gate" });
                    q.objectives.Add(new Objective { id = "gate_passed", text = "Step through the gate", target = gateTarget, targetName = "Ancient Gate" });
                    return q;
                case 3:
                    q.title = "The Four Guardians";
                    q.description = "Beyond the gate lies a glade watched by four stone guardians. An ancient inscription holds the secret of the order in which they must be awakened.";
                    q.objectives.Add(new Objective { id = "plaza_reached", text = "Follow the glowing trail", target = plazaTarget, targetName = "Guardians' Glade" });
                    q.objectives.Add(new Objective { id = "riddle_read", text = "Read the ancient inscription", target = inscriptionTarget, targetName = "Ancient Inscription" });
                    q.objectives.Add(new Objective { id = "puzzle_solved", text = "Awaken the guardians in the order of the verses", target = centerTarget, targetName = "The Four Guardians", required = 4 });
                    q.objectives.Add(new Objective { id = "key_taken", text = "Claim the Key of the Four Guardians", target = centerTarget, targetName = "Guardian Key" });
                    q.objectives.Add(new Objective { id = "portal_entered", text = "Leave through the exit portal", target = portalTarget, targetName = "Exit Portal" });
                    return q;
            }
            return null;
        }

        CollectibleItem FindCollectible(string id)
        {
            foreach (var c in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.itemId == id) return c;
            return null;
        }

        public void Notify(string evt)
        {
            if (string.IsNullOrEmpty(evt)) return;

            if (evt.StartsWith("guardian:"))
            {
                int.TryParse(evt.Substring(9), out int n);
                var g = Current?.objectives.Find(o => o.id == "puzzle_solved");
                if (g != null) { g.progress = n; OnObjectivesUpdated?.Invoke(); }
                return;
            }

            if (!_fired.Add(evt)) return;
            if (Current == null) return;

            var obj = Current.objectives.Find(o => o.id == evt);
            if (obj != null && !obj.done)
            {
                obj.done = true;
                if (obj.required > 1) obj.progress = obj.required;
                OnObjectiveDone?.Invoke(obj);
                if (Current.objectives.Count > 1 && !Current.Complete && !evt.StartsWith("item:"))
                    GameUI.I?.Toast("Objective Updated", obj.text, "icon_check");
            }
            RefreshTarget();
            OnObjectivesUpdated?.Invoke();

            if (Current.Complete)
            {
                GameUI.I?.Toast("Quest Complete", Current.title, "icon_check");
                StartStage(_stage + 1);
            }
        }

        void Update()
        {
            // during the supplies quest, always point at the nearest remaining item
            if (_stage == 1 && Current != null) RefreshTarget(false);
        }

        void RefreshTarget(bool resetDistance = true)
        {
            Transform best = null; string bestName = null;
            var o = CurrentObjective;
            if (_stage == 1 && Current != null)
            {
                var p = GameManager.I && GameManager.I.player ? GameManager.I.player.transform.position : Vector3.zero;
                float bd = float.MaxValue;
                foreach (var ob in Current.objectives)
                {
                    if (ob.done || ob.target == null) continue;
                    float d = (ob.target.position - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = ob.target; bestName = ob.targetName; }
                }
            }
            else if (o != null) { best = o.target; bestName = o.targetName; }

            if (best != CurrentTarget)
            {
                CurrentTarget = best;
                CurrentTargetName = bestName;
                if (best != null && GameManager.I && GameManager.I.player)
                    TargetStartDistance = Mathf.Max(5f, Vector3.Distance(GameManager.I.player.transform.position, best.position));
            }
            else if (resetDistance && best != null && GameManager.I && GameManager.I.player)
            {
                TargetStartDistance = Mathf.Max(TargetStartDistance, Vector3.Distance(GameManager.I.player.transform.position, best.position));
            }
        }
    }
}
