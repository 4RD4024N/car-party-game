
import math
XA, XB, HR = 262.0, 388.0, 38.0

def hairpin(cx, cy, R, ccw, start_ang_deg, n=5):
    pts = []
    for k in range(n):
        a = math.radians(start_ang_deg + (180.0 * k / (n - 1)) * (1 if ccw else -1))
        pts.append((cx + R * math.cos(a), cy + R * math.sin(a)))
    return pts

APEX = [(XA - HR, 0.0), (XB + HR, 2 * HR), (XA - HR, 4 * HR), (XB + HR, 6 * HR)]
SAPEX = [(-272, -190), (-325, -310)]

def mountain_pts():
    R = HR
    P = [(0, -400), (95, -400), (170, -400), (235, -398), (335, -352), (400, -280), (413, -200), (402, -120), (388, -80), (350, -52)]
    y0 = -R
    P += [(330, y0 + 0 - 0)]
    P = P[:-1] + [(320, y0)]
    P += hairpin(XA, y0 + R, R, False, -90)
    P += [(XA + 50, y0 + 2 * R), (XB - 40, y0 + 2 * R)]
    P += hairpin(XB, y0 + 3 * R, R, True, -90)
    P += [(XB - 50, y0 + 4 * R), (XA + 40, y0 + 4 * R)]
    P += hairpin(XA, y0 + 5 * R, R, False, -90)
    P += [(XA + 50, y0 + 6 * R), (XB - 40, y0 + 6 * R)]
    P += hairpin(XB, y0 + 7 * R, R, True, -90)
    P += [(XB - 60, y0 + 8 * R), (255, y0 + 8 * R + 22), (170, y0 + 8 * R + 52), (60, 322), (-50, 345), (-150, 362), (-235, 355), (-295, 325), (-325, 270), (-322, 205), (-298, 140),
          (-305, 70), (-306, 0), (-305, -70), (-298, -135), (-272, -190), (-300, -250), (-328, -310), (-292, -362), (-215, -392), (-120, -400)]
    return P
