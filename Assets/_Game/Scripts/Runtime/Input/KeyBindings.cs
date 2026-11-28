using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CarParty.Controls
{
    /// <summary>
    /// Every rebindable control of this machine in one place: the car's input actions (Resources/Input/CarControls,
    /// one copy shared by the local car and the key hints) plus a "Game" map built here for the keys the game used to
    /// read straight off the keyboard (reset, muffle, camera, weapons, the match table, the host's start). The player's
    /// changes are binding overrides, kept as JSON in PlayerPrefs with the rest of the settings and put back at start-up.
    /// <para>
    /// The settings page rebinds one binding at a time (<see cref="Rebind"/>): the next key (or pad button) pressed
    /// takes the binding, Esc cancels. A key already used by another rebindable action is swapped with it, so no two
    /// actions end up on one key.
    /// </para>
    /// </summary>
    public static class KeyBindings
    {
        const string PrefsKey = "carparty.bindings";
        public const string GameMap = "Game";

        static InputActionAsset asset;
        static InputActionRebindingExtensions.RebindingOperation operation;
        static int rebindEndedFrame = -10;

        /// <summary>Raised after a binding changed (rebound, reset): hints and the settings page redraw.</summary>
        public static event Action Changed;

        /// <summary>One line of the controls page: an action (or one part of a composite: "positive", "negative").</summary>
        public readonly struct Entry
        {
            public readonly string Action;
            public readonly string Part;
            public readonly string NameKey;

            public Entry(string action, string part, string nameKey)
            {
                Action = action;
                Part = part;
                NameKey = nameKey;
            }
        }

        /// <summary>The controls page's list, in the order it shows them.</summary>
        public static readonly Entry[] Entries =
        {
            new("Throttle", "positive", "controls.action.gas"),
            new("Throttle", "negative", "controls.action.brake"),
            new("Steer", "negative", "controls.action.left"),
            new("Steer", "positive", "controls.action.right"),
            new("Handbrake", null, "controls.action.handbrake"),
            new("Boost", null, "controls.action.boost"),
            new("Reset", null, "controls.action.reset"),
            new("Horn", null, "controls.action.horn"),
            new("Headlights", null, "controls.action.headlights"),
            new("LeftSignal", null, "controls.action.leftsignal"),
            new("RightSignal", null, "controls.action.rightsignal"),
            new("Hazards", null, "controls.action.hazards"),
            new("Muffle", null, "controls.action.muffle"),
            new("Fire", null, "controls.action.fire"),
            new("FireBack", null, "controls.action.fireback"),
            new("SwapItem", null, "controls.action.swapitem"),
            new("Camera", null, "controls.action.camera"),
            new("LookBack", null, "controls.action.lookback"),
            new("SpectatePrev", null, "controls.action.spectateprev"),
            new("SpectateNext", null, "controls.action.spectatenext"),
            new("Table", null, "controls.action.table"),
            new("Ready", null, "controls.action.ready"),
            new("Start", null, "controls.action.start"),
        };

        // Never taken by a rebinding: the menus' own keys (Esc cancels the rebinding), the chat, the emotes and votes.
        static readonly string[] Reserved =
        {
            "<Keyboard>/escape", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/anyKey",
            "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4",
            "<Keyboard>/leftMeta", "<Keyboard>/rightMeta", "<Keyboard>/contextMenu", "<Keyboard>/printScreen",
            "<Gamepad>/start",
        };

        /// <summary>The shared actions, overrides applied and enabled (null only if the car's asset is missing).</summary>
        public static InputActionAsset Asset
        {
            get
            {
                Ensure();
                return asset;
            }
        }

        /// <summary>A rebinding is waiting for its key (or just ended: that key press is not the menus').</summary>
        public static bool Busy => operation != null || Time.frameCount - rebindEndedFrame <= 1;

        public static InputAction Find(string action) => Asset != null ? asset.FindAction(action, false) : null;

        /// <summary>The action was pressed this frame (any device bound to it).</summary>
        public static bool WasPressed(string action)
        {
            var a = Find(action);
            return a != null && a.WasPressedThisFrame();
        }

        /// <summary>The action is held now.</summary>
        public static bool IsPressed(string action)
        {
            var a = Find(action);
            return a != null && a.IsPressed();
        }

        /// <summary>
        /// How far a composite's <paramref name="part"/> ("positive" / "negative") is pushed now, 0..1, over every device
        /// bound to it (W and the right trigger for the gas): what the action's own axis value cannot tell apart.
        /// </summary>
        public static float PartValue(InputAction action, string part)
        {
            if (action == null) return 0f;
            float value = 0f;
            var controls = action.controls;
            var bindings = action.bindings;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i] is not AxisControl axis) continue;
                int index = action.GetBindingIndexForControl(controls[i]);
                if (index < 0 || !bindings[index].isPartOfComposite) continue;
                if (!string.Equals(bindings[index].name, part, StringComparison.OrdinalIgnoreCase)) continue;
                value = Mathf.Max(value, axis.ReadValue());
            }
            return Mathf.Clamp01(value);
        }

        // ================= The controls page =================

        /// <summary>The binding an entry rebinds on the keyboard or the pad (-1: none, e.g. the pad's stick steering).</summary>
        public static int BindingIndex(Entry entry, bool pad)
        {
            var action = Find(entry.Action);
            if (action == null) return -1;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                if (b.isComposite) continue;
                if (entry.Part == null ? b.isPartOfComposite : !b.isPartOfComposite || !string.Equals(b.name, entry.Part, StringComparison.OrdinalIgnoreCase))
                    continue;
                string groups = b.groups ?? string.Empty;
                string path = b.path ?? string.Empty;
                if (pad)
                {
                    if (path.StartsWith("<Gamepad>")) return i;
                }
                // The keyboard's main set: the right-hand one (arrows, right Ctrl) stays as it is.
                else if (path.StartsWith("<Keyboard>") && (groups.Contains("KeyboardLeft") || !groups.Contains("KeyboardRight"))) return i;
            }
            return -1;
        }

        /// <summary>An entry's binding as the player reads it ("SPACE", "LB"), or null when it has none on that device.</summary>
        public static string Display(Entry entry, bool pad)
        {
            int index = BindingIndex(entry, pad);
            if (index < 0) return null;
            var binding = Find(entry.Action).bindings[index];
            return UI.InputGlyphs.PathLabel(binding.effectivePath, pad);
        }

        public static bool IsRebinding => operation != null;

        /// <summary>
        /// Waits for the next key (pad button with <paramref name="pad"/>) and binds it to the entry; Esc cancels.
        /// <paramref name="done"/> is called either way.
        /// </summary>
        public static void Rebind(Entry entry, bool pad, Action done)
        {
            Cancel();
            var action = Find(entry.Action);
            int index = BindingIndex(entry, pad);
            if (action == null || index < 0)
            {
                done?.Invoke();
                return;
            }
            string before = action.bindings[index].effectivePath;
            asset.Disable(); // an enabled action cannot be rebound
            var op = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath(pad ? "<Gamepad>" : "<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithMatchingEventsBeingSuppressed()
                .OnMatchWaitForAnother(0.05f)
                .WithTimeout(10f); // a pad has no Esc: left alone, it gives up
            foreach (var path in Reserved) op.WithControlsExcluding(path);
            operation = op;
            op.OnComplete(o =>
            {
                string now = action.bindings[index].effectivePath;
                if (!pad) SwapClash(action, index, now, before);
                Finish(o);
                Save();
                done?.Invoke();
            });
            op.OnCancel(o =>
            {
                Finish(o);
                done?.Invoke();
            });
            op.Start();
        }

        /// <summary>Stops a rebinding waiting for its key (the page closed).</summary>
        public static void Cancel()
        {
            operation?.Cancel();
        }

        /// <summary>Every binding back to the game's own.</summary>
        public static void ResetAll()
        {
            Cancel();
            if (Asset == null) return;
            asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Some binding differs from the game's own.</summary>
        public static bool AnyChanged
        {
            get
            {
                if (Asset == null) return false;
                foreach (var b in asset)
                foreach (var binding in b.bindings)
                    if (!string.IsNullOrEmpty(binding.overridePath))
                        return true;
                return false;
            }
        }

        static void Finish(InputActionRebindingExtensions.RebindingOperation o)
        {
            if (operation == o) operation = null;
            o.Dispose();
            rebindEndedFrame = Time.frameCount;
            if (asset) asset.Enable();
            Changed?.Invoke();
        }

        // Another entry already on the new key gets the rebound one's old key: no two actions on one key.
        static void SwapClash(InputAction rebound, int reboundIndex, string path, string previous)
        {
            if (string.IsNullOrEmpty(path) || path == previous) return;
            foreach (var entry in Entries)
            {
                var other = Find(entry.Action);
                int index = BindingIndex(entry, false);
                if (other == null || index < 0 || (other == rebound && index == reboundIndex)) continue;
                if (!string.Equals(other.bindings[index].effectivePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                other.ApplyBindingOverride(index, previous);
            }
        }

        static void Save()
        {
            if (!asset) return;
            try
            {
                PlayerPrefs.SetString(PrefsKey, asset.SaveBindingOverridesAsJson());
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[KeyBindings] could not save the bindings: {e.Message}");
            }
        }

        static void Load()
        {
            string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                asset.LoadBindingOverridesFromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[KeyBindings] saved bindings unreadable, using the defaults: {e.Message}");
                asset.RemoveAllBindingOverrides();
            }
        }

        // ================= Set-up =================

        static void Ensure()
        {
            if (asset) return;
            var source = Resources.Load<InputActionAsset>("Input/CarControls");
            if (!source)
            {
                Debug.LogWarning("[KeyBindings] Resources/Input/CarControls missing: the keys cannot be rebound.");
                return;
            }
            asset = UnityEngine.Object.Instantiate(source);
            asset.name = "CarControls (bindings)";

            // The keys the game reads itself. Keyboard and mouse bindings go in the keyboard's main group (the key hints
            // read it); pad buttons only where the pad has no special use for the button (see PadInput, ChaseCamera).
            var game = asset.AddActionMap(GameMap);
            Button(game, "Reset", "<Keyboard>/backspace");
            Button(game, "Muffle", "<Keyboard>/leftCtrl", "<Gamepad>/leftStickPress");
            Button(game, "Fire", "<Keyboard>/f", "<Gamepad>/buttonWest", "<Mouse>/leftButton");
            Button(game, "FireBack", "<Keyboard>/g", "<Gamepad>/leftShoulder", "<Mouse>/rightButton");
            // Shares Q with SpectatePrev: one is read while driving, the other only while watching.
            Button(game, "SwapItem", "<Keyboard>/q", "<Gamepad>/buttonNorth", "<Mouse>/middleButton");
            Button(game, "Camera", "<Keyboard>/c");
            Button(game, "LookBack", "<Keyboard>/b");
            Button(game, "SpectatePrev", "<Keyboard>/q");
            Button(game, "SpectateNext", "<Keyboard>/e");
            Button(game, "Table", "<Keyboard>/tab");
            Button(game, "Start", "<Keyboard>/t");

            Load();
            asset.Enable();
        }

        static void Button(InputActionMap map, string name, string key, string pad = null, string mouse = null)
        {
            var action = map.AddAction(name, InputActionType.Button);
            action.AddBinding(key, groups: "KeyboardLeft");
            if (mouse != null) action.AddBinding(mouse, groups: "KeyboardLeft");
            if (pad != null) action.AddBinding(pad, groups: "Gamepad");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            operation = null;
            rebindEndedFrame = -10;
            asset = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Startup() => Ensure();
    }
}
