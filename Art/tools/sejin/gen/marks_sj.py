"""marks_sj.py : 큰 얼굴 그림과 전신 앞모습에서 얼굴 기준점 478개를 찾는다(MediaPipe, 이 PC에서만 돈다) → out/marks.npz"""
import sys, os, numpy as np, mediapipe as mp; from PIL import Image, ImageDraw
from mediapipe.tasks import python as mpp; from mediapipe.tasks.python import vision
D = os.environ.get("FACEENV", "../../soldier/faceenv_dl/"); o = vision.FaceLandmarkerOptions(base_options=mpp.BaseOptions(model_asset_buffer=open(os.path.join(D, "face_landmarker.task"), "rb").read()), output_facial_transformation_matrixes=True, num_faces=1); det = vision.FaceLandmarker.create_from_options(o)
def find(im, box, k):
    a = im.convert("RGBA"); b = Image.new("RGBA", a.size, (150, 155, 160, 255)); b.alpha_composite(a); c = b.convert("RGB").crop(box); c = c.resize((int(c.width * k), int(c.height * k)), 3); r = det.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=np.asarray(c).copy()))
    if not r.face_landmarks: return None, None, c
    p = np.array([[q.x * c.width, q.y * c.height, q.z * c.width] for q in r.face_landmarks[0]]); g = c.copy(); w = ImageDraw.Draw(g); [w.ellipse((x - 1.5, y - 1.5, x + 1.5, y + 1.5), fill=(0, 255, 0)) for x, y, _ in p]; return p / k + np.array([box[0], box[1], 0]), np.array(r.facial_transformation_matrixes[0]), g
out, pic = {}, []; big = Image.open(sys.argv[1])
for n, im, box, k in (("BIG", big, (860, 0, 1860, 1230), .8), ("F", Image.open("../rgba4/F.png"), (724, 180, 1324, 900), 1.4), ("FR", Image.open("../rgba4/FR.png"), (724, 180, 1324, 900), 1.4), ("FL", Image.open("../rgba4/FL.png"), (724, 180, 1324, 900), 1.4)):
    p, m, g = find(im, box, k); print(n, None if p is None else p[[1, 152, 10, 33, 263, 61, 291]].round(1).tolist()); pic.append(g.resize((int(g.width * 900 / g.height), 900)))
    if p is not None: out[n] = p; out["M" + n] = m; r = m[:3, :3] / np.linalg.norm(m[:3, 0]); print("   고개 각도(좌우, 위아래, 기울기)", np.degrees([np.arctan2(r[0, 2], r[2, 2]), np.arcsin(-r[1, 2]), np.arctan2(r[1, 0], r[1, 1])]).round(1))
np.savez("out/marks.npz", **out); s = Image.new("RGB", (sum(i.width for i in pic), 900)); x = 0
for i in pic: s.paste(i, (x, 0)); x += i.width
s.save("../pv/keep/marks.png"); print(s.size)
