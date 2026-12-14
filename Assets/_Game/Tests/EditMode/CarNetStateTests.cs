using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Players;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>How much a driving car sends, and that nothing is lost on the way.</summary>
    public class CarNetStateTests
    {
        static object Boxed(CarDrivetrainState state) => state;

        static CarDrivetrainState With(params (string field, object value)[] values)
        {
            object state = Boxed(new CarDrivetrainState());
            foreach (var (field, value) in values) typeof(CarDrivetrainState).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, value);
            return (CarDrivetrainState)state;
        }

        static CarDrivetrainState.Tire Tire(short speed, byte grounded, byte load = 0, byte slide = 0, byte slip = 0, byte rub = 0)
        {
            object tire = new CarDrivetrainState.Tire();
            void Set(string name, object value) => typeof(CarDrivetrainState.Tire).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(tire, value);
            Set("speed", speed);
            Set("grounded", grounded);
            Set("load", load);
            Set("slide", slide);
            Set("slip", slip);
            Set("rub", rub);
            return (CarDrivetrainState.Tire)tire;
        }

        static int Sent(CarDrivetrainState state)
        {
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteNetworkSerializable(state);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out CarDrivetrainState copy);
            Assert.IsTrue(state.Equals(copy), "arrives as it was sent");
            Assert.AreEqual(writer.Length, reader.Position, "read to the end");
            return writer.Length;
        }

        [Test]
        public void TheDrivetrain_ArrivesWhole_AndOnlyWhatIsThereIsSent()
        {
            var rolling = Tire(2500, 1, load: 50);
            int cruising = Sent(With(("rpm", (ushort)6000), ("load", (byte)120), ("drive", (byte)255), ("gear", (sbyte)4),
                ("fl", rolling), ("fr", rolling), ("rl", rolling), ("rr", rolling)));
            Assert.LessOrEqual(cruising, 19);

            var sliding = Tire(-900, 1, 60, 200, 40, 33);
            int everything = Sent(With(("rpm", (ushort)9000), ("load", (byte)255), ("drive", (byte)255), ("gear", (sbyte)-1), ("limiting", (byte)1),
                ("preload", (byte)10), ("kick", (byte)20), ("tail", (sbyte)-30), ("fl", sliding), ("fr", sliding), ("rl", sliding), ("rr", sliding)));
            Assert.LessOrEqual(everything, 34);

            // one wheel in the air, one sliding
            Sent(With(("rpm", (ushort)3000), ("gear", (sbyte)2), ("fl", Tire(1200, 0)), ("fr", sliding), ("rl", rolling), ("rr", rolling)));
        }

        [Test]
        public void TheCar_KeepsWhatChangesWhileDriving_ApartFromTheRest()
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            Assert.AreEqual(1, car.GetComponents<CarNetState>().Length, "the prefab has it, a machine does not add its own");
            Assert.IsTrue(car.GetComponent<NetworkPlayer>());
            int often = typeof(CarNetState).GetFields().Count(f => typeof(NetworkVariableBase).IsAssignableFrom(f.FieldType));
            Assert.LessOrEqual(often, 8, "each costs a byte in every change of another: what changes now and then belongs on NetworkPlayer");
        }
    }
}
