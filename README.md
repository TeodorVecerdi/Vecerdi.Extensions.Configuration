# Vecerdi.Extensions.Configuration

Unity-aware sources for `Microsoft.Extensions.Configuration`, plus an editor window that shows the
effective configuration and where each value came from. The stock providers work in Unity on desktop;
what they lack is a way to read from `Resources` on every platform, an idea of the environment you are
running in (editor, development build, release), and reload notifications that arrive on the main
thread. This package adds those and nothing else: your container, options binding, and providers from
elsewhere keep working unchanged.

## Features

- **Sources that fit Unity.** JSON from `Resources` (all platforms, before the first scene), from
  `StreamingAssets`, from `persistentDataPath`, from any absolute path, or every JSON file in a
  directory; and a whole text file as one value, for prompts and templates.
- **Environment layering.** `UnityHostEnvironment` names where you run (`Editor`, `Development`,
  `Production`) and on what (`Windows`, `macOS`, `Linux`, `Android`, `iOS`, `WebGL`). Every source
  has an overload that layers `name.json`, `name.Development.json`, `name.Windows.json`, in that order.
- **Reloads on the main thread.** The file-backed sources watch their files, collapse a save into one
  reload, and raise the reload token on the Unity main thread, so `IOptionsMonitor.OnChange` handlers
  can touch Unity APIs. `AddOnMainThread` gives any other provider the same guarantee.
- **Plain JSON.** Keys are exactly what the document spells out; file names carry no meaning.
  Comments and trailing commas are allowed.
- **A Configuration window.** Every key, its winning value, and the provider that supplied it, with a
  filter and a reload button. Follows reload tokens, so a file save shows up immediately.

## Requirements

- Unity 7, compiling scripts with MSBuild (its default). The projects are hand-written `Unity.Sdk` projects, not assembly definitions, so Unity 6 can't build them.
- [Vecerdi.Extensions.DependencyInjection](https://github.com/TeodorVecerdi/Vecerdi.Extensions.DependencyInjection) beside it.
- The NuGet host patch; see Installation.

## Installation

This library is designed to be embedded directly in your project. Add it as a submodule or copy the
source under `Assets/`:

```
git submodule add https://github.com/TeodorVecerdi/Vecerdi.Extensions.Configuration.git Assets/Scripts/Vecerdi.Extensions.Configuration
```

Each project sits in a folder named after its assembly: `Vecerdi.Extensions.Configuration.Editor` is editor-only and
`Vecerdi.Extensions.Configuration.Tests` holds the edit-mode NUnit tests.

This library names the projects of the other Vecerdi libraries it uses
(`<UpmProjectReference Include="Vecerdi.Extensions.Core.csproj" />`) instead of giving their paths. Installed through
the Package Manager, Unity resolves those names itself. Under `Assets/` it doesn't: its list of names covers only
packages, and a name it doesn't know is dropped without an error, so the build fails on the missing types instead.
Add this to `UnityProject.Build.targets` at the project root, which Unity imports into every project outside a
package. It also makes the library usable from assembly definitions, which list its assemblies by name, and from
scripts outside any assembly definition:

```xml
<Project>
    <!-- Lets assembly definitions, and scripts outside any, use the library. -->
    <Import Project="$(MSBuildThisFileDirectory)Assets/**/Package.Build.targets" />

    <!-- Finds a project under Assets by its file name. -->
    <ItemGroup>
        <_FirstPartyProject Include="$(MSBuildThisFileDirectory)Assets/**/*.csproj" Exclude="$(MSBuildThisFileDirectory)Assets/**/*~/**" />
        <!-- An item list doesn't expand inside a property function, but metadata that holds one does. -->
        <UpmProjectReference Update="@(UpmProjectReference)">
            <_FirstPartyProjects Condition="'%(_HintPath)' == ''">@(_FirstPartyProject)</_FirstPartyProjects>
            <_HintPath Condition="'%(_HintPath)' == ''">$([System.Text.RegularExpressions.Regex]::Match('%(_FirstPartyProjects)', '[^;]*[\\/]$([System.Text.RegularExpressions.Regex]::Escape('%(Identity)'))(?=;|$)').Value)</_HintPath>
        </UpmProjectReference>
    </ItemGroup>
</Project>
```

The NuGet packages it uses are `PackageReference`s in its projects. Unity 7 restores them, but its editor
doesn't load their assemblies on its own: install the NuGet host patch into the editor with [UnityRoslynUpdater](https://github.com/TeodorVecerdi/UnityRoslynUpdater)'s
`nuget` operation (`--only nuget`). The versions come from the `Directory.Packages.props` of the project that
holds this one, or from this repository's own when there is none. They are: Microsoft.Extensions.Configuration, its Abstractions and Microsoft.Extensions.Primitives.

## Quick start

```csharp
using Microsoft.Extensions.Configuration;
using Vecerdi.Extensions.Configuration;

var environment = UnityHostEnvironment.Current;
var configuration = new ConfigurationManager();

configuration
    .AddResourcesJson("config/appsettings", environment)              // shipped defaults + appsettings.Development / appsettings.Windows
    .AddPersistentDataJson("settings.json", environment)               // per-user overrides, reloaded when the file changes
    .AddEnvironmentVariables("MYGAME_")                                // stock Microsoft source, works as is
    .ExposeToInspector();                                              // show it in Vecerdi.Extensions > Configuration

var provider = new ServiceCollection()
    .AddSingleton<IConfiguration>(configuration)
    .Configure<AudioOptions>(configuration.GetSection("Audio"))
    .BuildServiceProvider();
```

With [Vecerdi.Extensions.DependencyInjection](https://github.com/TeodorVecerdi/Vecerdi.Extensions.DependencyInjection)
the same calls go inside `ServiceManager.RegisterConfiguration`, which hands you its `ConfigurationManager`.

### Sources

| Call | Reads | Reload | Notes |
|---|---|---|---|
| `AddResourcesJson("config/appsettings")` | `TextAsset` under a `Resources` folder | no | Every platform. Path without extension. |
| `AddStreamingAssetsJson("appsettings.json")` | file under `StreamingAssets` | watcher | Not a file system on Android/WebGL: treated as absent there. |
| `AddPersistentDataJson("settings.json")` | file under `persistentDataPath` | watcher | |
| `AddUnityJsonFile(absolutePath)` | any JSON file | watcher | |
| `AddDirectoryJson(directory)` | every `*.json` directly in the directory | watcher | Merged in ordinal path order; later files win. |
| `AddTextFile("SystemPrompt", path)` | whole file as one value | watcher | |
| `AddOnMainThread(b => ...)` | whatever you add inside | marshalled | Wraps foreign sources so their tokens fire on the main thread. |

Every call takes `optional` (default `true`) and, where it applies, `reloadOnChange` (default `true`).

### Environments

```csharp
var env = UnityHostEnvironment.Current;   // Editor / Development / Production + platform name
env.IsProduction                          // Debug.isDebugBuild false, outside the editor
UnityHostEnvironment.Override(new("Staging", "Windows"));   // e.g. from a launcher flag; null to detect again
```

The environment overloads add optional variants after the base:

```
appsettings.json → appsettings.Development.json → appsettings.Windows.json
vault/            → vault/Development/            → vault/Windows/
```

so a build can lower `Logging:Unity:StackTraces` to `WarningsAndErrors` without touching the editor's
defaults.

### The Configuration window

`Vecerdi.Extensions > Configuration` lists each registered root. Register a `ConfigurationManager` with
`ExposeToInspector(name)`, or any built root with `ConfigurationInspector.Register(name, root)`. The
Provider column names the source that won for each key, which is the fastest way to find out why a
value is not what you expected.

## License

[MIT](LICENSE).
