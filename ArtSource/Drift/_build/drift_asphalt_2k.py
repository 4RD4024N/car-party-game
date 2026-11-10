# Drift limaninin asfalt dokusu, 2048 dikissiz: Drift_Asphalt_BaseColor_2K.png ve Drift_Asphalt_Normal_2K.png.
# Eski 1K dokunun ortalama rengini ve kontrastini korur (degerler asagida sabit); tasli agrega, ince tane ve yumusak lekeler ekler.
#   python ArtSource/Drift/_build/drift_asphalt_2k.py
import os
import numpy as np
from PIL import Image

N = 2048
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Assets", "_Game", "Art", "Drift", "Textures"))
rng = np.random.default_rng(126)
f = np.fft.fftfreq(N)
radius = np.sqrt(f[:, None] ** 2 + f[None, :] ** 2)


def band(lo, hi):
    """Seamless noise holding wavelengths between lo and hi pixels, normalised to unit deviation."""
    spec = np.fft.fft2(rng.standard_normal((N, N)))
    k = (radius >= 1.0 / hi) & (radius <= 1.0 / lo)
    n = np.real(np.fft.ifft2(spec * k))
    return (n - n.mean()) / (n.std() + 1e-9)


def blur(a, px):
    g = np.exp(-(radius * N) ** 2 * (np.pi * px / N) ** 2 * 2)
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


# The old 1K texture's mean colour and deviation (it was replaced by this one).
mean, dev = np.array([0.306, 0.314, 0.312]), 0.0112

blotch = band(300, 2048)          # slow light and dark patches
mid = band(20, 120)               # the binder's unevenness
grain = band(1.5, 5)              # fine sand
# Aggregate: small stones, a share of them poking out light grey, a share dark.
stones = blur(rng.standard_normal((N, N)), 2.2)
stones = (stones - stones.mean()) / stones.std()
light = np.clip((stones - 1.6) * 1.8, 0, 1)
dark = np.clip((-stones - 1.9) * 1.5, 0, 1)

shade = 0.45 * blotch + 0.35 * mid + 0.55 * grain + 1.6 * light - 0.9 * dark
shade = (shade - shade.mean()) / shade.std()
colour = mean[None, None, :] + shade[..., None] * dev * 1.05
colour += (light[..., None] * np.array([0.02, 0.015, 0.0]))  # the stones a touch warmer
colour = np.clip(colour, 0, 1)
Image.fromarray((colour * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "Drift_Asphalt_BaseColor_2K.png"), optimize=True)

# Height: the stones raised, grain and binder low; the normal from its slope (wrapping, so it tiles).
height = 1.0 * blur(np.clip(stones - 0.9, 0, None), 0.8) + 0.18 * grain + 0.25 * mid
strength = 2.2
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
nrm = np.stack([-dx, dy, np.ones_like(dx)], -1)
nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
Image.fromarray(((nrm * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "Drift_Asphalt_Normal_2K.png"), optimize=True)
print("mean", colour.reshape(-1, 3).mean(0).round(3), "dev", round(float(colour.reshape(-1, 3).std(0).mean()), 4))
