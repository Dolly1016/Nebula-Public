using Nebula.Behavior;
using Nebula.Modules.Logging;
using Nebula.Scripts;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;
using Virial;
using Virial.Assignable;
using Virial.Compat;
using Virial.Media;
using Virial.Runtime;
using static TMPro.SpriteAssetUtilities.TexturePacker_JsonArray;

namespace Nebula.Modules;

[NebulaPreprocess(PreprocessPhase.LoadAddons)]
public class NebulaAddon : VariableResourceAllocator, IDisposable, IResourceAllocator
{
    static private MD5 md5 = MD5.Create();

    public class MarketplaceAddonMeta
    {
        [JsonSerializableField]
        public int Id = -1;
        [JsonSerializableField]
        public long Release = 0;
        [JsonSerializableField]
        public int Hash = 0;

    }

    public class AddonMeta
    {
        [JsonSerializableField]
        public string? Id = null;
        [JsonSerializableField]
        public string Name = "Undefined";
        [JsonSerializableField]
        public string Author = "Unknown";
        [JsonSerializableField]
        public string Description = "";
        [JsonSerializableField]
        public string Version = "";
        [JsonSerializableField]
        public int Build = 0;
        [JsonSerializableField]
        public List<string> Dependency = [];

        [JsonSerializableField]
        public bool Hidden = false;

        [JsonSerializableField(true)]
        public string? AvailableFrom = null;
        [JsonSerializableField(true)]
        public string? AvailableUntil = null;
    }

    public class AddonOutOfPeriodException : Exception
    {
        public AddonOutOfPeriodException(string message) : base(message) { }
    }

    static private void CheckAvailablePeriod(AddonMeta meta, string id)
    {
        DateTimeOffset? Parse(string? text, string fieldName)
        {
            if (text == null) return null;
            if (DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var result)) return result;
            throw new Exception($"Invalid {fieldName} \"{text}\" in addon \"{id}\".");
        }

        var from = Parse(meta.AvailableFrom, nameof(AddonMeta.AvailableFrom));
        var until = Parse(meta.AvailableUntil, nameof(AddonMeta.AvailableUntil));
        var now = DateTimeOffset.Now;
        if (from.HasValue && now < from.Value) throw new AddonOutOfPeriodException($"Addon \"{id}\" is not loaded because it is available from {from.Value:o}.");
        if (until.HasValue && now >= until.Value) throw new AddonOutOfPeriodException($"Addon \"{id}\" is not loaded because it was available until {until.Value:o}.");
    }

    public class GitHubReleaseContent
    {
        public class GitHubReleaseAsset
        {
            [JsonSerializableField]
            public long id = 0;

            [JsonSerializableField]
            public string browser_download_url = "";

            [JsonSerializableField]
            public string name = "";
        }

        [JsonSerializableField]
        public List<GitHubReleaseAsset>? assets = null!;
    }


    static private Dictionary<string, NebulaAddon> allAddons = [];
    static private List<NebulaAddon> allOrderedAddons = [];
    static public IEnumerable<NebulaAddon> AllAddons => allOrderedAddons;
    static public NebulaAddon? GetAddon(string id)
    {
        if (allAddons.TryGetValue(id, out var addon)) return addon;
        return null;
    }

    static private string AddonsDirectoryPath => PathHelpers.GameRootPath + Path.DirectorySeparatorChar + "Addons";

#if PC && !FIXED_VERSION
    private class SkipAddonsStructure
    {
        [JsonSerializableField]
        public List<int> SkipAddons = [];
    }

    static private string SkipAddonsPath => AddonsDirectoryPath + Path.DirectorySeparatorChar + "SkipAddons.json";

    static private HashSet<int> LoadSkippedEntries()
    {
        try
        {
            if (!File.Exists(SkipAddonsPath)) return [];
            return JsonStructure.Deserialize<SkipAddonsStructure>(File.ReadAllText(SkipAddonsPath))?.SkipAddons?.ToHashSet() ?? [];
        }
        catch (Exception e)
        {
            NebulaLogger.Instance.Error("Failed to load SkipAddons.json.\n" + e.ToString());
            return [];
        }
    }

    static internal bool IsSkippedEntry(int entryId) => LoadSkippedEntries().Contains(entryId);

    static internal void SetSkippedEntry(int entryId, bool skip)
    {
        var entries = LoadSkippedEntries();
        if (!(skip ? entries.Add(entryId) : entries.Remove(entryId))) return;

        try
        {
            Directory.CreateDirectory(AddonsDirectoryPath);
            DataSaver.WriteAllTextSafely(SkipAddonsPath, JsonStructure.Serialize(new SkipAddonsStructure() { SkipAddons = entries.OrderBy(id => id).ToList() }));
        }
        catch (Exception e)
        {
            NebulaLogger.Instance.Error("Failed to save SkipAddons.json.\n" + e.ToString());
        }
    }
#endif

    static private IEnumerable<string> ExternalAddons()
    {
        foreach (var file in Directory.GetFiles(AddonsDirectoryPath))
        {
            var ext = Path.GetExtension(file);
            if (ext == null) continue;
            if (!ext.Equals(".zip") && !ext.Equals(".addon")) continue;
            yield return file;
        }
    }

    static private string EvacuatedAddonsDirectoryPath => Path.Combine(AddonsDirectoryPath, "Evacuated");
    private const string MarketplaceMetaName = ".marketplace";
    private const string IncompleteFileExtension = ".download";

    static private int ComputeHandshakeHash(byte[] data) => System.BitConverter.ToString(md5.ComputeHash(data)).ComputeConstantHash();

    static private void SaveMarketplaceAddon(string path, byte[] rawData, int entryId, long release)
    {
        string incompletePath = path + IncompleteFileExtension;
        File.WriteAllBytes(incompletePath, rawData);

        using (var zip = ZipFile.Open(incompletePath, ZipArchiveMode.Update))
        {
            //配布されたzipに含まれている場合がある
            foreach (var oldEntry in zip.Entries.Where(e => e.FullName == MarketplaceMetaName).ToArray()) oldEntry.Delete();

            using var writer = new StreamWriter(zip.CreateEntry(MarketplaceMetaName).Open());
            writer.Write(JsonStructure.Serialize(new MarketplaceAddonMeta() { Id = entryId, Release = release, Hash = ComputeHandshakeHash(rawData) }));
        }

        File.Move(incompletePath, path, true);
    }

    static private void BringEvacuatedAddons()
    {
        if (!Directory.Exists(EvacuatedAddonsDirectoryPath)) return;

        foreach (var file in Directory.GetFiles(EvacuatedAddonsDirectoryPath))
        {
            try
            {
                if (file.EndsWith(IncompleteFileExtension))
                    File.Delete(file);
                else
                    File.Move(file, Path.Combine(AddonsDirectoryPath, Path.GetFileName(file)), true);
            }
            catch (Exception e)
            {
                NebulaLogger.Instance.Error("Failed to bring the evacuated addon \"" + Path.GetFileName(file) + "\".\n" + e.ToString());
            }
        }
    }

    public int MarketplaceEntryId { get; private set; } = -1;
    private string fileName = "";
    private LocalMarketplaceItem? MarketplaceItem => MarketplaceEntryId == -1 ? null : MarketplaceData.Data?.OwningAddons.Find(a => a.EntryId == MarketplaceEntryId);
    internal bool CanFetchLatest => NebulaPlugin.AllowHttpCommunication && MarketplaceItem != null;

    internal IEnumerator CoFetchLatest(Action<int?> onFinished)
    {
        byte[]? rawData = null;
        if (CanFetchLatest)
        {
            string assetName = Regex.Replace(fileName, @"\A\[M\d+\]", "");
            yield return NebulaWebRequest.CoGetRaw(MarketplaceItem!.ToLatestAddonUrl(assetName), true, d => rawData = d);
        }

        int? hash = null;
        if (rawData != null)
        {
            try
            {
                int latestHash = ComputeHandshakeHash(rawData);
                if (latestHash != HandshakeHash)
                {
                    Directory.CreateDirectory(EvacuatedAddonsDirectoryPath);
                    //APIを使わないのでReleaseは不明
                    SaveMarketplaceAddon(Path.Combine(EvacuatedAddonsDirectoryPath, fileName), rawData, MarketplaceEntryId, 0);
                }
                hash = latestHash;
            }
            catch (Exception e)
            {
                NebulaLogger.Instance.Error("Failed to save the latest addon \"" + fileName + "\".\n" + e.ToString());
            }
        }
        onFinished.Invoke(hash);
    }

    //GitHub APIの利用制限を受けない
    private static IEnumerator CoFindAssetFromReleasePage(LocalMarketplaceItem item, Action<GitHubReleaseContent.GitHubReleaseAsset> onFound)
    {
        string? assetsPath = null;
        yield return NebulaWebRequest.CoGet(item.ToLatestReleasePageUrl, true, html =>
        {
            var match = Regex.Match(html, @"/[^""/]+/[^""/]+/releases/expanded_assets/[^""?]+");
            if (match.Success) assetsPath = WebUtility.HtmlDecode(match.Value);
        });
        if (assetsPath == null) yield break;

        yield return NebulaWebRequest.CoGet(Helpers.ConvertUrl("https://github.com" + assetsPath), true, html =>
        {
            var match = Regex.Match(html, @"href=""(/[^""]+/releases/download/[^""]+/([^""/]+\.(?:zip|addon)))""");
            if (match.Success) onFound.Invoke(new()
            {
                name = Uri.UnescapeDataString(WebUtility.HtmlDecode(match.Groups[2].Value)),
                browser_download_url = Helpers.ConvertUrl("https://github.com" + WebUtility.HtmlDecode(match.Groups[1].Value))
            });
        });
    }

    private static IEnumerator FetchAndDownloadAddon(LocalMarketplaceItem item, long? lastId, string? oldPath = null, Action? onDownload = null)
    {
        if (!NebulaPlugin.AllowHttpCommunication) yield break;


        GitHubReleaseContent assets = null!;
        yield return NebulaWebRequest.CoGet(item.ToAddonUrl, true, json =>
        {
            assets = JsonStructure.Deserialize<GitHubReleaseContent>(json);
        }, null, request => request.SetRequestHeader("User-Agent", "Nebula Updater"));
        
        var addonAsset = assets?.assets?.FirstOrDefault(a => a.name.EndsWith(".zip") || a.name.EndsWith(".addon"));
        if (addonAsset == null && !lastId.HasValue) yield return CoFindAssetFromReleasePage(item, a => addonAsset = a);
        if (addonAsset == null)
        {
            NebulaLogger.Instance.Error("Failed to find the latest release of addon \"" + item.Title + "\".");
            yield break;
        }

        if(!lastId.HasValue || lastId.Value != addonAsset.id)
        {
            onDownload?.Invoke();
            byte[] rawData = null!;
            yield return NebulaWebRequest.CoGetRaw(addonAsset.browser_download_url, true, d =>
            {
                rawData = d;
            }, null, request => request.SetRequestHeader("User-Agent", "Nebula Updater")); 

            if (rawData == null)
            {
                NebulaLogger.Instance.Error("Failed to download addon \"" + item.Title + "\".");
                yield break;
            }

            try
            {
                string path = Path.Combine(AddonsDirectoryPath, "[M" + item.EntryId + "]" + addonAsset.name);
                SaveMarketplaceAddon(path, rawData, item.EntryId, addonAsset.id);

                //同じアドオンが別名で残ると読み込みに失敗する
                if (oldPath != null && !Path.GetFileName(oldPath).Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) File.Delete(oldPath);
            }
            catch (Exception ex)
            {
                NebulaLogger.Instance.Error(ex.GetType().Name + ex.Message + ex.StackTrace);
            }
        }
    }

    static public IEnumerator Preprocess(NebulaPreprocessor preprocessor)
    {

        string addonsPath = AddonsDirectoryPath;
        Directory.CreateDirectory(addonsPath);
        BringEvacuatedAddons();

        yield return preprocessor.SetLoadingText("Fetching Addons");

        //ローカルなアドオンを更新
        foreach (var dir in Directory.GetDirectories(addonsPath, "*"))
        {
            string id = Path.GetFileName(dir);
            string filePath = dir + Path.DirectorySeparatorChar + id + ".zip";

            if (File.Exists(filePath)) File.Move(filePath, addonsPath + Path.DirectorySeparatorChar + id + ".zip", true);
        }

#if ANDROID
        const float SkipHoldTime = 3f;
        float holdStart = Time.realtimeSinceStartup;
        float held = 0f;
        while (held < SkipHoldTime && Input.GetMouseButton(0))
        {
            Patches.LoadPatch.LoadingText = "Fetching Addons\nKeep touching the screen for " + Mathn.CeilToInt(SkipHoldTime - held) + "s to skip loading addons";
            yield return null;
            held = Time.realtimeSinceStartup - holdStart;
        }
        bool skipLoadExternalAddons = held >= SkipHoldTime && Input.GetMouseButton(0);
        if (!skipLoadExternalAddons) yield return preprocessor.SetLoadingText("Fetching Addons");
#else
        bool skipLoadExternalAddons = Input.GetKey(KeyCode.LeftShift) && Input.GetKey(KeyCode.S);
#endif

#if PC && !FIXED_VERSION
        var skippedEntries = LoadSkippedEntries();
#endif

        if (!skipLoadExternalAddons)
        {
            List<int> existingEntry = [];
            var removingEntries = MarketplaceData.Data!.RemovingAddons;
            List<int> failedToRemove = [];
            foreach (var path in ExternalAddons())
            {
                using var zip = ZipFile.OpenRead(path);
                var entry = zip.GetEntry(".marketplace");
                if (entry == null) continue;

                using var stream = entry.Open();
                var meta = JsonStructure.Deserialize<MarketplaceAddonMeta>(stream)!;
                zip.Dispose();

                if (meta == null) continue;

                if (removingEntries.Contains(meta.Id))
                {
                    try
                    {
                        File.Delete(path);
                        NebulaLogger.Instance.Message("Deleted deactivated addon \"" + Path.GetFileName(path) + "\".");
                    }
                    catch (Exception e)
                    {
                        failedToRemove.Add(meta.Id);
                        NebulaLogger.Instance.Error("Failed to delete deactivated addon \"" + Path.GetFileName(path) + "\".\n" + e.ToString());
                    }
                    continue;
                }

                var marketplaceData = MarketplaceData.Data.OwningAddons.Find(a => a.EntryId == meta.Id);

                if (marketplaceData == null)
                {
                    NebulaLogger.Instance.Message("Addon \"" + Path.GetFileName(path) + "\" is not activated in the marketplace. It is treated as a manually installed addon.");
                }
#if PC && !FIXED_VERSION
                else if (skippedEntries.Contains(meta.Id)) { }
#endif
                else if (marketplaceData.AutoUpdate)
                {
                    //自動アップデートが必要な場合
                    yield return FetchAndDownloadAddon(marketplaceData, meta.Release, path, preprocessor.SetLoadingText("Update Addon - " + marketplaceData.Title).Do);
                }

                existingEntry.Add(meta.Id);
            }

            if (removingEntries.Count > 0)
            {
                MarketplaceData.Data.RemovingAddons = failedToRemove.Distinct().ToList();
                MarketplaceData.Save();
            }

            foreach (var addon in MarketplaceData.Data.OwningAddons.Where(a => !existingEntry.Contains(a.EntryId)))
            {
#if PC && !FIXED_VERSION
                if (skippedEntries.Contains(addon.EntryId)) continue;
#endif
                yield return FetchAndDownloadAddon(addon, null, null, preprocessor.SetLoadingText("Download Addon - " + addon.Title).Do);
            }
        }

        yield return preprocessor.SetLoadingText("Loading Built-in Addons");

        //組込アドオンの読み込み
        Assembly assembly = Assembly.GetExecutingAssembly();
        string prefix = "Nebula.Resources.Addons.";
        foreach (var file in assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix) && name.EndsWith(".zip")))
        {
            ZipArchive? zip = null;
            try
            {
                var stream = assembly.GetManifestResourceStream(file);
                if (stream == null) continue;
                zip = new ZipArchive(stream, ZipArchiveMode.Read);

                var addon = new NebulaAddon(zip, file.Substring(prefix.Length)) { IsBuiltIn = true };
                allAddons.Add(addon.Id, addon);

                using var md5Stream = assembly.GetManifestResourceStream(file)!;
                addon.HandshakeHash = System.BitConverter.ToString(md5.ComputeHash(md5Stream)).ComputeConstantHash();
            }
            catch (AddonOutOfPeriodException e)
            {
                zip?.Dispose();
                NebulaLogger.Instance.Message(e.Message);
            }
            catch
            {
                zip?.Dispose();
            }
        }

        yield return preprocessor.SetLoadingText("Loading Addons");

        if (!skipLoadExternalAddons)
        {
            //外部アドオンの読み込み
            foreach (var file in Directory.GetFiles(addonsPath))
            {
                var ext = Path.GetExtension(file);
                if (ext == null) continue;
                if (!ext.Equals(".zip") && !ext.Equals(".addon")) continue;

                var zip = ZipFile.OpenRead(file);

                try
                {
                    var marketplaceMeta = zip.GetEntry(".marketplace");
#if PC && !FIXED_VERSION
                    if (marketplaceMeta != null && skippedEntries.Count > 0)
                    {
                        using var skipStream = marketplaceMeta.Open();
                        if (JsonStructure.Deserialize<MarketplaceAddonMeta>(skipStream) is { } skipMeta && skippedEntries.Contains(skipMeta.Id))
                        {
                            zip.Dispose();
                            NebulaLogger.Instance.Message("Skipped addon \"" + Path.GetFileName(file) + "\".");
                            continue;
                        }
                    }
#endif

                    var addon = new NebulaAddon(zip, file);
                    allAddons.Add(addon.Id, addon);

                    if (marketplaceMeta == null)
                        addon.HandshakeHash = System.BitConverter.ToString(md5.ComputeHash(File.OpenRead(file))).ComputeConstantHash();
                    else
                    {
                        using var mmStream = marketplaceMeta.Open();
                        var mMeta = JsonStructure.Deserialize<MarketplaceAddonMeta>(mmStream);
                        addon.HandshakeHash = mMeta?.Hash ?? 0;
                        addon.MarketplaceEntryId = mMeta?.Id ?? -1;
                        addon.fileName = Path.GetFileName(file);
                    }
                }
                catch (AddonOutOfPeriodException e)
                {
                    //期間外のアドオンは一覧に加えない
                    zip.Dispose();
                    NebulaLogger.Instance.Message(e.Message);
                }
                catch (Exception e)
                {
                    zip.Dispose();
                    NebulaLogger.Instance.Error("Failed to load addon \"" + Path.GetFileName(file) + "\".\n " + e.ToString().Replace("\n", "\n  "));
                }
            }
        }

        allOrderedAddons = [];

        List<NebulaAddon> leftAddons = new(allAddons.Values);
        void ResolveOrder(NebulaAddon a)
        {
            leftAddons.Remove(a);
            leftAddons.Do(l => l.UnsolvedDependency.Remove(a.Id));
            allOrderedAddons.Add(a);
        }

        //組み込みアドオン
        leftAddons.Where(a => a.IsBuiltIn).ToArray().Do(ResolveOrder);

        //依存関係が解決したアドオンから順に追加する
        int left = leftAddons.Count;
        while (left > 0)
        {
            leftAddons.Where(a => a.UnsolvedDependency.Count == 0).ToArray().Do(ResolveOrder);
            if (leftAddons.Count == left) break;
            left = leftAddons.Count;
        }

        //未解決のアドオン
        foreach (var l in leftAddons)
        {
            NebulaLogger.Instance.Error("Could not resolve dependencies. Excluded addon: \"" + l.AddonName + " (" + l.Id + ")\"");
        }

        AllAddons.Do(a => a.Dependency = a.IdDependencyCache.Select(id => GetAddon(id)).ToArray()!);
    }

    private const string MetaFileName = "addon.meta";
    private NebulaAddon(ZipArchive zip, string path)
    {
        bool foundMetaFile = false;
        foreach (var entry in zip.Entries)
        {
            if (entry.Name != MetaFileName) continue;

            using var metaFile = entry.Open();

            AddonMeta? meta = (AddonMeta?)JsonStructure.Deserialize(metaFile, typeof(AddonMeta));
            if (meta == null) throw new Exception();

            Id = meta.Id ?? Path.GetFileNameWithoutExtension(path);
            
            //期間チェック
            CheckAvailablePeriod(meta, Id);

            AddonName = meta.Name;
            Author = meta.Author;
            Build = Mathn.Max(0, meta.Build);
            Description = meta.Description;
            Version = meta.Version;
            IdDependencyCache = meta.Dependency.ToArray();
            UnsolvedDependency = new(meta.Dependency);
            IsHidden = meta.Hidden;

            InZipPath = entry.FullName.Substring(0, entry.FullName.Length - MetaFileName.Length);

            NebulaResourceManager.RegisterNamespace(Id ,this);

            foundMetaFile = true;
            break;
        }
        if (!foundMetaFile) throw new Exception();
        
        using var iconEntry = zip.GetEntry(InZipPath + "icon.png")?.Open();
        if (iconEntry != null)
        {
            var texture = GraphicsHelper.LoadTextureFromStream(iconEntry);
            texture.MarkDontUnload();

            Icon = texture.ToSprite(Mathn.Max(texture.width, texture.height));
            Icon.MarkDontUnload();
        }

        Archive = zip;
    }

    public Stream? OpenStream(string path)
    {
        return Archive.GetEntry(InZipPath + path.Replace('\\', '/'))?.Open();
    }

    public IEnumerable<Stream> FindStreams(string startsWith, Func<string, bool>? filter = null)
    {
        foreach(var entry in Archive.Entries)
        {
            if (entry.FullName.StartsWith(InZipPath + startsWith) && (filter?.Invoke(entry.FullName) ?? true))
            {
                using var stream = entry.Open();
                yield return stream;
            }
        }
    }

    public void Dispose()
    {
        Archive.Dispose();
    }

    public Stream? OpenRead(string innerAddress)
    {
        innerAddress = (InZipPath + innerAddress).Replace('/', '.').ToLower();

        foreach (var entry in Archive.Entries)
        {
            if (entry.FullName.Replace('/', '.').ToLower() == innerAddress)
            {
                return entry.Open();
            }
        }
        return null;
    }

    public string Id { get; private set; } = "";
    public string InZipPath { get; private set; } = "";
    public string Author { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string Version { get; private set; } = "";
    public int Build { get; private set; } = 0;
    public string AddonName { get; private set; } = "";
    public bool IsBuiltIn { get; private set; } = false;
    public string[] IdDependencyCache { get; private set; } = [];
    public NebulaAddon[] Dependency { get; private set; } = [];
    public HashSet<string> UnsolvedDependency { get; private set; } = [];
    public bool IsHidden { get; private set; } = false;
    public Sprite? Icon { get; private set; } = null;
    public ZipArchive Archive { get; private set; }

    //互換性チェックが必要なアドオン
    public bool NeedHandshake { get; set; } = false;

    public int HandshakeHash { get; private set; } = 0;

    public void MarkAsNeedingHandshake() { NeedHandshake = true; }

    static public int AddonHandshakeHash
    {
        get
        {
            int val = 0;
            foreach(var addon in allOrderedAddons)
            {
                if(addon.NeedHandshake) val ^= addon.HandshakeHash;
            }
            return val;
        }
    }

    INebulaResource? IResourceAllocator.GetResource(IReadOnlyArray<string> namespaceArray, string name)
    {
        var baseResult = base.GetResource(namespaceArray, name);
        if (baseResult != null) return baseResult;

        if (namespaceArray.Count > 0) return null;
        if (name.Length == 0) return null;

        return new StreamResource(() => OpenRead("Resources." + name));
    }
}

public static class AddonExtensions
{
    static public void MarkAsRequiredHandshake(this object obj) => obj.GetType().MarkAsRequiredHandshake();
    static public void MarkAsRequiredHandshake(this Type type)
    {
        var assembly = type.Assembly;
        var addon = AddonScriptManager.ScriptAssemblies.FirstOrDefault(addon => assembly == addon.Assembly);
        if (addon != null)
        {
            addon.Addon.MarkAsNeedingHandshake();
        }
    }
}