S=/private/tmp/claude-501/s/631256624877/scratchpad; B=/Applications/Blender.app/Contents/MacOS/Blender
cam(){ cd $S/rb; SOLO=pl$1 PLACA=$1 $B -b --factory-startup -P camj3.py -- 08 > c_$1.log 2>&1; echo cam $1 $?; grep -hE "Traceback|Error|FLUJO|GLOBO" -A6 c_$1.log | head; }
die(){ cd $S/humano; export BLENDER_USER_RESOURCES=$PWD/cfg; PLACA=$1 CERRADA=1 BOCA=0 EXTRA=$2 EXTRA2=mouth-pursing:.35,l-cheek-volume-incr:1,r-cheek-volume-incr:1 $B -b -P persona_juego3.py -- diego > p_$1.log 2>&1; echo die $1 $?; grep -hE "Traceback|Error|FLUJO" -A6 p_$1.log | head; }
cam globo & die globo & cam flujo & die flujo & wait
cam masc25 & die masc25 eye-left-closure:.25,eye-right-closure:.25 & cam masc50 & die masc50 eye-left-closure:.5,eye-right-closure:.5 & wait
echo listo
