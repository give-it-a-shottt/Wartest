H="$(cd "$(dirname "$0")/.." && (pwd -W 2>/dev/null || pwd))"; export ART_OUT="${ART_OUT:-$H/art}" ART_PREVIEW="${ART_PREVIEW:-$H/pv}"
f=$1; shift
"${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}" --background --factory-startup --python-exit-code 3 --python "$f" -- "$@" 2>&1 | grep -vE "^\s*$|Saved:|Time:|Fra:|cycles  |CUEW|Read prefs|Blender quit|^Blender 5" | grep -vE "DeprecationWarning|use_nodes = True|FBX export|export finished|Baking map" | tail -40
