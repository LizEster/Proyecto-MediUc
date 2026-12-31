cd /private/tmp/claude-501/s/631256624877/scratchpad/humano; export BLENDER_USER_RESOURCES=$PWD/cfg; B=/Applications/Blender.app/Contents/MacOS/Blender
c(){ grep -hE "Traceback|Error|BOCA|line" $1 | head -5; }
(PLACA=cerrada CERRADA=1 BOCA=0 $B -b -P persona_juego.py -- diego > p1.log 2>&1; c p1.log) &
(PLACA=abierta BOCA=.62 $B -b -P persona_juego.py -- diego > p2.log 2>&1; c p2.log) &
(PLACA=inflada CERRADA=1 BOCA=0 EXTRA=mouth-pursing:.35,l-cheek-volume-incr:1,r-cheek-volume-incr:1 $B -b -P persona_juego.py -- diego > p3.log 2>&1; c p3.log) &
wait
(PLACA=parpadeo CERRADA=1 BOCA=0 EXTRA=eye-left-closure:1,eye-right-closure:1 $B -b -P persona_juego.py -- diego > p4.log 2>&1; c p4.log) &
(PLACA=mascara CERRADA=1 BOCA=0 $B -b -P persona_juego.py -- diego > p5.log 2>&1; c p5.log) &
wait
