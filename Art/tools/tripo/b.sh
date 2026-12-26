D=C:/Users/ASUS/AppData/Local/Temp/claude/s/149797986619/scratchpad/gi; s=$1; shift
"/c/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -noaudio --factory-startup --python $D/$s -- $D "$@" 2>&1 | grep -vE "^Blender|quit|^$|Saved|^[0-9:.]+ +(render|blend)|Fra:"
