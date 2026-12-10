using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace QuestConductor.Editor
{
    /// <summary>
    /// Creates assets and a scene using Unity's serializer, avoiding hand-authored scene YAML.
    /// No existing scene or settings asset is overwritten; repeated runs create unique paths.
    /// </summary>
    public static class DemoSceneBuilder
    {
        [MenuItem("Tools/Quest Conductor/Create Demo Scene")]
        public static void Create()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string folder="Assets/QuestConductor/Generated";
            EnsureFolder(folder);
            var config=ScriptableObject.CreateInstance<ExperimentConfig>();
            config.unlitShader=SelectShader();
            string configPath=UniquePath(folder+"/ExperimentConfig.asset");
            AssetDatabase.CreateAsset(config,configPath);
            var input=ScriptableObject.CreateInstance<InputActionAsset>(); input.name="ConductorInput";
            var head=input.AddActionMap("Head");
            Add(head,"Position","<XRHMD>/centerEyePosition","Vector3");
            Add(head,"Rotation","<XRHMD>/centerEyeRotation","Quaternion");
            Add(head,"Tracked","<XRHMD>/isTracked","Button");
            Add(head,"TrackingState","<XRHMD>/trackingState","Integer");
            foreach(string hand in new[]{"Left","Right"})
            {
                var map=input.AddActionMap(hand);
                // Explicit OpenXR Touch layout. Enable its interaction profile in OpenXR settings.
                string prefix="<OculusTouchController>{"+hand+"Hand}/";
                Add(map,"Position",prefix+"devicePosition","Vector3");
                Add(map,"Rotation",prefix+"deviceRotation","Quaternion");
                Add(map,"Tracked",prefix+"isTracked","Button");
                Add(map,"TrackingState",prefix+"trackingState","Integer");
                map.AddAction("Next",InputActionType.Button,prefix+"primaryButton");
                map.AddAction("Abort",InputActionType.Button,prefix+"secondaryButton");
            }
            // .inputactions importer exposes all bindings to OpenXR before the session starts.
            string inputPath=UniquePath(folder+"/ConductorInput.inputactions");
            System.IO.File.WriteAllText(inputPath,input.ToJson());
            Object.DestroyImmediate(input); AssetDatabase.ImportAsset(inputPath);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Quest Conductor"); var app=root.AddComponent<ConductorApp>();
            app.config=config; app.inputActions=AssetDatabase.LoadAssetAtPath<InputActionAsset>(inputPath);
            var view=root.AddComponent<RehearsalView>(); view.Build(config);
            // Save material assets so colors survive scene reloads and player builds.
            string materialFolder=UniquePath(folder+"/Materials"); EnsureFolder(materialFolder);
            var saved=new System.Collections.Generic.HashSet<Material>();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach(var material in renderer.sharedMaterials)
                    if(material!=null && !AssetDatabase.Contains(material) && saved.Add(material))
                        AssetDatabase.CreateAsset(material,UniquePath(materialFolder+"/Material.asset"));
            view.ReleaseMaterialOwnership();
            string scenePath=UniquePath(folder+"/Rehearsal.unity");
            if(!EditorSceneManager.SaveScene(scene,scenePath))
                throw new System.InvalidOperationException("Could not save scene: "+scenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject=root;
            Debug.Log("Created "+scenePath+". Configure OpenXR and add this scene to Build Profiles. See README.md.");
        }
        static Shader SelectShader()
        {
            // Package availability does not identify the active pipeline.
            var pipeline=GraphicsSettings.currentRenderPipeline;
            string name=pipeline==null ? "Unlit/Color" :
                pipeline.GetType().Name.Contains("Universal") ? "Universal Render Pipeline/Unlit" : null;
            if(name==null) throw new System.InvalidOperationException("Builder supports Built-in and URP. Active pipeline: "+pipeline.GetType().Name);
            var shader=Shader.Find(name);
            if(shader==null || !shader.isSupported)
                throw new System.InvalidOperationException("Missing or unsupported shader: "+name);
            return shader;
        }
        static void EnsureFolder(string path)
        {
            string[] parts=path.Split('/'); string parent="Assets";
            if(parts[0]!=parent) throw new System.ArgumentException("Folder must start with Assets/.");
            for(int i=1;i<parts.Length;i++)
            {
                string next=parent+"/"+parts[i];
                if(!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent,parts[i]);
                if(!AssetDatabase.IsValidFolder(next)) throw new System.IO.IOException("Could not create folder: "+next);
                parent=next;
            }
        }
        static string UniquePath(string desired)
        {
            string path=AssetDatabase.GenerateUniqueAssetPath(desired);
            if(string.IsNullOrEmpty(path)) throw new System.IO.IOException("Could not allocate asset path: "+desired);
            return path;
        }
        static void Add(InputActionMap map,string name,string binding,string control)
        {
            // AddAction names this argument "expectedControlLayout".
            // "expectedControlType" is the InputAction property, not this method's parameter.
            map.AddAction(name, InputActionType.Value, binding, expectedControlLayout: control);
        }
    }

    [CustomEditor(typeof(ConductorApp))]
    public sealed class ConductorAppInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if(!Application.isPlaying) return;
            var app=(ConductorApp)target;
            EditorGUILayout.Space(); EditorGUILayout.HelpBox(app.Status,MessageType.Info);
            EditorGUILayout.HelpBox(app.Diagnostics,MessageType.None);
            EditorGUILayout.SelectableLabel(app.LogDirectory,EditorStyles.textField,GUILayout.Height(38));
            if(GUILayout.Button("Calibrate / start next phase")) app.Advance();
            if(GUILayout.Button("Abort current trial")) app.AbortTrial();
            EditorGUILayout.HelpBox("Configuration is copied at session start. Restart Play Mode after changing assignment or settings.",MessageType.None);
            Repaint();
        }
    }
}
