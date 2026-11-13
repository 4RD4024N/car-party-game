using CarParty.Audio;
using CarParty.Dev;
using CarParty.Impact;
using CarParty.Networking;
using CarParty.Players;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Car Party/Impact Lab: throws this machine's car into one target per material (<see cref="ImpactLabRig"/>) at a
    /// set speed, square on or glancing, and shows what the hit came out as (speed, equivalent speed, weight, tier,
    /// material). Opens the Playground solo when the game is not running. Below, the hit sound sets to listen to one by
    /// one without driving (as the Engine Sound Lab does).
    /// </summary>
    public class ImpactLab : EditorWindow
    {
        const string PlaygroundScene = "Assets/_Game/Scenes/Playground.unity";
        const string AutoStartKey = "CarParty.ImpactLab.AutoStart";
        static readonly float[] Speeds = { 5f, 10f, 15f, 25f };

        int target;
        bool glancing;
        float listenImpact = 10f;
        Vector2 scroll;
        AudioSource preview;
        static bool soloRequested;

        [MenuItem("Car Party/Impact Lab", priority = 22)]
        static void Open() => GetWindow<ImpactLab>("Impact Lab");

        void OnEnable() => EditorApplication.update += Tick;

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            if (preview) DestroyImmediate(preview.gameObject);
        }

        // In Play Mode after "Open the Playground": starts a solo session once the game is up, then builds the lab.
        void Tick()
        {
            if (EditorApplication.isPlaying)
            {
                if (SessionState.GetBool(AutoStartKey, false))
                {
                    if (!soloRequested && !NetworkPlayer.Local && SessionManager.Instance)
                    {
                        soloRequested = true; // StartSolo refuses a second session anyway
                        SessionManager.Instance.StartSolo(0);
                    }
                    if (NetworkPlayer.Local && NetworkPlayer.Local.Car)
                    {
                        SessionState.SetBool(AutoStartKey, false);
                        ImpactLabRig.Build(NetworkPlayer.Local.Car);
                    }
                }
                Repaint();
            }
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Crash lab", EditorStyles.boldLabel);
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("The lab runs in Play Mode. This opens the Playground, starts a solo game and builds the target strip.", MessageType.Info);
                if (GUILayout.Button("Open the Playground and play"))
                {
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        EditorSceneManager.OpenScene(PlaygroundScene);
                        SessionState.SetBool(AutoStartKey, true);
                        soloRequested = false;
                        EditorApplication.isPlaying = true;
                    }
                }
            }
            else
            {
                var rig = ImpactLabRig.Instance;
                if (!rig)
                {
                    EditorGUILayout.HelpBox("No lab yet: start a game (solo is fine), then build it.", MessageType.None);
                    using (new EditorGUI.DisabledScope(!NetworkPlayer.Local))
                        if (GUILayout.Button("Build the target strip")) ImpactLabRig.Ensure();
                }
                else
                {
                    if (NetworkPlayer.Local) rig.Bind(NetworkPlayer.Local.Car);
                    var names = new string[ImpactLabRig.Targets.Length];
                    for (int i = 0; i < names.Length; i++) names[i] = $"{ImpactLabRig.Targets[i].name} ({ImpactLabRig.Targets[i].surface})";
                    target = GUILayout.SelectionGrid(target, names, 2);
                    glancing = GUILayout.Toolbar(glancing ? 1 : 0, new[] { "Square on", "Along it (scrape)" }) == 1;
                    using (new EditorGUILayout.HorizontalScope())
                        foreach (float speed in Speeds)
                            if (GUILayout.Button($"{speed:0} m/s", GUILayout.Height(28f))) rig.Fire(target, speed, glancing);
                    if (GUILayout.Button("Reset the targets")) rig.ResetTargets();

                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Last hit", EditorStyles.boldLabel);
                    if (rig.LastHitTime < 0f) EditorGUILayout.LabelField("(none yet)");
                    else
                    {
                        var e = rig.LastHit;
                        EditorGUILayout.LabelField($"{Time.time - rig.LastHitTime:0.0} s ago");
                        EditorGUILayout.HelpBox(ImpactLabRig.Describe(e), MessageType.None);
                    }
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Listen", EditorStyles.boldLabel);
            listenImpact = EditorGUILayout.Slider("Equivalent speed (m/s)", listenImpact, 1f, 30f);
            EditorGUILayout.LabelField($"Tier: {ImpactEvent.TierOf(listenImpact)}");
            if (GUILayout.Button("Car hit layers at this speed")) PlayLayers(listenImpact);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tap")) Play(SoundBank.Tap, 0.8f, 1f);
                if (GUILayout.Button("Light prop tap")) Play(SoundBank.Tap, 0.35f, 1.5f);
                if (GUILayout.Button("Bump")) Play(SoundBank.Bump, 1f, 1f);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clank")) Play(SoundBank.Clank, 0.5f, 1f);
                if (GUILayout.Button("Crunch")) Play(SoundBank.Crunch, 1f, 1f);
                if (GUILayout.Button("Glass")) Play(SoundBank.Glass, 0.6f, 1f);
            }
            EditorGUILayout.EndScrollView();
        }

        readonly (AudioClip, float)[] layers = new (AudioClip, float)[5];

        void PlayLayers(float impact)
        {
            int n = SoundBank.ImpactLayers(impact, layers);
            for (int i = 0; i < n; i++) Play(layers[i].Item1, layers[i].Item2, 1f);
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (!clip) return;
            if (!preview)
            {
                var go = new GameObject("ImpactLabPreview") { hideFlags = HideFlags.HideAndDontSave };
                preview = go.AddComponent<AudioSource>();
                preview.spatialBlend = 0f;
                preview.playOnAwake = false;
            }
            preview.pitch = pitch;
            preview.PlayOneShot(clip, volume);
        }
    }
}
