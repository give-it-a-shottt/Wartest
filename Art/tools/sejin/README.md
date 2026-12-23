# 오세진 만들기

제미나이로 뽑은 원화(`Art/원화/오세진/`)에서 게임용 3D 인물을 만드는 과정이다. 전부 이 PC에서 돌고, 유료 사이트를 쓰거나 그림을 인터넷에 올리지 않는다. 적 병사와 같은 방식이고 뼈대도 같다. 다른 점만 여기에 적는다. 도구와 허락 조건은 `Art/tools/soldier/README.md`에 있다.

## 다시 만들기

Git Bash에서 실행한다. 약 6분 걸린다.

```
cd Art/tools/sejin/gen
PY=<아나콘다 python.exe> PY_UV=<xatlas가 깔린 python.exe> bash make.sh 4096
```

결과는 `art/`(모델과 텍스처)와 `pv/`(미리보기)에 나온다. 게임에 넣으려면 아래 네 파일을 덮어쓴다. `.meta` 파일은 건드리지 않는다.

- `art/Models/Sejin.fbx` → `Assets/Game/Art/Models/`
- `art/Textures/Sejin_Color.png`, `Sejin_Mask.png`, `Sejin_Normal.png` → `Assets/Game/Art/Textures/`

**덮어쓰기 전에 물어본다.** 인물은 다 만든 뒤에 `Art/캐릭터/`의 블렌더 파일에서 손으로 더 고친다. 여기서 다시 만든 파일을 넣으면 그때 고친 것이 사라진다. `Art/tools/edit/README.md`를 먼저 읽는다.

## 쓴 그림

| 그림 | 쓴 곳 |
|---|---|
| `전신_8방향_1.png` | 몸의 모양, 옷과 군화의 색, 머리의 옆과 뒤 |
| `얼굴_정면.png` | 얼굴의 모양과 색, 앞머리 선 |
| `전신_8방향_2.png` | 쓰지 않았다. 보관만 한다 |

## 순서

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 1 자르기 | `cut8.py`, `upscale.py` | 8방향 그림을 한 명씩 투명 배경으로 자르고 4배로 키운다 |
| 2 부위별 모양 | `run.py`, `nohands.py`, `hull.py`, `detail.py` | 상체, 몸통, 머리, 군화의 모양을 만든다. 바지는 여덟 방향의 윤곽으로 깎은 덩어리에서 시작한다 |
| 3 자리 맞춤 | `place.py`, `boots.py`, `padd.py`, `marksfit.py` | 부위를 원화의 크기와 윤곽에 맞추고, 주머니와 이름표를 제자리로 옮긴다 |
| 4 얼굴 | `marks_sj.py`, `newface.py` | 큰 얼굴 그림에서 기준점 468개를 찾아 좌우 대칭인 얼굴 면과 얼굴 그림을 만든다 |
| 5 합치기 | `vol.py`, `headnew.py`, `assemble.py` | 머리를 대칭으로 다시 빚고, 부위를 한 덩어리로 잇는다 |
| 6 줄이기 | `low.py`, `weights.py`, `uv.py` | 삼각형을 줄이고(얼굴은 덜 줄임) 뼈 무게와 UV를 구한다 |
| 7 색과 재질 | `bake.py`, `headcol.py`, `colour.py`, `dress.py` | 원화의 색을 입히고, 안 보이는 곳을 채우고, 요철과 거칠기를 굽는다 |
| 8 내보내기 | `aim.py`, `build.py` | 총 든 자세로 옮기고 뼈대와 거리별 모델 3단계를 붙인다 |

`make.sh`는 보관된 부위별 모양에서 시작해 3단계의 `marksfit.py`부터 8단계까지 돌린다.

## 지킬 것

- **얼굴은 항상 좌우 대칭.** 모양과 색 모두 한쪽 반(그의 왼쪽)을 거울처럼 옮긴다.
- 뼈 이름과 관절 위치(`pv/cache/joints.npz`)는 적 병사와 같게 둔다. 바꾸면 게임의 동작 코드가 맞지 않는다.
- 원화의 팔 관절(`joints.py`)은 소매 단면의 중심에 맞춘 값이다. 어긋나면 손목이 소매 밖으로 튀어나온다.
