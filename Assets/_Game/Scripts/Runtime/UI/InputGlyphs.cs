using System;
using System.Collections.Generic;
using System.Text;
using CarParty.Controls;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.UI
{
    /// <summary>Key hints by input action: draws {Boost}-style placeholders as the device in use shows them. Pad glyphs are Kenney's CC0 Input Prompts.</summary>
    public static class InputGlyphs
    {
        public readonly struct Part
        {
            public readonly string Text;
            public readonly Texture2D Image;
            public readonly bool Separator;

            public Part(string text, Texture2D image, bool separator = false)
            {
                Text = text;
                Image = image;
                Separator = separator;
            }
        }

        readonly struct Binding
        {
            public readonly string[] Keys;
            public readonly string[] Pad;
            public readonly string[] Alias;
            /// <summary>How the keys read together instead of one by one (WASD), while they are the defaults.</summary>
            public readonly string KeysAs;
            /// <summary>The keys are these actions' keys, as bound now (Drive: the gas, brake and steering keys).</summary>
            public readonly string[] KeysFrom;

            public Binding(string[] keys, string[] pad, string keysAs = null, string[] alias = null, string[] keysFrom = null)
            {
                Keys = keys;
                Pad = pad;
                KeysAs = keysAs;
                Alias = alias;
                KeysFrom = keysFrom;
            }
        }

        static string[] K(params string[] paths) => paths;

        // car actions are only defaults here, the registered asset's bindings win
        // the others mirror keys read directly in CarInput, ChaseCamera, CombatRaceNet, ChaosDrone, GameManager, GameUI: change both together
        static readonly Dictionary<string, Binding> Actions = new()
        {
            ["Throttle"] = new(K("<Keyboard>/w", "<Keyboard>/s"), K("<Gamepad>/rightTrigger", "<Gamepad>/leftTrigger")),
            ["Steer"] = new(K("<Keyboard>/a", "<Keyboard>/d"), K("<Gamepad>/leftStick")),
            ["Handbrake"] = new(K("<Keyboard>/space"), K("<Gamepad>/buttonEast")),
            ["Boost"] = new(K("<Keyboard>/leftShift"), K("<Gamepad>/buttonSouth")),
            ["Ready"] = new(K("<Keyboard>/r"), K("<Gamepad>/buttonNorth")),
            ["Horn"] = new(K("<Keyboard>/h"), K("<Gamepad>/leftShoulder")),
            ["Headlights"] = new(K("<Keyboard>/n"), K("<Gamepad>/dpad/up")),
            ["LeftSignal"] = new(K("<Keyboard>/j"), K("<Gamepad>/dpad/left")),
            ["RightSignal"] = new(K("<Keyboard>/l"), K("<Gamepad>/dpad/right")),
            ["Hazards"] = new(K("<Keyboard>/k"), K("<Gamepad>/dpad/down")),
            ["Drive"] = new(K("<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d"), K("<Gamepad>/leftStick", "<Gamepad>/rightTrigger"), keysAs: "WASD",
                keysFrom: new[] { "Throttle", "Steer" }),
            ["Signals"] = new(null, null, alias: new[] { "LeftSignal", "RightSignal" }),
            ["Reset"] = new(K("<Keyboard>/backspace"), K("<Gamepad>/select")),
            ["Muffle"] = new(K("<Keyboard>/leftCtrl"), K("<Gamepad>/leftStickPress")),
            ["Camera"] = new(K("<Keyboard>/c"), K("<Gamepad>/rightStickPress")),
            ["Look"] = new(K("<Mouse>/delta"), K("<Gamepad>/rightStick")),
            ["LookBack"] = new(K("<Keyboard>/b"), K("<Gamepad>/rightShoulder")),
            ["Spectate"] = new(K("<Keyboard>/q", "<Keyboard>/e"), K("<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder"),
                keysFrom: new[] { "SpectatePrev", "SpectateNext" }),
            ["SpectatePrev"] = new(K("<Keyboard>/q"), K("<Gamepad>/leftShoulder")),
            ["SpectateNext"] = new(K("<Keyboard>/e"), K("<Gamepad>/rightShoulder")),
            ["Fire"] = new(K("<Keyboard>/f", "<Mouse>/leftButton"), K("<Gamepad>/buttonWest")),
            ["FireBack"] = new(K("<Keyboard>/g", "<Mouse>/rightButton"), K("<Gamepad>/leftShoulder")),
            ["SwapItem"] = new(K("<Keyboard>/q", "<Mouse>/middleButton"), K("<Gamepad>/buttonNorth")),
            ["Drop"] = new(K("<Keyboard>/f", "<Mouse>/leftButton"), K("<Gamepad>/buttonWest")),
            // a race drone's second drop (ChaosDrone.ReadFollowControls): FireBack's keys, the pad's Y
            ["DropAlt"] = new(K("<Keyboard>/g", "<Mouse>/rightButton"), K("<Gamepad>/buttonNorth")),
            ["DroneMove"] = new(K("<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d"), K("<Gamepad>/leftStick"), keysAs: "WASD"),
            ["DroneZoom"] = new(K("<Mouse>/scroll"), K("<Gamepad>/rightTrigger", "<Gamepad>/leftTrigger")),
            ["Menu"] = new(K("<Keyboard>/escape"), K("<Gamepad>/start")),
            ["Start"] = new(K("<Keyboard>/t"), K("<Gamepad>/buttonSouth")),
            ["Chat"] = new(K("<Keyboard>/enter"), null),
            ["Table"] = new(K("<Keyboard>/tab"), K("<Gamepad>/select")), // held (a tap of select is the reset)
            ["Emote"] = new(null, K("<Gamepad>/dpad/up"), keysAs: "1-4"), // the pad's: d-pad up held, the right stick picks
            ["Back"] = new(K("<Keyboard>/escape"), K("<Gamepad>/buttonEast")),
            ["Cancel"] = new(K("<Keyboard>/escape"), null),
            ["Confirm"] = new(K("<Keyboard>/enter"), K("<Gamepad>/buttonSouth")),
            // the ends of a bar of tabs, and a second row of choices under it (GameUI.Pad, GameUI.GarageEditor)
            ["TabPrev"] = new(K("<Keyboard>/q"), K("<Gamepad>/leftShoulder")),
            ["TabNext"] = new(K("<Keyboard>/e"), K("<Gamepad>/rightShoulder")),
            ["SubTabs"] = new(K("<Keyboard>/tab"), K("<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger")),
            ["Pick"] = new(K("<Keyboard>/leftArrow", "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/rightArrow"), K("<Gamepad>/dpad"), keysAs: "← ↑ ↓ →"),
            ["TurnCar"] = new(K("<Mouse>/rightButton"), K("<Gamepad>/rightStick")),
            ["PresetSave"] = new(K("<Keyboard>/x"), K("<Gamepad>/buttonWest")),
            ["Tabs"] = new(null, K("<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder")),
            ["Bet"] = new(K("<Keyboard>/v"), K("<Gamepad>/buttonSouth")),
            ["BetStake"] = new(K("<Keyboard>/x"), K("<Gamepad>/buttonEast")),
        };

        // short pad control names for plain text, by scheme
        static readonly Dictionary<string, string[]> PadNames = new()
        {
            //                       Xbox    PlayStation  Steam Deck
            ["buttonSouth"] = new[] { "A", "✕", "A" },
            ["buttonEast"] = new[] { "B", "○", "B" },
            ["buttonWest"] = new[] { "X", "□", "X" },
            ["buttonNorth"] = new[] { "Y", "△", "Y" },
            ["leftShoulder"] = new[] { "LB", "L1", "L1" },
            ["rightShoulder"] = new[] { "RB", "R1", "R1" },
            ["leftTrigger"] = new[] { "LT", "L2", "L2" },
            ["rightTrigger"] = new[] { "RT", "R2", "R2" },
            ["leftStick"] = new[] { "L", "L", "L" },
            ["rightStick"] = new[] { "R", "R", "R" },
            ["leftStickPress"] = new[] { "LS", "L3", "L3" },
            ["rightStickPress"] = new[] { "RS", "R3", "R3" },
            ["dpad"] = new[] { "✚", "✚", "✚" },
            ["dpadUp"] = new[] { "↑", "↑", "↑" },
            ["dpadDown"] = new[] { "↓", "↓", "↓" },
            ["dpadLeft"] = new[] { "←", "←", "←" },
            ["dpadRight"] = new[] { "→", "→", "→" },
            ["start"] = new[] { "☰", "OPTIONS", "☰" },
            ["select"] = new[] { "⧉", "CREATE", "⧉" },
        };

        static readonly Dictionary<string, string> KeyNames = new()
        {
            ["leftShift"] = "SHIFT", ["rightShift"] = "SHIFT", ["backspace"] = "BACKSPACE",
            ["escape"] = "ESC", ["enter"] = "ENTER", ["numpadEnter"] = "ENTER", ["tab"] = "TAB",
            ["leftAlt"] = "ALT", ["rightAlt"] = "ALT", ["leftCtrl"] = "CTRL", ["rightCtrl"] = "CTRL",
            ["upArrow"] = "↑", ["downArrow"] = "↓", ["leftArrow"] = "←", ["rightArrow"] = "→",
        };

        static readonly Dictionary<string, string> MouseGlyphs = new()
        {
            ["leftButton"] = "mouseLeft", ["rightButton"] = "mouseRight", ["delta"] = "mouseMove",
            ["position"] = "mouseMove", ["scroll"] = "mouseScroll",
        };

        static readonly Dictionary<string, Texture2D> textures = new();
        static InputActionAsset asset;
        static bool dirty;

        public static event Action Changed;

        public static InputScheme Scheme => InputDeviceWatcher.Current;

        public static void Register(InputActionAsset actions)
        {
            if (actions == asset) return;
            asset = actions;
            Changed?.Invoke();
        }

        public static bool Knows(string action) => !string.IsNullOrEmpty(action) && Actions.ContainsKey(action);

        public static List<Part> For(string action, List<Part> into = null)
        {
            into ??= new List<Part>();
            if (!Actions.TryGetValue(action, out var binding)) return into;
            if (binding.Alias != null)
            {
                for (int i = 0; i < binding.Alias.Length; i++)
                {
                    if (i > 0) into.Add(new Part("/", null, separator: true));
                    For(binding.Alias[i], into);
                }
                return into;
            }
            bool pad = Scheme != InputScheme.Keyboard;
            var paths = PathsFor(action, binding, pad);
            // nothing on the pad for it yet: its key rather than nothing
            if (pad && paths.Count == 0)
            {
                pad = false;
                paths = PathsFor(action, binding, false);
            }
            if (!pad && binding.KeysAs != null && !HasMouse(paths) && (binding.Keys == null || SameKeys(paths, binding.Keys)))
            {
                into.Add(new Part(binding.KeysAs, null));
                return into;
            }
            for (int i = 0; i < paths.Count; i++)
            {
                if (i > 0) into.Add(new Part("/", null, separator: true));
                into.Add(PartFor(paths[i]));
            }
            return into;
        }

        /// <summary>The action as plain text ("SHIFT", "A", "RB / LB"): for a text that cannot hold a picture.</summary>
        public static string Label(string action)
        {
            if (!Knows(action)) return null;
            var sb = new StringBuilder();
            foreach (var part in For(action))
            {
                if (part.Separator) sb.Append(part.Text);
                else if (!string.IsNullOrEmpty(part.Text)) sb.Append(part.Text);
            }
            return sb.ToString();
        }

        /// <summary>One binding path as plain text ("SPACE", "LB"; a pad's in the pad in use's names): the controls page.</summary>
        public static string PathLabel(string path, bool pad)
        {
            if (string.IsNullOrEmpty(path)) return "—";
            return PartFor(path).Text;
        }

        static bool SameKeys(List<string> paths, string[] defaults)
        {
            if (defaults == null || paths.Count != defaults.Length) return false;
            foreach (var d in defaults)
                if (!paths.Contains(d)) return false;
            return true;
        }

        static List<string> PathsFor(string action, Binding fallback, bool pad)
        {
            var list = new List<string>();
            if (!pad && fallback.KeysFrom != null)
            {
                foreach (var from in fallback.KeysFrom)
                    if (Actions.TryGetValue(from, out var part))
                        foreach (var path in PathsFor(from, part, false))
                            if (!list.Contains(path)) list.Add(path);
                if (list.Count > 0)
                {
                    list.Sort((a, b) => Rank(fallback.Keys, a).CompareTo(Rank(fallback.Keys, b)));
                    return list;
                }
            }
            var source = asset != null ? asset : KeyBindings.Asset;
            var inAsset = source != null ? source.FindAction(action, false) : null;
            if (inAsset != null)
            {
                foreach (var b in inAsset.bindings)
                {
                    if (b.isComposite || string.IsNullOrEmpty(b.effectivePath)) continue;
                    string groups = b.groups ?? string.Empty;
                    bool isPad = groups.Contains("Gamepad");
                    // The keyboard's main half (KeyboardLeft): one set of keys, not both.
                    bool isKeys = groups.Contains("KeyboardLeft") || (!isPad && !groups.Contains("KeyboardRight") && b.effectivePath.StartsWith("<Keyboard>"));
                    if (pad ? isPad : isKeys)
                        if (!list.Contains(b.effectivePath)) list.Add(b.effectivePath);
                }
                if (list.Count > 0)
                {
                    // In the order the defaults read (W before S, A before D), whatever order the asset keeps them in.
                    var order = pad ? fallback.Pad : fallback.Keys;
                    if (order != null)
                        list.Sort((a, b) => Rank(order, a).CompareTo(Rank(order, b)));
                    return list;
                }
            }
            var paths = pad ? fallback.Pad : fallback.Keys;
            if (paths != null) list.AddRange(paths);
            return list;
        }

        static int Rank(string[] order, string path)
        {
            int i = Array.IndexOf(order, path);
            return i < 0 ? int.MaxValue : i;
        }

        static bool HasMouse(List<string> paths)
        {
            foreach (var p in paths)
                if (p.StartsWith("<Mouse>")) return true;
            return false;
        }

        static Part PartFor(string path)
        {
            int slash = path.IndexOf('/');
            string device = slash > 0 ? path.Substring(0, slash) : path;
            string control = slash > 0 ? path.Substring(slash + 1) : string.Empty;
            if (device == "<Gamepad>")
            {
                string name = PadControl(control);
                var texture = Glyph(SetName(Scheme == InputScheme.Keyboard ? InputScheme.Xbox : Scheme), name);
                return new Part(PadName(name), texture);
            }
            if (device == "<Mouse>")
            {
                string glyph = MouseGlyphs.TryGetValue(control, out var g) ? g : null;
                return new Part(Loc.T(control == "leftButton" ? "key.mouse.left" : control == "rightButton" ? "key.mouse.right" : "key.mouse"),
                    glyph != null ? Glyph("mouse", glyph) : null);
            }
            return new Part(KeyName(path, control), null);
        }

        // "dpad/up" → dpadUp, "leftStick/x" → leftStick.
        static string PadControl(string control)
        {
            if (control.StartsWith("dpad/") && control.Length > 5)
                return "dpad" + char.ToUpperInvariant(control[5]) + control.Substring(6);
            int slash = control.IndexOf('/');
            return slash > 0 ? control.Substring(0, slash) : control;
        }

        static string PadName(string control)
        {
            if (!PadNames.TryGetValue(control, out var names)) return control.ToUpperInvariant();
            return Scheme switch
            {
                InputScheme.PlayStation => names[1],
                InputScheme.SteamDeck => names[2],
                _ => names[0],
            };
        }

        // The key's name on this keyboard's layout (Z on an AZERTY's W), in capitals.
        static string KeyName(string path, string control)
        {
            if (control == "space") return Loc.T("key.space");
            if (KeyNames.TryGetValue(control, out var known)) return known;
            string shown = null;
            try
            {
                var key = InputSystem.FindControl(path);
                shown = key != null ? key.displayName : null;
            }
            catch (Exception)
            {
                // a path this keyboard does not have: its own name below
            }
            if (string.IsNullOrEmpty(shown)) shown = control;
            return shown.ToUpperInvariant();
        }

        static string SetName(InputScheme scheme) => scheme switch
        {
            InputScheme.PlayStation => "playstation",
            InputScheme.SteamDeck => "steamdeck",
            _ => "xbox",
        };

        static Texture2D Glyph(string set, string control)
        {
            string key = set + "/" + control;
            if (textures.TryGetValue(key, out var texture)) return texture;
            texture = Resources.Load<Texture2D>("Glyphs/" + key);
            textures[key] = texture; // a missing one stays null: its name is drawn as a key cap instead
            return texture;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            asset = null;
            dirty = false;
            textures.Clear();
            InputSystem.onActionChange -= OnActionChange;
            InputSystem.onAfterUpdate -= Flush;
        }

        // After the device watcher (BeforeSceneLoad) and Loc's reset (SubsystemRegistration).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            InputDeviceWatcher.Changed += MarkDirty;
            InputSystem.onActionChange += OnActionChange;
            InputSystem.onAfterUpdate += Flush;
            KeyBindings.Changed += MarkDirty;
            Loc.ActionText = Label;
        }

        static void OnActionChange(object target, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged) MarkDirty();
        }

        static void MarkDirty() => dirty = true;

        // Once per input update at most, whatever changed how many times.
        static void Flush()
        {
            if (!dirty) return;
            dirty = false;
            Changed?.Invoke();
        }
    }
}
