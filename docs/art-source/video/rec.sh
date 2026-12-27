#!/bin/zsh
# rec.sh <name> args... : film one match in the background, without taking the front
S=${DINO_VIDEO:-/tmp/dino-video}; n=$1; shift; mkdir -p $S/rec/$n
caffeinate -i open -g -n -W $S/mac/DinoHunt.app --args -rec $S/rec/$n -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile $S/rec/$n/log.txt "$@"
