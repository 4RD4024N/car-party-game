using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Places a skin's prefab for a role: sized, turned, with simple colliders, under the build's pieces.</summary>
    public static class CombatProps
    {
        public const string PiecesRootName = "Pieces";

        /// <summary>A generated mesh (a ramp) under the build's pieces, with a convex collider; local to the generator.</summary>
        public static GameObject AddMesh(CombatBuild build, Mesh mesh, Material material, string name, string role, bool convex = true)
        {
            var parent = build.root.Find(PiecesRootName);
            if (!parent)
            {
                parent = new GameObject(PiecesRootName).transform;
                parent.SetParent(build.root, false);
            }
            var go = new GameObject($"{name}_{parent.childCount:000}");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            build.made.Add(mesh);
            var meshRenderer = go.AddComponent<MeshRenderer>();
            if (material) meshRenderer.sharedMaterial = material;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = convex;
#if UNITY_EDITOR
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go,
                UnityEditor.StaticEditorFlags.BatchingStatic | UnityEditor.StaticEditorFlags.OccludeeStatic);
#endif
            build.props.Add((go, role));
            return go;
        }

        /// <summary>A prefab at its own size, turned to face <paramref name="lookAt"/> (local), no colliders added: scenery out of reach.</summary>
        public static GameObject PlaceAsIs(CombatBuild build, GameObject prefab, Vector3 localPosition, System.Random random, string name,
            Vector3 lookAt)
        {
            if (!prefab) return null;
            var parent = build.root.Find(PiecesRootName);
            if (!parent)
            {
                parent = new GameObject(PiecesRootName).transform;
                parent.SetParent(build.root, false);
            }
            var go = Object.Instantiate(prefab, parent);
            go.name = $"{name}_{parent.childCount:000}";
            var facing = lookAt - localPosition;
            facing.y = 0f;
            float yaw = facing.sqrMagnitude > 1f ? Quaternion.LookRotation(facing).eulerAngles.y + random.Range(-25f, 25f) : random.Range(0f, 360f);
            go.transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(0f, yaw, 0f));
            build.props.Add((go, CombatRoles.Landmark));
            return go;
        }

        const float RailHeight = 0.75f, PostHeight = 0.95f;
        /// <summary>The collider's thickness: the post's, so a car scraping along touches the rail it sees, with no gap.</summary>
        const float RailThickness = 0.16f;

        /// <summary>
        /// One stretch of railing from <paramref name="a"/> to <paramref name="b"/> (local, on the deck): a post at its start and
        /// a rail along it, one box collider round both. Its forward runs along it, its right across.
        /// </summary>
        public static GameObject AddRailing(CombatBuild build, Vector3 a, Vector3 b, Vector3 up, Material material)
        {
            var parent = build.root.Find(PiecesRootName);
            if (!parent)
            {
                parent = new GameObject(PiecesRootName).transform;
                parent.SetParent(build.root, false);
            }
            var along = b - a;
            float length = along.magnitude;
            if (length < 0.5f) return null;
            var go = new GameObject($"Railing_{parent.childCount:000}");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(0.5f * (a + b), Quaternion.LookRotation(along / length, up));
            Part(go.transform, "Rail", new Vector3(0f, RailHeight, 0f), new Vector3(0.12f, 0.32f, length), material);
            Part(go.transform, "Post", new Vector3(0f, PostHeight * 0.5f, -0.5f * length), new Vector3(0.14f, PostHeight, 0.14f), material);
            var collider = go.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, PostHeight * 0.5f, 0f);
            collider.size = new Vector3(RailThickness, PostHeight, length);
            build.props.Add((go, CombatRoles.Railing));
            return go;
        }

        static void Part(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            var collider = part.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(collider);
            else Object.DestroyImmediate(collider);
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            part.transform.localScale = size;
            if (material) part.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>
        /// A natural-looking outcrop: one big stone, sunk a little, its height eased up (never stretched into a pillar), with
        /// two or three small stones round its foot so it looks grown there rather than dropped.
        /// </summary>
        public static GameObject Outcrop(CombatBuild build, string role, System.Random random, Vector3 localPosition, Vector3 up,
            Vector3 along, float size, float height, string name)
        {
            var main = Place(build, role, random, localPosition, up, size, name, height, 1.5f, RoundFill);
            if (!main) return null;
            var skin = build.plan.definition.skin;
            if (skin && skin.AsIs(role)) return main;
            int small = 2 + random.Next(2);
            var side = Vector3.Cross(up, along).normalized;
            for (int k = 0; k < small; k++)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                var offset = (along.normalized * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * size * random.Range(0.45f, 0.65f);
                var at = localPosition + offset;
                // on the road the road is the ground (the land sits under it); off it, the land
                // (an outcrop on a bank: each stone on the land at its own spot, not held up at the big stone's height)
                if (build.land != null)
                {
                    float ground = build.land.GroundAt(at.x, at.z);
                    bool onLand = localPosition.y <= build.land.GroundAt(localPosition.x, localPosition.z) + 0.3f;
                    at.y = onLand ? ground : Mathf.Max(at.y, ground);
                }
                Place(build, role, random, at, up, size * random.Range(0.22f, 0.38f), name + "Stone", 0f, 1f, RoundFill);
            }
            return main;
        }

        /// <param name="fill">How much of the model's footprint its collider covers: less for a rounded one, so the box stays inside it.</param>
        /// <param name="height">Stretched up to stand this tall above the ground (m), 0: as modelled.</param>
        /// <param name="maxStretch">At most this much taller than modelled.</param>
        public static GameObject Place(CombatBuild build, string role, System.Random random, Vector3 localPosition, Vector3 up, float size,
            string name, float height = 0f, float maxStretch = 6f, float fill = 0.92f)
        {
            var skin = build.plan.definition.skin;
            var choices = skin ? skin.For(role) : null;
            if (choices == null || choices.Count == 0) return null;
            var prefab = choices[random.Next(choices.Count)];
            float yaw = random.Range(0f, 360f);
            if (!prefab) return null;

            var parent = build.root.Find(PiecesRootName);
            if (!parent)
            {
                parent = new GameObject(PiecesRootName).transform;
                parent.SetParent(build.root, false);
            }
            var go = Object.Instantiate(prefab, parent);
            go.name = $"{name}_{parent.childCount:000}";
            bool asIs = skin && skin.AsIs(role);
            if (asIs)
            {
                size = 0f;
                height = 0f;
            }
            float scale = asIs ? 1f : PieceTools.ScaleFor(prefab, size);
            go.transform.localScale = prefab.transform.localScale * scale;
            // sunk a little so a rounded underside never floats
            go.transform.localPosition = localPosition - up * (asIs ? 0.05f : 0.18f * size);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
            if (height > 0f)
            {
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                    // the pivot is sunk below the ground point; what shows is what stands above that point
                    float ground = parent.TransformPoint(localPosition).y;
                    float below = go.transform.position.y;
                    float tall = bounds.max.y - below, want = height + (ground - below);
                    if (tall > 0.05f)
                    {
                        var stretched = go.transform.localScale;
                        stretched.y *= Mathf.Clamp(want / tall, 0.5f, Mathf.Max(1f, maxStretch));
                        go.transform.localScale = stretched;
                    }
                }
            }
            SettleOnSlope(build, go, parent, localPosition);
            if (!go.GetComponentInChildren<Collider>()) UprightBox(go, fill);
#if UNITY_EDITOR
            foreach (var t in go.GetComponentsInChildren<Transform>())
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    UnityEditor.StaticEditorFlags.BatchingStatic | UnityEditor.StaticEditorFlags.OccludeeStatic);
#endif
            build.props.Add((go, role));
            return go;
        }

        /// <summary>A rounded stone's box covers this much of its footprint, so the corners stay inside the stone.</summary>
        const float RoundFill = 0.72f;
        /// <summary>The box reaches this far below the model's foot (m), so a car never finds a lip under it.</summary>
        const float BoxSink = 1f;

        /// <summary>
        /// One box round a prop's models, upright with its sides straight up, a little inside the model's footprint
        /// (<paramref name="fill"/>), from below the ground to just under the top.
        /// <para>
        /// Not the model's convex hull: a rounded stone, a log or a tank's sloped armour gives a hull slanted all round, and
        /// a car striking it is thrown up the slant: it flies off whatever it touches. Upright sides push a car back, never
        /// up. A box also needs no mesh data on the CPU, so it works in a build for an imported model without Read/Write.
        /// </para>
        /// </summary>
        static void UprightBox(GameObject go, float fill)
        {
            var toLocal = go.transform.worldToLocalMatrix;
            bool any = false;
            var bounds = new Bounds();
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var matrix = toLocal * filter.transform.localToWorldMatrix;
                var b = mesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                    if (!any) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                    any = true;
                }
            }
            if (!any) return;
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(go.transform.lossyScale.y));
            float top = bounds.max.y - bounds.size.y * 0.05f, bottom = bounds.min.y - BoxSink / scaleY;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(bounds.center.x, 0.5f * (top + bottom), bounds.center.z);
            box.size = new Vector3(bounds.size.x * fill, top - bottom, bounds.size.z * fill);
        }

        /// <summary>
        /// A prop set on the land (not on the road) is lowered to the lowest ground under its footprint. Set by the ground
        /// at its centre alone, a rock on a bank hung out over the downhill side, and its upright collider stood in the air
        /// under it, where a car passing beneath hit nothing it could see.
        /// </summary>
        static void SettleOnSlope(CombatBuild build, GameObject go, Transform parent, Vector3 localPosition)
        {
            var land = build.land;
            if (land == null) return;
            // on the road the road is the ground, and it is flat across
            if (localPosition.y > land.GroundAt(localPosition.x, localPosition.z) + 0.3f) return;
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float lowest = float.MaxValue;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                var p = parent.InverseTransformPoint(bounds.center + new Vector3(i * bounds.extents.x, 0f, j * bounds.extents.z) * SettleReach);
                lowest = Mathf.Min(lowest, land.GroundAt(p.x, p.z));
            }
            float drop = localPosition.y - lowest;
            if (drop > 0.05f) go.transform.localPosition -= parent.InverseTransformVector(Vector3.up) * drop;
        }

        /// <summary>How far out across its footprint the ground under a prop is looked at: most of the way, not the very tips.</summary>
        const float SettleReach = 0.8f;
    }
}
