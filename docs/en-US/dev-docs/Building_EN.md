# Building BCL

**Requirements:**

- MadOut2 9.4 with BepInEx 5 installed.
- .NET SDK.

**Build process:**

1. Install BepInEx 5 into the game folder and launch the game once.
2. Clone and build the project, passing the **absolute path** to the game root folder:

```bat
git clone --recurse-submodules https://github.com/LxgacyTeam/BigCityLegacy.git
cd BigCityLegacy
dotnet build -c Release -p:GameDir="path\to\game\dir" -p:CopyToPlugins=true
```

A Release build creates `BigCityLegacy-<version>-win.zip` and `BigCityLegacy-<version>-linux.zip` in `bin/Release`. Building with `-c Debug` creates archives ending in `-debug-win.zip` and `-debug-linux.zip` in `bin/Debug`. Each configuration uses the same DLL on both platforms and embeds both NavMesh bundles. Extract the appropriate archive into the game folder with BepInEx installed. To build without archives, pass `-p:CreateReleasePackages=false`.

> [!NOTE]
> When opening the project in Visual Studio, make sure to set the path to the game root folder in the `<GameDir>` property in every `.csproj` file. After that, all required Unity and BepInEx assemblies will be referenced automatically.

> [!WARNING]
> When passing the `GameDir` property through a CLI flag, you **must use an absolute path**. Using `..\` or other relative paths can cause build errors, because this property also affects the dependent LegacyUIFramework project located in one of the nested directories.
