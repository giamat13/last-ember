"""Fire and smoke out of a small simulation of hot gas: no pictures of others needed.

python -I Tools/make_fire_textures.py Assets/_Game/Art/Textures/Fire [flames] [smoke]
T_Flames_Sheet: 8 x 8 frames of one looping fire, 24 a second, left to right and top to bottom. r = heat, g = flame cover (soft edge), b = soot.
T_Smoke_Sheet: 2 x 2 different puffs. rg = which way the surface faces, b = how deep inside, a = cover.
"""
import sys
import numpy as np
from PIL import Image

target = sys.argv[1]
what = sys.argv[2:] or ["flames", "smoke"]


class Gas:
    """Moving air on a grid of n x n cells, one unit wide. Row 0 is the bottom."""
    def __init__(self, n, seed):
        self.n, self.rng = n, np.random.default_rng(seed)
        self.u, self.v = np.zeros((n, n), np.float32), np.zeros((n, n), np.float32)
        self.yy, self.xx = np.mgrid[0:n, 0:n].astype(np.float32)
        k = np.fft.fftfreq(n) * 2 * np.pi
        kx, ky = np.meshgrid(k[: n // 2 + 1], k)
        self.kx, self.ky, k2 = kx, ky, kx ** 2 + ky ** 2
        k2[0, 0] = 1
        self.k2 = k2
        edge = np.minimum(np.minimum(self.xx, n - 1 - self.xx), np.minimum(self.yy + 12, n - 1 - self.yy)) / n
        self.quiet = np.clip(edge / 0.06, 0, 1)

    def carry(self, q, dt):
        x = np.clip(self.xx - self.u * dt * self.n, 0, self.n - 1.001)
        y = np.clip(self.yy - self.v * dt * self.n, 0, self.n - 1.001)
        x0, y0 = x.astype(np.int32), y.astype(np.int32)
        fx, fy = x - x0, y - y0
        a, b, c, d = q[y0, x0], q[y0, x0 + 1], q[y0 + 1, x0], q[y0 + 1, x0 + 1]
        return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

    def sharp(self, q, dt):
        """MacCormack: carries without blurring, kept inside the values around."""
        f = self.carry(q, dt)
        back = self.carry(f, -dt)
        out = f + 0.5 * (q - back)
        return np.clip(out, f - 0.12, f + 0.12)

    def step(self, dt, lift, curl, swell):
        u, v = self.u, self.v
        w = np.gradient(v, axis=1) - np.gradient(u, axis=0)
        gy, gx = np.gradient(np.abs(w))
        m = np.sqrt(gx * gx + gy * gy) + 1e-5
        u, v = u + dt * curl * gy / m * w, v - dt * curl * gx / m * w + dt * lift
        self.u, self.v = u, v
        u, v = self.carry(u, dt) * self.quiet, self.carry(v, dt) * self.quiet
        U, V = np.fft.rfft2(u), np.fft.rfft2(v)
        div = (self.kx * U + self.ky * V + 1j * np.fft.rfft2(swell / self.n)) / self.k2     # burning gas swells: this is what makes flames fat
        self.u = np.fft.irfft2(U - self.kx * div, s=u.shape).astype(np.float32)
        self.v = np.fft.irfft2(V - self.ky * div, s=u.shape).astype(np.float32)


def wave(rng, t, x, count, fast):
    """Slow smooth noise in -1..1 along x that changes with time."""
    out = np.zeros_like(x)
    for f, p, q, a in rng:
        out += a * np.sin(x * f * count + p + np.sin(t * q * fast + p * 3) * 2)
    return out / sum(r[3] for r in rng)


def flames():
    n, frames, over, sub = 256, 64, 16, 5
    g = Gas(n, 4)
    rng = np.random.default_rng(12)
    ripples = [(rng.uniform(10, 45), rng.uniform(0, 6), rng.uniform(2, 7), rng.uniform(0.4, 1)) for _ in range(7)]
    heat = np.zeros((n, n), np.float32)
    x, y = g.xx / n - 0.5, g.yy / n
    dt, shots = 1 / 24 / sub, []
    for i in range(40 + frames + over):
        for s in range(sub):
            t = (i + s / sub) / 24
            bed = np.clip(1.15 - (np.abs(x + 0.03 * np.sin(t * 2.3)) / 0.185) ** 4, 0, 1) * np.clip(1 - np.abs(y - 0.045) / 0.035, 0, 1)
            heat = np.maximum(heat, bed * np.clip(0.75 + 0.75 * wave(ripples, t, x, 1.0, 1.0), 0, 1))
            g.u += dt * (2.5 * wave(ripples, t * 0.8 + 5, y * 0.8 + x * 0.3, 1.0, 1.0) * (heat > 0.05))
            g.step(dt, 4.6 * heat - 0.5 * g.v, 5.0, 7.0 * heat * (heat > 0.25) * np.clip(1 - y / 0.45, 0, 1))
            heat = np.clip(g.sharp(heat, dt), 0, 1.0)
            heat = np.clip(heat - dt * (0.75 + 0.8 * (1 - heat) + 3.0 * np.clip(np.abs(x) - 0.16, 0, 1)), 0, 1) * g.quiet
        if i >= 40:
            shots.append(heat.copy())
    # the end runs over into the beginning
    out = [shots[i] if i >= over else shots[i] * (i / over) + shots[i + frames] * (1 - i / over) for i in range(frames)]
    sheet = np.zeros((n * 8, n * 8, 3), np.float32)
    for i, h in enumerate(out):
        cover = np.clip((h - 0.03) / 0.22, 0, 1)
        cover = cover * cover * (3 - 2 * cover) * np.clip((y - 0.02) / 0.07, 0, 1)            # no hard foot: the wood hides it
        gy, gx = np.gradient(h)
        rim = np.clip(np.hypot(gx, gy) * 14, 0, 1)                              # flames are thin sheets: brightest where one looks along them
        bright = np.clip(h * 0.75 + rim * 0.45 * cover, 0, 1)
        r, c = i // 8, i % 8
        sheet[r * n:r * n + n, c * n:c * n + n] = np.dstack((bright, cover, h))[::-1]
    Image.fromarray((sheet * 255 + 0.5).astype(np.uint8)).save(f"{target}/T_Flames_Sheet.png")
    print("flames: cover %.2f, heat max %.2f, height %.2f" % ((sheet[..., 1] > 0.5).mean(), sheet[..., 0].max(), np.mean([np.where((h > 0.1).any(1))[0].max() / n for h in out])))


def smoke():
    n = 512
    sheet = np.zeros((n * 2, n * 2, 4), np.float32)
    f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None] ** 2
    soft = lambda q, cells: np.fft.ifft2(np.fft.fft2(q) * np.exp(-f * 2 * (np.pi * cells) ** 2)).real
    for k in range(4):
        rng = np.random.default_rng(30 + k)
        yy, xx = np.mgrid[0:n, 0:n] / n - 0.5
        noise = lambda power: (lambda q: (q - q.mean()) / q.std())(np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) / np.maximum(f, 6 / n ** 2) ** (power / 2)).real)
        wx, wy = xx + noise(1.8) * 0.012, yy + noise(1.8) * 0.012                   # frays the outlines
        deep = np.zeros((n, n))
        for size, count, spread in ((0.15, 10, 0.13), (0.09, 36, 0.21), (0.05, 90, 0.27)):       # billows on billows
            for _ in range(count):
                way, far = rng.uniform(0, 6.283), spread * np.sqrt(rng.uniform())
                r = size * rng.uniform(0.7, 1.25)
                d = 1 - ((wx - np.cos(way) * far) ** 2 + (wy - np.sin(way) * far) ** 2) / r ** 2
                q = np.sqrt(np.clip(d, 0, 1)) * r + 0.16 * np.clip(1 - far / 0.3, 0, 1) * (d > 0)
                deep = np.maximum(deep, q)
        deep = soft(deep, 4) / 0.30
        veil = np.clip(1 - np.hypot(xx, yy) / 0.46, 0, 1)
        cover = np.clip(soft(deep, 9) * 1.5, 0, 1) ** 1.2 * np.clip(veil * 2.2, 0, 1) ** 1.5 * np.clip(0.85 + noise(1.6) * 0.12, 0, 1)
        gy, gx = np.gradient(soft(deep, 3) * n * 0.22)
        z = 1 / np.sqrt(1 + gx * gx + gy * gy)
        r, c = k // 2, k % 2
        sheet[r * n:r * n + n, c * n:c * n + n] = np.dstack((-gx * z * 0.5 + 0.5, gy * z * 0.5 + 0.5, np.clip(deep, 0, 1), cover))
    Image.fromarray((np.clip(sheet, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f"{target}/T_Smoke_Sheet.png")
    print("smoke: cover %.2f" % sheet[..., 3].mean())


for w in what:
    {"flames": flames, "smoke": smoke}[w]()
