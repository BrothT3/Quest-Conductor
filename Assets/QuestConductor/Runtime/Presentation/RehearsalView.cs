using System.Collections.Generic;
using UnityEngine;
using QuestConductor.Core;

namespace QuestConductor
{
    /// <summary>Procedural placeholders: no external art/audio licences or downloads required.</summary>
    public sealed class RehearsalView : MonoBehaviour
    {
        [SerializeField] TextMesh title,body;
        [SerializeField] Transform ghost;
        [SerializeField] LineRenderer guide;
        [SerializeField] List<Transform> musicians=new List<Transform>();
        readonly List<Vector3> restPositions=new List<Vector3>();
        readonly List<Material> materials=new List<Material>();
        Vector3 centre; Quaternion orientation=Quaternion.identity;
        float pulse; ExperimentConfig config;
        [SerializeField] Camera sceneCamera;
        [SerializeField] Transform baton;
        public Camera Camera => sceneCamera;
        public Transform Baton => baton;
        public bool IsBuilt => sceneCamera!=null && baton!=null && title!=null && body!=null && ghost!=null && guide!=null;
        Material Material(Color c)
        {
            Shader shader=config.unlitShader;
            if(shader==null) throw new System.InvalidOperationException("Assign Unlit Shader in ExperimentConfig.");
            var m=new Material(shader);
            if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",c);
            if(m.HasProperty("_Color")) m.SetColor("_Color",c);
            materials.Add(m); return m;
        }
        GameObject Shape(string name,PrimitiveType type,Vector3 p,Vector3 scale,Color colour,Transform parent=null)
        {
            var go=GameObject.CreatePrimitive(type); go.name=name; go.transform.SetParent(parent??transform,false);
            go.transform.localPosition=p; go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=Material(colour);
            if(Application.isPlaying) Destroy(go.GetComponent<Collider>());
            else DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        TextMesh Text(string name,Vector3 at,int size,float scale)
        {
            var go=new GameObject(name); go.transform.SetParent(transform,false); go.transform.localPosition=at;
            var t=go.AddComponent<TextMesh>();
            t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;
            t.fontSize=size; t.characterSize=scale;
            t.anchor=TextAnchor.MiddleCenter; t.alignment=TextAlignment.Center; t.color=Color.white;
            return t;
        }
        public void Initialise(ExperimentConfig c)
        {
            config=c;
            if(!IsBuilt && transform.childCount>0)
                throw new System.InvalidOperationException("RehearsalView has missing references. Restore its Inspector assignments or generate a new demo scene.");
            if(!IsBuilt) Build(c);
            // Preserve edited positions; capture them as animation rest positions.
            restPositions.Clear();
            foreach(var musician in musicians)
                restPositions.Add(musician!=null ? musician.localPosition : Vector3.zero);
        }
        /// <summary>Editor builder saves these objects and references in the scene.</summary>
        public void Build(ExperimentConfig c)
        {
            if(IsBuilt) return;
            config=c;
            var cameraObject=new GameObject("XR Camera"); cameraObject.transform.SetParent(transform,false);
            cameraObject.tag="MainCamera"; sceneCamera=cameraObject.AddComponent<Camera>();
            cameraObject.transform.localPosition=new Vector3(0,1.65f,0);
            Camera.nearClipPlane=.05f; Camera.farClipPlane=50; Camera.clearFlags=CameraClearFlags.SolidColor;
            Camera.backgroundColor=new Color(.025f,.035f,.055f); cameraObject.AddComponent<AudioListener>();
            Shape("Floor",PrimitiveType.Cube,new Vector3(0,-.05f,2),new Vector3(10,.1f,12),new Color(.08f,.10f,.14f));
            Shape("Stage",PrimitiveType.Cube,new Vector3(0,.1f,3),new Vector3(6,.2f,3),new Color(.16f,.11f,.09f));
            var batonObject=new GameObject("Controller Baton"); batonObject.transform.SetParent(transform,false); baton=batonObject.transform;
            Shape("Baton shaft",PrimitiveType.Cube,new Vector3(0,0,c.batonLength*.5f),new Vector3(.008f,.008f,c.batonLength),Color.white,Baton);
            Shape("Baton grip",PrimitiveType.Cube,Vector3.zero,new Vector3(.025f,.025f,.08f),new Color(.15f,.18f,.2f),Baton);
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*.7f; Vector3 p=new Vector3(x,.85f,2.7f+Mathf.Abs(x)*.2f);
                var musician=Shape("Musician "+(i+1),PrimitiveType.Capsule,p,new Vector3(.28f,.48f,.28f),new Color(.20f,.35f,.48f));
                musicians.Add(musician.transform); restPositions.Add(p);
                Shape("Music stand "+i,PrimitiveType.Cube,p+new Vector3(0,-.05f,-.35f),new Vector3(.35f,.04f,.25f),new Color(.25f,.20f,.12f));
            }
            title=Text("Lesson title",new Vector3(0,2.35f,3),64,.07f);
            body=Text("Instructions",new Vector3(0,1.95f,3),48,.045f);
            ghost=Shape("Demonstration tip",PrimitiveType.Sphere,new Vector3(0,1.2f,.8f),Vector3.one*.025f,Color.cyan).transform;
            var lineObject=new GameObject("Movement guide"); lineObject.transform.SetParent(transform,false);
            guide=lineObject.AddComponent<LineRenderer>(); guide.useWorldSpace=true; guide.widthMultiplier=.004f;
            guide.sharedMaterial=Material(new Color(.25f,.6f,.6f)); guide.positionCount=0;
            title.text="Quest Conductor"; body.text="Press Play to start the session.";
        }
        public void Calibrate(Vector3 origin,Quaternion yaw) { centre=origin; orientation=yaw; }
        public void Message(string heading,string text) { if(title!=null) title.text=heading; if(body!=null) body.text=text; }
        public void Pulse() { pulse=1; }
        public void Tick(bool showGuide,bool demonstrate)
        {
            pulse=Mathf.MoveTowards(pulse,0,Time.unscaledDeltaTime*4);
            for(int i=0;i<musicians.Count;i++) if(musicians[i]!=null) musicians[i].localPosition=restPositions[i]+Vector3.up*(pulse*.035f);
            guide.enabled=showGuide; ghost.gameObject.SetActive(showGuide&&demonstrate);
            if(!showGuide) return;
            Vector3[] path;
            float size=config.patternSize, sign=config.leftHanded ? -1 : 1;
            if(config.lesson==Lesson.FourFour)
                path=new[]{new Vector3(0,-size,0),new Vector3(-sign*size,0,0),new Vector3(sign*size,0,0),new Vector3(0,size,0),new Vector3(0,-size,0)};
            else path=new[]{new Vector3(0,-size,0),new Vector3(0,size,0)};
            guide.positionCount=path.Length;
            for(int i=0;i<path.Length;i++) guide.SetPosition(i,centre+orientation*path[i]);
            float t=(float)(Time.realtimeSinceStartupAsDouble*config.targetBpm/60.0);
            Vector3 position;
            if(config.lesson==Lesson.FourFour)
            { int beat=Mathf.FloorToInt(t)%4; position=Vector3.Lerp(path[beat],path[beat+1],Mathf.SmoothStep(0,1,t%1)); }
            else position=new Vector3(0,-size*Mathf.Cos(t*2*Mathf.PI),0);
            ghost.position=centre+orientation*position;
        }
        // Saved asset materials must not be destroyed when leaving Play mode.
        public void ReleaseMaterialOwnership() { materials.Clear(); }
        void OnDestroy()
        {
            foreach(var material in materials)
                if(Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }
    }
}
