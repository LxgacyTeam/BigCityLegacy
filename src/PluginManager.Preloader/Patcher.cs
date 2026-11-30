using System;
using System.Collections.Generic;
using BepInEx;
using Mono.Cecil;

public static class PluginManagerPatcher
{
    public static IEnumerable<string> TargetDLLs
    {
        get
        {
            return new string[0];
        }
    }

    public static void Patch(AssemblyDefinition assembly)
    {
    }

    public static void Initialize()
    {
        try
        {
            PluginFileTransaction.Apply(Paths.GameRootPath);
        }
        catch (Exception e)
        {
            try
            {
                string state = System.IO.Path.Combine(Paths.GameRootPath, "BigCityLegacy/plugin-manager");
                System.IO.File.WriteAllText(System.IO.Path.Combine(state, "error.txt"), e.ToString());
                if (!System.IO.File.Exists(System.IO.Path.Combine(state, "rollback/prepared")))
                {
                    string plan = System.IO.Path.Combine(state, "apply.xml"), failed = System.IO.Path.Combine(state, "failed.xml");
                    if (System.IO.File.Exists(failed))
                        System.IO.File.Delete(failed);
                    if (System.IO.File.Exists(plan))
                        System.IO.File.Move(plan, failed);
                }
            }
            catch
            {
            }

            BepInEx.Logging.Logger.CreateLogSource("BCL Plugin Manager").LogError("Queued operation failed; previous files restored when possible: " + e);
        }
    }
}
