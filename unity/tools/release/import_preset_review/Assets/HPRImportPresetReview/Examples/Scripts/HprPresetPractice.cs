using UnityEngine;

namespace HPR.ImportPresetReview.Examples
{
    // Optional native teaching scene only. Never applies presets or modifies assets.
    [DisallowMultipleComponent]
    public sealed class HprPresetPractice : MonoBehaviour
    {
        public Texture2D existingTexture;
        public Texture2D referenceTexture;
        public bool Ready => existingTexture != null && referenceTexture != null;
        static void Panel(Rect r, Color c)
        {
            var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        static GUIStyle Text(int size,Color c,bool bold=false)
        {
            return new GUIStyle(GUI.skin.label){fontSize=size,wordWrap=true,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,normal={textColor=c}};
        }
        static void Card(float x,string label,Texture2D texture,Color accent)
        {
            var white=new Color(.94f,.96f,1f);var soft=new Color(.72f,.79f,.88f);
            Panel(new Rect(x,122,424,328),new Color(.115f,.16f,.23f));
            Panel(new Rect(x,122,424,5),accent);
            GUI.Label(new Rect(x+18,138,388,30),label,Text(22,accent,true));
            if(texture==null){GUI.Label(new Rect(x+18,182,388,70),"Missing example texture",Text(20,white));return;}
            GUI.DrawTexture(new Rect(x+18,184,240,240),texture,ScaleMode.ScaleToFit,false);
            GUI.Label(new Rect(x+276,187,134,52),"Filter\n"+texture.filterMode,Text(17,white,true));
            GUI.Label(new Rect(x+276,248,134,55),"Read/Write\n"+(texture.isReadable?"On":"Off"),Text(17,soft));
            GUI.Label(new Rect(x+276,310,134,55),"Mip levels\n"+texture.mipmapCount,Text(17,soft));
            GUI.Label(new Rect(x+276,371,134,50),texture.width+" x "+texture.height+" pixels",Text(15,soft));
        }
        void OnGUI()
        {
            float scale=Mathf.Min(Screen.width/960f,Screen.height/540f);if(scale<=0f)return;
            var old=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-960f*scale)*.5f,(Screen.height-540f*scale)*.5f,0),Quaternion.identity,new Vector3(scale,scale,1));
            try{
                var white=new Color(.94f,.96f,1f);var soft=new Color(.72f,.79f,.88f);
                Panel(new Rect(0,0,960,540),new Color(.065f,.095f,.15f));
                GUI.Label(new Rect(42,27,876,42),"IMPORT PRESET PRACTICE",Text(30,white,true));
                GUI.Label(new Rect(42,74,876,42),"Identical source pixels, different saved texture import settings. These are actual imported textures.",Text(18,soft));
                Card(42,"Existing import",existingTexture,new Color(.99f,.69f,.32f));
                Card(494,"Reference import",referenceTexture,new Color(.35f,.83f,.65f));
                GUI.Label(new Rect(42,465,876,58),"Return to Edit Mode. Follow the copy-only preset exercise in the guide, then inspect the exercise folder. No defaults are installed by this scene.",Text(17,soft));
            }finally{GUI.matrix=old;}
        }
    }
}
