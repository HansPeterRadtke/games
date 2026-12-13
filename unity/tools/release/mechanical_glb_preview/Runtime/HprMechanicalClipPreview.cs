using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HPR.MechanicalPreview
{
    // Private sample adapter. One imported rigid-node clip at a time.
    // No claim that normal Animator layer mixing composes disjoint properties.
    public sealed class HprMechanicalClipPreview : MonoBehaviour
    {
        public GameObject modelPrefab;
        public GameObject editorPreview;
        public AnimationClip[] clips;
        public bool autoPlay;
        GameObject instance;
        PlayableGraph graph;
        AnimationClipPlayable playable;
        float time;
        int selected = -1;
        bool playing;
        string failure = "";
        public GameObject ActiveModel => instance;
        public int Selected => selected;
        public float CurrentTime => time;
        public bool Playing => playing;
        public string Failure => failure;
        public float Duration => selected >= 0 && clips != null && selected < clips.Length && clips[selected] != null ? clips[selected].length : 0f;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (SelectClip(0)) playing = autoPlay;
        }

        void DisposeInstance()
        {
            playing = false;
            if (graph.IsValid()) graph.Destroy();
            if (instance != null)
            {
                instance.SetActive(false);
                Destroy(instance);
                instance = null;
            }
            selected = -1;
            time = 0f;
        }

        void OnDisable()
        {
            DisposeInstance();
            if (editorPreview != null && editorPreview != gameObject)
                editorPreview.SetActive(true);
        }

        public bool SelectClip(int index)
        {
            if (!Application.isPlaying || modelPrefab == null || clips == null ||
                index < 0 || index >= clips.Length || clips[index] == null ||
                clips[index].legacy || clips[index].length <= 0f)
            {
                failure = "Choose a valid imported non-legacy clip.";
                return false;
            }
            // Recreate from the exact imported prefab so unanimated properties
            // cannot inherit the pose left by the previously selected clip.
            DisposeInstance();
            try
            {
                if (editorPreview != null && editorPreview != gameObject)
                    editorPreview.SetActive(false);
                instance = Instantiate(modelPrefab, transform, false);
                var animator = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph = PlayableGraph.Create("HPR private rigid clip preview");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                playable = AnimationClipPlayable.Create(graph, clips[index]);
                playable.SetApplyFootIK(false);
                var output = AnimationPlayableOutput.Create(graph, "Animation", animator);
                output.SetSourcePlayable(playable);
                selected = index;
                graph.Play();
                failure = "";
                if (!Seek(0f)) throw new InvalidOperationException("Initial seek failed.");
                return true;
            }
            catch (Exception e)
            {
                failure = "Preview failed: " + e.GetType().Name;
                DisposeInstance();
                if (editorPreview != null && editorPreview != gameObject)
                    editorPreview.SetActive(true);
                return false;
            }
        }

        public bool Seek(float seconds)
        {
            if (!graph.IsValid() || selected < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                return false;
            // Imported clips may loop at the exact end. Use an explicitly
            // bounded near-end position instead of falsely showing the start.
            float end = Mathf.Max(0f, Duration - 0.0001f);
            time = Mathf.Clamp(seconds, 0f, end);
            playable.SetTime(time);
            graph.Evaluate(0f);
            return true;
        }

        public bool SetPlaying(bool value)
        {
            if (!graph.IsValid() || selected < 0) return false;
            if (value && time >= Mathf.Max(0f, Duration - .001f)) Seek(0f);
            playing = value;
            return true;
        }

        void Update()
        {
            if (!playing) return;
            if (!Seek(time + Time.unscaledDeltaTime) || time >= Mathf.Max(0f, Duration - .0001f))
                playing = false;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            float width = Mathf.Min(365f, Mathf.Max(280f, Screen.width * .32f));
            GUILayout.BeginArea(new Rect(14, 14, width, Mathf.Min(Screen.height - 28, 460)), GUI.skin.box);
            GUILayout.Label("MECHANICAL CLIP REVIEW", new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold });
            GUILayout.Label("Select the complete demonstration or inspect one independent clip.");
            if (clips != null)
                for (int i = 0; i < clips.Length; i++)
                {
                    bool current = i == selected;
                    var label = clips[i] == null ? "(missing clip)" : clips[i].name;
                    if (GUILayout.Button((current ? "▶ " : "") + label, GUILayout.MinHeight(32)) && !current)
                        SelectClip(i);
                }
            GUI.enabled = selected >= 0;
            GUILayout.Space(8);
            GUILayout.Label(time.ToString("F2") + " / " + Duration.ToString("F2") + " s");
            float next = GUILayout.HorizontalSlider(time, 0f, Mathf.Max(.0001f, Duration));
            if (Mathf.Abs(next - time) > .00001f) { SetPlaying(false); Seek(next); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(playing ? "Pause" : "Play", GUILayout.Height(30))) SetPlaying(!playing);
            if (GUILayout.Button("Restart", GUILayout.Height(30))) { SetPlaying(false); Seek(0f); }
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            GUILayout.Space(4);
            GUILayout.Label("One clip at a time. Near-end scrub; not a physics controller.");
            if (!string.IsNullOrEmpty(failure)) GUILayout.Label(failure);
            GUILayout.EndArea();
        }
    }
}
