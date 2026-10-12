
import sys
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
import lobby_a as A
A.build()
per, total = A.L.stats()
print("PART1_OK", total, len(A.OBJS["ROAD"]), len(A.OBJS["SOLID"]))
A.L.finish(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_tmp_part1.blend")
