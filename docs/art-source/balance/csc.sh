#!/bin/zsh
# csc.sh <name> <harness.cs>: compile with Unity's own Roslyn compiler
H=${0:A:h}; O=${DINO_BALANCE:-/tmp/dino-balance}; mkdir -p $O; R=/Applications/Unity/Hub/Editor/6000.5.4f1/Unity.app/Contents/Resources/Scripting; W=$O/Scripts; A=$R/UnityReferenceAssemblies/unity-4.8-api
# a copy of the game's code that turns without the Unity engine
rm -rf /tmp/dino-balance-old; [ -d $W ] && mv $W /tmp/dino-balance-old; cp -R $H/../../../Assets/DinoHunt/Scripts $W
sed -i '' 's/Quaternion\.Euler(/PureTurn.Euler(/g' $W/Core/Simulation.Player.cs $W/Core/Simulation.RaptorPlayer.cs
F=($(find $W/{Core,Sim,Log,Batch} -name '*.cs' ! -name NavMeshPathfinder.cs ! -name RaycastLineOfSight.cs) $W/Arena/{ArenaGeometry,ArenaLayout,FallenBaseMap}.cs)
$R/DotNetSdk/dotnet $R/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll -nologo -noconfig -nostdlib -optimize+ -langversion:9 -nowarn:0649,0169,0414,0162,0429,1701,1702 -out:$O/$1.exe -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/Facades/netstandard.dll -r:$R/Managed/UnityEngine/UnityEngine.CoreModule.dll $F $H/PureTurn.cs $H/$2 2>&1 | grep -E 'error' | head -5
