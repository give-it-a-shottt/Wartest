cd /c/Users/ASUS/AppData/Local/Temp/claude/s/149797986619/scratchpad
"/c/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -noaudio --factory-startup --python gi/look.py -- "$@" 2>&1 | grep -E "^J|^M |Error|error|line "
