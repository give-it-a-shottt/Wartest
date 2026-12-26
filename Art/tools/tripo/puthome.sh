cd /c/Users/ASUS/AppData/Local/Temp/claude/s/149797986619/scratchpad; G=war/Assets/Game; /c/Users/ASUS/anaconda3/python.exe -c "
from PIL import Image
for n in ('ManHeroHome','ManOhHome'): Image.open(f'gi/out/{n}_Color.png').save(f'$G/Art/Textures/{n}_Color.jpg',quality=93,subsampling=0)"; cp gi/out/Man{Hero,Oh}Home.fbx $G/Art/Models/; cp gi/out/Home_Normal.png gi/out/Home_Mask.png $G/Art/Textures/
GFX=1 WAR_NO_BAKE=1 WAR_DO=crowd timeout 80 bash warsrc/u.sh WayHome.War.EditorTools.WarAll.Run | grep -E "exit|error CS" | sort -u
