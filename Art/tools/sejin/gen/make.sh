# make.sh [텍스처 크기] [보기들] : 보관된 부위별 모양에서 게임용 오세진까지 한 번에 만든다 (약 6분)
cd "$(dirname "$0")"; export PYTHONIOENCODING=utf-8; set -e; mkdir -p out; P="${PY:-python}"; G="$(pwd -W 2>/dev/null || pwd)"
"$P" marksfit.py & "$P" newface.py & wait
for n in torso_m bust_m head_fit pants_fit boots_fit; do bash blx.sh "$G/vol.py" .0018 out/$n.npz & done; wait
"$P" assemble.py
bash all.sh "${1:-4096}" "${2:-front0,face,front,back}"
