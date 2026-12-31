S=/private/tmp/claude-501/s/631256624877/scratchpad; B=/Applications/Blender.app/Contents/MacOS/Blender
cam(){ cd $S/rb; SOLO=pl$1 PLACA=$1 $B -b --factory-startup -P camj2.py -- 08 > c_$1.log 2>&1; grep -hE "Traceback|Error" -A6 c_$1.log | head; }
die(){ cd $S/humano; export BLENDER_USER_RESOURCES=$PWD/cfg; PLACA=$1 CERRADA=1 BOCA=0 EXTRA=$2 $B -b -P persona_juego2.py -- diego > p_$1.log 2>&1; grep -hE "Traceback|Error" -A6 p_$1.log | head; }
cam relieve & die relieve & cam ojo25 & die ojo25 eye-left-closure:.25,eye-right-closure:.25 & wait
cam ojo50 & cam ojo75 & die ojo50 eye-left-closure:.5,eye-right-closure:.5 & die ojo75 eye-left-closure:.75,eye-right-closure:.75 & wait
