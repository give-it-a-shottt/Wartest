"""홍보 영상을 잇는다. 재료는 실행 파일의 -film으로 찍은 mp4, 음악은 Art/audio/music.py의 trailer, 소리는 -film 이름.wav로 받은 ear_이름.wav (같은 초에서 시작한 것).
쓰는 법: python Art/tools/trailer.py 재료폴더 나올파일.mp4 [ko|en]      (ffmpeg가 있어야 한다)
한 마디는 3초이고, 장면은 마디나 반 마디에 맞춰 바뀐다."""
import os, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__)); FONTS = os.path.join(HERE, '..', 'fonts'); SRC, OUT = sys.argv[1], sys.argv[2]; EN = len(sys.argv) > 3 and sys.argv[3] == 'en'; W, H, FPS = 1920, 1080, 60
PAPER, AMBER, DIM = (238, 232, 218), (238, 178, 84), (168, 164, 153)


def font(name, size):
    f = ImageFont.truetype(os.path.join(FONTS, name), size)
    if 'wght' in name: f.set_variation_by_axes([560])
    return f
def text(path, rows, y=None, shade=0):
    """[(글, 글꼴, 크기, 색, 자간)] 을 가운데에 놓은 투명 그림"""
    im = Image.new('RGBA', (W, H)); d = ImageDraw.Draw(im); hs = [int(r[2] * 1.45) for r in rows]; at = (H - sum(hs)) / 2 if y is None else y
    for (t, f, size, color, gap), h in zip(rows, hs):
        f = font(f, size); w = sum(f.getlength(c) + gap for c in t) - gap; x = (W - w) / 2
        for c in t: d.text((x, at), c, font=f, fill=color + (255,)); x += f.getlength(c) + gap
        at += h
    if shade: dark = Image.new('RGBA', (W, H), (0, 0, 0, 255)); dark.putalpha(im.getchannel('A').filter(ImageFilter.GaussianBlur(shade)).point(lambda v: min(255, int(v * 1.6)))); im = Image.alpha_composite(dark, im)
    im.save(path)


NS, BHS = 'NotoSansKR_wght.ttf', 'BlackHanSans-Regular.ttf'
def clip(name): e = os.path.join(SRC, name + '_en.mp4'); return e if EN and os.path.exists(e) else os.path.join(SRC, name + '.mp4')   # 글이 찍히는 장면은 영어판을 따로 찍어 둔다
def T(ko, en): return en if EN else ko
def line(ko, en, size=54): return [(T(ko, en), NS, size, PAPER, 3)]


# (재료, 재료 안의 시작 초, 길이 초, 글, 글이 뜨는 초, 글의 아래 여백이면 True)   재료가 None이면 검은 화면
from trailer_cuts import CUTS


LIFT = dict(hill=1.42, blow=1.26, flares=1.16, scope=1.12, gunnery=1.10, after=1.06)      # 밤 장면은 밝은 방에서도 보이게 조금 든다
BT709 = ['-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709']


def main():
    tmp = os.path.join(SRC, 'cut_en' if EN else 'cut'); os.makedirs(tmp, exist_ok=True); parts = []; total = 0.
    for i, (name, start, length, words, low) in enumerate(CUTS(T, line, NS, BHS, PAPER, AMBER, DIM)):
        out = os.path.join(tmp, f'{i:02d}.mp4'); parts.append(out); cmd = ['ffmpeg', '-v', 'error', '-y']
        cmd += ['-f', 'lavfi', '-i', f'color=c=black:s={W}x{H}:r={FPS}'] if name is None else ['-ss', str(start), '-i', clip(name)]
        f = f'[0:v]fps={FPS},scale={W}:{H}:in_color_matrix=bt601:out_color_matrix=bt709,setsar=1' + (f',eq=contrast=1.04:saturation=1.05:gamma={LIFT.get(name, 1.04)},vignette=PI/9' if name else '')
        if words:
            png = os.path.join(tmp, f'{i:02d}.png'); text(png, words, 830 if low else None, 0 if name is None else 22); cmd += ['-loop', '1', '-framerate', str(FPS), '-i', png]
            f += f'[v];[1:v]format=rgba,fade=t=in:st=0.25:d=0.5:alpha=1,fade=t=out:st={max(.8, length - .55):.2f}:d=0.45:alpha=1[t];[v][t]overlay=0:0:shortest=0'
        cmd += ['-filter_complex', f + '[o]', '-map', '[o]', '-t', f'{length}', '-an', '-c:v', 'libx264', '-preset', 'fast', '-crf', '15', '-pix_fmt', 'yuv420p', *BT709, out]; subprocess.run(cmd, check=True); total += length
    lst = os.path.join(tmp, 'list.txt'); open(lst, 'w', encoding='utf-8').write(''.join(f"file '{os.path.basename(p)}'\n" for p in parts)); print('길이', total)
    # 소리: 음악 위에 싸움터 소리를 낮게 깐다. ear_이름.wav가 있으면 그 장면의 자리에 놓는다
    ins, mix, at, k = ['-i', os.path.join(SRC, 'trailer.ogg')], ['[1:a]volume=1.0[m0]'], 0., 1
    for (name, start, length, *_) in CUTS(T, line, NS, BHS, PAPER, AMBER, DIM):
        w = os.path.join(SRC, f'ear_{name}.wav')
        if name and os.path.exists(w): ins += ['-i', w]; k += 1; ms = int(at * 1000); mix.append(f'[{k}:a]atrim={start}:{start + length + .25},asetpts=PTS-STARTPTS,afade=t=in:d=0.06,afade=t=out:st={length}:d=0.25,volume={1.0 if name in ('blow', 'hunt') else 0.55},adelay={ms}|{ms}[m{k - 1}]')
        at += length
    graph = ';'.join(mix) + ';' + ''.join(f'[m{j}]' for j in range(k)) + f'amix=inputs={k}:normalize=0:duration=first,alimiter=limit=0.84:level=false,afade=t=out:st={total - 1.6}:d=1.6[a]'
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', lst, *ins, '-filter_complex', graph, '-map', '0:v', '-map', '[a]', '-t', str(total), '-c:v', 'libx264', '-preset', 'medium', '-crf', '18', '-maxrate', '16M', '-bufsize', '24M', '-pix_fmt', 'yuv420p', *BT709, '-c:a', 'aac', '-b:a', '256k', '-movflags', '+faststart', OUT], check=True)


if __name__ == '__main__': main()
