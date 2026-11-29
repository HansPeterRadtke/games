// PRIVATE original native QA support type. Copy to test project Assets/,
// never ship in buyer HPRPlayableBindingAudit source root.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

public sealed class HprBindingQaAsset : PlayableAsset
{
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        return Playable.Create(graph);
    }

    public override IEnumerable<PlayableBinding> outputs
    {
        get { yield return ScriptPlayableBinding.Create("QA Renderer Track", this, typeof(Renderer)); }
    }
}
