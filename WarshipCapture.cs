using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class WarshipCapture {
 const string Dir="Assets/Visuals/Environment/Scenery/Shoal/Capital Warship/";
 const string Name="Shoal Capital Warship";
 static string Output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../scratch/warship/wreck/round3"));
 static Camera cam;
 static void Shot(string name,Vector3 center,float width,int w,int h){
 cam.transform.position=center+Vector3.up*250;cam.transform.rotation=Quaternion.Euler(90,0,0);
 cam.orthographicSize=width*h/w/2;
 var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
 var tex=new Texture2D(w,h,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),tex.EncodeToPNG());
 cam.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
 public static void Build(){
 EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
 var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Dir+Name+" Wreck.prefab"));
  PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
 var model=root.transform.GetChild(0);
 if(model.name.StartsWith(Name)){
 foreach(Transform part in model.Cast<Transform>().ToArray())part.SetParent(root.transform,true);
 UnityEngine.Object.DestroyImmediate(model.gameObject);
 PrefabUtility.SaveAsPrefabAsset(root,Dir+Name+" Wreck.prefab");
 }
 foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
 if(!r.GetComponent<MeshFilter>().sharedMesh || r.sharedMaterials.Any(m=>!m || !m.shader || m.shader.name=="Hidden/InternalErrorShader"))throw new Exception("Missing mesh or material on "+r.name);
 }
 Debug.Log("Wreck root children "+string.Join(", ",root.transform.Cast<Transform>().Select(t=>t.name)));
 var intact=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Dir+Name+".prefab"));
 cam=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cameras/Main Camera.prefab"))).GetComponentInChildren<Camera>();
 cam.cullingMask=-1;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.4f,.41f,.42f);cam.orthographic=true;cam.farClipPlane=600;cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing=true;
 var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(48,-32,0);
 var aftSection=root.GetComponentsInChildren<Transform>().First(t=>t.name=="Aft section");var rot=aftSection.localRotation; aftSection.localRotation=root.GetComponentsInChildren<Transform>().First(t=>t.name=="Forward section").localRotation;intact.SetActive(false);Shot("parallel",new Vector3(5,0,-5.5f),220,3344,1117);aftSection.localRotation=rot;intact.transform.position=Vector3.forward*65;Shot("comparison",Vector3.forward*30,240,1440,840);intact.SetActive(false);
 int i=0;foreach(var ang in new[]{new Vector3(20,0,0),new Vector3(-35,0,0),new Vector3(0,0,35),new Vector3(45,0,25),new Vector3(-30,0,-45)}){root.transform.rotation=Quaternion.Euler(ang);Shot("pose"+i++,Vector3.zero,245,1200,900);}
 root.transform.rotation=Quaternion.Euler(22,0,0);i=0;var marker=GameObject.CreatePrimitive(PrimitiveType.Capsule);marker.transform.localScale=new Vector3(2,1,1.3f);
 foreach(float x in new[]{-91,-52,5,27,56,94}){root.transform.rotation=i==2?Quaternion.Euler(15,0,43):i==3?Quaternion.Euler(15,0,-43):Quaternion.Euler(22,0,0);var focus=(i==2||i==3)?root.GetComponentsInChildren<Renderer>().First(r=>r.name.StartsWith("Recessed bulkhead") && r.transform.parent.name==(i==2?"Forward section":"Aft section")).bounds.center:Vector3.right*x;marker.transform.position=focus+new Vector3(18,35,-10);Shot("slice"+i++,focus,53.3333f,1280,720);}
 marker.SetActive(false);var sections=root.GetComponentsInChildren<Transform>();var forward=sections.First(t=>t.name=="Forward section");var aft=sections.First(t=>t.name=="Aft section");foreach(Transform t in forward.parent) t.gameObject.SetActive(false);i=0;foreach(var half in new[]{forward,aft}){half.gameObject.SetActive(true);root.transform.rotation=Quaternion.Euler(9,0,half==forward?75:-75);Shot("face"+i++,half.GetComponentsInChildren<Renderer>().First(r=>r.name.StartsWith("Recessed bulkhead")).bounds.center,49,960,700);half.gameObject.SetActive(false);}
 }
}







