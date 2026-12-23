"""원화(A 자세)에서 읽은 관절 위치. 앞모습 픽셀(1536x2432)과 옆모습에서 잰 깊이."""
import numpy as np
from fig import PX, W, FLOOR
def at(x, y, z): return np.array([-(x - W / 2) * PX, (FLOOR - y) * PX, z])       # 앞모습: 병사의 오른쪽(+x)이 그림 왼쪽
A = dict(hips=np.array([0, .925, .0]), spine=np.array([0, 1.06, -.005]), chest=np.array([0, 1.225, -.010]), neck=np.array([0, 1.484, -.015]), head=np.array([-.005, 1.549, .0]), top=np.array([-.005, 1.765, .01]))
for s, k in (("R", 1), ("L", -1)):
    m = lambda x, y, z: (lambda p: np.array([p[0] * k, p[1], p[2]]))(at(x, y, z))
    A["upper" + s] = m(545, 640, -.02); A["fore" + s] = m(438, 955, -.025); A["hand" + s] = m(329, 1260, .040); A["tip" + s] = m(314, 1350, .057)      # 소매 단면의 중심을 재서 맞췄다
    A["thigh" + s] = m(672, 1265, 0.); A["shin" + s] = m(635, 1745, -.01); A["foot" + s] = m(622, 2235, -.05); A["toe" + s] = m(588, 2325, .11)
if __name__ == "__main__": np.savez("out/joints_A.npz", **A); print({k: v.round(3).tolist() for k, v in A.items()})
