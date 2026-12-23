"""marks468.py : 원화 앞모습에서 얼굴 기준점 478개를 찾는다(MediaPipe, 이 PC에서만 돈다) → out/marks.npz (원화 4배 그림 픽셀)"""
import sys, numpy as np, mediapipe as mp; from PIL import Image, ImageDraw
from mediapipe.tasks import python as mpp; from mediapipe.tasks.python import vision
D = "../faceenv_dl/"; o = vision.FaceLandmarkerOptions(base_options=mpp.BaseOptions(model_asset_buffer=open(D + "face_landmarker.task", "rb").read()), output_facial_transformation_matrixes=True, num_faces=1); det = vision.FaceLandmarker.create_from_options(o)
def find(path, box, k=2.):
    a = Image.open(path).convert("RGBA"); b = Image.new("RGBA", a.size, (150, 155, 160, 255)); b.alpha_composite(a); c = b.convert("RGB").crop(box); c = c.resize((int(c.width * k), int(c.height * k)), 3); r = det.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=np.asarray(c).copy()))
    if not r.face_landmarks: return None, None, c
    p = np.array([[q.x * c.width, q.y * c.height, q.z * c.width] for q in r.face_landmarks[0]]); g = c.copy(); w = ImageDraw.Draw(g); [w.ellipse((x - 1.5, y - 1.5, x + 1.5, y + 1.5), fill=(0, 255, 0)) for x, y, _ in p]; return p / k + np.array([box[0], box[1], 0]), np.array(r.facial_transformation_matrixes[0]), g
if __name__ == "__main__":
    Y = lambda y: int(3160 + (y - 2372) * 4 / 3); out = {}; pic = []
    for n, cx in (("F", 1027), ("FR", None)):
        if cx is None: al = np.asarray(Image.open(f"../rgba4/{n}.png"))[..., 3] > 127; r = np.nonzero(al[Y(270):Y(400)].any(0))[0]; cx = (r[0] + r[-1]) // 2
        p, m, g = find(f"../rgba4/{n}.png", (cx - 260, Y(130), cx + 260, Y(560)), 1.6); print(n, None if p is None else (p.shape, p[[1, 152, 10, 33, 263, 61, 291]].round(1).tolist())); pic.append(g)
        if p is not None: out[n] = p; out["M" + n] = m; print(m.round(3).tolist())
    np.savez("out/marks.npz", **out); s = Image.new("RGB", (sum(i.width for i in pic), pic[0].height)); x = 0
    for i in pic: s.paste(i, (x, 0)); x += i.width
    s.save("../pv/keep/marks.png")
