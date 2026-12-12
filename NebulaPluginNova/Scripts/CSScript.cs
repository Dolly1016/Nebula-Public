using Cpp2IL.Core.Extensions;
using Iced.Intel;
using Nebula.Patches;
#if ANDROID
using NebulaAndroid.CSScriptAndroid;
#endif
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using Virial;
using Virial.Runtime;

namespace Nebula.Scripts;

internal class AddonBehaviour
{
    internal class LibraryCondition
    {
        [JsonSerializableField]
        public string Library;
        [JsonSerializableField]
        public string Addon;
    }

    [JsonSerializableField]
    public bool LoadRoles = false;

    [JsonSerializableField]
    public bool UseHiddenMembers = false;

    [JsonSerializableField]
    public List<LibraryCondition> LoadCondition = [];
}

internal record AddonScript(Assembly Assembly, NebulaAddon Addon, object? Reference, AddonBehaviour Behaviour, List<(Assembly LibAssembly, string LibPath)> Assemblies);

[NebulaPreprocess(PreprocessPhase.CompileAddons)]
internal static class AddonScriptManagerLoader
{
    private static bool setUpDone = false;
    static internal string[] ReferenceAssemblies = [];
    internal static void SetUp()
    {
        if (setUpDone) return;
        setUpDone = true;

        ReferenceAssemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(a => a.Location).ToArray();
    }

    static IEnumerator Preprocess(NebulaPreprocessor preprocessor)
    {
        yield return AddonScriptManager.CoLoad(preprocessor);
    }
}

internal static class AddonScriptManager
{
    static public IEnumerable<AddonScript> ScriptAssemblies => scriptAssemblies;
    static private List<AddonScript> scriptAssemblies = [];
    static private Virial.Logging.ILogger Log;

#if PC
    static private string PlatformDefineArgs =>
#if FIXED_VERSION
        " --define PC --define WINDOWS";
#else
        " --define PC";
#endif
#endif

    static private bool TryLoadCache(string dllName, [MaybeNullWhen(false)] out string dllPath)
    {
        var dirPath = PathHelpers.DllCacheDirPath;
        dllPath = dirPath + Path.DirectorySeparatorChar + dllName;

        if (!Directory.Exists(PathHelpers.DllCacheDirPath))
        {
            dllPath = null;
            return false;
        }
        return File.Exists(dllPath);
    }

    static private bool TryLoadAddonCache(NebulaAddon addon, out string dllName, out string dllPath)
    {
        dllName = $"{addon.Id}_{addon.HandshakeHash.ToBase36()}.dll";
        return TryLoadCache(dllName, out dllPath);
    }

    static public IEnumerator CoCheckAndInstallRuntime(NebulaPreprocessor preprocessor)
    {
#if PC
        var psi = new System.Diagnostics.ProcessStartInfo()
        {
            FileName = Path.Combine(BepInEx.Paths.BepInExRootPath, "tools", "AddonScriptCompiler.exe"),
            Arguments = $"--hello",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = PathHelpers.GameRootPath
        };

        var process = System.Diagnostics.Process.Start(psi);
        if (process != null)
        {
            while (!process.HasExited) yield return null;


            if (process.ExitCode == 0) yield break;

            preprocessor.SetLoadingText("Installing .NET Rutime...");
            yield return null;

            string command = "winget";
            string arguments = "install Microsoft.DotNet.DesktopRuntime.8 -e --silent --accept-source-agreements --accept-package-agreements";

            psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = command,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = true, 
                WindowStyle = ProcessWindowStyle.Hidden,
                Verb = "runas"
            };

            process = System.Diagnostics.Process.Start(psi);
            if (process != null)
            {
                while (!process.HasExited) yield return null;
                yield break;
            }
        }
        else
        {
            Log.Error("Failed to start AddonScriptCompiler.exe");
        }
#else
        yield break;
#endif
    }

    static public IEnumerator CoLoad(NebulaPreprocessor preprocessor)
    {
        Log = NebulaAPI.Logging.NebulaLogger("Scripting");

        string versionCheckPath = Path.Combine(PathHelpers.DllCacheDirPath, "compileInfo.txt");
        if (!File.Exists(versionCheckPath) || File.ReadAllText(versionCheckPath) != NebulaPlugin.PluginBuildNumStr)
        {
            preprocessor.SetLoadingText("Deleting Addon Caches");
            
            if (Directory.Exists(PathHelpers.DllCacheDirPath)) Directory.Delete(PathHelpers.DllCacheDirPath, true);
            do { yield return Effects.Wait(0.5f); } while (Directory.Exists(PathHelpers.DllCacheDirPath));

            Directory.CreateDirectory(PathHelpers.DllCacheDirPath);
            do { yield return Effects.Wait(0.5f); } while (!Directory.Exists(PathHelpers.DllCacheDirPath));

            File.WriteAllText(versionCheckPath, NebulaPlugin.PluginBuildNumStr);
        }

        // Write references.txt at the start
        AddonScriptManagerLoader.SetUp();

        preprocessor.SetLoadingText("Compiling Addon Scripts");
        yield return null;

        if (!Directory.Exists(PathHelpers.DllCacheDirPath)) Directory.CreateDirectory(PathHelpers.DllCacheDirPath);

#if PC
        string referencesPath = Path.Combine(PathHelpers.DllCacheDirPath, "references.txt");
        File.WriteAllLines(referencesPath, AddonScriptManagerLoader.ReferenceAssemblies);


#endif


        bool triedChecking = false;

        foreach (var addon in NebulaAddon.AllAddons)
        {
            string prefix = addon.InZipPath + "Scripts/";
            string libPrefix = addon.InZipPath + "Libraries/";

            AddonBehaviour? addonBehaviour = null;
            var behaviour = addon.Archive.GetEntry(prefix + ".behaviour");
            if (behaviour != null)
            {
                using var stream = behaviour.Open();
                addonBehaviour = JsonStructure.Deserialize<AddonBehaviour>(stream);
            }

            List<(Assembly LibAssembly, string LibPath)> loadedLibs = [];

            //依存先アドオンのアセンブリ
            foreach(var dep in addon.Dependency)
            {
                if(scriptAssemblies.Find(entry => entry.Addon == dep, out var depScript))
                {
                    foreach (var depLib in depScript.Assemblies)
                    {
                        if(!loadedLibs.Any(l => l.LibPath == depLib.LibPath)) loadedLibs.Add(depLib);
                    }
                }
            }

            bool TryLoadAddonFrom(string addonPath)
            {
                try
                {
                    var compiledAssembly = NebulaPlugin.NoSAssemblyContext.LoadFromAssemblyPath(addonPath);
                    loadedLibs.Add((compiledAssembly, addonPath));
                    scriptAssemblies.Add(new(compiledAssembly, addon, null, addonBehaviour ?? new(), loadedLibs));
                    NebulaAPI.Preprocessor?.PickUpPreprocess(compiledAssembly);
                }
                catch (Exception e)
                {
                    return false;
                }
                return true;
            }

            bool TryLoadFrom(string dllPath, out Assembly assembly)
            {
                try
                {
                    assembly = NebulaPlugin.NoSAssemblyContext.LoadFromAssemblyPath(dllPath);
                }
                catch (Exception e)
                {
                    assembly = null!;
                    return false;
                }
                return true;
            }

            var libraries = addon.Archive.Entries.Where(e => e.FullName.StartsWith(libPrefix) && e.FullName.EndsWith(".dll")).ToArray();
            if (libraries.Length > 0)
            {
                yield return preprocessor.SetLoadingText("Loading Addon Libraries\n" + addon.Id);

                foreach (var lib in libraries)
                {
                    var fileName = $"{addon.Id}_{addon.HandshakeHash.ToBase36()}_{lib.FullName.Substring(libPrefix.Length, lib.FullName.Length - libPrefix.Length - 4)}.dll";

                    //読み込み条件を考慮。依存ライブラリが読み込まれていれば読み込みをスキップ
                    var libName = lib.Name.Substring(0, lib.Name.Length - 4);
                    if(addonBehaviour?.LoadCondition.Find(cond => cond.Library == libName, out var found) ?? false)
                    {
                        if (addon.Dependency.Any(addon => addon.Id == found.Addon)) continue;
                    }

                    if (!TryLoadCache(fileName, out var libPath) || !TryLoadFrom(libPath, out var libAssembly))
                    {
                        {
                            using var srcStream = lib.Open();
                            using var dstStream = File.Create(libPath);
                            srcStream.CopyTo(dstStream);
                            dstStream.Flush();
                        }
                        libAssembly = NebulaPlugin.NoSAssemblyContext.LoadFromAssemblyPath(libPath);
                    }

                    loadedLibs.Add((libAssembly, libPath));
                }
            }

            if (!triedChecking)
            {
                triedChecking = true;
                yield return CoCheckAndInstallRuntime(preprocessor);
            }

            var sources = addon.Archive.Entries.Where(e => e.FullName.StartsWith(prefix) && e.FullName.EndsWith(".cs")).ToArray();
            if (sources.Length == 0) continue;
            yield return preprocessor.SetLoadingText("Compiling Addon Scripts\n" + addon.Id);

            

            if (!TryLoadAddonCache(addon, out var dllName, out var outputPath) || !TryLoadAddonFrom(outputPath))
            {
                string moduleName = "Script." + addon.Id.HeadUpper();

#if PC
                string tempDir = Path.Combine(PathHelpers.DllCacheDirPath, "temp");
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
                Directory.CreateDirectory(tempDir);
                foreach (var srcEntry in sources)
                {
                    string relativePath = srcEntry.FullName.Substring(prefix.Length).Replace("..", "Dir");
                    string outPath = Path.Combine(tempDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                    using var srcStream = srcEntry.Open();
                    using var dstStream = File.Create(outPath);
                    srcStream.CopyTo(dstStream);
                }

                var args = $"--module-name \"{moduleName}\" --source-dir \"{tempDir}\" --output \"{outputPath}\" --config \"{referencesPath}\" --virial-version {NebulaAPI.APIVersion.Major}{PlatformDefineArgs}";
                if (loadedLibs.Count > 0) args += " " + string.Join(" ", loadedLibs.Select(entry => $" --reference \"{entry.LibPath}\""));
                var psi = new System.Diagnostics.ProcessStartInfo()
                {
                    FileName = Path.Combine(BepInEx.Paths.BepInExRootPath, "tools", "AddonScriptCompiler.exe"),
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = PathHelpers.GameRootPath
                };
                if (addonBehaviour?.UseHiddenMembers ?? false) psi.Arguments += " --use-hidden-members";

                var process = System.Diagnostics.Process.Start(psi);
                if (process != null)
                {
                    while (!process.HasExited)
                    {
                        yield return null;
                    }

                    if (process.ExitCode == 0 && File.Exists(outputPath))
                    {
                        TryLoadAddonFrom(outputPath);
                        Log.Message("Compile Finished (Addon: " + addon.Id + ")\n  " + process.StandardOutput.ReadToEnd().Replace("\n", "\n  "));
                    }
                    else
                    {
                        Log.Error("Compile Error! Scripts is ignored (Addon: " + addon.Id + ")\n  " + process.StandardError.ReadToEnd().Replace("\n", "\n  "));
                    }
                }
                else
                {
                    Log.Error("Failed to start AddonScriptCompiler.exe (Addon: " + addon.Id + ")");
                }
#else
                var found = Compiler.Compile(moduleName, AddonScriptManagerLoader.ReferenceAssemblies, sources.Select(s => (s.FullName.Substring(prefix.Length), new StreamReader(s.Open()).ReadToEnd())).ToArray(), outputPath, addonBehaviour?.UseHiddenMembers ?? false, NebulaAPI.APIVersion.Major);
                if (found) TryLoadAddonFrom(outputPath);        
#endif
            }

        }
        
        // Clean up temp directory after compiling all addons
        string finalTempDir = Path.Combine(PathHelpers.DllCacheDirPath, "temp");
        if (Directory.Exists(finalTempDir))
        {
            Directory.Delete(finalTempDir, true);
        }

        yield break;
    }

    /// <summary>
    /// 指定したディレクトリ内のスクリプトをコンパイルします。PC版でのみ使用できます。
    /// コンパイルログは出力先の隣(出力先のパス + ".log")に出力されます。
    /// </summary>
    /// <param name="moduleName">モジュール名。</param>
    /// <param name="sourceDir">スクリプトのあるディレクトリ。サブディレクトリ内のスクリプトも対象になります。</param>
    /// <param name="extraReferences">追加で参照するDLLのパス。</param>
    /// <param name="outputPath">出力先のDLLのパス。</param>
    /// <param name="useHiddenMembers">NebulaとNebulaAPIの非公開メンバへのアクセスを許可するかどうか。</param>
    /// <param name="callback">コンパイルに成功し、DLLが出力された場合にtrueを受け取ります。</param>
    static public IEnumerator CoCompileDirectory(string moduleName, string sourceDir, IEnumerable<string> extraReferences, string outputPath, bool useHiddenMembers, Action<bool> callback)
    {
#if PC
        string referencesPath = Path.Combine(PathHelpers.DllCacheDirPath, "references.txt");

        var args = $"--module-name \"{moduleName}\" --source-dir \"{sourceDir}\" --output \"{outputPath}\" --config \"{referencesPath}\" --virial-version {NebulaAPI.APIVersion.Major}{PlatformDefineArgs}";
        foreach (var reference in extraReferences) args += $" --reference \"{reference}\"";
        if (useHiddenMembers) args += " --use-hidden-members";

        var psi = new System.Diagnostics.ProcessStartInfo()
        {
            FileName = Path.Combine(BepInEx.Paths.BepInExRootPath, "tools", "AddonScriptCompiler.exe"),
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = PathHelpers.GameRootPath
        };

        var process = System.Diagnostics.Process.Start(psi);
        if (process == null)
        {
            Log.Error("Failed to start AddonScriptCompiler.exe (Module: " + moduleName + ")");
            callback.Invoke(false);
            yield break;
        }

        while (!process.HasExited)
        {
            yield return null;
        }

        callback.Invoke(process.ExitCode == 0 && File.Exists(outputPath));
#else
        callback.Invoke(false);
        yield break;
#endif
    }

}