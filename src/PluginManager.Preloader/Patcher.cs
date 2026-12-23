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

    private static void RetireStandaloneVehicleLoader()
    {
        string bcl=System.IO.Path.Combine(Paths.PluginPath,"BigCityLegacy/BigCityLegacy.dll");
        if(!System.IO.File.Exists(bcl))return;
        using(var current=AssemblyDefinition.ReadAssembly(bcl))if(current.MainModule.GetType("LegacyCarBundles.Plugin")==null)return;
        foreach(var file in System.IO.Directory.GetFiles(Paths.PluginPath,"LegacyCarBundles.dll",System.IO.SearchOption.AllDirectories))
        {
            bool legacy=false;
            using(var assembly=AssemblyDefinition.ReadAssembly(file))
                foreach(var type in assembly.MainModule.Types)
                    foreach(var attribute in type.CustomAttributes)
                        if(attribute.AttributeType.FullName=="BepInEx.BepInPlugin" && attribute.ConstructorArguments.Count==3 && (string)attribute.ConstructorArguments[0].Value=="com.bigcitylegacy.carbundles")legacy=true;
            if(!legacy)continue;
            string backup=file+".standalone-disabled";
            if(System.IO.File.Exists(backup))backup+="."+DateTime.UtcNow.Ticks;
            System.IO.File.Move(file,backup);
            BepInEx.Logging.Logger.CreateLogSource("BCL Vehicles").LogInfo("Vehicle loading is integrated in BCL; preserved standalone loader at "+backup);
        }
    }

    public static void Initialize()
    {
        try
        {
            PluginFileTransaction.Apply(Paths.GameRootPath);
            RetireStandaloneVehicleLoader();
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

        try
        {
            string journal = System.IO.Path.Combine(Paths.GameRootPath, "BigCityLegacy/plugin-manager/rollback/prepared");
            if (!System.IO.File.Exists(journal)) PluginManagerMigration.Run(Paths.GameRootPath);
        }
        catch (Exception e)
        {
            BepInEx.Logging.Logger.CreateLogSource("BCL Plugin Manager").LogError("Plugin file migration failed: " + e);
        }
    }
}
