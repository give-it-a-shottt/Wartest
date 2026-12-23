# make.sh [텍스처 크기] [보기들] : 보관된 부위별 모양에서 게임용 병사까지 한 번에 만든다 (약 6분)
cd "$(dirname "$0")"; export PYTHONIOENCODING=utf-8; set -e; mkdir -p out
bash blx.sh "$(pwd -W 2>/dev/null || pwd)/vol.py" .0018 out/fit.npz out/torso_fit.npz out/bust_fit.npz out/head_face.npz out/boots_fit.npz
"${PY:-python}" newface.py
"${PY:-python}" assemble.py
bash all.sh "${1:-4096}" "${2:-front0,face,front,back}"
