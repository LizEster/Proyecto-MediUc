S=/private/tmp/claude-501/s/631256624877/scratchpad; B=/Applications/Blender.app/Contents/MacOS/Blender
cd $S/rb; for x in cerrada abierta inflada; do SOLO=pl$x PLACA=$x $B -b --factory-startup -P camj.py -- 08 > c_$x.log 2>&1 & done; wait
for x in parpadeo mascara; do SOLO=pl$x PLACA=$x $B -b --factory-startup -P camj.py -- 08 > c_$x.log 2>&1 & done
cd $S/humano; zsh pd.sh | grep -E "^Error|Traceback"; wait
python3 $S/recorta.py
