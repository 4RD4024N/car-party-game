using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The "Dev Mayın Avcısı" map: a 16 x 16 grey grid raced corner to corner, no sand</summary>
    public partial class MineRaceMode
    {
        const string MineRetroInstructions = "mode.mine.rules.retro";

        bool MineRetroOn => Arena == MineRetroIndex;

        readonly MineRetroBots mineRetroBots = new();
        byte[] mineRetroCounts;

        void BuildMineRetro()
        {
            columns = MineRetroGrid.Side;
            rows = MineRetroGrid.Side;
            cell = MineRetroGrid.Cell;
            root = ArenaKit.Root("MineRetro");
            MineRetroArena.Build(root, center, this);
        }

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
                // out of the way: the start's places, mirrored
                Vector3 spot = -MineRetroGrid.StartOffset(bot.Slot);
                return BotGoal.DriveTo(center + spot, 0f).AvoidingCars();
            }
            return mineRetroBots.Goal(net, bot, center, bot.transform.position - center, Mathf.Lerp(6f, 2.5f, Aggression(bot)));
        }
    }
}
