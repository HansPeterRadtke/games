using UnityEngine;
using UnityEngine.Events;
public sealed class HprEventWireAsset:ScriptableObject
{
    public UnityEvent calls=new UnityEvent();
    [System.NonSerialized] public int observed;
    public void Receive(){observed++;}
}
