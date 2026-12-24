"""효과음: CC0(저작권 없음)로 공개된 녹음을 잘라 다듬고, 큰 폭발은 여러 소리를 겹쳐 만든다.
쓰는 법: python sounds.py 받은_묶음_폴더 나올_폴더      출처는 Assets/Game/Resources/Sounds/출처.txt"""
import sys, os, subprocess, numpy as np
from scipy.signal import butter, sosfilt, resample_poly
R = 44100; SRC, OUT = sys.argv[1:3]; rng = np.random.default_rng(5); G = SRC + '/guns/Prepared SFX Library/'; cache = {}
def load(p):
    if p not in cache: cache[p] = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True).stdout, '<f4').astype(float)
    return cache[p]
def filt(x, f, kind='low', o=2): return sosfilt(butter(o, f, kind, fs=R, output='sos'), x)
def cut(p, at, dur, fade=.35):
    """가장 큰 첫 순간의 5ms 앞에서 자른다"""
    x = load(p); i = int(max(0, at - .06) * R); w = np.abs(x[i:i + int(.14 * R)]); k = i + int(np.argmax(w > .35 * w.max())); a = max(0, k - int(.004 * R)); y = x[a:a + int(dur * R)].copy(); n = int(fade * R); n = min(n, len(y)); y[-n:] *= np.linspace(1, 0, n) ** 2; y[:40] *= np.linspace(0, 1, 40); return y
def slow(x, k): return resample_poly(x, 100, int(100 * k))
def thump(dur, f0, f1, dec): t = np.arange(int(dur * R)) / R; return np.sin(2 * np.pi * (f1 * t + (f0 - f1) * (1 - np.exp(-18 * t)) / 18)) * np.exp(-dec * t)
def rumble(dur, f, dec, attack=.03): t = np.arange(int(dur * R)) / R; y = filt(rng.normal(size=len(t)), f, 'low', 2); y /= np.abs(y).max(); return y * np.clip(t / attack, 0, 1) * np.exp(-dec * t)
def crackle(dur, dec, rate=90):
    """흙과 조각이 떨어지는 소리"""
    n = int(dur * R); y = np.zeros(n)
    for t in rng.uniform(.12, dur * .85, int(rate * dur)):
        i = int(t * R); m = min(int(.018 * R), n - i); y[i:i + m] += rng.normal(size=m) * np.exp(-np.arange(m) / R * 320) * np.exp(-dec * t) * rng.uniform(.2, 1)
    return filt(y, (300, 5200), 'band')
def mix(*parts):
    n = max(len(p) + int(d * R) for p, g, d in parts); y = np.zeros(n)
    for p, g, d in parts: i = int(d * R); y[i:i + len(p)] += p / max(1e-6, np.abs(p).max()) * g
    return y
def valley(x, gain=.10):
    """골짜기에서 되돌아오는 메아리"""
    y = np.concatenate([x, np.zeros(int(1.5 * R))]); w = filt(x, 900)
    for d, g in ((.31, 1), (.47, .8), (.72, .6), (1.03, .4), (1.37, .25)): i = int(d * R); m = min(len(w), len(y) - i); y[i:i + m] += w[:m] * g * gain
    return y
def save(name, k, y, loud):
    """50ms 동안의 가장 큰 세기를 맞추고, 넘치는 꼭대기는 부드럽게 눌러 준다"""
    y = filt(y, 28, 'high'); w = int(.05 * R); e = np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'valid').max()) if len(y) > w else np.sqrt((y ** 2).mean()); y = np.tanh(y * loud / e); y *= .93 / max(.93, np.abs(y).max()); n = min(len(y), int(.03 * R)); y[-n:] *= np.linspace(1, 0, n)
    d = os.path.join(OUT, name); os.makedirs(d, exist_ok=True); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(R), '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', f'{d}/{name}_{k}.ogg'], input=y.astype('<f4').tobytes(), check=True)
    s = np.abs(np.fft.rfft(y[:int(.3 * R)])) ** 2; f = np.fft.rfftfreq(min(len(y), int(.3 * R)), 1 / R); a = np.abs(y); print(f'{name}_{k} {len(y) / R:.2f}s 정점 {a.max():.2f} 세기 {np.sqrt((y[:w] ** 2).mean()):.2f} 시작 {np.argmax(a > .5 * a.max()) / R * 1000:.0f}ms 밝기 {(s * f).sum() / s.sum():.0f}Hz')
def many(name, list_, loud, crisp=0.):
    """crisp: 작은 스피커에서도 들리게 높은 소리를 얹는 만큼"""
    for k, y in enumerate(list_): save(name, k, y + filt(y, 2200, 'high') * crisp + filt(y, (500, 2200), 'band') * crisp * .5, loud)
AR, AK, SKS, TK, MN = G + 'AR-15/', G + 'AK-47/', G + 'SKS/', G + 'Tikka/', G + 'Mosin Nagant/'; B, F, W, S = SRC + '/bangs/', SRC + '/sfx/', SRC + '/wood/', SRC + '/steps/'
def find(root, name):
    for d, _, fs in os.walk(root):
        if name in fs: return os.path.join(d, name)
    raise FileNotFoundError(name)
def steps(p, top=6):
    """발소리 묶음을 한 걸음씩 나눈다"""
    x = load(p); w = int(.01 * R); m = np.abs(x[:len(x) // w * w]).reshape(-1, w).max(1); out = []; i = 0
    while i < len(m) and len(out) < top:
        if m[i] > .30 * m.max(): out.append(cut(p, i * .01, .34, .16)); i += 26
        else: i += 1
    return out
if __name__ == '__main__':
    many('PlayerShot', [mix((cut(p, t, 1.15, .7), 1, 0), (thump(.25, 130, 46, 19), .42, 0)) for p, t in ((AR + 'D_32P.wav', .70), (AR + 'D_32P.wav', 5.65), (AR + 'D_24P.wav', .55), (AR + 'D_24P.wav', 3.91))], .34, 1.6)
    many('EnemyShot', [mix((cut(p, t, 1.3, .8), 1, 0), (thump(.2, 150, 60, 24), .22, 0)) for p, t in ((AK + 'C_28P.wav', .61), (AK + 'C_28P.wav', 3.25), (AK + 'C_28P.wav', 6.02), (AK + 'C_31P.wav', .33), (AK + 'C_31P.wav', 4.41))], .32, 1.0)
    many('HeavyShot', [mix((cut(SKS + 'U_19P.wav', t, .95, .6), 1, 0), (thump(.24, 112, 44, 20), .5, 0)) for t in (2.61, 8.01, 12.79)], .34, 1.4)
    many('SniperShot', [valley(mix((cut(p, t, 2.0, 1.2), 1, 0), (thump(.4, 105, 34, 12), .5, 0)), .12) for p, t in ((TK + 'W_24P.wav', .75), (TK + 'W_24P.wav', 5.37), (MN + 'M_26P.wav', 1.14))], .38, 1.6)
    big = [B + n for n in ('cannon_02.ogg', 'cannon_05.ogg', 'fw_06.ogg')]
    many('Cannon', [valley(mix((slow(load(p), .62), 1, 0), (cut(MN + 'M_26P.wav', 6.10, .8, .5), .45, 0), (thump(1.1, 92, 30, 4.2), .9, 0), (rumble(2.8, 240, 1.7), .55, .02), (load(p), .5, 0)), .16) for p in big], .42, 1.2)
    many('Boom', [mix((slow(load(p), .50), 1, 0), (load(find(F, 'explosion.ogg')), .55, 0), (thump(1.6, 78, 26, 2.6), .9, 0), (rumble(3.4, 200, 1.35), .7, .03), (crackle(2.8, .9), .30, .25), (load(p), .5, 0)) for p in (big[0], big[2], B + 'bang_06.ogg')], .42, 1.2)
    many('FarGun', [filt(valley(mix((slow(load(p), .42), 1, 0), (thump(1.6, 60, 24, 2.4), .9, 0), (rumble(3.4, 180, 1.1, .08), .7, .04)), .3), 950) for p in big], .30)
    many('FarBlast', [filt(mix((slow(load(p), .40), .9, 0), (thump(1.6, 52, 25, 2.2), .8, 0), (rumble(3.2, 160, 1.2, .10), .9, .03)), 800) for p in (big[0], B + 'bang_10.ogg', big[2])], .30)
    many('Rocket', [mix((slow(load(p), .85), 1, 0), (filt(rng.normal(size=int(1.7 * R)), (250, 2600), 'band') * np.clip(np.arange(int(1.7 * R)) / R / .05, 0, 1) * np.exp(-2.6 * np.arange(int(1.7 * R)) / R), .5, .02), (thump(.6, 90, 32, 9), .6, 0)) for p in (B + 'cannon_03.ogg', B + 'bang_08.ogg')], .38)
    many('Footstep', [y for n in ('leaves01.ogg', 'leaves02.ogg', 'gravel.ogg') for y in steps(find(S, n), 3)], .13)
    many('FootHard', steps(find(S, 'stone01.ogg'), 5), .13)
