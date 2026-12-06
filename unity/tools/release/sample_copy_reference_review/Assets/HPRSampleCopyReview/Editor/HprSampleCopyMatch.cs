using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HPR.SampleCopyReview
{
    // Intentionally independent of Unity: exact filename/type candidates are
    // review evidence, not proof of intended reference ownership.
    public static class SampleCopyMatch
    {
        static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".asset", ".prefab", ".unity", ".mat", ".anim", ".controller",
            ".overrideController", ".mask", ".physicMaterial", ".physicsMaterial2D",
            ".spriteatlas", ".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr",
            ".hdr", ".bmp", ".wav", ".ogg", ".mp3", ".fbx", ".obj",
            ".cubemap", ".rendertexture", ".playable"
        };

        public static bool IsBelow(string path, string folder) =>
            !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(folder) &&
            path.StartsWith(folder + "/", StringComparison.Ordinal);

        public static bool Eligible(string path) =>
            !string.IsNullOrEmpty(path) && Extensions.Contains(Path.GetExtension(path));

        public static string Key(string path, string type)
        {
            if (!Eligible(path) || string.IsNullOrEmpty(type)) return null;
            return Path.GetFileName(path) + "\n" + type;
        }

        public static string[] Candidates(string target, string type, string sampleRoot,
            IEnumerable<SampleAssetIdentity> locals)
        {
            string key = Key(target, type);
            if (key == null) return Array.Empty<string>();
            return locals.Where(x => x != null && IsBelow(x.path, sampleRoot) &&
                    string.Equals(Key(x.path, x.type), key, StringComparison.Ordinal))
                .Select(x => x.path).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        }
    }

    [Serializable]
    public sealed class SampleAssetIdentity
    {
        public string path, type;
    }
}
