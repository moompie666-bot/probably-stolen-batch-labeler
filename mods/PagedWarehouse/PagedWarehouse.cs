using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Moompie.PagedWarehouse
{
    public sealed class PagedWarehouseMod : IMod
    {
        internal const int PageCount = 5;
        internal const int GridWidth = 28;
        internal const int GridHeight = 10;
        private const string ModDataPagePrefix = "paged_warehouse_page_";
        private const string ModDataActivePageKey = "paged_warehouse_active_page";

        internal static bool Enabled;
        internal static GameGridInventory[] Pages;
        internal static int CurrentPage;

        private static GameObject barRoot;
        private static Button[] pageButtons;
        private static Image[] pageButtonImages;
        private static TextMeshProUGUI[] pageButtonTexts;
        private static TextMeshProUGUI statusText;

        private static int savedPageBeforeSave;
        private static bool isDecodingMainInv;

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            Debug.Log("[PagedWarehouse] Enabled.");
            if (EmporiumEntry.Instance != null && EmporiumEntry.Instance.invElement != null)
                InitializeWarehouse(EmporiumEntry.Instance);
        }

        public void OnDisable()
        {
            Enabled = false;
            if (barRoot != null)
                UnityEngine.Object.Destroy(barRoot);
            barRoot = null;
            pageButtons = null;
            pageButtonImages = null;
            pageButtonTexts = null;
            statusText = null;
        }

        internal static bool IsChinese()
        {
            string code = LocHelper.GetCurrentLocaleCode();
            return !string.IsNullOrEmpty(code) && code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }

        internal static string T(string zh, string en)
        {
            return IsChinese() ? zh : en;
        }

        internal static void ResetPages()
        {
            Pages = null;
            CurrentPage = 0;
            if (barRoot != null)
                UnityEngine.Object.Destroy(barRoot);
            barRoot = null;
            pageButtons = null;
            pageButtonImages = null;
            pageButtonTexts = null;
            statusText = null;
        }

        internal static void InitializeWarehouse(EmporiumEntry entry)
        {
            if (!Enabled || entry == null || entry.invWindow == null || entry.invElement == null)
                return;

            if (Pages != null && Pages.Length == PageCount && Pages[0] != null)
            {
                EnsurePageDimensions();
                EnsureBarUI(entry);
                RefreshBarUI();
                return;
            }

            Pages = new GameGridInventory[PageCount];
            Pages[0] = entry.invElement;
            CurrentPage = 0;

            EnsureGridSize(Pages[0], GridWidth, GridHeight);

            for (int i = 1; i < PageCount; i++)
            {
                var grid = new GameGridInventory(GridWidth, GridHeight);
                grid.slotPriorityFunc = Pages[0].slotPriorityFunc;
                grid.mayInventoryAddItemFunc = Pages[0].mayInventoryAddItemFunc;
                grid.mayInventoryRemoveItemFunc = Pages[0].mayInventoryRemoveItemFunc;
                grid.identifier = "mainInvPage" + i;
                if (grid.handler != null)
                {
                    grid.handler.ResetParent();
                    grid.handler.gameObject.SetActive(false);
                }
                Pages[i] = grid;
            }

            entry.invWindow.Validate();
            entry.Validate(true);
            EnsureBarUI(entry);
            RefreshBarUI();
        }

        internal static void EnsurePageDimensions()
        {
            if (Pages == null)
                return;

            for (int i = 0; i < Pages.Length; i++)
            {
                if (Pages[i] != null)
                    EnsureGridSize(Pages[i], GridWidth, GridHeight);
            }
        }

        private static void EnsureGridSize(GameGridInventory grid, int width, int height)
        {
            if (grid == null)
                return;

            int cell = UISettings.current != null ? UISettings.current.gridSize : 16;
            if (grid.widthPixels != width * cell || grid.heightPixels != height * cell)
                grid.SetShape(width, height);
            grid.Validate();
        }

        internal static void SwitchPage(int targetIndex, bool playSound)
        {
            if (!Enabled || Pages == null || EmporiumEntry.Instance == null || EmporiumEntry.Instance.invWindow == null)
                return;

            if (targetIndex < 0)
                targetIndex = PageCount - 1;
            else if (targetIndex >= PageCount)
                targetIndex = 0;

            var target = Pages[targetIndex];
            if (target == null)
                return;

            var window = EmporiumEntry.Instance.invWindow;
            if (CurrentPage == targetIndex && window.childElement == target && EmporiumEntry.Instance.invElement == target)
            {
                RefreshBarUI();
                return;
            }

            var previous = window.childElement;
            if (previous != null && previous != target)
            {
                window.Detach(previous);
                if (previous.handler != null)
                    previous.handler.gameObject.SetActive(false);
            }

            if (target.handler != null)
                target.handler.gameObject.SetActive(true);

            window.Attach(target);
            EmporiumEntry.Instance.invElement = target;
            target.Validate();
            window.Validate();
            EmporiumEntry.Instance.Validate(true);
            CurrentPage = targetIndex;

            RefreshBarUI();
            if (OverlayHandler.current != null)
                OverlayHandler.current.UpdateInventoryStateUI();

            if (playSound && EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioButton1 != null)
                EmporiumAudioPlayer.Instance.audioButton1.Play();
        }

        internal static void EnsureBarUI(EmporiumEntry entry)
        {
            if (!Enabled || entry == null || entry.invWindow == null || entry.invWindow.handler == null)
                return;

            var host = entry.invWindow.handler.gameObject;
            if (barRoot != null && barRoot.transform.parent == host.transform)
                return;

            if (barRoot != null)
                UnityEngine.Object.Destroy(barRoot);

            barRoot = new GameObject("Moompie.PagedWarehouse.Bar", typeof(RectTransform));
            barRoot.transform.SetParent(host.transform, false);

            var rect = (RectTransform)barRoot.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 3f);
            rect.sizeDelta = new Vector2(214f, 18f);

            var layout = barRoot.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var bg = barRoot.AddComponent<Image>();
            bg.color = new Color32(18, 22, 28, 230);

            barRoot.AddComponent<WarehousePageDriver>();

            CreateBarButton(barRoot.transform, "PrevBtn", new Vector2(2f, 0f), new Vector2(20f, 16f), "<", delegate
            {
                SwitchPage(CurrentPage - 1, true);
            });

            pageButtons = new Button[PageCount];
            pageButtonImages = new Image[PageCount];
            pageButtonTexts = new TextMeshProUGUI[PageCount];

            for (int i = 0; i < PageCount; i++)
            {
                int pageIndex = i;
                var btnGo = CreateBarButton(
                    barRoot.transform,
                    "PageBtn" + (i + 1),
                    new Vector2(24f + i * 24f, 0f),
                    new Vector2(22f, 16f),
                    (i + 1).ToString(),
                    delegate { SwitchPage(pageIndex, true); });

                pageButtons[i] = btnGo.GetComponent<Button>();
                pageButtonImages[i] = btnGo.GetComponent<Image>();
                pageButtonTexts[i] = btnGo.GetComponentInChildren<TextMeshProUGUI>();
            }

            CreateBarButton(barRoot.transform, "NextBtn", new Vector2(24f + PageCount * 24f, 0f), new Vector2(20f, 16f), ">", delegate
            {
                SwitchPage(CurrentPage + 1, true);
            });

            var statusGo = new GameObject("StatusLabel", typeof(RectTransform));
            statusGo.transform.SetParent(barRoot.transform, false);
            var statusRect = (RectTransform)statusGo.transform;
            statusRect.anchorMin = new Vector2(0f, 0.5f);
            statusRect.anchorMax = new Vector2(0f, 0.5f);
            statusRect.pivot = new Vector2(0f, 0.5f);
            statusRect.anchoredPosition = new Vector2(166f, 0f);
            statusRect.sizeDelta = new Vector2(46f, 16f);

            statusText = statusGo.AddComponent<TextMeshProUGUI>();
            ApplyGameFont(statusText);
            statusText.fontSize = 10f;
            statusText.color = new Color32(210, 220, 228, 255);
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.raycastTarget = false;
        }

        private static GameObject CreateBarButton(Transform parent, string name, Vector2 pos, Vector2 size, string label, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = new Color32(42, 48, 58, 255);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(delegate { onClick(); });

            var captionGo = new GameObject("Text", typeof(RectTransform));
            captionGo.transform.SetParent(go.transform, false);
            var tmp = captionGo.AddComponent<TextMeshProUGUI>();
            ApplyGameFont(tmp);
            tmp.rectTransform.anchorMin = Vector2.zero;
            tmp.rectTransform.anchorMax = Vector2.one;
            tmp.rectTransform.offsetMin = Vector2.zero;
            tmp.rectTransform.offsetMax = Vector2.zero;
            tmp.fontSize = 10f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            ScriptFontSwap.Apply(tmp, label);

            return go;
        }

        private static void ApplyGameFont(TextMeshProUGUI tmp)
        {
            var confirmUi = GenericConfirmationUIManager.Instance;
            if (confirmUi != null && confirmUi.confirmButtonTMP != null)
            {
                tmp.font = confirmUi.confirmButtonTMP.font;
                tmp.fontSharedMaterial = confirmUi.confirmButtonTMP.fontSharedMaterial;
            }
        }

        internal static void RefreshBarUI()
        {
            if (barRoot == null || Pages == null || pageButtonImages == null)
                return;

            for (int i = 0; i < PageCount; i++)
            {
                bool active = (i == CurrentPage);
                bool hasItems = Pages[i] != null && Pages[i].childItems != null && Pages[i].childItems.Count > 0;

                if (pageButtonImages[i] != null)
                {
                    if (active)
                        pageButtonImages[i].color = new Color32(52, 118, 108, 255);
                    else if (hasItems)
                        pageButtonImages[i].color = new Color32(55, 68, 84, 255);
                    else
                        pageButtonImages[i].color = new Color32(36, 40, 48, 255);
                }

                if (pageButtonTexts[i] != null)
                {
                    string txt = hasItems && !active ? (i + 1) + "*" : (i + 1).ToString();
                    ScriptFontSwap.Apply(pageButtonTexts[i], txt);
                    pageButtonTexts[i].color = active
                        ? Color.white
                        : (hasItems ? (Color)new Color32(235, 225, 175, 255) : (Color)new Color32(180, 185, 195, 255));
                }
            }

            if (statusText != null)
            {
                int total = 0;
                for (int i = 0; i < PageCount; i++)
                {
                    if (Pages[i] != null && Pages[i].childItems != null)
                        total += Pages[i].childItems.Count;
                }
                ScriptFontSwap.Apply(statusText, (CurrentPage + 1) + "/" + PageCount + " (" + total + ")");
            }
        }

        internal static void ClearExtraPages()
        {
            if (Pages == null)
                return;

            for (int i = 1; i < PageCount; i++)
            {
                var p = Pages[i];
                if (p == null)
                    continue;
                var items = new List<GameItem>(p.childItems);
                for (int j = 0; j < items.Count; j++)
                {
                    if (items[j] != null)
                        items[j].Destroy();
                }
            }
        }

        internal static void OnBeforeSave()
        {
            if (!Enabled || Pages == null)
                return;
            savedPageBeforeSave = CurrentPage;
            if (CurrentPage != 0)
                SwitchPage(0, false);
        }

        internal static void OnWriteSlotFile(PlayerStore store)
        {
            if (!Enabled || store == null || Pages == null)
                return;

            var data = store.ModData();
            for (int i = 1; i < PageCount; i++)
            {
                if (Pages[i] == null)
                    continue;
                string json = store.EncodeSaveItem("save_bag", Pages[i], null);
                data[ModDataPagePrefix + i] = json ?? "";
                if (Pages[i].handler != null)
                    Pages[i].handler.gameObject.SetActive(false);
            }
            data[ModDataActivePageKey] = savedPageBeforeSave.ToString();
        }

        internal static void OnAfterSave()
        {
            if (!Enabled || Pages == null)
                return;
            if (savedPageBeforeSave != CurrentPage)
                SwitchPage(savedPageBeforeSave, false);
            else
                RefreshBarUI();
        }

        internal static void OnBeforeDecodeMainInv()
        {
            if (!Enabled || Pages == null || Pages[0] == null)
                return;
            isDecodingMainInv = true;
            // Temporarily allow taller height so items from old vertical-expansion mods (e.g. 15 rows) don't get destroyed on load.
            EnsureGridSize(Pages[0], GridWidth, 24);
        }

        internal static void OnAfterDecodeMainInv(PlayerStore store)
        {
            if (!Enabled || !isDecodingMainInv || Pages == null || Pages[0] == null)
                return;

            isDecodingMainInv = false;

            if (store != null)
            {
                var data = store.ModData();
                for (int i = 1; i < PageCount; i++)
                {
                    if (Pages[i] == null)
                        continue;
                    string key = ModDataPagePrefix + i;
                    string json;
                    if (data.TryGetValue(key, out json) && !string.IsNullOrEmpty(json) && json != "{}")
                    {
                        store.DecodeSaveItem(json, Pages[i]);
                    }
                    if (Pages[i].handler != null)
                        Pages[i].handler.gameObject.SetActive(false);
                }
            }

            // Clamp page 0 back to GridHeight, then migrate any out-of-bounds items onto extra pages.
            EnsureGridSize(Pages[0], GridWidth, GridHeight);

            var overflowItems = new List<GameItem>();
            var page0Items = Pages[0].childItems;
            for (int i = 0; i < page0Items.Count; i++)
            {
                var item = page0Items[i];
                if (item != null && !item.CheckValidShapeState())
                    overflowItems.Add(item);
            }

            for (int i = 0; i < overflowItems.Count; i++)
            {
                var item = overflowItems[i];
                Pages[0].Expel(item);
                bool placed = false;
                for (int p = 1; p < PageCount; p++)
                {
                    if (Pages[p] != null && GraphUtils.TryAccept(Pages[p], item) != -1)
                    {
                        placed = true;
                        break;
                    }
                }
                if (!placed)
                {
                    Debug.LogWarning("[PagedWarehouse] Could not migrate overflow item '" + item.identifier + "' to pages 2-" + PageCount + "; keeping on page 1 if possible.");
                    GraphUtils.TryAccept(Pages[0], item);
                }
            }

            Pages[0].Validate();
            if (EmporiumEntry.Instance != null && EmporiumEntry.Instance.invWindow != null)
                EmporiumEntry.Instance.invWindow.Validate();
            RefreshBarUI();
        }
    }

    internal sealed class WarehousePageDriver : MonoBehaviour
    {
        private float refreshTimer;

        private void Update()
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null)
                return;

            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer >= 0.4f)
            {
                refreshTimer = 0f;
                PagedWarehouseMod.RefreshBarUI();
            }

            if (StoreUIManager.IsAnyTyping())
                return;

            if (Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.LeftBracket))
                PagedWarehouseMod.SwitchPage(PagedWarehouseMod.CurrentPage - 1, true);
            else if (Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.RightBracket))
                PagedWarehouseMod.SwitchPage(PagedWarehouseMod.CurrentPage + 1, true);
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "Start")]
    internal static class EmporiumStartPatch
    {
        private static void Postfix(EmporiumEntry __instance)
        {
            PagedWarehouseMod.ResetPages();
            PagedWarehouseMod.InitializeWarehouse(__instance);
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "SetSmallInv")]
    internal static class EmporiumSetSmallInvPatch
    {
        private static bool Prefix(EmporiumEntry __instance)
        {
            if (!PagedWarehouseMod.Enabled)
                return true;

            PagedWarehouseMod.InitializeWarehouse(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "SetBigInv")]
    internal static class EmporiumSetBigInvPatch
    {
        private static void Postfix(EmporiumEntry __instance)
        {
            if (!PagedWarehouseMod.Enabled)
                return;
            PagedWarehouseMod.EnsurePageDimensions();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "Validate", new Type[] { typeof(bool) })]
    internal static class EmporiumValidatePatch
    {
        private static void Postfix(EmporiumEntry __instance)
        {
            if (!PagedWarehouseMod.Enabled)
                return;
            PagedWarehouseMod.EnsureBarUI(__instance);
            PagedWarehouseMod.RefreshBarUI();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "GetInvItems")]
    internal static class EmporiumGetInvItemsPatch
    {
        private static void Postfix(EmporiumEntry __instance, ref List<GameItem> __result)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null)
                return;

            var combined = new List<GameItem>();
            var seen = new HashSet<GameItem>();
            if (__result != null)
            {
                for (int i = 0; i < __result.Count; i++)
                {
                    if (__result[i] != null && seen.Add(__result[i]))
                        combined.Add(__result[i]);
                }
            }

            for (int p = 0; p < PagedWarehouseMod.Pages.Length; p++)
            {
                var page = PagedWarehouseMod.Pages[p];
                if (page == null || page == __instance.invElement)
                    continue;
                var items = page.childItems;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null && seen.Add(items[i]))
                        combined.Add(items[i]);
                }
            }
            __result = combined;
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "GetAllItems")]
    internal static class EmporiumGetAllItemsPatch
    {
        private static void Postfix(EmporiumEntry __instance, List<GameItem> __result)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null || __result == null)
                return;

            var seen = new HashSet<GameItem>(__result);
            for (int p = 0; p < PagedWarehouseMod.Pages.Length; p++)
            {
                var page = PagedWarehouseMod.Pages[p];
                if (page == null || page == __instance.invElement)
                    continue;
                var items = GraphUtils.FindAllChildrenType<GameItem>(page, null, null);
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null && seen.Add(items[i]))
                        __result.Add(items[i]);
                }
            }
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "GetAllOwnedItems", new Type[] { typeof(bool), typeof(bool) })]
    internal static class EmporiumGetAllOwnedItemsPatch
    {
        private static void Postfix(EmporiumEntry __instance, List<GameItem> __result)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null || __result == null)
                return;

            var seen = new HashSet<GameItem>(__result);
            for (int p = 0; p < PagedWarehouseMod.Pages.Length; p++)
            {
                var page = PagedWarehouseMod.Pages[p];
                if (page == null || page == __instance.invElement)
                    continue;
                var items = GraphUtils.FindAllChildrenType<GameItem>(page, null, null);
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null && GeneralHelper.IsItemOwned(items[i]) && seen.Add(items[i]))
                        __result.Add(items[i]);
                }
            }
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "GetAllOwnedItemsShallow", new Type[] { typeof(bool) })]
    internal static class EmporiumGetAllOwnedItemsShallowPatch
    {
        private static void Postfix(EmporiumEntry __instance, List<GameItem> __result)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null || __result == null)
                return;

            var seen = new HashSet<GameItem>(__result);
            for (int p = 0; p < PagedWarehouseMod.Pages.Length; p++)
            {
                var page = PagedWarehouseMod.Pages[p];
                if (page == null || page == __instance.invElement)
                    continue;
                var items = page.childItems;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null && GeneralHelper.IsItemOwned(items[i]) && seen.Add(items[i]))
                        __result.Add(items[i]);
                }
            }
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TryAddToPlayerInv", new Type[] { typeof(GameItem) })]
    internal static class EmporiumTryAddToPlayerInvPatch
    {
        private static bool Prefix(EmporiumEntry __instance, GameItem gameItem)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null || gameItem == null)
                return true;

            if (__instance.backInvinvElement != null && GraphUtils.TryAccept(__instance.backInvinvElement, gameItem) != -1)
                return false;

            // Try currently active page first, then remaining pages in order.
            int cur = PagedWarehouseMod.CurrentPage;
            if (cur >= 0 && cur < PagedWarehouseMod.Pages.Length && PagedWarehouseMod.Pages[cur] != null)
            {
                if (GraphUtils.TryAccept(PagedWarehouseMod.Pages[cur], gameItem) != -1)
                {
                    PagedWarehouseMod.RefreshBarUI();
                    return false;
                }
            }

            for (int i = 0; i < PagedWarehouseMod.Pages.Length; i++)
            {
                if (i == cur || PagedWarehouseMod.Pages[i] == null)
                    continue;
                if (GraphUtils.TryAccept(PagedWarehouseMod.Pages[i], gameItem) != -1)
                {
                    PagedWarehouseMod.RefreshBarUI();
                    return false;
                }
            }

            if (__instance.showcaseElement != null)
                GraphUtils.TryAccept(__instance.showcaseElement, gameItem);

            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "SaveGame")]
    internal static class PlayerStoreSavePatch
    {
        private static void Prefix()
        {
            PagedWarehouseMod.OnBeforeSave();
        }

        private static void Finalizer()
        {
            PagedWarehouseMod.OnAfterSave();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "WriteSlotFile")]
    internal static class PlayerStoreWriteSlotPatch
    {
        private static void Prefix(PlayerStore __instance)
        {
            PagedWarehouseMod.OnWriteSlotFile(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "LoadGame")]
    internal static class PlayerStoreLoadPatch
    {
        private static void Prefix()
        {
            if (!PagedWarehouseMod.Enabled)
                return;
            PagedWarehouseMod.SwitchPage(0, false);
            PagedWarehouseMod.ClearExtraPages();
        }

        private static void Postfix(PlayerStore __instance)
        {
            if (!PagedWarehouseMod.Enabled || __instance == null)
                return;
            PagedWarehouseMod.EnsurePageDimensions();
            string pageStr;
            int target;
            if (__instance.ModData().TryGetValue("paged_warehouse_active_page", out pageStr) && int.TryParse(pageStr, out target))
                PagedWarehouseMod.SwitchPage(target, false);
            else
                PagedWarehouseMod.RefreshBarUI();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "DecodeSaveItem", new Type[] { typeof(string), typeof(GameInventory) })]
    internal static class PlayerStoreDecodeSaveItemPatch
    {
        private static void Prefix(GameInventory gameInventory)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null)
                return;
            if (gameInventory == PagedWarehouseMod.Pages[0])
                PagedWarehouseMod.OnBeforeDecodeMainInv();
        }

        private static void Postfix(PlayerStore __instance, GameInventory gameInventory)
        {
            if (!PagedWarehouseMod.Enabled || PagedWarehouseMod.Pages == null)
                return;
            if (gameInventory == PagedWarehouseMod.Pages[0])
                PagedWarehouseMod.OnAfterDecodeMainInv(__instance);
        }
    }
}
