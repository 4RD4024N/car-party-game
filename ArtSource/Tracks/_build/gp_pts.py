
import math
def arcpts(cx, cy, R, a0, a1, n):
    return [(cx + R * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + R * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

# parameters (metres)
MAIN_X0, T1_CX, T1_R = -150.0, 290.0, 36.0
TOP = 280.0
RET_Y = TOP - 2 * T1_R            # return leg y
LL_R = 100.0                       # long fast left (U turn)
LL_CX = -10.0
BACK_Y = RET_Y - 2 * LL_R
BACK_X1 = 330.0
S_R = 40.0
OV_R = 76.0
NORTH_X = -270.0
FIN_R = 55.0

def gp_pts():
    P = [(-60, TOP), (60, TOP), (170, TOP), (T1_CX, TOP)]
    P += arcpts(T1_CX, TOP - T1_R, T1_R, 90, -90, 4)[1:]
    P += [(T1_CX - 55, RET_Y), (T1_CX - 95, RET_Y), (T1_CX - 125, RET_Y - 17), (T1_CX - 160, RET_Y - 19), (T1_CX - 195, RET_Y - 3), (LL_CX + 40, RET_Y)]
    P += arcpts(LL_CX, RET_Y - LL_R, LL_R, 90, 270, 6)[1:]
    P += [(LL_CX + 90, BACK_Y), (LL_CX + 190, BACK_Y), (BACK_X1 - 40, BACK_Y), (BACK_X1, BACK_Y)]
    P += arcpts(BACK_X1, BACK_Y - S_R, S_R, 90, 0, 3)[1:]
    P += arcpts(BACK_X1 + 2 * S_R, BACK_Y - S_R, S_R, 180, 270, 3)[1:]
    ex, ey = BACK_X1 + 2 * S_R, BACK_Y - 2 * S_R
    P += [(ex + 25, ey)]
    P += arcpts(ex + 25, ey - OV_R, OV_R, 90, -90, 6)[1:]
    by = ey - 2 * OV_R
    P += [(ex - 100, by), (150, by), (-50, by), (NORTH_X + FIN_R + 40, by)]
    P += arcpts(NORTH_X + FIN_R, by + FIN_R, FIN_R, -90, -180, 3)[1:]
    P += [(NORTH_X, by + 150), (NORTH_X, by + 300), (NORTH_X, TOP - FIN_R - 60)]
    P += arcpts(NORTH_X + FIN_R, TOP - FIN_R, FIN_R, 180, 90, 3)[1:]
    P += [(NORTH_X + FIN_R + 50, TOP), (NORTH_X + FIN_R + 100, TOP)]
    return P
