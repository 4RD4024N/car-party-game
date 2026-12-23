"""Letters of the players' number plates: one picture for every plate in the game.
Run: python ArtSource/Plates/gen_plate_letters.py  ->  Assets/_Game/Resources/Plate/PlateLetters.png

10 x 5 cells of 100 x 200 pixels from the top left, in the order of LETTERS; Cars/CarPlate.cs (Letters, cells) reads them the same way.
Then: an empty cell (plate white), the holder's black, the screws' steel."""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game")
LETTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÇĞİÖŞÜ"
CELL_W, CELL_H, COLUMNS, SIZE = 100, 200, 10, 1024
PLATE, INK, HOLDER, STEEL = (236, 236, 228), (22, 24, 30), (20, 21, 23), (150, 153, 158)
CAP, WIDEST = 158, 86        # a letter's height; W and M are squeezed to the width
TALLEST = 178                # with its accent or cedilla
SS = 4

font = ImageFont.truetype(os.path.join(ROOT, "UI", "Fonts", "BarlowCondensed-Bold.ttf"), 900)
box = font.getbbox("H")
top, base = box[1], box[3]
scale = CAP * SS / (base - top)

sheet = Image.new("RGB", (SIZE, SIZE), PLATE)
for i, letter in enumerate(LETTERS):
    x0, y0, x1, y1 = font.getbbox(letter)
    assert x1 > x0, letter
    mask = Image.new("L", (x1 - x0, y1 - y0), 0)
    ImageDraw.Draw(mask).text((-x0, -y0), letter, font=font, fill=255)
    w, h = (x1 - x0) * scale, (y1 - y0) * scale
    accented = letter in "ÇĞİÖŞÜQ"          # and the Q for its tail
    # an accented letter is made lower as a whole, so it stays inside the plate
    if accented:
        w, h = w * 0.95, min(h, TALLEST * SS)
    w = min(w, WIDEST * SS)
    mask = mask.resize((round(w), round(h)), Image.LANCZOS)
    cell = Image.new("L", (CELL_W * SS, CELL_H * SS), 0)
    if accented:
        y = (CELL_H * SS - mask.height) // 2
    else:
        y = round((CELL_H - CAP) / 2 * SS + (y0 - top) * scale)
    cell.paste(mask, ((cell.width - mask.width) // 2, y))
    at = (i % COLUMNS * CELL_W, i // COLUMNS * CELL_H)
    sheet.paste(INK, (at[0], at[1], at[0] + CELL_W, at[1] + CELL_H), cell.resize((CELL_W, CELL_H), Image.LANCZOS))
for i, colour in enumerate((PLATE, HOLDER, STEEL)):
    n = len(LETTERS) + i
    x, y = n % COLUMNS * CELL_W, n // COLUMNS * CELL_H
    sheet.paste(colour, (x, y, x + CELL_W, y + CELL_H))
sheet.save(os.path.join(ROOT, "Resources", "Plate", "PlateLetters.png"), optimize=True)
