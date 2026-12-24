#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scene actors use the existing Assets/Prefab artwork assets. Extra FX helpers are transient.
static class BossAnimationPreviewAssets
{
    public static string SourcePath(int stage,bool main)=>$"Assets/Prefabs/Stage{stage}_Enemy/Stage{stage}_{(main?"Main":"Mid")}Boss.prefab";
    public static string VisualPath(int stage,bool main)=>$"Assets/Prefab/{stage}/{(main?"Main":"Mid")}Boss {stage}.prefab";
    static bool Visual(Component c)=>c is SpriteRenderer || c is Animator;
    static bool Effect(Component c)=>c is BossEffects || c is BossClipEffects || c is BossWeaponSlashTrail;
    // Copy by whitelist; never instantiate gameplay scripts or physics components.
    static GameObject Copy(GameObject source,bool effects,Scene scene)
    {
        var map=new Dictionary<UnityEngine.Object,UnityEngine.Object>();
        var pairs=new List<KeyValuePair<Component,Component>>();
        Transform CopyTree(Transform from,Transform parent)
        {
            var go=new GameObject(from.name);if(parent==null)SceneManager.MoveGameObjectToScene(go,scene);
            go.transform.SetParent(parent,false);go.transform.localPosition=from.localPosition;
            go.transform.localRotation=from.localRotation;go.transform.localScale=from.localScale;
            go.layer=from.gameObject.layer;go.SetActive(from.gameObject.activeSelf);
            map[from]=go.transform;map[from.gameObject]=go;
            foreach(var c in from.GetComponents<Component>())
            {
                if(c==null || !(Visual(c) || effects && Effect(c)))continue;
                var copy=go.AddComponent(c.GetType());map[c]=copy;pairs.Add(new KeyValuePair<Component,Component>(c,copy));
            }
            foreach(Transform child in from)CopyTree(child,go.transform);
            return go.transform;
        }
        var root=CopyTree(source.transform,null).gameObject;
        foreach(var pair in pairs)
        {
            EditorUtility.CopySerialized(pair.Key,pair.Value);
            var data=new SerializedObject(pair.Value);var it=data.GetIterator();
            while(it.Next(true))
                if(it.propertyType==SerializedPropertyType.ObjectReference && it.name!="m_Script")
                {
                    var reference=it.objectReferenceValue;
                    if(reference!=null && map.TryGetValue(reference,out var replacement))it.objectReferenceValue=replacement;
                    else if(reference is Component c && c.transform.root==source.transform || reference is GameObject g && g.transform.root==source.transform)
                        it.objectReferenceValue=null;
                }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(var a in root.GetComponentsInChildren<Animator>(true)){a.fireEvents=false;a.applyRootMotion=false;}
        return root;
    }
    public static GameObject Load(int stage,bool main)
    {
        var path=VisualPath(stage,main);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new InvalidOperationException("Missing animation prefab: "+path);
    }
    public sealed class EffectsPreview : IDisposable
    {
        public GameObject root;public Animator animator;public BossEffects boss;public BossClipEffects driver;
        public MidBossController template;
        readonly Transform visualRoot;readonly Transform floor;readonly float floorOffset;
        readonly float referenceScale;
        float displayScale=1;
        readonly Dictionary<Transform,(Vector3 position,Vector3 scale)> displayed=new Dictionary<Transform,(Vector3,Vector3)>();
        Vector3 NormalizePoint(Vector3 point)=>visualRoot.position+(point-visualRoot.position)/displayScale;
        public EffectsPreview(int stage,bool main,Transform actorRoot)
        {
            visualRoot=actorRoot;referenceScale=Mathf.Max(.001f,Mathf.Abs(Load(stage,main).transform.localScale.x));
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath(stage,main));
            template=source.GetComponent<MidBossController>();
            root=Copy(source,true,actorRoot.gameObject.scene);
            root.name="Gallery FX Preview";
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.hideFlags=HideFlags.HideAndDontSave;
            SceneManager.MoveGameObjectToScene(root,actorRoot.gameObject.scene);
            boss=root.GetComponent<BossEffects>();animator=boss.motionAnimator;driver=animator.GetComponent<BossClipEffects>();
            foreach(var sr in root.GetComponentsInChildren<SpriteRenderer>(true))sr.forceRenderingOff=true;
            // A fixed visual floor replaces the gameplay collider/raycast in this isolated preview.
            var feet=root.GetComponentsInChildren<SpriteRenderer>(true).Where(s=>s.name.StartsWith("Foot") && s.sprite!=null).ToArray();
            floorOffset=feet.Length==0?0:feet.Min(s=>BossEffects.VisibleBounds(s).min.y)-root.transform.position.y;
            var marker=new GameObject("Preview Floor"){hideFlags=HideFlags.HideAndDontSave};
            SceneManager.MoveGameObjectToScene(marker,actorRoot.gameObject.scene);floor=marker.transform;floor.SetParent(root.transform,true);
            if(driver!=null)driver.feet=floor;
            root.transform.SetParent(actorRoot.parent,false);
            Sync();
        }
        public void Sync()
        {
            RestoreDisplay();
            displayScale=Mathf.Max(.001f,Mathf.Abs(visualRoot.lossyScale.x)/referenceScale);
            root.transform.SetPositionAndRotation(visualRoot.position,visualRoot.rotation);root.transform.localScale=visualRoot.localScale/displayScale;
            floor.position=root.transform.position+Vector3.up*floorOffset;
        }
        public void SyncPose(Animator visible)
        {
            // The existing art prefab may have different rest transforms and layer helpers.
            // FX must use its displayed pose, not the gameplay prefab's rest pose.
            foreach(var from in visible.GetComponentsInChildren<Transform>(true))
            {
                string path=AnimationUtility.CalculateTransformPath(from,visible.transform);
                var to=path.Length==0?animator.transform:animator.transform.Find(path);if(to==null)continue;
                if(path.Length==0)
                {
                    to.SetPositionAndRotation(NormalizePoint(from.position),from.rotation);
                    var parent=to.parent!=null?to.parent.lossyScale:Vector3.one;var scale=from.lossyScale/displayScale;
                    to.localScale=new Vector3(scale.x/parent.x,scale.y/parent.y,scale.z/parent.z);
                }
                else {to.localPosition=from.localPosition;to.localRotation=from.localRotation;to.localScale=from.localScale;}
                var a=from.GetComponent<SpriteRenderer>();var b=to.GetComponent<SpriteRenderer>();
                if(a==null || b==null)continue;
                b.sprite=a.sprite;b.flipX=a.flipX;b.flipY=a.flipY;b.sortingLayerID=a.sortingLayerID;b.sortingOrder=a.sortingOrder;
            }
        }
        void RestoreDisplay()
        {
            foreach(var pair in displayed)if(pair.Key!=null)
            {pair.Key.position=pair.Value.position;pair.Key.localScale=pair.Value.scale;}
        }
        public void DisplayEffects(CombatFXScenePreview.GalleryFrame frame)
        {
            // Unity hides DontSave preview objects from normal scene-root discovery.
            // Scale only the objects owned by this entry, including cached clip visuals.
            void Track(Transform t){if(t!=null)displayed[t]=(t.position,t.localScale);}
            if(driver!=null)foreach(var t in driver.PreviewVisuals)Track(t);
            var trail=animator.GetComponent<BossWeaponSlashTrail>();
            if(trail!=null)foreach(var t in trail.PreviewVisuals)Track(t);
            if(frame?.transient!=null)Track(frame.transient.transform);
            if(frame?.attacks!=null)foreach(var fx in frame.attacks)if(fx!=null)Track(fx.transform);
            foreach(var t in displayed.Keys.ToArray())
            {
                if(t==null){displayed.Remove(t);continue;}
                displayed[t]=(t.position,t.localScale);
                t.position=visualRoot.position+(t.position-visualRoot.position)*displayScale;
                t.localScale*=displayScale;
            }
        }
        public void Dispose()
        {
            RestoreDisplay();displayed.Clear();
            if(root==null)return;if(driver!=null)driver.Release();if(animator!=null)animator.GetComponent<BossWeaponSlashTrail>()?.Clear();
            UnityEngine.Object.DestroyImmediate(root);root=null;
        }
    }
}
#endif
