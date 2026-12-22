#!/bin/bash
# Lance les lots de combats d'unités l'un après l'autre (cassiopée, nice 19) jusqu'à 16h28 au plus tard.
cd ~/pays-fictifs-dev
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH DOTNET_ROLL_FORWARD=LatestMajor DISPLAY=:7
T=${TRAVAIL:-$HOME/openra-combats/travail}
R=~/pays-fictifs-parties
COMMIT=$(git rev-parse --short HEAD)+ananthanie-local
for n in $(seq -f "%03g" ${1:-0} 90); do
  [ $(date +%H%M) -ge 1626 ] && break
  [ -d $HOME/openra-combats/maps/ra/release-20231010/combats$n ] || break
  pgrep -x Xephyr -a | grep -q ":7 " || (DISPLAY=:0 nohup Xephyr :7 -screen 320x240 -ac -title "Combats d'unites (Claude)" >/dev/null 2>&1 </dev/null &) ; sleep 2
  ID=$(date +%Y-%m-%d_%H%M)_combat-$n
  D=$R/parties/$ID; mkdir -p $D
  DEB=$(date +%FT%T); touch $D/donnees-marqueur
  fin=$(date -d "today 16:28" +%s); reste=$(( fin - $(date +%s) )); [ $reste -gt 1200 ] && reste=1200
  nice -n 19 ./launch-game.sh Engine.SupportDir=$HOME/openra-combats/ Graphics.Mode=Windowed Graphics.WindowedSize=256,192 Launch.Map=combats$n > $D/client-cassiopee.log 2>&1 &
  P=$!
  for i in $(seq 1 $reste); do
    sleep 1
    grep -q "FIN_COMBATS" $D/client-cassiopee.log && break
    kill -0 $P 2>/dev/null || break
  done
  pkill -f "Launch.Map=combats$n"; sleep 3
  find $HOME/openra-combats/Logs -name 'exception*' -newer $D/donnees-marqueur -exec cp {} $D/ \; 2>/dev/null
  cp $HOME/openra-combats/maps/ra/release-20231010/combats$n/donnees.lua $D/
  rm -f $D/donnees-marqueur; python3 $T/registre.py "$ID" "$DEB" "$(date +%FT%T)" "$COMMIT" "$D"
  echo "$n $(date +%T) $(grep -c '|COMBAT|\|COMBAT|' $D/client-cassiopee.log)" >> $T/avancement.txt
done
echo "TOUT FINI $(date +%T)" >> $T/avancement.txt
