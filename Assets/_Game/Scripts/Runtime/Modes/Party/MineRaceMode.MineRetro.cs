using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The mine race's map "Dev Mayın Avcısı": a 16 x 16 square raced corner to corner, on a rigid grey grid with no sand,
    /// where a crossed cell shows the mines round it. See <see cref="MineRetroGrid"/> and <see cref="MineRetroArena"/>;
    /// this is only the mode's side of them.
    /// </summary>
    public partial class MineRaceMode
    {
        const string MineRetroInstructions =
            "Çapraz köşedeki gülen yüze ilk sen var! Geçilen her kare çevresindeki mayın sayısını gösterir; sayılar herkese açık.";

        bool MineRetroOn => Arena == MineRetroIndex;

        readonly MineRetroBots mineRetroBots = new();
        byte[] mineRetroCounts;

        /// <summary>Every machine: the square instead of the strip. Its marks stay null, so the strip's sand view stays idle.</summary>
        void BuildMineRetro()
        {
            columns = MineRetroGrid.Side;
            rows = MineRetroGrid.Side;
            cell = MineRetroGrid.Cell;
            root = ArenaKit.Root("MineRetro");
            MineRetroArena.Build(root, center, this);
        }

        /// <summary>Host, for a new round: the mines, then the first move opened for everyone (the start corner's numbers).</summary>
        void LayMineRetro()
        {
            mineRetroBots.Clear();
            mines = MineRetroGrid.Lay();
            mineRetroCounts = MineRetroGrid.Counts(mines);
            var net = PartyModeNet.Instance;
            for (int i = 0; i < MineRetroGrid.Count; i++)
                if (MineRetroGrid.IsStart(i)) MineRetroGrid.Open(net, mineRetroCounts, i);
        }

        Pose MineRetroSpawn(int slot) => new(center + MineRetroGrid.StartOffset(slot) + new Vector3(0f, 0.6f, 0f), Quaternion.Euler(0f, 45f, 0f));

        bool MineRetroAtFinish(Vector3 position)
        {
            int index = CellAt(position);
            return index >= 0 && MineRetroGrid.IsFinish(index);
        }

        BotGoal MineRetroBotGoal(NetworkPlayer bot, PartyModeNet net)
        {
            if (finished.Contains(bot))
            {
                // Out of the way in the finish corner: the start's places, mirrored.
                Vector3 spot = -MineRetroGrid.StartOffset(bot.Slot);
                return BotGoal.DriveTo(center + spot, 0f).AvoidingCars();
            }
            return mineRetroBots.Goal(net, bot, center, bot.transform.position - center, Mathf.Lerp(6f, 2.5f, Aggression(bot)));
        }
    }
}
