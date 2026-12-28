using System;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed class SharedCoreNativeBridge : MonoBehaviour
{
    private const string Lib = "GameCore";
    [DllImport(Lib)] private static extern IntPtr gamecore_create();
    [DllImport(Lib)] private static extern void gamecore_destroy(IntPtr handle);
    [DllImport(Lib)] private static extern void gamecore_move(IntPtr handle, double x, double z, ulong sequence);
    [DllImport(Lib)] private static extern void gamecore_jump(IntPtr handle, ulong sequence);
    [DllImport(Lib)] private static extern void gamecore_step(IntPtr handle);
    [DllImport(Lib)] private static extern double gamecore_player_x(IntPtr handle);
    [DllImport(Lib)] private static extern int gamecore_player_grounded(IntPtr handle);

    public static bool RunContract()
    {
        var handle = gamecore_create();
        if (handle == IntPtr.Zero) throw new Exception("native core create failed");
        try
        {
            for (ulong i = 0; i < 40; ++i)
            {
                gamecore_move(handle, 1, 0, i + 1);
                gamecore_step(handle);
            }
            if (gamecore_player_x(handle) >= 0.0) throw new Exception("native collision contract failed");
            gamecore_jump(handle, 1000);
            for (var i = 0; i < 8; ++i) gamecore_step(handle);
            if (gamecore_player_grounded(handle) != 0) throw new Exception("native jump contract failed");
            for (ulong i = 0; i < 60; ++i)
            {
                gamecore_move(handle, 1, 0, 1001 + i);
                gamecore_step(handle);
            }
            if (gamecore_player_x(handle) <= 0.5) throw new Exception("native jump-over-fence contract failed");
            Debug.Log("PASS Unity uses shared native C++ core contract");
            return true;
        }
        finally
        {
            gamecore_destroy(handle);
        }
    }
}
