#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace HPR.ColliderPairLab
{
    public sealed class Observation
    {
        public bool known,matrixAllows;
        public SideRule a,b;
        public LayerDecision decision;
        public string scope="",otherConditions="",problem="";
    }
    public static class PairReader
    {
        static bool Primitive(Collider c)=>c is BoxCollider||c is SphereCollider||c is CapsuleCollider;
        static string LayerName(int layer)
        {
            string name=LayerMask.LayerToName(layer);
            return (string.IsNullOrEmpty(name)?"Unnamed":name)+" (layer "+layer+")";
        }
        static bool HasBodyOverrides(Rigidbody body)=>body!=null&&(body.includeLayers.value!=0||body.excludeLayers.value!=0);
        public static Observation Read(Collider a,Collider b)
        {
            var r=new Observation();
            if(a==null||b==null){r.problem="Choose two collider components.";return r;}
            if(a==b){r.problem="Choose two different collider components.";return r;}
            try
            {
                if(EditorUtility.IsPersistent(a)||EditorUtility.IsPersistent(b)||
                    !a.gameObject.scene.IsValid()||!b.gameObject.scene.IsValid()||
                    !a.gameObject.scene.isLoaded||!b.gameObject.scene.isLoaded)
                {r.problem="Choose loaded scene objects, not prefab assets.";return r;}
                r.scope="A: "+LayerName(a.gameObject.layer)+" | B: "+LayerName(b.gameObject.layer);
                if(!Primitive(a)||!Primitive(b))
                {r.problem="This version covers Box, Sphere and Capsule colliders only.";return r;}
                if(a.attachedArticulationBody!=null||b.attachedArticulationBody!=null)
                {r.problem="Articulation bodies are outside this version's verified rule scope.";return r;}
                var ar=a.attachedRigidbody;var br=b.attachedRigidbody;
                if(HasBodyOverrides(ar)||HasBodyOverrides(br))
                {r.problem="A Rigidbody has additional layer overrides. This version does not predict mixed body/collider rules.";return r;}
                int al=a.gameObject.layer,bl=b.gameObject.layer;
                r.matrixAllows=!Physics.GetIgnoreLayerCollision(al,bl);
                r.a=SideRule.ForLayer(a.includeLayers.value,a.excludeLayers.value,bl,a.layerOverridePriority);
                r.b=SideRule.ForLayer(b.includeLayers.value,b.excludeLayers.value,al,b.layerOverridePriority);
                r.decision=LayerRule.Evaluate(r.matrixAllows,r.a,r.b);
                var conditions=new System.Collections.Generic.List<string>();
                if(!a.enabled||!b.enabled||!a.gameObject.activeInHierarchy||!b.gameObject.activeInHierarchy)
                    conditions.Add("At least one collider is disabled or inactive.");
                var pa=a.gameObject.scene.GetPhysicsScene();var pb=b.gameObject.scene.GetPhysicsScene();
                if(!pa.IsValid()||!pb.IsValid()||!pa.Equals(pb))conditions.Add("The objects do not share a valid 3D physics scene.");
                if(ar!=null&&ar==br)conditions.Add("Both colliders belong to the same Rigidbody.");
                if(ar!=null&&!ar.detectCollisions||br!=null&&!br.detectCollisions)conditions.Add("A Rigidbody has collision detection disabled.");
                if(a.isTrigger||b.isTrigger)conditions.Add("A trigger is present; solid-contact behavior is not predicted.");
                if((ar==null||ar.isKinematic)&&(br==null||br.isKinematic))conditions.Add("Neither Rigidbody is dynamic; ordinary solid response is not predicted.");
                if(a.enabled&&b.enabled&&a.gameObject.activeInHierarchy&&b.gameObject.activeInHierarchy&&pa.IsValid()&&pa.Equals(pb)&&Physics.GetIgnoreCollision(a,b))
                    conditions.Add("Unity reports that this exact collider pair is explicitly ignored.");
                r.otherConditions=conditions.Count==0?"No additional condition in this limited inspection. Geometry, motion, callbacks and runtime changes are still untested.":string.Join("\n",conditions);
                r.known=true;
            }
            catch(Exception){r.known=false;r.problem="Unity could not read this pair reliably. No layer decision is claimed.";}
            return r;
        }
    }
    public sealed class ColliderPairLabWindow:EditorWindow
    {
        [SerializeField] Collider a,b;
        [SerializeField] bool matrix=false;
        [SerializeField] int ap=1,bp=1,ac=1,bc=2;
        Vector2 scroll;
        string selectionMessage="";
        static readonly string[] Choices={"Use matrix","Include other layer","Exclude other layer","Include and exclude","Override other layers only"};
        [MenuItem("Tools/HPR/Collider Pair Lab")]
        public static void OpenMenu()=>Open();
        public static ColliderPairLabWindow Open()
        {
            var w=GetWindow<ColliderPairLabWindow>("Collider Pair Lab");
            w.minSize=new Vector2(560,440);w.Show();return w;
        }
        void OnInspectorUpdate(){Repaint();}
        public void UseSelection()
        {
            var s=Selection.gameObjects;
            if(s.Length!=2)
            {selectionMessage="Pair unchanged. Select exactly two scene GameObjects with one 3D collider each.";return;}
            var ca=s[0].GetComponents<Collider>();var cb=s[1].GetComponents<Collider>();
            if(ca.Length!=1||cb.Length!=1||EditorUtility.IsPersistent(s[0])||EditorUtility.IsPersistent(s[1]))
            {selectionMessage="Pair unchanged. Selection is ambiguous or not a scene pair. Choose exact components in the two fields.";return;}
            a=ca[0];b=cb[0];selectionMessage="Selected pair loaded.";
        }
        static void Result(LayerDecision d)
        {
            EditorGUILayout.HelpBox((d.allows?"Layer filter allows this pair.":"Layer filter excludes this pair.")+"\n"+d.Explanation,
                d.allows?MessageType.Info:MessageType.Warning);
        }
        static void Side(string title,SideRule rule,bool m)
        {
            EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
            EditorGUILayout.LabelField(rule.Describe(m)+" Priority: "+rule.priority+". Local decision: "+(rule.Allows(m)?"allow":"exclude")+".",EditorStyles.wordWrappedLabel);
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Collider Pair Lab",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Explain the layer filter for two 3D colliders. A layer allowance is NOT a guarantee of contact. No scene or settings changes.",MessageType.Info);
            var nextA=(Collider)EditorGUILayout.ObjectField("Collider A",a,typeof(Collider),true);
            var nextB=(Collider)EditorGUILayout.ObjectField("Collider B",b,typeof(Collider),true);
            if(nextA!=a||nextB!=b)selectionMessage="";
            a=nextA;b=nextB;
            if(GUILayout.Button("Use two selected scene objects"))UseSelection();
            if(!string.IsNullOrEmpty(selectionMessage))EditorGUILayout.LabelField(selectionMessage,EditorStyles.wordWrappedLabel);
            GUILayout.Space(6);
            GUILayout.Label("Observed pair",EditorStyles.boldLabel);
            bool stable=!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&
                EditorApplication.isPlaying==EditorApplication.isPlayingOrWillChangePlaymode;
            var r=stable?PairReader.Read(a,b):new Observation{problem="Editor transition in progress. Wait for a stable scene."};
            if(!string.IsNullOrEmpty(r.scope))EditorGUILayout.LabelField(r.scope,EditorStyles.wordWrappedLabel);
            if(!r.known)EditorGUILayout.HelpBox(r.problem,MessageType.Warning);
            else
            {
                EditorGUILayout.LabelField("Project matrix: "+(r.matrixAllows?"allow":"exclude"),EditorStyles.wordWrappedLabel);
                Result(r.decision);Side("Collider A",r.a,r.matrixAllows);Side("Collider B",r.b,r.matrixAllows);
                EditorGUILayout.LabelField("Other conditions",EditorStyles.boldLabel);
                EditorGUILayout.LabelField(r.otherConditions,EditorStyles.wordWrappedLabel);
                if(GUILayout.Button("Copy observed layer rules to what-if"))
                {matrix=r.matrixAllows;ac=(int)r.a.choice;bc=(int)r.b.choice;ap=r.a.priority;bp=r.b.priority;}
            }
            GUILayout.Space(10);
            GUILayout.Label("What-if comparison (not applied)",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("These fields are independent hypothetical values. They never alter colliders, physics settings or scene files.",MessageType.Info);
            matrix=EditorGUILayout.ToggleLeft("Project matrix allows the pair",matrix);
            ac=EditorGUILayout.Popup("A rule",Mathf.Clamp(ac,0,4),Choices);
            ap=EditorGUILayout.IntField("A priority",ap);
            bc=EditorGUILayout.Popup("B rule",Mathf.Clamp(bc,0,4),Choices);
            bp=EditorGUILayout.IntField("B priority",bp);
            var imagined=LayerRule.Evaluate(matrix,new SideRule((PairOverride)ac,ap),new SideRule((PairOverride)bc,bp));
            Result(imagined);
            if(r.known)
                EditorGUILayout.LabelField(imagined.allows==r.decision.allows?"Same layer outcome as observed.":"Different layer outcome from observed.",EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("Reset what-if example")){matrix=false;ac=1;bc=2;ap=bp=1;}
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
