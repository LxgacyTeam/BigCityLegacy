# 构建 BCL

**要求：**

- 已安装 BepInEx 5 的 MadOut2 9.4。
- .NET SDK。

**构建步骤：**

1. 将 BepInEx 5 安装到游戏文件夹中，然后启动游戏一次。
2. 克隆并构建项目，同时传入游戏根目录的**绝对路径**：

```bat
git clone --recurse-submodules https://github.com/LxgacyTeam/BigCityLegacy.git
cd BigCityLegacy
dotnet build -c Release -p:GameDir="path\to\game\dir" -p:CopyToPlugins=true
```

Release 构建会在 `bin/Release` 中生成 `BigCityLegacy-<版本>-win.zip` 和 `BigCityLegacy-<版本>-linux.zip`。使用 `-c Debug` 会在 `bin/Debug` 中生成以 `-debug-win.zip` 和 `-debug-linux.zip` 结尾的压缩包。每种配置下，两个平台共用一个内置两种平台 NavMesh 数据的 DLL。将对应平台的压缩包解压到已安装 BepInEx 的游戏根目录。若只需编译而无需打包，请传入 `-p:CreateReleasePackages=false`。

> [!NOTE]
> 在 Visual Studio 中打开项目时，请务必在每个 `.csproj` 文件的 `<GameDir>` 属性中设置游戏根目录的路径。之后，所有必需的 Unity 和 BepInEx 程序集都会自动添加为引用。

> [!WARNING]
> 通过命令行选项传入 `GameDir` 属性时，**必须使用绝对路径**。使用 `..\` 或其他相对路径可能导致构建错误，因为该属性也会影响位于嵌套目录中的依赖项目 LegacyUIFramework。
