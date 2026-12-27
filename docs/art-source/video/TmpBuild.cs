using UnityEditor; using UnityEngine;
public static class TmpBuild {
 public static void Web() => Go(BuildTarget.WebGL, "/tmp/dino-video/web");
 public static void Mac() => Go(BuildTarget.StandaloneOSX, "/tmp/dino-video/mac/DinoHunt.app");
 static void Go(BuildTarget t, string to) { var r = BuildPipeline.BuildPlayer(new[] { "Assets/DinoHunt/Scenes/Arena.unity" }, to, t, BuildOptions.None); Debug.Log("TMPBUILD " + r.summary.result + " " + r.summary.totalSize + " " + r.summary.totalTime); EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1); }
}
