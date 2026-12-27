using AmongUs.Data;
using Il2CppInterop.Runtime.Injection;
using Il2CppSystem.Text.RegularExpressions;
using Innersloth.Assets;
using Nebula.Behavior;
using Nebula.Utilities;
using PowerTools;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using Virial;
using Virial.Events.Player;
using Virial.Game;
using Virial.Media;
using Virial.Runtime;
using Virial.Utilities;
using static Nebula.Modules.ClientOption;
using static PlayerMaterial;

namespace Nebula.Modules.Cosmetics;

public class CostumePermissionHolder
{
    [JsonSerializableField(true)]
    public bool IsLocalizable = true;

    virtual public bool CanLocalize => IsLocalizable;
}
public class CustomItemGrouped : CostumePermissionHolder
{
    public CustomItemBundle MyBundle = null!;
    public LocalMarketplaceItem? RelatedMarketplaceItem => MyBundle?.RelatedMarketplaceItem;

    public override bool CanLocalize => base.CanLocalize && MyBundle.CanLocalize;
}

public class CostumeAction
{
    static CostumeAction() => JsonStructure.Register<CostumeAction>(text => new CostumeAction(text));
    public CostumeAction(string costume)
    {
        var ary = costume.Split("_", 2);
        Author = ary.Get(0, "");
        Name = ary.Get(1, "");
    }
    public CostumeAction(string author, string name)
    {
        Author = author;
        Name = name;
    }
    public CostumeAction() { }

    [JsonSerializableField]
    public string Name = "Undefined";
    [JsonSerializableField]
    public string Author = "Undefined";
    public string Costume => Author + "_" + Name;
    [JsonSerializableField(true)]
    public string? Condition = null;
}

public abstract class CustomCosmicItem : CustomItemGrouped
{
    [JsonSerializableField]
    public string Name = "Undefined";
    [JsonSerializableField]
    public string Author = "Unknown";
    [JsonSerializableField]
    public string Package = "None";
    [JsonSerializableField(true)]
    public string? TranslationKey = null;

    [JsonSerializableField(true)]
    public List<string>? Tags = null;

    [JsonSerializableField(true)]
    public bool? IsHidden = null;

    [JsonSerializableField(true)]
    public CostumeAction? OnButton = null;
    [JsonSerializableField(true)]
    public CostumeAction? SabotageAlternative = null;
    [JsonSerializableField(true)]
    public CostumeAction? CommSabAlternative = null;
    [JsonSerializableField(true)]
    public CostumeAction? GhostAlternative = null;
    [JsonSerializableField(true)]
    public CostumeAction? LongNeckAlternative = null;
    [JsonSerializableField(true)]
    public CostumeAction? SeekerAlternative = null;

    [JsonSerializableField(true)]
    public bool IsUnlockable = false;

    public virtual bool ShowOnWardrobe => !(IsHidden ?? false);

    public string Id => Author + "_" + Name;
    abstract public string ProductId { get; }

    public string UnescapedName => Regex.Unescape(Name).Replace('_', ' ');
    public string UnescapedAuthor => Regex.Unescape(Author).Replace('_', ' ');
    public static string GetEscapedString(string text) => Regex.Escape(text.Replace(' ', '_'));

    public virtual string Category { get => "Undefined"; }
    public bool IsValid { get; private set; } = true;
    public bool IsActive { get; private set; } = false;


    public IEnumerable<CosmicImage> AllImage()
    {

        foreach (var f in GetType().GetFields())
        {
            if (!f.FieldType.Equals(typeof(CosmicImage))) continue;
            var image = (CosmicImage?)f.GetValue(this);
            if (image != null)
            {
                image.MyImageTag = f.Name;
                yield return image;
            }
        }
    }

    public string SubholderPath => Author.ToByteString() + "/" + Name.ToByteString();

    //このアイテムの画像が置かれているディスク上のディレクトリ。zip内のものはnullです。
    public string? RelatedRawLocalPath => MyBundle?.GetRawLocalAddress(Category, SubholderPath, "");

    private bool? hasAnimationCache = null;
    public bool HasAnimation
    {
        get
        {
            hasAnimationCache ??= AllImage().Any(image => image.GetLength() > 1);
            return hasAnimationCache!.Value;
        }
    }

    public IEnumerator CoPreactivate()
    {
        string holder = SubholderPath;

        IEnumerator CheckAndDownload(string? hash, string address)
        {
            var stream = MyBundle.OpenStream(Category + "/" + holder + "/" + address);
            string? existingHash = null;
            if (stream != null)
            {
                existingHash = CosmicImage.ComputeImageHash(stream);
                stream.Close();
            }
            if (MyBundle.RelatedRemoteAddress != null && (existingHash == null || !(hash?.Equals(existingHash) ?? true)))
            {
                //更新を要する場合
                yield return MyBundle.DownloadAsset(Category, holder, address);
            }
        }

        foreach (var image in AllImage())
        {
            if (image.Address != null)
            {
                if (image.Address.Length == 0) image.Address = null!;
                else yield return CheckAndDownload(image.Hash, image.Address);
            }
            if (image.ExAddress != null)
            {
                if (image.ExAddress.Length == 0) image.Address = null!;
                else yield return CheckAndDownload(image.ExHash, image.ExAddress);
            }
            if (image.MaskAddress != null)
            {
                if (image.MaskAddress.Length == 0) image.Address = null!;
                else yield return CheckAndDownload(image.MaskHash, image.MaskAddress);
            }

            image.MyItem = this;
        }
    }

    public virtual IEnumerator Activate(bool addToMoreCosmic = true)
    {
        string holder = SubholderPath;

        /*
        (UnloadTextureLoader.AsyncLoader loader, Action<Exception> exHandler) GetLoader(string? address) => 
            address == null ? (null!, _ => { }) :
            (MyBundle.GetTextureLoader(Category, SubholderPath, address), (ex) =>
            {
                string? message = null;
                if (ex is DirectoryNotFoundException)
                    message = "Missed Directory (" + ex.ToString() + ")";
                if (ex is FileNotFoundException)
                    message = "Missed File (" + ex.ToString() + ")";
                NebulaPlugin.Log.Print(NebulaLog.LogLevel.Warning, NebulaLog.LogCategory.MoreCosmic, "Failed to load images. ( \"" + address + "\" in \"" + Name + "\" )\nReason: " + (message ?? "Others (" + ex.ToString() + ")"));
            }
        );
        */

        ITextureLoader GetLoader(string? address) => address == null ? null! : MyBundle.GetTextureLoader(Category, SubholderPath, address);

        AllImage().Do(image =>
        {
            var loader = GetLoader(image.Address);
            var exLoader = GetLoader(image.ExAddress);
            var maskLoader = GetLoader(image.MaskAddress);

            try
            {
                if (!image.SetTextureLoader(loader, exLoader, maskLoader))
                {
                    IsValid = false;
                }
            }
            catch (Exception ex)
            {
                MoreCosmic.LogCaughtException("CosmicImage.SetTextureLoader", ex);
                IsValid = false;
            }
        });

        yield break;
    }

    abstract public Sprite? PreviewSprite { get; }
    virtual public Sprite? PreviewAdditionalSprite { get => null; }
    virtual public bool PreviewAdditionalInFront { get => false; }

    abstract public IEnumerator LoadForGame(Action? onLoad);
    abstract public IEnumerator LoadForPreview(Action? onLoad);
    abstract public void UnloadForGame(Action? onUnload);
    abstract public void UnloadForPreview(Action? onUnload);

    [JSFieldAmbiguous]
    public int FPS = 1;
    public float GetFPS(int index, CosmicImage? image)
    {
        if (image?.FPSCurve != null) return image.FPSCurve.Get(index, FPS);
        return FPS;
    }
}

public abstract class CustomCosmicGenericItem<Impl, VanillaData> : CustomCosmicItem where Impl : CustomCosmicGenericItem<Impl, VanillaData> where VanillaData : CosmeticData
{
    [JsonSerializableField(true)]
    public string? MainItem = null;
    public CustomCosmicItem? MainCosmicItem = null;

    public override bool ShowOnWardrobe => base.ShowOnWardrobe && MainItem == null;

    private List<Impl> subItems = [];
    public IReadOnlyList<Impl> SubItems => subItems;

    abstract public VanillaData VanillaItem { get; }

    internal void AddSubItem(Impl subItem) => subItems.Add(subItem);
}

public class CosmicImage
{
    public CustomCosmicItem? MyItem { get; set; } = null;
    public string MyImageTag { get; set; } = "Undefined";

    public bool CanLocalize => MyItem?.CanLocalize ?? true;
    private Versioning.Timestamp localizeCheckVersion = Language.LanguageVersion.GetTimestamp();

    [JsonSerializableField(true)]
    public string? Hash = null;
    [JsonSerializableField]
    public string Address = "";

    [JsonSerializableField(true)]
    public string? ExHash = null;
    [JsonSerializableField(true)]
    public string? ExAddress = null;
    [JsonSerializableField]
    public bool ExIsFront = false;

    [JsonSerializableField(true)]
    public string? MaskHash = null;
    [JsonSerializableField(true)]
    public string? MaskAddress = null;

    [JsonSerializableField(true)]
    public int? Length = null;

    [JsonSerializableField(true)]
    public int? X = null;
    [JsonSerializableField(true)]
    public int? Y = null;

    [JsonSerializableField(true)]
    public List<float>? FPSCurve = null;

    [JsonSerializableField(true)]
    public float AnimSync = 0f;

    public void MarkAsUnloadAsset()
    {
        spriteLoader?.MarkAsUnloadAsset();
        exSpriteLoader?.MarkAsUnloadAsset();
        maskSpriteLoader?.MarkAsUnloadAsset();
    }

    public int GetLength()
    {
        if (X.HasValue && Y.HasValue) {
            if(Length.HasValue)
                return Math.Min(Length.Value, X.Value * Y.Value);
            return X.Value * Y.Value;
        }
        return X ?? Y ?? Length ?? 1;
    }

    public float PixelsPerUnit = 100f;
    public Vector2 Pivot = new Vector2(0.5f, 0.5f);

    public bool RequirePlayFirstState = false;
    private MultiImage? spriteLoader = null;
    private MultiImage? exSpriteLoader = null;
    private MultiImage? maskSpriteLoader = null;
    private MultiImage? localizedSpriteLoader = null;
    private MultiImage? localizedExSpriteLoader = null;
    private void CheckLocalizedSprite()
    {
        localizedSpriteLoader = Hash != null ? MoreCosmic.TryGetLocalizedImage(Hash, PixelsPerUnit, X ?? 1, Y ?? 1) : null;
        localizedExSpriteLoader = ExHash != null ? MoreCosmic.TryGetLocalizedImage(ExHash, PixelsPerUnit, X ?? 1, Y ?? 1) : null;
    }
    public MultiImage? MainSpriteLoader
    {
        get
        {
            if (CanLocalize)
            {
                if (localizeCheckVersion.Check()) CheckLocalizedSprite();
                return localizedSpriteLoader ?? spriteLoader;
            }
            else
            {
                return spriteLoader;
            }
        }
    }
    public MultiImage? ExSpriteLoader
    {
        get
        {
            if (CanLocalize)
            {
                if (localizeCheckVersion.Check()) CheckLocalizedSprite();
                return localizedExSpriteLoader ?? exSpriteLoader;
            }
            else
            {
                return exSpriteLoader;
            }
        }
    }

    public MultiImage? MaskSpriteLoader => maskSpriteLoader;

    public bool HasExImage => ExAddress != null;
    public bool HasMask => MaskAddress != null;

    public bool SetTextureLoader(ITextureLoader textureLoader, ITextureLoader? exTextureLoader, ITextureLoader? maskTextureLoader)
    {
        spriteLoader = new DividedSpriteLoader(textureLoader, PixelsPerUnit, X ?? Length ?? 1, Y ?? 1) { Pivot = Pivot };

        if (ExAddress != null) exSpriteLoader = new DividedSpriteLoader(exTextureLoader!, PixelsPerUnit, X ?? Length ?? 1, Y ?? 1) { Pivot = Pivot };
        if (MaskAddress != null) maskSpriteLoader = new DividedSpriteLoader(maskTextureLoader!, PixelsPerUnit, X ?? Length ?? 1, Y ?? 1) { Pivot = Pivot };


        return true;
    }

    public Sprite? GetSprite(int index) => MainSpriteLoader?.GetSprite(index) ?? null;
    public Sprite? GetExSprite(int index) => ExSpriteLoader?.GetSprite(index) ?? null;
    public Sprite? GetMaskSprite(int index) => MaskSpriteLoader?.GetSprite(index) ?? null;

    public static string ComputeImageHash(Stream stream)
    {
        return BitConverter.ToString(CustomItemBundle.MD5.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    public IEnumerator LoadGraphic()
    {
        yield return spriteLoader?.LoadAsset();
        yield return exSpriteLoader?.LoadAsset();
        yield return maskSpriteLoader?.LoadAsset();
        yield return localizedSpriteLoader?.LoadAsset();
        yield return localizedExSpriteLoader?.LoadAsset();
    }
    public void UnloadGraphic()
    {
        spriteLoader?.UnloadAsset();
        exSpriteLoader?.UnloadAsset();
        localizedSpriteLoader?.UnloadAsset();
        localizedExSpriteLoader?.UnloadAsset();
    }
}

public class CosmicHat : CustomCosmicGenericItem<CosmicHat, HatData>
{
    [JsonSerializableField(true)]
    public CosmicImage? Main;
    [JsonSerializableField(true)]
    public CosmicImage? Flip;
    [JsonSerializableField(true)]
    public CosmicImage? Back;
    [JsonSerializableField(true)]
    public CosmicImage? BackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? Move;
    [JsonSerializableField(true)]
    public CosmicImage? MoveFlip;
    [JsonSerializableField(true)]
    public CosmicImage? MoveBack;
    [JsonSerializableField(true)]
    public CosmicImage? MoveBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? Climb;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbDown;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbDownFlip;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVent;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVent;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentFlip;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentBack;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentBack;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? Exile;
    [JsonSerializableField(true)]
    public CosmicImage? ExileBack;
    [JsonSerializableField(true)]
    public CosmicImage? Preview;
    [JsonSerializableField(true)]
    public bool Bounce = false;
    [JsonSerializableField(true)]
    public bool Adaptive = false;
    [JsonSerializableField(true)]
    public bool HideHands = false;
    [JsonSerializableField(true)]
    public bool IsSkinny = false;
    [JsonSerializableField(true)]
    public bool SeekerCostume = true;
    [JsonSerializableField(true)]
    public bool LongNeckCostume = true;
    [JsonSerializableField(true)]
    public bool? DoAnimationIfDead = null;

    override public string ProductId => IdToProductId(Id);
    private const string ProductIdPrefix = MoreCosmic.NoSIdPrefix + "hat_";
    public static string IdToProductId(string id) => ProductIdPrefix + id;

    public HatData MyHat { get; private set; } = null!;
    public HatViewData MyView { get; private set; } = null!;
    public override HatData VanillaItem => MyHat;
    public override IEnumerator Activate(bool addToMoreCosmic)
    {
        foreach (var image in AllImage())
        {
            image.Pivot = new Vector2(0.53f, 0.575f);
            image.PixelsPerUnit = 112.875f;
        }

        yield return base.Activate(addToMoreCosmic);

        if (!IsValid) yield break;

        MyHat ??= ScriptableObject.CreateInstance<HatData>();
        MyHat.MarkDontUnload();
        if (MyView == null)
        {
            MyView = ScriptableObject.CreateInstance<HatViewData>();
            var assetRef = new AssetReference(MyView.Pointer);
            MyHat.ViewDataRef = assetRef;
            MyView.MarkDontUnload();
        }

        MyHat.name = UnescapedName + "\n<size=1.6>by " + UnescapedAuthor + "</size>";
        MyHat.displayOrder = 99;
        MyHat.ProductId = ProductId;
        MyHat.InFront = true;
        MyHat.NoBounce = !Bounce;
        MyHat.ChipOffset = new Vector2(0f, 0.2f);
        MyHat.Free = true;
        MyHat.PreviewCrewmateColor = Adaptive;

        MyView.MatchPlayerColor = Adaptive;

        MyHat.CreateAddressableAsset();

        if (EnterVent != null) EnterVent.RequirePlayFirstState = true;
        if (EnterVentBack != null) EnterVentBack.RequirePlayFirstState = true;
        if (EnterVentFlip != null) EnterVentFlip.RequirePlayFirstState = true;
        if (EnterVentBackFlip != null) EnterVentBackFlip.RequirePlayFirstState = true;
        if (ExitVent != null) ExitVent.RequirePlayFirstState = true;
        if (ExitVentBack != null) ExitVentBack.RequirePlayFirstState = true;
        if (ExitVentFlip != null) ExitVentFlip.RequirePlayFirstState = true;
        if (ExitVentBackFlip != null) ExitVentBackFlip.RequirePlayFirstState = true;
        if (Climb != null) Climb.RequirePlayFirstState = true;
        if (ClimbFlip != null) ClimbFlip.RequirePlayFirstState = true;
        if (ClimbDown != null) ClimbDown.RequirePlayFirstState = true;
        if (ClimbDownFlip != null) ClimbDownFlip.RequirePlayFirstState = true;

        if (addToMoreCosmic) MoreCosmic.Add(MyHat.ProductId, this);
    }

    public override string Category { get => "hats"; }

    private CosmicImage? PreviewImage => Preview ?? Main ?? Back ?? Move;
    public override Sprite? PreviewSprite => PreviewImage?.GetSprite(0);
    public override Sprite? PreviewAdditionalSprite => Preview?.GetExSprite(0);
    public override bool PreviewAdditionalInFront => Preview?.ExIsFront ?? false;

    public override IEnumerator LoadForGame(Action? onLoad)
    {
        foreach (var image in AllImage())
        {
            if (image == null) continue;
            yield return image.LoadGraphic();
        }
        onLoad?.Invoke();
    }

    public override IEnumerator LoadForPreview(Action? onLoad)
    {
        yield return PreviewImage?.LoadGraphic();
        onLoad?.Invoke();
    }

    public override void UnloadForGame(Action? onUnload)
    {
        foreach (var image in AllImage())
        {
            image?.UnloadGraphic();
        }
        onUnload?.Invoke();
    }

    public override void UnloadForPreview(Action? onUnload)
    {
        Preview?.UnloadGraphic();
        onUnload?.Invoke();
    }
}

public class CosmicVisor : CustomCosmicGenericItem<CosmicVisor, VisorData>
{
    [JsonSerializableField(true)]
    public CosmicImage? Main;
    [JsonSerializableField(true)]
    public CosmicImage? Flip;
    [JsonSerializableField(true)]
    public CosmicImage? Back;
    [JsonSerializableField(true)]
    public CosmicImage? BackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? Move;
    [JsonSerializableField(true)]
    public CosmicImage? MoveFlip;
    [JsonSerializableField(true)]
    public CosmicImage? MoveBack;
    [JsonSerializableField(true)]
    public CosmicImage? MoveBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVent;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentFlip;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentBack;
    [JsonSerializableField(true)]
    public CosmicImage? EnterVentBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVent;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentBack;
    [JsonSerializableField(true)]
    public CosmicImage? ExitVentBackFlip;
    [JsonSerializableField(true)]
    public CosmicImage? Preview;
    [JsonSerializableField(true)]
    public CosmicImage? Climb;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbFlip;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbDown;
    [JsonSerializableField(true)]
    public CosmicImage? ClimbDownFlip;

    [JsonSerializableField(true)]
    public bool Adaptive = false;
    [JsonSerializableField(true)]
    public bool BehindHat = false;
    [JsonSerializableField(true)]
    public bool BackmostBack = false;
    [JsonSerializableField(true)]
    public bool Fixed = false;
    [JsonSerializableField(true)]
    public bool? DoAnimationIfDead = null;

    override public string ProductId => IdToProductId(Id);
    private const string ProductIdPrefix = MoreCosmic.NoSIdPrefix + "visor_";
    public static string IdToProductId(string id) => ProductIdPrefix + id;
    public VisorData MyVisor { get; private set; } = null!;
    public VisorViewData MyView { get; private set; } = null!;
    public override VisorData VanillaItem => MyVisor;
    public bool HasClimbUpImage => Climb != null;
    public bool HasClimbDownImage => (ClimbDown ?? Climb) != null;

    public override IEnumerator Activate(bool addToMoreCosmic)
    {
        foreach (var image in AllImage())
        {
            image.Pivot = new Vector2(0.53f, 0.575f);
            image.PixelsPerUnit = 112.875f;
        }

        yield return base.Activate(addToMoreCosmic);

        if (!IsValid) yield break;

        MyVisor = ScriptableObject.CreateInstance<VisorData>();
        MyVisor.MarkDontUnload();
        if (MyView == null)
        {
            MyView = ScriptableObject.CreateInstance<VisorViewData>();
            MyView.MarkDontUnload();
            var assetRef = new AssetReference(MyView.Pointer);
            MyVisor.ViewDataRef = assetRef;
        }

        MyVisor.name = UnescapedName + "\n<size=1.6>by " + UnescapedAuthor + "</size>";
        MyVisor.displayOrder = 99;
        MyVisor.ProductId = ProductId;
        MyVisor.ChipOffset = new Vector2(0f, 0.2f);
        MyVisor.Free = true;
        MyVisor.PreviewCrewmateColor = Adaptive;
        //MyVisor.SpritePreview = Preview?.GetSprite(0) ?? Main?.GetSprite(0);

        //if (Adaptive) MyView.AltShader = MoreCosmic.AdaptiveShader;
        MyView.MatchPlayerColor = Adaptive;

        MyVisor.CreateAddressableAsset();

        if (EnterVent != null) EnterVent.RequirePlayFirstState = true;
        if (EnterVentFlip != null) EnterVentFlip.RequirePlayFirstState = true;
        if (EnterVentBack != null) EnterVentBack.RequirePlayFirstState = true;
        if (EnterVentBackFlip != null) EnterVentBackFlip.RequirePlayFirstState = true;
        if (ExitVent != null) ExitVent.RequirePlayFirstState = true;
        if (ExitVentFlip != null) ExitVentFlip.RequirePlayFirstState = true;
        if (ExitVentBack != null) ExitVentBack.RequirePlayFirstState = true;
        if (ExitVentBackFlip != null) ExitVentBackFlip.RequirePlayFirstState = true;
        if (Climb != null) Climb.RequirePlayFirstState = true;
        if (ClimbFlip != null) ClimbFlip.RequirePlayFirstState = true;
        if (ClimbDown != null) ClimbDown.RequirePlayFirstState = true;
        if (ClimbDownFlip != null) ClimbDownFlip.RequirePlayFirstState = true;

        if (addToMoreCosmic) MoreCosmic.Add(MyVisor.ProductId, this);
    }
    public override string Category { get => "visors"; }

    private CosmicImage? PreviewImage => Preview ?? Main ?? Back;
    public override Sprite? PreviewSprite => Preview?.GetSprite(0) ?? Main?.GetSprite(0) ?? Back?.GetSprite(0);
    public override Sprite? PreviewAdditionalSprite => Preview?.GetExSprite(0);
    public override bool PreviewAdditionalInFront => Preview?.ExIsFront ?? false;

    public override IEnumerator LoadForGame(Action? onLoad)
    {
        foreach (var image in AllImage())
        {
            if (image == null) continue;
            yield return image.LoadGraphic();
        }
        onLoad?.Invoke();
    }

    public override IEnumerator LoadForPreview(Action? onLoad)
    {
        yield return PreviewImage?.LoadGraphic();
        onLoad?.Invoke();
    }

    public override void UnloadForGame(Action? onUnload)
    {
        foreach (var image in AllImage())
        {
            image?.UnloadGraphic();
        }
        onUnload?.Invoke();
    }

    public override void UnloadForPreview(Action? onUnload)
    {
        Preview?.UnloadGraphic();
        onUnload?.Invoke();
    }
}

public class CosmicNameplate : CustomCosmicGenericItem<CosmicNameplate, NamePlateData>
{
    [JsonSerializableField(true)]
    public CosmicImage? Plate;
    [JsonSerializableField(true)]
    public CosmicImage? Adaptive;
    [JsonSerializableField(true)]
    public bool AdaptiveInFront = true;
    override public string ProductId => IdToProductId(Id);
    public static string IdToProductId(string id) => "nosplate_" + id;
    public NamePlateData MyPlate { get; private set; } = null!;
    public NamePlateViewData MyView { get; private set; } = null!;
    public override NamePlateData VanillaItem => MyPlate;
    public override IEnumerator Activate(bool addToMoreCosmic)
    {
        yield return base.Activate(addToMoreCosmic);
        if (!IsValid) yield break;

        MyPlate = ScriptableObject.CreateInstance<NamePlateData>();
        MyPlate.MarkDontUnload();
        if (MyView == null)
        {
            MyView = ScriptableObject.CreateInstance<NamePlateViewData>();
            MyView.MarkDontUnload();
            var assetRef = new AssetReference(MyView.Pointer);
            MyPlate.ViewDataRef = assetRef;
        }

        MyView.Image = Plate?.GetSprite(0);

        MyPlate.name = UnescapedName + "\n<size=1.6>by " + UnescapedAuthor + "</size>";
        MyPlate.displayOrder = 99;
        MyPlate.ProductId = ProductId;
        MyPlate.ChipOffset = new Vector2(0f, 0.2f);
        MyPlate.Free = true;
        //MyPlate.SpritePreview = Plate?.GetSprite(0);

        MyPlate.CreateAddressableAsset();

        if (addToMoreCosmic) MoreCosmic.Add(MyPlate.ProductId, this);
    }
    public override string Category { get => "nameplates"; }

    public override Sprite? PreviewSprite => Plate?.GetSprite(0);

    public override IEnumerator LoadForGame(Action? onLoad)
    {
        foreach (var image in AllImage())
        {
            if (image == null) continue;
            yield return image.LoadGraphic();
        }

        onLoad?.Invoke();
    }

    public override IEnumerator LoadForPreview(Action? onLoad) => LoadForGame(onLoad);

    public override void UnloadForGame(Action? onUnload)
    {
        foreach (var image in AllImage()) image?.UnloadGraphic();
        onUnload?.Invoke();
    }

    public override void UnloadForPreview(Action? onUnload)
    {
        onUnload?.Invoke();
    }
}

public class CosmicStamp : CustomCosmicItem
{
    [JsonSerializableField(true)]
    public CosmicImage? Image;
    [JsonSerializableField(true)]
    public bool Adaptive = false;

    override public string ProductId => IdToProductId(Id);
    public static string IdToProductId(string id) => "stamp_" + id;
    public override IEnumerator Activate(bool addToMoreCosmic)
    {
        yield return base.Activate(addToMoreCosmic);
        if (!IsValid) yield break;

        Image?.MarkAsUnloadAsset();

        if (addToMoreCosmic) MoreCosmic.AllStamps[ProductId] = this;
    }
    public override string Category { get => "stamps"; }

    //スタンプのプレビューは使用しない
    public override Sprite? PreviewSprite => null;

    public override IEnumerator LoadForGame(Action? onLoad)
    {
        onLoad?.Invoke();
        yield break;
    }

    public override IEnumerator LoadForPreview(Action? onLoad) => LoadForGame(onLoad);

    public override void UnloadForGame(Action? onUnload) => onUnload?.Invoke();


    public override void UnloadForPreview(Action? onUnload) => onUnload?.Invoke();

}

public class CosmicPackage : CustomItemGrouped
{
    [JsonSerializableField]
    public string Package = "None";
    [JsonSerializableField]
    public string Format = "Custom Package";
    [JsonSerializableField(true)]
    public string? TranslationKey = null;
    [JsonSerializableField]
    public int Priority = 1;

    public string DisplayName => Language.Find(TranslationKey) ?? Format;
}

public class CustomItemLocalizationEntry
{
    [JsonSerializableField]
    public string Hash = "Undefined";
    [JsonSerializableField]
    public string Address = "Undefined";
}
public class CustomItemLocalization
{
    [JsonSerializableField]
    public string Language = "English";
    [JsonSerializableField]
    public List<CustomItemLocalizationEntry> Entries = [];
}

public class CustomItemBundle : CostumePermissionHolder
{
    static public readonly MD5 MD5 = MD5.Create();

    static readonly Dictionary<string, CustomItemBundle> AllBundles = [];

    public LocalMarketplaceItem? RelatedMarketplaceItem = null;

    [JSFieldAmbiguous]
    public string? BundleName = null;

    [JSFieldAmbiguous]
    public List<CosmicHat> Hats = [];
    [JSFieldAmbiguous]
    public List<CosmicVisor> Visors = [];
    [JSFieldAmbiguous]
    public List<CosmicNameplate> Nameplates = [];
    [JSFieldAmbiguous]
    public List<CosmicStamp> Stamps = [];
    [JSFieldAmbiguous]
    public List<CosmicPackage> Packages = [];

    public string? RelatedLocalAddress { get; set; } = null;
    public string? RelatedRemoteAddress { get; set; } = null;
    public ZipArchive? RelatedZip { get; private set; } = null;

    public bool IsActive { get; private set; } = false;

    private IEnumerable<CustomCosmicItem> AllCosmicItem()
    {
        foreach (var item in Hats) yield return item;
        foreach (var item in Visors) yield return item;
        foreach (var item in Nameplates) yield return item;
        foreach (var item in Stamps) yield return item;
    }

    private IEnumerable<CustomItemGrouped> AllContents()
    {
        foreach (var item in AllCosmicItem()) yield return item;
        foreach (var item in Packages) yield return item;
    }

    private void SolveSubItems<ModItem, T>(IList<ModItem> items) where ModItem : CustomCosmicGenericItem<ModItem, T> where T : CosmeticData
    {
        foreach (var item in items)
        {
            if (item.IsHidden ?? false) continue;
            if (item.MainItem != null && items.Find(i => i.Name == item.MainItem, out var mainItem))
            {
                item.MainCosmicItem = mainItem;
                mainItem.AddSubItem(item);
            }
        }
    }

    public IEnumerator CoLoad()
    {
        if (IsActive) yield break;

        Hats.RemoveAll(c => c == null);
        Visors.RemoveAll(c => c == null);
        Nameplates.RemoveAll(c => c == null);
        Stamps.RemoveAll(c => c == null);
        Packages.RemoveAll(c => c == null);

        if (RelatedLocalAddress != null && !RelatedLocalAddress.EndsWith("/")) RelatedLocalAddress += "/";
        if (RelatedRemoteAddress != null && !RelatedRemoteAddress.EndsWith("/")) RelatedRemoteAddress += "/";

        SolveSubItems<CosmicHat, HatData>(Hats);
        SolveSubItems<CosmicVisor, VisorData>(Visors);

        //if (Hats.Count > 2) Hats[0].AddSubItem(Hats[1]);

        foreach (var item in AllContents()) item?.MyBundle = this;
        foreach (var item in AllCosmicItem()) yield return item?.CoPreactivate();
        

        if (AllBundles.ContainsKey(BundleName!)) throw new Exception("Duplicated Bundle Error");
    }

    /*
    public async Task Load()
    {
        if (IsActive) return;

        if (RelatedLocalAddress != null && !RelatedLocalAddress.EndsWith("/")) RelatedLocalAddress += "/";
        if (RelatedRemoteAddress != null && !RelatedRemoteAddress.EndsWith("/")) RelatedRemoteAddress += "/";

        foreach (var item in AllContents()) item.MyBundle = this;
        foreach (var item in AllCosmicItem()) await item.Preactivate();

        if (AllBundles.ContainsKey(BundleName!)) throw new Exception("Duplicated Bundle Error");
    }
    */

    public IEnumerator Activate(bool addToMoreCosmic)
    {
        IsActive = true;
        if (addToMoreCosmic) AllBundles[BundleName!] = this;

        MoreCosmic.Log.Message($"Start to load costume bundle. (Bundle: {BundleName}, Contents: {Hats.Count + Visors.Count + Nameplates.Count})");

        foreach (var item in AllCosmicItem())
        {
            item.MyBundle = this;

            yield return item.Activate(addToMoreCosmic);
        }

        MoreCosmic.Log.Message($"Finish to load costume bundle! (Bundle: {BundleName})");

        if (addToMoreCosmic)
        {
            foreach (var package in Packages) MoreCosmic.AllPackages[package.Package] = package;
        }

        MoreCosmic.Log.Message($"Finish to flush costume bundle! (Bundle: {BundleName})");
    }

    public Stream? OpenStream(string path)
    {
        if (RelatedZip != null && RelatedLocalAddress != null)
        {
            string address = RelatedLocalAddress + path;
            return RelatedZip.GetEntry(address)?.Open();
        }
        if (RelatedLocalAddress != null)
        {
            string address = RelatedLocalAddress + path;
            if (!File.Exists(address)) return null;
            return File.OpenRead(address);
        }
        return null;
    }

    public IEnumerator DownloadAsset(string category, string localHolder, string address)
    {
        //リモートリポジトリやローカルの配置先が無い場合はダウンロードできない
        if (RelatedRemoteAddress == null || RelatedLocalAddress == null) yield break;

        byte[] rawData = null;
        yield return NebulaWebRequest.CoGetRaw(RelatedRemoteAddress + category + "/" + address, true, data => {
            rawData = data;
        });
        if (rawData == null) yield break;

        //保存先がコスチュームのフォルダの外を指していないか確かめる（リポジトリ側の名前に".."等が含まれる場合）
        string localPath;
        try
        {
            var baseDir = Path.GetFullPath(RelatedLocalAddress);
            if (!baseDir.EndsWith(Path.DirectorySeparatorChar) && !baseDir.EndsWith(Path.AltDirectorySeparatorChar)) baseDir += Path.DirectorySeparatorChar;
            localPath = Path.GetFullPath(RelatedLocalAddress + category + "/" + localHolder + "/" + address);
            if (!localPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            {
                NebulaAPI.Logging.DefaultLogger.Error($"[MoreCosmic] Refused to save a cosmetic asset outside the cosmetics directory. (category: {category}, holder: {localHolder}, address: {address}, resolved: {localPath}, directory: {baseDir})");
                yield break;
            }
        }
        catch (Exception ex)
        {
            NebulaAPI.Logging.DefaultLogger.Error($"[MoreCosmic] Invalid path for a cosmetic asset. (category: {category}, holder: {localHolder}, address: {address})\n{ex}");
            yield break;
        }

        //サブディレクトリまでを作っておく

        var dir = Path.GetDirectoryName(localPath);
        if (dir != null) Directory.CreateDirectory(dir);
        
        using var fileStream = File.Create(localPath);

        yield return fileStream.WriteAsync(rawData).AsTask().WaitAsCoroutine();
        yield return Task.Run(() => fileStream.Dispose()).WaitAsCoroutine();

        if (GetValue(ClientOptionType.OutputCosmicHash) == 1)
        {
            string hash = BitConverter.ToString(MD5.ComputeHash(rawData)).Replace("-", "").ToLowerInvariant();

            MoreCosmic.Log.Message($"Hash: {hash} ({category}/{address})");
        }

    }


    //ディスク上の生のアドレスを返します。RelatedLocalAddressが無い場合、またzip内のデータは見ないためRelatedZipがある場合はnullです。
    public string? GetRawLocalAddress(string category, string subholder, string address)
    {
        if (RelatedLocalAddress == null || RelatedZip != null) return null;
        if (RelatedRemoteAddress == null) return RelatedLocalAddress + category + "/" + address;
        return RelatedLocalAddress + category + "/" + subholder + "/" + address;
    }

    public ITextureLoader GetTextureLoader(string category, string subholder, string address)
    {
        if (RelatedZip != null)
        {
            return new StreamTextureLoader(() => RelatedZip.GetEntry(RelatedLocalAddress + category + "/" + address)?.Open()!);
        }
        else if (RelatedRemoteAddress == null)
        {
            return new DiskTextureLoader(RelatedLocalAddress + category + "/" + address);
        }
        else
        {
            return new DiskTextureLoader(RelatedLocalAddress + category + "/" + subholder + "/" + address);
        }
    }

    static public IEnumerator CoLoadOnline(LocalMarketplaceItem? item, string url, Virial.Compat.Wrapping<CustomItemBundle> result)
    {
        result.Value = null!;
        yield return NebulaWebRequest.CoGet($"{url}/Contents.json", true, json =>
        {
            try
            {
                result.Value = (CustomItemBundle?)JsonStructure.Deserialize(json, typeof(CustomItemBundle));
            }
            catch (Exception ex)
            {
                MoreCosmic.Log.Error($"Error occurred in costume deserialize (URL: {url})\n" + ex.ToString());
            }
        }, ()=>
        {
            MoreCosmic.Log.Error($"Failed to download Contents.json (URL: {url})");
        });

        var bundle = result.Value;
        if(bundle != null)
        {
            bundle.RelatedMarketplaceItem = item;
            bundle.RelatedRemoteAddress = url;
            bundle.RelatedLocalAddress = PathHelpers.BepInExRootPath + "/MoreCosmic/";
            bundle.BundleName ??= url;

            yield return bundle.CoLoad();
        }
        else
        {
            MoreCosmic.Log.Error($"Bundle is null! (url: {url})");
        }
    }

    static public IEnumerator CoLoadOffline(NebulaAddon addon, Virial.Compat.Wrapping<CustomItemBundle> result)
    {
        using var stream = addon.OpenStream("MoreCosmic/Contents.json");

        if (stream == null) yield break;

        string json = new StreamReader(stream, Encoding.UTF8).ReadToEnd();
        CustomItemBundle? bundle = (CustomItemBundle?)JsonStructure.Deserialize(json, typeof(CustomItemBundle));

        if (bundle == null) yield break;

        bundle.RelatedRemoteAddress = null;
        bundle.RelatedLocalAddress = addon.InZipPath + "MoreCosmic/";
        bundle.RelatedZip = addon.Archive;
        bundle.BundleName ??= addon.AddonName;

        yield return bundle.CoLoad();

        result.Value = bundle;
    }
}

[NebulaPreprocess(PreprocessPhase.PostLoadAddons)]
[NebulaRPCHolder]
public static class MoreCosmic
{
    internal static Virial.Logging.ILogger Log;

    static private readonly HashSet<string> loggedExceptionSites = [];
    /// <summary>
    /// 握りつぶしていた例外をDefaultLoggerに出力します。
    /// 毎フレーム呼ばれうる箇所でログが溢れないよう、onlyOnceがtrueの場合は同じ箇所につき1回だけ出力します。
    /// </summary>
    static internal void LogCaughtException(string site, Exception ex, bool onlyOnce = false)
    {
        if (onlyOnce)
        {
            lock (loggedExceptionSites)
            {
                if (!loggedExceptionSites.Add(site)) return;
            }
        }
        NebulaAPI.Logging.DefaultLogger.Error($"[MoreCosmic] Caught an exception at {site}{(onlyOnce ? " (further exceptions here will not be logged)" : "")}.\n{ex}");
    }
    public static readonly Dictionary<string, CosmicHat> AllHats = [];
    public static readonly Dictionary<string, CosmicVisor> AllVisors = [];
    public static readonly Dictionary<string, CosmicNameplate> AllNameplates = [];
    public static readonly Dictionary<string, CosmicStamp> AllStamps = [];
    public static readonly Dictionary<string, CosmicPackage> AllPackages = [];
    public static readonly List<HatData> AllHatsList = [];
    public static readonly List<VisorData> AllVisorsList = [];
    public static readonly List<NamePlateData> AllNameplatesList = [];
    public const string NoSIdPrefix = "nos";
    public static bool CheckModItem(string id) => id.StartsWith(NoSIdPrefix);
    public static void Add(string id, CosmicHat hat)
    {
        AllHats[id] = hat;
        AllHatsList.Add(hat.VanillaItem);
    }

    public static void Add(string id, CosmicVisor visor)
    {
        AllVisors[id] = visor;
        AllVisorsList.Add(visor.VanillaItem);
    }

    public static void Add(string id, CosmicNameplate nameplate)
    {
        AllNameplates[id] = nameplate;
        AllNameplatesList.Add(nameplate.VanillaItem);
    }

    public static Dictionary<string, HashSet<string>> VanillaTags = [];
    internal static readonly CustomHooksManager<SimpleActionList> NodeSyncHooks = new(() => new());
    internal static readonly CustomHooksManager<SimpleActionList> LongNeckHooks = new(() => new());

    public static bool TryGetModData(this HatData hat, [MaybeNullWhen(false)] out CosmicHat modHat) => AllHats.TryGetValue(hat.ProductId, out modHat);
    public static bool TryGetModData(this VisorData visor, [MaybeNullWhen(false)] out CosmicVisor modVisor) => AllVisors.TryGetValue(visor.ProductId, out modVisor);
    public static bool TryGetModData(this NamePlateData nameplate, [MaybeNullWhen(false)] out CosmicNameplate modPlate) => AllNameplates.TryGetValue(nameplate.ProductId, out modPlate);

    public record LocalizedSpriteLoader(string Address, IResourceAllocator Allocator)
    {
        public MultiImage? GetSpriteLoader(float pixelsPerUnit, int x, int y) => Allocator.GetResource(Address)?.AsMultiImage(x, y, pixelsPerUnit);
    }
    public static readonly Dictionary<string, Dictionary<string, LocalizedSpriteLoader>> AllLocalizations = [];
    internal static string DebugProductId = "NEBULA_DEBUG";
    public static void RegisterDebugHat(CosmicHat hat)
    {
        hat.MyHat.ProductId = DebugProductId;
        AllHats[DebugProductId] = hat;
    }

    public static void RegisterDebugVisor(CosmicVisor visor)
    {
        visor.MyVisor.ProductId = DebugProductId;
        AllVisors[DebugProductId] = visor;
    }

    private static Material? adaptiveShader = null;
    public static Material AdaptiveShader
    {
        get
        {
            if (adaptiveShader == null) adaptiveShader = HatManager.Instance.PlayerMaterial;
            return adaptiveShader;
        }
    }

    private static bool isLoaded = false;
    private static readonly List<CustomItemBundle?> loadedBundles = [];

    private static void LoadLocalizationLocal(NebulaAddon addon)
    {
        //アドオンはローカライズの実装を含む
        var localizeStream = addon.OpenStream("MoreCosmic/Localization.json");
        if (localizeStream == null) return;
        var deserialized = JsonStructure.Deserialize<List<CustomItemLocalization>>(localizeStream);
        if (deserialized == null) return;

        foreach (var entry in deserialized)
        {
            if (!AllLocalizations.TryGetValue(entry.Language, out var localization))
            {
                localization = [];
                AllLocalizations[entry.Language] = localization;
            }

            int num = 0;
            foreach (var pair in entry.Entries)
            {
                if (pair == null) continue;
                localization![pair.Hash] = new(pair.Address, addon);
                num++;
            }

            Log.Message(num + "Localization entries have been registered! (Language: " + entry.Language + ")");
        }
    }
    public static MultiImage? TryGetLocalizedImage(string hash, float pixelsPerUnit, int x, int y)
    {
        if (AllLocalizations.TryGetValue(Language.GetCurrentLanguage(), out var localization))
        {
            if (localization.TryGetValue(hash, out var loader))
            {
                return loader.GetSpriteLoader(pixelsPerUnit, x, y);
            }
        }
        return null;
    }

    private static IEnumerator CoLoadLocal()
    {
        foreach (var addon in NebulaAddon.AllAddons)
        {
            Virial.Compat.Wrapping<CustomItemBundle> result = new(null!);
            yield return CustomItemBundle.CoLoadOffline(addon, result);

            if(result.Value != null) loadedBundles.Add(result.Value);
        }
    }

    private static List<(LocalMarketplaceItem? onlineItem, string url)> allRepos = [];
    private static IEnumerator CoLoadOnline()
    {
        if (!NebulaPlugin.AllowHttpCommunication) yield break;

        while (!HatManager.InstanceExists) yield return Effects.Wait(1f);

        yield return NebulaWebRequest.CoGet(Helpers.ConvertUrl("https://raw.githubusercontent.com/Dolly1016/MoreCosmic/master/UserCosmics.dat"), true, (repos) =>
        {
            var range = repos.Split("\n").Select(url => ((LocalMarketplaceItem? onlineItem, string url))(null, url)).ToArray();
            allRepos.AddRange(range);
        });
        allRepos.AddRange(MarketplaceData.Data?.OwningCostumes
            .Where(item => item.EntryId != 34 && item.ToCostumeUrl.Length > 3 && !allRepos.Any(r => r.url == item.ToCostumeUrl))
            .Select(item => ((LocalMarketplaceItem? onlineItem, string url))(item, item.ToCostumeUrl)) ?? []);

        foreach (var repo in allRepos.ToArray())
        {
            Virial.Compat.Wrapping<CustomItemBundle> result = new(null!);
            MoreCosmic.Log.Message("Scheduled Loading: " + repo.url);
            yield return CustomItemBundle.CoLoadOnline(repo.onlineItem, repo.url, result);
            if(result.Value != null) loadedBundles.Add(result.Value);
        }
    }

    public static IEnumerator LoadOnlineExtra(LocalMarketplaceItem? onlineItem, string url)
    {
        if (allRepos.Any(r => r.url == url)) yield break;
        allRepos.Add((onlineItem, url));

        Virial.Compat.Wrapping<CustomItemBundle> result = new(null!);
        yield return CustomItemBundle.CoLoadOnline(onlineItem, url, result);
        if (result.Value != null)
            loadedBundles.Add(result.Value);
        else
            allRepos.RemoveAll(r => r.url == url);
    }



    static private Queue<IEnumerator> ActivateQueue = [];

    public static void Update()
    {
        if (!HatManager.InstanceExists) return;
        if (!EOSManager.InstanceExists) return;
        if (!EOSManager.Instance.HasFinishedLoginFlow()) return;

        lock (loadedBundles)
        {
            if (loadedBundles.Count > 0)
            {
                foreach (var bundle in loadedBundles) if (bundle != null) ActivateQueue.Enqueue(bundle!.Activate(true).HighSpeedEnumerator());
                loadedBundles.Clear();
            }
        }

        if (ActivateQueue.Count > 0)
        {
            var current = ActivateQueue.Peek();
            if (!(current?.MoveNext() ?? false))
            {
                ActivateQueue.Dequeue();

                //全てのコスチュームの読み込みが終わったので一覧を書き出す
                if (ActivateQueue.Count == 0) LoadedContentsExporter.Export();

                //ゲーム内ならば見た目を更新する
                if (LobbyBehaviour.Instance.AsBoolFast())
                {
                    foreach (var p in PlayerControl.AllPlayerControls)
                    {
                        var outfit = p.CurrentOutfit;
                        p.cosmetics.SetHat(outfit.HatId, p.PlayerId);
                        p.cosmetics.SetVisor(outfit.VisorId, p.PlayerId);
                    }
                }
            }
        }
    }

    private static IEnumerator CoLoadAll()
    {
#if PC
        string oldPath = PathHelpers.GameRootPath + Path.DirectorySeparatorChar + "MoreCosmic";
        string newPath = PathHelpers.BepInExRootPath + Path.DirectorySeparatorChar + "MoreCosmic";
        if (Directory.Exists(oldPath))
        {
            //既に移動先がある場合は、古いフォルダを削除するだけ
            if (Directory.Exists(newPath)) Directory.Delete(oldPath, true);
            else Directory.Move(oldPath, newPath);
        }
#endif

            yield return CoLoadLocal();
        yield return CoLoadOnline();
    }

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Log = NebulaAPI.Logging.NebulaLogger("MoreCosmic");

        if (isLoaded) return;

        CoLoadAll().StartOnProcess();

        isLoaded = true;

        using var stream = StreamHelper.OpenFromResource("Nebula.Resources.VanillaTags.json");
        VanillaTags = JsonStructure.Deserialize<Dictionary<string, HashSet<string>>>(stream!) ?? [];

        foreach (var addon in NebulaAddon.AllAddons) LoadLocalizationLocal(addon);
    }

    public static IEnumerable<string> GetTags(NetworkedPlayerInfo.PlayerOutfit outfit)
    {
        if (AllHats.TryGetValue(outfit.HatId, out var hat))
        {
            foreach (var tag in hat.Tags ?? []) yield return "hat." + tag;
        }
        else if (VanillaTags.TryGetValue(outfit.HatId, out var vanillaTags))
        {
            foreach (var tag in vanillaTags ?? []) yield return "hat." + tag;
        }

        if (AllVisors.TryGetValue(outfit.VisorId, out var visor))
        {
            foreach (var tag in visor.Tags ?? []) yield return "visor." + tag;
        }
        else if (VanillaTags.TryGetValue(outfit.VisorId, out var vanillaTags))
        {
            foreach (var tag in vanillaTags ?? []) yield return "visor." + tag;
        }
    }

    public static readonly List<(int id, string title)> UnacquiredItems = [];
    public static readonly RemoteProcess<(int id, string title)> RpcShareMarketplaceItem = new("ShareMPItem", (message, calledByMyself) =>
    {
        if (calledByMyself) return;
        if (!AmongUsClient.Instance || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Joined) return; //ゲーム開始後は何もしない

        //同じIDのコスチュームを保持していない
        if (!MarketplaceData.Data.OwningCostumes.Any(c => c.EntryId == message.id) && !UnacquiredItems.Any(item => item.id == message.id)) UnacquiredItems.Add((message.id, message.title));
    });

    //着替えたときと、誰かが入室したときに送る
    public static IEnumerator CoShareMyCostumes()
    {
        HashSet<int> knownClients = [];
        LocalMarketplaceItem? lastHat = null, lastVisor = null;
        float? shareAt = null;

        while (true)
        {
            if (PlayerControl.LocalPlayer.AsBoolFast(out var localPlayer) && localPlayer.Data.AsBoolFast(out var data))
            {
                var outfit = data.DefaultOutfit;
                var hat = AllHats.TryGetValue(outfit.HatId ?? "", out var modHat) ? modHat.RelatedMarketplaceItem : null;
                var visor = AllVisors.TryGetValue(outfit.VisorId ?? "", out var modVisor) ? modVisor.RelatedMarketplaceItem : null;

                bool shouldShare = hat != lastHat || visor != lastVisor;
                foreach (var p in PlayerControl.AllPlayerControls) shouldShare |= knownClients.Add(p.OwnerId);
                lastHat = hat;
                lastVisor = visor;

                if (shouldShare) shareAt = Time.time + 2f;
                if (shareAt < Time.time)
                {
                    shareAt = null;
                    if (hat != null) RpcShareMarketplaceItem.Invoke((hat.EntryId, hat.Title));
                    if (visor != null && visor != hat) RpcShareMarketplaceItem.Invoke((visor.EntryId, visor.Title));
                }
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    private readonly static RemoteProcess<(int ownerId, int outfitId, byte kind, string val)> RpcUpdateCostumeArgument = new(
       "UpdateCostumeArgument", (message, _) =>
       {
           if (NebulaGameManager.Instance?.TryGetOutfit(new(message.ownerId, message.outfitId), out var outfit) ?? false)
           {
               string? nullableVal = message.val.Length == 0 ? null : message.val;
               switch (message.kind)
               {
                   case 0:
                       outfit.HatArgument = nullableVal;
                       break;
                   case 1:
                       outfit.VisorArgument = nullableVal;
                       break;
               }
           }
       }
       );

    public static void RpcUpdateHatArgument(OutfitDefinition.OutfitId outfitId, string? arg) => RpcUpdateCostumeArgument.Invoke((outfitId.ownerId, outfitId.outfitId, 0, arg ?? string.Empty));
    public static void RpcUpdateVisorArgument(OutfitDefinition.OutfitId outfitId, string? arg) => RpcUpdateCostumeArgument.Invoke((outfitId.ownerId, outfitId.outfitId, 1, arg ?? string.Empty));
}

[NebulaPreprocess(PreprocessPhase.PostBuildNoS)]
public static class WrappedAddressableAssetLoader
{
    public static void Preprocess(NebulaPreprocessor preprocessor)
    {
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<WrappedHatAsset>();
            ClassInjector.RegisterTypeInIl2Cpp<WrappedVisorAsset>();
            ClassInjector.RegisterTypeInIl2Cpp<WrappedNamePlateAsset>();
        }
        catch (Exception e)
        {
            Debug.LogError(e.ToString());
        }
    }
}

public class WrappedHatAsset : AddressableAsset<HatViewData>
{
    public HatViewData? viewData = null;
    public WrappedHatAsset(IntPtr ptr) : base(ptr) { }
    public WrappedHatAsset() : base(ClassInjector.DerivedConstructorPointer<WrappedHatAsset>())
    { ClassInjector.DerivedConstructorBody(this); }
    public override HatViewData GetAsset() => viewData!;
    public override void LoadAsync(Il2CppSystem.Action? onSuccessCb = null, Il2CppSystem.Action? onErrorcb = null, Il2CppSystem.Action? onFinishedcb = null)
    {
        if (onSuccessCb != null) onSuccessCb.Invoke();
        if (onFinishedcb != null) onFinishedcb.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}
public class WrappedVisorAsset : AddressableAsset<VisorViewData>
{
    public VisorViewData viewData = null!;
    public WrappedVisorAsset(IntPtr ptr) : base(ptr) { }
    public WrappedVisorAsset() : base(ClassInjector.DerivedConstructorPointer<WrappedVisorAsset>())
    { ClassInjector.DerivedConstructorBody(this); }
    public override VisorViewData GetAsset() => viewData;
    public override void LoadAsync(Il2CppSystem.Action? onSuccessCb = null, Il2CppSystem.Action? onErrorcb = null, Il2CppSystem.Action? onFinishedcb = null)
    {
        if (onSuccessCb != null) onSuccessCb.Invoke();
        if (onFinishedcb != null) onFinishedcb.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}
public class WrappedNamePlateAsset : AddressableAsset<NamePlateViewData>
{
    public NamePlateViewData viewData = null!;
    public WrappedNamePlateAsset(IntPtr ptr) : base(ptr) { }
    public WrappedNamePlateAsset() : base(ClassInjector.DerivedConstructorPointer<WrappedNamePlateAsset>())
    { ClassInjector.DerivedConstructorBody(this); }
    public override NamePlateViewData GetAsset() => viewData;
    public override void LoadAsync(Il2CppSystem.Action? onSuccessCb = null, Il2CppSystem.Action? onErrorcb = null, Il2CppSystem.Action? onFinishedcb = null)
    {
        if (onSuccessCb != null) onSuccessCb.Invoke();
        if (onFinishedcb != null) onFinishedcb.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}


[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetHat))]
public class CosmeticsCacheGetHatPatch
{
    public static bool Prefix(string id, ref HatViewData __result)
    {
        if (MoreCosmic.AllHats.TryGetValue(id, out var hat))
        {
            __result = hat.MyView;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetVisor))]
public class CosmeticsCacheGetVisorPatch
{
    public static bool Prefix(string id, ref VisorViewData __result)
    {
        if (MoreCosmic.AllVisors.TryGetValue(id, out var visor))
        {
            __result = visor.MyView;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetNameplate))]
public class CosmeticsCacheGetNameplatePatch
{
    public static bool Prefix(string id, ref NamePlateViewData __result)
    {
        if (MoreCosmic.AllNameplates.TryGetValue(id, out var plate))
        {
            __result = plate.MyView;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CosmeticData), nameof(CosmeticData.GetItemName))]
public class ItemNamePatch
{
    public static bool Prefix(CosmeticData __instance, ref string __result)
    {
        CustomCosmicItem? item = null;
        if (__instance.IsFast<HatData>())
        {
            if (!MoreCosmic.AllHats.TryGetValue(__instance.ProductId, out var val)) return true;
            item = val;
        }
        else if (__instance.IsFast<VisorData>())
        {
            if (!MoreCosmic.AllVisors.TryGetValue(__instance.ProductId, out var val)) return true;
            item = val;
        }
        else if (__instance.IsFast<NamePlateData>())
        {
            if (!MoreCosmic.AllNameplates.TryGetValue(__instance.ProductId, out var val)) return true;
            item = val;
        }
        else
        {
            return true;
        }

        if (item == null) return true;

        string? name = Language.Find(item.TranslationKey);
        if (name == null) return true;

        __result = name + "\n<size=1.6>by " + item.UnescapedAuthor + "</size>";
        return false;
    }
}

[HarmonyPatch(typeof(HatData), nameof(HatData.CreateAddressableAsset))]
public class HatAssetPatch
{
    public static bool Prefix(HatData __instance, ref AddressableAsset<HatViewData> __result)
    {
        if (!MoreCosmic.AllHats.TryGetValue(__instance.ProductId, out var value)) return true;
        var asset = new WrappedHatAsset();
        asset.viewData = value.MyView;
        __result = asset.Cast<AddressableAsset<HatViewData>>();
        return false;
    }
}

[HarmonyPatch(typeof(VisorData), nameof(VisorData.CreateAddressableAsset))]
public class VisorAssetPatch
{
    public static bool Prefix(VisorData __instance, ref AddressableAsset<VisorViewData> __result)
    {
        if (!MoreCosmic.AllVisors.TryGetValue(__instance.ProductId, out var value)) return true;
        var asset = new WrappedVisorAsset();
        asset.viewData = value.MyView;
        __result = asset.Cast<AddressableAsset<VisorViewData>>();
        return false;
    }
}

[HarmonyPatch(typeof(NamePlateData), nameof(NamePlateData.CreateAddressableAsset))]
public class NameplateAssetPatch
{
    public static bool Prefix(NamePlateData __instance, ref AddressableAsset<NamePlateViewData> __result)
    {
        if (!MoreCosmic.AllNameplates.TryGetValue(__instance.ProductId, out var value)) return true;
        var asset = new WrappedNamePlateAsset();
        asset.viewData = value.MyView;
        __result = asset.Cast<AddressableAsset<NamePlateViewData>>();
        return false;
    }
}

[HarmonyPatch(typeof(HatParent), nameof(HatParent.LateUpdate))]
public class HatLateUpdatePatch
{
    public static bool Prefix(HatParent __instance)
    {
        try
        {
            if (!__instance.Hat.AsBoolFast(out var hat)) return true;
            return !MoreCosmic.AllHats.ContainsKey(hat.ProductId);
        }
        catch (Exception ex)
        {
            MoreCosmic.LogCaughtException("HatLateUpdatePatch", ex, true);
            return true;
        }
    }
}

[HarmonyPatch(typeof(HatParent), nameof(HatParent.SetHat), typeof(int))]
public class SetHatPatch
{
    public static bool Prefix(HatParent __instance, [HarmonyArgument(0)] int color)
    {
        if (!__instance.Hat.AsBoolFast(out var hat) || !MoreCosmic.AllHats.TryGetValue(hat.ProductId, out var value)) return true;

        __instance.SetMaterialColor(color);
        __instance.UnloadAsset();

        var asset = new WrappedHatAsset();
        asset.viewData = value.MyView;

        __instance.viewAsset = asset;
        __instance.LoadAssetAsync(__instance.viewAsset, (Il2CppSystem.Action)(() =>
        {
            __instance.PopulateFromViewData();
        }), null);
        return false;
    }
}


[HarmonyPatch(typeof(VisorLayer), nameof(VisorLayer.SetVisor), [typeof(VisorData), typeof(int)])]
public class SetVisorPatch
{
    public static bool Prefix(VisorLayer __instance, [HarmonyArgument(0)] VisorData data, [HarmonyArgument(1)] int color)
    {
        if (!MoreCosmic.AllVisors.TryGetValue(data.ProductId, out var value)) return true;

        if (data == null || data != __instance.visorData) __instance.Image.sprite = null;

        __instance.visorData = data;
        __instance.SetMaterialColor(color);
        __instance.UnloadAsset();
        var asset = new WrappedVisorAsset();
        asset.viewData = value.MyView;

        __instance.viewAsset = asset;
        __instance.LoadAssetAsync(__instance.viewAsset, (Il2CppSystem.Action)(() =>
        {
            __instance.PopulateFromViewData();
        }), null);
        return false;
    }
}

file class UIMaterial
{
    static public Material GetMaterial() => new Material(NebulaAsset.TransColorGameShader);
    public const MaskType SpecialMaskType = (MaskType)7;
    public static bool ShouldUseUIMaterial(MaskType maskType) => maskType == SpecialMaskType;
}

static public class MaskTypeExtensions
{
       public static void SetAsUIElement(this CosmeticsLayer layer) => layer.SetMaskType(UIMaterial.SpecialMaskType);
}

[HarmonyPatch(typeof(VisorLayer), nameof(VisorLayer.UpdateMaterial))]
public class SetVisorMaterialPatch
{
    static bool Prefix(VisorLayer __instance)
    {
        if (UIMaterial.ShouldUseUIMaterial(__instance.matProperties.MaskType))
        {
            __instance.Image.sharedMaterial = UIMaterial.GetMaterial();
            __instance.Image.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (__instance.visorData != null && __instance.IsLoaded && __instance.viewAsset.GetAsset().MatchPlayerColor)
            {
                PlayerMaterial.SetColors(__instance.matProperties.ColorId, __instance.Image);
            }

            return false;
        }
        return true;
    }
    public static void Postfix(VisorLayer __instance)
    {
        if (__instance.transform.parent.TryGetComponent<NebulaCosmeticsLayer>(out var layer))
        {
            layer.RequireUpdateMaterial();
        }
    }
}

[HarmonyPatch(typeof(SkinLayer), nameof(SkinLayer.UpdateMaterial))]
public class SkinLayerUpdateMaterialPatch
{
    static bool Prefix(SkinLayer __instance)
    {
        if (UIMaterial.ShouldUseUIMaterial(__instance.matProperties.MaskType))
        {
            __instance.layer.sharedMaterial = UIMaterial.GetMaterial();
            __instance.layer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (__instance.skin.AsBoolFast() && __instance.skin.MatchPlayerColor)
            {
                PlayerMaterial.SetColors(__instance.matProperties.ColorId, __instance.layer);
            }

            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(HatParent), nameof(HatParent.UpdateMaterial))]
public class HatParentUpdateMaterialPatch
{
    static bool Prefix(HatParent __instance)
    {
        if (UIMaterial.ShouldUseUIMaterial(__instance.matProperties.MaskType))
        {
            var front = __instance.FrontLayer;
            var back = __instance.BackLayer;
            front.sharedMaterial = UIMaterial.GetMaterial();
            back.sharedMaterial = UIMaterial.GetMaterial();
            front.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            back.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (__instance.IsLoaded && __instance.viewAsset.GetAsset().MatchPlayerColor)
            {
                PlayerMaterial.SetColors(__instance.matProperties.ColorId, front);
                PlayerMaterial.SetColors(__instance.matProperties.ColorId, back);
            }

            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.GetBodyMaterial))]
public class CosmeticsLayerGetBodyMaterialPatch
{
    static bool Prefix(CosmeticsLayer __instance, ref Material __result, [HarmonyArgument(0)] MaskType type)
    {
        if (UIMaterial.ShouldUseUIMaterial(type))
        {
            __result = UIMaterial.GetMaterial();
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.UpdateBodyMaterial))]
public class CosmeticsLayerGetBodySpriteMaskInteractionPatch
{
    static bool Prefix(CosmeticsLayer __instance)
    {
        if (UIMaterial.ShouldUseUIMaterial(__instance.bodyMatProperties.MaskType))
        {
            Material bodyMaterial = UIMaterial.GetMaterial();
            SpriteMaskInteraction bodySpriteMaskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            foreach (PlayerBodySprite playerBodySprite in __instance.bodySprites)
            {
                playerBodySprite.BodySprite.sharedMaterial = bodyMaterial;
                playerBodySprite.BodySprite.maskInteraction = bodySpriteMaskInteraction;
                foreach (SpriteRenderer spriteRenderer in playerBodySprite.LongModeParts)
                {
                    spriteRenderer.sharedMaterial = bodyMaterial;
                    spriteRenderer.maskInteraction = bodySpriteMaskInteraction;
                }
            }
            if (__instance.currentBodySprite != null)
            {
                PlayerMaterial.SetColors(__instance.bodyMatProperties.ColorId, __instance.currentBodySprite.BodySprite);
                foreach (SpriteRenderer spriteRenderer2 in __instance.currentBodySprite.LongModeParts)
                {
                    PlayerMaterial.SetColors(__instance.bodyMatProperties.ColorId, spriteRenderer2);
                }
                if (__instance.currentBodySprite != null && __instance.currentBodySprite.PettingHand != null)
                {
                    PlayerMaterial.SetColors(__instance.bodyMatProperties.ColorId, __instance.currentBodySprite.PettingHand.HandSprite);
                }
                if (__instance.currentBodySprite != null && __instance.currentBodySprite.HandHat != null)
                {
                    PlayerMaterial.SetColors(__instance.bodyMatProperties.ColorId, __instance.currentBodySprite.HandHat);
                }
            }
            return false;
        }
        return true;
    }
}


[HarmonyPatch(typeof(VisorData), nameof(VisorData.CoLoadIcon))]
public class CoLoadIconPatch
{
    public static bool Prefix(VisorData __instance, ref Il2CppSystem.Collections.IEnumerator __result, [HarmonyArgument(0)] Il2CppSystem.Action<Sprite, AddressableAsset> onLoaded)
    {
        if (!MoreCosmic.AllVisors.TryGetValue(__instance.ProductId, out var value)) return true;

        IEnumerator GetEnumerator()
        {
            var asset = new WrappedVisorAsset();
            asset.viewData = value.MyView;
            yield return asset.CoLoadAsync(null);
            VisorViewData viewData = asset.GetAsset();
            Sprite? sprite = viewData != null ? viewData.IdleFrame : null;
            onLoaded.Invoke(sprite!, asset);
            yield break;
        }
        __result = GetEnumerator().WrapToIl2Cpp();
        return false;
    }
}

[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.CoAddVisor))]
public class CoAddVisorPatch
{
    public static bool Prefix(CosmeticsCache __instance, ref Il2CppSystem.Collections.IEnumerator __result, [HarmonyArgument(0)] string visorId)
    {
        if (!MoreCosmic.AllVisors.TryGetValue(visorId, out var value)) return true;

        IEnumerator GetEnumerator()
        {
            var asset = new WrappedVisorAsset();
            asset.viewData = value.MyView;
            __instance.allCachedAssets.Add(asset.Cast<AddressableAsset<VisorViewData>>());
            yield return asset.CoLoadAsync(null);
            __instance.visors[visorId] = asset;

            asset = null;

            yield break;
        }
        __result = GetEnumerator().WrapToIl2Cpp();
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPhysics._CoClimbLadder_d__34), nameof(PlayerPhysics._CoClimbLadder_d__34.MoveNext))]
public class ClimbPatch
{
    private static void OnStartClimb(PlayerPhysics._CoClimbLadder_d__34 coroutine)
    {
        var source = coroutine.source;
        bool down = source.IsTop;
        var player = coroutine.__4__this.myPlayer;
        var cosmetics = player.cosmetics;

        if (cosmetics.visor.AsBoolFast(out var visor) && visor.visorData.AsBoolFast(out var visorData))
        {
            if (MoreCosmic.AllVisors.TryGetValue(visorData.ProductId, out var value))
            {
                if (down ? value.HasClimbDownImage : value.HasClimbUpImage) cosmetics.ToggleVisor(true);
            }
            cosmetics.ToggleVisor(true);
        }

        GameOperatorManager.Instance?.Run<PlayerClimbLadderEvent>(new(player.GetModInfo()!, !down, source.transform.position, source.Destination.transform.position));
    }

    private static void Postfix(PlayerPhysics._CoClimbLadder_d__34 __instance)
    {
        var current = __instance.__2__current;
        if (current == null) return;
        if (current.GetIl2CppType().Name != "Il2CppManagedEnumerator") return; //WalkPlayerToは上書きしているので型が変わっている
        if (!__instance.__4__this.Animations.IsPlayingClimbAnimation()) return; //再生中のアニメーションで区別する
        
        OnStartClimb(__instance);
    }
}

public static class VisibilityFixPatch
{
    public static void FixVisibility(this CosmeticsLayer __instance)
    {
        if (__instance.currentBodySprite.Type == PlayerBodyTypes.Seeker) __instance.skin.Visible = false; //Seekerはスキンを表示しない
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.ResetAnimState))]
public static class HatVisibilityFixPatch
{


    public static void Postfix(PlayerPhysics __instance)
    {
        if (NebulaGameManager.Instance == null) return;
        if (NebulaGameManager.Instance.GameState == NebulaGameStates.NotStarted) return;

        try
        {
            __instance.myPlayer.cosmetics.SetHatAndVisorIdle(__instance.myPlayer.GetModInfo()!.CurrentOutfit.outfit.ColorId);
        }
        catch (Exception ex)
        {
            MoreCosmic.LogCaughtException("HatVisibilityFixPatch", ex, true);
        }

        __instance.myPlayer.cosmetics.FixVisibility();
    }
}


[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.UpdateVisibility))]
public static class UpdateVisibilityFixPatch
{
    public static void Postfix(CosmeticsLayer __instance)
    {
        __instance.FixVisibility();
    }
}


[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.Visible), MethodType.Setter)]
public static class VisibleSetterFixPatch
{
    public static void Postfix(CosmeticsLayer __instance)
    {
        __instance.FixVisibility();
    }
}


[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.SetBodyCosmeticsVisible))]
public static class BodyVisibilityFixPatch
{
    public static void Postfix(CosmeticsLayer __instance)
    {
        __instance.FixVisibility();
    }
}

[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.EnsureInitialized))]
public class NebulaCosmeticsLayerPatch
{
    private static void Postfix(CosmeticsLayer __instance)
    {
        __instance.gameObject.GetOrAddComponent<NebulaCosmeticsLayer>();
    }
}

public enum PlayerAnimState
{
    Idle,
    Run,
    ClimbUp,
    ClimbDown,
    EnterVent,
    ExitVent
}

public class NebulaNameplate : MonoBehaviour
{
    public SpriteRenderer AdaptiveRenderer;

    static NebulaNameplate()
    {
        ClassInjector.RegisterTypeInIl2Cpp<NebulaNameplate>();
    }

    public void Awake()
    {
        var voteArea = GetComponent<PlayerVoteArea>();
        AdaptiveRenderer = Instantiate(voteArea.Background, voteArea.Background.transform);
        AdaptiveRenderer.GetComponent<PassiveButton>().enabled = false;
        if (MeetingHud.Instance.AsBoolFast())
        {
            //ゲーム内だとマスク不要
            AdaptiveRenderer.material = HatManager.Instance.PlayerMaterial;
            AdaptiveRenderer.maskInteraction = SpriteMaskInteraction.None;
        }
        else
        {
            //ゲーム外だとマスク
            AdaptiveRenderer.material = HatManager.Instance.MaskedPlayerMaterial;
            AdaptiveRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }
        AdaptiveRenderer.sprite = null;

        UpdateColor();
    }

    public void UpdateColor()
    {
        var voteArea = GetComponent<PlayerVoteArea>();
        SetColors(voteArea.PlayerId.Value, AdaptiveRenderer);
    }
}

public class NebulaCosmeticsLayer : MonoBehaviour
{
    public CosmeticsLayer MyLayer = null!;
    public PlayerAnimations? MyAnimations = null!;
    public PlayerPhysics? MyPhysics = null;
    public GamePlayer? myModPlayerCache = null;
    internal FakePlayer? fakePlayerCache = null;

    public HatData? CurrentHat;
    public VisorData? CurrentVisor;
    public CosmicHat? CurrentModHat;
    public CosmicVisor? CurrentModVisor;
    //機能的なModコスチュームのキャッシュ
    public CosmicHat? CurrentFunctionalModHatCache = null;
    public CosmicVisor? CurrentFunctionalModVisorCache = null;
    //見た目上のModコスチュームのキャッシュ
    public CosmicHat? CurrentVisualModHatCache = null;
    public CosmicVisor? CurrentVisualModVisorCache = null;

    public float HatTimer = 0f;
    public int HatFrontIndex = 0;
    public int HatBackIndex = 0;

    public float VisorTimer = 0f;
    public int VisorIndex = 0;
    public int VisorBackIndex = 0;

    private CosmicImage? lastHatFrontImage = null;
    private CosmicImage? lastHatBackImage = null;
    private CosmicImage? lastVisorImage = null;
    private CosmicImage? lastVisorBackImage = null;

    private SpriteRenderer? hatFrontExRenderer;
    private Virial.Compat.ModGameObject? hatFrontExObj;
    private SpriteRenderer? hatBackExRenderer;
    private Virial.Compat.ModGameObject? hatBackExObj;
    private SpriteRenderer? visorFrontExRenderer;
    private Virial.Compat.ModGameObject? visorFrontExObj;
    private SpriteRenderer? visorBackRenderer;
    private Virial.Compat.ModGameObject? visorBackObj;
    private SpriteRenderer? visorBackExRenderer;
    private Virial.Compat.ModGameObject? visorBackExObj;


    private Renderer[] renderersCache = null!;
    private Renderer[] bodyRenderersCache = null!;
    public SpriteRenderer? VisorBackRenderer => visorBackRenderer;
    
    public IEnumerable<SpriteRenderer> AdditionalRenderersAndMasks()
    {
        foreach (var r in AdditionalRenderers()) yield return r;
        foreach (var r in HatMaskRenderers()) yield return r;
        foreach (var r in VisorMaskRenderers()) yield return r;
    }
    public IEnumerable<SpriteRenderer> AdditionalRenderers()
    {
        foreach (var r in AdditionalHatRenderers()) yield return r;
        foreach (var r in AdditionalVisorRenderers()) yield return r;
    }
    public IEnumerable<SpriteRenderer> AdditionalHatRenderers()
    {
        if (hatFrontExRenderer.AsBoolFast()) yield return hatFrontExRenderer;
        if (hatBackExRenderer.AsBoolFast()) yield return hatBackExRenderer;
    }
    public IEnumerable<SpriteRenderer> AdditionalVisorRenderers()
    {
        if (visorBackRenderer.AsBoolFast()) yield return visorBackRenderer;
        if (visorFrontExRenderer.AsBoolFast()) yield return visorFrontExRenderer;
        if (visorBackExRenderer.AsBoolFast()) yield return visorBackExRenderer;
    }

    public IEnumerable<SpriteRenderer> MaskRenderers()
    {
        foreach (var r in HatMaskRenderers()) yield return r;
        foreach (var r in VisorMaskRenderers()) yield return r;
    }

    public IEnumerable<SpriteRenderer> HatMaskRenderers()
    {
        if (BodyHatPreMask.AsBoolFast()) yield return BodyHatPreMask;
        if (BodyHatPostMask.AsBoolFast()) yield return BodyHatPostMask;
    }

    public IEnumerable<Virial.Compat.ModGameObject> HatMaskObjects()
    {
        if (BodyHatPreMask.AsBoolFast()) yield return BodyHatPreMaskObj;
        if (BodyHatPostMask.AsBoolFast()) yield return BodyHatPostMaskObj;
    }

    public IEnumerable<SpriteRenderer> VisorMaskRenderers()
    {
        if (BodyVisorPreMask.AsBoolFast()) yield return BodyVisorPreMask;
        if (BodyVisorPostMask.AsBoolFast()) yield return BodyVisorPostMask;
    }

    public IEnumerable<Virial.Compat.ModGameObject> VisorMaskObjects()
    {
        if (BodyVisorPreMask.AsBoolFast()) yield return BodyVisorPreMaskObj;
        if (BodyVisorPostMask.AsBoolFast()) yield return BodyVisorPostMaskObj;
    }

    private bool useDefaultShader = true;//追加したRendererのマテリアルを変更する必要があるか否か調べるために使用
    private bool usePlayerShaderOnVisor = false;//追加したRendererのマテリアルを変更する必要があるか否か調べるために使用
    public PlayerAnimState LastAnimState = PlayerAnimState.Idle;

    public bool ShouldSort = false;
    public float SortingScale = 1000f;

    public bool IsExileCut { get; set; } = false;

    //Caches
    private HatParent origHat;
    private SpriteRenderer origHatFront;
    private Virial.Compat.ModGameObject? origHatFrontObj;
    private SpriteRenderer origHatBack;
    private Virial.Compat.ModGameObject? origHatBackObj;
    private VisorLayer origVisor;
    private SpriteRenderer origVisorRenderer;
    private Virial.Compat.ModGameObject? origVisorObj;

    static NebulaCosmeticsLayer()
    {
        ClassInjector.RegisterTypeInIl2Cpp<NebulaCosmeticsLayer>();
    }

    public void Awake()
    {
        ShouldSort = false;
        SortingScale = 1000f;
        renderersCache = null!;

        MyLayer = gameObject.GetComponent<CosmeticsLayer>();
        origHat = MyLayer.hat;
        origVisor = MyLayer.visor;

        if (origVisor.AsBoolFast())
        {
            MoreCosmic.NodeSyncHooks.Get(origVisor.gameObject).AddAction(() =>
            {
                FixVisor();
                return true;
            });
        }

        var bodyParent = MyLayer.normalBodySprite.BodySprite.transform.parent;
        var bodyParentParent = bodyParent.AsBoolFast() ? bodyParent.parent : null;
        if (bodyParentParent.AsBoolFast() && bodyParentParent!.gameObject.TryGetComponent<MeetingCalledAnimation>(out _))
        {
            MyLayer.gameObject.AddComponent<SortingGroup>();
        }
        else if(bodyParentParent.AsBoolFast())
        {
            SetSortingProperty(true, 10000f);
            bodyParentParent!.gameObject.AddComponent<SortingGroup>();
        }
        else
        {
            bodyParent.gameObject.AddComponent<SortingGroup>();
        }

        try
        {
            (SpriteRenderer, Virial.Compat.ModGameObject) SetUpMaskRenderer(string name, Shader shader, Transform parent)
            {
                var mask = UnityHelper.CreateObject<SpriteRenderer>(name, parent, Vector3.zero);
                mask.material = new(shader);
                mask.material.renderQueue = 3000;
                var modGameObj = mask.ModGameObject(true);
                modGameObj.SetActive(false);
                return (mask, modGameObj);
            }
            (BodyHatPreMask, BodyHatPreMaskObj) = SetUpMaskRenderer("BodyPreMask", NebulaAsset.CostumeMaskPreShader, origHat.transform);
            (BodyHatPostMask, BodyHatPostMaskObj) = SetUpMaskRenderer("BodyPostMask", NebulaAsset.CostumeMaskPostShader, origHat.transform);
            (BodyVisorPreMask, BodyVisorPreMaskObj) = SetUpMaskRenderer("BodyPreMask", NebulaAsset.CostumeMaskPreShader, origVisor.transform);
            (BodyVisorPostMask, BodyVisorPostMaskObj) = SetUpMaskRenderer("BodyPostMask", NebulaAsset.CostumeMaskPostShader, origVisor.transform);

            //PoolablePlayer相手には取得できない
            if (transform.parent.AsBoolFast(out var parent) && parent.parent.AsBoolFast(out var parentParent))
            {
                MyAnimations = parentParent.GetComponentInChildren<PlayerAnimations>();
                parentParent.TryGetComponent<PlayerPhysics>(out MyPhysics);
            }

            if (origHat.AsBoolFast())
            {
                origHatFront = origHat.FrontLayer;
                origHatFrontObj = origHatFront.ModGameObject();
                origHatBack = origHat.BackLayer;
                origHatBackObj = origHatBack.ModGameObject();

                hatFrontExRenderer = Instantiate(origHatFront, origHatFront.transform);
                hatFrontExObj = hatFrontExRenderer.ModGameObject();
                hatFrontExObj.LocalPosition = new(0f, 0f, 0f);
                hatFrontExObj.LocalEulerAngles = new(0f, 0f, 0f);

                hatBackExRenderer = Instantiate(origHatBack, origHatBack.transform);
                hatBackExObj = hatBackExRenderer.ModGameObject();
                hatBackExObj.LocalPosition = new(0f, 0f, 0f);
                hatBackExObj.LocalEulerAngles = new(0f, 0f, 0f);

                /*
                bodyMaskByHat = UnityHelper.CreateObject<SpriteMask>("MaskByHat", bodyParent, Vector3.zero);
                bodyMaskByHat.gameObject.AddComponent<SortingGroupOrderFixer>().Initialize(bodyMaskByHat, 5000);
                */
            }

            if (origVisor.AsBoolFast())
            {
                origVisorRenderer = origVisor.Image;
                origVisorObj = origVisorRenderer.ModGameObject();

                visorBackRenderer = UnityHelper.CreateObject<SpriteRenderer>("Back", origVisorRenderer.transform, new(0f, 0f, 1f));
                visorBackObj = visorBackRenderer.ModGameObject();
                visorBackRenderer.size = origVisorRenderer.size;
                visorBackObj.LocalPosition = new(0f, 0f, 0f);
                visorBackObj.LocalEulerAngles = new(0f, 0f, 0f);

                visorFrontExRenderer = Instantiate(visorBackRenderer, origVisorRenderer.transform);
                visorFrontExObj = visorFrontExRenderer.ModGameObject();
                visorFrontExObj.LocalPosition = new(0f, 0f, 0f);
                visorFrontExObj.LocalEulerAngles = new(0f, 0f, 0f);

                visorBackExRenderer = Instantiate(visorBackRenderer, visorBackRenderer.transform);
                visorBackExObj = visorBackExRenderer.ModGameObject();
                visorBackExObj.LocalPosition = new(0f, 0f, 0f);
                visorBackExObj.LocalEulerAngles = new(0f, 0f, 0f);

                /*
                bodyMaskByVisor = UnityHelper.CreateObject<SpriteMask>("MaskByVisor", bodyParent, Vector3.zero);
                bodyMaskByVisor.gameObject.AddComponent<SortingGroupOrderFixer>().Initialize(bodyMaskByVisor, 10000);
                */
            }

            useDefaultShader = true;
            usePlayerShaderOnVisor = false;

            GetComponentsInChildren<SpriteRenderer>().Do(r =>
            {
                r.sortingGroupOrder = 0;
                r.sortingOrder = 0;
            });
        }
        catch (Exception ex)
        {
            MoreCosmic.LogCaughtException("SetUpAsMeetingMask", ex, true);
        }
    }

    public void SetUpAsMeetingMask()
    {
        if (BodyHatPostMask != null) BodyHatPostMask.material = new(NebulaAsset.CostumeMaskPostJustPosShader);
        if (BodyVisorPostMask != null) BodyVisorPostMask.material = new(NebulaAsset.CostumeMaskPostJustPosShader);
    }

    public SpriteRenderer BodyHatPreMask = null!, BodyHatPostMask = null!;
    private Virial.Compat.ModGameObject BodyHatPreMaskObj = null!, BodyHatPostMaskObj;
    public SpriteRenderer BodyVisorPreMask = null!, BodyVisorPostMask = null!;
    private Virial.Compat.ModGameObject BodyVisorPreMaskObj = null!, BodyVisorPostMaskObj;
    public bool IsDead => GetModPlayer()?.IsDead ?? (MyPhysics.AsBoolFast() && MyPhysics!.myPlayer.Data.AsBoolFast(out var data) && data.IsDead) || (fakePlayerCache?.IsDead ?? false);
    public bool IsGamePlayer => GetModPlayer() != null || IsFakePlayer;
    public bool IsFakePlayer => fakePlayerCache != null;
    private bool requiredUpdate = false;

    private bool requiredAction = false;
    public bool RejectZOrdering = false;
    public bool ZOrdering => !MyPhysics.AsBoolFast() && !RejectZOrdering;
    private CosmeticsOrder Order = new();
    private struct CosmeticsOrder
    {
        public int BaseOrder = 1000;

        public int HatFrontDefault => BaseOrder + 20;
        public int HatFrontSkinny => BaseOrder + 11;
        public int HatBackDefault => BaseOrder - 20;
        public int VisorFrontDefault => BaseOrder + 30;
        public int VisorFrontBehindHat => BaseOrder + 15;
        public int VisorBackDefault => BaseOrder - 11;
        public int VisorBackBackmost => BaseOrder - 30;

        private int? customHatFront = null;
        private int? customHatBack = null;
        private bool useSkinnyHat = false;
        private bool useBehindHatVisor = false;
        private bool useBackmostBackVisor = false;
        public int HatFront => customHatFront ?? (useSkinnyHat ? HatFrontSkinny : HatFrontDefault);
        public int HatFrontExDiff = 1;
        public int HatFrontEx => HatFront + HatFrontExDiff;
        public int HatBack => customHatBack ?? HatBackDefault;
        public int HatBackExDiff = 1;
        public int HatBackEx => HatBack + HatBackExDiff;
        public int VisorFront => useBehindHatVisor ? VisorFrontBehindHat : VisorFrontDefault;
        public int VisorFrontExDiff = 1;
        public int VisorFrontEx => VisorFront + VisorFrontExDiff;
        public int VisorBack => useBackmostBackVisor ? VisorBackBackmost : VisorBackDefault;
        public int VisorBackExDiff = 1;
        public int VisorBackEx => VisorBack + VisorBackExDiff;
        public int Body => BaseOrder;
        public int BodyPreMask => Body - 9;
        public int BodyPostMask => Body + 9;
        public int Skin => BaseOrder + 15;

        public void ResetHatToDefault()
        {
            customHatFront = null;
            customHatBack = null;
        }
        public void CustomHatOrder(int front, int back)
        {
            customHatFront = front;
            customHatBack = back;
        }
        public void UpdateHatSetting(bool skinny)
        {
            useSkinnyHat = skinny;
        }
        public void UpdateVisorSetting(bool behindHat, bool backmostBack)
        {
            useBehindHatVisor = behindHat;
            useBackmostBackVisor = backmostBack;
        }
        public CosmeticsOrder() { }
    }

    static private Image buttonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.CostumeButton.png", 115f);
    public GamePlayer? GetModPlayer()
    {
        if (myModPlayerCache != null) return myModPlayerCache;

        if (fakePlayerCache != null)
        {
            return (fakePlayerCache as IPlayerlike).RealPlayer;
        }

        if (myModPlayerCache == null && NebulaGameManager.Instance != null && MyPhysics.AsBoolFast() && MyPhysics!.myPlayer.AsBoolFast(out var myPlayer))
        {
            myModPlayerCache = NebulaGameManager.Instance.GetPlayer(myPlayer.PlayerId);
            if (myModPlayerCache?.AmOwner ?? false)
            {
                //自身のGamePlayerを入手したとき
                var actionButton = new ModAbilityButtonImpl(isLeftSideButton: true);
                actionButton.RegisterPermanently();
                actionButton.SetSprite(buttonSprite.GetSprite());
                actionButton.Availability = (button) => !requiredAction;
                actionButton.Visibility = (button) => !myModPlayerCache.IsDead && ((CurrentFunctionalModHatCache ?? CurrentModHat)?.OnButton != null || (CurrentFunctionalModVisorCache ?? CurrentModVisor)?.OnButton != null);
                actionButton.OnClick = (button) =>
                {
                    requiredAction = true;
                };
                actionButton.SetLabel("costume");
            }
        }
        return myModPlayerCache;
    }
    public void RequireUpdateMaterial()
    {
        requiredUpdate = true;
    }
    public void LateUpdate()
    {
        bool isDead = IsDead;
        var modPlayer = GetModPlayer();

        bool hatIsActive = origHat.AsBoolFast(out var hat);
        if (hatIsActive) hat.transform.SetLocalZ(0f);

        //内部的なコスチュームの変化に追随する。
        if (hatIsActive && hat.Hat.AsBoolFast(out var hatData) && !CurrentHat.EqualsFast(hatData))
        {
            CurrentHat = hatData;
            MoreCosmic.AllHats.TryGetValue(CurrentHat.ProductId, out CurrentModHat);
            HatFrontIndex = HatBackIndex = 0;
        }

        bool visorIsActive = origVisor.AsBoolFast(out var visor);
        if (visorIsActive && visor.visorData.AsBoolFast(out var visorData) && !CurrentVisor.EqualsFast(visorData))
        {
            CurrentVisor = visorData;
            MoreCosmic.AllVisors.TryGetValue(visor.visorData.ProductId, out CurrentModVisor);
            VisorIndex = VisorBackIndex = 0;
        }

        //現在のアニメーションを取得する。
        LastAnimState = PlayerAnimState.Idle;
        bool flip = MyLayer.FlipX;

        if (MyAnimations.AsBoolFast())
        {
            var current = MyAnimations!.Animator.m_currAnim;
            var group = MyAnimations!.group;
            if (current.EqualsFast(group.ClimbUpAnim))
                LastAnimState = PlayerAnimState.ClimbUp;
            else if (current.EqualsFast(group.ClimbDownAnim))
                LastAnimState = PlayerAnimState.ClimbDown;
            else if (current.EqualsFast(group.RunAnim))
                LastAnimState = PlayerAnimState.Run;
            else if (current.EqualsFast(group.EnterVentAnim))
                LastAnimState = PlayerAnimState.EnterVent;
            else if (current.EqualsFast(group.ExitVentAnim))
                LastAnimState = PlayerAnimState.ExitVent;
        }

        void SetImage(ref CosmicImage? current, CosmicImage? normal, CosmicImage? flipped)
        {
            current = (flip ? flipped : normal) ?? normal ?? flipped ?? current;
        }

        void SetMaterial(Material material, Properties properties, params SpriteRenderer[] renderers)
        {
            if (UIMaterial.ShouldUseUIMaterial(properties.MaskType)) material = UIMaterial.GetMaterial();
            renderers.Do(r =>
            {
                r.material = material;
                r.material.SetInt(MaskLayer, properties.MaskLayer);
                r.maskInteraction = properties.MaskType switch { UIMaterial.SpecialMaskType => SpriteMaskInteraction.VisibleInsideMask, MaskType.SimpleUI => SpriteMaskInteraction.VisibleInsideMask, MaskType.Exile => SpriteMaskInteraction.VisibleOutsideMask, _ => SpriteMaskInteraction.None };
            });
            if (properties.MaskLayer <= 0) renderers.Do(r => SetMaskLayerBasedOnLocalPlayer(r, properties.IsLocalPlayer));
        }


        T CheckAndUpdateCache<T>(T orig, ref T? cache, string? id, Func<string, string> productIdConverter, Func<string, T> itemProvider) where T : CustomCosmicItem
        {
            if (id != null)
            {
                if (id != cache?.Id) cache = itemProvider(productIdConverter(id));
                if (cache != null) return cache;
            }
            else
            {
                cache = null;
            }
            return orig;
        }

        float normalizedAnimTime = 0;
        if(MyAnimations.AsBoolFast()) normalizedAnimTime = MyAnimations.Animator.NormalizedTime;

        var currentBodyType =MyLayer.bodyType;
        var zSpacing = MyLayer.zIndexSpacing;

        //Modハット
        if (CurrentModHat != null)
        {
            //機能的なハットを得る
            var functionalHat = CurrentModHat;
            var functionalHatId = GetModPlayer()?.CurrentOutfit.HatArgument;
            functionalHat = CheckAndUpdateCache(functionalHat, ref CurrentFunctionalModHatCache, functionalHatId, CosmicHat.IdToProductId, pi => MoreCosmic.AllHats.TryGetValue(pi, out var h) ? h : null!);

            //見た目上のハットを得る
            var visualHat = functionalHat;
            string? visualHatId = null;
            if (AmongUsLLImpl.TryGetShipStatus(out var ship) && AmongUsUtil.InAnySab) visualHatId = (AmongUsUtil.InCommSab ? functionalHat.CommSabAlternative ?? functionalHat.SabotageAlternative : functionalHat.SabotageAlternative)?.Costume;
            if (currentBodyType == PlayerBodyTypes.Seeker && functionalHat.SeekerAlternative != null) visualHatId = functionalHat.SeekerAlternative?.Costume;
            if (currentBodyType == PlayerBodyTypes.Long && functionalHat.LongNeckAlternative != null) visualHatId = functionalHat.LongNeckAlternative?.Costume;
            if (isDead && functionalHat.GhostAlternative != null) visualHatId = functionalHat.GhostAlternative?.Costume;
            visualHat = CheckAndUpdateCache(visualHat, ref CurrentVisualModHatCache, visualHatId, CosmicHat.IdToProductId, pi => MoreCosmic.AllHats.TryGetValue(pi, out var h) ? h : null!);

            //表示する画像の選定
            CosmicImage? frontImage = null;
            CosmicImage? backImage = null;

            if (!visualHat.SeekerCostume && currentBodyType == PlayerBodyTypes.Seeker)
            {
                //シーカー着用不可かつ現在シーカーであるならばなにもしない
            }
            else if (!visualHat.LongNeckCostume && currentBodyType == PlayerBodyTypes.Long)
            {
                //長い首モードで着用不可かつ現在長い首であるならばなにもしない
            }else if (IsExileCut)
            {
                //追放シーン
                SetImage(ref frontImage, visualHat.Main, visualHat.Flip);
                SetImage(ref backImage, visualHat.Back, visualHat.BackFlip);

                SetImage(ref frontImage, visualHat.Exile, visualHat.Exile);
                SetImage(ref backImage, visualHat.ExileBack, visualHat.ExileBack);
            }
            else
            {
                if (LastAnimState is not PlayerAnimState.ClimbUp and not PlayerAnimState.ClimbDown)
                {
                    SetImage(ref frontImage, visualHat.Main, visualHat.Flip);
                    SetImage(ref backImage, visualHat.Back, visualHat.BackFlip);
                }

                switch (LastAnimState)
                {
                    case PlayerAnimState.Run:
                        SetImage(ref frontImage, visualHat.Move, visualHat.MoveFlip);
                        SetImage(ref backImage, visualHat.MoveBack, visualHat.MoveBackFlip);
                        break;
                    case PlayerAnimState.ClimbUp:
                        SetImage(ref frontImage, visualHat.Climb, visualHat.ClimbFlip);
                        backImage = null;
                        break;
                    case PlayerAnimState.ClimbDown:
                        SetImage(ref frontImage, visualHat.Climb, visualHat.ClimbFlip);
                        SetImage(ref frontImage, visualHat.ClimbDown, visualHat.ClimbDownFlip);

                        SpriteAnimNodeSync? spriteAnimNodeSync = hatIsActive ? (hat.SpriteSyncNode ?? hat.GetComponent<SpriteAnimNodeSync>()) : null;
                        if (spriteAnimNodeSync.AsBoolFast()) spriteAnimNodeSync!.NodeId = 0;

                        backImage = null;
                        break;
                    case PlayerAnimState.EnterVent:
                        SetImage(ref frontImage, visualHat.EnterVent, visualHat.EnterVentFlip);
                        SetImage(ref backImage, visualHat.EnterVentBack, visualHat.EnterVentBackFlip);
                        break;
                    case PlayerAnimState.ExitVent:
                        SetImage(ref frontImage, visualHat.ExitVent, visualHat.ExitVentFlip);
                        SetImage(ref backImage, visualHat.ExitVentBack, visualHat.ExitVentBackFlip);
                        break;
                }
            }

            //タイマーの更新
            HatTimer -= FastMethods.GetDeltaTimeFast();
            if (HatTimer < 0f)
            {
                HatTimer = 1f / (float)visualHat.GetFPS(HatFrontIndex, frontImage);
                HatBackIndex++;
                HatFrontIndex++;
            }


            //インデックスの調整
            if ((frontImage?.AnimSync ?? 0) > 0 && MyAnimations.AsBoolFast())
            {
                var length = frontImage!.GetLength();
                var animSync = frontImage.AnimSync;

                HatFrontIndex = (int)((normalizedAnimTime % animSync) / animSync * (float)length) % length;
            }
            else
                HatFrontIndex %= frontImage?.GetLength() ?? 1;

            if ((backImage?.AnimSync ?? 0) > 0 && MyAnimations.AsBoolFast())
            {
                var length = backImage!.GetLength();
                var animSync = backImage.AnimSync;
                HatBackIndex = (int)((normalizedAnimTime % animSync) / animSync * (float)length) % length;
            }
            else
                HatBackIndex %= backImage?.GetLength() ?? 1;
            
            if (lastHatFrontImage != frontImage && (frontImage?.RequirePlayFirstState ?? true)) HatFrontIndex = 0;
            if (lastHatBackImage != backImage && (backImage?.RequirePlayFirstState ?? true)) HatBackIndex = 0;
            if (isDead && !(visualHat?.DoAnimationIfDead ?? true)) HatFrontIndex = HatBackIndex = 0;

            lastHatFrontImage = frontImage;
            lastHatBackImage = backImage;

            origHatFront.sprite = frontImage?.GetSprite(HatFrontIndex) ?? null;
            origHatBack.sprite = backImage?.GetSprite(HatBackIndex) ?? null;

            origHatFront.enabled = true;
            origHatBack.enabled = true;

            //追加レイヤー
            var frontHasExImage = frontImage?.HasExImage ?? false;
            hatFrontExObj!.SetActive(frontHasExImage);
            if (frontHasExImage) hatFrontExRenderer!.sprite = frontImage?.GetExSprite(HatFrontIndex) ?? null;

            var backHasExImage = backImage?.HasExImage ?? false;
            hatBackExObj!.SetActive(backHasExImage);
            if (backHasExImage) hatBackExRenderer!.sprite = backImage?.GetExSprite(HatBackIndex) ?? null;

            //マスク
            var hasMask = frontImage?.HasMask ?? false;
            if (hasMask)
            {
                foreach (var mask in HatMaskRenderers())
                {
                    mask.sprite = frontImage!.GetMaskSprite(HatFrontIndex);
                }
            }
            foreach(var maskObj in HatMaskObjects())
            {
                maskObj.SetActive(hasMask);
            }

            if (ZOrdering)
            {
                origHatFrontObj!.SetLocalZ(zSpacing * (visualHat.IsSkinny ? -1f : -3f));
                origHatBackObj!.SetLocalZ(zSpacing * 1f);
                hatFrontExObj!.SetLocalZ(zSpacing * (frontImage?.ExIsFront ?? false ? -0.125f : 0.125f));
                hatBackExObj!.SetLocalZ(zSpacing * (backImage?.ExIsFront ?? false ? -0.125f : 0.125f));
            }


            Order.UpdateHatSetting(visualHat?.IsSkinny ?? false);
            Order.HatFrontExDiff = frontImage?.ExIsFront ?? false ? 1 : -1;
            Order.HatBackExDiff = backImage?.ExIsFront ?? false ? 1 : -1;
        }
        else if (hat != null)
        {
            if (ZOrdering)
            {
                Order.ResetHatToDefault();
            }
            else
            {
                origHatFrontObj!.SetLocalZ(zSpacing * -3f);
            }

            hatFrontExObj!.SetActive(false);
            hatBackExObj!.SetActive(false);

            foreach (var mask in HatMaskObjects()) mask.SetActive(false);

            CurrentFunctionalModHatCache = null;
        }

        CosmicVisor? currentVisualVisor = null;
        if (CurrentModVisor != null)
        {
            //機能的なバイザーを得る
            var functionalVisor = CurrentModVisor;
            var functionalVisorId = GetModPlayer()?.CurrentOutfit.VisorArgument;
            functionalVisor = CheckAndUpdateCache(functionalVisor, ref CurrentFunctionalModVisorCache, functionalVisorId, CosmicVisor.IdToProductId, pi => MoreCosmic.AllVisors.TryGetValue(pi, out var v) ? v : null!);

            //見た目上のバイザーを得る
            var visualVisor = functionalVisor;
            string? visualVisorId = null;
            if (AmongUsLLImpl.TryGetShipStatus(out var ship) && AmongUsUtil.InAnySab) visualVisorId = (AmongUsUtil.InCommSab ? functionalVisor.CommSabAlternative ?? functionalVisor.SabotageAlternative : functionalVisor.SabotageAlternative)?.Costume;
            if (currentBodyType == PlayerBodyTypes.Seeker && functionalVisor.SeekerAlternative != null) visualVisorId = functionalVisor.SeekerAlternative?.Costume;
            if (currentBodyType == PlayerBodyTypes.Long && functionalVisor.LongNeckAlternative != null) visualVisorId = functionalVisor.LongNeckAlternative?.Costume;
            if (isDead && functionalVisor.GhostAlternative != null) visualVisorId = functionalVisor.GhostAlternative?.Costume;
            visualVisor = CheckAndUpdateCache(visualVisor, ref CurrentVisualModVisorCache, visualVisorId, CosmicVisor.IdToProductId, pi => MoreCosmic.AllVisors.TryGetValue(pi, out var v) ? v : null!);
            currentVisualVisor = visualVisor;

            //表示する画像の選定
            CosmicImage? image = null;
            CosmicImage? backImage = null;

            if (LastAnimState is not PlayerAnimState.ClimbUp and not PlayerAnimState.ClimbDown)
            {
                SetImage(ref image, visualVisor.Main, visualVisor.Flip);
                SetImage(ref backImage, visualVisor.Back, visualVisor.BackFlip);
            }
            switch (LastAnimState)
            {
                case PlayerAnimState.Run:
                    SetImage(ref image, visualVisor.Move, visualVisor.MoveFlip);
                    SetImage(ref backImage, visualVisor.MoveBack, visualVisor.MoveBackFlip);
                    break;
                case PlayerAnimState.EnterVent:
                    SetImage(ref image, visualVisor.EnterVent, visualVisor.EnterVentFlip);
                    SetImage(ref backImage, visualVisor.EnterVentBack, visualVisor.EnterVentBackFlip);
                    break;
                case PlayerAnimState.ExitVent:
                    SetImage(ref image, visualVisor.ExitVent, visualVisor.ExitVentFlip);
                    SetImage(ref backImage, visualVisor.ExitVentBack, visualVisor.ExitVentBackFlip);
                    break;
                case PlayerAnimState.ClimbUp:
                    SetImage(ref image, visualVisor.Climb, visualVisor.ClimbFlip);
                    break;
                case PlayerAnimState.ClimbDown:
                    SetImage(ref image, visualVisor.Climb, visualVisor.ClimbFlip);
                    SetImage(ref image, visualVisor.ClimbDown, visualVisor.ClimbDownFlip);
                    break;
            }

            //タイマーの更新
            VisorTimer -= FastMethods.GetDeltaTimeFast();
            if (VisorTimer < 0f)
            {
                VisorTimer = 1f / (float)visualVisor.GetFPS(VisorIndex, image);
                VisorIndex++;
                VisorBackIndex++;
            }

            //インデックスの調整
            if ((image?.AnimSync ?? 0) > 0 && MyAnimations.AsBoolFast())
            {
                var length = image!.GetLength();
                var animSync = image.AnimSync;
                VisorIndex = (int)((normalizedAnimTime % animSync) / animSync * (float)length) % length;
            }
            else
                VisorIndex %= image?.GetLength() ?? 1;

            if ((backImage?.AnimSync ?? 0) > 0 && MyAnimations.AsBoolFast())
            {
                var length = backImage!.GetLength();
                var animSync = backImage.AnimSync;
                VisorBackIndex = (int)((normalizedAnimTime % animSync) / animSync * (float)length) % length;
            }
            else
                VisorBackIndex %= backImage?.GetLength() ?? 1;

            if (lastVisorImage != image && (image?.RequirePlayFirstState ?? true)) VisorIndex = 0;
            if (lastVisorBackImage != backImage && (backImage?.RequirePlayFirstState ?? true)) VisorBackIndex = 0;
            if (isDead && !(visualVisor?.DoAnimationIfDead ?? true)) VisorIndex = VisorBackIndex = 0;
            lastVisorImage = image;
            lastVisorBackImage = backImage;

            origVisorRenderer.sprite = image?.GetSprite(VisorIndex) ?? null;
            visorBackObj!.SetActive(true);
            visorBackRenderer!.sprite = backImage?.GetSprite(VisorBackIndex) ?? null;

            //追加レイヤー
            var frontHasExImage = image?.HasExImage ?? false;
            visorFrontExObj!.SetActive(frontHasExImage);
            visorFrontExRenderer!.sprite = image?.GetExSprite(VisorIndex) ?? null;

            var backHasExImage = backImage?.HasExImage ?? false;
            visorBackExObj!.SetActive(backImage?.HasExImage ?? false);
            visorBackExRenderer!.sprite = backImage?.GetExSprite(VisorBackIndex) ?? null;

            //マスク
            var hasMask = image?.HasMask ?? false;
            if (hasMask)
            {
                foreach (var mask in VisorMaskRenderers())
                {
                    mask.sprite = image!.GetMaskSprite(VisorIndex);
                }
            }
            foreach(var maskObj in VisorMaskObjects())
            {
                maskObj.SetActive(hasMask);
            }

            if (ZOrdering)
            {
                float frontZ = zSpacing * (visualVisor!.BehindHat ? -2f : -4f);
                origVisorObj!.SetLocalZ(frontZ);
                visorBackObj.SetLocalZ(-frontZ + zSpacing * (visualVisor.BackmostBack ? 1.5f : 0.5f)); //背景は前面の子なので、位置関係の計算に注意

                visorFrontExObj.SetLocalZ(zSpacing * (image?.ExIsFront ?? false ? -0.125f : 0.125f));
                visorBackExObj.SetLocalZ(zSpacing * (backImage?.ExIsFront ?? false ? -0.125f : 0.125f));
            }

            Order.UpdateVisorSetting(visualVisor!.BehindHat, visualVisor!.BackmostBack);
            Order.VisorFrontExDiff = image?.ExIsFront ?? false ? 1 : -1;
            Order.VisorBackExDiff = backImage?.ExIsFront ?? false ? 1 : -1;
        }
        else if (visorIsActive)
        {
            origVisorObj!.SetLocalZ(zSpacing * (visor.visorData?.behindHats ?? false ? -2f : -4f));

            visorBackObj!.SetActive(false);
            visorFrontExObj!.SetActive(false);
            visorBackExObj!.SetActive(false);

            CurrentFunctionalModVisorCache = null;

            foreach (var mask in VisorMaskObjects()) mask.SetActive(false);
        }

        var shouldUseDefault = !(MyLayer.bodyMatProperties.MaskType is MaskType.ComplexUI or MaskType.ScrollingUI);
        var shouldUsePlayerVisor = currentVisualVisor?.Adaptive ?? false;
        if (shouldUseDefault != useDefaultShader || shouldUsePlayerVisor != usePlayerShaderOnVisor || requiredUpdate)
        {
            useDefaultShader = shouldUseDefault;
            usePlayerShaderOnVisor = shouldUsePlayerVisor;
            requiredUpdate = false;

            Material exShader = shouldUseDefault ? HatManager.Instance.DefaultShader : HatManager.Instance.MaskedMaterial;
            Material visorShader = shouldUsePlayerVisor ? shouldUseDefault ? HatManager.Instance.PlayerMaterial : HatManager.Instance.MaskedPlayerMaterial : exShader;

            if (origHat.AsBoolFast()) SetMaterial(exShader, origHat.matProperties, [hatFrontExRenderer!, hatBackExRenderer!]);
            if (origVisor.AsBoolFast())
            {
                SetMaterial(exShader, origVisor.matProperties, [visorFrontExRenderer!, visorBackExRenderer!]);
                SetMaterial(visorShader, MyLayer.visor.matProperties, [visorBackRenderer!]);
                SetColors(MyLayer.ColorId, visorBackRenderer);
            }
        }

        AdditionalRenderersAndMasks().Do(r => {
            r.flipX = MyLayer.FlipX;
            r.enabled = MyLayer.visible;
            });

        if (requiredAction)
        {
            requiredAction = false;
            using (RPCRouter.CreateSection("CostumeAction"))
            {
                var hatAction = (CurrentFunctionalModHatCache ?? CurrentModHat)?.OnButton;
                if (hatAction != null) MoreCosmic.RpcUpdateHatArgument(modPlayer!.CurrentOutfit.Id, hatAction.Costume);

                var visorAction = (CurrentFunctionalModVisorCache ?? CurrentModVisor)?.OnButton;
                if (visorAction != null) MoreCosmic.RpcUpdateVisorArgument(modPlayer!.CurrentOutfit.Id, visorAction.Costume);
            }
        }

        if (ZOrdering)
        {
            if (BodyHatPreMask.AsBoolFast()) BodyHatPreMaskObj.SetLocalZ(zSpacing * 0.125f);
            if (BodyHatPostMask.AsBoolFast()) BodyHatPostMaskObj.SetLocalZ(zSpacing * -0.125f);
            if (BodyVisorPreMask.AsBoolFast()) BodyVisorPreMaskObj.SetLocalZ(zSpacing * 0.125f);
            if (BodyVisorPostMask.AsBoolFast()) BodyVisorPostMaskObj.SetLocalZ(0.001f/*zSpacing * -0.125f*/);
        }

        UpdateZ();
    }

    /// <summary>
    /// SortingOrderとSortingGroupOrderに違いをつけたい場合はここで差を設定します。
    /// </summary>
    /// <param name="diff"></param>
    public void SetGroupOrderDiff(int? diff = null) => groupOrderDiff = diff;
    private int? groupOrderDiff = null;
    void UpdateZ()
    {
        try
        {
            bool useDiff = groupOrderDiff.HasValue;

            if(MyLayer.AsBoolFast())
            {
                if (MyLayer.currentBodySprite != null && MyLayer.currentBodySprite.BodySprite.AsBoolFast()) MyLayer.currentBodySprite.BodySprite.SetBothOrder(Order.Body, groupOrderDiff, useDiff);
                MyLayer.skin.layer.SetBothOrder(Order.Skin, groupOrderDiff, useDiff);
                origHatFront.SetBothOrder(Order.HatFront, groupOrderDiff, useDiff);
                origHatBack.SetBothOrder(Order.HatBack, groupOrderDiff, useDiff);
                origVisorRenderer.SetBothOrder(Order.VisorFront, groupOrderDiff, useDiff);
            }
            hatFrontExRenderer?.SetBothOrder(Order.HatFrontEx, groupOrderDiff, useDiff);
            hatBackExRenderer?.SetBothOrder(Order.HatBackEx, groupOrderDiff, useDiff);
            visorFrontExRenderer?.SetBothOrder(Order.VisorFrontEx, groupOrderDiff, useDiff);
            visorBackRenderer?.SetBothOrder(Order.VisorBack, groupOrderDiff, useDiff);
            visorBackExRenderer?.SetBothOrder(Order.VisorBackEx, groupOrderDiff, useDiff);

            BodyHatPreMask?.SetBothOrder(Order.BodyPreMask, groupOrderDiff, useDiff);
            BodyHatPostMask?.SetBothOrder(Order.BodyPostMask, groupOrderDiff, useDiff);
            BodyVisorPreMask?.SetBothOrder(Order.BodyPreMask, groupOrderDiff, useDiff);
            BodyVisorPostMask?.SetBothOrder(Order.BodyPostMask, groupOrderDiff, useDiff);
        }
        catch (Exception ex)
        {
            MoreCosmic.LogCaughtException("UpdateZ", ex, true);
        }
        /*
        if (!ZOrdering)
        {
            MyLayer.currentBodySprite.BodySprite.SetBothOrder(Order.Body);
            MyLayer.skin.layer.SetBothOrder(Order.Skin);
            MyLayer.hat.FrontLayer.SetBothOrder(Order.HatFront);
            hatFrontExRenderer?.SetBothOrder(Order.HatFrontEx);
            MyLayer.hat.BackLayer.SetBothOrder(Order.HatBack);
            hatBackExRenderer?.SetBothOrder(Order.HatBackEx);
            MyLayer.visor.Image.SetBothOrder(Order.VisorFront);
            visorFrontExRenderer?.SetBothOrder(Order.VisorFrontEx);
            visorBackRenderer?.SetBothOrder(Order.VisorBack);
            visorBackExRenderer?.SetBothOrder(Order.VisorBackEx);
        }
        else if (ShouldSort)
        {
            if (renderersCache == null) renderersCache = transform.GetComponentsInChildren<Renderer>().Concat(AdditionalRenderers()).ToArray();
            if (bodyRenderersCache == null) bodyRenderersCache = MyLayer.bodySprites.ToArray().Select(r => r.BodySprite.CastFast<Renderer>()).ToArray();

            foreach (var renderer in renderersCache)
            {
                var z = 0f;
                var t = renderer.transform;
                if (t.GetInstanceID() != transform.GetInstanceID())
                {
                    z -= t.localPosition.z;
                    t = t.parent;
                    if (t == null) break;
                }

                int order = (int)(z * SortingScale) + SortingBaseOrder;
                renderer.sortingOrder = order;
                renderer.sortingGroupOrder = order;
            }

            foreach (var renderer in bodyRenderersCache)
            {
                int order = SortingBaseOrder;
                renderer.sortingOrder = order;
                renderer.sortingGroupOrder = order;
            }
        }
        */
    }

    public void SetSortingProperty(bool shouldSort, float sortingScale, int? sortingBaseOrder = null)
    {
        ShouldSort = shouldSort;
        SortingScale = sortingScale;
        if (sortingBaseOrder.HasValue) Order.BaseOrder = sortingBaseOrder.Value;
    }

    public void FixVisor()
    {
        if (CurrentModVisor?.Fixed ?? false)
        {
            if (LastAnimState is PlayerAnimState.EnterVent or PlayerAnimState.ExitVent) return;
            var z = origVisorObj!.LocalPosition.z;
            origVisorObj.LocalPosition = new(MyLayer.FlipX ? 0.04f : -0.04f, 0.575f, z);
        }
    }
}


[HarmonyPatch(typeof(SpriteAnimNodeSync), nameof(SpriteAnimNodeSync.LateUpdate))]
public class SpriteAnimNodeSyncUpdatePatch
{
    public static void Postfix(SpriteAnimNodeSync __instance)
    {
        if (MoreCosmic.NodeSyncHooks.TryGet(__instance.gameObject, out var found)) found.Update();
    }
}

[HarmonyPatch]
public static class TabEnablePatch
{
    public static TMP_Text textTemplate = null!;

    private static float headerSize = 0.8f;
    private static float headerX = 0.85f;
    private static float inventoryZ = -2f;

    private static List<TMP_Text> customTexts = [];

    private static IDividedSpriteLoader additionalIconSprite = DividedSpriteLoader.FromResource("Nebula.Resources.CostumeIcon.png", 100f, 3, 1);

    public static void SetUpTab<ItemTab, VanillaItem, ModItem>(ItemTab __instance, VanillaItem emptyItem, IEnumerable<(VanillaItem, ModItem?)> items, Func<VanillaItem> defaultProvider, Action<VanillaItem> selector, Action<VanillaItem, ColorChip>? chipSetter = null, bool allowSubItems = true) where ItemTab : InventoryTab where ModItem : CustomCosmicGenericItem<ModItem, VanillaItem> where VanillaItem : CosmeticData
    {
        Helpers.RefreshMemory();

        List<ColorChip> subItems = [];

        items = items.Where(tuple => tuple.Item2?.ShowOnWardrobe ?? true).ToArray();

        textTemplate = __instance.transform.FindChild("Text").gameObject.GetComponent<TMP_Text>();

        TMP_Text subItemsText = null!;
        if (allowSubItems)
        {
            subItemsText = UnityEngine.Object.Instantiate(textTemplate, __instance.transform);
            subItemsText.GetComponent<TextTranslatorTMP>().enabled = false;

            subItemsText.transform.localPosition = new Vector3(4.1f, -0.6f, -1f);
            subItemsText.text = Language.Translate("inventory.costume.variants");
            subItemsText.alignment = TextAlignmentOptions.Center;
            subItemsText.fontSize = 2f;
            subItemsText.fontWeight = FontWeight.Thin;
            subItemsText.enableAutoSizing = false;

            subItemsText.gameObject.SetActive(false);
        }

        var groups = items.GroupBy((tuple) => tuple.Item2?.Package ?? "InnerSloth").OrderBy(group => MoreCosmic.AllPackages.TryGetValue(group.Key, out var package) ? package.Priority : 10000);

        foreach (var text in customTexts) if (text.AsBoolFast()) UnityEngine.Object.Destroy(text.gameObject);
        foreach (var chip in __instance.ColorChips) if (chip.AsBoolFast()) UnityEngine.Object.Destroy(chip.gameObject);
        customTexts.Clear();
        __instance.ColorChips.Clear();

        float y = __instance.YStart;

        var inner = __instance.ColorTabPrefab.Inner;
        if (inner)
        {
            inner.FrontLayer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            inner.BackLayer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }
        __instance.ColorTabPrefab.PlayerEquippedForeground.GetComponentsInChildren<SpriteRenderer>().Do(renderer => renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask);
        __instance.ColorTabPrefab.SelectionHighlight.transform.parent.GetComponentsInChildren<SpriteRenderer>().Do(renderer => renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask);

        int colorId = __instance.HasLocalPlayer() ? AmongUsLLImpl.LocalPlayer.Data.DefaultOutfit.ColorId : DataManager.Player.Customization.Color;

        List<Tuple<IEnumerator, Func<bool>>> loader = [];

        var defaultShader = HatManager.Instance.DefaultShader;

        foreach (var group in groups)
        {
            TMP_Text title = UnityEngine.Object.Instantiate(textTemplate, __instance.scroller.Inner);
            title.GetComponent<TextTranslatorTMP>().enabled = false;
            var mat = title.GetComponent<MeshRenderer>().material;
            mat.SetFloat("_StencilComp", 4f);
            mat.SetFloat("_Stencil", 1f);

            title.transform.parent = __instance.scroller.Inner;
            title.transform.localPosition = new Vector3(headerX, y, inventoryZ);
            title.text = MoreCosmic.AllPackages.TryGetValue(group.Key, out var package) ? package.DisplayName : group.Key;
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 5f;
            title.fontWeight = FontWeight.Thin;
            title.enableAutoSizing = false;
            title.autoSizeTextContainer = true;
            y -= headerSize * __instance.YOffset;
            customTexts.Add(title);


            int index = 0;
            float yInOffset = 0;
            foreach (var item in group.Prepend((emptyItem, null)))
            {
                VanillaItem vanillaItem = item.Item1;
                ModItem? modItem = item.Item2;
                if (index != 0 && vanillaItem == emptyItem) continue;

                yInOffset = index / __instance.NumPerRow * __instance.YOffset;
                float itemX = __instance.XRange.Lerp(index % __instance.NumPerRow / (__instance.NumPerRow - 1f));
                float itemY = y - yInOffset;

                ColorChip colorChip = UnityEngine.Object.Instantiate(__instance.ColorTabPrefab, __instance.scroller.Inner);
                var colorChipModObj = colorChip.transform;
                var colorChipButton = colorChip.Button;

                colorChipModObj.localPosition = new Vector3(itemX, itemY, -1f);
                SetUpChip(colorChip, selector, vanillaItem, modItem, defaultProvider);
                if(allowSubItems) colorChipButton.OnClick.AddListener(() => SetUpSubCostumes(vanillaItem, modItem));

                void ClearSubCostumes()
                {
                    __instance.ColorChips.RemoveRange(__instance.ColorChips.Count - subItems.Count, subItems.Count);
                    subItems.Do(chip => GameObject.Destroy(chip.gameObject));
                    subItems.Clear();
                }

                void SetUpSubCostumes(VanillaItem vanillaItem, ModItem? modItem)
                {
                    ClearSubCostumes();
                    int sub_index = 0;
                    foreach (var subItem in modItem?.SubItems.Prepend(modItem) ?? [])
                    {
                        var vanillaSubItem = subItem.VanillaItem;

                        ColorChip colorChip = UnityEngine.Object.Instantiate(__instance.ColorTabPrefab, __instance.transform);
                        var colorChipModObj = colorChip.transform;
                        colorChipModObj.localPosition = new Vector3(4.1f, -1.2f - __instance.YOffset * sub_index, -1f);
                        SetUpChip(colorChip, selector, vanillaSubItem, subItem, defaultProvider);
                        colorChip.name = "SubItem";
                        foreach (var renderer in colorChip.GetComponentsInChildren<SpriteRenderer>(true)) renderer.maskInteraction = SpriteMaskInteraction.None;
                        subItems.Add(colorChip);

                        sub_index++;

                        subItem.LoadForPreview(() => SetItemPreview(colorChip, subItem, vanillaSubItem, false)).StartOnScene();
                    }
                    subItemsText.gameObject.SetActive(sub_index > 0);
                }

                void SetUpChip(ColorChip colorChip, Action<VanillaItem> onSelect, VanillaItem vanillaItem, ModItem? modItem, Func<VanillaItem> onSelectDefault)
                {
                    colorChip.name = vanillaItem.ProductId;
#if PC
                    colorChip.Button.OnMouseOver.AddListener(() => onSelect.Invoke(vanillaItem));
                    colorChip.Button.OnMouseOut.AddListener(() => onSelect.Invoke(onSelectDefault.Invoke()));
                    colorChip.Button.OnClick.AddListener(__instance.ClickEquip);
#else
                colorChip.Button.OnClick.AddListener(() => onSelect.Invoke(vanillaItem));
#endif

                    if (DebugTools.ShowCostumeMetadata)
                    {
                        IEnumerable<string>? tags = modItem != null ? modItem.Tags : MoreCosmic.VanillaTags.TryGetValue(vanillaItem.ProductId, out var t) ? t : [];
                        string name = modItem != null ? modItem.Name : vanillaItem.name;
                        colorChipButton.OnMouseOver.AddListener(() => NebulaManager.Instance.SetHelpWidget(colorChipButton, name.Bold() + "<br>" + string.Join("<br>", (tags ?? []).Select(text => "  " + text))));
                        colorChipButton.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(colorChipButton));
                        var extraButton = colorChipModObj.gameObject.AddComponent<ExtraPassiveBehaviour>();
                        extraButton.OnRightClicked = () =>
                        {
                            ClipboardHelper.PutClipboardString(name);
                            DebugScreen.Push("クリップボードにコピーしました。", 3f);
                        };
                    }
                    colorChip.ProductId = vanillaItem.ProductId;

                    colorChip.Tag = vanillaItem;
                    colorChip.SelectionHighlight.gameObject.SetActive(false);
                    __instance.ColorChips.Add(colorChip);
                    if (modItem == null) ModCurrencyBadge.AttachToOwned(colorChip, vanillaItem.ProductId, vanillaItem.BundleId);
                }

                colorChipButton.ClickMask = __instance.scroller.Hitbox;


                void SetItemPreview(ColorChip colorChip, ModItem? modItem, VanillaItem vanillaItem, bool forScrollingUI = true)
                {
                    SpriteMaskInteraction maskInteraction = forScrollingUI ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;

                    if (chipSetter == null)
                    {
                        var inner = colorChip.Inner;
                        var frontLayer = inner.FrontLayer;
                        var backLayer = inner.BackLayer;

                        var frontLayerModObj = frontLayer.transform;
                        var backLayerModObj = backLayer.transform;

                        inner.SetMaskType(forScrollingUI ? MaskType.ScrollingUI : MaskType.None);
                        __instance.UpdateMaterials(frontLayer, vanillaItem);
                        vanillaItem.SetPreview(frontLayer, colorId);

                        var previewAdditionalSprite = modItem?.PreviewAdditionalSprite;
                        if (previewAdditionalSprite != null)
                        {
                            var ex = UnityEngine.Object.Instantiate(frontLayer, frontLayerModObj.parent);
                            ex.sharedMaterial = defaultShader;
                            ex.maskInteraction = maskInteraction;
                            ex.sprite = previewAdditionalSprite;
                            ex.transform.localPosition = frontLayerModObj.localPosition + new Vector3(0f, 0f, modItem!.PreviewAdditionalInFront ? -0.1f : 0.1f);
                        }

                        if (modItem is CosmicHat mHat && mHat.Preview == null && mHat.Main != null)
                        {
                            if (mHat.Main.HasExImage)
                            {
                                var exFront = UnityEngine.Object.Instantiate(frontLayer, frontLayerModObj.parent);
                                exFront.sharedMaterial = defaultShader;
                                exFront.maskInteraction = maskInteraction;
                                exFront.sprite = mHat.Main.GetExSprite(0);
                                exFront.transform.localPosition = frontLayerModObj.localPosition + new Vector3(0f, 0f, mHat.Main.ExIsFront ? -0.1f : 0.1f);
                            }


                            if (mHat.Back != null)
                            {
                                __instance.UpdateMaterials(backLayer, vanillaItem);
                                backLayer.sprite = mHat.Back.GetSprite(0)!;
                                if (Application.isPlaying) SetColors(colorId, backLayer);

                                if (mHat.Back.HasExImage)
                                {
                                    var exBack = UnityEngine.Object.Instantiate(backLayer, backLayerModObj.parent);
                                    exBack.sharedMaterial = defaultShader;
                                    exBack.maskInteraction = maskInteraction;
                                    exBack.sprite = mHat.Back.GetExSprite(0);
                                    exBack.transform.localPosition = backLayerModObj.localPosition + new Vector3(0f, 0f, mHat.Back.ExIsFront ? -0.1f : 0.1f);
                                }
                            }
                        }
                        else if (modItem is CosmicVisor mVisor && mVisor.Preview == null && mVisor.Main != null)
                        {
                            if (mVisor.Main.HasExImage)
                            {
                                var exFront = UnityEngine.Object.Instantiate(frontLayer, frontLayerModObj.parent);
                                exFront.sharedMaterial = defaultShader;
                                exFront.maskInteraction = maskInteraction;
                                exFront.sprite = mVisor.Main.GetExSprite(0);
                                exFront.transform.localPosition = frontLayerModObj.localPosition + new Vector3(0f, 0f, mVisor.Main.ExIsFront ? -0.1f : 0.1f);
                            }


                            if (mVisor.Back != null)
                            {
                                __instance.UpdateMaterials(backLayer, vanillaItem);
                                backLayer.sprite = mVisor.Back.GetSprite(0)!;
                                if (Application.isPlaying) SetColors(colorId, backLayer);

                                if (mVisor.Back.HasExImage)
                                {
                                    var exBack = UnityEngine.Object.Instantiate(backLayer, backLayerModObj.parent);
                                    exBack.sharedMaterial = defaultShader;
                                    exBack.maskInteraction = maskInteraction;
                                    exBack.sprite = mVisor.Back.GetExSprite(0);
                                    exBack.transform.localPosition = backLayerModObj.localPosition + new Vector3(0f, 0f, mVisor.Back.ExIsFront ? -0.1f : 0.1f);
                                }
                            }
                        }
                    }
                    else
                    {
                        chipSetter.Invoke(vanillaItem, colorChip);
                    }

                    try
                    {
                        colorChip.Inner.BackLayer.maskInteraction = maskInteraction;
                        colorChip.Inner.FrontLayer.maskInteraction = maskInteraction;
                    }
                    catch (Exception e)
                    {
                        MoreCosmic.LogCaughtException("CosmeticsTab.SetMaskInteraction", e, true);
                    }
                }

                void AddToLoader(IEnumerator enumerator) => loader.Add(new(enumerator, () =>
                {
                    var y = __instance.transform.InverseTransformPoint(colorChip.transform.GetPositionFast()).y;
                    return -5f < y && y < 0f;
                }));

                if (modItem != null)
                {
                    AddToLoader(modItem.LoadForPreview(() => SetItemPreview(colorChip, modItem, vanillaItem)));
                }
                else
                {
                    AddToLoader(ManagedEffects.Action(() => SetItemPreview(colorChip, modItem, vanillaItem)));
                }

                int iconNum = 0;
                void AddIcon(int iconIndex)
                {
                    GameObject obj = new("Mark");
                    obj.transform.SetParent(colorChip.transform);
                    obj.layer = colorChip.gameObject.layer;
                    obj.transform.localPosition = new Vector3(-0.42f, 0.39f - 0.22f * iconNum++, -10f);
                    SpriteRenderer renderer = obj.AddComponent<SpriteRenderer>();
                    renderer.sprite = additionalIconSprite.GetSprite(iconIndex);
                    renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

                    var button = obj.SetUpButton(false);
                    button.SetAsDelegateButton(colorChip.Button, true);
                    var collider = obj.AddComponent<BoxCollider2D>();
                    collider.size = new(0.3f, 0.3f);
                    collider.isTrigger = true;
                    button.SetLocalizedOverlay("inventory.costume.tag." + iconIndex);
                }

                if (modItem?.HasAnimation ?? false) AddIcon(0);
                if (modItem?.OnButton != null) AddIcon(1);
                if (modItem?.SubItems.Count > 0) AddIcon(2);

                try
                {
                    colorChip.Inner.BackLayer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                    colorChip.Inner.FrontLayer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                }
                catch (Exception e)
                {
                    MoreCosmic.LogCaughtException("CosmeticsTab.SetMaskInteractionVisibleInside", e, true);
                }

                index++;
            }

            y -= yInOffset + __instance.YOffset;
        }

        __instance.scroller.ContentYBounds.max = -(y - __instance.YStart) - 3.5f;
        __instance.scroller.UpdateScrollBars();

        __instance.StartCoroutine(ManagedEffects.Sequence([ManagedEffects.Wait(0.1f), ManagedEffects.ConditionalBeamSequence(5, loader.ToArray())]).WrapToIl2Cpp());
    }

    static private void UpdateTab<Impl, VanillaData>(InventoryTab __instance, CustomCosmicGenericItem<Impl, VanillaData> currentCostume, IEnumerable<ColorChip> colorChips) where Impl : CustomCosmicGenericItem<Impl, VanillaData> where VanillaData : CosmeticData
    {
        var mainItem = currentCostume.MainItem;
        if (mainItem != null)
        {
            var mainItemName = currentCostume.MainCosmicItem?.ProductId ?? mainItem;
            foreach (var colorChip in __instance.ColorChips.GetFastEnumerator())
            {
                if (!colorChip.PlayerEquippedForeground.activeSelf) colorChip.PlayerEquippedForeground.SetActive(mainItemName == colorChip.name);
            }
        }
    }


    [HarmonyPatch(typeof(HatsTab), nameof(HatsTab.OnEnable))]
    public class HatsTabOnEnablePatch
    {
        public static bool Prefix(HatsTab __instance)
        {
            IEnumerable<(HatData vanillaData, CosmicHat? modData)> unlockedVanillaHats = DestroyableSingleton<HatManager>.Instance.GetUnlockedHats().Select(hat => (hat, (CosmicHat?)null));
            IEnumerable<(HatData vanillaData, CosmicHat? modData)> modHats = MoreCosmic.AllHats.Values.Select(hat => (hat.VanillaItem, (CosmicHat?)hat));

            __instance.currentHat = DestroyableSingleton<HatManager>.Instance.GetHatById(DataManager.Player.Customization.Hat);

            SetUpTab(__instance, HatManager.Instance.allHats.First(h => h.IsEmpty), unlockedVanillaHats.Concat(modHats),
                () => HatManager.Instance.GetHatById(DataManager.Player.Customization.Hat),
                (hat) => __instance.SelectHat(hat)
            );

            return false;
        }
    }

    [HarmonyPatch(typeof(HatsTab), nameof(HatsTab.Update))]
    public class HatsTabUpdatePatch
    {
        public static void Postfix(HatsTab __instance)
        {
            HatData hatById = DestroyableSingleton<HatManager>.Instance.GetHatById(DataManager.Player.Customization.Hat);
            if (hatById.TryGetModData(out var modHat)) {
                UpdateTab(__instance, modHat, __instance.ColorChips.GetFastEnumerator());
            }
        }
    }

    [HarmonyPatch(typeof(VisorsTab), nameof(VisorsTab.OnEnable))]
    public class VisorsTabOnEnablePatch
    {
        public static bool Prefix(VisorsTab __instance)
        {
            IEnumerable<(VisorData vanillaData, CosmicVisor? modData)> unlockedVanillaVisors = DestroyableSingleton<HatManager>.Instance.GetUnlockedVisors().Select(hat => (hat, (CosmicVisor?)null));
            IEnumerable<(VisorData vanillaData, CosmicVisor? modData)> modVisors = MoreCosmic.AllVisors.Values.Select(visor => (visor.VanillaItem, (CosmicVisor?)visor));

            SetUpTab(__instance, HatManager.Instance.allVisors.First(v => v.IsEmpty), unlockedVanillaVisors.Concat(modVisors),
                () => HatManager.Instance.GetVisorById(DataManager.Player.Customization.Visor),
                (visor) => __instance.SelectVisor(visor)
            );

            return false;
        }
    }
    [HarmonyPatch(typeof(VisorsTab), nameof(VisorsTab.Update))]
    public class VisorsTabUpdatePatch
    {
        public static void Postfix(VisorsTab __instance)
        {
            VisorData visorById = DestroyableSingleton<HatManager>.Instance.GetVisorById(DataManager.Player.Customization.Visor);
            if (visorById.TryGetModData(out var modVisor))
            {
                UpdateTab(__instance, modVisor, __instance.ColorChips.GetFastEnumerator());
            }
        }
    }

    [HarmonyPatch(typeof(NameplatesTab), nameof(NameplatesTab.OnEnable))]
    public class NameplatesTabOnEnablePatch
    {
        public static bool Prefix(NameplatesTab __instance)
        {
            IEnumerable<(NamePlateData vanillaData, CosmicNameplate? modData)> unlockedVanillaNameplates = DestroyableSingleton<HatManager>.Instance.GetUnlockedNamePlates().Select(hat => (hat, (CosmicNameplate?)null));
            IEnumerable<(NamePlateData vanillaData, CosmicNameplate? modData)> modNameplates = MoreCosmic.AllNameplates.Values.Select(plate => (plate.VanillaItem, (CosmicNameplate?)plate));

            __instance.previewArea.PlayerId = NebulaPlayerTab.PreviewColorId;
            SetUpTab(__instance, HatManager.Instance.allNamePlates.First(v => v.IsEmpty), unlockedVanillaNameplates.Concat(modNameplates),
                () => HatManager.Instance.GetNamePlateById(DataManager.Player.Customization.NamePlate),
                (nameplate) => __instance.SelectNameplate(nameplate),
                (item, chip) =>
                {
                    __instance.StartCoroutine(__instance.CoLoadAssetAsync(item.Cast<IAddressableAssetProvider<NamePlateViewData>>(), (Il2CppSystem.Action<NamePlateViewData>)((viewData) =>
                    {
                        var plateChip = chip.CastFast<NameplateChip>().image;
                        plateChip.sprite = viewData != null ? viewData.Image : null;

                        if (MoreCosmic.AllNameplates.TryGetValue(item.ProductId, out var mPlate))
                        {
                            var adaptiveChip = UnityEngine.Object.Instantiate(plateChip, plateChip.transform.parent);
                            UnityEngine.Object.Destroy(adaptiveChip.GetComponent<PassiveButton>());
                            UnityEngine.Object.Destroy(adaptiveChip.GetComponent<CircleCollider2D>());
                            adaptiveChip.sprite = mPlate.Adaptive?.GetSprite(0);
                            adaptiveChip.transform.localPosition = plateChip.transform.localPosition + new Vector3(0f, 0f, mPlate.AdaptiveInFront ? -0.1f : 0.1f);
                            adaptiveChip.transform.localScale = plateChip.transform.localScale;
                            adaptiveChip.material = HatManager.Instance.PlayerMaterial;
                            adaptiveChip.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                            SetColors(NebulaPlayerTab.PreviewColorId, adaptiveChip);
                        }
                    })));
                }, false
            );

            return false;
        }
    }

    [HarmonyPatch(typeof(CosmeticData), nameof(CosmeticData.SetPreview))]
    public class SetPreviewPatch
    {
        public static bool Prefix(CosmeticData __instance, [HarmonyArgument(0)] SpriteRenderer renderer, [HarmonyArgument(1)] int color)
        {
            if (renderer.AsBoolFast())
            {
                if (__instance.IsFast<HatData>() && MoreCosmic.AllHats.TryGetValue(__instance.ProductId, out var hat))
                {
                    renderer.sprite = hat.PreviewSprite;
                    SetColors(color, renderer);
                    return false;
                }
                if (__instance.IsFast<VisorData>() && MoreCosmic.AllVisors.TryGetValue(__instance.ProductId, out var visor))
                {
                    renderer.sprite = visor.PreviewSprite;
                    SetColors(color, renderer);
                    return false;
                }
                if (__instance.IsFast<NamePlateData>() && MoreCosmic.AllNameplates.TryGetValue(__instance.ProductId, out var nameplate))
                {
                    renderer.sprite = nameplate.PreviewSprite;
                    SetColors(color, renderer);
                    return false;
                }
                return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerVoteArea), nameof(PlayerVoteArea.PreviewNameplate))]
    public class PreviewNameplatePatch
    {
        public static void Postfix(PlayerVoteArea __instance, [HarmonyArgument(0)] string plateID)
        {
            if (!__instance.gameObject.TryGetComponent<NebulaNameplate>(out var nebulaPlate))
                nebulaPlate = __instance.gameObject.AddComponent<NebulaNameplate>();
            else nebulaPlate.UpdateColor();

            var plate = HatManager.Instance.GetNamePlateById(plateID);
            if ((object)plate != null && MoreCosmic.AllNameplates.TryGetValue(plate.ProductId, out var mPlate))
            {
                nebulaPlate.AdaptiveRenderer.sprite = mPlate.Adaptive?.GetSprite(0);
                nebulaPlate.AdaptiveRenderer.transform.localPosition = new Vector3(0, 0, mPlate.AdaptiveInFront ? -0.1f : 0.1f);
                SetColors(__instance.PlayerId.Value, nebulaPlate.AdaptiveRenderer);

            }
            else
            {
                nebulaPlate.AdaptiveRenderer.sprite = null;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerVoteArea), nameof(PlayerVoteArea.SetCosmetics))]
    public class NameplateSetCosmeticsPatch
    {
        public static void Postfix(PlayerVoteArea __instance, [HarmonyArgument(0)] NetworkedPlayerInfo playerInfo)
        {
            var simpleNameplateOption = GetValue(ClientOptionType.SimpleNameplate);
            if (simpleNameplateOption == 1)
            {
                __instance.Background.sprite = AmongUsLLImpl.ShipStatusInstance.CosmeticsCache.GetNameplate("nameplate_NoPlate").Image;
                return;
            }
            else
            {
                __instance.Background.sprite = AmongUsLLImpl.ShipStatusInstance.CosmeticsCache.GetNameplate(playerInfo.DefaultOutfit.NamePlateId).Image;
            }

            if (!__instance.gameObject.TryGetComponent<NebulaNameplate>(out var nebulaPlate))
                nebulaPlate = __instance.gameObject.AddComponent<NebulaNameplate>();

            var plate = HatManager.Instance.GetNamePlateById(playerInfo.DefaultOutfit.NamePlateId);
            if ((object)plate != null && MoreCosmic.AllNameplates.TryGetValue(plate.ProductId, out var mPlate))
            {
                nebulaPlate.AdaptiveRenderer.sprite = mPlate.Adaptive?.GetSprite(0);
                nebulaPlate.AdaptiveRenderer.transform.localPosition = new Vector3(0, 0, mPlate.AdaptiveInFront ? -0.1f : 0.1f);
                SetColors(playerInfo.PlayerId, nebulaPlate.AdaptiveRenderer);
            }
            else
            {
                nebulaPlate.AdaptiveRenderer.sprite = null;
            }

        }
    }

    [HarmonyPatch(typeof(LongBoiPlayerBody), nameof(LongBoiPlayerBody.Start))]
    public class LongBoiStartPatch
    {
        public static bool Prefix(LongBoiPlayerBody __instance)
        {
            __instance.headSprite.gameObject.SetActive(true);
            __instance.neckSprite.gameObject.SetActive(true);
            __instance.foregroundNeckSprite.gameObject.SetActive(true);
            return false;
        }
    }

    [HarmonyPatch(typeof(LongBoiPlayerBody), nameof(LongBoiPlayerBody.LateUpdate))]
    public class LongBoiLateUpdatePatch
    {
        public static bool Prefix(LongBoiPlayerBody __instance)
        {
            if (__instance.isPoolablePlayer) return true;

            //var order = __instance.GetComponent<SpriteRenderer>().sortingGroupOrder;
            int order = 1000;
            __instance.headSprite.SetBothOrder(order + 8);
            __instance.neckSprite.SetBothOrder(order + 8);
            __instance.foregroundNeckSprite.SetBothOrder(order + 8);

            if (MoreCosmic.LongNeckHooks.TryGet(__instance.gameObject, out var found)) found.Update();

            return false;
        }
    }

   
}

public static class MoreCosmicExtensions
{
    public static void SetAsGUIComponent(this PoolablePlayer player, bool inMask = true)
    {
        player.cosmetics.GetComponent<NebulaCosmeticsLayer>().SetGroupOrderDiff(-950);
        player.cosmetics.SetMaskType(inMask ? MaskType.SimpleUI : MaskType.None);
    }
}