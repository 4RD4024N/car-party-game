using CarParty.Audio;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Audition engine and impact sounds without starting the game.</summary>
    public class EngineSoundLab : EditorWindow
    {
        EngineSound sound = EngineSound.Standard;
        float revs = 0.3f, load = 0.5f, revRange = 0.97f, volume = 0.5f;
        bool limiter, pull, turbo = true;
        Induction induction;
        int gears = 5;
        float shiftTime = 0.25f, topSpeed = 50f, acceleration = 9f;

        GameObject rig;
        EngineSynth synth;
        AudioSource oneShots;
        readonly Gearbox gearbox = new();
        float pullSpeed;
        double lastTime;
        readonly (AudioClip, float)[] layers = new (AudioClip, float)[5];

        [MenuItem("Car Party/Cars/Engine Sound Lab", priority = 21)]
        static void Open() => GetWindow<EngineSoundLab>("Engine Sound Lab");

        void OnEnable()
        {
            EditorApplication.update += Tick;
            lastTime = EditorApplication.timeSinceStartup;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Stop();
        }

        bool Playing => synth;

        void StartRig()
        {
            if (Playing) return;
            rig = new GameObject("EngineSoundLab") { hideFlags = HideFlags.HideAndDontSave };
            var source = rig.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            synth = rig.AddComponent<EngineSynth>();
            oneShots = rig.AddComponent<AudioSource>();
            oneShots.spatialBlend = 0f;
            oneShots.playOnAwake = false;
            ApplyVoice();
        }

        void Stop()
        {
            if (rig) DestroyImmediate(rig);
            rig = null;
            synth = null;
            oneShots = null;
        }

        void ApplyVoice()
        {
            if (synth) synth.SetVoice(sound, revRange / EngineSynth.For(sound).revRange);
        }

        void OnGUI()
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Playing ? "Durdur" : "Çal", GUILayout.Height(28))) { if (Playing) Stop(); else StartRig(); }
            }
            if (!Playing)
                EditorGUILayout.HelpBox("Ses gelmiyorsa Game penceresindeki 'Mute Audio' kapalı olsun.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            var picked = (EngineSound)EditorGUILayout.EnumPopup("Motor", sound);
            if (picked != sound) revRange = EngineSynth.For(picked).revRange;
            sound = picked;
            revRange = EditorGUILayout.Slider(new GUIContent("Devir aralığı", "Kırmızı çizginin ne kadarına çıkılır (motor tipinin ayarı; araç farkı oyunda bunun üstüne eklenir)"), revRange, EngineSynth.MinRevRange, EngineSynth.MaxRevRange);
            if (EditorGUI.EndChangeCheck()) ApplyVoice();
            induction = (Induction)EditorGUILayout.EnumPopup(new GUIContent("Motor parçası", "Garajdaki turbo ya da süperşarj; Stock: aşağıdaki Turbo kutusu"), induction);
            volume = EditorGUILayout.Slider("Ses", volume, 0f, 1f);
            EngineSynth.RecordingMix = EditorGUILayout.Slider(new GUIContent("Kayıt payı", "Gerçek motor kaydı (elektrikte kayıt yok)"), EngineSynth.RecordingMix, 0f, 1.5f);
            EngineSynth.SynthMix = EditorGUILayout.Slider(new GUIContent("Sentez payı", "Kaydın altındaki sentez"), EngineSynth.SynthMix, 0f, 1.5f);

            EditorGUILayout.Space();
            pull = EditorGUILayout.ToggleLeft("Vitesleri çek (gerçek şanzıman mantığıyla tam gaz hızlanma)", pull);
            if (pull)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    gears = EditorGUILayout.IntSlider("Vites sayısı", gears, 1, 7);
                    shiftTime = EditorGUILayout.Slider("Vites süresi (s)", shiftTime, 0.05f, 0.6f);
                    topSpeed = EditorGUILayout.Slider("Azami hız (m/s)", topSpeed, 15f, 90f);
                    acceleration = EditorGUILayout.Slider("İvme (m/s²)", acceleration, 2f, 20f);
                    if (GUILayout.Button("Baştan başlat")) ResetPull();
                    EditorGUILayout.LabelField($"Hız {pullSpeed * 3.6f:0} km/s   Vites {gearbox.Gear}   Devir {gearbox.Rpm:P0}" +
                                               (gearbox.Limiting ? "   KESİCİ" : gearbox.Shifting ? "   vites" : ""));
                }
                turbo = EditorGUILayout.ToggleLeft("Turbo", turbo);
            }
            else
            {
                revs = EditorGUILayout.Slider("Devir", revs, 0f, 1f);
                load = EditorGUILayout.Slider("Yük (gaz)", load, 0f, 1f);
                limiter = EditorGUILayout.ToggleLeft("Kesici", limiter);
                turbo = EditorGUILayout.ToggleLeft("Turbo", turbo);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Çarpışma", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Hafif (4 m/s)")) Impact(4f);
                if (GUILayout.Button("Sert (10 m/s)")) Impact(10f);
                if (GUILayout.Button("Ezilme (20 m/s)")) Impact(20f);
            }
        }

        void ResetPull()
        {
            pullSpeed = 0f;
            gearbox.Reset();
        }

        void Impact(float impact)
        {
            StartRig();
            int n = SoundBank.ImpactLayers(impact, layers);
            for (int i = 0; i < n; i++) oneShots.PlayOneShot(layers[i].Item1, layers[i].Item2);
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min((float)(now - lastTime), 0.1f);
            lastTime = now;
            if (!Playing) return;

            synth.SetTurbo(induction == Induction.Turbo ? TurboVoice.Open : TurboVoice.Generic);
            synth.Turbocharged = induction == Induction.Turbo || induction == Induction.Stock && turbo;
            synth.Supercharged = induction == Induction.Supercharger;
            if (pull)
            {
                gearbox.Configure(gears, shiftTime, topSpeed);
                float push = acceleration * gearbox.DriveFactor * (1f - 0.6f * Mathf.Clamp01(pullSpeed / (topSpeed * 1.2f)));
                pullSpeed = Mathf.Max(0f, pullSpeed + (push - 0.8f) * dt);
                gearbox.Step(pullSpeed, 1f, dt);
                synth.Limiter = gearbox.Limiting;
                synth.Drive(Mathf.InverseLerp(0.12f, 1f, gearbox.Rpm), gearbox.DriveFactor, volume);
                Repaint();
            }
            else
            {
                synth.Limiter = limiter;
                synth.Drive(revs, load, volume);
            }
        }
    }
}
