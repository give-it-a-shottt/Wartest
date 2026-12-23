"""원화(A 자세)에서 읽은 관절 위치. 앞모습 픽셀(1536x2432)과 옆모습에서 잰 깊이."""
import numpy as np
from fig import PX, W, FLOOR
def at(x, y, z): return np.array([-(x - W / 2) * PX, (FLOOR - y) * PX, z])       # 앞모습: 병사의 오른쪽(+x)이 그림 왼쪽
A = dict(hips=np.array([0, .925, .0]), spine=np.array([0, 1.06, -.005]), chest=np.array([0, 1.225, -.010]), neck=np.array([0, 1.475, -.015]), head=np.array([0, 1.54, .0]), top=np.array([0, 1.765, .01]))
for s, k in (("R", 1), ("L", -1)):
    m = lambda x, y, z: (lambda p: np.array([p[0] * k, p[1], p[2]]))(at(x, y, z))
    A["upper" + s] = m(545, 640, -.02); A["fore" + s] = m(385, 925, -.03); A["hand" + s] = m(288, 1190, .04); A["tip" + s] = m(262, 1290, .075)
    A["thigh" + s] = m(660, 1265, 0.); A["shin" + s] = m(622, 1740, .012); A["foot" + s] = m(592, 2235, -.02); A["toe" + s] = m(575, 2325, .11)
