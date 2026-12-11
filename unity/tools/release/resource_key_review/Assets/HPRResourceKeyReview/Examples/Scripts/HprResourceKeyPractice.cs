using UnityEngine;

namespace HPR.ResourceKeyReview.Examples
{
    // Optional teaching scene only. The Editor review tool does not depend on it.
    [DisallowMultipleComponent]
    public sealed class HprResourceKeyPractice : MonoBehaviour
    {
        public const string ItemsKey = "HPRResourceKeyPractice/Items/Sword";
        public const string OtherKey = "HPRResourceKeyPractice/Other/Sword";
        public const string ItemsExpected = "ARMORY: iron training sword";
        public const string OtherExpected = "ARCHIVE: ceremonial sword";
        public string ItemsObserved { get; private set; }
        public string OtherObserved { get; private set; }

        void Start() => ReadExample();

        void ReadExample()
        {
            ItemsObserved = Read(ItemsKey);
            OtherObserved = Read(OtherKey);
        }
        static string Read(string key)
        {
            var asset = Resources.Load<TextAsset>(key);
            return asset == null ? "(not loaded)" : asset.text.Trim();
        }

        static void Panel(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static GUIStyle Style(int size, Color text, bool bold = false)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = true, normal = { textColor = text }, alignment = TextAnchor.UpperLeft
            };
        }

        void OnGUI()
        {
            var old = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            if (scale <= 0f) return;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - 960f * scale) * .5f, (Screen.height - 540f * scale) * .5f, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                var white = new Color(.92f,.95f,1f);
                var muted = new Color(.69f,.76f,.86f);
                Panel(new Rect(0,0,960,540),new Color(.065f,.095f,.15f));
                GUI.Label(new Rect(44,34,850,42),"RESOURCE KEY PRACTICE",Style(30,white,true));
                GUI.Label(new Rect(44,84,870,55),"Same filename. Different relative lookup paths.\nThese two values are read using Unity's actual Resources.Load<TextAsset>.",Style(18,muted));
                DrawCard(44,164,ItemsKey,ItemsObserved,ItemsExpected,new Color(.22f,.65f,.91f),white,muted);
                DrawCard(44,298,OtherKey,OtherObserved,OtherExpected,new Color(.35f,.83f,.65f),white,muted);
                GUI.Label(new Rect(44,450,860,48),"Return to Edit Mode, scan with Resource Key Review, then follow the copy-only exercise in the guide. Never alter these original examples.",Style(17,muted));
                GUI.Label(new Rect(44,511,860,24),"EDITOR PLAY MODE EXAMPLE  |  NOT A BUILT PLAYER OR COLLISION RESOLUTION GUARANTEE",Style(12,muted,true));
            }
            finally { GUI.matrix = old; }
        }

        static void DrawCard(float x,float y,string key,string actual,string expected,Color accent,Color white,Color muted)
        {
            Panel(new Rect(x,y,872,118),new Color(.115f,.16f,.23f));
            Panel(new Rect(x,y,6,118),accent);
            GUI.Label(new Rect(x+24,y+12,810,28),key,Style(21,accent,true));
            GUI.Label(new Rect(x+24,y+47,810,36),actual ?? "(waiting for Start)",Style(23,white,true));
            GUI.Label(new Rect(x+24,y+87,810,22),actual==expected?"Observed expected example text":"Unexpected value — inspect the source key",Style(15,muted));
        }
    }
}
