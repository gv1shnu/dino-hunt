using System; using System.Collections; using System.IO; using System.Reflection; using UnityEngine; using DinoHunt.View; using DinoHunt.Arena;
public sealed class TmpThumb : MonoBehaviour {
 static string A(string n){ var a=Environment.GetCommandLineArgs(); int i=Array.IndexOf(a,n); return i>=0&&i+1<a.Length?a[i+1]:null; }
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Go(){ if(A("-thumb")==null)return; AudioRenderer.Start(); Time.captureFramerate=60; Application.runInBackground=true; var g=new GameObject("TmpThumb"); DontDestroyOnLoad(g); g.AddComponent<TmpThumb>(); }
 IEnumerator Start(){ for(int i=0;i<60;i++)yield return null; var b=FindAnyObjectByType<Bootstrap>(); foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))c.enabled=false; var cam=Camera.main; foreach(var m in cam.GetComponents<MonoBehaviour>()) if(m is SpectatorCamera||m is FreeCameraController)m.enabled=false;
  var slot=(UnitModelSlot)typeof(Bootstrap).GetField("raptorModel",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(b); float size=(float)typeof(Bootstrap).GetProperty("RaptorSize",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(b); cam.fieldOfView=62; int n=0;
  var spots=new[]{new Vector3(-70,0,0),new Vector3(-104,0,6),new Vector3(-40,0,-6)};
  foreach(var at in spots) foreach(int a in new[]{135,180,225,270,90}){ Vector3 d=Quaternion.Euler(0,a,0)*Vector3.forward; if(Physics.Raycast(at+Vector3.up*2,d,14f))continue;
   foreach(float turn in new[]{-32f,-18f,30f}){ var p=new GameObject("R").transform; p.localScale=Vector3.one*size; p.rotation=Quaternion.LookRotation(-d)*Quaternion.Euler(0,turn,0); float far=17; p.position=at+d*far; var u=UnitModel.Spawn(slot,p,size); Transform head=null,hips=null; foreach(var t in p.GetComponentsInChildren<Transform>()){ if(t.name=="head")head=t; if(t.name=="hips")hips=t; }
   cam.transform.position=at+Vector3.up*2.2f; cam.fieldOfView=58;
   for(int f=0;f<52;f++){ far-=.17f; p.position=at+d*far; if(f==30)u.TriggerLunge(); if(f>=36&&f%4==0){ yield return new WaitForEndOfFrame(); var mid=Vector3.Lerp(head.position,hips.position,.42f); cam.transform.rotation=Quaternion.LookRotation(mid-cam.transform.position)*Quaternion.Euler(0,-15f,0)*Quaternion.Euler(0,0,-5f); yield return new WaitForEndOfFrame(); var t=ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes($"{A("-thumb")}/{n:00}-{a:000}-{f}.jpg",t.EncodeToJPG(96)); Destroy(t);} yield return null; }
   n++; Destroy(p.gameObject); } }
  Debug.Log("THUMB done "+n); Application.Quit(); }
}
