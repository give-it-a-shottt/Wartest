cd "$(dirname "$0")"; export PYTHONUTF8=1 RGBA=rgba4; P="${PY_AI:-python}"
for p in "$@"; do "$P" run.py $p 1 F,FR,R,BR,B,BL,L multi 7.5 3 20 > $p.log 2>&1; "$P" show.py out/${p}_1.npz out/${p}_1.png >> $p.log 2>&1; echo "$p $(grep mesh $p.log | cut -c1-160) $(grep Error $p.log)"; done
