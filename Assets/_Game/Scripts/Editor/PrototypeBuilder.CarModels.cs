using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string CarKitPath = Root + "/Art/CarKit";
        const string CarLibraryPath = CarKitPath + "/CarModelLibrary.asset";
        const string RealCarsPath = Root + "/Art/RealCars";
        const float MaxBodyLength = 3.8f;
        const float MaxBodyWidth = 2.0f; // collider is 1.8 wide
        // wheel bottom at rest: anchor 0.45 - centre drop 0.29 (SimCarProfile.wheelCenterBelowAnchor) - radius 0.35
        const float WheelRestBottom = -0.19f;
        // from WheelSetup and SimCarProfile
        const float AnchorHeight = 0.45f;
        const float WheelCenterBelowAnchor = 0.29f;
        const float MaxRealCarLength = 6f;
        // shared car hull (CreateCarObject): a slab between these heights, inset from the body
        const float HullBottom = 0.3f, HullTop = 1.0f, HullInset = 0.1f;

        static readonly (string file, string name)[] CarModels =
        {
            ("sedan", "Sedan"), ("sedan-sports", "Spor Sedan"), ("hatchback-sports", "Hatchback"), ("race", "Formula"),
            ("race-future", "Fütüristik"), ("suv", "SUV"), ("truck", "Kamyonet"), ("van", "Van"),
            // own realistic models take new slots after the others, so saved choices stay
            ("fiat-126p-mavi", "Serçe Mavi"),
            // only the night hunt hands it out
            ("creature", "Yaratık"),
            ("dodge-charger-1969", "Charger"),
            ("mercedes-w124", "Mercedes W124"),
            ("lada-niva", "Niva"),
            ("lamborghini-countach", "Countach"),
            ("lancia-delta-integrale", "Delta Integrale"),
            ("mitsubishi-l300", "L300"),
            ("porsche-911", "911"),
            ("s13-coupe", "S13"),
            ("porsche-992", "992"),
            ("golf-mk5", "Mk5"),
            ("rally-sedan", "Poyraz"),
            ("saloon-80s", "Beyzade"),
            ("s1-quattro", "Karayel"),
            ("yaris", "Misket"),
            ("coupe-g22", "Kunduz"),
            ("muscle-s197", "Doru"),
            ("rally-hatch", "Lodos"),
            ("rally-wedge", "Samyeli"),
            ("roadster-90s", "Meltem"),
            ("patrol-sedan", "Devriye"),
            ("interceptor", "Atmaca"),
            ("pony-60s", "Yağız"),
            ("coupe-fd", "Eşekarısı"),
            ("coupe-r34", "Şimşek"),
            ("coupe-a80", "Pars"),
            ("pickup-p703", "Tufan"),
            ("pickup-an120", "Yörük"),
            ("pickup-w470", "Kervan"),
            ("pickup-c10", "Bozkır"),
            ("coupe-v10", "Engerek"),
            ("hyper-v12", "Küheylan"),
            ("gt-v8", "Lord"),
            ("muscle-70", "Korsan"),
            ("muscle-66", "Kabadayı"),
            ("hatch-80s", "Afacan"),
        };

        // modern lamps (light guides and projectors in the model); every other car has halogen bulbs
        static readonly HashSet<string> LedModels = new() { "sedan", "sedan-sports", "hatchback-sports", "race", "race-future", "suv", "truck", "van", "porsche-992", "coupe-g22", "muscle-s197", "interceptor", "pickup-p703", "pickup-an120", "hyper-v12", "gt-v8" };

        static List<(string file, string name)> AllCarModels()
        {
            var all = CarModels.ToList();
            if (!AssetDatabase.IsValidFolder(RealCarsPath)) return all;
            foreach (string folder in AssetDatabase.GetSubFolders(RealCarsPath).OrderBy(f => f, System.StringComparer.Ordinal))
            {
                string file = System.IO.Path.GetFileName(folder);
                if (all.Any(m => m.file == file) || !AssetImporter.GetAtPath($"{folder}/{file}.fbx")) continue;
                all.Add((file, DisplayNameOf(file)));
            }
            return all;
        }

        static string DisplayNameOf(string file) => string.Join(" ", file.Split('-', '_')
            .Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

        static bool CarLibraryOutOfDate()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) return false;
            var held = Enumerable.Range(0, library.Count).Select(i => library[i].model).ToList();
            if (held.Any(m => !m)) return true;
            if (CarPartsOutOfDate(library)) return true;
            var names = held.Select(m => m.name).ToHashSet();
            return AllCarModels().Any(m => !names.Contains(m.file)
                && AssetImporter.GetAtPath($"{RealCarsPath}/{m.file}/{m.file}.fbx"));
        }

        static readonly HashSet<string> ModeOnlyModels = new() { "creature", "patrol-sedan", "interceptor" };

        class ForeignCar
        {
            public string[] wheels;
            public string paint;
            public (string lamp, string node, string material)[] lamps;
        }

        // no entries now: every realistic car follows the spec
        // lamp side (_L/_R) is added by position; no rear indicator blinks in the tail lamp (CarLights)
        static readonly Dictionary<string, ForeignCar> ForeignCars = new();

        static CarTuning TuningFor(string file) => file switch
        {
            "sedan" => new CarTuning
            {
                summary = "Dengeli, önden çekişli; her işi görür.",
                launchPull = 0.67f, driveGrip = 1.48f, topSpeedScale = 1.05f, dragScale = 1.38f,
                boostScale = 0.84f, zeroToHundred = 5.05f, topSpeedKmh = 164f, skidpadKmh = 91.3f,
                powerScale = 1.32f, gripScale = 1.07f,
                frontDriveShare = 1f,
                gearCount = 5, shiftTime = 0.39f,
                antiRollScale = 1f, bodyRollPerG = 2.5f, bodyPitchPerG = 1.2f,
                engineSound = EngineSound.Standard,
                engineRecording = "buzzy",
                wheelspin = 2.5f, turnHelp = 0.7f, turnRate = 0.94f, steerQuickness = 0.9f, suspensionScale = 0.95f,
                suspensionBounce = 0.9f, brakeScale = 0.86f, liftBrake = 0.9f, tyreSlack = 1.1f,
            },
            "sedan-sports" => new CarTuning
            {
                summary = "Güçlü, arkadan itişli; gaza basınca kuyruk kayar.",
                launchPull = 0.74f, driveGrip = 1.31f, dragScale = 1.37f, boostScale = 0.73f,
                zeroToHundred = 4.69f, topSpeedKmh = 167f, skidpadKmh = 91.8f,
                powerScale = 1.34f, gripScale = 0.92f, steerScale = 1.05f, suspensionScale = 1.2f,
                centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.07f, handbrakeScale = 1.1f,
                downforceScale = 1.5f, gearCount = 6, shiftTime = 0.32f,
                antiRollScale = 1.3f, bodyRollPerG = 1.5f, bodyPitchPerG = 0.8f,
                engineSound = EngineSound.Sport, idlePitch = 0.85f, maxPitch = 2.6f, engineVolume = 1.05f,
                engineRecording = "sport",
                wheelspin = 2f, turnHelp = 0.88f, throttleSlide = 1.7f, throttleSoftness = 0.18f, rearTyres = 1.08f, turnRate = 1f, steerQuickness = 1.05f,
                suspensionBounce = 1.05f, brakeScale = 1f, liftBrake = 1.2f, tyreSlack = 0.95f,
            },
            "hatchback-sports" => new CarTuning
            {
                summary = "Hafif ve çevik, önden çekişli; keskin döner.",
                launchPull = 0.78f, driveGrip = 1.52f, dragScale = 1.25f, zeroToHundred = 4.96f,
                topSpeedKmh = 166f, skidpadKmh = 92.1f,
                gripScale = 0.98f,
                massScale = 0.88f, powerScale = 1.22f, steerScale = 1.15f, suspensionScale = 1.2f,
                frontDriveShare = 1f, topSpeedScale = 1.06f, boostScale = 0.98f, handbrakeScale = 1.2f,
                gearCount = 5, shiftTime = 0.35f,
                antiRollScale = 1.1f, bodyRollPerG = 2.2f, bodyPitchPerG = 1f,
                engineSound = EngineSound.Buzzy, idlePitch = 0.95f, maxPitch = 2.7f, engineVolume = 0.95f,
                engineRecording = "hatchback-sports",
                wheelspin = 3f, turnHelp = 0.95f, turnRate = 1.18f, steerQuickness = 1.35f,
                suspensionBounce = 1f, brakeScale = 0.98f, liftBrake = 1.1f, tyreSlack = 0.95f,
            },
            "race" => new CarTuning
            {
                summary = "Yere yapışık ve en hızlısı; ama hafif, çarpınca uçar.",
                launchPull = 0.8f, driveGrip = 1.41f, dragScale = 1.06f, boostScale = 0.52f,
                zeroToHundred = 4.45f, topSpeedKmh = 173f, skidpadKmh = 96.7f,
                massScale = 0.82f, powerScale = 1.08f, gripScale = 1.02f, steerScale = 1.1f,
                suspensionScale = 1.6f, centerOfMassOffset = -0.08f, frontDriveShare = 0f, topSpeedScale = 1.11f,
                handbrakeScale = 0.8f, downforceScale = 2.5f, gearCount = 6, shiftTime = 0.22f,
                antiRollScale = 2.5f, bodyRollPerG = 0.3f, bodyPitchPerG = 0.2f,
                engineSound = EngineSound.V10, idlePitch = 0.9f, maxPitch = 3f, engineVolume = 1.05f,
                engineRecording = "race", engineDepth = 0.65f,
                wheelspin = 2.6f, turnHelp = 1.05f, steerQuickness = 1.6f, throttleSlide = 3f, throttleSoftness = 0.14f, rearTyres = 1.05f, turnRate = 1f,
                suspensionBounce = 1.3f, brakeScale = 1.1f, liftBrake = 1.8f, tyreSlack = 0.95f,
            },
            "race-future" => new CarTuning
            {
                summary = "Elektrikli: anında tork ve en güçlü boost.",
                driveGrip = 1.15f, launchPull = 0.57f, dragScale = 1.34f, zeroToHundred = 4.35f, topSpeedKmh = 163f, skidpadKmh = 96.6f,
                massScale = 0.92f, powerScale = 1.27f, gripScale = 0.91f, steerScale = 1.05f,
                suspensionScale = 1.25f, centerOfMassOffset = -0.05f, frontDriveShare = 0.5f, topSpeedScale = 1.05f,
                boostScale = 0.47f, downforceScale = 2.5f, gearCount = 1, shiftTime = 0f,
                antiRollScale = 1.5f, bodyRollPerG = 1f, bodyPitchPerG = 0.6f,
                engineSound = EngineSound.Electric, idlePitch = 0.6f, maxPitch = 2.4f, engineVolume = 0.9f,
                turnHelp = 1.25f, throttleSlide = 0.2f, rearTyres = 1.09f, turnRate = 1f, steerQuickness = 1.3f,
                suspensionBounce = 1.2f, brakeScale = 1.05f, liftBrake = 2.8f, tyreSlack = 0.85f,
            },
            "suv" => new CarTuning
            {
                summary = "Ağır ve güçlü V8; iter, zor itilir. Yumuşak, yatar.",
                launchPull = 0.62f, driveGrip = 1.07f, dragScale = 1.83f, zeroToHundred = 5.25f,
                topSpeedKmh = 159f, skidpadKmh = 85.8f,
                massScale = 1.34f, powerScale = 1.72f, gripScale = 0.94f, steerScale = 0.92f,
                suspensionScale = 0.72f, centerOfMassOffset = 0.08f, frontDriveShare = 0.45f, topSpeedScale = 1.03f,
                boostScale = 1.57f, handbrakeScale = 0.9f, downforceScale = 0.5f, gearCount = 5, shiftTime = 0.42f,
                antiRollScale = 0.6f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.V8, idlePitch = 0.65f, maxPitch = 1.9f, engineVolume = 1.15f,
                engineRecording = "suv",
                turnHelp = 0.8f, turnRate = 0.87f, steerQuickness = 0.7f,
                suspensionBounce = 0.7f, brakeScale = 0.7f, liftBrake = 1.2f, tyreSlack = 1.12f,
            },
            "truck" => new CarTuning
            {
                summary = "Arkadan itişli dizel kamyonet; ağır, drift sever.",
                launchPull = 0.59f, driveGrip = 1.18f, dragScale = 1.99f, zeroToHundred = 5.29f,
                topSpeedKmh = 155f, skidpadKmh = 85.6f,
                massScale = 1.45f, powerScale = 1.86f, gripScale = 0.93f, steerScale = 0.9f,
                suspensionScale = 0.7f, centerOfMassOffset = 0.08f, frontDriveShare = 0f, topSpeedScale = 1.01f,
                boostScale = 0.87f, handbrakeScale = 1.3f, downforceScale = 0.5f, gearCount = 4, shiftTime = 0.43f,
                antiRollScale = 0.6f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.7f, maxPitch = 1.8f, engineVolume = 0.95f,
                engineRecording = "truck",
                wheelspin = 1.6f, turnHelp = 0.88f, turnRate = 0.87f, steerQuickness = 0.68f, throttleSlide = 1.2f, throttleSoftness = 0.25f, rearTyres = 1.1f,
                suspensionBounce = 0.7f, brakeScale = 0.65f, liftBrake = 1.6f, tyreSlack = 1.08f,
            },
            "fiat-126p-mavi" => new CarTuning
            {
                summary = "Mavi Serçe: minicik, arkadan motorlu; hafif ve çevik. İtilince uçar.",
                launchPull = 0.9f, driveGrip = 1.4f, dragScale = 1.19f, zeroToHundred = 4.57f,
                topSpeedKmh = 162f, skidpadKmh = 97.4f,
                massScale = 0.79f, powerScale = 1.12f, gripScale = 0.97f, steerScale = 1.15f,
                suspensionScale = 0.8f, centerOfMassOffset = 0.03f, frontDriveShare = 0f, topSpeedScale = 1.04f,
                boostScale = 0.88f, handbrakeScale = 1.25f, downforceScale = 0.4f, gearCount = 4, shiftTime = 0.41f,
                antiRollScale = 0.7f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Buzzy, idlePitch = 1.1f, maxPitch = 2.4f, engineVolume = 0.9f,
                engineRecording = "fiat-126p-mavi",
                wheelspin = 1.6f, turnHelp = 1.12f, turnRate = 1.08f, steerQuickness = 1.25f, throttleSoftness = 0.14f, rearTyres = 1.16f, throttleSlide = 0.6f,
                suspensionBounce = 0.65f, brakeScale = 0.76f, liftBrake = 1.2f, tyreSlack = 1f,
            },
            "creature" => new CarTuning
            {
                summary = "Gece Avı'nın yaratığı: ağır, hızlı kalkışlı, homurdanan bir avcı.",
                massScale = 1.45f, powerScale = 1.35f, gripScale = 1f, steerScale = 1f,
                suspensionScale = 0.85f, centerOfMassOffset = 0.06f, frontDriveShare = 0.4f, topSpeedScale = 1f,
                boostScale = 1.05f, handbrakeScale = 1.1f, downforceScale = 0.6f, gearCount = 4, shiftTime = 0.8f,
                antiRollScale = 0.8f, bodyRollPerG = 3f, bodyPitchPerG = 1.6f,
                engineSound = EngineSound.V8, idlePitch = 0.55f, maxPitch = 1.7f, engineVolume = 1.2f,
                engineRecording = "v8",
            },
            "lamborghini-countach" => new CarTuning
            {
                summary = "Ortadan motorlu V12, arkadan itişli; çok hızlı ve yere yapışık, ama gazda kuyruk kayar.",
                launchPull = 1.05f, driveGrip = 1.31f, dragScale = 1.34f, zeroToHundred = 4.71f,
                topSpeedKmh = 170f, skidpadKmh = 89.5f,
                massScale = 1.05f, powerScale = 1.37f, gripScale = 0.94f, steerScale = 0.95f,
                suspensionScale = 1.5f, centerOfMassOffset = -0.06f, frontDriveShare = 0f, topSpeedScale = 1.09f,
                boostScale = 0.68f, handbrakeScale = 1.15f, downforceScale = 2f, gearCount = 5, shiftTime = 0.33f,
                antiRollScale = 1.8f, bodyRollPerG = 1f, bodyPitchPerG = 0.7f,
                engineSound = EngineSound.V10, idlePitch = 0.8f, maxPitch = 2.7f, engineVolume = 1.1f,
                engineRecording = "v10",
                wheelspin = 2.8f, turnHelp = 0.82f, throttleSlide = 2.4f, throttleSoftness = 0.22f, rearTyres = 1.07f, turnRate = 0.95f, steerQuickness = 1f,
                suspensionBounce = 1.2f, brakeScale = 1f, liftBrake = 1.7f, tyreSlack = 0.8f,
            },
            "lancia-delta-integrale" => new CarTuning
            {
                summary = "Dört çeker ralli hatchback; hafif, yapışkan ve çevik. Virajda burnunu hemen kıvırır.",
                launchPull = 0.68f, dragScale = 1.37f, zeroToHundred = 4.83f, topSpeedKmh = 163f, skidpadKmh = 96.4f,
                massScale = 0.92f, powerScale = 1.29f, gripScale = 1.02f, steerScale = 1.05f,
                suspensionScale = 1f, centerOfMassOffset = 0f, frontDriveShare = 0.45f, topSpeedScale = 1.05f,
                boostScale = 1.14f, handbrakeScale = 1.15f, downforceScale = 0.8f, gearCount = 5, shiftTime = 0.35f,
                antiRollScale = 1f, bodyRollPerG = 2.2f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Standard, turbo = true, turboVoice = TurboVoice.BigSingle, idlePitch = 0.75f, maxPitch = 2.3f, engineVolume = 1f,
                engineRecording = "standard",
                turnHelp = 1.1f, turnRate = 1.12f, steerQuickness = 1.3f, throttleSlide = 0.6f,
                suspensionBounce = 0.9f, brakeScale = 0.98f, liftBrake = 1.1f, tyreSlack = 1.05f,
            },
            "dodge-charger-1969" => new CarTuning
            {
                summary = "Muscle car: büyük V8, arkadan itişli. Düzlükte canavar, virajda yüzer; gaza basınca lastik yakar.",
                launchPull = 0.95f, driveGrip = 1.24f, dragScale = 1.66f, zeroToHundred = 4.47f,
                topSpeedKmh = 170f, skidpadKmh = 82.7f,
                massScale = 1.25f, powerScale = 1.68f, gripScale = 0.88f, steerScale = 0.88f,
                suspensionScale = 0.75f, centerOfMassOffset = 0.04f, frontDriveShare = 0f, topSpeedScale = 1.09f,
                boostScale = 0.54f, handbrakeScale = 1.3f, downforceScale = 0.5f, gearCount = 3, shiftTime = 0.42f,
                antiRollScale = 0.75f, bodyRollPerG = 4f, bodyPitchPerG = 2.2f, freeBodyLean = true,
                engineSound = EngineSound.V8, idlePitch = 0.5f, maxPitch = 1.8f, engineVolume = 1.25f,
                engineRecording = "dodge-charger-1969",
                engineDepth = 0.78f,
                wheelspin = 3.6f, turnHelp = 0.78f, turnRate = 0.95f, steerQuickness = 0.72f, throttleSlide = 3f, throttleSoftness = 0.2f, rearTyres = 1.11f,
                suspensionBounce = 0.65f, brakeScale = 0.68f, liftBrake = 1.5f, tyreSlack = 1f,
            },
            "mercedes-w124" => new CarTuning
            {
                summary = "Sağlam Alman sedanı: arkadan itişli, ağır ve oturaklı. İtilince kıpırdamaz.",
                launchPull = 0.71f, driveGrip = 1.17f, dragScale = 1.61f, zeroToHundred = 4.77f,
                topSpeedKmh = 162f, skidpadKmh = 91.2f,
                massScale = 1.15f, powerScale = 1.51f, gripScale = 1f, steerScale = 0.95f,
                suspensionScale = 0.85f, centerOfMassOffset = 0f, frontDriveShare = 0f, topSpeedScale = 1.04f,
                boostScale = 0.75f, handbrakeScale = 1.05f, downforceScale = 1f, gearCount = 4, shiftTime = 0.4f,
                antiRollScale = 1f, bodyRollPerG = 2.8f, bodyPitchPerG = 1.4f,
                engineSound = EngineSound.Sport, idlePitch = 0.7f, maxPitch = 2.1f, engineVolume = 1f,
                engineRecording = "mercedes-w124",
                wheelspin = 1.7f, turnHelp = 0.98f, steerQuickness = 0.74f, throttleSlide = 1.4f, throttleSoftness = 0.22f, rearTyres = 1.07f, turnRate = 0.94f,
                suspensionBounce = 0.85f, brakeScale = 0.85f, liftBrake = 0.8f, tyreSlack = 1.1f,
            },
            "lada-niva" => new CarTuning
            {
                summary = "Küçük dört çeker arazi aracı: güçsüz ama inatçı; yumuşak, yüksek ve kolay yatar.",
                launchPull = 0.62f, dragScale = 1.53f, zeroToHundred = 5f, topSpeedKmh = 158f, skidpadKmh = 87.7f,
                massScale = 1.1f, powerScale = 1.45f, gripScale = 1.01f, steerScale = 1f,
                suspensionScale = 0.75f, centerOfMassOffset = 0.02f, frontDriveShare = 0.5f, topSpeedScale = 1.02f,
                boostScale = 1.33f, handbrakeScale = 1f, downforceScale = 0.4f, gearCount = 4, shiftTime = 0.42f,
                antiRollScale = 1.05f, bodyRollPerG = 2.8f, bodyPitchPerG = 1.6f,
                engineSound = EngineSound.Standard, idlePitch = 0.7f, maxPitch = 2f, engineVolume = 1f,
                engineRecording = "lada-niva",
                turnHelp = 0.82f, turnRate = 0.92f, steerQuickness = 0.7f,
                suspensionBounce = 0.55f, brakeScale = 0.7f, liftBrake = 1.4f, tyreSlack = 1.2f,
            },
            "mitsubishi-l300" => new CarTuning
            {
                summary = "Yüksek tavanlı minibüs: ağır, dizel, arkadan itişli. Yavaş döner, virajda yatar, itilmez.",
                launchPull = 0.65f, driveGrip = 1.29f, dragScale = 2.04f, zeroToHundred = 5.44f,
                topSpeedKmh = 150f, skidpadKmh = 84f,
                massScale = 1.48f, powerScale = 1.89f, gripScale = 0.9f, steerScale = 0.85f,
                suspensionScale = 0.74f, centerOfMassOffset = 0.1f, frontDriveShare = 0f, topSpeedScale = 0.98f,
                boostScale = 0.84f, handbrakeScale = 1f, downforceScale = 0.3f, gearCount = 5, shiftTime = 0.44f,
                antiRollScale = 0.6f, bodyRollPerG = 5.5f, bodyPitchPerG = 2.4f,
                engineSound = EngineSound.Diesel, idlePitch = 0.7f, maxPitch = 1.8f, engineVolume = 1f,
                engineRecording = "diesel",
                turnHelp = 0.85f, turnRate = 0.84f, steerQuickness = 0.64f, rearTyres = 1.07f,
                suspensionBounce = 0.75f, brakeScale = 0.64f, liftBrake = 1.5f, tyreSlack = 1.1f,
            },
            "porsche-911" => new CarTuning
            {
                summary = "Arkadan motorlu boksör altılı, arkadan itişli; hafif ve çevik, kalkışta yapışır. Virajda gaz kesilince kuyruk döner.",
                launchPull = 0.75f, driveGrip = 1.42f, dragScale = 1.25f, zeroToHundred = 4.83f,
                topSpeedKmh = 166f, skidpadKmh = 93.5f,
                massScale = 0.95f, powerScale = 1.22f, gripScale = 1.03f, steerScale = 1.12f,
                suspensionScale = 1.15f, centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.06f,
                boostScale = 0.85f, handbrakeScale = 1.15f, downforceScale = 0.9f, gearCount = 5, shiftTime = 0.34f,
                antiRollScale = 1.2f, bodyRollPerG = 1.8f, bodyPitchPerG = 1.3f,
                engineSound = EngineSound.Sport, idlePitch = 0.8f, maxPitch = 2.2f, engineVolume = 1.05f,
                engineRecording = "porsche-911",
                wheelspin = 1.3f, turnHelp = 0.78f, turnRate = 1.1f, steerQuickness = 1.35f, throttleSlide = 0.5f, throttleSoftness = 0.12f,
                suspensionBounce = 0.95f, brakeScale = 1.05f, liftBrake = 1.6f, tyreSlack = 0.95f,
            },
            "s13-coupe" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Hafif, önden motorlu, arkadan itişli kupe; kuyruğu kolay kopar, kaymada dengeli kalır.",
                launchPull = 0.74f, driveGrip = 1.31f, dragScale = 1.3f,
                massScale = 0.93f, powerScale = 1.22f, gripScale = 0.94f, steerScale = 1.12f,
                suspensionScale = 1.15f, centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.04f,
                boostScale = 0.88f, handbrakeScale = 1.2f, downforceScale = 1f, gearCount = 5, shiftTime = 0.34f,
                antiRollScale = 1.2f, bodyRollPerG = 1.9f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.SmallSingle, idlePitch = 0.85f, maxPitch = 2.4f, engineVolume = 1f,
                engineRecording = "hatchback-sports",
                wheelspin = 2f, turnHelp = 0.9f, turnRate = 1.07f, steerQuickness = 1.25f,
                throttleSlide = 1.5f, throttleSoftness = 0.15f, rearTyres = 1.05f,
                suspensionBounce = 1f, brakeScale = 0.95f, liftBrake = 1.1f, tyreSlack = 1f,
            },
            "porsche-992" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Arkadan motorlu, turbo boksör altılı, arkadan itişli; geniş, oturaklı ve çekişi güçlü. Eski boksörden ağır ama daha sakin.",
                launchPull = 0.78f, driveGrip = 1.46f, dragScale = 1.28f,
                massScale = 1.04f, powerScale = 1.40f, gripScale = 1.05f, steerScale = 1.08f,
                suspensionScale = 1.2f, centerOfMassOffset = -0.04f, frontDriveShare = 0f, topSpeedScale = 1.08f,
                boostScale = 0.85f, handbrakeScale = 1.1f, downforceScale = 1.05f, gearCount = 6, shiftTime = 0.24f,
                antiRollScale = 1.25f, bodyRollPerG = 1.5f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.TwinModern, idlePitch = 0.8f, maxPitch = 2.1f, engineVolume = 1.05f,
                engineRecording = "porsche-911",
                wheelspin = 1.2f, turnHelp = 0.92f, turnRate = 1.04f, steerQuickness = 1.2f, throttleSlide = 0.45f, throttleSoftness = 0.14f,
                suspensionBounce = 1.1f, brakeScale = 1.1f, liftBrake = 1f, tyreSlack = 0.92f,
            },
            "golf-mk5" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Turbo motorlu, önden çekişli beş kapılı; burnu virajın içine iner, çıkışta ön tekerler çeker.",
                launchPull = 0.74f, driveGrip = 1.54f, dragScale = 1.32f,
                massScale = 0.98f, powerScale = 1.30f, gripScale = 1.02f, steerScale = 1.1f,
                suspensionScale = 1.15f, centerOfMassOffset = -0.01f, frontDriveShare = 1f, topSpeedScale = 1.06f,
                boostScale = 0.92f, handbrakeScale = 1.2f, gearCount = 6, shiftTime = 0.26f,
                antiRollScale = 1.15f, bodyRollPerG = 2.1f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Standard, turbo = true, turboVoice = TurboVoice.SmallModern, idlePitch = 0.85f, maxPitch = 2.4f, engineVolume = 1f,
                engineRecording = "hatchback-sports",
                wheelspin = 2.4f, turnHelp = 0.85f, turnRate = 1.08f, steerQuickness = 1.15f,
                suspensionBounce = 1.1f, brakeScale = 1f, liftBrake = 0.9f, tyreSlack = 0.95f,
            },
            "rally-sedan" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Dört çeker, turbo boksör dörtlülü ralli sedanı; kalkışta yapışır, gevşek zeminde de çeker, gazla virajdan çıkar.",
                launchPull = 0.74f, driveGrip = 1.43f, dragScale = 1.38f,
                massScale = 1.02f, powerScale = 1.38f, gripScale = 1.03f, steerScale = 1.06f,
                suspensionScale = 1.1f, centerOfMassOffset = -0.03f, frontDriveShare = 0.42f, topSpeedScale = 1.05f,
                boostScale = 1.05f, handbrakeScale = 1.15f, downforceScale = 1.05f, gearCount = 6, shiftTime = 0.3f,
                antiRollScale = 1.15f, bodyRollPerG = 2f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.Rally, idlePitch = 0.75f, maxPitch = 2.2f, engineVolume = 1.05f,
                engineRecording = "standard",
                turnHelp = 1f, turnRate = 1.06f, steerQuickness = 1.2f, throttleSlide = 0.65f, throttleSoftness = 0.1f,
                suspensionBounce = 0.95f, brakeScale = 1f, liftBrake = 1.2f, tyreSlack = 1.1f,
            },
            "saloon-80s" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Arkadan itişli, dengeli seksenler sedanı; büyük kardeşinden hafif ve çevik, gazla kuyruğu usulca açar.",
                launchPull = 0.7f, driveGrip = 1.17f, dragScale = 1.45f,
                massScale = 1f, powerScale = 1.33f, gripScale = 1.01f, steerScale = 1.04f,
                suspensionScale = 0.92f, centerOfMassOffset = -0.01f, frontDriveShare = 0f, topSpeedScale = 1.04f,
                boostScale = 0.85f, handbrakeScale = 1.15f, downforceScale = 0.95f, gearCount = 5, shiftTime = 0.34f,
                antiRollScale = 1f, bodyRollPerG = 2.7f, bodyPitchPerG = 1.4f,
                engineSound = EngineSound.Sport, idlePitch = 0.75f, maxPitch = 2.2f, engineVolume = 1f,
                engineRecording = "mercedes-w124",
                wheelspin = 1.9f, turnHelp = 0.97f, turnRate = 1.02f, steerQuickness = 0.95f, throttleSlide = 1.6f, throttleSoftness = 0.2f, rearTyres = 1.05f,
                suspensionBounce = 0.8f, brakeScale = 0.84f, liftBrake = 1f, tyreSlack = 1.08f,
            },
            "s1-quattro" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Kısa dingilli, dört çeker ralli canavarı; turbo geç dolar, sonra koparır. Kanatları hızlandıkça yere bastırır.",
                launchPull = 0.78f, driveGrip = 1.46f, dragScale = 1.42f,
                massScale = 0.92f, powerScale = 1.40f, gripScale = 1.02f, steerScale = 1.1f,
                suspensionScale = 1.05f, centerOfMassOffset = -0.02f, frontDriveShare = 0.5f, topSpeedScale = 1.04f,
                boostScale = 1.05f, handbrakeScale = 1.2f, downforceScale = 1.25f, gearCount = 6, shiftTime = 0.28f,
                antiRollScale = 1.1f, bodyRollPerG = 2.3f, bodyPitchPerG = 1.4f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.BigSingle, idlePitch = 0.8f, maxPitch = 2.4f, engineVolume = 1.05f,
                engineRecording = "sport",
                turnHelp = 0.95f, turnRate = 1.14f, steerQuickness = 1.3f, throttleSlide = 0.7f, throttleSoftness = 0.1f,
                suspensionBounce = 0.8f, brakeScale = 0.98f, liftBrake = 1.5f, tyreSlack = 1.15f,
            },
            "yaris" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Önden çekişli küçük şehir arabası; motoru mütevazı, kendisi tüy gibi. Dar virajda herkesten önce döner.",
                launchPull = 0.72f, driveGrip = 1.51f, dragScale = 1.36f,
                massScale = 0.86f, powerScale = 1.20f, gripScale = 1.02f, steerScale = 1.14f,
                suspensionScale = 0.9f, centerOfMassOffset = 0f, frontDriveShare = 1f, topSpeedScale = 1f,
                boostScale = 1.05f, handbrakeScale = 1.25f, gearCount = 5, shiftTime = 0.3f,
                antiRollScale = 1f, bodyRollPerG = 2.6f, bodyPitchPerG = 1.3f,
                engineSound = EngineSound.Standard, idlePitch = 0.95f, maxPitch = 2.5f, engineVolume = 0.95f,
                engineRecording = "hatchback-sports",
                wheelspin = 1.9f, turnHelp = 1.07f, turnRate = 1.2f, steerQuickness = 1.4f,
                suspensionBounce = 0.85f, brakeScale = 0.9f, liftBrake = 0.8f, tyreSlack = 1f,
            },
            "coupe-g22" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Önden motorlu, arkadan itişli modern kupe; oturaklı ve dengeli, gazı abartınca kuyruğunu gösterir.",
                launchPull = 0.73f, driveGrip = 1.33f, dragScale = 1.36f,
                massScale = 1.06f, powerScale = 1.34f, gripScale = 1.0f, steerScale = 1.07f,
                suspensionScale = 1.25f, centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.06f,
                boostScale = 0.85f, handbrakeScale = 1.1f, downforceScale = 1.2f, gearCount = 6, shiftTime = 0.26f,
                antiRollScale = 1.3f, bodyRollPerG = 1.7f, bodyPitchPerG = 0.9f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.SmallSingle, idlePitch = 0.8f, maxPitch = 2.3f, engineVolume = 1f,
                engineRecording = "sport",
                wheelspin = 1.9f, turnHelp = 0.98f, turnRate = 1f, steerQuickness = 1.05f, throttleSlide = 1.4f, throttleSoftness = 0.15f, rearTyres = 1.07f,
                suspensionBounce = 1.15f, brakeScale = 1.05f, liftBrake = 0.9f, tyreSlack = 0.88f,
            },
            "coupe-fd" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Alçak, hafif, döner pistonlu ve çift turbolu kupe; arkadan itişli. Devir çevirmeyi sever, virajda dengeli ve çeviktir.",
                launchPull = 0.76f, driveGrip = 1.38f, dragScale = 1.28f,
                massScale = 0.95f, powerScale = 1.34f, gripScale = 1.02f, steerScale = 1.14f,
                suspensionScale = 1.15f, centerOfMassOffset = -0.04f, frontDriveShare = 0f, topSpeedScale = 1.07f,
                boostScale = 0.88f, handbrakeScale = 1.2f, downforceScale = 1f, gearCount = 5, shiftTime = 0.3f,
                antiRollScale = 1.2f, bodyRollPerG = 1.7f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.SmallSingle, idlePitch = 0.85f, maxPitch = 2.6f, engineVolume = 1f,
                engineRecording = "hatchback-sports",
                wheelspin = 1.7f, turnHelp = 0.88f, turnRate = 1.08f, steerQuickness = 1.35f, throttleSlide = 1.2f, throttleSoftness = 0.15f, rearTyres = 1.05f,
                suspensionBounce = 1.05f, brakeScale = 1f, liftBrake = 0.7f, tyreSlack = 0.9f,
            },
            "coupe-r34" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Çift turbolu sıra altılı, arkaya ağırlık veren dört çeker kupe. Kalkışta yere yapışır, hızlı virajda oturaklıdır; ağırlığını frende hissettirir.",
                launchPull = 0.76f, driveGrip = 1.43f, dragScale = 1.36f,
                massScale = 1.06f, powerScale = 1.40f, gripScale = 1.04f, steerScale = 1.06f,
                suspensionScale = 1.25f, centerOfMassOffset = -0.03f, frontDriveShare = 0.38f, topSpeedScale = 1.07f,
                boostScale = 0.92f, handbrakeScale = 1.12f, downforceScale = 1.2f, gearCount = 6, shiftTime = 0.3f,
                antiRollScale = 1.28f, bodyRollPerG = 1.7f, bodyPitchPerG = 1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.Generic, idlePitch = 0.78f, maxPitch = 2.3f, engineVolume = 1.05f,
                engineRecording = "sport",
                wheelspin = 1.2f, turnHelp = 1.02f, turnRate = 0.98f, steerQuickness = 1f, throttleSlide = 0.8f, throttleSoftness = 0.12f, rearTyres = 1.03f,
                suspensionBounce = 1.15f, brakeScale = 1.02f, liftBrake = 1.1f, tyreSlack = 0.95f,
            },
            "coupe-a80" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Uzun kaputlu, çift turbolu sıra altılı kupe; arkadan itişli. Düzlükte çok güçlü, virajda ağırbaşlı; gaza erken basınca kuyruğu gelir.",
                launchPull = 0.75f, driveGrip = 1.33f, dragScale = 1.32f,
                massScale = 1.05f, powerScale = 1.38f, gripScale = 0.99f, steerScale = 1.04f,
                suspensionScale = 1.12f, centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.08f,
                boostScale = 0.85f, handbrakeScale = 1.15f, downforceScale = 1.25f, gearCount = 6, shiftTime = 0.32f,
                antiRollScale = 1.2f, bodyRollPerG = 1.9f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.BigSingle, idlePitch = 0.78f, maxPitch = 2.25f, engineVolume = 1.05f,
                engineRecording = "sport",
                wheelspin = 2.1f, turnHelp = 0.88f, turnRate = 0.96f, steerQuickness = 0.9f, throttleSlide = 1.6f, throttleSoftness = 0.15f, rearTyres = 1.07f,
                suspensionBounce = 1f, brakeScale = 0.98f, liftBrake = 1.1f, tyreSlack = 1f,
            },
            "pickup-p703" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Geniş çamurluklu, çift turbolu arazi kamyoneti; dört çeker, ağır ama atak. Uzun yaylıdır, virajda yatar.",
                launchPull = 0.64f, driveGrip = 1.10f, dragScale = 1.88f,
                massScale = 1.42f, powerScale = 1.84f, gripScale = 0.94f, steerScale = 0.92f,
                suspensionScale = 0.66f, centerOfMassOffset = 0.08f, frontDriveShare = 0.38f, topSpeedScale = 1.03f,
                boostScale = 1.2f, handbrakeScale = 1.1f, downforceScale = 0.5f, gearCount = 6, shiftTime = 0.32f,
                antiRollScale = 0.65f, bodyRollPerG = 4.2f, bodyPitchPerG = 2.2f,
                engineSound = EngineSound.V8, turbo = true, turboVoice = TurboVoice.Generic, idlePitch = 0.72f, maxPitch = 2.0f, engineVolume = 1.1f,
                engineRecording = "suv",
                turnHelp = 0.85f, turnRate = 0.88f, steerQuickness = 0.7f, throttleSlide = 0.4f,
                suspensionBounce = 0.68f, brakeScale = 0.71f, liftBrake = 1.1f, tyreSlack = 1.12f,
            },
            "pickup-an120" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Dizel, dört çeker iş kamyoneti; gücün çoğu arkaya gider. Ağırdır, zor itilir, gaza basınca kuyruğunu hafifçe salar.",
                launchPull = 0.60f, driveGrip = 1.14f, dragScale = 1.92f,
                massScale = 1.40f, powerScale = 1.80f, gripScale = 0.935f, steerScale = 0.91f,
                suspensionScale = 0.72f, centerOfMassOffset = 0.08f, frontDriveShare = 0.37f, topSpeedScale = 1.02f,
                boostScale = 1.1f, handbrakeScale = 1.15f, downforceScale = 0.5f, gearCount = 5, shiftTime = 0.42f,
                antiRollScale = 0.6f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.75f, maxPitch = 1.85f, engineVolume = 0.95f,
                engineRecording = "diesel",
                wheelspin = 1.4f, turnHelp = 0.83f, turnRate = 0.86f, steerQuickness = 0.66f, throttleSlide = 1.2f, throttleSoftness = 0.25f, rearTyres = 1.06f,
                suspensionBounce = 0.7f, brakeScale = 0.66f, liftBrake = 1.5f, tyreSlack = 1.12f,
            },
            "pickup-w470" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Yolcu arabası gibi yumuşak hatlı, dört çeker dizel kamyonet; ağır ve dengeli, zor itilir.",
                launchPull = 0.60f, driveGrip = 1.10f, dragScale = 1.92f,
                massScale = 1.42f, powerScale = 1.82f, gripScale = 0.94f, steerScale = 0.91f,
                suspensionScale = 0.7f, centerOfMassOffset = 0.08f, frontDriveShare = 0.4f, topSpeedScale = 1.02f,
                boostScale = 1.2f, handbrakeScale = 1.05f, downforceScale = 0.5f, gearCount = 6, shiftTime = 0.40f,
                antiRollScale = 0.6f, bodyRollPerG = 4.3f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.7f, maxPitch = 1.8f, engineVolume = 0.95f,
                engineRecording = "truck",
                turnHelp = 0.83f, turnRate = 0.86f, steerQuickness = 0.68f,
                suspensionBounce = 0.85f, brakeScale = 0.68f, liftBrake = 1.3f, tyreSlack = 1.1f,
            },
            "pickup-c10" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Yetmişlerin krom burunlu, düz yanlı, kısa kasalı V8 kamyoneti; arkadan itişli. Kasası boş ve hafiftir: gaza basınca kuyruğu hemen gelir, virajda yatar.",
                launchPull = 0.74f, driveGrip = 1.2f, dragScale = 1.85f,
                massScale = 1.24f, powerScale = 1.66f, gripScale = 0.9f, steerScale = 0.9f,
                suspensionScale = 0.68f, centerOfMassOffset = 0.05f, frontDriveShare = 0f, topSpeedScale = 1.03f,
                boostScale = 0.8f, handbrakeScale = 1.25f, downforceScale = 0.5f, gearCount = 4, shiftTime = 0.42f,
                antiRollScale = 0.65f, bodyRollPerG = 4.4f, bodyPitchPerG = 2.3f,
                engineSound = EngineSound.V8, idlePitch = 0.52f, maxPitch = 1.85f, engineVolume = 1.15f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 2.7f, turnHelp = 0.88f, turnRate = 0.88f, steerQuickness = 0.68f, throttleSlide = 2.3f, throttleSoftness = 0.2f, rearTyres = 1.1f,
                suspensionBounce = 0.6f, brakeScale = 0.66f, liftBrake = 1.4f, tyreSlack = 1f,
            },
            "pony-60s" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Altmışların kısa bagajlı, uzun kaputlu V8 kupesi; arkadan itişli. Viraja istekli girer, gaza erken basınca arkası gelir.",
                launchPull = 0.88f, driveGrip = 1.25f, dragScale = 1.6f,
                massScale = 1.08f, powerScale = 1.5f, gripScale = 0.91f, steerScale = 0.93f,
                suspensionScale = 0.85f, centerOfMassOffset = 0.02f, frontDriveShare = 0f, topSpeedScale = 1.07f,
                boostScale = 0.62f, handbrakeScale = 1.28f, downforceScale = 0.6f, gearCount = 4, shiftTime = 0.38f,
                antiRollScale = 0.85f, bodyRollPerG = 3.4f, bodyPitchPerG = 1.9f, freeBodyLean = true,
                engineSound = EngineSound.V8, idlePitch = 0.55f, maxPitch = 1.95f, engineVolume = 1.2f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 3.1f, turnHelp = 0.84f, turnRate = 1f, steerQuickness = 0.8f, throttleSlide = 2.6f, throttleSoftness = 0.19f, rearTyres = 1.13f,
                suspensionBounce = 0.68f, brakeScale = 0.72f, liftBrake = 1.4f, tyreSlack = 1f,
            },
            "muscle-s197" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Uzun burunlu, V8'li Amerikan kupesi; arkadan itişli. Düz yolda basar gider, virajda gaza erken basanı savurur.",
                launchPull = 0.84f, driveGrip = 1.28f, dragScale = 1.48f,
                massScale = 1.12f, powerScale = 1.50f, gripScale = 0.96f, steerScale = 0.98f,
                suspensionScale = 1.02f, centerOfMassOffset = 0f, frontDriveShare = 0f, topSpeedScale = 1.08f,
                boostScale = 0.68f, handbrakeScale = 1.2f, downforceScale = 0.9f, gearCount = 6, shiftTime = 0.32f,
                antiRollScale = 1.05f, bodyRollPerG = 2.6f, bodyPitchPerG = 1.5f,
                engineSound = EngineSound.V8, idlePitch = 0.6f, maxPitch = 2.0f, engineVolume = 1.15f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 2.7f, turnHelp = 0.87f, turnRate = 0.97f, steerQuickness = 0.85f, throttleSlide = 2.1f, throttleSoftness = 0.18f, rearTyres = 1.08f,
                suspensionBounce = 0.9f, brakeScale = 0.95f, liftBrake = 1.3f, tyreSlack = 1f,
            },
            "rally-wedge" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Ortadan motorlu, arkadan itişli, kısacık ralli kaması; altı silindiri devir ister. Yerinde döner gibi girer viraja, affetmez.",
                launchPull = 0.84f, driveGrip = 1.40f, dragScale = 1.32f,
                massScale = 0.90f, powerScale = 1.28f, gripScale = 0.99f, steerScale = 1.14f,
                suspensionScale = 1.2f, centerOfMassOffset = -0.05f, frontDriveShare = 0f, topSpeedScale = 1.05f,
                boostScale = 0.85f, handbrakeScale = 1.25f, downforceScale = 1.2f, gearCount = 5, shiftTime = 0.32f,
                antiRollScale = 1.3f, bodyRollPerG = 1.7f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Sport, idlePitch = 0.85f, maxPitch = 2.6f, engineVolume = 1.1f,
                engineRecording = "sport",
                wheelspin = 1.9f, turnHelp = 0.8f, turnRate = 1.2f, steerQuickness = 1.55f, throttleSlide = 1.5f, throttleSoftness = 0.16f, rearTyres = 1.05f,
                suspensionBounce = 1f, brakeScale = 1f, liftBrake = 1.6f, tyreSlack = 0.95f,
            },
            "roadster-90s" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Üstü açık, tüy gibi hafif, arkadan itişli iki kişilik. Düz yolda geride kalır, virajda dengesiyle arayı kapatır.",
                launchPull = 0.72f, driveGrip = 1.30f, dragScale = 1.34f,
                massScale = 0.86f, powerScale = 1.14f, gripScale = 0.98f, steerScale = 1.13f,
                suspensionScale = 1f, centerOfMassOffset = -0.04f, frontDriveShare = 0f, topSpeedScale = 1.0f,
                boostScale = 0.9f, handbrakeScale = 1.2f, downforceScale = 1f, gearCount = 5, shiftTime = 0.28f,
                antiRollScale = 1.1f, bodyRollPerG = 2.3f, bodyPitchPerG = 1.2f,
                engineSound = EngineSound.Sport, idlePitch = 0.9f, maxPitch = 2.5f, engineVolume = 0.95f,
                engineRecording = "hatchback-sports",
                wheelspin = 1.6f, turnHelp = 0.97f, turnRate = 1.15f, steerQuickness = 1.4f, throttleSlide = 1.35f, throttleSoftness = 0.14f, rearTyres = 1.05f,
                suspensionBounce = 0.85f, brakeScale = 0.95f, liftBrake = 1.1f, tyreSlack = 1f,
            },
            "patrol-sedan" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Uzun, ağır, V8'li ve arkadan itişli devriye sedanı. Yumuşak yaylanır, düzlükte bırakmaz, itişte kaya gibi durur.",
                launchPull = 0.74f, driveGrip = 1.21f, dragScale = 1.55f,
                massScale = 1.24f, powerScale = 1.62f, gripScale = 0.97f, steerScale = 0.94f,
                suspensionScale = 0.8f, centerOfMassOffset = 0.01f, frontDriveShare = 0f, topSpeedScale = 1.05f,
                boostScale = 0.76f, handbrakeScale = 1.15f, downforceScale = 0.9f, gearCount = 4, shiftTime = 0.38f,
                antiRollScale = 0.9f, bodyRollPerG = 3.3f, bodyPitchPerG = 1.7f,
                engineSound = EngineSound.V8, idlePitch = 0.62f, maxPitch = 1.9f, engineVolume = 1.05f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 2.0f, turnHelp = 0.95f, turnRate = 0.92f, steerQuickness = 0.74f, throttleSlide = 1.6f, throttleSoftness = 0.2f, rearTyres = 1.08f,
                suspensionBounce = 0.7f, brakeScale = 0.78f, liftBrake = 1.1f, tyreSlack = 1.12f,
            },
            "interceptor" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Geniş omuzlu, dört çeker takip sedanı. Kalkışta yapışır, yüksek hızda oturur; ağırlığını dar virajda hissettirir.",
                launchPull = 0.74f, driveGrip = 1.40f, dragScale = 1.50f,
                massScale = 1.16f, powerScale = 1.52f, gripScale = 1.0f, steerScale = 0.98f,
                suspensionScale = 1.1f, centerOfMassOffset = -0.01f, frontDriveShare = 0.36f, topSpeedScale = 1.07f,
                boostScale = 0.76f, handbrakeScale = 1.1f, downforceScale = 1.05f, gearCount = 6, shiftTime = 0.3f,
                antiRollScale = 1.1f, bodyRollPerG = 2.4f, bodyPitchPerG = 1.3f,
                engineSound = EngineSound.V8, idlePitch = 0.65f, maxPitch = 2.1f, engineVolume = 1.05f,
                engineRecording = "dodge-charger-1969",
                turnHelp = 0.96f, turnRate = 0.95f, steerQuickness = 0.95f, throttleSlide = 0.9f, throttleSoftness = 0.14f, rearTyres = 1.05f,
                suspensionBounce = 1.1f, brakeScale = 1.02f, liftBrake = 1.1f, tyreSlack = 1f,
            },
            "rally-hatch" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Dört çeker küçük ralli canavarı; küçük turbosu hemen dolar, dar virajda çevik, gevşek zeminde evindedir.",
                launchPull = 0.77f, driveGrip = 1.45f, dragScale = 1.42f,
                massScale = 0.90f, powerScale = 1.34f, gripScale = 1.03f, steerScale = 1.12f,
                suspensionScale = 1.1f, centerOfMassOffset = -0.03f, frontDriveShare = 0.5f, topSpeedScale = 1.01f,
                boostScale = 1.05f, handbrakeScale = 1.25f, downforceScale = 1.2f, gearCount = 6, shiftTime = 0.26f,
                antiRollScale = 1.15f, bodyRollPerG = 2.1f, bodyPitchPerG = 1.2f,
                engineSound = EngineSound.Sport, turbo = true, turboVoice = TurboVoice.Rally, idlePitch = 0.9f, maxPitch = 2.4f, engineVolume = 1.05f,
                engineRecording = "hatchback-sports",
                turnHelp = 1f, turnRate = 1.17f, steerQuickness = 1.45f, throttleSlide = 0.65f, throttleSoftness = 0.1f,
                suspensionBounce = 0.95f, brakeScale = 1f, liftBrake = 1.2f, tyreSlack = 1f,
            },
            "van" => new CarTuning
            {
                summary = "En ağırı: sumo tankı. Yavaş döner, yerinden oynamaz.",
                launchPull = 0.6f, driveGrip = 1.06f, dragScale = 2.08f, zeroToHundred = 5.27f,
                topSpeedKmh = 151f, skidpadKmh = 86.4f,
                massScale = 1.51f, powerScale = 1.91f, gripScale = 1f, steerScale = 0.85f,
                suspensionScale = 0.72f, centerOfMassOffset = 0.1f, frontDriveShare = 0f, topSpeedScale = 0.98f,
                boostScale = 1.08f, handbrakeScale = 0.9f, downforceScale = 0.3f, gearCount = 4, shiftTime = 0.44f,
                antiRollScale = 0.55f, bodyRollPerG = 5f, bodyPitchPerG = 2.2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.65f, maxPitch = 1.7f, engineVolume = 0.95f,
                engineRecording = "van",
                turnHelp = 0.85f, turnRate = 0.82f, steerQuickness = 0.66f, rearTyres = 1.09f,
                suspensionBounce = 0.8f, brakeScale = 0.67f, liftBrake = 1.2f, tyreSlack = 1.1f,
            },
            "coupe-v10" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Önden motorlu dev V10, arkadan itişli; her devirde çok güçlü, gazda kuyruğu kolay kaçar.",
                launchPull = 0.95f, driveGrip = 1.31f, dragScale = 1.36f,
                massScale = 1.06f, powerScale = 1.45f, gripScale = 0.98f, steerScale = 0.97f,
                suspensionScale = 1.3f, centerOfMassOffset = -0.04f, frontDriveShare = 0f, topSpeedScale = 1.10f,
                boostScale = 0.68f, handbrakeScale = 1.15f, downforceScale = 1.1f, gearCount = 6, shiftTime = 0.32f,
                antiRollScale = 1.4f, bodyRollPerG = 1.6f, bodyPitchPerG = 1.0f,
                engineSound = EngineSound.V10, idlePitch = 0.6f, maxPitch = 2.0f, engineVolume = 1.15f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 2.8f, turnHelp = 0.82f, turnRate = 0.95f, steerQuickness = 0.9f, throttleSlide = 2.3f, throttleSoftness = 0.2f, rearTyres = 1.09f,
                suspensionBounce = 1.1f, brakeScale = 1f, liftBrake = 1.7f, tyreSlack = 0.9f,
            },
            "hyper-v12" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Ortadan motorlu hibrit V12, arkadan itişli; çok hızlı, yere yapışık ve keskin, ama gazı erken açanın kuyruğunu savurur.",
                launchPull = 1.05f, driveGrip = 1.36f, dragScale = 1.32f,
                massScale = 1.06f, powerScale = 1.46f, gripScale = 1.02f, steerScale = 1.05f,
                suspensionScale = 1.55f, centerOfMassOffset = -0.07f, frontDriveShare = 0f, topSpeedScale = 1.11f,
                boostScale = 0.66f, handbrakeScale = 1.12f, downforceScale = 2.1f, gearCount = 7, shiftTime = 0.18f,
                antiRollScale = 1.8f, bodyRollPerG = 1f, bodyPitchPerG = 0.7f,
                engineSound = EngineSound.V10, idlePitch = 0.82f, maxPitch = 2.85f, engineVolume = 1.1f,
                engineRecording = "v10",
                wheelspin = 2.2f, turnHelp = 0.96f, turnRate = 1.05f, steerQuickness = 1.4f, throttleSlide = 1.8f, throttleSoftness = 0.18f, rearTyres = 1.08f,
                suspensionBounce = 1.25f, brakeScale = 1.1f, liftBrake = 1.5f, tyreSlack = 0.72f,
            },
            "gt-v8" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Uzun kaputlu, çift turbolu V8 kupe; arkadan itişli. Nazik gazda oturaklı, yüklenince kuyruğunu sallar.",
                launchPull = 0.80f, driveGrip = 1.34f, dragScale = 1.34f,
                massScale = 1.08f, powerScale = 1.50f, gripScale = 1.02f, steerScale = 1.04f,
                suspensionScale = 1.12f, centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.12f,
                boostScale = 0.75f, handbrakeScale = 1.1f, downforceScale = 1.15f, gearCount = 8, shiftTime = 0.20f,
                antiRollScale = 1.3f, bodyRollPerG = 1.7f, bodyPitchPerG = 1.0f,
                engineSound = EngineSound.V8, turbo = true, turboVoice = TurboVoice.TwinModern, idlePitch = 0.65f, maxPitch = 2.1f, engineVolume = 1.1f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 2.1f, turnHelp = 0.94f, turnRate = 0.97f, steerQuickness = 0.95f, throttleSlide = 1.6f, throttleSoftness = 0.16f, rearTyres = 1.09f,
                suspensionBounce = 1.1f, brakeScale = 1.05f, liftBrake = 1.2f, tyreSlack = 0.95f,
            },
            "muscle-70" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Yetmişlerin geniş ve alçak V8 kupesi; arkadan itişli. Gücü tekerinden fazla: gaza basınca kuyruğu açılır ve uzun uzun kayar.",
                launchPull = 0.90f, driveGrip = 1.24f, dragScale = 1.56f,
                massScale = 1.17f, powerScale = 1.64f, gripScale = 0.90f, steerScale = 0.90f,
                suspensionScale = 0.93f, centerOfMassOffset = 0.01f, frontDriveShare = 0f, topSpeedScale = 1.10f,
                boostScale = 0.62f, handbrakeScale = 1.32f, downforceScale = 0.6f, gearCount = 4, shiftTime = 0.38f,
                antiRollScale = 0.85f, bodyRollPerG = 3.4f, bodyPitchPerG = 2.0f, freeBodyLean = true,
                engineSound = EngineSound.V8, idlePitch = 0.52f, maxPitch = 1.88f, engineVolume = 1.25f,
                engineRecording = "dodge-charger-1969",
                wheelspin = 3.4f, turnHelp = 0.78f, turnRate = 1.0f, steerQuickness = 0.88f, throttleSlide = 2.9f, throttleSoftness = 0.20f, rearTyres = 1.15f,
                suspensionBounce = 0.7f, brakeScale = 0.72f, liftBrake = 1.4f, tyreSlack = 1f,
            },
            "muscle-66" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Altmışların uzun kupesi: üst üste farlar, kocaman V8, arkadan itişli. Ağır ama torku bol; düzlükte omuz atar geçer, virajda ağırlığını hissettirir.",
                launchPull = 0.98f, driveGrip = 1.30f, dragScale = 1.62f,
                massScale = 1.23f, powerScale = 1.70f, gripScale = 0.89f, steerScale = 0.88f,
                suspensionScale = 0.88f, centerOfMassOffset = 0.03f, frontDriveShare = 0f, topSpeedScale = 1.09f,
                boostScale = 0.58f, handbrakeScale = 1.28f, downforceScale = 0.5f, gearCount = 4, shiftTime = 0.40f,
                antiRollScale = 0.78f, bodyRollPerG = 3.8f, bodyPitchPerG = 2.3f, freeBodyLean = true,
                engineSound = EngineSound.V8, idlePitch = 0.50f, maxPitch = 1.82f, engineVolume = 1.25f,
                engineRecording = "dodge-charger-1969",
                engineDepth = 0.85f,
                wheelspin = 3.1f, turnHelp = 0.74f, turnRate = 1.0f, steerQuickness = 0.86f, throttleSlide = 2.4f, throttleSoftness = 0.20f, rearTyres = 1.15f,
                suspensionBounce = 0.64f, brakeScale = 0.68f, liftBrake = 1.5f, tyreSlack = 1.03f,
            },
            "hatch-80s" => new CarTuning
            {
                // bench numbers (zeroToHundred, topSpeedKmh, skidpadKmh) not measured yet: the garage bars read the scales
                summary = "Seksenlerin köşeli, üç kapılı kaçığı; önden çekişli, turbosuz. Gücü az ama tüy gibi: virajda iç arka tekeri kalkar, arkası oynar, tuttuğu yerden fırlar.",
                launchPull = 0.74f, driveGrip = 1.50f, dragScale = 1.33f,
                massScale = 0.84f, powerScale = 1.16f, gripScale = 0.98f, steerScale = 1.16f,
                suspensionScale = 1.0f, centerOfMassOffset = 0f, frontDriveShare = 1f, topSpeedScale = 1.02f,
                boostScale = 0.98f, handbrakeScale = 1.3f, downforceScale = 0.8f, gearCount = 5, shiftTime = 0.34f,
                antiRollScale = 0.95f, bodyRollPerG = 3.0f, bodyPitchPerG = 1.6f,
                engineSound = EngineSound.Buzzy, idlePitch = 0.92f, maxPitch = 2.6f, engineVolume = 1f,
                engineRecording = "hatchback-sports",
                wheelspin = 2.6f, turnHelp = 0.92f, turnRate = 1.2f, steerQuickness = 1.35f,
                suspensionBounce = 0.85f, brakeScale = 0.88f, liftBrake = 1.2f, tyreSlack = 1.02f,
            },
            _ => new CarTuning(),
        };

        public static void ApplyCarTunings()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library)
            {
                Debug.LogError($"[CarParty] No car model library at {CarLibraryPath}");
                return;
            }
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                entry.tuning = TuningFor(entry.model ? entry.model.name : "");
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
        }

        static readonly string[] WheelNodes = { "wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right" };

        public static bool BuildingCarLibrary { get; private set; }

        public static CarModelLibrary BuildCarModelLibrary()
        {
            BuildingCarLibrary = true;
            try { return BuildCarModelLibraryNow(); }
            finally { BuildingCarLibrary = false; }
        }

        static CarModelLibrary BuildCarModelLibraryNow()
        {
            var colormap = ImportColormap();
            var material = CreateMaterial("CarKit", Color.white, 0.35f);
            material.SetTexture("_BaseMap", colormap);
            EditorUtility.SetDirty(material);

            var entries = new List<CarModelLibrary.Entry>();
            foreach (var (file, name) in AllCarModels())
            {
                string path = $"{RealCarsPath}/{file}/{file}.fbx";
                ConfigureModelImporter(path, true);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset)
                {
                    Debug.LogError($"[CarParty] Missing car model {path}");
                    continue;
                }
                entries.Add(FitModel(asset, name, colormap, true, file));
            }

            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<CarModelLibrary>();
                AssetDatabase.CreateAsset(library, CarLibraryPath);
            }
            var so = new SerializedObject(library);
            so.FindProperty("material").objectReferenceValue = material;
            so.FindProperty("colormap").objectReferenceValue = colormap;
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(CarModelLibrary).GetField("models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(library, entries.ToArray());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        public static void RebakeCarBodies()
        {
            RebakeCarPrefab();

            foreach (string scenePath in new[] { PlaygroundScenePath, ScenePath })
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var visuals in root.GetComponentsInChildren<CarVisuals>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(visuals)) continue;
                    visuals.Build();
                    count++;
                }
                if (count > 0)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                }
                Debug.Log($"[CarParty] Rebaked {count} car bodies in {scenePath}");
            }
        }

        static void RebakeCarPrefab()
        {
            var prefab = PrefabUtility.LoadPrefabContents(CarPrefabPath);
            try
            {
                foreach (var visuals in prefab.GetComponentsInChildren<CarVisuals>(true)) visuals.Build();
                PrefabUtility.SaveAsPrefabAsset(prefab, CarPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        public static void ReportCarModels()
        {
            foreach (var (file, _) in CarModels)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealCarsPath}/{file}/{file}.fbx");
                if (!asset) continue;
                var temp = (GameObject)Object.Instantiate(asset);
                try
                {
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    temp.transform.localScale = Vector3.one;
                    var lines = new List<string> { $"[CarReport] {file}: root rot {asset.transform.localEulerAngles} scale {asset.transform.localScale}" };
                    foreach (var t in temp.GetComponentsInChildren<Transform>())
                    {
                        if (t == temp.transform) continue;
                        var r = t.GetComponent<Renderer>();
                        string bounds = r ? $" bounds c{r.bounds.center:F3} s{r.bounds.size:F3}" : "";
                        lines.Add($"  {t.name}: pos {t.position:F3} lrot {t.localEulerAngles:F1} lscale {t.localScale:F3}{bounds}");
                    }
                    Debug.Log(string.Join("\n", lines));
                }
                finally
                {
                    Object.DestroyImmediate(temp);
                }
            }
        }

        public static void RenderCarModelPreviews()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.75f, 0.8f, 0.85f);
            cam.fieldOfView = 30f;
            var target = new RenderTexture(640, 400, 24);
            cam.targetTexture = target;
            var views = new (string name, Vector3 direction)[]
            {
                ("side", new Vector3(-1f, 0.15f, 0f)), ("front34", new Vector3(-0.8f, 0.45f, 1f)), ("front", new Vector3(0f, 0.1f, 1f)),
            };
            try
            {
                foreach (var (file, _) in CarModels)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealCarsPath}/{file}/{file}.fbx");
                    if (!asset) continue;
                    var temp = (GameObject)Object.Instantiate(asset);
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    foreach (var (name, direction) in views)
                    {
                        Vector3 center = new(0f, 0.7f, 0f);
                        camGo.transform.position = center + direction.normalized * 9f;
                        camGo.transform.LookAt(center);
                        cam.Render();
                        RenderTexture.active = target;
                        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        image.Apply();
                        System.IO.File.WriteAllBytes($"{folder}/{file}_{name}.png", image.EncodeToPNG());
                        Object.DestroyImmediate(image);
                    }
                    Object.DestroyImmediate(temp);
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            Debug.Log($"[CarParty] Car previews in {folder}");
        }

        /// <summary>sheet of every RealCars model in Library/CarPreviews/library.png; also -executeMethod CarParty.EditorTools.PrototypeBuilder.RenderCarLibrarySheet (not with -nographics)</summary>
        public static void RenderCarLibrarySheet()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            var entries = Enumerable.Range(0, library.Count).Select(i => library[i])
                .Where(e => e.model && e.ownMaterials && AssetDatabase.GetAssetPath(e.model).StartsWith(RealCarsPath + "/")).ToList();
            if (entries.Count == 0) { Debug.LogWarning("[CarParty] No car from Art/RealCars in the library"); return; }
            const int W = 800, H = 450;
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.52f, 0.56f);
            DynamicGI.UpdateEnvironment();
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(48f, 150f, 0f);
            var fill = new GameObject("PreviewFill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.7f;
            fill.transform.SetParent(lightGo.transform, false);
            fill.transform.rotation = Quaternion.Euler(40f, -40f, 0f);
            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.66f, 0.70f);
            cam.fieldOfView = 24f;
            var target = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = target;
            var views = new[] { new Vector3(-0.9f, 0.55f, 1.25f), new Vector3(0.9f, 0.55f, -1.25f) };
            var sheet = new Texture2D(W * views.Length, H * entries.Count, TextureFormat.RGB24, false);
            var cell = new Texture2D(W, H, TextureFormat.RGB24, false);
            var paint = new Color(0.16f, 0.36f, 0.72f);
            var made = new List<Object>();
            // compile every shader up front, or the first car gets stand-in materials
            bool wasAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                cam.Render(); // first frame has no ambient light
                for (int row = 0; row < entries.Count; row++)
                {
                    var entry = entries[row];
                    var car = (GameObject)Object.Instantiate(entry.model);
                    car.transform.SetPositionAndRotation(entry.localPosition, entry.localRotation);
                    car.transform.localScale = Vector3.one * entry.scale;
                    var rig = car.transform.Find("LampRig");
                    if (rig) rig.gameObject.SetActive(false);
                    string paintName = string.IsNullOrEmpty(entry.paintMaterial) ? CarVisuals.DefaultPaintMaterial : entry.paintMaterial;
                    var bounds = new Bounds(Vector3.zero, Vector3.zero);
                    foreach (var r in car.GetComponentsInChildren<Renderer>())
                    {
                        if (bounds.size == Vector3.zero) bounds = r.bounds;
                        else bounds.Encapsulate(r.bounds);
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                        {
                            if (!materials[i] || !materials[i].name.StartsWith(paintName)) continue;
                            var painted = new Material(materials[i]);
                            painted.SetColor("_BaseColor", paint);
                            made.Add(painted);
                            materials[i] = painted;
                        }
                        r.sharedMaterials = materials;
                    }
                    for (int v = 0; v < views.Length; v++)
                    {
                        camGo.transform.position = bounds.center + views[v].normalized * bounds.size.magnitude * 1.55f;
                        camGo.transform.LookAt(bounds.center);
                        cam.Render(); // twice: a material's first frame can come out black
                        cam.Render();
                        RenderTexture.active = target;
                        cell.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        cell.Apply();
                        sheet.SetPixels(v * W, (entries.Count - 1 - row) * H, W, H, cell.GetPixels());
                    }
                    Object.DestroyImmediate(car);
                }
                sheet.Apply();
                System.IO.File.WriteAllBytes($"{folder}/library.png", sheet.EncodeToPNG());
                Debug.Log($"[CarParty] {entries.Count} cars pictured in {folder}/library.png");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = wasAsync;
                RenderTexture.active = null;
                cam.targetTexture = null;
                foreach (var o in made) Object.DestroyImmediate(o);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(sheet);
                Object.DestroyImmediate(cell);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
        }

        static Texture2D ImportColormap()
        {
            string path = CarKitPath + "/colormap.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ConfigureModelImporter(string path, bool ownMaterials = false)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer) return;
            if (ownMaterials)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.materialSearch = ModelImporterMaterialSearch.Local;
                importer.bakeAxisConversion = true; // RealCarPostprocessor's fix needs it
            }
            else importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = true; // CarDamage dents a copy of the body mesh at runtime
            // Kenney is in metres, Blender re-exports (ArtSource/CarFix2) in cm and come in 100x too small
            importer.globalScale = importer.fileScale < 0.05f ? 100f : 1f;
            SelfImports.Add(path);
            importer.SaveAndReimport();
        }

        static CarModelLibrary.Entry FitModel(GameObject asset, string displayName, Texture2D colormap, bool ownMaterials, string file)
        {
            var temp = (GameObject)Object.Instantiate(asset);
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;
                ForeignCars.TryGetValue(file, out var foreign);
                var wheels = (foreign != null ? foreign.wheels : WheelNodes).Select(n => FindChild(temp.transform, n)).ToArray();
                if (wheels.Any(w => !w)) Debug.LogError($"[CarParty] {asset.name}: wheel nodes missing");
                // wheels sorted by position (model faces +Z, Unity's left is -X): mirrored exports swap the names
                else if (foreign != null)
                    wheels = wheels.OrderByDescending(w => w.position.z).Take(2).OrderBy(w => w.position.x)
                        .Concat(wheels.OrderBy(w => w.position.z).Take(2).OrderBy(w => w.position.x)).ToArray();
                string[] wheelNodes = foreign != null ? wheels.Select(w => w ? w.name : "").ToArray() : WheelNodes;

                Vector3 Center(Transform t) => t.GetComponentInChildren<Renderer>().bounds.center;
                float frontZ = (Center(wheels[0]).z + Center(wheels[1]).z) * 0.5f;
                float backZ = (Center(wheels[2]).z + Center(wheels[3]).z) * 0.5f;
                bool facesBack = frontZ < backZ;
                var rotation = facesBack ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

                var bounds = new Bounds(Center(wheels[0]), Vector3.zero);
                foreach (var r in temp.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                // realistic models keep their own size and bring their chassis
                float scale = ownMaterials ? Mathf.Min(1f, MaxRealCarLength / bounds.size.z)
                    : Mathf.Min(MaxBodyLength / bounds.size.z, MaxBodyWidth / bounds.size.x);

                var wheelBounds = wheels[0].GetComponentInChildren<Renderer>().bounds;
                float wheelBottom = wheelBounds.center.y - wheelBounds.extents.y;
                float wheelRadius = wheels.Average(w => w.GetComponentInChildren<Renderer>().bounds.extents.y) * scale;
                float restBottom = ownMaterials ? AnchorHeight - WheelCenterBelowAnchor - wheelRadius : WheelRestBottom;
                float wheelbaseMid = (frontZ + backZ) * 0.5f;
                Vector3 pivot = new(bounds.center.x, wheelBottom, wheelbaseMid);
                Vector3 position = new Vector3(0f, restBottom, 0f) - rotation * (pivot * scale);

                var strips = ownMaterials ? System.Array.Empty<int>() : BodyStrips(FindChild(temp.transform, "body"), colormap, asset.name);
                Debug.Log($"[CarParty] {asset.name}: size {bounds.size}, scale {scale:0.00}, facesBack {facesBack}, " +
                          $"wheel r {wheelBounds.extents.y * scale:0.00}, strips [{string.Join(",", strips)}]");

                // own chassis measured on the model: hull slab inside the body, anchors over each wheel
                Vector3 hullCenter = Vector3.zero, hullSize = Vector3.zero;
                var anchors = System.Array.Empty<Vector3>();
                if (ownMaterials)
                {
                    temp.transform.SetPositionAndRotation(position, rotation);
                    temp.transform.localScale = Vector3.one * scale;
                    Bounds? body = null;
                    foreach (var r in temp.GetComponentsInChildren<Renderer>())
                    {
                        if (wheels.Any(w => r.transform.IsChildOf(w))) continue;
                        if (body is Bounds b) { b.Encapsulate(r.bounds); body = b; }
                        else body = r.bounds;
                    }
                    var shell = body ?? bounds;
                    hullCenter = new Vector3(shell.center.x, (HullBottom + HullTop) * 0.5f, shell.center.z);
                    hullSize = new Vector3(shell.size.x - 2f * HullInset, HullTop - HullBottom, shell.size.z - 2f * HullInset);
                    anchors = wheels.Select(w =>
                    {
                        Vector3 c = w.GetComponentInChildren<Renderer>().bounds.center;
                        return new Vector3(c.x, AnchorHeight, c.z);
                    }).ToArray();
                    Debug.Log($"[CarParty] {asset.name}: own chassis, hull {hullSize:F2} at {hullCenter:F2}, wheel r {wheelRadius:F2}, " +
                              $"anchors {string.Join(" ", anchors.Select(a => a.ToString("F2")))}");
                }

                // own-material models carry Body/LampRig (CarLights looks for it); others get one built from lenses
                var lampRig = ownMaterials
                    && foreign != null ? BuildLampRig(asset, file, foreign) : null;
                Vector3 hoodCamera = FindHoodCamera(temp, position, rotation, scale);

                var entry = new CarModelLibrary.Entry
                {
                    displayName = displayName,
                    model = asset,
                    selectable = !ModeOnlyModels.Contains(file),
                    lampRig = lampRig,
                    ledLamps = LedModels.Contains(file),
                    parts = FindCarParts(asset, file),
                    paintMaterial = foreign != null ? foreign.paint : CarVisuals.DefaultPaintMaterial,
                    localPosition = position,
                    localRotation = rotation,
                    scale = scale,
                    wheelNodes = wheelNodes,
                    bodyStrips = strips,
                    tuning = TuningFor(asset.name),
                    ownMaterials = ownMaterials,
                    ownChassis = ownMaterials,
                    hullCenter = hullCenter,
                    hullSize = hullSize,
                    wheelAnchors = anchors,
                    wheelRadius = ownMaterials ? wheelRadius : 0f,
                    hoodCamera = hoodCamera,
                };
                // read every vertex and triangle of the car: worked out here, not when a player picks it
                entry.hullOutline = CarVisuals.StockOutline(entry);
                entry.plateSpots = CarPlate.SpotsOf(entry);
                entry.driverSeat = CarDriver.SeatOf(entry);
                return entry;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        /// <summary>builds glow shells over the lens triangles of a model without a LampRig; saved beside it as {file}-lamps</summary>
        static GameObject BuildLampRig(GameObject asset, string file, ForeignCar car)
        {
            const float Lift = 0.004f;
            var model = (GameObject)Object.Instantiate(asset);
            var rig = new GameObject("LampRig");
            var meshes = new List<Mesh>();
            try
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                var space = model.transform.worldToLocalMatrix;
                var parts = new Dictionary<string, (List<Vector3> v, List<Vector3> n)>();
                foreach (var (lamp, node, materialName) in car.lamps)
                {
                    bool? front = lamp.StartsWith("TurnFront") || lamp == "Headlight" ? true : lamp.StartsWith("TurnRear") || lamp == "Brake" ? false : null;
                    foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = filter.sharedMesh;
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (!mesh || !renderer) continue;
                        if (node != null && filter.name != node) continue;
                        var toModel = space * filter.transform.localToWorldMatrix;
                        var vertices = mesh.vertices;
                        var normals = mesh.normals;
                        var materials = renderer.sharedMaterials;
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            if (materialName != null && (sub >= materials.Length || !materials[sub] || materials[sub].name != materialName)) continue;
                            var triangles = mesh.GetTriangles(sub);
                            for (int t = 0; t < triangles.Length; t += 3)
                            {
                                var corners = new Vector3[3];
                                var up = new Vector3[3];
                                for (int k = 0; k < 3; k++)
                                {
                                    int i = triangles[t + k];
                                    corners[k] = toModel.MultiplyPoint3x4(vertices[i]);
                                    up[k] = normals.Length > i ? toModel.MultiplyVector(normals[i]).normalized : Vector3.zero;
                                }
                                Vector3 middle = (corners[0] + corners[1] + corners[2]) / 3f;
                                if (front.HasValue && middle.z > 0f != front.Value) continue;
                                string key = lamp + (middle.x < 0f ? "_L" : "_R");
                                if (!parts.TryGetValue(key, out var part)) parts[key] = part = (new List<Vector3>(), new List<Vector3>());
                                for (int k = 0; k < 3; k++)
                                {
                                    part.v.Add(corners[k] + up[k] * Lift);
                                    part.n.Add(up[k]);
                                }
                            }
                        }
                    }
                }

                foreach (var (name, part) in parts.OrderBy(kv => kv.Key))
                {
                    var mesh = new Mesh { name = $"{file}-{name}" };
                    mesh.SetVertices(part.v);
                    mesh.SetNormals(part.n);
                    mesh.SetTriangles(Enumerable.Range(0, part.v.Count).ToArray(), 0);
                    mesh.RecalculateBounds();
                    meshes.Add(mesh);
                    var lamp = new GameObject(name);
                    lamp.transform.SetParent(rig.transform, false);
                    lamp.AddComponent<MeshFilter>().sharedMesh = mesh;
                    lamp.AddComponent<MeshRenderer>(); // CarLights gives it the glow material
                }
                foreach (string needed in new[] { "Headlight_L", "Headlight_R", "Brake_L", "Brake_R", "TurnFront_L", "TurnFront_R" })
                    if (!parts.ContainsKey(needed)) Debug.LogError($"[CarParty] {file}: no lens found for {needed}");

                string folder = $"{RealCarsPath}/{file}";
                string meshPath = $"{folder}/{file}-lamps.asset";
                AssetDatabase.DeleteAsset(meshPath);
                if (meshes.Count > 0)
                {
                    AssetDatabase.CreateAsset(meshes[0], meshPath);
                    for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], meshPath);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(rig, $"{folder}/{file}-lamps.prefab");
                Debug.Log($"[CarParty] {file}: lamp rig {string.Join(", ", parts.Select(kv => $"{kv.Key} ({kv.Value.v.Count / 3})"))}");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(rig);
            }
        }

        public static void ValidateCarLampRigs()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            string[] names = { "Headlight_L", "Headlight_R", "Brake_L", "Brake_R",
                "TurnFront_L", "TurnFront_R", "TurnRear_L", "TurnRear_R" };
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                var rigSource = entry.lampRig ? entry.lampRig : entry.model;
                if (!rigSource) { Debug.LogError($"[CarParty] {entry.displayName}: rig missing"); continue; }
                var root = (GameObject)Object.Instantiate(rigSource);
                try
                {
                    root.transform.SetPositionAndRotation(entry.localPosition, entry.localRotation);
                    root.transform.localScale = Vector3.one * entry.scale;
                    foreach (string name in names)
                    {
                        var child = FindChild(root.transform, name);
                        var mesh = child ? child.GetComponent<MeshFilter>() : null;
                        if (!mesh || !mesh.sharedMesh)
                        {
                            Debug.LogError($"[CarParty] {entry.displayName}: missing {name}");
                            continue;
                        }
                        var center = mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center);
                        bool front = name.Contains("Front") || name.Contains("Headlight");
                        if (Mathf.Abs(center.x) > 1.1f || center.y < -0.12f || center.y > 1.7f ||
                            (front ? center.z < 1.2f : center.z > -1.2f))
                            Debug.LogError($"[CarParty] {entry.displayName} {name} misplaced: {center}");
                        else Debug.Log($"[CarParty] {entry.displayName} {name}: {center}");
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        static int[] BodyStrips(Transform body, Texture2D colormap, string modelName)
        {
            var mesh = body ? body.GetComponentInChildren<MeshFilter>().sharedMesh : null;
            if (!mesh) return System.Array.Empty<int>();

            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var triangles = mesh.triangles;
            var area = new Dictionary<int, float>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector2 uv = (uvs[triangles[i]] + uvs[triangles[i + 1]] + uvs[triangles[i + 2]]) / 3f;
                int column = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * CarModelLibrary.StripColumns), 0, CarModelLibrary.StripColumns - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * CarModelLibrary.StripRows), 0, CarModelLibrary.StripRows - 1);
                int strip = row * CarModelLibrary.StripColumns + column;
                area[strip] = area.GetValueOrDefault(strip) + Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            }

            int stripWidth = colormap.width / CarModelLibrary.StripColumns;
            int stripHeight = colormap.height / CarModelLibrary.StripRows;
            Color Average(int strip)
            {
                var pixels = colormap.GetPixels(strip % CarModelLibrary.StripColumns * stripWidth,
                    strip / CarModelLibrary.StripColumns * stripHeight, stripWidth, stripHeight);
                var sum = Color.clear;
                foreach (var p in pixels) sum += p;
                return sum / pixels.Length;
            }

            var ranked = area.OrderByDescending(kv => kv.Value).ToList();
            Debug.Log($"[CarParty] {modelName} strip areas: " +
                      string.Join(", ", ranked.Take(6).Select(kv => $"{kv.Key}={kv.Value:0.00} #{ColorUtility.ToHtmlStringRGB(Average(kv.Key))}")));

            bool Paint(int strip)
            {
                Color.RGBToHSV(Average(strip), out _, out float s, out float v);
                return s > 0.3f && v > 0.4f;
            }

            var paint = ranked.Where(kv => Paint(kv.Key)).Select(kv => kv.Key).Take(1).ToArray();
            if (paint.Length == 0) Debug.LogWarning($"[CarParty] {modelName}: no paintable body strip found");
            return paint;
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindChild(child, name);
                if (found) return found;
            }
            return null;
        }

        static Vector3 FindHoodCamera(GameObject temp, Vector3 position, Quaternion rotation, float scale)
        {
            temp.transform.SetPositionAndRotation(position, rotation);
            temp.transform.localScale = Vector3.one * scale;
            var authored = FindChild(temp.transform, CarVisuals.HoodCameraName);
            if (authored) return authored.position;

            var added = new List<Object>();
            try
            {
                Bounds bounds = new(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                foreach (var mf in temp.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || mf.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    added.Add(mc);
                    var r = mf.GetComponent<Renderer>();
                    if (r) { if (!hasBounds) { bounds = r.bounds; hasBounds = true; } else bounds.Encapsulate(r.bounds); }
                }
                foreach (var smr in temp.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.sharedMesh) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked);
                    var go = new GameObject("__TempBakedCollider");
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.transform.localScale = Vector3.one;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = baked;
                    added.Add(go);
                    added.Add(baked);
                    if (!hasBounds) { bounds = smr.bounds; hasBounds = true; } else bounds.Encapsulate(smr.bounds);
                }
                Physics.SyncTransforms();
                if (!hasBounds) return new Vector3(0f, 1.35f, 1.8f);

                var samples = new List<Vector2>();
                float peakY = bounds.min.y, peakZ = 0f;
                for (float z = -0.4f; z <= bounds.max.z - 0.08f; z += 0.05f)
                {
                    if (!Physics.Raycast(new Vector3(0f, 10f, z), Vector3.down, out RaycastHit h, 20f)) continue;
                    samples.Add(new Vector2(z, h.point.y));
                    if (z >= -0.2f && h.point.y > peakY) { peakY = h.point.y; peakZ = z; }
                }
                float hoodThreshold = Mathf.Min(peakY - 0.22f, peakY * 0.78f);
                int hoodStart = -1, hoodEnd = -1;
                for (int s = 0; s < samples.Count; s++)
                {
                    if (samples[s].x > peakZ + 0.04f && samples[s].y < hoodThreshold && samples[s].y > 0.42f)
                    {
                        if (hoodStart < 0) hoodStart = s;
                        hoodEnd = s;
                    }
                }
                float hoodLen = hoodStart >= 0 && hoodEnd > hoodStart ? samples[hoodEnd].x - samples[hoodStart].x : 0f;
                if (hoodLen >= 0.30f)
                {
                    float camZ = Mathf.Lerp(samples[hoodStart].x, samples[hoodEnd].x, 0.38f);
                    float surfaceY = samples[hoodStart].y;
                    for (int s = hoodStart; s <= hoodEnd; s++)
                        if (Mathf.Abs(samples[s].x - camZ) < 0.04f) { surfaceY = samples[s].y; break; }
                    float camY = surfaceY + 0.24f;
                    return new Vector3(0f, Mathf.Round(camY * 100f) / 100f, Mathf.Round(camZ * 100f) / 100f);
                }
                float cabY = peakY < 0.85f ? peakY + 0.14f : Mathf.Clamp(peakY - 0.38f, 1.25f, 2.15f);
                float cabZ = bounds.max.z - 0.12f;
                if (Physics.Raycast(new Vector3(0f, cabY, bounds.max.z + 1f), Vector3.back, out RaycastHit fh, 3f))
                    cabZ = fh.point.z + 0.10f;
                return new Vector3(0f, Mathf.Round(cabY * 100f) / 100f, Mathf.Round(cabZ * 100f) / 100f);
            }
            finally
            {
                foreach (var obj in added) if (obj) Object.DestroyImmediate(obj);
            }
        }
    }
}
