using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Shows what one person needs, wants and is about to do.</summary>
    public sealed class NpcMindWindow : EditorWindow
    {
        private PedestrianSystem _system;
        private PedestrianBody _body;
        private bool _follow;
        private Vector2 _scroll;

        [MenuItem("Window/OneCity/NPC Mind")]
        private static void Open() => GetWindow<NpcMindWindow>("NPC Mind");

        private void OnInspectorUpdate()
        {
            if (!Application.isPlaying)
                return;
            if (_follow && _body != null && SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(_body.transform.position);
            Repaint();
        }

        private void OnSelectionChange()
        {
            GameObject selected = Selection.activeGameObject;
            var body = selected != null ? selected.GetComponentInParent<PedestrianBody>() : null;
            if (body != null)
                _body = body;
        }

        private void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Press Play, then click a person in the Scene view or pick one here.", MessageType.Info);
                return;
            }

            if (_system == null)
                _system = FindFirstObjectByType<PedestrianSystem>();
            if (_system == null)
            {
                EditorGUILayout.HelpBox("There is no Pedestrian System in this scene.", MessageType.Warning);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Pick a random person"))
                {
                    _body = _system.GetRandomBody();
                    Selection.activeObject = _body != null ? _body.gameObject : null;
                }
                _follow = GUILayout.Toggle(_follow, "Follow in Scene view", "Button");
            }

            if (_body == null || !_system.TryGetPerson(_body, out Pedestrian person))
            {
                EditorGUILayout.HelpBox("Nobody is selected, or this person is at home.", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            Resident resident = person.Resident;
            EditorGUILayout.LabelField("Name", resident.Name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Job", resident.HasJob
                ? $"{resident.JobName}, {ToTime(resident.WorkStart)} to {ToTime(resident.WorkEnd)}"
                : "None");
            EditorGUILayout.LabelField("Awake", $"{ToTime(resident.WakeHour)} to {ToTime(resident.BedHour)}");
            EditorGUILayout.LabelField("Now", Describe(person));
            if (person.Brain == null)
                EditorGUILayout.HelpBox("This person has no mind. Select the Pedestrian System and press 'Give people goals'.", MessageType.Info);
            else
                DrawBrain(person.Brain);
            EditorGUILayout.EndScrollView();
        }

        private static string ToTime(float hour) => $"{(int)hour:00}:{(int)(hour * 60f) % 60:00}";

        private static string Describe(Pedestrian person)
        {
            if (person.IsFleeing)
                return "Running away!";
            if (person.IsLeaving)
                return "Going home";
            if (person.IsOnDuty && person.Activity != PedestrianActivity.Working)
                return "Going to work";
            switch (person.Activity)
            {
                case PedestrianActivity.Talking: return "Talking";
                case PedestrianActivity.Watching: return "Watching what is going on";
                case PedestrianActivity.Working: return person.IsInside ? "Working inside" : "Working";
                case PedestrianActivity.Waiting: return "Waiting in line";
                case PedestrianActivity.GoingToSpot: return "Stepping up";
                case PedestrianActivity.UsingPlace: return "Busy";
                default: return person.Brain != null && person.Brain.HasPlan ? "On the way" : "Strolling";
            }
        }

        private static void DrawBrain(Brain brain)
        {
            MindModel mind = brain.Mind;
            EditorGUILayout.LabelField("Mind", mind.Name);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Needs", EditorStyles.boldLabel);
            for (int i = 0; i < mind.Needs.Length; i++)
            {
                Rect bar = EditorGUILayout.GetControlRect();
                EditorGUI.ProgressBar(bar, brain.GetNeed(i), $"{mind.Needs[i].Name}  {brain.GetNeed(i):P0}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Goal", brain.Goal >= 0 ? mind.Goals[brain.Goal].Name : "None right now", EditorStyles.boldLabel);
            for (int i = 0; i < brain.Plan.Count; i++)
            {
                string mark = i < brain.CurrentStep ? "done" : i == brain.CurrentStep ? "now" : "next";
                EditorGUILayout.LabelField($"   {i + 1}. {mind.GetActionName(brain.Plan[i])}", mark);
            }
            if (brain.ImpossibleGoal >= 0)
            {
                EditorGUILayout.HelpBox($"'{mind.Goals[brain.ImpossibleGoal].Name}' was more urgent, but no plan was possible. "
                    + "Is the place too far away, full or closed?", MessageType.Warning);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Facts", string.Join(", ", brain.GetFacts()));
            EditorGUILayout.LabelField("Did before", EditorStyles.boldLabel);
            for (int i = brain.History.Count - 1; i >= 0; i--)
                EditorGUILayout.LabelField($"   {mind.GetActionName(brain.History[i])}");
        }
    }
}
