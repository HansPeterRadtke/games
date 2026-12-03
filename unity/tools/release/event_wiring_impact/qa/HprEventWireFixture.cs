using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[Serializable] public sealed class HprWireIntEvent : UnityEvent<int> {}
[Serializable] public sealed class HprWireNested { public UnityEvent callback = new UnityEvent(); }
public sealed class HprEventWireFixture : MonoBehaviour
{
    public UnityEvent calls = new UnityEvent();
    public HprWireIntEvent numbers = new HprWireIntEvent();
    public HprWireIntEvent invokeProof = new HprWireIntEvent();
    public HprWireNested[] groups = {new HprWireNested()};
    public List<HprWireNested> items = new List<HprWireNested>{new HprWireNested()};
    [SerializeReference] public HprWireNested managed = new HprWireNested();
    [SerializeField] UnityEvent hiddenCallback = new UnityEvent();
    public UnityEvent HiddenForFixture => hiddenCallback;
    [NonSerialized] public int observed;
    public void ReceiveVoid(){observed+=1;}
    public void ReceiveInt(int n){observed+=n;}
    public void ReceiveFloat(float n){observed+=(int)n;}
    public void ReceiveGameObject(GameObject go){observed+=go==null?0:1;}
    public int WrongReturn(){return 1;}
}
