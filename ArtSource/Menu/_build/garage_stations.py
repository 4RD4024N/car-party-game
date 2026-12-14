# -*- coding: utf-8 -*-
# garage_stations.py: what the menu points at: the lift, the roll cab and its drawers, the whiteboard, the TV, the trophy
# wall, the logo sign. Unity space (see MenuGarage.py). Every size the game or a camera leans on is kept as it was:
# screen quads, drawer pivots and trays, shelf tops and slots, the lift column's footprint.
from MenuGarage import *            # noqa: F401,F403
from garage_kit import *            # noqa: F401,F403
from garage_room import beam, conduit, jbox

X0, X1, Z0, Z1 = -ROOM_X, ROOM_X, ROOM_Z0, ROOM_Z1
WD, WP = "M_Wood_Dark", "M_Wood_Planks"


# ---------------------------------------------------------------- the lift
def lift():
    """A low-profile scissor lift, lowered: two decks under the car's sills and a control column on the left. Nothing stands
    beside the car above knee height, so the detail cameras round it see the whole body."""
    mb = MB("Set_Lift")
    top, L = 0.075, 1.0
    O, G = "M_PaintedMetal_Orange", "M_PaintedMetal_Grey"
    for s in (-1, 1):
        xc = s * 0.52
        xa, xb = xc - 0.18, xc + 0.18
        # base rails on the floor, the deck above them with a tread-plate top, flip ramps at both ends
        for xr in (xa + 0.035, xb - 0.035):
            rbox(mb, xr - 0.022, xr + 0.022, 0.0, 0.028, -L + 0.06, L - 0.06, G, 0.004, skip=("-y",))
        rbox(mb, xa, xb, 0.035, top, -L, L, O, 0.006, fm={"+y": "M_PaintedMetal_Orange_Tread", "-y": G})
        for sz in (-1, 1):
            z0, z1 = sz * L, sz * (L + 0.14)
            prism(mb, [(xa + 0.004, 0.036, z0), (xa + 0.004, top - 0.002, z0), (xa + 0.004, 0.004, z1), (xa + 0.004, 0.0, z1), (xa + 0.004, 0.0, z0)],
                  (xb - xa - 0.008, 0, 0), "M_Steel_TreadPlate", skip=(0, 3, 4))
            rcyl(mb, (xa + 0.01, top - 0.014, sz * (L + 0.003)), (xb - 0.01, top - 0.014, sz * (L + 0.003)), 0.011, 8, "M_Steel_Dark", 0.002)
            # rubber blocks the sills rest on
            rbox(mb, xc - 0.075, xc + 0.075, top, top + 0.016, sz * 0.7 - 0.065, sz * 0.7 + 0.065, "M_Rubber", 0.005, skip=("-y",))
        # the scissor links folded flat along both sides, crossing at the middle
        for x, sg in ((xa + 0.006, 1), (xb - 0.006, -1)):
            for k, (ya, yb) in enumerate(((0.008, 0.03), (0.03, 0.008))):
                xx = x + sg * 0.007 * k
                pa, pb = Vector((xx, ya, -L + 0.08)), Vector((xx, yb, L - 0.08))
                d = pb - pa
                robox(mb, (pa + pb) / 2, (1, 0, 0), d.normalized(), Vector((1, 0, 0)).cross(d.normalized()), 0.003, d.length / 2, 0.011, "M_Steel_Dark", 0)
        # warning strip along the deck's outer side
        xo = xb if s > 0 else xa
        box(mb, min(xo, xo + s * 0.004), max(xo, xo + s * 0.004), 0.043, 0.067, -L + 0.1, L - 0.1, "M_Plastic_Yellow", skip=("-x" if s > 0 else "+x",))
    # hydraulic line across under the car, with brass ends
    tube(mb, fillet([(-0.34, 0.03, -0.5), (-0.24, 0.012, -0.5), (0.24, 0.012, -0.5), (0.34, 0.03, -0.5)], 0.03, 2), 0.011, 8, "M_Rubber")
    for s in (-1, 1):
        rcyl(mb, (s * 0.33, 0.03, -0.5), (s * 0.355, 0.03, -0.5), 0.014, 8, "M_Brass", 0.002)
    # the line from the column to the left deck runs under a cable ramp
    zc = 0.12
    sec = [(0.0, zc - 0.075), (0.03, zc - 0.035), (0.03, zc + 0.035), (0.0, zc + 0.075)]
    prism(mb, [(-1.98, y, z) for y, z in sec], (1.2, 0, 0), "M_Rubber", skip=(1, 3))
    mb.face([(-1.98, 0.03, zc - 0.035), (-0.78, 0.03, zc - 0.035), (-0.78, 0.03, zc + 0.035), (-1.98, 0.03, zc + 0.035)], "M_Plastic_Yellow", out=(0, 1, 0))
    tube(mb, fillet([(-2.2, 0.1, 0.02), (-2.12, 0.012, 0.1), (-1.96, 0.012, zc)], 0.04, 2), 0.011, 8, "M_Rubber")
    tube(mb, fillet([(-0.8, 0.012, zc), (-0.74, 0.012, zc), (-0.7, 0.045, zc)], 0.02, 2), 0.011, 8, "M_Rubber")
    rcyl(mb, (-0.72, 0.045, zc), (-0.695, 0.045, zc), 0.014, 8, "M_Brass", 0.002)

    # ---- control column with the pump, left of the car (footprint x -2.58..-2.25, z -0.2..0.25: the camera paths dodge it)
    cx0, cx1, cz0, cz1 = -2.58, -2.25, -0.2, 0.25
    rbox(mb, cx0, cx1, 0.0, 0.012, cz0, cz1, "M_Steel_Dark", 0.003, skip=("-y",))
    for x in (cx0 + 0.022, cx1 - 0.022):
        for z in (cz0 + 0.022, cz1 - 0.022):
            bolt(mb, (x, 0.012, z), (0, 1, 0), 0.009, 0.007)
    bx0, bx1, bz0, bz1 = cx0 + 0.025, cx1 - 0.025, cz0 + 0.025, cz1 - 0.025
    rbox(mb, bx0, bx1, 0.012, 0.95, bz0, bz1, G, 0.012, skip=("-y", "+y"))
    # the sloped console on top
    prism(mb, [(bx0, 0.95, bz0), (bx1, 0.95, bz0), (bx1, 1.05, bz0)], (0, 0, bz1 - bz0), G, skip=(0, 2))
    t = Vector((bx1 - bx0, 0.1, 0)).normalized()
    n = Vector((-t.y, t.x, 0))
    cc = Vector(((bx0 + bx1) / 2, 1.0, (bz0 + bz1) / 2))
    robox(mb, cc + n * 0.006, t, n, (0, 0, 1), (bx1 - bx0) / 2 / t.x + 0.004, 0.006, (bz1 - bz0) / 2 + 0.006, "M_PaintedMetal_Black", 0.004, skip=("-y",))
    pc = cc + n * 0.012
    # emergency stop on its yellow collar, up / down, a key switch, a pilot light
    rcyl(mb, pc + Vector((0, 0, 0.12)), pc + Vector((0, 0, 0.12)) + n * 0.01, 0.036, 14, "M_Plastic_Yellow", 0.003, caps=(False, True))
    revolve(mb, pc + Vector((0, 0, 0.12)) + n * 0.01, n, [(0.014, 0.0), (0.014, 0.012), (0.027, 0.016), (0.027, 0.026), (0.018, 0.034), (0.0, 0.036)], 14, "M_Plastic_Red")
    for z, m in ((-0.02, "M_Plastic_Green"), (-0.1, "M_Plastic_Black")):
        rcyl(mb, pc + Vector((0, 0, z)), pc + Vector((0, 0, z)) + n * 0.006, 0.021, 12, "M_Aluminium", 0.002, caps=(False, True))
        rcyl(mb, pc + Vector((0, 0, z)) + n * 0.006, pc + Vector((0, 0, z)) + n * 0.016, 0.015, 12, m, 0.003, caps=(False, True))
    rcyl(mb, pc + t * 0.07 + Vector((0, 0, 0.05)), pc + t * 0.07 + Vector((0, 0, 0.05)) + n * 0.008, 0.012, 10, "M_Chrome", 0.002, caps=(False, True))
    rcyl(mb, pc + t * 0.07 + Vector((0, 0, -0.06)), pc + t * 0.07 + Vector((0, 0, -0.06)) + n * 0.007, 0.008, 8, "M_Emissive_Led_Green", 0.002, caps=(False, True))
    # the service door on the car's side with louvres, the mains inlet on the far side
    rbox(mb, bx1, bx1 + 0.004, 0.5, 0.9, bz0 + 0.04, bz1 - 0.04, G, 0.003, skip=("-x",))
    for k in range(4):
        y = 0.56 + k * 0.035
        robox(mb, (bx1 + 0.008, y, (bz0 + bz1) / 2), (1, -1, 0), (1, 1, 0), (0, 0, 1), 0.009, 0.0015, 0.12, "M_PaintedMetal_Charcoal", 0)
    rcyl(mb, (bx1 + 0.004, 0.8, bz1 - 0.07), (bx1 + 0.012, 0.8, bz1 - 0.07), 0.012, 8, "M_Chrome", 0.002, caps=(False, True))
    rbox(mb, cx0, bx0, 0.4, 0.5, 0.0, 0.1, "M_Plastic_Black", 0.005, skip=("+x",))
    # pump: reservoir on the floor plate, the motor over it with cooling ribs and a fan cowl
    rbox(mb, bx1, bx1 + 0.15, 0.012, 0.2, -0.08, 0.12, "M_PaintedMetal_Black", 0.01, skip=("-x", "-y"))
    rcyl(mb, (bx1 + 0.09, 0.2, 0.07), (bx1 + 0.09, 0.225, 0.07), 0.02, 10, "M_Plastic_Red", 0.003, caps=(False, True))
    rcyl(mb, (bx1, 0.32, 0.02), (bx1 + 0.2, 0.32, 0.02), 0.085, 16, "M_PaintedMetal_Blue", 0.012, caps=(False, True))
    for k in range(4):
        x = bx1 + 0.03 + k * 0.032
        rcyl(mb, (x, 0.32, 0.02), (x + 0.012, 0.32, 0.02), 0.093, 16, "M_PaintedMetal_Blue", 0.003)
    rcyl(mb, (bx1 + 0.2, 0.32, 0.02), (bx1 + 0.225, 0.32, 0.02), 0.07, 14, "M_PaintedMetal_Charcoal", 0.008, caps=(False, True))
    build(mb)


def hot_garage():
    mb = MB("Hot_Garage")
    box(mb, -2.2, 2.2, 0.0, 1.8, -2.7, 2.7, "M_Hotspot_Hidden", skip=("-y",))
    build(mb, weighted=False)


# ---------------------------------------------------------------- the roll cab (Settings)
def drawer(i, yb, yt, parent):
    """Drawer_<i>: front panel with a full-width pull, an open-topped box behind it lined with foam, a few tools beside the
    tray, and DrawerTray_<i> on the foam. Pivot at the centre of the front's outer face; Unity +Z (local forward) points
    into the room, so sliding it DRAWER_TRAVEL along local +Z opens it."""
    mb = MB("Drawer_%d" % i)
    cf = CAB_ZF
    xc = (CAB_X0 + CAB_X1) / 2
    bx0, bx1 = CAB_X0 + 0.035, CAB_X1 - 0.035
    ze = cf + 0.56
    yf = yb + 0.013          # top of the floor
    yw = yt - 0.012          # top of the walls
    rbox(mb, CAB_X0 + 0.015, CAB_X1 - 0.015, yb, yt, cf - 0.018, cf, "M_PaintedMetal_Red", 0.005)
    lip = [(yt - 0.008, cf - 0.018), (yt - 0.008, cf - 0.04), (yt - 0.019, cf - 0.044), (yt - 0.03, cf - 0.036), (yt - 0.021, cf - 0.031), (yt - 0.03, cf - 0.018)]
    prism(mb, [(CAB_X0 + 0.03, y, z) for y, z in lip], (CAB_X1 - CAB_X0 - 0.06, 0, 0), "M_Aluminium", capmat="M_Plastic_Black", skip=(5,))
    box(mb, bx0, bx1, yb + 0.003, yf, cf, ze, "M_PaintedMetal_Grey", skip=("-z",), fm={"+y": "M_Foam"})
    for xa, xb in ((bx0, bx0 + 0.01), (bx1 - 0.01, bx1)):
        box(mb, xa, xb, yf, yw, cf, ze, "M_PaintedMetal_Grey", skip=("-y", "-z"))
    box(mb, bx0 + 0.01, bx1 - 0.01, yf, yw, ze - 0.01, ze, "M_PaintedMetal_Grey", skip=("-y", "-x", "+x"))
    ym = (yf + yw) / 2
    for x, sk in ((bx0 - 0.008, "+x"), (bx1, "-x")):
        box(mb, x, x + 0.008, ym - 0.008, ym + 0.008, cf + 0.02, ze - 0.02, "M_Steel", skip=(sk,))
    # a raised foam rim round the tray, so the page reads as an insert
    tz0, tz1 = cf + 0.022, cf + 0.022 + TRAY_D
    tx0, tx1 = xc - TRAY_W / 2, xc + TRAY_W / 2
    rim, rh = 0.018, yf + 0.009
    box(mb, tx0 - rim, tx1 + rim, yf, rh, tz0 - rim, tz0, "M_Foam", skip=("-y",))
    box(mb, tx0 - rim, tx1 + rim, yf, rh, tz1, tz1 + rim, "M_Foam", skip=("-y",))
    box(mb, tx0 - rim, tx0, yf, rh, tz0, tz1, "M_Foam", skip=("-y", "-z", "+z"))
    box(mb, tx1, tx1 + rim, yf, rh, tz0, tz1, "M_Foam", skip=("-y", "-z", "+z"))
    # tools in the strips either side of the tray
    lim = min(0.06, yw - yf - 0.01)
    for side in (-1, 1):
        xa = (bx0 + 0.02) if side < 0 else (tx1 + rim + 0.02)
        xb = (tx0 - rim - 0.02) if side < 0 else (bx1 - 0.02)
        kind = (i + (side > 0)) % 3
        y0 = yf + 0.0025
        if kind == 0:   # a row of sockets
            for k in range(5):
                rad = 0.014 + 0.003 * k
                x = xa + 0.03 + k * (xb - xa - 0.06) / 4
                socket(mb, (x, y0, cf + 0.07 + 0.05 * k), (0, 1, 0), rad, min(0.04 + 0.004 * k, lim))
        elif kind == 1:  # two spanners along the drawer
            for k in range(2):
                x = xa + (xb - xa) * (0.3 + 0.4 * k)
                ln = 0.22 + 0.04 * k
                spanner(mb, (x, y0 + 0.004, cf + 0.08 + ln / 2), (0, 0, 1), (0, 1, 0), ln)
        else:            # screwdrivers lying across
            for k in range(3):
                z = cf + 0.08 + 0.09 * k
                m = ("M_Plastic_Red", "M_Plastic_Yellow", "M_Plastic_Blue")[(k + i) % 3]
                screwdriver(mb, (xa + 0.005, y0 + 0.014, z), (1, 0, 0), xb - xa - 0.01, m)
    pivot = (xc, (yb + yt) / 2, cf - 0.018)
    ob = build(mb, pivot=pivot, fwd=(0, 0, -1), parent=parent)
    # the tray: UV 0..1, v up = towards the back of the drawer, u right = +x, as seen from the room
    tm = MB("DrawerTray_%d" % i)
    tc = Vector((xc, yf + 0.003, (tz0 + tz1) / 2))
    quad(tm, tc, (0, 1, 0), (0, 0, 1), TRAY_W, TRAY_D, "M_DrawerTray_%d" % i)
    build(tm, pivot=tc, fwd=(0, 0, -1), parent=ob, weighted=False)
    return {"pivot": pivot, "tray_centre_closed": tuple(tc), "front": (yb, yt)}


def hot_settings():
    mb = MB("Hot_Settings")
    x0, x1, z0, z1 = CAB_X0, CAB_X1, CAB_ZF, CAB_ZB
    xc = (x0 + x1) / 2
    R = "M_PaintedMetal_Red"
    for k, (x, z) in enumerate(((x0 + 0.09, z0 + 0.09), (x1 - 0.09, z0 + 0.09), (x0 + 0.09, z1 - 0.09), (x1 - 0.09, z1 - 0.09))):
        caster(mb, (x, CAB_Y0, z), 0.045, yaw=(25, -15, 70, 110)[k], brake=k < 2)
    # carcass: sides, lid, bottom, back; open at the front where the drawers run
    t = 0.025
    lid = CAB_TOP - 0.03
    rbox(mb, x0, x0 + t, CAB_Y0, lid, z0, z1, R, 0.006, skip=("+y",))
    rbox(mb, x1 - t, x1, CAB_Y0, lid, z0, z1, R, 0.006, skip=("+y",))
    rbox(mb, x0 - 0.004, x1 + 0.004, lid, CAB_TOP, z0 - 0.004, z1, R, 0.008)
    box(mb, x0 + t, x1 - t, CAB_Y0, CAB_Y0 + 0.02, z0, z1, R, skip=("-x", "+x"))
    box(mb, x0 + t, x1 - t, CAB_Y0 + 0.02, lid, z1 - 0.02, z1, R, skip=("-x", "+x", "-y", "+y"))
    # dividers under each drawer
    for k, (yb, yt) in enumerate(DRAWERS):
        sk = ("-x", "+x", "+z") + (("-y",) if k == len(DRAWERS) - 1 else ())
        box(mb, x0 + t, x1 - t, yb - 0.01, yb, z0, z1 - 0.02, "M_PaintedMetal_Black", skip=sk)
    # the deep bottom drawer does not open
    yb, yt = CAB_Y0 + 0.02, DRAWERS[-1][0] - 0.01
    rbox(mb, x0 + 0.015, x1 - 0.015, yb, yt, z0 - 0.018, z0, R, 0.005, skip=("+z",))
    lip = [(yt - 0.008, z0 - 0.018), (yt - 0.008, z0 - 0.04), (yt - 0.019, z0 - 0.044), (yt - 0.03, z0 - 0.036), (yt - 0.021, z0 - 0.031), (yt - 0.03, z0 - 0.018)]
    prism(mb, [(x0 + 0.03, y, z) for y, z in lip], (x1 - x0 - 0.06, 0, 0), "M_Aluminium", capmat="M_Plastic_Black", skip=(5,))
    # corner guards on the lid, a push handle on the side, the rubber top mat
    for gx in (x0, x1):
        for gz, front in ((z0, True), (z1, False)):
            xa, xb = (gx - 0.008, gx + 0.045) if gx == x0 else (gx - 0.045, gx + 0.008)
            za, zb = (gz - 0.008, gz + 0.045) if front else (gz - 0.045, gz + 0.004)
            rbox(mb, xa, xb, CAB_TOP - 0.026, CAB_TOP + 0.004, za, zb, "M_Plastic_Black", 0.008)
    hy = CAB_TOP - 0.2
    tube(mb, fillet([(x1, hy, z0 + 0.09), (x1 + 0.075, hy, z0 + 0.09), (x1 + 0.075, hy, z1 - 0.09), (x1, hy, z1 - 0.09)], 0.04, 3), 0.013, 8, "M_Aluminium")
    for z in (z0 + 0.09, z1 - 0.09):
        rcyl(mb, (x1, hy, z), (x1 + 0.008, hy, z), 0.024, 10, "M_Steel_Dark", 0.003, caps=(False, True))
    mt = CAB_TOP + 0.01
    rbox(mb, x0 + 0.05, x1 - 0.05, CAB_TOP, mt, z0 + 0.05, z1 - 0.02, "M_Rubber", 0.004, skip=("-y",))
    # tablet on a little easel (decoration; Screen_Settings stays on it)
    c, n, up = tablet_frame()
    right = up.cross(-n).normalized()
    robox(mb, c - n * 0.006, right, up, -n, 0.15, 0.115, 0.006, "M_Plastic_Black", 0.004)
    robox(mb, Vector((xc, mt + 0.012, c.z - up.z * 0.11 - 0.012)), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.13, 0.012, 0.03, "M_Aluminium", 0.004, skip=("-y",))
    leg_top = c - n * 0.014 + up * 0.02
    leg_bot = Vector((xc, mt, leg_top.z + 0.13))
    d = leg_top - leg_bot
    robox(mb, (leg_top + leg_bot) / 2, (1, 0, 0), d.normalized(), Vector((1, 0, 0)).cross(d.normalized()), 0.045, d.length / 2, 0.004, "M_Aluminium", 0.002)
    # on the mat: a socket set in its case, a ratchet and three loose sockets, a rag, a dish of bolts
    rbox(mb, x0 + 0.09, x0 + 0.37, mt, mt + 0.06, z0 + 0.08, z0 + 0.3, "M_Plastic_Red", 0.012, skip=("-y",))
    box(mb, x0 + 0.087, x0 + 0.373, mt + 0.028, mt + 0.033, z0 + 0.077, z0 + 0.303, "M_Plastic_Black", skip=("-y", "+y"))
    for gx in (x0 + 0.15, x0 + 0.31):
        rbox(mb, gx - 0.02, gx + 0.02, mt + 0.016, mt + 0.046, z0 + 0.07, z0 + 0.08, "M_Plastic_Black", 0.003, skip=("+z",))
    tube(mb, fillet([(x0 + 0.19, mt + 0.03, z0 + 0.078), (x0 + 0.19, mt + 0.03, z0 + 0.05), (x0 + 0.27, mt + 0.03, z0 + 0.05), (x0 + 0.27, mt + 0.03, z0 + 0.078)], 0.012, 2),
         0.006, 6, "M_Plastic_Black")
    rz = z0 + 0.15
    rcyl(mb, (x0 + 0.44, mt + 0.011, rz), (x0 + 0.62, mt + 0.011, rz + 0.05), 0.0085, 8, "M_Steel", 0.002)
    rcyl(mb, (x0 + 0.62, mt, rz + 0.05), (x0 + 0.62, mt + 0.024, rz + 0.05), 0.019, 12, "M_Steel", 0.003, caps=(False, True))
    tube(mb, [(x0 + 0.43, mt + 0.011, rz - 0.003), (x0 + 0.5, mt + 0.011, rz + 0.0165)], 0.011, 8, "M_Rubber", caps=True)
    for k, rad in enumerate((0.013, 0.016, 0.019)):
        socket(mb, (x0 + 0.47 + 0.05 * k, mt, z0 + 0.09 + 0.012 * k), (0, 1, 0), rad, 0.03 + 0.004 * k)
    drape(mb, (x1 - 0.2, mt, z0 + 0.2), 0.26, 0.22, "M_Fabric_Rag_Blue", 7, yaw=18)
    revolve(mb, (x1 - 0.2, mt, z1 - 0.12), (0, 1, 0), [(0.0, 0.0), (0.05, 0.0), (0.066, 0.02), (0.07, 0.02, "s"), (0.052, 0.003), (0.0, 0.003)], 14, "M_Steel")
    for k in range(4):
        a = k * 1.7
        bolt(mb, (x1 - 0.2 + 0.022 * math.cos(a), mt + 0.003, z1 - 0.12 + 0.022 * math.sin(a)), (0, 1, 0), 0.007, 0.006, "M_Steel_Dark")
    hot = build(mb)
    # top-level, not under Hot_Settings: Unity's bakeAxisConversion misplaces nodes three levels deep (the trays)
    drawers = [drawer(i + 1, yb, yt, None) for i, (yb, yt) in enumerate(DRAWERS)]
    sm = MB("Screen_Settings")
    quad(sm, c + n * 0.002, n, up, 0.26, 0.195, "M_Screen_Settings")
    build(sm, weighted=False)
    return c + n * 0.002, n, up, drawers


# ---------------------------------------------------------------- whiteboard (Solo)
def hot_solo():
    mb = MB("Hot_Solo")
    cz, cy, w, h = 3.5, 1.68, 1.8, 1.125
    xf = X1 - 0.025
    quad(mb, (xf, cy, cz), (-1, 0, 0), (0, 1, 0), w, h, "M_Whiteboard")
    fw = 0.03
    frame_rect(mb, (X1, cy, cz), (-1, 0, 0), (0, 1, 0), w, h, fw, 0.035, "M_Aluminium", 0.004)
    for sy in (-1, 1):
        for sz in (-1, 1):
            rbox(mb, X1 - 0.039, X1, cy + sy * (h / 2 + fw / 2) - 0.022, cy + sy * (h / 2 + fw / 2) + 0.022,
                 cz + sz * (w / 2 + fw / 2) - 0.022, cz + sz * (w / 2 + fw / 2) + 0.022, "M_Plastic_Grey", 0.006, skip=("+x",))
    # pen tray with markers and an eraser
    ty = cy - h / 2 - fw
    rbox(mb, X1 - 0.1, X1, ty - 0.03, ty - 0.008, cz - 0.7, cz + 0.7, "M_Aluminium", 0.004, skip=("+x",))
    box(mb, X1 - 0.1, X1 - 0.095, ty - 0.008, ty + 0.004, cz - 0.7, cz + 0.7, "M_Aluminium", skip=("-y",))
    for i, m in enumerate(("M_Plastic_Red", "M_Plastic_Blue", "M_Plastic_Black", "M_Plastic_Green")):
        z = cz - 0.45 + i * 0.13
        x = X1 - 0.065 + 0.006 * (i % 2)
        rcyl(mb, (x, ty + 0.001, z - 0.055), (x, ty + 0.001, z + 0.02), 0.009, 8, "M_Plastic_White", 0.002)
        rcyl(mb, (x, ty + 0.001, z + 0.02), (x, ty + 0.001, z + 0.06), 0.0102, 8, m, 0.002)
        rcyl(mb, (x, ty + 0.001, z - 0.062), (x, ty + 0.001, z - 0.055), 0.0092, 8, m, 0.0)
    rbox(mb, X1 - 0.092, X1 - 0.042, ty - 0.008, ty + 0.012, cz + 0.25, cz + 0.4, "M_Foam", 0.003, skip=("-y",))
    rbox(mb, X1 - 0.094, X1 - 0.04, ty + 0.012, ty + 0.03, cz + 0.248, cz + 0.402, "M_Plastic_Blue", 0.006, skip=("-y",))
    # a clipboard on a nail beside it
    rbox(mb, X1 - 0.011, X1 - 0.004, 1.42, 1.76, 4.53, 4.77, WD, 0.002)
    box(mb, X1 - 0.0145, X1 - 0.011, 1.43, 1.725, 4.545, 4.755, "M_Paper", skip=("+x",))
    rbox(mb, X1 - 0.024, X1 - 0.0145, 1.7, 1.752, 4.59, 4.71, "M_Steel", 0.003, skip=("+x",))
    rcyl(mb, (X1 - 0.03, 1.77, 4.65), (X1, 1.77, 4.65), 0.003, 5, "M_Steel_Dark", 0.0)
    build(mb)
    return (X1 - 0.3, cy + h / 2 + 0.3, cz)


# ---------------------------------------------------------------- TV, radio shelf (Online)
def hot_online():
    mb = MB("Hot_Online")
    cz, cy = 1.4, 1.82
    sw, sh = 1.2, 0.75
    xb = X1 - 0.14
    K = "M_Plastic_Black"
    rbox(mb, xb, X1 - 0.105, cy - sh / 2 - 0.035, cy + sh / 2 + 0.035, cz - sw / 2 - 0.035, cz + sw / 2 + 0.035, K, 0.008)
    rbox(mb, X1 - 0.105, X1 - 0.06, cy - 0.3, cy + 0.3, cz - 0.5, cz + 0.5, K, 0.02, skip=("-x",))
    rbox(mb, X1 - 0.012, X1, cy - 0.2, cy + 0.2, cz - 0.2, cz + 0.2, "M_Steel_Dark", 0.004, skip=("+x",))
    rbox(mb, X1 - 0.06, X1 - 0.012, cy - 0.12, cy + 0.12, cz - 0.07, cz + 0.07, "M_Steel_Dark", 0.006, skip=("+x", "-x"))
    # shelf on two braced brackets
    sy = 1.0
    rbox(mb, X1 - 0.28, X1, sy - 0.03, sy, cz - 0.5, cz + 0.4, WP, 0.005, skip=("+x",), uv="r")
    for z in (cz - 0.4, cz + 0.3):
        box(mb, X1 - 0.006, X1, sy - 0.22, sy - 0.03, z - 0.015, z + 0.015, "M_PaintedMetal_Black", skip=("+x", "+y"))
        box(mb, X1 - 0.21, X1 - 0.006, sy - 0.036, sy - 0.03, z - 0.015, z + 0.015, "M_PaintedMetal_Black", skip=("+x", "+y"))
        beam(mb, (X1 - 0.19, sy - 0.04, z), (X1 - 0.01, sy - 0.2, z), 0.006, 0.018, "M_PaintedMetal_Black", up=(0, 0, 1))
    # the radio: rounded cream case, slatted grille, lit dial with a needle, two knobs, a handle and an aerial
    rz0, rz1, rx0, rx1 = cz - 0.42, cz + 0.08, X1 - 0.24, X1 - 0.05
    pillow(mb, ((rx0 + rx1) / 2, sy + 0.125, (rz0 + rz1) / 2), (1, 0, 0), (0, 1, 0), (0, 0, 1), (rx1 - rx0) / 2, 0.12, (rz1 - rz0) / 2,
           "M_PaintedMetal_Cream", r=0.03, k=2)
    rbox(mb, rx0 - 0.004, rx0, sy + 0.04, sy + 0.205, rz0 + 0.035, rz0 + 0.245, K, 0.003, skip=("+x",))
    for i in range(7):
        y = sy + 0.052 + i * 0.021
        box(mb, rx0 - 0.0075, rx0 - 0.004, y, y + 0.008, rz0 + 0.045, rz0 + 0.235, "M_Aluminium", skip=("+x",))
    rbox(mb, rx0 - 0.004, rx0, sy + 0.14, sy + 0.205, rz0 + 0.27, rz1 - 0.035, "M_Emissive_Radio", 0.003, skip=("+x",))
    box(mb, rx0 - 0.007, rx0 - 0.004, sy + 0.145, sy + 0.2, rz0 + 0.335, rz0 + 0.341, "M_Plastic_Red", skip=("+x",))
    for z in (rz0 + 0.31, rz1 - 0.075):
        rcyl(mb, (rx0, sy + 0.085, z), (rx0 - 0.024, sy + 0.085, z), 0.024, 12, K, 0.004, caps=(False, True))
        rcyl(mb, (rx0 - 0.024, sy + 0.085, z), (rx0 - 0.028, sy + 0.085, z), 0.014, 10, "M_Chrome", 0.002, caps=(False, True))
    for x in (rx0 + 0.03, rx1 - 0.03):
        for z in (rz0 + 0.04, rz1 - 0.04):
            rcyl(mb, (x, sy, z), (x, sy + 0.008, z), 0.012, 8, "M_Rubber", 0.0, caps=(False, False))
    tube(mb, fillet([(rx0 + 0.095, sy + 0.24, rz0 + 0.07), (rx0 + 0.095, sy + 0.305, rz0 + 0.07), (rx0 + 0.095, sy + 0.305, rz1 - 0.07),
                     (rx0 + 0.095, sy + 0.24, rz1 - 0.07)], 0.04, 3), 0.009, 8, "M_Aluminium")
    a0, a1 = Vector((rx1 - 0.04, sy + 0.24, rz0 + 0.03)), Vector((rx1 - 0.06, sy + 0.5, rz0 - 0.6))
    am = a0 + (a1 - a0) * 0.55
    cyl(mb, a0, am, 0.0045, 6, "M_Chrome", caps=False)
    cyl(mb, am, a1, 0.003, 5, "M_Chrome", caps=False)
    rcyl(mb, a1, a1 + (a1 - a0).normalized() * 0.012, 0.006, 6, "M_Chrome", 0.002)
    # a router beside it: two aerials, three green lights
    bx0, bx1, bz0, bz1 = X1 - 0.2, X1 - 0.07, cz + 0.14, cz + 0.36
    rbox(mb, bx0, bx1, sy, sy + 0.032, bz0, bz1, K, 0.006, skip=("-y",))
    for z in (bz0 + 0.03, bz1 - 0.03):
        cyl(mb, (bx1 - 0.012, sy + 0.02, z), (bx1 + 0.02, sy + 0.2, z + (0.03 if z > cz + 0.25 else -0.03)), 0.006, 6, K)
    for k in range(3):
        z = bz0 + 0.05 + k * 0.022
        box(mb, bx0 - 0.0025, bx0, sy + 0.012, sy + 0.018, z, z + 0.01, "M_Emissive_Led_Green", skip=("+x",))
    # leads down to the socket under the conduit
    tube(mb, [(X1 - 0.07, cy - 0.3, cz + 0.42), (X1 - 0.04, 1.3, cz + 0.52), (X1 - 0.035, 1.1, cz + 0.62), (X1 - 0.04, 1.07, cz + 0.66)], 0.006, 5, "M_Cable")
    tube(mb, [(bx1 - 0.01, sy + 0.012, bz1), (X1 - 0.05, sy + 0.012, bz1 + 0.15), (X1 - 0.04, sy + 0.04, cz + 0.62), (X1 - 0.04, 1.07, cz + 0.7)], 0.005, 5, "M_Cable")
    build(mb)
    sm = MB("Screen_Online")
    quad(sm, (xb - 0.003, cy, cz), (-1, 0, 0), (0, 1, 0), sw, sh, "M_Screen_Online")
    build(sm, weighted=False)
    # power light on the bezel's lower right corner (as seen from the room)
    led = MB("TV_PowerLed")
    lc = (xb - 0.002, cy - sh / 2 - 0.018, cz - sw / 2 + 0.04)
    box(led, xb - 0.004, xb, lc[1] - 0.004, lc[1] + 0.004, lc[2] - 0.01, lc[2] + 0.01, "M_TV_Led", skip=("+x",))
    build(led, pivot=lc, weighted=False)
    return Vector((xb - 0.003, cy, cz)), (X1 - 0.3, cy + sh / 2 + 0.28, cz)


# ---------------------------------------------------------------- trophy wall (Stats)
def hot_stats():
    mb = MB("Hot_Stats")
    z0, z1 = -3.05, 0.15
    # back panel with a capping, twin-slot uprights for the shelf brackets
    rbox(mb, X1 - 0.02, X1, 0.9, 2.7, z0, z1, WD, 0.004, skip=("+x",), uv="r")
    rbox(mb, X1 - 0.036, X1, 2.7, 2.74, z0 - 0.015, z1 + 0.015, WD, 0.006, skip=("+x",))
    spans = ((z0 + 0.05, -1.95), (-0.95, z1 - 0.05))
    for (a, b) in spans:
        for z in (a + 0.12, b - 0.12):
            rbox(mb, X1 - 0.03, X1 - 0.02, 1.08, 2.3, z - 0.013, z + 0.013, "M_Steel_Dark", 0.002, skip=("+x",))
    # low cabinet: recessed plinth, carcass, a plank top, four doors with bar handles
    box(mb, X1 - 0.41, X1, 0.0, 0.08, z0 + 0.03, z1 - 0.03, "M_PaintedMetal_Black", skip=("+x", "-y", "+y"))
    rbox(mb, X1 - 0.45, X1, 0.08, 0.81, z0, z1, WD, 0.005, skip=("+x", "+y"))
    rbox(mb, X1 - 0.465, X1, 0.81, 0.85, z0 - 0.015, z1 + 0.015, WP, 0.006, skip=("+x",), uv="r")
    for i in range(4):
        za, zb = z0 + 0.04 + i * 0.79, z0 + 0.04 + i * 0.79 + 0.75
        rbox(mb, X1 - 0.464, X1 - 0.45, 0.1, 0.795, za, zb, WP, 0.005, skip=("+x",), uv="r")
        hz = zb - 0.07 if i % 2 == 0 else za + 0.07
        rcyl(mb, (X1 - 0.488, 0.5, hz), (X1 - 0.488, 0.7, hz), 0.007, 8, "M_Aluminium", 0.002)
        for y in (0.53, 0.67):
            cyl(mb, (X1 - 0.464, y, hz), (X1 - 0.488, y, hz), 0.005, 6, "M_Aluminium", caps=False)
    # shelves either side of the stats screen, on tapered brackets
    for (a, b) in spans:
        for y in (1.25, 1.72, 2.19):
            rbox(mb, X1 - 0.3, X1 - 0.02, y - 0.03, y, a, b, WP, 0.005, skip=("+x",), uv="r")
            for z in (a + 0.12, b - 0.12):
                prism(mb, [(X1 - 0.02, y - 0.03, z - 0.004), (X1 - 0.2, y - 0.03, z - 0.004), (X1 - 0.2, y - 0.044, z - 0.004), (X1 - 0.02, y - 0.09, z - 0.004)],
                      (0, 0, 0.008), "M_PaintedMetal_Black", skip=(0, 3))
    # trophies are placed by the game on TrophySlot_01..24 (Trophies.fbx); three per shelf, six on the cabinet
    slots = []
    for (a, b) in spans:
        for y in (1.25, 1.72, 2.19):
            for i in range(3):
                slots.append(((X1 - 0.16, y, a + (b - a) * (i + 0.5) / 3), "shelf", round(2.7 - y if y > 2 else 0.38, 3)))
    for k in range(6):
        # forward on the top, clear of the shelf brackets; the shelves above leave 0.37 m
        slots.append(((X1 - 0.33, 0.85, -2.2 + 0.44 * k), "cabinet", 0.37))
    # the helmet on the cabinet top, visor to the room
    hb = Vector((X1 - 0.24, 0.85, -2.6))
    revolve(mb, hb, (0, 1, 0), [(0.1, 0.0), (0.108, 0.0, "s"), (0.128, 0.014), (0.143, 0.07), (0.146, 0.13), (0.136, 0.19), (0.106, 0.236), (0.06, 0.262),
                                (0.0, 0.27)], 18, "M_PaintedMetal_Orange", mats=["M_Rubber"] + ["M_PaintedMetal_Orange"] * 7)
    revolve(mb, hb, (0, 1, 0), [(0.1475, 0.082), (0.151, 0.13), (0.1415, 0.186)], 10, "M_Glass_Dark", arc=(-68, 68), ref=(-1, 0, 0))
    revolve(mb, hb, (0, 1, 0), [(0.109, 0.2385), (0.062, 0.2655), (0.0, 0.2735)], 3, "M_PaintedMetal_White", arc=(-14, 14), ref=(-1, 0, 0))
    # stats screen in the middle
    cz, cy = -1.45, 1.72
    rbox(mb, X1 - 0.08, X1 - 0.02, cy - 0.255, cy + 0.255, cz - 0.38, cz + 0.38, "M_Plastic_Black", 0.008, skip=("+x",))
    build(mb)
    sm = MB("Screen_Stats")
    quad(sm, (X1 - 0.083, cy, cz), (-1, 0, 0), (0, 1, 0), 0.7, 0.4375, "M_Screen_Stats")
    build(sm, weighted=False)
    return Vector((X1 - 0.083, cy, cz)), (X1 - 0.35, 2.95, cz), slots


# ---------------------------------------------------------------- the lit sign on the back wall
def logo_sign():
    mb = MB("Logo_Sign")
    w, h = 3.2, 3.2 / LOGO_ASPECT
    cy = 3.42
    bw, bh = w + 0.12, h + 0.14
    zf = Z0 + 0.16
    rbox(mb, -bw / 2, bw / 2, cy - bh / 2, cy + bh / 2, Z0 + 0.09, zf, "M_PaintedMetal_Black", 0.008, skip=("-z",))
    # a slim aluminium edge round the face, stand-offs to the wall, the feed up to the roof
    frame_rect(mb, (0, cy, zf - 0.012), (0, 0, 1), (0, 1, 0), bw - 0.04, bh - 0.04, 0.025, 0.02, "M_Aluminium", 0.004)
    for x in (-bw / 2 + 0.2, bw / 2 - 0.2):
        for y in (cy - bh / 2 + 0.15, cy + bh / 2 - 0.15):
            cyl(mb, (x, y, Z0 + 0.09), (x, y, Z0 + 0.006), 0.02, 8, "M_Steel", caps=False)
    conduit(mb, [(bw / 2 - 0.3, cy + bh / 2, Z0 + 0.12), (bw / 2 - 0.3, cy + bh / 2 + 0.12, Z0 + 0.014), (bw / 2 - 0.3, CHORD_Y - 0.1, Z0 + 0.014)], every=9, rad=0.03)
    quad(mb, (0, cy, Z0 + 0.005), (0, 0, 1), (0, 1, 0), bw + 0.5, bh + 0.45, "M_Emissive_SignHalo")
    quad(mb, (0, cy, zf + 0.003), (0, 0, 1), (0, 1, 0), w, h, "M_Logo")
    build(mb)
    return (0, cy, Z0 + 0.6), (0, cy + bh / 2 + 0.05, zf)
