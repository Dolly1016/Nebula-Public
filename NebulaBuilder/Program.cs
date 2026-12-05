using Nebula;
using Octokit;
using System.Diagnostics;
using System.IO.Compression;

Console.WriteLine(GetDisplayVersion() + " ("+ GetTagVersion() +")");

List<Process> AllProcess = [];

var githubClient = new GitHubClient(new ProductHeaderValue("lr")) { Credentials = new(GetGitHubToken()) };

bool exit = false;
string? githubReleaseUrl = null;

EnzipAsset(Environment.GetEnvironmentVariable("AmongUsRelease") + "\\Nebula_Steam");

AllProcess.Add(Process.Start(PrepareGamePath("AmongUsMod") + "\\Among Us.exe"));

while (!exit)
{
    Console.WriteLine("\nキーを入力して操作してください。\nD: リリース名用の名称をコピー\nT: タグ用の名称をコピー\nC: (リリース後のみ)リリースのURLをコピー\nR: GitHubのリリース作成ページを開く\nF: リリースフォルダを開く\nG: ゲームの起動・ゲームフォルダを開く\nU: 最新版として公開\nSpace: 終了");

    ConsoleKey ReadKey(){
        var key = Console.ReadKey();
        Console.WriteLine("\n\n");
        return key.Key;
    }
    
    switch (ReadKey())
    {
        case ConsoleKey.D:
            CopyText(GetDisplayVersion());
            Console.WriteLine("リリース名称用テキストをコピーしました。");
            break;
        case ConsoleKey.T:
            CopyText(GetTagVersion());
            Console.WriteLine("タグテキストをコピーしました。");
            break;
        case ConsoleKey.C:
            if (githubReleaseUrl != null)
            {
                CopyText(githubReleaseUrl);
                Console.WriteLine("公開済みリリースのURLをコピーしました。");
            }
            else
            {
                Console.WriteLine("まだリリースを公開していません！");
            }
            break;
        case ConsoleKey.F:
            TryOpenDirectory("AmongUsRelease");
            break;
        case ConsoleKey.R:
            OpenWebpage("https://github.com/Dolly1016/Nebula/releases/new");
            Console.WriteLine("GitHubのリリースページを開きます。");
            break;
        case ConsoleKey.U:
            Console.Write("リリースの説明文を入力してください。\n>");
            var dscr = Console.ReadLine() ?? "";
            if (dscr.Length > 0)
            {
                var release = CreateRelease(dscr.Replace("<br>","\r\n")+ "\r\n\r\nご支援よろしくお願いいたします。励みになります。\r\n[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/N4N31Y9TUW)");
                if (release != null)
                {
                    githubReleaseUrl = release.HtmlUrl;
                    CopyText(githubReleaseUrl);
                    Console.WriteLine("リリースのURLをクリップボードにコピーしました。");
                    var path = Environment.GetEnvironmentVariable("AmongUsRelease");
                    Console.WriteLine("dllファイルをアップロードしています...");
                    UploadAsset(release, "Nebula.dll", File.OpenRead(path + "\\Nebula.dll"));
                    Console.WriteLine("zipファイルをアップロードしています...");
                    EnzipAsset(path + "\\Nebula");
                    UploadAsset(release, "Nebula.zip", File.OpenRead(path + "\\Nebula.zip"));
                    Console.WriteLine("公開が完了しました。");
                }
            }
            else
            {
                Console.WriteLine("公開をキャンセルしました。");
            }
            break;
        case ConsoleKey.G:
            Console.WriteLine("\n\n[ゲームの実行] キーを入力して操作してください。\n数字(0-9, A-F): 同時立ち上げ数を16進数で指定して起動\nZ: 全ゲームを終了\nO: フォルダを開く\nV:バニラに切り替える\nSpace: もどる");
            var key = ReadKey();
            string envPath = "AmongUsMod";

            if(key == ConsoleKey.V)
            {
                envPath = "AmongUsVanilla";
                Console.WriteLine("\n\n起動するゲームをバニラに切り替えます。引き続き操作してください。");
                key = ReadKey();
            }

            switch (key)
            {
                case ConsoleKey.O:
                    TryOpenDirectory(envPath);
                    break;
                case ConsoleKey.Z:
                    Console.WriteLine("関連するゲームをすべて終了します。");
                    foreach (var p in AllProcess) if (!p.HasExited) p.Kill();
                    AllProcess.Clear();
                    break;
                case ConsoleKey.Spacebar:
                    break;
                default:
                    var path = PrepareGamePath(envPath);
                    // 同時立ち上げ数は16進数の1桁(0-9, A-F)。テンキーの数字も受け付ける
                    int num = key switch
                    {
                        >= ConsoleKey.D0 and <= ConsoleKey.D9 => key - ConsoleKey.D0,
                        >= ConsoleKey.NumPad0 and <= ConsoleKey.NumPad9 => key - ConsoleKey.NumPad0,
                        >= ConsoleKey.A and <= ConsoleKey.F => 10 + (key - ConsoleKey.A),
                        _ => -1
                    };
                    if (num >= 0)
                    {
                        Console.WriteLine(num + "重で起動を開始します。");
                        for (int i = 0; i < num; i++)
                        {
                            AllProcess.Add(Process.Start(path + "\\Among Us.exe"));
                            Console.WriteLine($"{i + 1}/{num}回目 起動済み");
                            if (i + 1 < num) Thread.Sleep(8000);
                        }

                        Console.WriteLine("ゲームの起動が完了しました。");
                    }
                    else
                    {
                        Console.WriteLine("ゲームの起動には数字キー(0-9, A-F)の入力が必要です。初めの画面に戻ります。");
                    }
                    break;
            }
            break;
        case ConsoleKey.Spacebar:
            Console.WriteLine("終了します。");
            exit = true;
            break;
    }
    
}

foreach (var p in AllProcess) if (!p.HasExited) p.Kill();

// 起動するゲームのフォルダを返す。
// boot.config に single-instance= の行があると同じパスのexeを多重起動できないので、その行を先に削除しておく。
string PrepareGamePath(string envPath)
{
    var path = Environment.GetEnvironmentVariable(envPath);
    RemoveSingleInstance(path + "\\Among Us.exe");
    return path!;
}

void RemoveSingleInstance(string exePath)
{
    // exeに対応するboot.configは "<exe名>_Data\boot.config" にある
    var configPath = Path.Combine(Path.GetDirectoryName(exePath) ?? "", Path.GetFileNameWithoutExtension(exePath) + "_Data", "boot.config");
    if (!File.Exists(configPath))
    {
        Console.WriteLine("boot.configが見つかりませんでした: " + configPath);
        return;
    }

    try
    {
        var text = File.ReadAllText(configPath);
        if (!text.Contains("single-instance=")) return;

        var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Split(newLine).Where(line => !line.Contains("single-instance="));
        File.WriteAllText(configPath, string.Join(newLine, lines));
        Console.WriteLine("boot.configからsingle-instanceの行を削除しました。");
    }
    catch (Exception ex)
    {
        Console.WriteLine("boot.configを書き換えられませんでした: " + ex.Message);
    }
}

Process? OpenWebpage(string url)
{
    ProcessStartInfo pi = new()
    {
        FileName = url,
        UseShellExecute = true,
    };

    return Process.Start(pi);
}

void TryOpenDirectory(string env)
{
    var releasePath = Environment.GetEnvironmentVariable(env);
    if (releasePath == null)
    {
        Console.WriteLine("フォルダが見つかりませんでした。");
    }
    else
    {
        System.Diagnostics.Process.Start("EXPLORER.EXE", releasePath);
        Console.WriteLine("フォルダを開きました。");
    }
}

void CopyText(params string[] text)
{
    foreach (var t in text) Console.WriteLine("Copied: " + t);

    System.Threading.Thread thread = new(() => {
        foreach (var t in text)
        {
            Clipboard.SetDataObject(t, true);
            Thread.Sleep(500);
        }
    });
    thread.SetApartmentState(System.Threading.ApartmentState.STA);
    thread.Start();
}

bool IsStableVersion()
{
    return NebulaPlugin.VisualVersion.StartsWith('v') && NebulaPlugin.VisualVersion.Length >= 2 && char.IsNumber(NebulaPlugin.VisualVersion[1]);
}

string FormatDisplayVersion()
{
    if(IsStableVersion())
    {
        return "ver " + NebulaPlugin.VisualVersion.Substring(1);
    }
    return NebulaPlugin.VisualVersion;
}

string GetDisplayVersion()
{
    return "Nebula on the Ship " + FormatDisplayVersion();
}

string GetTagVersion()
{
    string prefix = "c";
    if (IsStableVersion())
        prefix = "v";
    else if (NebulaPlugin.VisualVersion.StartsWith("Snapshot"))
        prefix = "s";

    return prefix + "," + NebulaPlugin.VisualVersion.Replace(" ","_") + "," + NebulaPlugin.PluginEpochStr + "," + NebulaPlugin.PluginBuildNumStr;
}

string GetGitHubToken()
{
    return Environment.GetEnvironmentVariable("AmongUsGitHubToken") ?? "";
}

Release? CreateRelease(string description)
{
    var task = githubClient.Repository.Release.Create("Dolly1016", "Nebula", new(GetTagVersion()) { Name = GetDisplayVersion(), Body = description, Draft = false });
    task.Wait();
    return task.Result;
}

void EnzipAsset(string directoryPath)
{
    string zipPath = directoryPath + ".zip";

    if (File.Exists(zipPath)) File.Delete(zipPath);
    while (File.Exists(zipPath)) Thread.Sleep(500);

    ZipFile.CreateFromDirectory(directoryPath, zipPath);
    return;
}

void UploadAsset(Release release, string fileName, Stream rawData)
{
    var task = githubClient.Repository.Release.UploadAsset(release, new(fileName, "application/zip", rawData, null));
    task.Wait();
    return;
}

class ReleaseResponse
{
    public string upload_url;
}