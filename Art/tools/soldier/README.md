# 적 병사 만들기

제미나이로 뽑은 원화(`Art/원화/적_병사/`)에서 게임용 3D 병사를 만드는 과정이다. 전부 이 PC에서 돌고, 유료 사이트를 쓰거나 그림을 인터넷에 올리지 않는다.

## 다시 만들기

Git Bash에서 실행한다. 약 6분 걸린다.

```
cd Art/tools/soldier/gen
PY=<아나콘다 python.exe> PY_UV=<xatlas가 깔린 python.exe> bash make.sh 4096
```

결과는 `art/`(모델과 텍스처)와 `pv/`(미리보기)에 나온다. 게임에 넣으려면 아래 네 파일을 덮어쓴다. `.meta` 파일은 건드리지 않는다.

- `art/Models/Soldier.fbx` → `Assets/Game/Art/Models/`
- `art/Textures/Soldier_Color.png`, `Soldier_Mask.png`, `Soldier_Normal.png` → `Assets/Game/Art/Textures/`

**덮어쓰기 전에 물어본다.** 인물은 다 만든 뒤에 `Art/캐릭터/`의 블렌더 파일에서 손으로 더 고친다. 여기서 다시 만든 파일을 넣으면 그때 고친 것이 사라진다. `Art/tools/edit/README.md`를 먼저 읽는다.

필요한 것: Blender 5.3, Python(numpy, scipy, Pillow, scikit-image), xatlas.

## 순서

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 1 부위별 모양 | `run.py`, `parts.sh` | 원화 7방향에서 몸통, 군화 등의 모양을 만든다 (TRELLIS, 부위마다 4~7분) |
| 2 자리 맞춤 | `place.py`, `boots.py` | 부위를 원화의 크기와 윤곽에 맞춘다 |
| 3 얼굴 | `marks468.py`, `newface.py` | 원화에서 기준점 468개를 찾아 좌우 대칭인 얼굴 면과 얼굴 그림을 만든다 (MediaPipe) |
| 4 합치기 | `vol.py`, `assemble.py`, `headnew.py` | 부위를 한 덩어리로 잇고 얼굴, 귀, 턱끈을 새로 단다 |
| 5 줄이기 | `low.py`, `weights.py`, `uv.py` | 삼각형을 줄이고(얼굴은 덜 줄임) 뼈 무게와 UV를 구한다 |
| 6 색과 재질 | `bake.py`, `colour.py`, `dress.py` | 원화의 색을 입히고, 안 보이는 곳을 채우고, 요철과 거칠기를 굽는다 |
| 7 내보내기 | `aim.py`, `build.py` | 총 겨눈 자세로 옮기고 뼈대와 거리별 모델 3단계를 붙인다 |

`make.sh`는 보관된 결과에서 시작해 3단계의 `newface.py`부터 7단계까지 돌린다. 1단계와 `marks468.py`는 도구를 따로 깔아야 한다.

## 지킬 것

- **얼굴은 항상 좌우 대칭.** 모양과 색 모두 한쪽 반을 거울처럼 옮긴다.
- 얼굴과 턱끈은 AI가 만든 모양을 그대로 쓰지 않는다. 턱끈이 살에 녹아 붙고 눈과 입술이 뭉개진다.
- 뼈 이름과 관절 위치(`pv/cache/joints.npz`)는 그대로 둔다. 바꾸면 게임의 동작 코드가 맞지 않는다.

## 쓴 도구와 허락 조건

| 도구 | 조건 | 비고 |
|---|---|---|
| TRELLIS (코드, 가중치) | MIT | 가중치 약 3.7GB. 여기에 넣지 않았다. 새 캐릭터의 1단계에만 필요하다 |
| DINOv2 | Apache 2.0 | TRELLIS가 쓴다 |
| Real-ESRGAN | BSD 3-Clause | 원화 4배 확대 (`upscale.py`) |
| MediaPipe 얼굴 모델 | Apache 2.0 | `faceenv_dl/`에 들어 있다 |
| xatlas | MIT | UV 펴기 |
