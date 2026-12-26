# go.sh 이름... : 사람 만들기 (둘로 나눠 함께)
cd /c/Users/ASUS/AppData/Local/Temp/claude/s/149797986619/scratchpad/gi; PY=/c/Users/ASUS/anaconda3/python.exe; export PYTHONIOENCODING=utf-8; D=$(cygpath -m $PWD); M=$D/../base_models
A=();B=(); for n in "$@"; do case $n in Soldier|ManFoe*) B+=($n);; *) A+=($n);; esac; done
one(){ [ $# -gt 0 ] || return; timeout 280 $PY people.py $D $D/out "$@" 2>&1 | grep -E "Error|line" ; bash b.sh build.py $M $D/../old/m $D/out "$@" 2>&1 | grep -E "MAN|Error|line"; }
one "${A[@]}" & one "${B[@]}" & wait
for k in Normal Mask; do cp a_$k.png out/Sejin_$k.png; cp b_$k.png out/Soldier_$k.png; done
