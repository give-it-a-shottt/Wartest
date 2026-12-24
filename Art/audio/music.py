"""귀가의 음악: 피아노와 현악기를 수식으로 만들어 연주한다. 남의 곡이나 녹음은 쓰지 않는다.
쓰는 법: python music.py 나올_폴더 [곡 이름]      (ffmpeg가 있어야 한다)"""
import sys, os, subprocess, numpy as np
from scipy.signal import fftconvolve, butter, sosfilt
R = 44100; rng = np.random.default_rng(11)
N = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
def hz(n):
    k = N[n[0]] + n.count('#') - n[1:].count('b'); return 440.0 * 2 ** ((k + (int(n[-1]) + 1) * 12 - 69) / 12)
def low(x, f, o=2): return sosfilt(butter(o, f, 'low', fs=R, output='sos'), x, axis=0)
def high(x, f, o=2): return sosfilt(butter(o, f, 'high', fs=R, output='sos'), x, axis=0)

def piano(f, dur, vel):
    """현의 배음은 조금씩 높게 어긋나고, 높은 배음일수록 먼저 사라진다. 망치 소리를 얹는다."""
    hold = dur + .9; n = int(min(hold + 1.2, 9) * R); t = np.arange(n) / R; out = np.zeros(n); b = 2.2e-4 * (f / 262) ** 1.3; soft = .55 + .9 * vel
    for k in range(1, 22):
        h = f * k * np.sqrt(1 + b * k * k)
        if h > 9000: break
        a = np.sin(np.pi * k * .118) / k ** (1.55 / soft); d = (.42 + .0011 * h) * (f / 262) ** .35
        for det, w in ((-.35, .5), (.28, .5)): out += w * a * np.sin(2 * np.pi * (h + det * h / 900) * t + rng.uniform(0, 6.28)) * (.72 * np.exp(-d * 2.6 * t) + .28 * np.exp(-d * .62 * t))
    out *= np.clip(t / .004, 0, 1); knock = low(rng.normal(size=n), 900) * np.exp(-t * 70) * .10; out += knock
    off = np.clip((hold - t) / .45, 0, 1) ** 2; return out * off * vel * .5
def strings(f, dur, vel, bright=1400, attack=.9):
    """여럿이 함께 켜는 현: 조금씩 어긋난 톱니파 여덟 개에 느린 떨림"""
    n = int((dur + 1.6) * R); t = np.arange(n) / R; out = np.zeros(n)
    for v in range(8):
        cents = rng.normal(0, 6); vib = np.clip((t - .5) / 1.2, 0, 1) * 5.5 * np.sin(2 * np.pi * rng.uniform(4.6, 5.6) * t + rng.uniform(0, 6.28)); ph = np.cumsum(f * 2 ** ((cents + vib) / 1200)) / R + rng.uniform(); out += 2 * (ph % 1) - 1
    out = low(low(out / 8, bright), bright * 2.2) + low(rng.normal(size=n), 3000) * .006
    env = np.clip(t / attack, 0, 1) ** 1.4 * np.clip((dur + 1.5 - t) / 1.5, 0, 1) ** 1.5; return high(out, 70) * env * vel * .42
def drum(vel, f=52, dec=5.0):
    n = int(1.6 * R); t = np.arange(n) / R; return (np.sin(2 * np.pi * (f * t + (f * .9) * (1 - np.exp(-22 * t)) / 22)) * np.exp(-dec * t) + low(rng.normal(size=n), 420) * np.exp(-26 * t) * .9) * vel
def hall(x, secs=2.8, wet=.3, dark=3400):
    n = int(secs * R); t = np.arange(n) / R; out = np.zeros((len(x) + n, 2))
    for c in range(2):
        ir = low(rng.normal(size=n), dark) * np.exp(-6.2 * t / secs) + low(rng.normal(size=n), 700) * np.exp(-4.6 * t / secs) * .8; ir[:int(.012 * R)] = 0; ir /= np.sqrt((ir ** 2).sum()); w = fftconvolve(x[:, c], ir); out[:len(w), c] += w[:len(out)] * wet
    out[:len(x)] += x; return out

class Score:
    def __init__(s, bpm, beats): s.beat = 60 / bpm; s.len = beats * s.beat; s.x = np.zeros((int((s.len + 12) * R), 2))
    def put(s, y, at, pan=0.0):
        i = int((at * s.beat + rng.uniform(0, .012)) * R); y = y[:len(s.x) - i]; a = (pan + 1) * np.pi / 4; s.x[i:i + len(y), 0] += y * np.cos(a) * 1.3; s.x[i:i + len(y), 1] += y * np.sin(a) * 1.3
    def line(s, notes, at, vel, make=piano, pan=0.0, **k):
        for n, d in notes:
            if n != '-':
                for m in n.split('+'): s.put(make(hz(m), d * s.beat, vel * rng.uniform(.92, 1.06), **k), at, pan)
            at += d
        return at
    def done(s, name, folder, wet=.3, secs=2.8, loop=True, peak=.80):
        y = hall(s.x, secs, wet); n = int(s.len * R)
        if loop: tail = y[n:n * 2]; y = y[:n].copy(); y[:len(tail)] += tail            # 꼬리를 앞에 겹쳐 이음매를 없앤다
        else: y = y[:int((s.len + 6) * R)]; e = int(5 * R); y[-e:] *= np.linspace(1, 0, e)[:, None] ** 1.5
        y = high(y, 32); y *= peak / np.abs(y).max(); y = np.tanh(y * 1.15) / np.tanh(1.15)
        p = subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(R), '-ac', '2', '-i', '-', '-c:a', 'libvorbis', '-q:a', '4', os.path.join(folder, name + '.ogg')], input=y.astype('<f4').tobytes()); rms = 20 * np.log10(np.sqrt((y ** 2).mean())); print(name, f'{len(y) / R:.1f}s rms {rms:.1f} dB peak {np.abs(y).max():.2f}', 'ok' if p.returncode == 0 else 'fail')

CH = {'Dm': 'D3 A3 D4 F4', 'Bb': 'Bb2 F3 Bb3 D4', 'F': 'F2 C3 A3 C4', 'C': 'C3 G3 C4 E4', 'Gm': 'G2 D3 Bb3 D4', 'A': 'A2 E3 A3 C#4', 'Asus': 'A2 E3 A3 D4', 'Am': 'A2 E3 A3 C4', 'FA': 'A2 F3 A3 C4'}
A1 = [('A4', 1.5), ('D5', .5), ('F5', 2), ('E5', 1), ('D5', 1), ('Bb4', 2), ('C5', 1.5), ('A4', .5), ('C5', 2), ('G4', 1), ('A4', 1), ('G4', 2)]
A2 = [('A4', 1.5), ('D5', .5), ('F5', 1), ('G5', 1), ('A5', 1.5), ('G5', .5), ('F5', 2), ('D5', 1), ('F5', 1), ('E5', 1), ('D5', 1), ('E5', 2), ('C#5', 2)]
A3 = [('Bb4', 1), ('D5', 1), ('G5', 2), ('F5', 1), ('E5', 1), ('D5', 2), ('E5', 1.5), ('C5', .5), ('G4', 2), ('D5', 4)]
END = [('Bb4', 1), ('D5', 1), ('G5', 2), ('F5', 1), ('E5', 1), ('D5', 2), ('C5', 1), ('E5', 1), ('G5', 2), ('F5', 2), ('A5', 2)]
def arp(s, chords, at, vel, wide=False):
    for c in chords:
        a, b, d, e = CH[c].split(); seq = [a, b, d, e, d, b, d, b] if not wide else [a, b, d, e, b, d, e, d]
        for i, n in enumerate(seq): s.put(piano(hz(n), .9 * s.beat, vel * (1 if i == 0 else .62) * rng.uniform(.9, 1.08)), at + i * .5, -.25)
        at += 4
    return at
def pad(s, chords, at, vel, bright=900, beats=4):
    for c in chords:
        for i, n in enumerate(CH[c].split()): s.put(strings(hz(n), beats * s.beat, vel * (.9 if i == 0 else .7), bright), at, (-.5, -.15, .2, .5)[i])
        at += beats
    return at

def home(folder, name='main', ending=False):
    """제목: 혼자 치는 피아노에 현이 조용히 들어온다. 끝: 같은 가락이 밝은 화음으로 끝난다."""
    first, second = ['Dm', 'Bb', 'F', 'C'], ['Dm', 'Bb', 'Gm', 'A']; third = ['Gm', 'Bb', 'C', 'F' if ending else 'Dm']
    s = Score(60 if ending else 63, 4 * (20 if ending else 18)); at = arp(s, ['Dm', 'Dm'], 0, .34)
    s.line(A1, at, .62, pan=.15); at = arp(s, first, at, .36); s.line(A2, at, .66, pan=.15); at = arp(s, second, at, .38)
    pad(s, first + third, at, .50 if ending else .34, 1300 if ending else 950); s.line(A1, at, .74, pan=.15)
    if ending: s.line([(n.replace('5', '4').replace('A4', 'A3').replace('Bb4', 'Bb3') if n != '-' else n, d) for n, d in A1], at, .30, strings, -.3, bright=1700)
    at = arp(s, first, at, .44, True); s.line(END if ending else A3, at, .74, pan=.15); at = arp(s, third, at, .42, True)
    if ending: pad(s, ['Bb', 'F'], at, .42, 1200); s.line([('D5', 1), ('F5', 1), ('Bb5', 2), ('A5', 4)], at, .5); arp(s, ['Bb'], at, .34); s.put(piano(hz('F2'), 5, .4), at + 4, -.2); s.put(piano(hz('C4'), 5, .3), at + 4.1, 0)
    s.done(name, folder, .34, 3.2, not ending)
def story(folder):
    """이야기 장면: 말소리를 가리지 않게 낮은 현과 띄엄띄엄한 피아노"""
    s = Score(54, 64); ch = ['Dm', 'Gm', 'Bb', 'Asus', 'Dm', 'FA', 'Gm', 'A']; pad(s, ch, 0, .40, 520, 8)
    s.line([('-', 2), ('A4', 3), ('F4', 3), ('-', 1), ('G4', 2), ('D4', 5), ('-', 2), ('F4', 1), ('D4', 5), ('-', 1), ('E4', 3), ('D4', 4), ('-', 2), ('A4', 2), ('D5', 4), ('-', 1), ('C5', 2), ('A4', 5), ('-', 1), ('Bb4', 2), ('G4', 5), ('-', 1), ('E4', 3), ('C#4', 4)], 0, .40, pan=.1); s.done('story', folder, .42, 3.8)
def tense(folder):
    """고비의 끝: 북과 낮은 현의 짧은 되풀이. 총소리 아래에 깔린다."""
    s = Score(92, 64)
    for bar in range(16):
        root = ['D2', 'D2', 'Bb1', 'C2'][bar // 4 % 4]; r2 = root[:-1] + str(int(root[-1]) + 1); rise = .75 + .25 * (bar % 8) / 7
        for i, a in enumerate([1, .55, .7, .55, .9, .55, .7, .8]): s.put(strings(hz(r2 if i != 7 else {'D': 'F3', 'B': 'D3', 'C': 'E3'}[root[0]]), .22 * s.beat, .85 * a * rise, 1100, .02), bar * 4 + i * .5, -.3 if i % 2 else .3)
        for b, v in ((0, 1), (1.5, .55), (2, .8), (3.5, .5)) if bar % 4 != 3 else ((0, 1), (1, .7), (2, .85), (2.5, .5), (3, .9), (3.5, .7)): s.put(drum(v * .8), bar * 4 + b, 0)
        if bar % 2 == 0:
            for n in {'D': 'D4+A4', 'B': 'D4+F4', 'C': 'E4+G4'}[root[0]].split('+'): s.put(strings(hz(n), 7.4 * s.beat, .34 * rise, 1000, 2.0), bar * 4, .35)
    s.done('tense', folder, .24, 1.8)
def won(folder):
    """고비를 넘었을 때의 짧은 마디"""
    s = Score(66, 8); s.line([('D5', .5), ('F5', .5), ('A5', 3)], 0, .55); pad(s, ['Bb', 'F'], 0, .5, 1300, 3); s.put(drum(.7), 0); s.done('won', folder, .4, 3.0, False)
def fell(folder):
    s = Score(56, 6); s.line([('A3+F4', 1), ('G3+D4', 1), ('D3+A3', 4)], 0, .5); pad(s, ['Dm'], 0, .45, 500, 5); s.done('fell', folder, .45, 3.6, False)
def trailer(folder):
    """홍보 영상: 한 마디가 3초. 혼자 치는 피아노(0) → 북과 현이 쌓인다(12) → 가장 큰 곳(24) → 다리가 끊기고 멎는다(36) → 다시 피아노(39) → 제목(54)"""
    s = Score(80, 80); roots = ['D2', 'Bb1', 'F2', 'C2']
    s.line([('A4', 3), ('D5', 1), ('F5', 4)], 0, .95, pan=.1); s.put(piano(hz('D3'), 4, .7), 0, -.2); s.put(piano(hz('Bb2'), 4, .7), 4, -.2)
    arp(s, ['F', 'C'], 8, .62); s.line(A1[6:], 8, .95, pan=.15); pad(s, ['F', 'C'], 8, .60, 800); [s.put(drum(.34 + .05 * k), 8 + k * 2, 0) for k in range(4)]
    for bar in range(4, 12):
        root = roots[bar % 4]; r2 = root[:-1] + str(int(root[-1]) + 1); full = bar >= 8; rise = .62 + .05 * (bar - 4)
        for i, a in enumerate([1, .55, .7, .55, .9, .55, .7, .8]): s.put(strings(hz(r2), .24 * s.beat, 1.0 * a * rise, 1300 if full else 950, .02), bar * 4 + i * .5, -.3 if i % 2 else .3)
        for b, v in ((0, 1), (1.5, .55), (2, .85), (3, .4), (3.5, .6)) if bar % 4 != 3 else ((0, 1), (1, .7), (2, .85), (2.5, .6), (3, .95), (3.25, .6), (3.5, .8), (3.75, .9)): s.put(drum(v * (.62 if full else .46)), bar * 4 + b, 0)
    pad(s, ['Dm', 'Bb', 'F', 'C'], 16, .62, 1000); pad(s, ['Dm', 'Bb', 'F', 'C'], 32, .95, 1900); s.line(A1, 16, .95, pan=.15); s.line([(n.replace('5', '4').replace('A4', 'A3').replace('Bb4', 'Bb3'), d) for n, d in A1], 16, .55, strings, -.3, bright=1500)
    s.line(A2[:7] + [('D5', 1), ('F5', 1), ('G5', 2), ('E5', 2)], 32, 1.15, pan=.15); s.line(A2[:7] + [('D5', 1), ('F5', 1), ('G5', 2), ('E5', 2)], 32, .85, strings, .3, bright=2400)
    for k in range(3): s.put(drum(.52, 44 - 5 * k, 2.6), 48 + k * .04, 0)                        # 다리가 끊긴다
    s.put(strings(hz('D2'), 5, .5, 500, .05), 48, 0); s.line([('A4', 2), ('F4', 2), ('G4', 1.5), ('D4', 2.5)], 52, .9, pan=.1); s.put(piano(hz('Bb2'), 4, .6), 52, -.2); s.put(piano(hz('G2'), 4, .6), 56, -.2)
    pad(s, ['Gm', 'Bb', 'C'], 60, .85, 1200); arp(s, ['Gm', 'Bb', 'C'], 60, .62, True); s.line(A3[:8], 60, 1.05, pan=.15)
    s.put(drum(.6, 48, 3.2), 72, 0); pad(s, ['F'], 72, 1.0, 1400, 6); s.line([('F4+A4+C5+F5', 6)], 72, .8); s.put(piano(hz('F2'), 6, .5), 72, -.2); s.done('trailer', folder, .34, 3.4, False, .88)
if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); all_ = dict(main=home, ending=lambda f: home(f, 'ending', True), story=story, tense=tense, won=won, fell=fell, trailer=trailer)
    for k in (sys.argv[2:] or [k for k in all_ if k != 'trailer']): all_[k](out)
