using System;

public static class SharedCoreUnityContractRunner
{
    public static void Run()
    {
        SharedCoreNativeBridge.RunContract();
        Console.WriteLine("PASS Unity shared-core native adapter contract");
    }
}
