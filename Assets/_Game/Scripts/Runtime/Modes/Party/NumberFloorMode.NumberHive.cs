using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Arı Kovanı: the floor as a honeycomb of real hexagons in a giant hive. Neighbours (x±1, z) and (x, z±1) all share an edge, so bot routing works unchanged; the edge is a drop to the honey.</summary>
    public partial class NumberFloorMode
    {
        const int HiveArena = 3;

        // flat to flat with its share of the seam, and row to row: a true honeycomb
        const float HiveCellWide = 5.4f;
        const float HiveRowStep = HiveCellWide * 0.8660254f;
        const float HiveSeam = 0.08f;
        const float HivePoolDrop = 10f;
        const float HiveKillDepth = HivePoolDrop + 0.2f;
        const float HiveWallFace = 62f, HiveWallFoot = -13f;
        // the way out of the hive: daylight comes in here, no comb hangs before it
        const float HiveDoor = 205f, HiveDoorHeight = 17f;

        Material hiveWing;
        // the hive's own shader (Resources/Shaders/HiveComb): wax, and honey that hangs, runs or lies level
        Material hiveWax, hiveShell, hiveFloor, hiveHoney, hivePool;

        bool IsHive => Arena == HiveArena;

        static readonly Color HiveFadeColor = new(1f, 0.72f, 0.2f);

        float HiveHalf => (cellsPerSide * 0.5f + 0.25f) * HiveCellWide;

        // odd rows a quarter cell one way, even rows the other, so the floor stays centred
        Vector3 HiveCellPosition(int x, int z)
        {
            float shift = (z % 2 == 0 ? -0.25f : 0.25f) * HiveCellWide;
            return center + new Vector3((x - (cellsPerSide - 1) * 0.5f) * HiveCellWide + shift, 0f, (z - (cellsPerSide - 1) * 0.5f) * HiveRowStep);
        }

        int HiveCellAt(Vector3 position)
        {
            Vector3 local = position - center;
            float row = local.z / HiveRowStep + (cellsPerSide - 1) * 0.5f;
            int low = Mathf.Clamp(Mathf.FloorToInt(row), 0, cellsPerSide - 1), high = Mathf.Min(low + 1, cellsPerSide - 1);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int z = low; z <= high; z++)
            {
                float shift = (z % 2 == 0 ? -0.25f : 0.25f) * HiveCellWide;
                int x = Mathf.Clamp(Mathf.RoundToInt((local.x - shift) / HiveCellWide + (cellsPerSide - 1) * 0.5f), 0, cellsPerSide - 1);
                Vector3 toCell = HiveCellPosition(x, z) - position;
                float distance = toCell.x * toCell.x + toCell.z * toCell.z;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = z * cellsPerSide + x;
            }
            return best;
        }

        void Hive()
        {
            HiveLooks();
            HexFloor(hiveFloor);
            var rig = root.gameObject.AddComponent<NumberHiveRig>();
            rig.Begin(center, center.y - HivePoolDrop);
            HiveChamber();
            HiveCombs();
            HivePool(rig);
            HiveDrips(rig);
            HiveBees(rig);

            // sun through the entrance, dim brown air behind it so the lit combs stand out
            Air(new Vector3(42f, HiveDoor - 180f, 0f), new Color(1f, 0.88f, 0.66f), 1.7f, new Color(0.3f, 0.16f, 0.06f), 0.006f,
                new Color(0.2f, 0.1f, 0.03f), new Color(0.6f, 0.5f, 0.38f), new Color(0.44f, 0.33f, 0.22f), new Color(0.42f, 0.24f, 0.08f), 1f);
            HiveLight(new Vector3(0f, -6f, 0f), new Color(1f, 0.7f, 0.3f), 75f, 260f);
            HiveLight(Quaternion.Euler(0f, HiveDoor, 0f) * Vector3.forward * 46f + Vector3.up * HiveDoorHeight, new Color(1f, 0.9f, 0.7f), 60f, 240f);
        }

        void HiveLight(Vector3 offset, Color colour, float range, float intensity)
        {
            var light = new GameObject("HiveLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = center + offset;
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = LightShadows.None;
        }

        Material HiveLook(string name)
        {
            var shader = Shader.Find("CarParty/Hive Comb");
            if (!shader)
            {
                Debug.LogError("[CarParty] Hive: its shader is missing, the plain palette stays.");
                return null;
            }
            var look = new Material(shader) { name = name };
            sceneryMaterials.Add(look);
            return look;
        }

        void HiveLooks()
        {
            hiveWax = HiveLook("HiveWax");
            hiveShell = HiveLook("HiveShell");
            hiveFloor = HiveLook("HiveFloor");
            hiveHoney = HiveLook("HiveHoney");
            hivePool = HiveLook("HivePool");
            if (!hiveWax) return;
            hiveShell.SetColor("_Wax", new Color(0.4f, 0.2f, 0.085f));
            hiveShell.SetColor("_WaxDeep", new Color(0.1f, 0.04f, 0.015f));
            hiveShell.SetFloat("_WaxGlow", 0.05f);
            hiveShell.SetFloat("_Ribs", 1f);
            hiveFloor.SetFloat("_Floor", 1f);
            hiveHoney.SetFloat("_Flow", 1.1f);
            hivePool.SetFloat("_Pool", 1f);
            hivePool.SetFloat("_Deep", 2.5f);
        }

        // a model at its own size, its origin at the offset; no shadow: what hangs round the floor must not darken it
        GameObject Hang(string key, Vector3 offset, float yaw, Material look, Vector3? scale = null)
        {
            var go = ArenaKit.Place(root, key, center + offset, Quaternion.Euler(0f, yaw, 0f));
            if (!go) return null;
            go.transform.localScale = scale ?? Vector3.one;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (look) r.sharedMaterial = look;
            }
            return go;
        }

        // the cells as hexagons in the comb's layout (the hive's and the frozen lake's)
        void HexFloor(Material look)
        {
            float flat = HiveCellWide - HiveSeam, along = flat * HexCells.Along;
            for (int i = 0; i < cellObjects.Length; i++)
            {
                var cell = cellObjects[i];
                if (look) cellRenderers[i].sharedMaterial = cellMaterials[i] = look;
                cell.transform.localScale = new Vector3(flat, 1f, along);
                var box = cell.GetComponent<BoxCollider>();
                if (box)
                {
#if UNITY_EDITOR
                    if (!Application.isPlaying) DestroyImmediate(box);
                    else
#endif
                    Destroy(box);
                }
                HexCells.Collide(cell, flat, HiveCellWide);
            }
        }

        // no shadows: a dome over the whole map must not darken the floor
        GameObject Backdrop(string name, Vector3 offset, Vector3 size, float yaw, string art, Material look = null)
        {
            var go = Prop(name, center + offset, size, new Color(0.7f, 0.5f, 0.15f), yaw, art);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (look) r.sharedMaterial = look;
            }
            return go;
        }

        void HiveChamber()
        {
            Hang("NumberHiveDome", Vector3.zero, 0f, hiveShell);
            const float tall = 60f;
            for (int side = 0; side < 6; side++)
            {
                var turn = Quaternion.Euler(0f, side * 60f, 0f);
                var stop = ArenaKit.Box(root, "HiveWallStop", center + turn * Vector3.right * (HiveWallFace + 2f) + Vector3.up * (HiveWallFoot + tall * 0.5f),
                    new Vector3(4f, tall, 76f), Color.white, turn);
                stop.GetComponent<Renderer>().enabled = false;
            }

            Vector3 door = Quaternion.Euler(0f, HiveDoor, 0f) * Vector3.forward;
            Hang("NumberHiveEntrance", door * 61f + Vector3.up * HiveDoorHeight, HiveDoor + 180f, hiveShell, Vector3.one * 1.35f);
            var day = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DropCollider(day);
            day.name = "HiveDaylight";
            day.transform.SetParent(root, false);
            day.transform.SetPositionAndRotation(center + door * 61f + Vector3.up * HiveDoorHeight, Quaternion.LookRotation(door));
            day.transform.localScale = new Vector3(15f, 13f, 0.6f);
            var sky = Glow(new Color(1f, 0.93f, 0.74f), 2.2f);
            var shown = day.GetComponent<Renderer>();
            shown.sharedMaterial = sky;
            shown.shadowCastingMode = ShadowCastingMode.Off;

            for (int k = 0; k < 7; k++)
            {
                float turn = HiveDoor + 26f + k * 51f;
                float size = 0.75f + 0.35f * Mathf.Repeat(k * 0.37f, 1f);
                Hang("NumberHivePillar", Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (46f + 6f * Mathf.Repeat(k * 0.61f, 1f)) + Vector3.down * HivePoolDrop, k * 77f, null,
                    new Vector3(size, size * 0.95f, size)).GetComponentInChildren<Renderer>().sharedMaterial = hiveWax;
            }
        }

        static void DropCollider(GameObject go)
        {
            var collider = go.GetComponent<Collider>();
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(collider);
                return;
            }
#endif
            Destroy(collider);
        }

        // honey strings off a great comb's foot: degrees along it, height over the comb's origin, thickness (NumberHiveModels.py: curtain's lobes)
        static readonly Vector3[] StringsA = { new(-13f, -2.4f, 1f), new(-9f, 0.8f, 0.6f), new(14.5f, 4.6f, 0.85f) };
        static readonly Vector3[] StringsB = { new(3f, -3f, 1.05f), new(7.5f, -1.2f, 0.6f), new(-21f, 9.6f, 0.75f) };

        // five great combs round the wall, open at the entrance, and four smaller ones hung out before them
        void HiveCombs()
        {
            const float foot = 2.5f;
            for (int k = 0; k < 5; k++)
            {
                float yaw = HiveDoor + 180f + (k - 2) * 61f, drop = foot + (k % 3) * 1.3f;
                bool first = k % 2 == 0;
                Hang(first ? "NumberHiveWall" : "NumberHiveWallB", Vector3.up * drop, yaw, hiveWax);
                foreach (var at in first ? StringsA : StringsB)
                {
                    Vector3 way = Quaternion.Euler(0f, yaw + at.x, 0f) * Vector3.forward * 55.6f;
                    HoneyString(way + Vector3.up * (drop + at.y + 7f), at.z, k * 50f + at.x * 9f);
                }
            }
            for (int k = 0; k < 4; k++)
            {
                float yaw = HiveDoor + 180f + (k - 1.5f) * 64f;
                Vector3 at = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 45f + Vector3.up * (15f + 3f * (k % 2));
                Hang("NumberHiveComb", at, yaw + 180f, hiveWax, new Vector3(1f, 1.28f, 1f));
                HoneyString(at + Vector3.up * 3.5f + Quaternion.Euler(0f, yaw + 180f, 0f) * Vector3.forward * 2.9f, 0.7f, k * 90f);
            }
        }

        void HoneyString(Vector3 top, float thick, float yaw)
        {
            float length = top.y + HivePoolDrop;
            Vector3 foot = new(top.x, -HivePoolDrop, top.z);
            Hang("NumberHiveFall", foot, yaw, hiveHoney, new Vector3(thick, length / 20f, thick));
            Hang("NumberHiveCoil", foot, yaw, hiveHoney, new Vector3(thick, thick, thick) * 1.1f);
        }

        void HivePool(NumberHiveRig rig)
        {
            Hang("NumberHiveHoneyPool", Vector3.down * HivePoolDrop, 0f, hivePool);

            // each ripple gets its own rung above the surface so overlaps never share a plane
            for (int i = 0; i < NumberHiveRig.Ripples; i++)
            {
                var ring = Backdrop("HiveRipple", new Vector3(0f, -HivePoolDrop + 0.05f + i * 0.02f, 0f), new Vector3(2f, 0.03f, 2f), 0f, "NumberHiveRipple");
                var look = Glow(new Color(1f, 0.85f, 0.45f), 1.5f);
                look.renderQueue = (int)RenderQueue.Transparent + 1;
                ArenaKit.Look(ring).sharedMaterial = look;
                rig.AddRipple(ring.transform, look);
            }
        }

        void HiveDrips(NumberHiveRig rig)
        {
            // beyond the floor corners (37 m out) so drops never fall through a cell
            Vector3 size = new Vector3(0.88f, 2.2f, 0.88f) * 0.75f;
            var random = new System.Random(41);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            void Drop(Vector3 from)
            {
                var drop = Backdrop("HiveDrip", from, size, 0f, "NumberHiveDrip", hiveHoney);
                rig.AddDrop(drop.transform, center + from, R(0f, 4f), R(1.5f, 5f));
            }
            for (int k = 0; k < 6; k++)
                Drop(Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 52f + Vector3.up * 5f);
            for (int i = 0; i < 10; i++)
                Drop(Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(47f, 58f) + Vector3.up * R(12f, 34f));
        }

        void HiveBees(NumberHiveRig rig)
        {
            // under the combs (tips 16 m up) above the cars, within 42 m of the middle
            var random = new System.Random(77);
            hiveWing = ArenaKit.Fade(new Color(1f, 0.96f, 0.86f, 0.5f));
            sceneryMaterials.Add(hiveWing);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 12; i++)
            {
                float speed = R(0.18f, 0.42f) * (i % 2 == 0 ? 1f : -1f);
                rig.AddBee(HiveBee(1f), R(10f, 38f), R(5f, 12.5f), speed, R(0f, 6.3f), R(0.5f, 1.5f), 60f);
            }
            rig.AddBee(HiveBee(2.4f), 38f, 11f, 0.1f, 1f, 0.8f, 26f);
        }

        NumberHiveRig.BeeParts HiveBee(float scale)
        {
            var pivot = new GameObject("HiveBee").transform;
            pivot.SetParent(root, false);
            pivot.position = center + Vector3.up * 8f;
            pivot.localScale = Vector3.one * scale;
            var body = Hang("NumberHiveBee", Vector3.zero, 0f, null);
            body.transform.SetParent(pivot, false);
            body.transform.localPosition = Vector3.zero;
            Transform Wing(float side)
            {
                var hinge = new GameObject("Hinge").transform;
                hinge.SetParent(pivot, false);
                hinge.localPosition = new Vector3(side * 0.2f, 0.5f, 0.25f);
                var wing = Hang("NumberHiveBeeWing", Vector3.zero, 0f, hiveWing);
                wing.transform.SetParent(hinge, false);
                wing.transform.localPosition = Vector3.zero;
                return hinge;
            }
            return new NumberHiveRig.BeeParts { Pivot = pivot, Right = Wing(1f), Left = Wing(-1f) };
        }
    }
}
