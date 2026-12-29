using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>What is seen of car curling, laid from CurlingLook: the sheet, its boards, the snowy rock it stands on, the stands, the arch,
    /// and past the house the coach's board, where every car in the house has a small stone. Looks only, no colliders</summary>
    public partial class CurlingMode
    {
        static readonly float[] Sides = { -1f, 1f };

        // the middles of the boards along the sheet, the lane and the bench; the giant stones; the snow under it all
        const float SheetWall = SheetHalf + 0.5f, LaneWall = LaneHalf + 0.5f, BenchWall = 19.5f, BenchEnd = LaneStart - 20f;
        const float StoneX = SheetHalf + 15f, StoneZ = 63f, DeckY = -0.9f, DeckHalfX = 46f, DeckMidZ = -1.5f, DeckHalfZ = 78.5f;
        const float BoardLength = 4f;
        // the coach's board: its button (low enough for the camera over the house to see all of it), and how big a metre of ice is drawn on it
        static readonly Vector3 CoachAt = new(0f, 4f, 108.4f);
        const float CoachSize = 1.15f, CoachScale = 0.36f * CoachSize, CoachHalf = 4.8f * CoachSize, IsletY = -5.8f;

        readonly List<Mesh> made = new();
        readonly Renderer[] magnets = new Renderer[Slots];

        void Decorate()
        {
            var look = CurlingLook.Instance;
            if (!look)
            {
                Debug.LogError("[Curling] Resources/CurlingLook is missing: run Car Party/Maps/Build Curling Kit.");
                return;
            }
            var rng = new System.Random(5113);
            look.Lay("Sheet", W(0f, 0f, 0f));
            look.Lay("Lane", W(0f, 0f, 0f));
            look.Lay("Bench", W(0f, 0f, 0f));
            Boards(look);

            // the rock's back edge stops short of the sheet's end, so a car slid off the back still falls clear
            look.Lay("Island", W(0f, DeckY, DeckMidZ));
            look.Lay("Arch", W(0f, 0f, 0f));
            foreach (float s in Sides)
            {
                look.Lay("Plinth", W(s * StoneX, 0f, StoneZ));
                look.Lay(s < 0f ? "StoneRed" : "StoneBlue", W(s * StoneX, 0f, StoneZ), s * 24f);
                for (int i = 0; i < 2; i++) Stand(look, W(s * 19.2f, DeckY, 12.1f + i * 24.3f), -s * 90f);
                for (int i = 0; i < 3; i++) look.Lay(Flags[(i + (s > 0f ? 1 : 0)) % 3], W(s * 29f, DeckY, 6f + i * 18.5f), 0f, 1.7f);
                // snow pushed up behind the boards
                for (float z = -50f; z < -5f; z += 4f) Bank(look, s, LaneWall + 0.5f, z, rng);
                for (float z = 2.5f; z < 69f; z += 4f) Bank(look, s, SheetWall + 0.5f, z, rng);
            }

            // past the house, on its own rock
            look.Lay("Islet", W(0f, IsletY, 113f));
            look.Lay("CoachBoard", center + CoachAt, 0f, CoachSize);
            look.Lay("BroomRed", W(-11.5f, IsletY, 110f), 180f, 1.2f);
            look.Lay("BroomBlue", W(11.5f, IsletY, 110f), 0f, 1.2f);
            look.Draw(root, made);
            Magnets(look);
            Groves(rng);

            // a ring of peaks far round the sheet, their feet lost in the haze far below
            const int count = 16;
            for (int p = 0; p < count; p++)
            {
                float a = (p + Rand(rng, -0.3f, 0.3f)) * Mathf.PI * 2f / count, away = Rand(rng, 330f, 470f), wide = Rand(rng, 0.8f, 1.25f);
                look.Lay(Peaks[p % Peaks.Length], W(Mathf.Sin(a) * away, -170f, 10f + Mathf.Cos(a) * away), Rand(rng, 0f, 360f), new Vector3(wide, Rand(rng, 0.8f, 1.2f), wide));
            }
            look.Draw(root, made, backdrop: true);
        }

        static readonly string[] Flags = { "FlagRed", "FlagBlue", "FlagYellow" }, Peaks = { "PeakA", "PeakB", "PeakC" };

        void ClearDecor()
        {
            foreach (var m in made)
                if (m) Destroy(m);
            made.Clear();
            System.Array.Clear(magnets, 0, magnets.Length);
        }

        // four metres at a time, posts where the runs meet; yellow posts at the release line and the far hog line, green coping beside the house
        void Boards(CurlingLook look)
        {
            foreach (float s in Sides)
            {
                float house = ButtonZ - 8f;
                look.LayRun("Board", W(s * SheetWall, 0f, 0f), W(s * SheetWall, 0f, house), BoardLength);
                look.LayRun("BoardHouse", W(s * SheetWall, 0f, house), W(s * SheetWall, 0f, house + 16f), BoardLength);
                look.LayRun("Board", W(s * SheetWall, 0f, house + 16f), W(s * SheetWall, 0f, SheetEnd), BoardLength);
                look.LayRun("Board", W(s * LaneWall, 0f, -0.5f), W(s * SheetWall, 0f, -0.5f), BoardLength);
                look.LayRun("Board", W(s * LaneWall, 0f, LaneStart), W(s * LaneWall, 0f, -0.5f), BoardLength);
                look.LayRun("Board", W(s * BenchWall, 0f, BenchEnd), W(s * BenchWall, 0f, LaneStart), BoardLength);
                foreach (var at in new[] { W(s * SheetWall, 0f, -0.5f), W(s * SheetWall, 0f, SheetEnd - 0.6f), W(s * LaneWall, 0f, LaneStart),
                             W(s * BenchWall, 0f, LaneStart), W(s * BenchWall, 0f, BenchEnd) }) look.Lay("Post", at);
                look.Lay("PostLine", W(s * LaneWall, 0f, -0.5f));
                look.Lay("PostLine", W(s * SheetWall, 0f, FarHog));
            }
            look.LayRun("Board", W(-BenchWall, 0f, LaneStart), W(BenchWall, 0f, LaneStart), BoardLength);
            look.LayRun("Board", W(-BenchWall, 0f, BenchEnd), W(BenchWall, 0f, BenchEnd), BoardLength);
        }

        // turned round for the left side, a bank runs the other way
        void Bank(CurlingLook look, float side, float x, float z, System.Random rng) =>
            look.Lay(rng.Next(2) == 0 ? "BankA" : "BankB", W(side * x, 0f, side > 0f ? z : z + 4f), side > 0f ? 0f : 180f);

        void Stand(CurlingLook look, Vector3 at, float yaw)
        {
            if (!look.stand) return;
            var stand = Instantiate(look.stand, at, Quaternion.Euler(0f, yaw, 0f), root);
            foreach (var c in stand.GetComponentsInChildren<Collider>()) ArenaKit.RemoveCollider(c);
        }

        /// <summary>The point on the snow, drawn in towards the middle until something <paramref name="margin"/> wide fits inside its edge</summary>
        Vector3 OnDeck(float x, float z, float margin)
        {
            for (int i = 0; i < 60; i++)
            {
                float u = Mathf.Abs(x) / (DeckHalfX * 0.95f - margin), v = Mathf.Abs(z - DeckMidZ) / (DeckHalfZ * 0.95f - margin);
                if (Mathf.Pow(u, 6f) + Mathf.Pow(v, 6f) <= 1f) break;
                x *= 0.96f;
                z = DeckMidZ + (z - DeckMidZ) * 0.96f;
            }
            return W(x, DeckY, z);
        }

        // pines (each drawn by itself: their meshes cannot be joined in a build) kept off the run-up camera's line and the bench
        void Groves(System.Random rng)
        {
            void Pine(Vector3 at, float size)
            {
                var pine = ArenaKit.Place(root, rng.Next(3) == 0 ? "NumberIcePineB" : "NumberIcePineA", at + Vector3.down * 0.15f, Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f));
                if (pine) pine.transform.localScale = Vector3.one * size;
            }
            foreach (float s in Sides)
            {
                for (float z = -47f; z < -6f; z += 7f)
                {
                    Pine(OnDeck(s * Rand(rng, 12.5f, 16f), z + Rand(rng, -1.5f, 1.5f), 2.5f), Rand(rng, 0.6f, 0.85f));
                    Pine(OnDeck(s * Rand(rng, 20f, 27f), z + 3.5f + Rand(rng, -1.5f, 1.5f), 3.5f), Rand(rng, 0.85f, 1.25f));
                }
                for (int i = 0; i < 3; i++) Pine(OnDeck(s * Rand(rng, 26f, 40f), Rand(rng, -76f, -56f), 4f), Rand(rng, 0.8f, 1.3f));
                for (int i = 0; i < 4; i++) Pine(OnDeck(s * Rand(rng, 37f, 42f), 4f + i * 11f + Rand(rng, -2f, 2f), 4f), Rand(rng, 0.9f, 1.3f));
                for (int i = 0; i < 3; i++) Pine(OnDeck(s * Rand(rng, 38f, 42f), 54f + i * 7f + Rand(rng, -1.5f, 1.5f), 2f), Rand(rng, 0.7f, 1.1f));
                Pine(OnDeck(s * 17.5f, 72f, 2f), 0.7f);
                Pine(W(s * Rand(rng, 14f, 15f), IsletY, 113f + Rand(rng, 0f, 3f)), 0.8f);
                Pine(W(s * Rand(rng, 17f, 18f), IsletY, 113f + Rand(rng, -3f, 0f)), 0.55f);
            }
        }

        void Magnets(CurlingLook look)
        {
            for (int i = 0; i < magnets.Length; i++)
            {
                magnets[i] = look.Stand("Magnet", root, ShadowCastingMode.Off);
                if (!magnets[i]) continue;
                magnets[i].transform.localScale = Vector3.one * CoachSize;
                magnets[i].gameObject.SetActive(false);
            }
        }

        // the board shows what counts: every car in play about the house, where it stands, in its own colour
        void ShowOnBoard(PartyModeNet net)
        {
            if (!magnets[0]) return;
            int shown = 0;
            if (net)
                foreach (var p in NetworkPlayer.All)
                {
                    if (shown == magnets.Length) break;
                    if (!p || !p.IsInWorld || StateOf(net, p) != InPlay) continue;
                    Vector3 at = (Local(p.transform.position) - new Vector3(0f, 0f, ButtonZ)) * CoachScale;
                    if (Mathf.Abs(at.x) > CoachHalf || Mathf.Abs(at.z) > CoachHalf) continue;
                    var magnet = magnets[shown++];
                    magnet.transform.position = center + CoachAt + new Vector3(at.x, at.z, -0.05f);
                    var paint = ArenaKit.Lit(p.Color);
                    var materials = magnet.sharedMaterials;
                    if (materials[1] != paint)
                    {
                        materials[1] = paint;
                        magnet.sharedMaterials = materials;
                    }
                    magnet.gameObject.SetActive(true);
                }
            for (; shown < magnets.Length; shown++) magnets[shown].gameObject.SetActive(false);
        }

        static float Rand(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
