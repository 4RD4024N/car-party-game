using System;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// PARK USTASI's "Oto Galeri Fuarı" (Map_Park_03) in motion. Everything turns off the server's clock
    /// (<see cref="SumoMarketHeave.Clock"/>), so every machine shows the same angle without syncing it.
    /// <list type="bullet">
    /// <item>The turntable bays: each disc turns at its own constant rate. The discs have no collider (they stand 3 cm
    /// proud of the hall's floor collider, which is flat, so nothing bumps), and as on the sumo's giant record
    /// (<see cref="SumoPikapMotion"/>) every car on one is carried round with it, moved and turned by the same angle each
    /// physics step. Only bodies simulated here (not kinematic) are carried: each machine carries its own car.</item>
    /// <item>The bay on a disc turns with it: <see cref="ParkingMode"/> asks <see cref="TryPose"/> for its middle and
    /// direction now, <see cref="CarrySpeed"/> for what the disc itself adds to a parked car's speed, and hands its lit
    /// marks to <see cref="Attach"/> so they ride along.</item>
    /// <item>The show: the cars on the podiums (dressed from the library once there is one), turning; the truss rings
    /// over the islands; the banners' sway; a beam and a sign over each lit bay, as the code-built car park has.</item>
    /// </list>
    /// Set up by the editor (PrototypeBuilder.BuildParkExpo). Stays out of the mode's scoring and turns.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParkExpoRig : MonoBehaviour
    {
        [Serializable]
        public struct Table
        {
            [Tooltip("The turning disc: its model, the bay's lamp and the lit marks are under it; its forward is the bay's way in.")]
            public Transform spin;
            [Tooltip("Degrees a second; positive turns clockwise seen from above.")]
            public float degreesPerSecond;
            [Tooltip("Its angle at clock zero, degrees.")]
            public float phase;
        }

        [Serializable]
        public struct ShowCar
        {
            [Tooltip("Where the car stands (its wheels at this height).")]
            public Transform anchor;
            public Color paint;
            [Tooltip("Degrees a second it turns on its podium (0: it stands still).")]
            public float degreesPerSecond;
        }

        [Serializable]
        public struct Swing
        {
            public Transform transform;
            public float degrees, period, phase;
        }

        /// <summary>A disc's radius; a car's centre within it is carried.</summary>
        public const float TableRadius = 3.5f;

        // The car's centre is at about 0.5 m above the floor; higher than this it is in the air.
        const float CarryAbove = -0.8f, CarryBelow = 2.6f;
        const float BeamHeight = 8.4f;
        static readonly Color LitBeam = new(0.3f, 1f, 0.45f, 0.25f);

        [SerializeField] ParkingHallView hall;
        [Tooltip("The turntables: table i is bay number i of the hall (the plain bays come after them).")]
        [SerializeField] Table[] tables = Array.Empty<Table>();
        [SerializeField] ShowCar[] showCars = Array.Empty<ShowCar>();
        [Tooltip("The truss rings over the islands, turning about their own vertical.")]
        [SerializeField] Transform[] rings = Array.Empty<Transform>();
        [SerializeField] float ringDegreesPerSecond = 7f;
        [SerializeField] Swing[] banners = Array.Empty<Swing>();

        readonly Collider[] hits = new Collider[64];
        readonly System.Collections.Generic.HashSet<Rigidbody> carried = new();
        Quaternion[] ringRest = Array.Empty<Quaternion>();
        Quaternion[] showRest = Array.Empty<Quaternion>();
        Quaternion[] bannerRest = Array.Empty<Quaternion>();
        Quaternion[] tableRest = Array.Empty<Quaternion>();

        // Every machine: the beam over each lit bay (made when first lit), and their shared material.
        GameObject[] beams = Array.Empty<GameObject>();
        Material beamMaterial;
        Material[] showPaint = Array.Empty<Material>();
        bool dressed;
        float nextLibraryLook;

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): the hall, what turns and sways.</summary>
        public void Configure(ParkingHallView hall, Table[] tables, ShowCar[] showCars, Transform[] rings, Swing[] banners)
        {
            this.hall = hall;
            this.tables = tables;
            this.showCars = showCars;
            this.rings = rings;
            this.banners = banners;
        }
#endif

        /// <summary>This bay is on a turntable (it scores the turning bonus, and no car is ever left parked on it).</summary>
        public bool IsTurntable(int bay) => bay >= 0 && bay < tables.Length && tables[bay].spin;

        /// <summary>A turning bay's middle (on the disc's top) and way in, this moment; false for a plain bay.</summary>
        public bool TryPose(int bay, out Vector3 middle, out Vector3 into)
        {
            middle = into = default;
            if (!IsTurntable(bay)) return false;
            middle = tables[bay].spin.position;
            into = Angle(bay, SumoMarketHeave.Clock(false)) * RestInto(bay);
            into.y = 0f;
            into.Normalize();
            return true;
        }

        /// <summary>
        /// The speed (m/s) a car standing still on this bay's disc has anyway, from the disc alone: the speed check allows
        /// this much on top of its own. 0 off a disc.
        /// </summary>
        public float CarrySpeed(int bay, Vector3 position)
        {
            if (!IsTurntable(bay)) return 0f;
            Vector3 offset = position - tables[bay].spin.position;
            offset.y = 0f;
            return Mathf.Abs(tables[bay].degreesPerSecond) * Mathf.Deg2Rad * Mathf.Min(offset.magnitude, TableRadius);
        }

        /// <summary>The mode's marks of a turning bay ride on its disc (they keep where they are now).</summary>
        public void Attach(int bay, Transform marks)
        {
            if (marks && IsTurntable(bay)) marks.SetParent(tables[bay].spin, true);
        }

        Vector3 RestInto(int bay) => tableRest.Length > bay ? tableRest[bay] * Vector3.forward : Vector3.forward;

        Quaternion Angle(int bay, double time)
        {
            var table = tables[bay];
            return Quaternion.AngleAxis((float)((time * table.degreesPerSecond + table.phase) % 360.0), Vector3.up);
        }

        void Awake()
        {
            tableRest = new Quaternion[tables.Length];
            for (int i = 0; i < tables.Length; i++)
            {
                if (!tables[i].spin) continue;
                tableRest[i] = tables[i].spin.rotation;
                Fx.SurfaceLibrary.AttachToObject(tables[i].spin.gameObject); // its surfaces turn with it
            }
            ringRest = new Quaternion[rings.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                if (!rings[i]) continue;
                ringRest[i] = rings[i].rotation;
                Fx.SurfaceLibrary.AttachToObject(rings[i].gameObject);
            }
            showRest = new Quaternion[showCars.Length];
            showPaint = new Material[showCars.Length];
            for (int i = 0; i < showCars.Length; i++)
                if (showCars[i].anchor) showRest[i] = showCars[i].anchor.rotation;
            bannerRest = new Quaternion[banners.Length];
            for (int i = 0; i < banners.Length; i++)
            {
                if (!banners[i].transform) continue;
                bannerRest[i] = banners[i].transform.rotation;
                Fx.SurfaceLibrary.AttachToObject(banners[i].transform.gameObject);
            }
            if (hall) beams = new GameObject[hall.Bays.Length];
            ShowTurn(SumoMarketHeave.Clock(false));
        }

        void FixedUpdate() => CarryCars();

        // Everything simulated here that stands on a disc goes round with it by this step's angle.
        void CarryCars()
        {
            carried.Clear();
            for (int t = 0; t < tables.Length; t++)
            {
                var table = tables[t];
                if (!table.spin) continue;
                Vector3 middle = table.spin.position;
                var turn = Quaternion.AngleAxis(table.degreesPerSecond * Time.fixedDeltaTime, Vector3.up);
                int count = Physics.OverlapSphereNonAlloc(middle + Vector3.up * 1.2f, TableRadius + 1f, hits, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var body = hits[i].attachedRigidbody;
                    hits[i] = null;
                    if (!body || body.isKinematic || carried.Contains(body)) continue;
                    Vector3 offset = body.position - middle;
                    if (offset.y < CarryAbove || offset.y > CarryBelow) continue; // fallen off, or flying
                    if (offset.x * offset.x + offset.z * offset.z > TableRadius * TableRadius) continue;
                    carried.Add(body);
                    body.position = middle + turn * offset;
                    body.rotation = turn * body.rotation;
                }
            }
        }

        void Update()
        {
            double time = SumoMarketHeave.Clock(false);
            ShowTurn(time);
            DressShowCars();
            ShowBeams(time);
        }

        void ShowTurn(double time)
        {
            for (int i = 0; i < tables.Length; i++)
                if (tables[i].spin) tables[i].spin.rotation = Angle(i, time) * tableRest[i];

            var ringTurn = Quaternion.AngleAxis((float)(time * ringDegreesPerSecond % 360.0), Vector3.up);
            var ringBack = Quaternion.Inverse(ringTurn);
            for (int i = 0; i < rings.Length; i++)
                if (rings[i]) rings[i].rotation = (i % 2 == 0 ? ringTurn : ringBack) * ringRest[i];

            for (int i = 0; i < showCars.Length; i++)
            {
                var car = showCars[i];
                if (!car.anchor || Mathf.Approximately(car.degreesPerSecond, 0f)) continue;
                car.anchor.rotation = Quaternion.AngleAxis((float)(time * car.degreesPerSecond % 360.0), Vector3.up) * showRest[i];
            }

            for (int i = 0; i < banners.Length; i++)
            {
                var banner = banners[i];
                if (!banner.transform || banner.period <= 0f) continue;
                float swing = Mathf.Sin((float)(time / banner.period + banner.phase) * Mathf.PI * 2f) * banner.degrees;
                banner.transform.rotation = bannerRest[i] * Quaternion.AngleAxis(swing, Vector3.right);
            }
        }

        // The show cars come from the car library, as the mode's parked cars do (the same on every machine: by number).
        void DressShowCars()
        {
            if (dressed || Time.time < nextLibraryLook) return;
            nextLibraryLook = Time.time + 1f;
            var visuals = FindAnyObjectByType<CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (!library || library.Count == 0) return;
            dressed = true;
            for (int i = 0; i < showCars.Length; i++)
            {
                var car = showCars[i];
                if (!car.anchor) continue;
                int model = library.Selectable((i * 5 + 2) % library.Count);
                TrafficCar.Dress(car.anchor, library, model, car.paint, out _, out showPaint[i]);
                foreach (var collider in car.anchor.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            }
        }

        // A beam of light and the sign over each lit bay, so it shows across the whole hall.
        void ShowBeams(double time)
        {
            if (!hall || beams.Length != hall.Bays.Length) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode is ParkingMode && net.CellCount == beams.Length
                        && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            for (int i = 0; i < beams.Length; i++)
            {
                bool lit = live && net.Cell(i) == 1;
                if (lit && !beams[i]) beams[i] = MakeBeam(i);
                if (beams[i] && beams[i].activeSelf != lit) beams[i].SetActive(lit);
            }
            if (beamMaterial)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin((float)(time * 6.0 % (Mathf.PI * 2.0)));
                ArenaKit.SetColor(beamMaterial, new Color(LitBeam.r, LitBeam.g, LitBeam.b, LitBeam.a * pulse));
            }
        }

        GameObject MakeBeam(int bay)
        {
            if (!beamMaterial) beamMaterial = ArenaKit.Fade(LitBeam);
            var holder = new GameObject($"LitBeam_{bay}").transform;
            Vector3 middle = hall.transform.TransformPoint(hall.Bays[bay].position);
            holder.SetParent(IsTurntable(bay) ? tables[bay].spin : hall.transform, false);
            holder.position = IsTurntable(bay) ? tables[bay].spin.position : middle;
            var column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(column.GetComponent<Collider>());
            column.name = "Beam";
            column.transform.SetParent(holder, false);
            column.transform.localPosition = Vector3.up * BeamHeight;
            column.transform.localScale = new Vector3(2.4f, BeamHeight, 2.4f);
            var renderer = column.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = beamMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (ArenaKit.HasModel("ParkTargetSign") && ArenaKit.Model(holder, "ParkTargetSign") is { } sign)
                sign.transform.localPosition = Vector3.up * 3.5f;
            return holder.gameObject;
        }

        void OnDestroy()
        {
            if (beamMaterial) Destroy(beamMaterial);
            foreach (var paint in showPaint) if (paint) Destroy(paint);
        }
    }
}
