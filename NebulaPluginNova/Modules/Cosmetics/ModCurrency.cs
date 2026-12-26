using AmongUs.Data;
using AmongUs.Data.Player;
using Assets.InnerNet;
using Il2CppInterop.Runtime.Injection;
using Virial;
using Virial.DI;
using Virial.Events.Game;
using Virial.Events.Player;
using Virial.Game;
using Virial.Runtime;

namespace Nebula.Modules.Cosmetics;

internal static class ModCurrency
{
    static private readonly DataSaver MySaver = new("ModCurrency");
    static private readonly IntegerDataEntry BeansEntry = new("beans", MySaver, 0);
    static private readonly StringTupleAryDataEntry PodsEntry = new("pods", MySaver, []);
    static private readonly StringArrayDataEntry ProductsEntry = new("products", MySaver, []);
    //(アイテムID, キューブID) 無料のキューブは空文字列
    static private readonly StringTupleAryDataEntry CellsEntry = new("cells", MySaver, []);

    static private readonly Dictionary<string, int> pods = [];
    static private readonly HashSet<string> products = [.. ProductsEntry.Value];
    static private readonly Dictionary<string, string> cells = [];

    //公式サーバーに所持を申告される商品
    static private readonly HashSet<string> reportedProducts = ["hat_geoff", "pet_test", "hat_traffic_purple", "hats_newyears2018", "hat_holiday2018", "hats_halloween2019"];

    static ModCurrency()
    {
        foreach (var (podId, amount) in PodsEntry.Value) if (int.TryParse(amount, out var num)) pods[podId] = num;
        foreach (var (itemId, cubeId) in CellsEntry.Value) cells[itemId] = cubeId;
    }

    static internal int Beans => BeansEntry.Value;
    static internal int GetPods(string? podId) => podId != null && pods.TryGetValue(podId, out var num) ? num : 0;

    static private void SetPods(string podId, int amount)
    {
        pods[podId] = amount;
        PodsEntry.Value = pods.Select(entry => (entry.Key, entry.Value.ToString())).ToArray();
    }

    static internal bool Owns(string? itemId, string? bundleId)
    {
        if (!string.IsNullOrEmpty(bundleId) && products.Contains(bundleId)) return true;
        if (string.IsNullOrEmpty(itemId)) return false;
        if (products.Contains(itemId)) return true;
        return cells.TryGetValue(itemId, out var cubeId) && (cubeId.Length == 0 || OwnsCube(cubeId));
    }

    static internal bool OwnsOnlyInMod(string? itemId, string? bundleId) =>
        Owns(itemId, bundleId) && !OwnsInVanilla(itemId) && !OwnsInVanilla(bundleId);

    static private bool OwnsInVanilla(string? key) => !string.IsNullOrEmpty(key) && DataManager.Player.Purchases.purchases.Contains(key);

    static private bool OwnsCube(string cubeId) => DataManager.Player.Purchases.GetPurchase(cubeId, "");
    static private bool OwnsCube(CosmicubeData cube) => cube.Free || OwnsCube(cube.ProdId);

    static internal bool IsBeanProduct(IBuyable product) => product.BeanCost > 0;

    static internal bool CanBuy(IBuyable product) =>
        product.BeanCost > 0 && product.StarCost <= 0 && Beans >= product.BeanCost && !reportedProducts.Contains(product.ProdId);

    static internal bool TryBuy(IBuyable product)
    {
        if (!CanBuy(product)) return false;

        using (new DataSaveSegment())
        {
            if (!products.Add(product.ProdId)) return false;
            ProductsEntry.Value = products.ToArray();
            BeansEntry.Value -= product.BeanCost;
        }
        return true;
    }

    static internal bool TryUnlock(CosmicubeData cube, UnlockableCosmetic item)
    {
        var itemId = item.GetProdId();
        if (!OwnsCube(cube) || GetPods(cube.podId) < item.cost || reportedProducts.Contains(itemId)) return false;

        using (new DataSaveSegment())
        {
            cells[itemId] = cube.Free ? "" : cube.ProdId;
            CellsEntry.Value = cells.Select(entry => (entry.Key, entry.Value)).ToArray();
            SetPods(cube.podId, GetPods(cube.podId) - item.cost);
        }
        return true;
    }

    static private CosmicubeData? GetProgressingCube()
    {
        var cubeId = ActiveCosmicubeData.Current;
        if (string.IsNullOrEmpty(cubeId)) return null;

        var manager = DestroyableSingleton<CosmicubeManager>.Instance;
        var cube = manager.GetCubeDataByID(cubeId);
        if (!cube || cube.IsEmpty || cube.ProdId != cubeId || !OwnsCube(cube) || manager.IsCompleted(cube)) return null;
        return cube;
    }

    static internal void GrantAndShow(EndGameManager endGameManager)
    {
        int amount = ModCurrencyCounter.Current?.Amount ?? 0;
        if (amount <= 0) return;

        var cube = GetProgressingCube();
        int lastBeans = Beans, lastPods = GetPods(cube?.podId);
        using (new DataSaveSegment())
        {
            BeansEntry.Value += amount;
            if (cube != null) SetPods(cube.podId, lastPods + amount);
        }

        var screen = endGameManager.Navigation.ProgressionScreen;
        var holder = UnityHelper.CreateObject("ModCurrency", endGameManager.transform, new Vector3(0f, -2.68f, -18f), LayerExpansion.GetUILayer());
        holder.transform.localScale = new Vector3(0.455f, 0.455f, 1f);

        CurrencyEarned Generate(CurrencyEarned prefab, string podId, int lastAmount, float x, string helpKey)
        {
            var earned = GameObject.Instantiate(prefab, holder.transform);
            earned.gameObject.SetActive(true);
            earned.transform.localPosition = new Vector3(x, 0f, 0f);
            UnityHelper.DoForAllChildren(earned.gameObject, obj => obj.layer = holder.layer);
            earned.Initialize(new ProgressionManager.CurrencyGrantResult(podId, (uint)lastAmount, (uint)amount, 1f));
            ModCurrencyBadge.Attach(earned.Icon, helpKey: helpKey);
            return earned;
        }

        List<CurrencyEarned> allEarned = [Generate(screen.BeansEarned, Constants.Beans, lastBeans, cube != null ? 1.3f : 0f, ModCurrencyBadge.BeansHelp)];
        if (cube != null) allEarned.Add(Generate(screen.PodsEarned, cube.podId, lastPods, -1.4f, ModCurrencyBadge.PodsHelp));

        endGameManager.StartCoroutine(CoAnimateEarned(endGameManager, allEarned).WrapToIl2Cpp());
    }

    static private IEnumerator CoAnimateEarned(EndGameManager endGameManager, List<CurrencyEarned> allEarned)
    {
        yield return new WaitForSeconds(1f);
        foreach (var earned in allEarned) yield return earned.ShowAmount();
        foreach (var earned in allEarned) endGameManager.StartCoroutine(earned.EnterWallet());
    }
}

[NebulaPreprocess(PreprocessPhase.BuildNoSModule)]
internal class ModCurrencyCounter : AbstractModule<Virial.Game.Game>, IGameOperator
{
    private const int MaxAmount = 150;
    private const int MaxTimeAmount = 110;
    private const float SecondsPerAmountAlive = 20f;
    private const float SecondsPerAmountDead = 40f;
    private const int AmountPerTask = 5;
    private const int AmountPerKill = 10;

    static private void Preprocess(NebulaPreprocessor preprocessor) => preprocessor.DIManager.RegisterModule(() => new ModCurrencyCounter());

    static internal ModCurrencyCounter? Current { get; private set; } = null;

    private bool isStarted = false;
    private float timeAmount = 0f;
    private int tasks = 0;
    private int kills = 0;

    internal int Amount => Math.Min(MaxAmount, Math.Min(MaxTimeAmount, (int)timeAmount) + tasks * AmountPerTask + kills * AmountPerKill);

    public ModCurrencyCounter() => Current = this;
    protected override void OnInjected(Virial.Game.Game container) => this.Register(container);

    void OnGameStart(GameStartEvent ev) => isStarted = true;

    void OnUpdate(GameHudUpdateEvent ev)
    {
        if (!isStarted) return;
        var localPlayer = GamePlayer.LocalPlayer;
        if (localPlayer == null) return;
        timeAmount += ev.DeltaTime / (localPlayer.IsDead ? SecondsPerAmountDead : SecondsPerAmountAlive);
    }

    void OnTaskCompleteLocal(PlayerTaskCompleteLocalEvent ev) => tasks++;

    void OnKillPlayer(PlayerKillPlayerEvent ev)
    {
        if (ev.Murderer.AmOwner && !ev.Dead.AmOwner) kills++;
    }
}

internal static class ActiveCosmicubeData
{
    static private readonly DataSaver MySaver = new("ActiveCosmicube");
    static private readonly StringDataEntry CubeEntry = new("cube", MySaver, "");
    static private readonly BooleanDataEntry MigratedEntry = new("migrated", MySaver, false);

    static private string vanillaValue = "";
    static private bool isLoaded = false;
    static private int vanillaDepth = 0;

    static internal string Current => CubeEntry.Value;

    static internal void OnLoaded(PlayerStoreData store)
    {
        vanillaDepth = 0;
        vanillaValue = store.activeCosmicube ?? "";
        isLoaded = true;

        if (!MigratedEntry.Value)
        {
            using (new DataSaveSegment())
            {
                CubeEntry.Value = vanillaValue;
                MigratedEntry.Value = true;
            }
        }
        store.activeCosmicube = CubeEntry.Value;
    }

    static internal void Set(PlayerStoreData store, string cubeId)
    {
        CubeEntry.Value = cubeId;
        store.activeCosmicube = cubeId;
    }

    static internal void EnterVanilla(PlayerStoreData store)
    {
        if (!isLoaded) return;
        if (vanillaDepth++ == 0) store.activeCosmicube = vanillaValue;
    }

    static internal void ExitVanilla(PlayerStoreData store)
    {
        if (!isLoaded || vanillaDepth == 0) return;
        if (--vanillaDepth > 0) return;
        vanillaValue = store.activeCosmicube ?? "";
        store.activeCosmicube = CubeEntry.Value;
    }
}

internal class ModCurrencyBadge : MonoBehaviour
{
    static ModCurrencyBadge() => ClassInjector.RegisterTypeInIl2Cpp<ModCurrencyBadge>();

    static private readonly Image BadgeSprite = SpriteLoader.FromResource("Nebula.Resources.ModCurrencyBadge.png", 100f);
    internal const string PodsHelp = "ui.modCurrency.pods";
    internal const string BeansHelp = "ui.modCurrency.beans";
    private const string ObjectName = "ModCurrencyBadge";
    private const float WidthRatio = 0.62f;

    private SpriteRenderer target = null!;
    private SpriteRenderer badge = null!;
    private Sprite? onlyFor = null;
    private BoxCollider2D? helpCollider = null;
    private IntPtr lastSprite = IntPtr.Zero;

    static internal void Attach(SpriteRenderer? target, Sprite? onlyFor = null, string? helpKey = null)
    {
        if (!target || target!.transform.Find(ObjectName)) return;

        var renderer = CreateBadge(target.transform, target);
        var badge = renderer.gameObject.AddComponent<ModCurrencyBadge>();
        badge.target = target;
        badge.badge = renderer;
        badge.onlyFor = onlyFor;
        renderer.enabled = false;
        if (helpKey != null) badge.helpCollider = SetUpHelp(target.gameObject, helpKey);
    }

    static private BoxCollider2D SetUpHelp(GameObject obj, string helpKey)
    {
        var collider = obj.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.enabled = false;

        var button = obj.SetUpButton();
        button.OnMouseOver.AddListener(() => NebulaManager.Instance.SetHelpWidget(button, Language.Translate(helpKey)));
        button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
        return collider;
    }

    static internal void AttachToPrice(PurchaseButton button)
    {
        var text = button.PriceText;
        if (!text || text.transform.Find(ObjectName)) return;

        text.ForceMeshUpdate(true);
        var info = text.textInfo;
        if (info.characterCount == 0) return;
        var icon = info.characterInfo[0];

        var renderer = CreateBadge(text.transform, button.PurchasedIcon);
        Place(renderer, icon.bottomRight.x, icon.bottomRight.y, icon.bottomRight.x - icon.bottomLeft.x, -0.05f);
    }

    static private void AttachToCorner(SpriteRenderer? background, SpriteRenderer reference, float width, float z)
    {
        if (!background || !background!.sprite || background.transform.Find(ObjectName)) return;

        var bounds = background.sprite.bounds;
        float right = bounds.max.x, bottom = bounds.min.y;
        if (background.drawMode != SpriteDrawMode.Simple)
        {
            var size = background.size;
            right = size.x * 0.5f;
            bottom = -size.y * 0.5f;
        }
        Place(CreateBadge(background.transform, reference), right, bottom, width / WidthRatio, z, 0.55f);
    }

    static internal void AttachToOwned(PurchaseButton button)
    {
        float z = button.Background.transform.InverseTransformPoint(button.PurchasedIcon.transform.position).z;
        AttachToCorner(button.Background, button.PurchasedIcon, 0.5f, z);
    }

    static internal void AttachToOwned(CosmicubeCell cell)
    {
        var item = cell.CosmeticData;
        if (!cell.unlocked || !item || !ModCurrency.OwnsOnlyInMod(item.GetProdId(), item.GetBundleId())) return;
        AttachToCorner(cell.qualitySprite, cell.qualitySprite, cell.qualitySprite.sprite.bounds.size.x * 0.5f, -1.5f);
    }

    static internal void AttachToOwned(ColorChip chip, string itemId, string? bundleId, float width = 0.38f)
    {
        if (!ModCurrency.OwnsOnlyInMod(itemId, bundleId) || !chip.SelectionHighlight) return;

        var background = chip.SelectionHighlight.transform.parent.GetComponent<SpriteRenderer>();
        if (background) AttachToCorner(background, background, width / background.transform.localScale.x, -9.5f);
    }

    static private SpriteRenderer CreateBadge(Transform parent, SpriteRenderer reference)
    {
        var renderer = UnityHelper.CreateObject<SpriteRenderer>(ObjectName, parent, Vector3.zero);
        renderer.sprite = BadgeSprite.GetSprite();
        renderer.sharedMaterial = reference.sharedMaterial;
        renderer.maskInteraction = reference.maskInteraction;
        renderer.sortingLayerID = reference.sortingLayerID;
        renderer.sortingOrder = reference.sortingOrder;
        return renderer;
    }

    static private void Place(SpriteRenderer renderer, float right, float bottom, float iconWidth, float z, float inset = 0.4f)
    {
        var size = renderer.sprite.bounds.size;
        float scale = iconWidth * WidthRatio / size.x;
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
        renderer.transform.localPosition = new Vector3(right - size.x * scale * inset, bottom + size.y * scale * inset, z);
    }

    public void LateUpdate()
    {
        if (!target) return;

        var sprite = target.sprite;
        bool show = sprite && target.enabled && (onlyFor == null || sprite.Pointer == onlyFor.Pointer);
        if (badge.enabled != show) badge.enabled = show;
        if (!show || sprite!.Pointer == lastSprite) return;

        lastSprite = sprite.Pointer;
        var bounds = sprite.bounds;
        Place(badge, bounds.max.x, bounds.min.y, bounds.size.x, -0.1f);

        if (helpCollider != null)
        {
            helpCollider.offset = bounds.center;
            helpCollider.size = bounds.size;
            helpCollider.enabled = true;
        }
    }
}

[HarmonyPatch(typeof(PlayerPurchasesData), nameof(PlayerPurchasesData.GetPurchase))]
file static class GetPurchasePatch
{
    static void Postfix(ref bool __result, [HarmonyArgument(0)] string itemKey, [HarmonyArgument(1)] string bundleKey)
    {
        if (!__result) __result = ModCurrency.Owns(itemKey, bundleKey);
    }
}

[HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.GetPodCount))]
file static class GetPodCountPatch
{
    static bool Prefix(ref int __result, [HarmonyArgument(0)] string podType)
    {
        __result = ModCurrency.GetPods(podType);
        return false;
    }
}

[HarmonyPatch(typeof(PlayerData), nameof(PlayerData.OnLoadComplete))]
file static class PlayerDataLoadPatch
{
    static void Postfix(PlayerData __instance) => ActiveCosmicubeData.OnLoaded(__instance.store);
}

[HarmonyPatch(typeof(AmongUs.Data.AbstractUserSaveData), nameof(AmongUs.Data.AbstractUserSaveData.HandleSave))]
file static class PlayerDataSavePatch
{
    static void Prefix(AmongUs.Data.AbstractUserSaveData __instance)
    {
        var playerData = __instance.TryCast<PlayerData>();
        if (playerData != null) ActiveCosmicubeData.EnterVanilla(playerData.store);
    }

    static void Finalizer(AmongUs.Data.AbstractUserSaveData __instance)
    {
        var playerData = __instance.TryCast<PlayerData>();
        if (playerData != null) ActiveCosmicubeData.ExitVanilla(playerData.store);
    }
}

//ログイン時にクラウドへ書き込まれる
[HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CheckEquipped))]
file static class CheckEquippedPatch
{
    static void Prefix() => ActiveCosmicubeData.EnterVanilla(DataManager.Player.store);
    static void Finalizer() => ActiveCosmicubeData.ExitVanilla(DataManager.Player.store);
}

[HarmonyPatch(typeof(CubesTab), nameof(CubesTab.ClickEquip))]
file static class CubesTabClickEquipPatch
{
    static bool Prefix(CubesTab __instance)
    {
        var cube = __instance.currentCube;
        if (!cube) return false;

        bool isCompleted = DestroyableSingleton<CosmicubeManager>.Instance.IsCompleted(cube);
        bool isActive = cube.ProdId == ActiveCosmicubeData.Current;
        if (!isActive && isCompleted) return false;

        ActiveCosmicubeData.Set(DataManager.Player.store, isActive ? "" : cube.ProdId);
        if (isActive) __instance.activateButton.SetButtonEnableState(!isCompleted);
        __instance.activateText.text = VanillaTranslationCache.GetString(isActive ? StringNames.Activate : StringNames.Deactivate);
        return false;
    }
}

[HarmonyPatch(typeof(CubeChip), nameof(CubeChip.SetUp))]
file static class CubeChipSetUpPatch
{
    static void Postfix(CubeChip __instance, [HarmonyArgument(0)] CosmicubeData cube)
    {
        ModCurrencyBadge.Attach(__instance.podIcon);
        ModCurrencyBadge.AttachToOwned(__instance, cube.ProdId, null, 0.5f);
    }
}

[HarmonyPatch(typeof(CosmicubeMenu), nameof(CosmicubeMenu.Show))]
file static class CosmicubeMenuShowPatch
{
    static void Postfix(CosmicubeMenu __instance)
    {
        ModCurrencyBadge.Attach(__instance.podIcon, helpKey: ModCurrencyBadge.PodsHelp);
        ModCurrencyBadge.Attach(__instance.podConfirmIcon);
        if (__instance.purchaseButton) ModCurrencyBadge.Attach(__instance.purchaseButton.podIcon);
    }
}

[HarmonyPatch(typeof(CosmicubeMenu), nameof(CosmicubeMenu.ClickPurchase))]
file static class CosmicubeMenuClickPurchasePatch
{
    static bool Prefix(CosmicubeMenu __instance)
    {
        var cell = __instance.currentCell;
        if (__instance.previewMode || __instance.animatingPurchase || !cell || !cell.CanBePurchased()) return false;

        if (ModCurrency.TryUnlock(__instance.currentCubeData, cell.CosmeticData))
        {
            __instance.confirmWindow.SetActive(false);
            __instance.StartCoroutine(CoPurchase(__instance, cell).WrapToIl2Cpp());
        }
        return false;
    }

    static private IEnumerator CoPurchase(CosmicubeMenu menu, CosmicubeCell cell)
    {
        yield return menu.CoAnimatePurchase();
        if (cell) ModCurrencyBadge.AttachToOwned(cell);
    }
}

[HarmonyPatch(typeof(CosmicubeCell), nameof(CosmicubeCell.Start))]
file static class CosmicubeCellStartPatch
{
    static void Postfix(CosmicubeCell __instance) => ModCurrencyBadge.AttachToOwned(__instance);
}

[HarmonyPatch(typeof(SkinsTab), nameof(SkinsTab.OnEnable))]
file static class SkinsTabOnEnablePatch
{
    static void Postfix(SkinsTab __instance)
    {
        foreach (var chip in __instance.ColorChips.GetFastEnumerator())
            ModCurrencyBadge.AttachToOwned(chip, chip.ProductId, HatManager.Instance.GetSkinById(chip.ProductId)?.BundleId);
    }
}

[HarmonyPatch(typeof(PetsTab), nameof(PetsTab.OnEnable))]
file static class PetsTabOnEnablePatch
{
    static void Postfix(PetsTab __instance)
    {
        foreach (var chip in __instance.ColorChips.GetFastEnumerator())
        {
            var pet = chip.Tag?.TryCast<PetData>();
            if (pet != null) ModCurrencyBadge.AttachToOwned(chip, pet.ProductId, pet.BundleId);
        }
    }
}

[HarmonyPatch(typeof(StoreMenu), nameof(StoreMenu.Open))]
file static class StoreMenuOpenPatch
{
    static void Postfix(StoreMenu __instance)
    {
        __instance.beanAmount.text = ModCurrency.Beans.ToString();
        ModCurrencyBadge.Attach(__instance.beanAmount.transform.parent.GetComponent<SpriteRenderer>(), helpKey: ModCurrencyBadge.BeansHelp);
        ModCurrencyBadge.Attach(__instance.priceButton.podIcon, __instance.beanIcon);
        ModCurrencyBadge.Attach(__instance.priceButtonCube.podIcon, __instance.beanIcon);
    }
}

//Starsでの購入後にバニラの残高で上書きされる
[HarmonyPatch(typeof(StoreMenu), nameof(StoreMenu.Update))]
file static class StoreMenuUpdatePatch
{
    static void Postfix(StoreMenu __instance)
    {
        var amount = ModCurrency.Beans.ToString();
        if (__instance.beanAmount.text != amount) __instance.beanAmount.text = amount;
    }
}

[HarmonyPatch(typeof(StoreMenu), nameof(StoreMenu.InsertProduct))]
file static class StoreMenuInsertProductPatch
{
    static void Postfix(PurchaseButton __result, [HarmonyArgument(1)] IBuyable item)
    {
        if (__result.Purchased)
        {
            if (ModCurrency.OwnsOnlyInMod(item.ProdId, item.TryCast<CosmeticData>()?.BundleId)) ModCurrencyBadge.AttachToOwned(__result);
        }
        else if (item.StarCost <= 0 && ModCurrency.IsBeanProduct(item)) ModCurrencyBadge.AttachToPrice(__result);
    }
}

[HarmonyPatch(typeof(StoreMenu), nameof(StoreMenu.SetProduct))]
file static class StoreMenuSetProductPatch
{
    static void Postfix(StoreMenu __instance, [HarmonyArgument(0)] PurchaseButton button)
    {
        if (!button || button.Product == null || button.Purchased || !ModCurrency.IsBeanProduct(button.Product)) return;

        bool canBuy = ModCurrency.CanBuy(button.Product);
        SetState(__instance.priceButton, canBuy);
        SetState(__instance.priceButtonCube, canBuy);
    }

    static private void SetState(CubeCellPurchaseButton button, bool canBuy)
    {
        if (canBuy) button.SetUseable();
        else button.SetInactive();
        button.GetComponent<ControllerButtonBehavior>().enabled = canBuy;
    }
}

[HarmonyPatch(typeof(StoreMenu), nameof(StoreMenu.BuyProduct))]
file static class StoreMenuBuyProductPatch
{
    static bool Prefix(StoreMenu __instance)
    {
        var button = __instance.CurrentButton;
        if (!button || button.Product == null || !ModCurrency.IsBeanProduct(button.Product)) return true;
        if (button.Purchased || __instance.plsWaitModal.gameObject.activeSelf || !ModCurrency.TryBuy(button.Product)) return false;

        __instance.plsWaitModal.gameObject.SetActive(true);
        __instance.plsWaitModal.Show(PurchasePopUp.PurchasePopUpMode.PurchaseItem);
        __instance.plsWaitModal.SetResponse(ResponseState.Success, "");
        __instance.CloseConfirm();
        __instance.ReSortCosmeticTabs();
        __instance.OpenTab(__instance.selectedTab);
        return false;
    }
}
