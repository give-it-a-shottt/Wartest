"""만들어진 모양과 원화를 맞대는 도구. 좌표는 Unity 기준(x 오른쪽, y 위, z 앞), 단위 m."""
import numpy as np, os
from PIL import Image
from scipy import ndimage as nd
S = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); W, H = 1536, 2432; FLOOR = H - 60; TALL = 1.79; PX = TALL / 2208      # 원화 1픽셀 = PX m
YAW = dict(F=0, FR=45, R=90, BR=135, B=180, BL=225, L=270, FL=315)                      # 보는 사람이 앞에서 오른쪽으로 돌아간 각도


def eye(yaw):
    """화면의 (오른쪽, 위, 보는 이를 향한 쪽) 축. 앞에서 보면 병사의 오른쪽(+x)이 화면 왼쪽이다."""
    a = np.radians(yaw); back = np.array([np.sin(a), 0, np.cos(a)]); return np.stack([np.array([-np.cos(a), 0, np.sin(a)]), np.array([0, 1., 0]), back])


def scatter(v, f, per=2.2, seed=0):
    """겉면에 고르게 뿌린 점. per = 원화 1픽셀 넓이당 점 수"""
    t = v[f]; n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); ar = np.linalg.norm(n, axis=1) / 2; k = np.maximum(1, np.ceil(ar / PX ** 2 * per)).astype(int); i = np.repeat(np.arange(len(f)), k); r = np.random.default_rng(seed).random((len(i), 2)).astype(np.float32); s = np.sqrt(r[:, :1]); return i, t[i, 0] * (1 - s) + t[i, 1] * s * (1 - r[:, 1:]) + t[i, 2] * s * r[:, 1:]


def to_px(p, yaw, warp=None):
    q = p @ eye(yaw).T; return W / 2 + q[:, 0] / PX, FLOOR - q[:, 1] / PX, q[:, 2]


def depth(p, yaw, shift=(0, 0), k=1):
    """가장 앞에 있는 점의 거리. k = 해상도를 낮추는 배율"""
    x, y, d = to_px(p, yaw); x = ((x + shift[0]) / k).astype(int); y = ((y + shift[1]) / k).astype(int); w, h = W // k, H // k; ok = (x >= 0) & (x < w) & (y >= 0) & (y < h); z = np.full(h * w, -9., np.float32); np.maximum.at(z, y[ok] * w + x[ok], d[ok].astype(np.float32)); return z.reshape(h, w)


def alpha(name, folder="rgba"): return np.asarray(Image.open(os.path.join(S, folder, name + ".png")))[..., 3] > 127


def iou(a, b): return (a & b).sum() / max(1, (a | b).sum())


def collar(y, z):
    """머리와 옷깃의 경계에서 잰 높이(m). 0보다 크면 머리와 목, 작으면 옷 쪽이다. 뒤는 옷깃이 높아 경계도 올라간다."""
    return y - 1.522 - .36 * np.clip(-z - .005, 0, .08)
