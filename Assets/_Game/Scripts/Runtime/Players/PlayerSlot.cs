using CarParty.Cars;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Players
{
    /// <summary>A joined local player: identity, input device and their car.</summary>
    public class PlayerSlot
    {
        public int Index { get; }
        public string Name { get; }
        public Color Color { get; }
        public string ControlScheme { get; }
        public InputDevice Device { get; }
        public PlayerInput Input { get; }
        public CarController Car { get; }
        public int Score { get; set; }

        public PlayerSlot(int index, string name, Color color, string controlScheme,
            InputDevice device, PlayerInput input, CarController car)
        {
            Index = index;
            Name = name;
            Color = color;
            ControlScheme = controlScheme;
            Device = device;
            Input = input;
            Car = car;
        }
    }
}
