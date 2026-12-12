using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Nebula.Utilities;

static public class PathHelpers
{
#if ANDROID
    static private readonly string AndroidDataPath = Innersloth.IO.FileIO.GetDataPathTo(["NebulaOnTheShip"]);
    static public string GameRootPath { get; } = Path.Combine(AndroidDataPath, "AsGameRoot");
    static public string BepInExRootPath { get; } = Path.Combine(AndroidDataPath, "AsBepInEx");

    static public void CreateAndroidDirectories()
    {
        Directory.CreateDirectory(GameRootPath);
        Directory.CreateDirectory(BepInExRootPath);
    }
#else
    static public string GameRootPath =>
#if PC
        BepInEx.Paths.GameRootPath;
#else
        BepInEx.Paths.BepInExRootPath + Path.DirectorySeparatorChar + "NebulaOnTheShip";
#endif

    static public string BepInExRootPath => BepInEx.Paths.BepInExRootPath;
#endif
    static public string DllCacheDirPath => PathHelpers.GameRootPath + Path.DirectorySeparatorChar + "Cache" + Path.DirectorySeparatorChar + "Dll";
    static public string NebulaLibsPath => PathHelpers.GameRootPath + Path.DirectorySeparatorChar + "NebulaLibs";
}
