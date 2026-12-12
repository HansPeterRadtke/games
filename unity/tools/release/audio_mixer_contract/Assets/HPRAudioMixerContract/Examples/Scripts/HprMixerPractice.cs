using UnityEngine;
using UnityEngine.Audio;

namespace HPR.AudioMixerContract.Examples
{
    public sealed class HprMixerPractice : MonoBehaviour
    {
        public AudioMixer currentMixer, legacyMixer;
        public const string RequiredName = "MasterVolume";
        public bool CurrentPresent => currentMixer != null && currentMixer.GetFloat(RequiredName,out _);
        public bool LegacyPresent => legacyMixer != null && legacyMixer.GetFloat(RequiredName,out _);
        public bool LegacyOldNamePresent => legacyMixer != null && legacyMixer.GetFloat("MasterVol",out _);
        void OnGUI()
        {
            float scale=Mathf.Max(.3f,Mathf.Min(Screen.width/960f,Screen.height/540f));
            var previous=GUI.matrix;var oldColor=GUI.color;
            try
            {
                GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-960*scale)/2,(Screen.height-540*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
                GUI.color=new Color(.07f,.13f,.21f,1);GUI.DrawTexture(new Rect(0,0,960,540),Texture2D.whiteTexture);
                GUI.color=Color.white;
                var heading=new GUIStyle(GUI.skin.label){fontSize=30,fontStyle=FontStyle.Bold};
                var body=new GUIStyle(GUI.skin.label){fontSize=19,wordWrap=true};
                var tag=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold};
                GUI.Label(new Rect(32,25,896,48),"Audio Mixer Contract • practice",heading);
                GUI.Label(new Rect(32,83,896,52),"A script expects the exact name MasterVolume on both mixers. Native name lookup is read-only.",body);
                Card(32,155,"Current mixer",CurrentPresent?"PRESENT":"MISSING",CurrentPresent,
                    "Expected: MasterVolume\nActual lookup: "+(CurrentPresent?"found":"not found"),tag,body);
                Card(488,155,"Legacy mixer",LegacyPresent?"PRESENT":"MISSING",LegacyPresent,
                    "Expected: MasterVolume\nOld name MasterVol: "+(LegacyOldNamePresent?"found":"not found"),tag,body);
                GUI.Label(new Rect(32,430,896,87),"In Edit Mode, inspect both mixer assets with the same required name. The legacy mixer will need manual review. This example does not change settings or play sound.",body);
            }
            finally{GUI.matrix=previous;GUI.color=oldColor;}
        }
        static void Card(float x,float y,string title,string result,bool present,string detail,GUIStyle tag,GUIStyle body)
        {
            GUI.color=new Color(.12f,.21f,.31f,1);GUI.DrawTexture(new Rect(x,y,440,244),Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(new Rect(x+18,y+16,400,40),title,tag);
            GUI.color=present?new Color(.44f,.95f,.71f):new Color(1f,.68f,.43f);
            GUI.Label(new Rect(x+18,y+76,400,42),result,tag);
            GUI.color=Color.white;GUI.Label(new Rect(x+18,y+128,400,100),detail,body);
        }
    }
}
