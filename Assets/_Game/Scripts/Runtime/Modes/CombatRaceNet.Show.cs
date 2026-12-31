using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Fx;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What a used power-up looks like on every machine, from host events; all time-driven, none of it decides anything (CombatRaceMode does)</summary>
    public partial class CombatRaceNet
    {
        static readonly Color DustColour = new(0.86f, 0.84f, 0.8f, 0.55f);
        static readonly Color OilColour = new(0.1f, 0.09f, 0.14f, 0.85f);
        /// <summary>The EMP's bolt and crackle colour: brief blue-white, whatever the HUD's colour for the power-up.</summary>
        internal static readonly Color ElectricColour = new(0.62f, 0.8f, 1f);
        /// <summary>The nitro jets' flame: a hot pale blue, not the HUD's cyan.</summary>
        static readonly Color NitroFlame = new(0.5f, 0.68f, 1f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BeatId = Shader.PropertyToID("_Beat");
        MaterialPropertyBlock ringTint, mineTint;

        void UpdateShow(float dt, float time)
        {
            UpdateKits(dt);  // first: what follows leaves the kits where they now are
            UpdateProjectiles(dt);
            UpdateDrops(dt);
            UpdateShells(dt);
            UpdateGuns(dt);
            UpdateNitros(dt);
            UpdateEmps(dt);
            UpdateTethers(dt);
            UpdateShields(time);
            UpdateRings(dt);
            UpdateSmoke(dt);
            UpdateGhosts(time);
            UpdateJumps(dt);
        }

        static bool OnRoof(WeaponType type) => type is WeaponType.Gun or WeaponType.Rocket or WeaponType.Homing
            or WeaponType.Shield or WeaponType.Shockwave or WeaponType.Emp or WeaponType.Teleport or WeaponType.Leader
            or WeaponType.Hook or WeaponType.Ghost or WeaponType.BoostThief or WeaponType.Mirror or WeaponType.Repair;

        /// <summary>Every car shows what it holds: a kit on roof or tail while the badge says so; once out of the hand it plays on (the event may trail the badge, see CombatKit.Retire)</summary>
        void UpdateKits(float dt)
        {
            bool active = Active;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                ulong id = p.NetworkObjectId;
                var type = active && p.IsInWorld ? Weapons.FromName(p.Badge) : WeaponType.None;
                kits.TryGetValue(id, out var kit);
                if (kit != null && (kit.Type != type || kit.Used || kit.Lost || kit.Gone))
                {
                    kits.Remove(id);
                    if (kit.Lost || kit.Gone) kit.Destroy();
                    else
                    {
                        kit.Retire();
                        spent.Add((id, kit));
                    }
                    kit = null;
                }
                if (kit == null && type != WeaponType.None)
                {
                    kit = KitOn(p, type);
                    if (kit != null) kits[id] = kit;
                }
                if (kit == null) continue;
                // not yet shown: waits as long as the kit before it needs (a late event can set that one playing after this was made)
                if (kit.Waiting) kit.Wait(BusyOn(id, kit.OnRoof));
                kit.Tick(dt, AimYaw(p, kit));
            }

            for (int i = spent.Count - 1; i >= 0; i--)
            {
                var (id, kit) = spent[i];
                if (!kit.Lost && !kit.Gone)
                {
                    var car = Find(id);
                    kit.Tick(dt, car ? AimYaw(car, kit) : null);
                }
                if (!kit.Lost && !kit.Gone) continue;
                kit.Destroy();
                spent.RemoveAt(i);
            }

            List<ulong> left = null;
            foreach (var pair in kits)
                if (pair.Value.Lost || !Find(pair.Key)) (left ??= new List<ulong>()).Add(pair.Key);
            if (left != null)
                foreach (ulong id in left)
                {
                    kits[id].Destroy();
                    kits.Remove(id);
                }
        }

        const string KitName = "Kit_";

        /// <summary>The kit for type on car's body (leans with it): at the roof's top centre (the bonnet's, under a hat) or tail top;
        /// shows once the previous kit on that spot is out of the way</summary>
        CombatKit KitOn(NetworkPlayer car, WeaponType type)
        {
            var body = car.transform.Find("Body");
            if (!body) return null;
            var bounds = BodyBounds(car);
            bool roof = OnRoof(type);
            Vector3 spot = !roof ? new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.1f, bounds.min.z + 0.05f)
                : car.Hat >= 0 ? Bonnet(car, bounds)
                : new Vector3(bounds.center.x, bounds.max.y - 0.02f, bounds.center.z - bounds.extents.z * 0.1f);

            var holder = new GameObject($"{KitName}{type}").transform;
            holder.SetParent(body, false);
            holder.SetPositionAndRotation(car.transform.TransformPoint(spot), car.transform.rotation);
            int index = (int)type - 1;
            var model = index >= 0 && index < MountModels.Length ? Model(Weapon(MountModels[index]), "Turn") : null;
            if (!model) model = StandInKit(type);
            model.transform.SetParent(holder, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            var kit = new CombatKit(type, holder, model.transform, roof);
            kit.Wait(BusyOn(car.NetworkObjectId, roof));
            return kit;
        }

        static readonly Dictionary<Mesh, float> BonnetTops = new();

        /// <summary>The bonnet's top in the middle (car frame): the highest point of the body a third of the way back from the nose.</summary>
        static Vector3 Bonnet(NetworkPlayer car, Bounds bounds)
        {
            float z = bounds.max.z - bounds.size.z * 0.26f;
            float top = float.NegativeInfinity;
            var body = car.transform.Find("Body");
            if (body)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!CarVisuals.IsShell(r.name) || !r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                    var mesh = filter.sharedMesh;
                    var toCar = car.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    // cached per mesh as an offset from its own middle: the same mesh is the same shape on every car, whatever body is behind it
                    float middle = toCar.MultiplyPoint3x4(mesh.bounds.center).y;
                    if (BonnetTops.TryGetValue(mesh, out float rise))
                    {
                        top = Mathf.Max(top, middle + rise);
                        continue;
                    }
                    float found = float.NegativeInfinity;
                    foreach (var v in mesh.vertices)
                    {
                        var p = toCar.MultiplyPoint3x4(v);
                        if (Mathf.Abs(p.z - z) < bounds.size.z * 0.08f && Mathf.Abs(p.x - bounds.center.x) < bounds.extents.x * 0.35f)
                            found = Mathf.Max(found, p.y);
                    }
                    if (found > float.NegativeInfinity)
                    {
                        BonnetTops[mesh] = found - middle;
                        top = Mathf.Max(top, found);
                    }
                }
            if (top == float.NegativeInfinity) top = bounds.center.y + bounds.extents.y * 0.25f;
            return new Vector3(bounds.center.x, top - 0.02f, z);
        }

        /// <summary>How long (s) the roof (or the tail) of <paramref name="car"/> is still taken by a kit playing out.</summary>
        float BusyOn(ulong car, bool roof)
        {
            float busy = 0f;
            foreach (var (id, old) in spent)
                if (id == car && old.OnRoof == roof) busy = Mathf.Max(busy, old.Busy);
            return busy;
        }

        /// <summary>The kit car used for type: the one in hand or that just left it (badge before event); null if none (a stand-in).</summary>
        CombatKit KitFor(ulong car, WeaponType type)
        {
            if (kits.TryGetValue(car, out var kit) && kit.Type == type && !kit.Used && !kit.Gone && !kit.Lost)
            {
                // still waiting for its spot: needed now, so the one before it makes way
                if (kit.Waiting)
                    foreach (var (id, old) in spent)
                        if (id == car && old.OnRoof == kit.OnRoof) old.Hurry();
                return kit;
            }
            foreach (var (id, old) in spent)
                if (id == car && old.Type == type && !old.Used && !old.Gone && !old.Lost) return old;
            return null;
        }

        static bool Alive(CombatKit kit) => kit != null && !kit.Gone && !kit.Lost;

        /// <summary>Where an aiming kit looks now (degrees off the nose): held, at the car it would hit; the gun, its whole burst, at its target; null: nothing.</summary>
        float? AimYaw(NetworkPlayer car, CombatKit kit)
        {
            if (!CombatKit.Turns(kit.Type)) return null;
            if (kit.Used)
            {
                if (kit.Type != WeaponType.Gun) return null;
                foreach (var g in guns)
                {
                    if (g.kit != kit || g.left <= 0f) continue;
                    var target = Find(g.target);
                    if (target) return YawTo(car, target.transform.position);
                }
                return null;
            }
            // a straight rocket goes where the car points; its pod does not pretend otherwise
            if (!Weapons.NeedsTarget(kit.Type, out float range, out float cone)) return null;
            var aim = FindTarget(NetworkPlayer.All, car, Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), range, cone);
            return aim ? Mathf.Clamp(YawTo(car, aim.transform.position), -60f, 60f) : null;
        }

        static float YawTo(NetworkPlayer car, Vector3 point)
        {
            Vector3 local = car.transform.InverseTransformPoint(point);
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        static float YawOf(NetworkPlayer car, Vector3 direction)
        {
            Vector3 local = car.transform.InverseTransformDirection(direction);
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void LaunchRpc(int id, byte kind, Vector3 position, Vector3 velocity, ulong target, ulong shooter, bool turned)
        {
            var type = (WeaponType)kind;
            var colour = Weapons.Color(type);
            bool leader = type == WeaponType.Leader;
            var view = new ProjectileView { kind = type, position = position, velocity = velocity, target = target, shooter = shooter };
            var go = Model(Weapon(type == WeaponType.Homing || leader ? "HomingRocket" : "Rocket"), $"Projectile_{id}");
            if (go)
            {
                // bigger than life to read at speed and distance (leader missile bigger still)
                view.size = RocketScale * (leader ? 1.35f : 1f);
            }
            else
            {
                go = Shape(PrimitiveType.Capsule, $"Projectile_{id}", colour, new Vector3(0.5f, 1.1f, 0.5f));
                go.transform.GetChild(0).localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            view.go = go;
            FlySound(go, leader);
            var exhaust = FxEmitters.RocketExhaust(go.transform, Vector3.back * 0.55f, colour, leader ? 1.3f : 1f);
            if (exhaust)
            {
                var light = exhaust.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = Color.Lerp(colour, new Color(1f, 0.6f, 0.25f), 0.5f);
                light.range = 9f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
            }

            // out of the launcher on the car: drawn from its muzzle, joins its true path in a blink (Fly)
            Vector3 from = position;
            var car = Find(shooter);
            var kit = car && !turned ? KitFor(shooter, type) : null;
            if (kit != null)
            {
                kit.Use(YawOf(car, velocity));
                from = kit.Muzzle();
                view.lead = from - position;
            }
            projectiles[id] = view;
            Fly(view, velocity, 0f);

            SoundBank.PlayAt(LaunchSound(type), from, 0.9f);
            if (turned)
            {
                FxBursts.Glint(position, 2.4f);
                FlashGuard(shooter);
                return;
            }
            // the kit fires its own muzzle flash and smoke; without one, the rocket leaves with a bang
            if (kit == null) FxBursts.Muzzle(from, velocity, 0.8f);
            if (car && car == NetworkPlayer.Local) CameraShake.Push(-velocity, leader ? 0.16f : 0.1f);
        }

        // its motor for as long as it flies: heard coming from behind, and dropping in pitch as it passes
        static void FlySound(GameObject go, bool leader)
        {
            var clip = leader ? SoundBank.LeaderFly : SoundBank.RocketFly;
            if (!clip) return;
            var source = go.AddComponent<AudioSource>();
            SoundBank.Configure3D(source);
            source.clip = clip;
            source.loop = true;
            source.dopplerLevel = 0.8f;
            source.minDistance = leader ? 9f : 5f;
            source.maxDistance = leader ? 170f : 80f;
            source.volume = (leader ? 0.9f : 0.55f) * Core.GameSettings.EffectsVolume;
            source.pitch = Random.Range(0.95f, 1.05f);
            source.time = Random.value * clip.length * 0.9f;
            source.Play();
        }

        void UpdateProjectiles(float dt)
        {
            List<int> finished = null;
            foreach (var pair in projectiles)
            {
                var p = pair.Value;
                if (!p.go) { (finished ??= new List<int>()).Add(pair.Key); continue; }
                p.age += dt;
                bool leader = p.kind == WeaponType.Leader;
                var target = p.kind == WeaponType.Homing || leader ? Find(p.target) : null;
                Vector3 before = p.position, was = p.velocity;
                if (leader && target) p.velocity = was.normalized * Weapons.LeaderPace(p.age, Vector3.Distance(before, target.transform.position));
                Step(ref p.position, ref p.velocity, target ? AimPoint(target) : (Vector3?)null, dt, out bool hitWorld, out _);
                if (leader && hitWorld) p.position = before + p.velocity * dt;
                Fly(p, was, dt);
                if (p.age > (leader ? Weapons.LeaderLife : Weapons.HomingLife) + 1f)
                {
                    DestroyProjectile(p.go);
                    (finished ??= new List<int>()).Add(pair.Key);
                }
            }
            if (finished != null)
                foreach (int id in finished) projectiles.Remove(id);
        }

        /// <summary>How a rocket is drawn on its path: slides from the launcher to its true spot; straight spins, homing corkscrews, leader rolls and throbs. was: velocity before this frame's turn</summary>
        void Fly(ProjectileView p, Vector3 was, float dt)
        {
            if (p.velocity.sqrMagnitude < 0.01f) return;
            var look = Quaternion.LookRotation(p.velocity);
            Vector3 at = p.position + p.lead * (1f - CombatKit.OutCubic(p.age / 0.22f));
            float size = p.size * Mathf.LerpUnclamped(0.4f, 1f, CombatKit.OutBack(Mathf.Clamp01(p.age / 0.2f)));
            switch (p.kind)
            {
                case WeaponType.Homing:
                {
                    float turning = dt > 0f ? Vector3.SignedAngle(was, p.velocity, Vector3.up) / dt : 0f;
                    p.roll = Mathf.Lerp(p.roll, Mathf.Clamp(-turning * 0.6f, -55f, 55f), 1f - Mathf.Exp(-dt * 7f));
                    float swing = p.age * 11f, wide = 0.16f * Mathf.Clamp01(p.age / 0.3f);
                    at += look * new Vector3(Mathf.Cos(swing), Mathf.Sin(swing), 0f) * wide;
                    break;
                }
                case WeaponType.Leader:
                    p.roll = Mathf.Repeat(p.roll + 200f * dt, 360f);
                    size *= 1f + 0.07f * Mathf.Sin(p.age * 13f);
                    break;
                default:
                    p.roll = Mathf.Repeat(p.roll + 900f * dt, 360f);
                    break;
            }
            p.go.transform.SetPositionAndRotation(at, look * Quaternion.Euler(0f, 0f, p.roll));
            p.go.transform.localScale = Vector3.one * size;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ExplodeRpc(int id, Vector3 point, float size)
        {
            var kind = WeaponType.None;
            if (projectiles.Remove(id, out var view))
            {
                kind = view.kind;
                DestroyProjectile(view.go);
            }
            if (drops.Remove(id, out var drop))
            {
                if (drop.go) Destroy(drop.go);
                if (kind == WeaponType.None) kind = WeaponType.Mine;
            }
            if (fakes.Remove(id, out var fake))
            {
                if (fake.root) Destroy(fake.root);
                kind = WeaponType.FakeBox;
            }
            Blast(point, size, kind);
        }

        /// <summary>Something went off: fireball, a ring of light, its own extras (leader's second ring, fake box's yellow burst, mine's dirt); shields and mirrors nearby flash</summary>
        void Blast(Vector3 point, float size, WeaponType kind)
        {
            // the explosion brings its own shockwave, dust and scorch: no extra glow ring; what tells them apart is what each is made of
            switch (kind)
            {
                case WeaponType.Leader:
                    // the big one: blast, then a smaller one a beat later off to the side
                    FxBursts.Explosion(point, size * 1.15f);
                    Vector3 second = point + Vector3.ProjectOnPlane(Random.onUnitSphere, Vector3.up).normalized * size * 0.35f;
                    FxBursts.After(Random.Range(0.12f, 0.18f), () => FxBursts.Explosion(second, size * 0.55f));
                    break;
                case WeaponType.FakeBox:
                    FxBursts.Explosion(point, size, MysteryColour);
                    break;
                case WeaponType.Mine:
                    FxBursts.Explosion(point, size);
                    FxBursts.Kick(point, size * 0.8f);
                    break;
                default:
                    FxBursts.Explosion(point, size);
                    break;
            }
            SoundBank.PlayAt(BlastSound(kind), point, Mathf.Clamp01(0.4f + size * 0.08f));
            ShakeIfNear(point, 25f, 0.6f);
            if (FlashGuardsNear(point, 6f)) SoundBank.PlayAt(SoundBank.ShieldBlock, point, 1f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RemoveShotRpc(int id)
        {
            // turned back by a mirror: gone in a silver flash against its bubble (the way back is a new rocket)
            if (!projectiles.Remove(id, out var view)) return;
            FxBursts.Glint(view.position, 3f);
            FlashGuardsNear(view.position, 8f);
            SoundBank.PlayAt(SoundBank.MirrorDeflect, view.position, 0.9f);
            DestroyProjectile(view.go);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RetargetRpc(int id, ulong target)
        {
            if (projectiles.TryGetValue(id, out var view)) view.target = target;
        }

        const float MineToss = 0.32f, BoxToss = 0.45f, LeaveTime = 0.25f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void DropRpc(int id, byte kind, Vector3 position, Quaternion rotation, ulong user)
        {
            var type = (WeaponType)kind;
            var kit = Find(user) ? KitFor(user, type) : null;
            kit?.Use();
            Vector3 from = kit != null ? kit.Muzzle() : position + Vector3.up * 0.8f;
            switch (type)
            {
                case WeaponType.Smoke:
                    SmokeCloud(id, position, from);
                    return;
                case WeaponType.FakeBox:
                    FakeBox(id, position, from);
                    return;
            }
            bool mine = type == WeaponType.Mine;
            var go = Model(Weapon(mine ? "Mine" : "OilSlick"), $"Drop_{id}");
            bool modelled = go;
            if (!go)
            {
                go = mine
                    ? Shape(PrimitiveType.Cylinder, $"Drop_{id}", Weapons.Color(type), new Vector3(0.9f, 0.12f, 0.9f), 0.12f)
                    : Shape(PrimitiveType.Cylinder, $"Drop_{id}", Weapons.Color(type), new Vector3(Weapons.OilRadius * 2f, 0.01f, Weapons.OilRadius * 2f), 0.04f);
            }
            var view = new DropView { go = go, kind = type, from = from, to = position, rotation = rotation };
            if (!mine) view.oil = OilSlick.Dress(go);
            else if (modelled && MineMaterial() is { } casing)
            {
                view.mine = go.GetComponentsInChildren<Renderer>();
                foreach (var r in view.mine) r.sharedMaterial = casing;
            }
            drops[id] = view;
            Lie(view, 0f);
            SoundBank.PlayAt(mine ? SoundBank.MineDrop : SoundBank.OilDrop, from, 0.8f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RemoveDropRpc(int id)
        {
            if (drops.Remove(id, out var drop))
            {
                drop.leaving = 0f;
                leaving.Add(drop);
            }
            if (smokes.Remove(id, out var smoke) && smoke.go) FxEmitters.Release(smoke.go, 4.5f);
            if (fakes.Remove(id, out var fake) && fake.root)
            {
                FxBursts.Fizzle(fake.root.transform.position, MysteryColour);
                Destroy(fake.root);
            }
        }

        void UpdateDrops(float dt)
        {
            foreach (var d in drops.Values) Lie(d, dt);
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                var d = leaving[i];
                d.leaving += dt;
                if (d.go && d.leaving < LeaveTime)
                {
                    Lie(d, dt);
                    continue;
                }
                if (d.go) Destroy(d.go);
                leaving.RemoveAt(i);
            }
        }

        /// <summary>A frame of a mine or slick: mine tossed from the rack, arms (as on the host) with a red blink, then ticks; oil gushes, spreads, shivers when a car spins (OilSpinRpc)</summary>
        void Lie(DropView d, float dt)
        {
            if (!d.go) return;
            d.age += dt;
            var t = d.go.transform;
            float left = d.leaving < 0f ? 1f : 1f - CombatKit.InOut(d.leaving / LeaveTime);
            if (d.kind == WeaponType.Mine)
            {
                if (d.age < MineToss)
                {
                    float k = d.age / MineToss;
                    t.SetPositionAndRotation(Vector3.Lerp(d.from, d.to, k) + Vector3.up * (0.9f * 4f * k * (1f - k)),
                        d.rotation * Quaternion.Euler(-540f * (1f - k), 0f, 0f));
                    t.localScale = Vector3.one * Mathf.Max(0.01f, Mathf.Lerp(0.35f, 1f, k) * left);
                    MineBeat(d, dt, false);
                    return;
                }
                if (!d.landed)
                {
                    d.landed = true;
                    if (!FxBursts.Kick(d.to, 1.2f)) FxBursts.Dust(d.to, 1.8f, DustColour);
                }
                float squash = 0.3f * CombatKit.Punch(d.age - MineToss, 0.22f, 9f);
                float hop = 0f, swell = 1f;
                float since = d.age - Weapons.MineArm;
                if (since >= 0f)
                {
                    if (!d.armed)
                    {
                        d.armed = true;
                        if (d.leaving < 0f)
                        {
                            SoundBank.PlayAt(SoundBank.MineArm, d.to, 0.6f);
                            FxBursts.Pop(d.to + Vector3.up * 0.3f, 0.9f, new Color(1f, 0.2f, 0.15f), withRing: false);
                        }
                    }
                    hop = 0.22f * CombatKit.Bump(since, 0.24f);
                    swell = 1f + 0.22f * CombatKit.Punch(since, 0.2f, 10f) + 0.07f * CombatKit.Bump(Mathf.Repeat(since, 1.1f), 0.14f);
                }
                MineBeat(d, dt, since >= 0f && d.leaving < 0f);
                t.SetPositionAndRotation(d.to + d.rotation * Vector3.up * hop, d.rotation);
                t.localScale = new Vector3(1f + 0.6f * squash, 1f - squash, 1f + 0.6f * squash) * Mathf.Max(0.01f, swell * left);
                return;
            }

            // oil: three gouts from the tap, then the slick
            const float Pour = 0.1f;
            while (d.gushes < 3 && d.age >= 0.03f * (d.gushes + 1))
            {
                d.gushes++;
                Vector3 at = Vector3.Lerp(d.from, d.to, d.gushes / 4f);
                if (GroundBelow(at, 4f, out float ground)) at.y = ground + 0.1f;
                FxBursts.Splash(at, 0.6f + 0.25f * d.gushes, OilColour);
            }
            if (!d.landed && d.age >= Pour)
            {
                d.landed = true;
                FxBursts.Splash(d.to + Vector3.up * 0.1f, 1.6f, OilColour);
            }
            float spread = d.age < Pour ? 0.04f : Mathf.Max(0.04f, CombatKit.OutBack(Mathf.Clamp01((d.age - Pour) / 0.5f)));
            if (d.rippled >= 0f) spread *= 1f + 0.07f * CombatKit.Punch(d.age - d.rippled, 0.24f, 7f);
            spread = Mathf.Max(0.01f, spread * left);
            t.SetPositionAndRotation(d.to, d.rotation);
            t.localScale = new Vector3(spread, 1f, spread);
            OilSlick.Set(d.oil, d.to, Weapons.OilRadius * spread, d.rippled >= 0f ? d.age - d.rippled : -1f);
        }

        // the mine's warning light: dark until armed, then beating, slow with the road clear and quicker the nearer a car is
        void MineBeat(DropView d, float dt, bool armed)
        {
            if (d.mine == null) return;
            float glow = 0f;
            if (armed)
            {
                float nearest = 1e6f;
                foreach (var car in CarController.All)
                    if (car && car.IsInWorld) nearest = Mathf.Min(nearest, (car.transform.position - d.to).sqrMagnitude);
                float near = 1f - Mathf.Clamp01((Mathf.Sqrt(nearest) - 5f) / 20f);
                d.beat = Mathf.Repeat(d.beat + dt * Mathf.Lerp(0.9f, 7f, near * near), 1f);
                glow = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(d.beat * Mathf.PI * 2f), 5f);
            }
            mineTint ??= new MaterialPropertyBlock();
            mineTint.SetFloat(BeatId, glow);
            foreach (var r in d.mine)
                if (r) r.SetPropertyBlock(mineTint);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void OilSpinRpc(ulong player)
        {
            var car = Find(player);
            if (!car) return;
            SoundBank.PlayAt(SoundBank.OilSpin, car.transform.position, 0.9f);
            FxBursts.Splash(car.transform.position + Vector3.up * 0.3f, 1.8f, OilColour);
            // the spun driver's own glass takes some of it
            if (car == NetworkPlayer.Local) ScreenFeel.Oil();
            DropView slick = null;
            float nearest = Weapons.OilRadius + 3f;
            foreach (var d in drops.Values)
            {
                if (d.kind != WeaponType.Oil) continue;
                float distance = Vector3.Distance(d.to, car.transform.position);
                if (distance >= nearest) continue;
                nearest = distance;
                slick = d;
            }
            if (slick != null) slick.rippled = slick.age;
        }

        /// <summary>A grey cloud behind the car that laid it: three growing puffs from the kit's stacks, then billowing until the host takes it away.</summary>
        void SmokeCloud(int id, Vector3 centre, Vector3 from)
        {
            var go = new GameObject($"Drop_{id}");
            go.transform.SetParent(Root, false);
            go.transform.position = centre;
            SmokeParticles(go, centre);
            smokes[id] = new SmokeView { go = go, centre = centre };
            SoundBank.PlayAt(SoundBank.SmokeDrop, from, 0.8f);
            for (int i = 1; i <= 3; i++)
            {
                Vector3 at = Vector3.Lerp(from, centre + Vector3.up * 1.2f, i / 4f);
                float size = 1.6f + 1.1f * i;
                FxBursts.After(0.07f * i, () => FxBursts.Dust(at, size, new Color(0.62f, 0.63f, 0.66f, 0.7f)));
            }
        }

        /// <summary>Clouds billow and thin at the end; a car in one sees grey a moment after leaving (smokeAmount, drawn by the HUD).</summary>
        void UpdateSmoke(float dt)
        {
            float time = Time.time;
            var local = NetworkPlayer.Local;
            List<int> over = null;
            foreach (var pair in smokes)
            {
                var v = pair.Value;
                v.age += dt;
                // the host removes a cloud when its life is up; one it never did (it left) thins out itself
                if (!v.go || v.age > Weapons.SmokeLife + 3f)
                {
                    (over ??= new List<int>()).Add(pair.Key);
                    continue;
                }
                float grow = Mathf.SmoothStep(0.3f, 1f, Mathf.Clamp01(v.age / 0.8f));
                float thick = Mathf.Clamp01(v.age / 0.3f) * Mathf.Clamp01((Weapons.SmokeLife - v.age) / 2f);
                if (!local || !local.IsInWorld || thick <= 0.28f || IsGhost(local, time)) continue;
                Vector3 to = local.transform.position - v.centre;
                if (new Vector2(to.x, to.z).magnitude < Weapons.SmokeRadius * grow && Mathf.Abs(to.y) < 5f)
                    blindUntil = time + Weapons.SmokeBlind;
            }
            if (over != null)
                foreach (int id in over)
                {
                    if (smokes[id].go) FxEmitters.Release(smokes[id].go, 4.5f);
                    smokes.Remove(id);
                }
            float want = time < blindUntil ? 1f : 0f;
            // into the grey quickly, out of it slowly
            smokeAmount = Mathf.MoveTowards(smokeAmount, want, dt * (want > smokeAmount ? 4f : 0.9f));
        }

        /// <summary>A trap laid as a "?" box: tossed off the kit's fork (TossIn), then bobs, spins and shimmers like a real one and goes off like a mine.</summary>
        void FakeBox(int id, Vector3 position, Vector3 from)
        {
            var view = new PickupView { home = position, type = WeaponType.None, from = from, tossed = 0f };
            view.root = new GameObject($"Drop_{id}");
            view.root.transform.SetParent(Root, false);
            view.root.transform.position = from;
            view.root.transform.localScale = Vector3.one * 0.24f;
            view.spin = new GameObject("Spin").transform;
            view.spin.SetParent(view.root.transform, false);
            Dress(view);
            fakes[id] = view;
            SoundBank.PlayAt(SoundBank.FakeBoxDrop, from, 0.7f);
        }

        /// <summary>A fake box on its way from the car to its spot (after Hover put it there): lobbed in an arc, growing to a box's size, landing with a swell and a blink</summary>
        void TossIn(PickupView view, float dt)
        {
            if (view.tossed < 0f) return;
            bool flying = view.tossed < BoxToss;
            view.tossed += dt;
            var t = view.root.transform;
            float k = Mathf.Clamp01(view.tossed / BoxToss);
            if (k < 1f)
            {
                t.position = Vector3.Lerp(view.from, t.position, k) + Vector3.up * (1.1f * 4f * k * (1f - k));
                t.localScale = Vector3.one * Mathf.Lerp(0.24f, 1f, k * k);
                view.spin.localRotation = Quaternion.Euler(0f, 900f * (1f - k) * (1f - k), 0f) * view.spin.localRotation;
                return;
            }
            if (flying)
            {
                FxBursts.Pop(view.home, 1.6f, MysteryColour, withRing: false);
                FxBursts.Kick(view.home, 1f);
            }
            float since = view.tossed - BoxToss;
            t.localScale = Vector3.one * (1f + 0.25f * CombatKit.Punch(since, 0.24f, 8f));
            if (since < 0.7f) return;
            t.localScale = Vector3.one;
            view.tossed = -1f;
        }

        const float BulletSpeed = 170f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void GunRpc(ulong shooter, ulong target, bool backward)
        {
            var car = Find(shooter);
            var kit = car ? KitFor(shooter, WeaponType.Gun) : null;
            kit?.Use(backward ? 180f : 0f);
            guns.Add(new GunView { shooter = shooter, target = target, backward = backward, left = Weapons.GunTime, kit = kit, nextShot = 0.15f });
            if (car) SoundBank.PlayAt(SoundBank.GunSpinUp, car.transform.position, 0.7f);
        }

        void UpdateGuns(float dt)
        {
            for (int i = guns.Count - 1; i >= 0; i--)
            {
                var g = guns[i];
                g.left -= dt;
                var shooter = Find(g.shooter);
                if (g.left <= 0f || !shooter)
                {
                    guns.RemoveAt(i);
                    continue;
                }
                g.nextShot -= dt;
                if (g.nextShot > 0f) continue;
                g.nextShot = Weapons.GunTick;
                var target = Find(g.target);
                Vector3 along = shooter.transform.forward * (g.backward ? -1f : 1f);
                Vector3 muzzle = Alive(g.kit) ? g.kit.Muzzle() : shooter.transform.position + Vector3.up * 1.6f + along * 1.5f;
                // a rocket in the line of fire takes the rounds first (as on the host: CombatRaceMode.ShotInSights)
                var rocket = RocketInSights(shooter, g.backward);
                Vector3 to = rocket != null ? rocket.position + Random.insideUnitSphere * 0.3f
                    : target ? AimPoint(target) + Random.insideUnitSphere * 0.7f
                    : muzzle + along * Weapons.GunRange;
                FxBursts.Tracer(muzzle, to, Weapons.Color(WeaponType.Gun), BulletSpeed, true);
                g.kit?.Shot();
                SoundBank.PlayAt(SoundBank.Gunshot, muzzle, 0.45f);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ShieldRpc(ulong player, float seconds) => Guard(player, seconds, WeaponType.Shield);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MirrorRpc(ulong player, float seconds) => Guard(player, seconds, WeaponType.Mirror);

        /// <summary>A bubble round the car, the shield's or the mirror's fuller silver one: the kit lets it go, it swells with a flash, a ring runs out under it.</summary>
        void Guard(ulong player, float seconds, WeaponType kind)
        {
            var car = Find(player);
            if (!car) return;
            bool mirror = kind == WeaponType.Mirror;
            var colour = Weapons.Color(kind);
            KitFor(player, kind)?.Use();
            // the car as it now stands, bumpers and wing with it: a long one's tail stuck out of a bubble of one size
            if (!CarShell.TryBounds(car.transform, KitName, out var body)) body = BodyBounds(car);
            var bubble = FxShieldBubble.Create(car.transform, body.center, FxShieldBubble.Around(body.size),
                mirror ? Color.Lerp(colour, Color.white, 0.5f) : colour, mirror ? 0.14f : 0.06f);
            shields.Add(new ShieldView { go = bubble ? bubble.gameObject : null, player = player, until = Time.time + seconds, seconds = seconds, kind = kind });
            // the bubble is the read; the air it shoves aside kicks the road's dust out round the car
            FxBursts.Kick(car.transform.position, 2.2f);
            SoundBank.PlayAt(mirror ? SoundBank.MirrorOn : SoundBank.ShieldUp, car.transform.position, 0.9f);
        }

        void UpdateShields(float time)
        {
            for (int i = shields.Count - 1; i >= 0; i--)
            {
                var s = shields[i];
                var owner = Find(s.player);
                float left = s.until - time;
                if (owner && left > 0f)
                {
                    if (s.warned < 2 && left < 0.7f - 0.3f * s.warned)
                    {
                        s.warned++;
                        if (s.go && s.go.TryGetComponent(out FxShieldBubble flicker)) flicker.Flash();
                    }
                    continue;
                }
                if (owner) SoundBank.PlayAt(s.kind == WeaponType.Mirror ? SoundBank.MirrorOff : SoundBank.ShieldOff, owner.transform.position, 0.7f);
                if (s.go && s.go.TryGetComponent(out FxShieldBubble bubble)) bubble.Drop();
                else if (s.go) Destroy(s.go);
                shields.RemoveAt(i);
            }
        }

        /// <summary>The bubble(s) on <paramref name="player"/> flash: something just broke on them.</summary>
        bool FlashGuard(ulong player)
        {
            bool any = false;
            float time = Time.time;
            foreach (var s in shields)
            {
                if (s.player != player || time >= s.until) continue;
                any = true;
                if (s.go && s.go.TryGetComponent(out FxShieldBubble bubble)) bubble.Flash();
            }
            return any;
        }

        /// <summary>Every shield or mirror up on a car within <paramref name="range"/> of <paramref name="point"/> flashes.</summary>
        bool FlashGuardsNear(Vector3 point, float range)
        {
            bool any = false;
            float time = Time.time;
            foreach (var s in shields)
            {
                if (time >= s.until) continue;
                var car = Find(s.player);
                if (!car || (car.transform.position - point).sqrMagnitude > range * range) continue;
                any = true;
                if (s.go && s.go.TryGetComponent(out FxShieldBubble bubble)) bubble.Flash(point);
            }
            return any;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ShockRpc(Vector3 position, ulong user)
        {
            var colour = Weapons.Color(WeaponType.Shockwave);
            if (Find(user)) KitFor(user, WeaponType.Shockwave)?.Use();
            // one pale ring over the road out to the push reach, and the road's dust blown flat under it
            Vector3 low = position + Vector3.up * 0.4f;
            Ring(low, Quaternion.identity, Weapons.ShockRadius * 2f, 0.4f, Color.Lerp(colour, Color.white, 0.35f) * 0.8f);
            if (!FxBursts.Kick(position, Weapons.ShockRadius * 0.45f))
                FxBursts.Dust(position + Vector3.up * 0.2f, Weapons.ShockRadius, new Color(0.85f, 0.83f, 0.8f, 0.5f));
            SoundBank.PlayAt(SoundBank.Shockwave, position, 0.9f);
            ShakeIfNear(position, 20f, 0.5f);
        }

        const float NitroTime = 1.4f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void NitroRpc(ulong player)
        {
            var car = Find(player);
            if (!car) return;
            var kit = KitFor(player, WeaponType.Nitro);
            kit?.Use();
            SoundBank.PlayAt(SoundBank.Nitro, car.transform.position, 0.9f);
            if (car == NetworkPlayer.Local) CameraShake.Rumble(0.4f, 1.2f);
            var bounds = BodyBounds(car);
            var colour = NitroFlame;
            var flames = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = kit != null ? car.transform.InverseTransformPoint(kit.Muzzle(i))
                    : new Vector3(bounds.center.x + (i == 0 ? -0.35f : 0.35f) * bounds.extents.x, bounds.min.y + 0.35f, bounds.min.z - 0.1f);
                flames[i] = FxEmitters.Jet(car.transform, at, colour);
            }
            nitros.Add(new NitroView { car = car.transform, flames = flames });
            // jets read on their own; the shove shows as road dust blown back off the tail
            FxBursts.Kick(car.transform.TransformPoint(new Vector3(0f, 0f, bounds.min.z - 0.8f)), 1.6f);
        }

        void UpdateNitros(float dt)
        {
            for (int i = nitros.Count - 1; i >= 0; i--)
            {
                var n = nitros[i];
                n.age += dt;
                if (!n.car || n.age > NitroTime)
                {
                    foreach (var f in n.flames) FxEmitters.Release(f, 0.5f);
                    nitros.RemoveAt(i);
                    continue;
                }
                float strength = Mathf.Clamp01(n.age / 0.08f) * (1f - CombatKit.InOut((n.age - 0.85f) / (NitroTime - 0.85f)));
                foreach (var f in n.flames) FxEmitters.SetStrength(f, strength);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RepairRpc(ulong player)
        {
            var car = Find(player);
            if (!car) return;
            KitFor(player, WeaponType.Repair)?.Use();
            // the body itself is mended by NetworkPlayer.MakeWhole; this is what is seen and heard of it
            if (car.TryGetComponent(out CarDamage damage)) damage.ShowMend();
            SoundBank.PlayAt(SoundBank.Repair, car.transform.position, 0.95f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void JumpRpc(ulong player)
        {
            var car = Find(player);
            if (!car) return;
            KitFor(player, WeaponType.Jump)?.Use();
            Vector3 ground = car.transform.position + Vector3.up * 0.2f;
            if (!FxBursts.Kick(ground, 2.6f)) FxBursts.Dust(ground, 4f, DustColour);
            SoundBank.PlayAt(SoundBank.Jump, car.transform.position, 0.9f);
            if (car.TryGetComponent(out CarController controller)) jumps.Add(new JumpView { car = controller });
            if (car == NetworkPlayer.Local) CameraShake.Hit(0.15f);
        }

        void UpdateJumps(float dt)
        {
            for (int i = jumps.Count - 1; i >= 0; i--)
            {
                var j = jumps[i];
                j.age += dt;
                if (!j.car || j.age > 5f) { jumps.RemoveAt(i); continue; }
                // off the ground first (a moment's grace), then the first wheel touching down: dust and a ring
                if (j.age < 0.35f || j.car.GroundedWheelCount == 0) continue;
                Vector3 ground = j.car.transform.position + Vector3.up * 0.2f;
                SoundBank.PlayAt(SoundBank.JumpLand, ground, 0.9f);
                if (!FxBursts.Kick(ground, 3f)) FxBursts.Dust(ground, 4.5f, DustColour);
                jumps.RemoveAt(i);
            }
        }

        const float EmpArcTime = 0.45f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void EmpRpc(ulong shooter, ulong target, bool backward, bool struck, ulong user)
        {
            var from = Find(shooter);
            if (!from) return;
            var colour = ElectricColour;
            var victim = Find(target);
            var caster = Find(user);
            // off a mirror the bolt starts at the mirrored car (shooter); the kit that fired is still the user's
            bool mirrored = user != shooter;
            var kit = caster ? KitFor(user, WeaponType.Emp) : null;
            var aimedAt = mirrored ? from : victim;
            kit?.Use(aimedAt ? YawTo(caster, aimedAt.transform.position) : backward ? 180f : 0f);
            if (mirrored && caster)
            {
                // out to the mirror, which flashes and sends it straight back
                var library = FxLibrary.Instance;
                var beam = library ? library.Get(FxKind.Beam) : null;
                if (beam) FxBolt.Strike(AimPoint(from), kit != null ? kit.Muzzle() : AimPoint(caster), 0.6f, colour, beam, 0.2f);
                FlashGuard(shooter);
                SoundBank.PlayAt(SoundBank.MirrorDeflect, from.transform.position, 0.8f);
            }

            emps.Add(new EmpView
            {
                arc = Line("EmpArc", 12, colour, beam: true), shooter = shooter, target = target, backward = backward,
                kit = mirrored ? null : kit, bends = new Vector3[12],
            });
            SoundBank.PlayAt(SoundBank.EmpFire, (caster ? caster : from).transform.position, 0.8f);
            if (!victim) return;
            if (!struck)
            {
                if (FlashGuard(target)) SoundBank.PlayAt(SoundBank.ShieldBlock, victim.transform.position, 0.8f);
                return;
            }
            FxBursts.Electric(AimPoint(victim), 3f, colour);
            FxEmitters.Crackle(victim.transform, BodyBounds(victim), colour, Weapons.EmpTime);
            SoundBank.PlayAt(SoundBank.EmpHit, victim.transform.position, 1f);
            if (victim != NetworkPlayer.Local) return;
            CameraShake.Hit(0.3f);
            CameraShake.Rumble(0.18f, Weapons.EmpTime);
            ScreenFeel.Jam(Weapons.EmpTime);
        }

        /// <summary>The bolt: lashes out from the spike in a blink, crackles between the two cars as they move, thins away.</summary>
        void UpdateEmps(float dt)
        {
            for (int i = emps.Count - 1; i >= 0; i--)
            {
                var e = emps[i];
                e.age += dt;
                var from = Find(e.shooter);
                if (!e.arc || !from || e.age >= EmpArcTime)
                {
                    if (e.arc) Destroy(e.arc.gameObject);
                    emps.RemoveAt(i);
                    continue;
                }
                e.arc.enabled = e.arc.sharedMaterial;
                if (!e.arc.enabled) continue;
                var to = Find(e.target);
                Vector3 a = Alive(e.kit) ? e.kit.Muzzle() : AimPoint(from);
                Vector3 b = to ? AimPoint(to) : a + from.transform.forward * ((e.backward ? -1f : 1f) * Weapons.EmpRange * 0.5f);
                // a new jagged shape 30 times a second: crackles without smearing
                e.reshape -= dt;
                if (e.reshape <= 0f)
                {
                    e.reshape = 0.033f;
                    for (int k = 0; k < e.bends.Length; k++) e.bends[k] = Random.insideUnitSphere;
                }
                float reach = Mathf.Clamp01(e.age / 0.06f);
                float thin = 1f - Mathf.Clamp01((e.age - 0.18f) / (EmpArcTime - 0.18f));
                float wild = Mathf.Min(1.1f, Vector3.Distance(a, b) * 0.06f);
                int n = e.arc.positionCount;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    e.arc.SetPosition(k, Vector3.Lerp(a, b, t * reach) + e.bends[k] * (wild * Mathf.Sin(t * Mathf.PI)));
                }
                float width = Mathf.Lerp(0.1f, 1f, thin) * (0.85f + 0.3f * Random.value);
                e.arc.startWidth = 0.9f * width;
                e.arc.endWidth = 0.6f * width;
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void TeleportRpc(ulong user, ulong target, bool swapped)
        {
            var from = Find(user);
            if (!from) return;
            var to = Find(target);
            bool done = swapped && to;
            KitFor(user, WeaponType.Teleport)?.Use(hit: done);
            if (done)
            {
                if (mode) mode.SwapTiming(from, to);
                Gate(from);
                Gate(to);
                if (from == NetworkPlayer.Local || to == NetworkPlayer.Local) CameraShake.Hit(0.22f);
                return;
            }
            // nobody to swap with, or a shield in the way: the gate sputters out
            var colour = Weapons.Color(WeaponType.Teleport);
            Vector3 a = from.transform.position + Vector3.up;
            FxBursts.Teleport(a, 1.4f, colour);
            FxBursts.Electric(a + Vector3.up * 0.8f, 1.6f, colour);
            if (to) FlashGuard(target);
            SoundBank.PlayAt(SoundBank.TeleportFail, a, 0.7f);
        }

        /// <summary>Where a car comes out of a swap: motes rush in, the gate across it snaps shut, a ring runs out under it.</summary>
        void Gate(NetworkPlayer car)
        {
            var colour = Weapons.Color(WeaponType.Teleport);
            var t = car.transform;
            Vector3 middle = t.position + Vector3.up;
            FxBursts.Teleport(middle, 3.5f, colour);
            if (CarShell.Overlay) shells.Add(new ShellView { car = car, shell = new CarShell(car.gameObject) });
            // the gate snaps shut round it (the one ring with a shape of its own: a door closing)
            Ring(middle, t.rotation * Quaternion.Euler(90f, 0f, 0f), 6.5f, 0.3f, Color.Lerp(colour, Color.white, 0.3f), shuts: true, on: t);
            SoundBank.PlayAt(SoundBank.Teleport, middle, 0.9f);
        }

        const float HookOut = 0.14f, HookIn = 0.22f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void HookRpc(ulong user, ulong target, bool backward, bool caught)
        {
            var from = Find(user);
            if (!from) return;
            var aimedAt = Find(target);
            var victim = caught ? aimedAt : null;
            float life = victim ? 0.95f : 0.6f;
            var kit = KitFor(user, WeaponType.Hook);
            kit?.Use(aimedAt ? YawTo(from, aimedAt.transform.position) : backward ? 180f : 0f, hit: victim, length: life + 0.05f);
            var view = new TetherView
            {
                line = Line("Tether_Hook", 14, Weapons.Color(WeaponType.Hook), beam: false, tether: 1), kind = WeaponType.Hook, from = user, to = target,
                backward = backward, caught = victim, life = life, range = Weapons.HookRange, width = 0.13f, kit = kit,
            };
            view.head = kit?.TakeGrapnel(Root);
            if (view.head) view.headSize = view.head.localScale;
            tethers.Add(view);
            SoundBank.PlayAt(SoundBank.HookThrow, from.transform.position, 0.8f);
            if (!victim) return;
            // caught: yanked towards the thrower; throwing: a small tug back
            if (victim == NetworkPlayer.Local) CameraShake.Push(from.transform.position - victim.transform.position, 0.55f);
            if (from == NetworkPlayer.Local && !backward) CameraShake.Hit(0.15f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ThiefRpc(ulong into, ulong from, bool struck, ulong user)
        {
            var thief = Find(into);
            if (!thief) return;
            var colour = Weapons.Color(WeaponType.BoostThief);
            var victim = struck ? Find(from) : null;
            var caster = Find(user);
            var kit = caster ? KitFor(user, WeaponType.BoostThief) : null;
            if (!victim)
            {
                // nobody in reach, or a shield: the magnet twitches, hums, comes up empty
                var aimedAt = Find(from);
                kit?.Use(aimedAt ? YawTo(caster, aimedAt.transform.position) : (float?)null, hit: false);
                FxBursts.Fizzle(kit != null ? kit.Muzzle() : AimPoint(thief), colour);
                if (aimedAt) FlashGuard(from);
                SoundBank.PlayAt(SoundBank.BoostStealFail, thief.transform.position, 0.7f);
                return;
            }
            // the boost drawn from the robbed to the user's magnet, or out of the user's own tank when a mirror turns it round
            bool mine = user == into;
            var other = mine ? victim : thief;
            kit?.Use(YawTo(caster, other.transform.position), hit: mine);
            if (!mine) FlashGuard(into);
            var orbs = new Transform[5];
            for (int i = 0; i < orbs.Length; i++)
            {
                orbs[i] = Shape(PrimitiveType.Sphere, "Orb", Weapons.Color(WeaponType.Nitro), Vector3.one, 0f, glow: true).transform;
                orbs[i].localScale = Vector3.one * 0.01f;
                if (OrbMaterial(Weapons.Color(WeaponType.Nitro)) is { } charge) orbs[i].GetComponentInChildren<Renderer>().sharedMaterial = charge;
            }
            tethers.Add(new TetherView
            {
                line = Line("Tether_BoostThief", 16, colour, beam: true, tether: 2), kind = WeaponType.BoostThief, from = from, to = into, caught = true,
                life = 0.75f, range = Weapons.ThiefRange, width = 0.5f, kit = mine ? kit : null, orbs = orbs,
            });
            SoundBank.PlayAt(SoundBank.BoostSteal, thief.transform.position, 1f);
            SoundBank.PlayAt(SoundBank.BoostSteal, victim.transform.position, 0.6f);
            if (victim == NetworkPlayer.Local) CameraShake.Hit(0.2f);
        }

        void UpdateTethers(float dt)
        {
            for (int i = tethers.Count - 1; i >= 0; i--)
            {
                var t = tethers[i];
                t.age += dt;
                bool alive = t.line && t.age < t.life && (t.kind == WeaponType.Hook ? Reel(t) : Siphon(t));
                if (alive) continue;
                EndTether(t);
                tethers.RemoveAt(i);
            }
        }

        /// <summary>The hook's cable this frame: out to the thrown-at car, a catch bites with sparks and twangs taut, a miss goes slack; then wound back. False: nothing left to draw it from</summary>
        bool Reel(TetherView t)
        {
            var from = Find(t.from);
            if (!from) return false;
            bool kit = Alive(t.kit);
            var aimedAt = Find(t.to);
            Vector3 a = kit ? t.kit.Muzzle() : from.transform.position + Vector3.up * 1.4f;
            Vector3 along = kit ? t.kit.Aim : from.transform.forward * (t.backward ? -1f : 1f);
            Vector3 b = aimedAt ? AimPoint(aimedAt) : a + along * (t.range * 0.6f);
            float back = t.life - HookIn;
            float reach = t.age < HookOut ? t.age / HookOut : t.age < back ? 1f : 1f - CombatKit.InOut((t.age - back) / HookIn);
            if (kit) t.kit.DrumRate = t.age < HookOut ? 2600f : t.age < back ? 0f : -2000f;

            float since = t.age - HookOut;
            if (!t.landed && since >= 0f)
            {
                t.landed = true;
                if (t.caught && aimedAt)
                {
                    SoundBank.PlayAt(SoundBank.HookCatch, b, 1f);
                    FxBursts.Impact(b, 0.55f);
                }
                else
                {
                    SoundBank.PlayAt(SoundBank.HookMiss, aimedAt ? b : from.transform.position, 0.6f);
                    if (aimedAt && FlashGuard(t.to)) FxBursts.Glint(b, 2f);
                }
            }
            // caught: taut, plucked sideways as it bites; missed: sags and its end falls
            float twang = t.caught && since > 0f ? 0.45f * CombatKit.Punch(since, 0.11f, 8f) : 0f;
            float slack = t.caught || since <= 0f ? 0f : 2.2f * CombatKit.OutCubic(since / 0.3f);
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 Along(float u) => Vector3.Lerp(a, b, u) + side * (twang * Mathf.Sin(u * Mathf.PI))
                + Vector3.down * (slack * u * u + 0.25f * Mathf.Sin(u * Mathf.PI));

            t.line.enabled = t.line.sharedMaterial;
            int n = t.line.positionCount;
            for (int k = 0; k < n; k++) t.line.SetPosition(k, Along(k / (float)(n - 1) * reach));
            t.line.startWidth = t.line.endWidth = t.width;
            if (t.head)
            {
                Vector3 tip = Along(reach), heading = tip - Along(Mathf.Max(0f, reach - 0.05f));
                t.head.SetPositionAndRotation(tip, heading.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(heading) : Quaternion.LookRotation(along));
                // bigger out there than in its barrel: has to read from the other end of the cable
                t.head.localScale = t.headSize * Mathf.Lerp(1f, 2.4f, reach);
            }
            return true;
        }

        /// <summary>The thief's draw this frame: a wavering beam from the robbed car to the user's magnet, lumps of boost light running along it.</summary>
        bool Siphon(TetherView t)
        {
            var source = Find(t.from);
            var sink = Find(t.to);
            if (!source || !sink) return false;
            Vector3 a = AimPoint(source);
            Vector3 b = Alive(t.kit) ? t.kit.Muzzle() : AimPoint(sink);
            float reach = Mathf.Clamp01(t.age / 0.1f);
            float fade = 1f - Mathf.Clamp01((t.age - (t.life - 0.2f)) / 0.2f);
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            float arch = Mathf.Min(1.2f, Vector3.Distance(a, b) * 0.05f);
            Vector3 Along(float u) => Vector3.Lerp(a, b, u) + Vector3.up * (arch * Mathf.Sin(u * Mathf.PI))
                + side * (0.22f * Mathf.Sin(u * 14f - t.age * 26f) * Mathf.Sin(u * Mathf.PI));

            t.line.enabled = t.line.sharedMaterial;
            int n = t.line.positionCount;
            for (int k = 0; k < n; k++) t.line.SetPosition(k, Along(k / (float)(n - 1) * reach));
            float width = t.width * fade * (0.85f + 0.15f * Mathf.Sin(t.age * 45f));
            t.line.startWidth = width;
            t.line.endWidth = width * 0.6f;
            for (int k = 0; k < t.orbs.Length; k++)
            {
                if (!t.orbs[k]) continue;
                float u = Mathf.Repeat(t.age * 2.4f + k / (float)t.orbs.Length, 1f);
                t.orbs[k].position = Along(u * reach);
                t.orbs[k].localScale = Vector3.one * Mathf.Max(0.01f, 0.42f * Mathf.Sin(u * Mathf.PI) * fade * reach);
            }
            return true;
        }

        void EndTether(TetherView t)
        {
            if (t.line) Destroy(t.line.gameObject);
            if (t.orbs != null)
                foreach (var orb in t.orbs) if (orb) Destroy(orb.gameObject);
            if (t.kind == WeaponType.Hook)
            {
                if (t.kit != null)
                {
                    t.kit.DrumRate = 0f;
                    t.kit.SeatGrapnel();
                }
                else if (t.head) Destroy(t.head.gameObject);
                return;
            }
            var sink = t.age >= t.life ? Find(t.to) : null;
            if (sink) FxBursts.Burst(Alive(t.kit) ? t.kit.Muzzle() : AimPoint(sink), 1.2f, Weapons.Color(WeaponType.Nitro), 10);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void GhostRpc(ulong player, float seconds)
        {
            var car = Find(player);
            if (!car) return;
            KitFor(player, WeaponType.Ghost)?.Use();
            float until = Time.time + Mathf.Clamp(seconds, 0f, 30f);
            // a ghost again while still one (or waiting to be solid): the one view goes on longer, two would fight
            var view = ghosts.Find(g => g.car == car);
            if (view != null) { view.until = Mathf.Max(view.until, until); view.ended = false; }
            else ghosts.Add(new GhostView { car = car, until = until, renderers = car.GetComponentsInChildren<Renderer>() });
            // out of its lantern into the car; the car flickers (UpdateGhosts) in cold mist
            FxBursts.Dust(AimPoint(car), 3.2f, new Color(0.82f, 0.88f, 0.95f, 0.32f));
            SoundBank.PlayAt(SoundBank.GhostOn, car.transform.position, 0.9f);
        }

        /// <summary>A ring of light (ShockRing model, 1 m across, axis up): grows to size metres, fast then slowing, dimming; with shuts, shrinks back. on: carried by that car, else left where made</summary>
        void Ring(Vector3 point, Quaternion rotation, float size, float life, Color colour, bool shuts = false, Transform on = null, float delay = 0f)
        {
            var go = Model(Weapon("ShockRing"), "Ring");
            bool modelled = go;
            if (!go) go = Shape(PrimitiveType.Cylinder, "Ring", colour, new Vector3(1f, 0.03f, 1f), 0f, glow: true);
            var view = new RingView
            {
                t = go.transform, renderers = go.GetComponentsInChildren<Renderer>(), colour = colour, age = -delay, life = life, size = size,
                shuts = shuts, on = on,
            };
            // the model wears the trembling ring of force; the stand-in disc (or no shader) the plain glow
            var glow = modelled ? RingMaterial() : null;
            if (!glow) glow = Glow(colour);
            foreach (var r in view.renderers)
            {
                if (glow) r.sharedMaterial = glow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (on)
            {
                view.local = on.InverseTransformPoint(point);
                view.turn = Quaternion.Inverse(on.rotation) * rotation;
            }
            go.transform.SetPositionAndRotation(point, rotation);
            go.transform.localScale = Vector3.one * 0.01f;
            rings.Add(view);
        }

        void UpdateRings(float dt)
        {
            ringTint ??= new MaterialPropertyBlock();
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.age += dt;
                if (!r.t || r.age >= r.life)
                {
                    if (r.t) Destroy(r.t.gameObject);
                    rings.RemoveAt(i);
                    continue;
                }
                if (r.on) r.t.SetPositionAndRotation(r.on.TransformPoint(r.local), r.on.rotation * r.turn);
                if (r.age < 0f) continue;
                float k = r.age / r.life;
                float across = Mathf.Max(0.01f, r.size * (r.shuts ? 1f - k * k : CombatKit.OutCubic(k)));
                // thicker than the model's 3 cm as it grows, or it is a hair at twenty metres
                r.t.localScale = new Vector3(across, Mathf.Max(1f, Mathf.Sqrt(across) * 2f), across);
                float dim = r.shuts ? Mathf.Clamp01(k * 4f) : 1f - k * k;
                ringTint.SetColor(BaseColorId, r.colour * dim);
                foreach (var renderer in r.renderers)
                    if (renderer) renderer.SetPropertyBlock(ringTint);
            }
        }

        /// <summary>A line between two moving points (bolt, cable, beam): the library's soft beam facing the camera, or solid in colour; off until first given its points.</summary>
        LineRenderer Line(string name, int points, Color colour, bool beam, int tether = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = points;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            var library = FxLibrary.Instance;
            // tether 1: the grapnel's cable (a metre of it a metre of picture), 2: the boost thief's hose of light
            var material = tether != 0 ? TetherMaterial(tether == 2, colour) : null;
            if (material)
            {
                line.alignment = LineAlignment.View;
                line.textureMode = tether == 2 ? LineTextureMode.Stretch : LineTextureMode.Tile;
                line.startColor = line.endColor = tether == 2 ? colour : Color.white;
                line.sharedMaterial = material;
                line.enabled = false;
                return line;
            }
            material = beam && library ? library.Get(FxKind.Beam) : null;
            if (material)
            {
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.startColor = line.endColor = colour;
            }
            else material = Glow(colour);
            line.sharedMaterial = material;
            line.enabled = false;
            return line;
        }

        void ClearShow()
        {
            foreach (var p in projectiles.Values) DestroyProjectile(p.go);
            projectiles.Clear();
            foreach (var d in drops.Values) if (d.go) Destroy(d.go);
            drops.Clear();
            shells.Clear();
            foreach (var d in leaving) if (d.go) Destroy(d.go);
            leaving.Clear();
            foreach (var f in fakes.Values) if (f.root) Destroy(f.root);
            fakes.Clear();
            foreach (var v in smokes.Values) if (v.go) Destroy(v.go);
            smokes.Clear();
            guns.Clear();
            jumps.Clear();
            // lines first: a grapnel still out goes back to its kit, and away with it
            foreach (var t in tethers)
            {
                t.age = 0f;
                EndTether(t);
            }
            tethers.Clear();
            foreach (var kit in kits.Values) kit.Destroy();
            kits.Clear();
            foreach (var (_, kit) in spent) kit.Destroy();
            spent.Clear();
            foreach (var n in nitros)
            foreach (var f in n.flames)
                if (f) Destroy(f);
            nitros.Clear();
            foreach (var e in emps) if (e.arc) Destroy(e.arc.gameObject);
            emps.Clear();
            foreach (var s in shields) if (s.go) Destroy(s.go);
            shields.Clear();
            foreach (var r in rings) if (r.t) Destroy(r.t.gameObject);
            rings.Clear();
            foreach (var g in ghosts)
            {
                if (g.renderers != null)
                    foreach (var r in g.renderers) if (r) r.forceRenderingOff = false;
                if (!g.car) continue;
                foreach (var p in NetworkPlayer.All)
                    if (p && p != g.car) Collide(g.car, p, true);
            }
            ghosts.Clear();
            carColliders.Clear();
            smokeAmount = 0f;
            blindUntil = 0f;
        }
    }
}
