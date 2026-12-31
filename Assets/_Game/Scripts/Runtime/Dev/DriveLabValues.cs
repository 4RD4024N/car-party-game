using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using CarParty.Controls;
using UnityEngine;

namespace CarParty.Dev
{
    /// <summary>What the drive lab may turn, kept apart from the game's own values. Saved as one line per car, "Car name | field=value field=value" (CarFeelBench's format).</summary>
    public sealed class DriveLabValues
    {
        public enum Target { Car, Base, Crash }

        public sealed class Param
        {
            public string group, label, hint;
            public Target target;
            public FieldInfo field;
            public float min, max;
            public string Key => field.Name;
        }

        const string BaseName = "_ortak", CrashName = "_carpisma";

        public static readonly Param[] Params =
        {
            P("Motor ve vites", Target.Car, "powerScale", "Güç", 0.5f, 3f, "Motorun gücü"),
            P("Motor ve vites", Target.Car, "launchPull", "Kalkış çekişi", 0.3f, 1.5f, "Düşük hızda tekerleğe binen güç"),
            P("Motor ve vites", Target.Car, "throttleSoftness", "Gaz yumuşaklığı (sn)", 0f, 0.8f, "Gazın tam açılma süresi"),
            P("Motor ve vites", Target.Car, "topSpeedScale", "Son hız / vites boyu", 0.8f, 1.3f, "Viteslerin uzunluğu ve son hız"),
            P("Motor ve vites", Target.Car, "dragScale", "Hava direnci", 0.5f, 3f, "Yüksek hızda ne kadar tutulur"),
            P("Motor ve vites", Target.Car, "gearCount", "Vites sayısı", 1f, 8f, ""),
            P("Motor ve vites", Target.Car, "shiftTime", "Vites süresi (sn)", 0f, 0.8f, "Vites geçerken gücün kesildiği süre"),
            P("Motor ve vites", Target.Car, "frontDriveShare", "Ön çekiş payı", 0f, 1f, "0 arkadan, 1 önden itiş"),
            P("Motor ve vites", Target.Car, "liftBrake", "Gaz kesince yavaşlama", 0f, 3f, "Bu arabanın motor freni"),
            P("Motor ve vites", Target.Base, "engineBrakePerKg", "Motor freni", 0f, 4f, "Gaz bırakınca yavaşlama (bütün arabalar)"),

            P("Lastik", Target.Car, "gripScale", "Tutuş", 0.6f, 1.4f, "Dört lastiğin tutuşu"),
            P("Lastik", Target.Car, "rearTyres", "Arka lastik", 0.7f, 1.4f, "Düşük: kuyruk kolay açılır"),
            P("Lastik", Target.Car, "driveGrip", "Çekiş tutuşu", 0.7f, 1.8f, "Kalkışta yere güç basma"),
            P("Lastik", Target.Car, "wheelspin", "Patinaj payı", 0.7f, 6f, "Çekiş kontrolü ne kadar geç girer"),
            P("Lastik", Target.Car, "throttleSlide", "Gazda kuyruk", 0f, 4f, "Yavaş virajda gazla açılma"),
            P("Lastik", Target.Car, "tyreSlack", "Lastik esnekliği", 0.6f, 1.6f, "Yüksek: yumuşak ve geç cevap verir, usulca kayar"),
            P("Lastik", Target.Car, "brakeScale", "Fren", 0.5f, 1.2f, "Düşük: durmak için daha uzun yol ister"),
            P("Lastik", Target.Car, "handbrakeScale", "El freni", 0.3f, 2f, ""),

            P("Yardımlar", Target.Car, "turnHelp", "Direksiyon yardımı", 0f, 1.5f, "Düşük: daha ham, daha zor"),
            P("Yardımlar", Target.Car, "turnRate", "Dönüş hızı", 0.6f, 1.4f, ""),
            P("Yardımlar", Target.Car, "steerQuickness", "Direksiyon çabukluğu", 0.4f, 1.8f, "Tuşa ne kadar çabuk cevap verir"),
            P("Yardımlar", Target.Car, "steerScale", "Hızlıyken direksiyon", 0.5f, 1.5f, ""),
            P("Yardımlar", Target.Base, "corneringAssist", "Viraj yardımı", 0f, 1f, "Virajın içine iten kuvvet (bütün arabalar)"),
            P("Yardımlar", Target.Base, "looseFrontAssist", "Ön kayarken yardım", 0f, 1f, "Ön lastik boşalınca ya da kayınca kalan yardım; 1: eskisi gibi hep tam"),
            P("Yardımlar", Target.Base, "yawAssist", "Yön tutma", 0f, 10f, "Bütün arabalar"),
            P("Yardımlar", Target.Base, "sidewaysStability", "Yan kayma düzeltme", 0f, 8f, "Bütün arabalar"),
            P("Yardımlar", Target.Base, "rearDriveTraction", "Arka teker çekişi", 0.8f, 1.5f, "Arkadan güç alan bütün arabalar; çekiş tutuşuyla çarpılır"),
            P("Yardımlar", Target.Base, "rearDriveStability", "Arkadan itiş desteği", 0f, 4f, "Yalnız arkadan itişliler; yan kayma düzeltmeye eklenir"),
            P("Yardımlar", Target.Base, "frontDriveStability", "Önden çekiş desteği", 0f, 4f, "Yalnız önden çekişliler; yan kayma düzeltmeye eklenir"),
            P("Yardımlar", Target.Base, "highSpeedRearGrip", "Hızlıyken arka tutuş", 0f, 0.6f, "Bütün arabalar"),

            P("Gövde", Target.Car, "massScale", "Ağırlık", 0.5f, 2.5f, ""),
            P("Gövde", Target.Car, "suspensionScale", "Süspansiyon sertliği", 0.5f, 2f, ""),
            P("Gövde", Target.Car, "suspensionBounce", "Amortisör", 0.4f, 1.4f, "Düşük: tümsekten sonra sallanmaya devam eder"),
            P("Gövde", Target.Car, "antiRollScale", "Viraj demiri", 0.2f, 3f, "Yüksek: daha az yatar"),
            P("Gövde", Target.Car, "centerOfMassOffset", "Ağırlık merkezi (m)", -0.2f, 0.3f, "Yüksek: devrilmeye yatkın"),
            P("Gövde", Target.Car, "bodyRollPerG", "Yatma görüntüsü", 0f, 8f, "Yalnızca görüntü"),
            P("Gövde", Target.Car, "bodyPitchPerG", "Burun dalma görüntüsü", 0f, 5f, "Yalnızca görüntü"),
            P("Gövde", Target.Base, "pitchTransfer", "Ağırlık aktarımı", 0f, 1f, "Frende ve gazda yük kayması (bütün arabalar)"),

            P("Çarpışma", Target.Crash, "Bounce", "Arabalar arası sekme", 0f, 3f, ""),
            P("Çarpışma", Target.Crash, "WallShare", "Duvardan sekme", 0f, 0.6f, ""),
            P("Çarpışma", Target.Crash, "LeastAssist", "Kaza sonrası yardım", 0f, 1f, "Düşük: daha çok savrulur"),
            P("Çarpışma", Target.Crash, "LongRegain", "Toparlanma (sn)", 0.1f, 2f, ""),
            P("Çarpışma", Target.Crash, "HardLift", "Havalanma (m/s)", 0f, 4f, ""),

            S("Gaz pedalı", typeof(PedalCurve), "GasFirst", "Klavye: ilk basış", 0.2f, 1f, "Tuşa basınca hemen gelen gaz"),
            S("Gaz pedalı", typeof(PedalCurve), "GasFirstTime", "Klavye: ilk süre (sn)", 0.01f, 0.4f, ""),
            S("Gaz pedalı", typeof(PedalCurve), "GasRestTime", "Klavye: tam gaza (sn)", 0.01f, 1f, "Kalan gazın gelme süresi"),
            S("Gaz pedalı", typeof(PedalCurve), "GasSteerDelay", "Klavye: virajda gecikme", 0f, 3f, "Direksiyon kırıkken tam gaz ne kadar geç gelir"),
            S("Gaz pedalı", typeof(PedalCurve), "TriggerCurve", "Gamepad: tetik eğrisi", 0.5f, 3f, "Yüksek: tetiğin başı daha hassas"),

            S("Duman ve titreşim", typeof(TyreHeat), "SlideFrom", "Kayma eşiği", 0.8f, 2f, "Lastik tutuşunun kaç katında kayıyor sayılır"),
            S("Duman ve titreşim", typeof(TyreHeat), "Warming", "Isınma", 0f, 0.6f, "Lastik ne kadar çabuk ısınır"),
            S("Duman ve titreşim", typeof(TyreHeat), "Cooling", "Soğuma", 0.1f, 3f, ""),
            S("Duman ve titreşim", typeof(TyreHeat), "SmokeFrom", "Duman eşiği", 0f, 0.8f, "Duman çıkmaya başladığı ısı"),
            S("Duman ve titreşim", typeof(TyreHeat), "SmokeFull", "Tam duman", 0.1f, 1f, ""),
            S("Duman ve titreşim", typeof(TyreHeat), "MarkFrom", "Lastik izi eşiği", 0f, 4f, ""),
            S("Duman ve titreşim", typeof(Fx.CarFx), "DriveRumble", "Gamepad titreşimi", 0f, 2f, "Patinaj, devir sınırı ve vites"),
        };

        static Type TypeOf(Target target) => target switch
        {
            Target.Car => typeof(CarTuning),
            Target.Base => typeof(SimCarProfile),
            _ => typeof(CrashFeel),
        };

        static Param P(string group, Target target, string field, string label, float min, float max, string hint) => new()
        {
            group = group, target = target, label = label, min = min, max = max, hint = hint,
            field = TypeOf(target).GetField(field) ?? throw new MissingFieldException(TypeOf(target).Name, field),
        };

        // a static value of any class, for every car
        static Param S(string group, Type owner, string field, string label, float min, float max, string hint) => new()
        {
            group = group, target = Target.Crash, label = label, min = min, max = max, hint = hint,
            field = owner.GetField(field) ?? throw new MissingFieldException(owner.Name, field),
        };

        readonly CarController car;
        readonly CarModelLibrary library;
        readonly CarTuning live = new();        // the one the car is given: always the same object, so a change does not reset its wheels
        readonly CarTuning stock = new();
        readonly SimCarProfile stockBase;
        readonly Dictionary<string, float> stockCrash = new();
        readonly Dictionary<string, Dictionary<string, float>> edits = new();
        string model = "";

        /// <summary>Off: the game's own values are driven, the changes wait.</summary>
        public bool UseEdits { get; private set; } = true;

        public DriveLabValues(CarController car, CarModelLibrary library)
        {
            this.car = car;
            this.library = library;
            stockBase = car.BaseProfile.Clone();
            foreach (var p in Params)
                if (p.target == Target.Crash) stockCrash[p.Key] = Convert.ToSingle(p.field.GetValue(null));
        }

        public static string SavePath => Application.isEditor
            ? Path.GetFullPath("Recordings/DriveLab/drive_lab.txt")
            : Path.Combine(Application.persistentDataPath, "drive_lab.txt");

        public void SetModel(int index)
        {
            var entry = library[index];
            model = entry.displayName;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(entry.tuning), stock);
            Apply();
        }

        public void Compare(bool useEdits)
        {
            UseEdits = useEdits;
            Apply();
        }

        string Owner(Param p) => p.target switch { Target.Car => model, Target.Base => BaseName, _ => CrashName };

        public float Stock(Param p) => p.target switch
        {
            Target.Car => Convert.ToSingle(p.field.GetValue(stock)),
            Target.Base => Convert.ToSingle(p.field.GetValue(stockBase)),
            _ => stockCrash[p.Key],
        };

        public float Value(Param p) =>
            edits.TryGetValue(Owner(p), out var of) && of.TryGetValue(p.Key, out float value) ? value : Stock(p);

        public bool Edited(Param p) => edits.TryGetValue(Owner(p), out var of) && of.ContainsKey(p.Key);

        public void Set(Param p, float value)
        {
            if (p.field.FieldType == typeof(int)) value = Mathf.Round(value);
            if (!edits.TryGetValue(Owner(p), out var of)) edits[Owner(p)] = of = new Dictionary<string, float>();
            if (Mathf.Approximately(value, Stock(p))) of.Remove(p.Key);
            else of[p.Key] = value;
            UseEdits = true;
            Apply();
        }

        public void ResetCar()
        {
            edits.Remove(model);
            Apply();
        }

        public void ResetAll()
        {
            edits.Clear();
            Apply();
        }

        void Apply()
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(stock), live);
            foreach (var p in Params)
            {
                float value = UseEdits ? Value(p) : Stock(p);
                object boxed = p.field.FieldType == typeof(int) ? (object)Mathf.RoundToInt(value) : value;
                p.field.SetValue(p.target switch { Target.Car => live, Target.Base => car.BaseProfile, _ => null }, boxed);
            }
            car.ApplyTuning(live);
        }

        public string Write()
        {
            var text = new StringBuilder();
            foreach (var (name, of) in edits.OrderBy(e => e.Key))
                if (of.Count > 0)
                    text.Append(name).Append(" | ").AppendLine(string.Join(" ",
                        of.Select(f => f.Key + "=" + f.Value.ToString("0.###", CultureInfo.InvariantCulture))));
            return text.ToString();
        }

        public void Read(string text)
        {
            var known = Params.ToDictionary(p => p.Key);
            edits.Clear();
            foreach (string line in text.Split('\n'))
            {
                var parts = line.Split('|');
                if (parts.Length != 2) continue;
                var of = new Dictionary<string, float>();
                foreach (string pair in parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = pair.Trim().Split('=');
                    if (kv.Length == 2 && known.ContainsKey(kv[0])
                        && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value))
                        of[kv[0]] = value;
                }
                if (of.Count > 0) edits[parts[0].Trim()] = of;
            }
            if (model.Length > 0) Apply();
        }

        public string Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            File.WriteAllText(SavePath, Write());
            return SavePath;
        }

        public bool Load()
        {
            if (!File.Exists(SavePath)) return false;
            Read(File.ReadAllText(SavePath));
            return true;
        }
    }
}
