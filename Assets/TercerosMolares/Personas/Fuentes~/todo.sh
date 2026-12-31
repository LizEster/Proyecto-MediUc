cd /private/tmp/claude-501/s/631256624877/scratchpad/rb; B=/Applications/Blender.app/Contents/MacOS/Blender; G="Traceback|Error:|^SI|line [0-9]+, in"
($B -b --factory-startup -P sala.py 2>&1 | grep -E "$G") & 
for q in h m; do (POSE=arriba $B -b --factory-startup -P eq2.py -- $q 2>&1 | grep -E "$G") & done
(for p in pie sentado; do POSE=$p $B -b --factory-startup -P cuerpo.py -- camila 2>&1 | grep -E "$G"; done) & wait
for q in h m; do (POSE=abajo $B -b --factory-startup -P eq2.py -- $q 2>&1 | grep -E "$G") & done
for p in pie sentado; do (POSE=$p BLENDER_USER_RESOURCES=$PWD/../humano/cfg $B -b -P cuerpo.py -- diego 2>&1 | grep -E "$G") & done; wait
