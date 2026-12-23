# all.sh <텍스처 크기> [보기들] : 합친 모양(whole.npz)에서 게임용 병사까지
cd "$(dirname "$0")"; P="${PY:-python}"; G="$(pwd -W 2>/dev/null || pwd)"; T=$(date +%s); say(){ echo "== $1 $(( $(date +%s) - T ))초"; }
set -e; set -o pipefail
if [ "$SKIP" != 1 ]; then bash blx.sh "$G/low.py" 30000 > l1.log & bash blx.sh "$G/weights.py" > l2.log & wait; tail -2 l1.log; tail -1 l2.log; "${PY_UV:-$P}" uv.py $1; say "모양"; bash blx.sh "$G/bake.py" $1 | tail -2; say "굽기"; "$P" colour.py | tail -1; say "색"; fi
"$P" aim.py & "$P" dress.py & wait; say "자세와 재질"; bash blx.sh "$G/build.py" $2; say "완성"
