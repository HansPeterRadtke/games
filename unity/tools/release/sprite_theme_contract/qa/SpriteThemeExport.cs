#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace HPR.SpriteThemeContract.PrivateQA
{
    public static class SpriteThemeExport
    {
        public static void Run()
        {
            string path=Environment.GetEnvironmentVariable("HPR_THEME_EXPORT");
            if(!Application.isBatchMode||string.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||File.Exists(path)||
                !AssetDatabase.IsValidFolder("Assets/HPRSpriteThemeContract"))
                throw new InvalidOperationException("New private package export required.");
#pragma warning disable 0618
            AssetDatabase.ExportPackage("Assets/HPRSpriteThemeContract",path,ExportPackageOptions.Recurse);
#pragma warning restore 0618
            if(!File.Exists(path))throw new IOException("Missing native archive.");
            Debug.Log("HPR_THEME_NATIVE_EXPORT_PASS");
        }
    }
}
#endif
