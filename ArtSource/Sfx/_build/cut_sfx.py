"""Cut the ElevenLabs takes in ArtSource/Sfx into Resources/Sfx clips. Run: python ArtSource/Sfx/_build/cut_sfx.py ArtSource/Sfx Assets/_Game/Resources/Sfx"""
import glob, os, subprocess, sys
import numpy as np

SR = 44100
SRC = sys.argv[1]
DST = sys.argv[2]


def load(pattern):
    hits = sorted(glob.glob(os.path.join(SRC, pattern)))
    if len(hits) != 1:
        raise SystemExit(f"pattern {pattern!r} matched {len(hits)} files")
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", hits[0], "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64), os.path.basename(hits[0])


def envelope_db(x, win=0.005):
    n = int(SR * win)
    m = len(x) // n
    e = np.sqrt((x[:m * n].reshape(m, n) ** 2).mean(1) + 1e-12)
    return 20 * np.log10(e / e.max()), win


def fade(y, fin, fout):
    y = y.copy()
    a = min(len(y), int(fin * SR))
    if a > 0: y[:a] *= np.linspace(0, 1, a)
    b = min(len(y), int(fout * SR))
    if b > 0: y[-b:] *= np.linspace(1, 0, b) ** 1.5
    return y


def oneshot(x, maxlen, start=None, mode="onset", pre=0.008):
    db, w = envelope_db(x)
    if start is None:
        if mode == "peak":
            start = max(0.0, np.argmax(db) * w - 0.08)
        elif mode == "tail":
            above = np.where(db > -40)[0]
            start = max(0.0, above[-1] * w - maxlen)
        else:
            start = max(0.0, np.argmax(db > -30) * w - pre)
    i0 = int(start * SR)
    seg_db, _ = envelope_db(x[i0:])
    above = np.where(seg_db > -42)[0]
    natural = (above[-1] + 1) * w + 0.04 if len(above) else maxlen
    length = min(maxlen, natural)
    y = x[i0:i0 + int(length * SR)]
    cut = natural > maxlen
    return fade(y, 0.003, min(0.35, 0.3 * length) if cut else 0.02)


def steadiest(x, length, xf):
    """Where the take holds its level best for length + xf seconds (no dip to loop through)."""
    db, w = envelope_db(x, 0.05)
    n = int((length + xf) / w) + 1
    best, at = 1e9, 0
    for i in range(int(0.5 / w), len(db) - n - int(0.3 / w)):
        win = db[i:i + n]
        score = win.std() - 0.3 * win.mean()  # steady, and not in a quiet stretch
        if score < best: best, at = score, i
    return at * w


def loop(x, start, length, xf=0.25):
    if start is None: start = steadiest(x, length, xf)
    i0, n, f = int(start * SR), int(length * SR), int(xf * SR)
    seg = x[i0:i0 + n + f]
    out = seg[:n].copy()
    t = np.linspace(0, np.pi / 2, f)
    out[:f] = out[:f] * np.sin(t) + seg[n:n + f] * np.cos(t)  # the tail runs on into the head: seamless
    return out


def flatten(y, amount=0.7, win=0.12):
    """Loop-safe leveller: the swells slower than win seconds pressed toward the median by amount (0..1), the grain kept.
    The envelope wraps round the loop, so the gain at the end runs on into the start (no seam)."""
    n = int(win * SR)
    p = np.concatenate([y[-n:], y, y[:n]]) ** 2
    c = np.concatenate([[0.0], np.cumsum(p)])
    env = np.sqrt((c[n:] - c[:-n]) / n + 1e-12)          # centred moving RMS over the padded take
    env = env[n // 2:n // 2 + len(y)]
    gain = np.clip((env / np.median(env)) ** -amount, 0.25, 4.0)
    return y * gain


def dense(y, drive):
    """Soft-clipped (tanh) toward the peak, as TireAudioSynth's Thicker: the flutter kept, the whole sat louder."""
    return np.tanh(drive * y / np.abs(y).max())


def eq(y, lowpass_hz=None, bass_db=0.0, bass_hz=350.0):
    """Darker and fuller: a 4-pole low-pass and a low shelf, done on the spectrum - circular, so a loop stays seamless."""
    S = np.fft.rfft(y)
    f = np.fft.rfftfreq(len(y), 1 / SR)
    g = np.ones_like(f)
    if lowpass_hz: g /= np.sqrt(1 + (f / lowpass_hz) ** 8)
    if bass_db: g *= 1 + (10 ** (bass_db / 20) - 1) / np.sqrt(1 + (f / bass_hz) ** 4)
    return np.fft.irfft(S * g, len(y))


def peak_hz(y, lo=200.0, hi=4000.0):
    """The strongest frequency (the howl of a squeal)."""
    S = np.abs(np.fft.rfft(y * np.hanning(len(y))))
    f = np.fft.rfftfreq(len(y), 1 / SR)
    band = (f >= lo) & (f <= hi)
    return f[band][np.argmax(S[band])]


def pitch(y, factor):
    """Resampled: pitch and speed by factor (a tape-style take for a missing variant)."""
    idx = np.arange(0, len(y) - 1, factor)
    return np.interp(idx, np.arange(len(y)), y)


def save(y, name, peak_db=-1.0, rms_max=-14.0):
    y = y - y.mean()
    peak = np.abs(y).max()
    gain = 10 ** (peak_db / 20) / peak
    rms = 20 * np.log10(np.sqrt((y ** 2).mean()) * gain + 1e-12)
    if rms > rms_max: gain *= 10 ** ((rms_max - rms) / 20)  # a dense, sustained sound kept from towering over the rest
    y = np.clip(y * gain, -1, 1).astype(np.float32)
    path = os.path.join(DST, name + ".ogg")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "6", path], input=y.tobytes(), check=True)
    print(f"{name:24s} {len(y) / SR:5.2f}s")


def many(name, patterns, maxlen, **kw):
    level = kw.pop("level", {})
    for k, p in enumerate(patterns, 1):
        x, _ = load(p)
        save(oneshot(x, maxlen, **kw), f"{name}_{k}", **level)


UI = {"peak_db": -3.0}

# ---------------- The gadgets ----------------
many("RocketLaunch", ["rocket_launch_but_mo_#1-*351904*", "rocket_launch_but_mo_#2-*", "rocket_launch_but_mo_#3-*351905*",
                      "rocket_launch_but_mo_#3-*443587*", "rocket_launch_but_mo_#4-*"], 1.3)
many("RocketBlast", ["Small_rocket_explosi_#1-*", "Small_rocket_explosi_#2-*", "Small_rocket_explosi_#3-*"], 1.6, mode="peak")
many("HomingLaunch", ["Homing_missile_launc_#1-*", "Homing_missile_launc_#2-*", "Homing_missile_launc_#3-*"], 1.6)
many("HomingLock", ["Single_short_high-pi_#1-*", "Single_short_high-pi_#2-*", "Single_short_high-pi_#3-*"], 0.15, level=UI)
many("LeaderLaunch", ["Large_heavy_cruise_m_#4-*"], 2.5)
many("LeaderBlast", ["Huge_missile_explosi_#1-*", "Huge_missile_explosi_#2-*"], 2.8, mode="peak")
many("GunSpinUp", ["Small_gun_turret_pop_#3-*"], 0.9)
many("EmpFire", ["EMP_pulse_fired,_cha_#1-*", "EMP_pulse_fired,_cha_#2-*", "EMP_pulse_fired,_cha_#3-*", "EMP_pulse_fired,_cha_#4-*"], 0.9)
many("Zap", ["Sharp,_intense_elect_#1-*", "Sharp,_intense_elect_#2-*", "Sharp,_intense_elect_#3-*"], 1.0)
many("Shockwave", ["Energy_shockwave_pul_#1-*", "Energy_shockwave_pul_#4-*"], 1.4)
many("HookThrow", ["Grappling_hook_fired_#1-*", "Grappling_hook_fired_#2-*"], 0.7)
many("HookCatch", ["Grappling_hook_clamp_#1-*", "Grappling_hook_clamp_#3-*"], 0.9)
many("HookMiss", ["Grappling_hook_missi_#4-*"], 1.0)
many("BoostSteal", ["Energy_being_sucked__#4-*"], 1.3)
many("BoostStealFail", ["Magnet_humming_then__#2-*"], 1.1, mode="tail")
many("Teleport", ["Sci-fi_teleport_warp_#2-*", "Sci-fi_teleport_warp_#3-*"], 1.1)
many("TeleportFail", ["Teleport_failing,_sh_#1-*", "Teleport_failing,_sh_#2-*"], 1.0)
many("MineDrop", ["Heavy_metal_disc_min_#2-*", "Heavy_metal_disc_min_#3-*", "Heavy_metal_disc_min_#4-*"], 0.5)
many("MineArm", ["Landmine_arming,_mec_#1-*", "Landmine_arming,_mec_#2-*", "a_mine_activation_so_#3-*"], 0.7)
many("MineBlast", ["Landmine_explosion_u_#1-*", "Landmine_explosion_u_#2-*"], 2.2, mode="peak")
many("OilDrop", ["Thick_oil_splashing__#1-*", "Thick_oil_splashing__#2-*", "Thick_oil_splashing__#3-*"], 0.7)
many("OilSpin", ["Car_sliding_on_an_oi_#1-*", "Car_sliding_on_an_oi_#2-*", "Car_sliding_on_an_oi_#4-*"], 1.0)
many("SmokeDrop", ["Smoke_grenade_bursti_#1-*", "Smoke_grenade_bursti_#3-*"], 1.6)
many("FakeBoxDrop", ["Cardboard_box_droppe_#1-*", "Cardboard_box_droppe_#2-*"], 0.5)
many("FakeBoxBlast", ["Comedic_trap_box_exp_#1-*", "Comedic_trap_box_exp_#2-*"], 1.6)
many("ShieldOn", ["Energy_shield_activa_#1-*", "Energy_shield_activa_#2-*", "Energy_shield_activa_#3-*"], 1.3)
many("ShieldBlock", ["Projectile_hitting_a_#1-*", "Projectile_hitting_a_#2-*", "Projectile_hitting_a_#3-*"], 0.7)
many("ShieldOff", ["Energy_shield_shutti_#1-*", "Energy_shield_shutti_#2-*", "Energy_shield_shutti_#4-*"], 0.9)
many("GhostOn", ["Car_phasing_into_a_g_#1-*", "Car_phasing_into_a_g_#2-*", "Car_phasing_into_a_g_#3-*"], 1.6)
many("GhostOff", ["Ghost_becoming_solid_#1-*", "Ghost_becoming_solid_#2-*"], 1.0)
many("MirrorOn", ["Shiny_reflective_bar_#1-*", "Shiny_reflective_bar_#2-*", "Shiny_reflective_bar_#3-*"], 1.1)
many("MirrorDeflect", ["Missile_deflected_of_#1-*", "Missile_deflected_of_#2-*", "Missile_deflected_of_#3-*"], 0.6)
many("MirrorOff", ["Mirror_shield_fading_#1-*", "Mirror_shield_fading_#2-*"], 0.9)
many("Nitro", ["Car_nitrous_oxide_bo_#2-*", "Car_nitrous_oxide_bo_#3-*"], 2.0)
many("Jump", ["Car_jump_booster,_he_#1-*", "Car_jump_booster,_he_#2-*", "Car_jump_booster,_he_#3-*"], 0.8)
many("JumpLand", ["Car_landing_heavily__#1-*", "Car_landing_heavily__#3-*"], 0.7)
many("PickupBox", ["Picking_up_a_mystery_#1-*", "Picking_up_a_mystery_#2-*"], 0.8)

# Gunfire: two single shots and two cut out of the burst, each shorter than the gun's 0.12 s tick plus a tail.
x, _ = load("Single_punchy_shot_f_#2-*"); save(oneshot(x, 0.2), "GunShot_1")
x, _ = load("Single_punchy_shot_f_#4-*"); save(oneshot(x, 0.2), "GunShot_2")
x, _ = load("continous_gunshot_ma_#1-*")
save(oneshot(x, 0.2, start=0.18), "GunShot_3")
save(oneshot(x, 0.2, start=1.19), "GunShot_4")

# ---------------- Surfaces (ImpactClip: Impact_<surface><0..2>) ----------------
def surface(name, patterns, maxlen, extra=None, mode="onset"):
    takes = []
    for p in patterns:
        x, _ = load(p)
        takes.append(oneshot(x, maxlen, mode=mode))
    if extra: takes.append(pitch(takes[extra[0]], extra[1]))
    for k, y in enumerate(takes[:3]):
        save(y, f"Impact_{name}{k}")

surface("Plastic", ["Car_bumping_into_a_h_#2-*", "Car_bumping_into_a_h_#3-*"], 0.4, extra=(0, 1.08))
surface("Wood", ["Car_hitting_a_wooden_#1-*158867*", "Car_hitting_a_wooden_#3-*158867*", "Car_hitting_a_wooden_#4-*"], 0.4)
surface("WoodCrack", ["Car_smashing_through_#1-*", "Car_smashing_through_#2-*", "Car_smashing_through_#3-*"], 0.9)
surface("Concrete", ["solid_Car_impact_a_c_#1-*", "solid_Car_impact_a_c_#2-*"], 0.6, extra=(0, 0.92))
surface("Gravel", ["Car_landing_on_grave_#1-*", "Car_landing_on_grave_#2-*", "Car_landing_on_grave_#3-*"], 0.8, mode="peak")
surface("Metal", ["Car_slamming_into_a__#3-*", "Car_slamming_into_a__#4-*"], 0.7, extra=(1, 1.07))
# The football: a car striking the ball (ImpactSurface.Ball).
surface("Ball", ["football_shot_#2-*", "football_shot_#3-*", "football_shot_no_rev_#2-*"], 0.35)
surface("Glass", ["glass_break_#1-*", "glass_break_#2-*", "glass_break_#3-*"], 1.0)

# Scrape loops (ScrapeClip: Scrape_<surface>_<Slow|Fast>), quieter: they run under everything while a car slides.
# Darkened (the takes rasp up to 8 kHz and more, too shrill along a wall): the fast metal from its fullest take,
# lowered, every one low-passed and given more body.
LOOP = {"peak_db": -4.0, "rms_max": -18.0}
x, _ = load("Fast_metal_scraping__#4-*"); save(eq(pitch(loop(x, None, 2.0), 0.8), 3000, 5.0), "Scrape_Metal_Fast", **LOOP)
x, _ = load("Slow_metal_scraping__#3-*"); save(eq(loop(x, None, 2.5), 2800, 3.0), "Scrape_Metal_Slow", **LOOP)
x, _ = load("Car_body_fast_scrapi_#1-*"); save(eq(loop(x, None, 2.0), 2400, 4.0), "Scrape_Concrete_Fast", **LOOP)
x, _ = load("Car_body_slowly_scra_#2-*"); save(eq(loop(x, None, 2.5), 2400, 4.0), "Scrape_Concrete_Slow", **LOOP)
# The roof on the road: the body-on-concrete takes not used above, lowered for the heavier shell.
x, _ = load("Car_body_fast_scrapi_#3-*"); save(pitch(loop(x, None, 2.2), 0.82), "Scrape_Roof_Fast", **LOOP)
x, _ = load("Car_body_slowly_scra_#1-*"); save(pitch(loop(x, None, 2.5), 0.82), "Scrape_Roof_Slow", **LOOP)

# ---------------- Tyres (TireAudioSynth: TireSqueal / TireSkid loops, TireChirp_<n>; TireScrub stays synthesised) ----------------
# The takes are bursts of squeal with gaps: each loop is cut from the steadiest stretch of one take, its swells
# levelled (the mixer adds its own flutter and grabs) and made dense to sit near the synth loops' loudness (about
# -11 dB RMS), which TireSoundMixer's levels were tuned to.
# Several takes per layer (TireSoundMixer hops between them at random): each re-pitched to the first take's howl,
# so hopping changes the grain, not the note.
TIRE = {"peak_db": -1.0, "rms_max": -11.0}

def tire_takes(name, cuts, amount):
    takes = []
    for pattern, start, length in cuts:
        x, _ = load(pattern)
        takes.append(dense(flatten(loop(x, start, length), amount), 1.6))
    note = peak_hz(takes[0])
    for k, y in enumerate(takes, 1):
        if k > 1: y = pitch(y, note / peak_hz(y))   # its howl moved onto the first take's
        save(y, f"{name}_{k}", **TIRE)

tire_takes("TireSqueal", [("Close-mic_recording__#2-*189394*", 2.80, 2.8),   # the bright howl, ~1.4 kHz
                          ("Close-mic_recording__#1-*189394*", 2.65, 1.5),
                          ("Close-mic_recording__#3-*189394*", 0.25, 1.5)], 0.5)
tire_takes("TireSkid", [("Close-mic_recording__#2-*220263*", 1.9, 1.8),      # the darker roar, ~0.8 kHz
                        ("Close-mic_recording__#1-*220263*", 2.6, 1.4)], 0.8)
many("TireChirp", ["A_single_short_car_t_#1-*", "A_single_short_car_t_#2-*", "A_single_short_car_t_#3-*"], 0.35, mode="peak")

# ---------------- The rest of the game ----------------
x, _ = load("American_police_car__#2-*"); save(loop(x, None, 2.7, 0.15), "Siren", rms_max=-16.0)
many("UiBoostReady", ["Boost_ready_notifica_#1-*"], 0.7, level=UI)
many("Thunder", ["Close_lightning_stri_#1-*", "Close_lightning_stri_#2-*", "Close_lightning_stri_#4-*"], 3.5)
many("Glass", ["glass_break_and_shat_#2-*", "glass_break_and_shat_#3-*"], 1.0)
many("Whistle", ["a_whistle_from_a_ref_#1-*", "a_whistle_from_a_ref_#2-*", "a_whistle_from_a_ref_#4-*"], 1.0)
many("Gust", ["gust_of_a_wind._a_mi_#1-*", "gust_of_a_wind._a_mi_#2-*", "gust_of_a_wind._a_mi_#3-*", "gust_of_a_wind._a_mi_#4-*"], 2.5)
many("Backfire", ["Single_loud_car_exha_#1-*", "Single_loud_car_exha_#2-*", "Single_loud_car_exha_#4-*"], 0.9)
many("RecordRewind", ["Vinyl_record_scratch_#4-*"], 1.5)
x, _ = load("Industrial_hazard_wa_#1-*"); save(oneshot(x, 1.8), "Alarm")
x, _ = load("Fanning_three_playin_#2-*"); save(oneshot(x, 0.8), "CardIn", **UI)
x, _ = load("ding_sound_for_point_#1-*"); save(oneshot(x, 1.0), "Ding", **UI)
x, _ = load("ui_whoosh_sound_effe_#1-*"); save(oneshot(x, 0.5), "UiSwoosh", **UI)
x, _ = load("Splat sound effect*")
save(oneshot(x, 0.9, start=1.30), "Splat_1")
save(oneshot(x, 0.9, start=3.44), "Splat_2")
x, _ = load("a_bomb_tick_tack_tha_#1-*")
save(oneshot(x, 0.12, start=0.025), "BombTick_1")
save(oneshot(x, 0.12, start=0.195), "BombTick_2")
x, _ = load("countdown_beep_#2-*")
save(oneshot(x, 0.3, start=0.0), "Count_1", **UI)   # the low beeps: 3, 2, 1
save(oneshot(x, 0.6, start=1.985), "Go", **UI)       # the high one: go

# ---------------- Horns (Horn_Small / Medium / Large, seamless loops; the short honks are cut from these) ----------------
# The long press of the recording (1.5 - 2.6 s) is steady: a loop out of its middle, pitched for the car's size.
def save_wav(y, name, peak_db=-1.0):
    y = y - y.mean()
    y = np.clip(y * (10 ** (peak_db / 20) / np.abs(y).max()), -1, 1).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-",
                    "-c:a", "pcm_s16le", os.path.join(DST, name + ".wav")], input=y.tobytes(), check=True)
    print(f"{name:24s} {len(y) / SR:5.2f}s")

x, _ = load("Car Horn Sound Effect*")
horn = loop(x, 1.75, 0.6, 0.08)
save_wav(pitch(horn, 1.12), "Horn_Small")
save_wav(horn, "Horn_Medium")
save_wav(pitch(horn, 0.8), "Horn_Large")
