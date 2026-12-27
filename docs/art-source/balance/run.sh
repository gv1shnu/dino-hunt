#!/bin/zsh
# run.sh <name> args...: run what csc.sh compiled
O=${DINO_BALANCE:-/tmp/dino-balance}; R=/Applications/Unity/Hub/Editor/6000.5.4f1/Unity.app/Contents/Resources/Scripting
MONO_PATH=$R/Managed/UnityEngine:$R/UnityReferenceAssemblies/unity-4.8-api/Facades exec $R/MonoBleedingEdge/bin/mono $O/$1.exe ${@:2}
