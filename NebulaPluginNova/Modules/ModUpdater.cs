using Nebula.Modules.Logging;
using System.Net;
using System.Reflection;

namespace Nebula.Modules;

#if PC && !FIXED_VERSION
public class ModUpdater
{
    class ReleaseContent
    {
        [JsonSerializableField]
        public string? tag_name = null!;
        [JsonSerializableField]
        public string? body = null!;
    }

    public class ReleasedInfo
    {
        public enum ReleaseCategory
        {
            Major,
            Snapshot,
            PreRelease,
            Custom,
            Unknown
        }
        
        public static Color[] CategoryColors = {
            new Color(176f / 255f, 204f / 255f, 251f / 255f),
            new Color(247f / 255f, 255f / 255f, 29f / 255f),
            new Color(217f / 255f, 179f / 255f, 237f / 255f),
            new Color(180f / 255f, 159f / 255f, 107f / 255f),
            new Color(141f / 255f, 141f / 255f, 141f / 255f)
        };

        public static string[] CategoryTranslationKeys = {
            "version.category.major",
            "version.category.snapshot",
            "version.category.preRelease",
            "version.category.custom",
            "version.category.unknown"
        };
        
        public ReleaseCategory Category;
        public int BuildNum;
        public int Epoch;
        public string? Version;
        public string RawTag => rawTag;
        private string rawTag;
        public string? Body => body;
        private string? body;

        public ReleasedInfo(string tag, string? body)
        {
            rawTag = tag;
            this.body = body;

            string[] strings = tag.Split(",");
            if (strings.Length != 4) return;

            switch (strings[0])
            {
                case "v":
                    Category = ReleaseCategory.Major;
                    break;
                case "s":
                    Category = ReleaseCategory.Snapshot;
                    break;
                case "p":
                    Category = ReleaseCategory.PreRelease;
                    break;
                case "c":
                    Category = ReleaseCategory.Custom;
                    break;
                default:
                    Category = ReleaseCategory.Unknown;
                    break;
            }

            Version = strings[1];
            if (int.TryParse(strings[2], out int epoch))
                Epoch = epoch;
            else
                Epoch = -1;

            if (int.TryParse(strings[3], out int build))
                BuildNum = build;
            else
                BuildNum = -1;
        }

        static private string? lastInstalledTag = null;

        private async Task<bool> UpdateAsync()
        {
            string url = Helpers.ConvertUrl($"https://github.com/Dolly1016/Nebula/releases/download/{rawTag}/Nebula.dll");
            var response = await NebulaPlugin.HttpClient.GetAsync(url);
            if (response.StatusCode != HttpStatusCode.OK) return false;
            var dllStream = await response.Content.ReadAsStreamAsync();

            try
            {
                string path = System.Uri.UnescapeDataString(new System.UriBuilder(Assembly.GetExecutingAssembly().Location!).Path);
                File.Move(path, path + ".old", true);
                using var fileStream = File.Create(path);
                dllStream.CopyTo(fileStream);
                fileStream.Flush();
                return true;
            }catch(Exception ex)
            {
                NebulaLogger.Instance.Error(ex.GetType().Name + ex.Message + ex.StackTrace);
                return false;
            }
        }

        public IEnumerator CoUpdateAndShowDialog(Transform? parent = null)
        {
            bool succeeded = lastInstalledTag == rawTag;
            if (!succeeded)
            {
                var preWindow = MetaScreen.GenerateWindow(new Vector2(3f, 1.2f), parent, new Vector3(0, 0, 0), true, true);
                preWindow.SetWidget(new MetaWidgetOld.Text(new(TextAttributeOld.NormalAttr) { Size = new(3f, 1.2f) }) { TranslationKey = "ui.update.waitFinishing" });
                var task = UpdateAsync();
                yield return task.WaitAsCoroutine();
                succeeded = task.IsCompletedSuccessfully && task.Result;
                if (preWindow) preWindow.CloseScreen();
            }

            if (succeeded)
            {
                lastInstalledTag = rawTag;
                NebulaPlugin.GetLoaderConfig<bool>(nameof(NebulaLoader.NebulaLoader.AutoUpdate))?.Value = false;
                NebulaPlugin.GetLoaderConfig<bool>(nameof(NebulaLoader.NebulaLoader.UseSnapshot))?.Value = false;
            }

            var postWindow = MetaScreen.GenerateWindow(new Vector2(3f, 1.2f), parent, new Vector3(0, 0, 0), true, true);
            postWindow.SetWidget(new MetaWidgetOld.Text(new(TextAttributeOld.NormalAttr) { Size = new(3f, 1.2f) }) { TranslationKey = succeeded ? "ui.update.finishUpdate" : "ui.update.failed" });
        }
    }

    static string GetTagsUrl(int page) => Helpers.ConvertUrl("https://api.github.com/repos/Dolly1016/Nebula/releases?per_page=30&page=" + (page));

    private static int nextPage = 1;
    private static async Task FetchAsync()
    {
        List<ReleasedInfo> releases = new List<ReleasedInfo>(cache ?? []);

        var response = await NebulaPlugin.HttpClient.GetAsync(GetTagsUrl(nextPage));
        if (response.StatusCode == HttpStatusCode.OK)
        {
            string json = await response.Content.ReadAsStringAsync();

            int lastReleases = releases.Count;

            var tags = JsonStructure.Deserialize<List<ReleaseContent>>(json);
            if (tags != null) foreach (var tag in tags) if (tag.tag_name != null) releases.Add(new(tag.tag_name, tag.body?.Replace("\\n", "\n").Replace("\\r", "")));
            NebulaLogger.Instance.Message(releases.Count.ToString() + " releases have got from GitHub.");

            if (releases.Count == lastReleases) MaybeNoMorePages = true;

            nextPage++; //次のフェッチでは次のページを取得する。
        }
        else
        {
            MaybeNoMorePages = true;
        }


        releases.Sort((v1, v2) => v1.Epoch != v2.Epoch ? v2.Epoch - v1.Epoch : v2.BuildNum - v1.BuildNum);

        cache = releases;
    }

    static private List<ReleasedInfo>? cache = null;
    static internal List<ReleasedInfo>? Cache => cache;
    static internal bool MaybeNoMorePages { get; private set; } = false;
    public static IEnumerator CoFetchVersionTags(Action<List<ReleasedInfo>> postAction)
    {
        yield return FetchAsync().WaitAsCoroutine();
        postAction.Invoke(cache!);
        yield break;
    }
}
#endif