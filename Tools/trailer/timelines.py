"""The two trailers' edits, on their music's beat grids (music.py): which clip, from where, for how many beats, and the
words over them. Clip names are TrailerCapture's (segment_index_style); "raw2/..." is a re-filmed take.
"""
from edit import Effect, Shot, Text, Timeline


class Cutter:
    """Lays shots end to end in beats and remembers where each began (for the text over it)."""

    def __init__(self, beat):
        self.beat = beat
        self.shots = []
        self.texts = []
        self.effects = []
        self.t = 0.0

    def shot(self, clip, start=0.0, beats=2, text=None, **kw):
        length = beats * self.beat
        at = self.t
        self.shots.append(Shot(clip, start, length, **kw))
        if text:
            kind, lines, pos = text[0], text[1], (text[2] if len(text) > 2 else None)
            pos = pos or {"tag": "tag", "title": "center", "card": "center", "small": "lower", "logo": "center"}[kind]
            lead = 0.05 if kind == "tag" else 0.12
            self.texts.append(Text(at + lead, length - lead - 0.05, kind, lines, pos))
        self.t += length
        return at

    def black(self, beats, text=None):
        return self.shot("", 0, beats, text=text, black=True)

    def text(self, at, length, kind, lines, pos="center"):
        self.texts.append(Text(at, length, kind, lines, pos))

    def fx(self, at, length, kind, amount=1.0):
        self.effects.append(Effect(at, length, kind, amount))


def tag(name, sub=None):
    return ("tag", [name] + ([sub] if sub else []))


# ================= Trailer 1: the party (128 BPM) =================

def party():
    c = Cutter(60 / 128)
    bar = 4 * c.beat

    # Intro, bars 0-3: the grid waits, the islands float.
    c.shot("race_00_grid.mp4", 0.0, 8, fadein=True)
    c.text(0.5, 3.0, "card", ["ARKADAŞLARINI TOPLA"])
    c.shot("sumo_00_crane.mp4", 0.5, 8)
    c.text(4.1, 3.2, "card", ["8 KİŞİLİK", "ONLINE ARABA PARTİSİ"])

    # Groove, bars 4-9: one mode a bar.
    t = c.shot("race_16_grid.mp4", 3.4, 4, flash=0.9, punch=True)
    c.text(t + 0.1, 1.75, "title", ["23 MİNİ OYUN"])
    c.shot("sumo_01_chase.mp4", 0.8, 4, text=tag("SUMO", "Rakibini platformdan it"))
    c.shot("football_01_chase.mp4", 1.6, 4, text=tag("FUTBOL", "Topu rakip kaleye sok"))
    c.shot("bomb_03_lead.mp4", 0.3, 4, text=tag("BOMBA", "Bombayı başkasına geçir, patlama"))
    c.shot("combat_00_chase.mp4", 0.0, 4, text=tag("SAVAŞ YARIŞI", "Roket, mayın, EMP, kalkan"))
    c.shot("derby_02_orbit.mp4", 1.0, 4, text=tag("DEMOLITION DERBY", "Son sağlam kalan kazanır"))
    # Build, bars 10-11: faster.
    c.shot("tron_01_chase.mp4", 1.0, 2, text=tag("TRON"))
    c.shot("paint_00_top.mp4", 0.5, 2, text=tag("BOYA SAVAŞI"))
    c.shot("redlight_01_crane.mp4", 3.0, 1, text=tag("KIRMIZI IŞIK"))
    c.shot("spleef_02_top.mp4", 0.5, 1, text=tag("ÇÖKEN ZEMİN"))
    c.shot("numberfloor_00_crane.mp4", 8.0, 1, text=tag("SAYI KAPMACA"))
    c.shot("labyrinth_00_game.mp4", 2.0, 1, text=tag("LABİRENT"))

    # Drop, bars 12-19.
    t = c.shot("stunt_00_chase.mp4", 0.5, 4, flash=1.0, punch=True)
    c.text(t + 0.05, 1.8, "title", ["HER TUR", "BAŞKA BİR OYUN"])
    c.fx(t, 0.35, "shake", 1.0)
    for clip, start, label in [
        ("derby_03_lead_slow.mp4", 0.6, None),
        ("raw2:combat_00_chase.mp4", 1.0, None),
        ("stunt_04_chase.mp4", 0.2, ("AKROBASİ YARIŞI", None)),
        ("football_03_lead_slow.mp4", 0.0, None),
        ("sumo_03_lead_slow.mp4", 0.5, None),
        ("raw2:mines_01_chase.mp4", 0.4, ("MAYIN TARLASI", None)),
        ("raw2:combat_05_lead_slow.mp4", 1.0, ("SAVAŞ YARIŞI", "Kalkan, nitro, güdümlü roket")),
        ("cops_00_chase.mp4", 0.5, ("HIRSIZ POLİS", None)),
        ("kingcar_01_chase.mp4", 1.5, ("KRAL ARABASI", None)),
        ("ctf_01_chase.mp4", 0.3, ("BAYRAK KAPMA", None)),
        ("drift_00_chase.mp4", 1.0, ("DRİFT KRALI", None)),
        ("stunt_02_flyby.mp4", 1.5, None),
        ("derby_04_chase.mp4", 0.0, None),
        ("traffic_00_crane.mp4", 3.0, ("TRAFİKTE SAKLAMBAÇ", None)),
    ]:
        c.shot(clip, start, 2, text=tag(*label) if label else None, punch=label is None)

    # Break, bars 20-21: the cars.
    t = c.shot("showroom_00_dolly.mp4", 1.0, 4, flash=0.5)
    c.text(t + 0.15, 1.6, "card", ["15 ARABA", "HER BİRİNİN KENDİ SÜRÜŞÜ"], "lower")
    t = c.shot("showroom_01_orbit.mp4", 0.5, 4)
    c.text(t + 0.15, 1.6, "card", ["ODA KUR · KODLA KATIL", "BOŞ YERLERİ BOTLAR DOLDURSUN"], "lower")

    # Drop 2, bars 22-29: the twists, then more modes.
    t = c.shot("mutators_00_crane.mp4", 1.5, 4, flash=1.0, punch=True)
    c.text(t + 0.05, 1.8, "title", ["MUTATÖRLER", "AY YERÇEKİMİ · BUZ PİSTİ · TURBO MOTOR"])
    c.fx(t, 0.35, "shake", 1.0)
    c.shot("mutators_05_chase.mp4", 0.2, 2, text=tag("ÇARPIŞAN ARABALAR"))
    c.shot("mutators_03_chase.mp4", 1.0, 2, text=tag("TERS DİREKSİYON"))
    for clip, start, label in [
        ("dyno_00_game.mp4", 2.0, ("DYNO", None)),
        ("raw2:parking_00_chase.mp4", 0.4, ("PARK USTASI", None)),
        ("traffic_01_chase.mp4", 1.0, None),
        ("race_08_grid.mp4", 3.6, None),
        ("drift_07_chase.mp4", 0.5, None),
        ("drift_10_orbit.mp4", 1.0, None),
        ("stunt_03_lead.mp4", 1.5, None),
        ("combat_01_lead.mp4", 0.5, None),
        ("bomb_00_chase.mp4", 1.5, None),
        ("derby_01_chase.mp4", 1.0, None),
        ("numberfloor_00_crane.mp4", 6.5, None),
        ("sumo_02_orbit.mp4", 1.0, None),
    ]:
        c.shot(clip, start, 2, text=tag(*label) if label else None, punch=label is None)

    # Outro, bars 30-31: a flurry, then the question.
    t0 = c.t
    for clip, start in [("race_14_chase.mp4", 0.5), ("tron_03_lead.mp4", 1.0), ("paint_01_chase.mp4", 2.5),
                        ("football_02_orbit.mp4", 1.5), ("cops_04_chase.mp4", 1.0), ("stunt_00_chase.mp4", 3.5),
                        ("derby_02_orbit.mp4", 3.0), ("drift_09_flyby.mp4", 2.5)]:
        c.shot(clip, start, 1, punch=True)
    c.text(t0 + 4 * c.beat, 4 * c.beat - 0.05, "title", ["HAZIR MISIN?"])

    # The logo, bar 32.
    t = c.shot("raw2:drift_12_crane.mp4", 3.0, 7.5, dim=0.5, blur=True, flash=1.0)
    c.text(t, 3.4, "logo", ["CAR PARTY", "8 OYUNCU · 23 MİNİ OYUN · ONLINE"])
    c.fx(t, 0.5, "shake", 1.2)
    c.fx(c.t - 0.7, 0.7, "fadeout")
    return Timeline("trailer1_parti", "party.wav", c.shots, c.texts, c.effects, grade="party")


# ================= Trailer 2: cinematic (90 BPM) =================

def cinematic():
    c = Cutter(60 / 90)

    # Bars 0-3: the port at night.
    c.shot("drift_12_crane.mp4", 0.0, 6, fadein=True)
    c.text(1.0, 2.8, "card", ["SEKİZ ARABA"])
    c.shot("drift_08_wheel.mp4", 0.6, 4)
    c.shot("drift_13_chase_slow.mp4", 0.0, 6)
    c.text(6.2, 3.0, "card", ["TEK KAZANAN"])

    # Bars 4-9: the grid, the tracks, the cars, the drift.
    t = c.shot("race_00_grid.mp4", 0.3, 6, flash=0.4)
    c.text(t + 0.4, 3.4, "small", ["3 YARIŞ PİSTİ"], "lower")
    c.shot("race_09_chase.mp4", 0.5, 3)
    c.shot("race_17_chase.mp4", 0.5, 3)
    t = c.shot("showroom_00_dolly.mp4", 2.5, 4)
    c.text(t + 0.2, 2.4, "small", ["15 ARABA", "her birinin kendi sürüşü, kendi motor sesi"], "lower")
    t = c.shot("raw2:drift_07_chase.mp4", 1.5, 4, flash=0.4)
    c.text(t + 0.2, 2.4, "small", ["DRİFT KRALI", "gündüz ya da gece"], "lower")
    c.shot("raw2:drift_03_orbit.mp4", 1.0, 4)

    # Bars 10-11: the build, a word a shot.
    for clip, start, word in [("cops_00_chase.mp4", 0.5, "KAÇ."), ("cops_04_chase.mp4", 1.5, "KOVALA."),
                              ("stunt_04_chase.mp4", 0.5, "UÇ."), ("derby_02_orbit.mp4", 1.0, "ÇARP.")]:
        c.shot(clip, start, 2, text=("title", [word]), punch=True)

    # Bar 12: the breath.
    t = c.black(4)
    c.text(t + 0.1, 2.4, "card", ["23 MİNİ OYUN"])

    # Bars 13-19: the drop.
    t = c.shot("stunt_00_chase.mp4", 0.5, 2, flash=1.0, punch=True)
    c.fx(t, 0.45, "shake", 1.2)
    for clip, start, beats in [
        ("combat_00_chase.mp4", 0.5, 2), ("derby_03_lead_slow.mp4", 0.3, 3), ("sumo_03_lead_slow.mp4", 0.5, 3),
        ("football_01_chase.mp4", 2.0, 2), ("tron_00_top.mp4", 2.5, 2), ("paint_02_crane.mp4", 4.0, 2),
    ]:
        c.shot(clip, start, beats, punch=beats == 2)
    # Bar 17: the garage's promise.
    t = c.shot("showroom_04_orbit.mp4", 0.5, 4, flash=0.6)
    c.text(t + 0.15, 2.4, "small", ["SEVİYE ATLA", "yeni arabalar ve boyalar aç"], "lower")
    for clip, start in [("race_16_grid.mp4", 3.5), ("spleef_00_crane.mp4", 4.0), ("raw2:mines_01_chase.mp4", 0.4),
                        ("drift_09_flyby.mp4", 2.0)]:
        c.shot(clip, start, 2, punch=True)

    # Bars 20-21: the last climb, a beat a shot.
    for clip, start in [("race_02_lead.mp4", 1.0), ("drift_10_orbit.mp4", 2.0), ("stunt_02_flyby.mp4", 1.5),
                        ("cops_00_chase.mp4", 3.0), ("football_03_lead_slow.mp4", 0.5), ("derby_01_chase.mp4", 2.0),
                        ("sumo_01_chase.mp4", 2.0), ("race_08_grid.mp4", 4.0)]:
        c.shot(clip, start, 1, punch=True)

    # Bar 22: the logo.
    t = c.shot("drift_12_crane.mp4", 3.0, 8, dim=0.5, blur=True, flash=1.0)
    c.text(t, 5.0, "logo", ["CAR PARTY", "8 KİŞİLİK ONLINE ARABA PARTİSİ"])
    c.fx(t, 0.6, "shake", 1.4)
    c.fx(c.t - 0.8, 0.8, "fadeout")
    return Timeline("trailer2_sinematik", "cinematic.wav", c.shots, c.texts, c.effects, letterbox=0.12,
                    grade="cinematic")


def build(which):
    return {"party": party, "cinematic": cinematic}[which]()
