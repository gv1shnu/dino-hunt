using UnityEngine;
// Quaternion.Euler without the Unity engine, which these checks run without
namespace DinoHunt.Core { public static class PureTurn { public static UnityEngine.Quaternion Euler(float x,float y,float z){ float r=UnityEngine.Mathf.Deg2Rad*.5f; var qx=new UnityEngine.Quaternion(UnityEngine.Mathf.Sin(x*r),0,0,UnityEngine.Mathf.Cos(x*r)); var qy=new UnityEngine.Quaternion(0,UnityEngine.Mathf.Sin(y*r),0,UnityEngine.Mathf.Cos(y*r)); var qz=new UnityEngine.Quaternion(0,0,UnityEngine.Mathf.Sin(z*r),UnityEngine.Mathf.Cos(z*r)); return qy*qx*qz; } } }
