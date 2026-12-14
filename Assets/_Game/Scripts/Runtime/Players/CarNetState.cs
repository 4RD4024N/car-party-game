using CarParty.Cars;
using Unity.Netcode;

namespace CarParty.Players
{
    /// <summary>
    /// What a driven car's owner sends many times a second: controls, boost, scrape, wheels and engine. On its own beside
    /// <see cref="NetworkPlayer"/> because a change of one network variable also sends a byte for every other variable of its
    /// behaviour: put only what changes while driving here, and what changes now and then there.
    /// </summary>
    public class CarNetState : NetworkBehaviour
    {
        public const byte BoostSteps = 20;

        public readonly NetworkVariable<CarInputState> Input = new(writePerm: NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<byte> BoostLevel = new(BoostSteps, writePerm: NetworkVariableWritePermission.Owner);
        /// <summary>Impact.CarScrape.Packed</summary>
        public readonly NetworkVariable<byte> Scrape = new(writePerm: NetworkVariableWritePermission.Owner);
        /// <summary>Throttle, steering and handbrake as the owner's car applies them, sent only while they differ from <see cref="Input"/>
        /// (EMP-swapped steering, mirrored steering, controls locked): proxies carry the car on by them (CarNetworkTransform).</summary>
        public readonly NetworkVariable<bool> AppliedDiffers = new(writePerm: NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<CarInputState> Applied = new(writePerm: NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<CarDrivetrainState> Drivetrain = new(writePerm: NetworkVariableWritePermission.Owner);

        /// <summary>Owner: sets a value, sent only if it is another.</summary>
        public static void Set<T>(NetworkVariable<T> variable, T value) where T : unmanaged, System.IEquatable<T>
        {
            if (!value.Equals(variable.Value)) variable.Value = value;
        }
    }
}
