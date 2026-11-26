using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Moompie.PagedWarehouse
{
    public sealed class PagedWarehouseMod : IMod
    {
        internal const int PageCount = 6;
        internal const int GridWidth = 24;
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

        private static Sprite frameSprite;
        private static Sprite btnDefaultSprite;
        private static Sprite btnActiveSprite;
        private static Sprite btnEmptySprite;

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
                PositionBar(entry);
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
            PositionBar(entry);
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
                PositionBar(EmporiumEntry.Instance);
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

            PositionBar(EmporiumEntry.Instance);
            RefreshBarUI();
            if (OverlayHandler.current != null)
                OverlayHandler.current.UpdateInventoryStateUI();

            if (playSound && EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioButton1 != null)
                EmporiumAudioPlayer.Instance.audioButton1.Play();
        }

        private static void EnsureSpritesLoaded()
        {
            if (frameSprite == null)
                frameSprite = MachineryStyle.BevelFrame;
            if (btnDefaultSprite == null)
                btnDefaultSprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_up");
            if (btnActiveSprite == null)
                btnActiveSprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_up_green");
            if (btnEmptySprite == null)
                btnEmptySprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_disabled");
        }

        internal static void EnsureBarUI(EmporiumEntry entry)
        {
            if (!Enabled || entry == null || entry.invWindow == null || entry.invWindow.handler == null)
                return;

            var host = entry.invWindow.handler.gameObject;
            if (barRoot != null && barRoot.transform.parent == host.transform)
            {
                PositionBar(entry);
                return;
            }

            if (barRoot != null)
                UnityEngine.Object.Destroy(barRoot);

            EnsureSpritesLoaded();

            const float pad = 4f;
            const float gap = 2f;
            const float arrowW = 16f;
            const float pageW = 18f;
            const float btnH = 15f;
            const float statusW = 48f;
            float totalW = pad + arrowW + gap + PageCount * (pageW + gap) + arrowW + gap + statusW + pad;
            float totalH = 21f;

            barRoot = new GameObject("Moompie.PagedWarehouse.Bar", typeof(RectTransform));
            barRoot.transform.SetParent(host.transform, false);

            var rect = (RectTransform)barRoot.transform;
            // PixelWindow.handler has top-left anchor/pivot (0, 1) and does NOT track invWindow.widthPixels via sizeDelta.
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(totalW, totalH);
            PositionBar(entry);

            var layout = barRoot.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var bg = barRoot.AddComponent<Image>();
            if (frameSprite != null)
            {
                bg.sprite = frameSprite;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = MachineryStyle.PANEL;
            }

            barRoot.AddComponent<WarehousePageDriver>();

            float cursorX = pad;
            CreatePixelPageButton(barRoot.transform, "PrevBtn", new Vector2(cursorX, 0f), new Vector2(arrowW, btnH), "<", delegate
            {
                SwitchPage(CurrentPage - 1, true);
            });
            cursorX += arrowW + gap;

            pageButtons = new Button[PageCount];
            pageButtonImages = new Image[PageCount];
            pageButtonTexts = new TextMeshProUGUI[PageCount];

            for (int i = 0; i < PageCount; i++)
            {
                int pageIndex = i;
                var btnGo = CreatePixelPageButton(
                    barRoot.transform,
                    "PageBtn" + (i + 1),
                    new Vector2(cursorX, 0f),
                    new Vector2(pageW, btnH),
                    (i + 1).ToString(),
                    delegate { SwitchPage(pageIndex, true); });

                pageButtons[i] = btnGo.GetComponent<Button>();
                pageButtonImages[i] = btnGo.GetComponent<Image>();
                pageButtonTexts[i] = btnGo.GetComponentInChildren<TextMeshProUGUI>();
                cursorX += pageW + gap;
            }

            CreatePixelPageButton(barRoot.transform, "NextBtn", new Vector2(cursorX, 0f), new Vector2(arrowW, btnH), ">", delegate
            {
                SwitchPage(CurrentPage + 1, true);
            });
            cursorX += arrowW + gap;

            var statusGo = new GameObject("StatusLabel", typeof(RectTransform));
            statusGo.transform.SetParent(barRoot.transform, false);
            var statusRect = (RectTransform)statusGo.transform;
            statusRect.anchorMin = new Vector2(0f, 0.5f);
            statusRect.anchorMax = new Vector2(0f, 0.5f);
            statusRect.pivot = new Vector2(0f, 0.5f);
            statusRect.anchoredPosition = new Vector2(cursorX, 0f);
            statusRect.sizeDelta = new Vector2(statusW, btnH);

            statusText = statusGo.AddComponent<TextMeshProUGUI>();
            ApplyGameFont(statusText);
            statusText.fontSize = 9f;
            statusText.color = MachineryStyle.BODY_TEXT;
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.enableWordWrapping = false;
            statusText.raycastTarget = false;
        }

        internal static void PositionBar(EmporiumEntry entry)
        {
            if (barRoot == null || entry == null || entry.invWindow == null)
                return;

            var rect = (RectTransform)barRoot.transform;
            float w = entry.invWindow.widthPixels > 0 ? (float)entry.invWindow.widthPixels : 388f;
            rect.anchoredPosition = new Vector2(Mathf.Round(w * 0.5f), 2f);
        }

        private static GameObject CreatePixelPageButton(Transform parent, string name, Vector2 pos, Vector2 size, string label, Action onClick)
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
            if (btnDefaultSprite != null)
            {
                img.sprite = btnDefaultSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.color = MachineryStyle.PANEL;
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.06f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.04f;
            btn.colors = colors;
            btn.onClick.AddListener(delegate { onClick(); });

            var captionGo = new GameObject("Text", typeof(RectTransform));
            captionGo.transform.SetParent(go.transform, false);
            var tmp = captionGo.AddComponent<TextMeshProUGUI>();
            ApplyGameFont(tmp);
            tmp.rectTransform.anchorMin = Vector2.zero;
            tmp.rectTransform.anchorMax = Vector2.one;
            tmp.rectTransform.offsetMin = new Vector2(1f, 0f);
            tmp.rectTransform.offsetMax = new Vector2(-1f, 0f);
            tmp.fontSize = 9f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = MachineryStyle.BODY_TEXT;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            ScriptFontSwap.Apply(tmp, label);

            var hoverTint = go.AddComponent<PixelButtonHoverTint>();
            hoverTint.label = tmp;
            hoverTint.normalColor = MachineryStyle.BODY_TEXT;
            hoverTint.hoverColor = MachineryStyle.TAB_TEXT_HOVER;

            return go;
        }

        private static void ApplyGameFont(TextMeshProUGUI tmp)
        {
            var uiFont = CustomUIMachineryStyle.Font();
            if (uiFont != null)
            {
                tmp.font = uiFont;
                return;
            }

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

            EnsureSpritesLoaded();

            for (int i = 0; i < PageCount; i++)
            {
                bool active = (i == CurrentPage);
                bool hasItems = Pages[i] != null && Pages[i].childItems != null && Pages[i].childItems.Count > 0;

                if (pageButtonImages[i] != null)
                {
                    Sprite targetSprite = active ? btnActiveSprite : (hasItems ? btnDefaultSprite : btnEmptySprite);
                    if (targetSprite != null)
                    {
                        pageButtonImages[i].sprite = targetSprite;
                        pageButtonImages[i].type = Image.Type.Sliced;
                        pageButtonImages[i].pixelsPerUnitMultiplier = 1f;
                        pageButtonImages[i].color = Color.white;
                    }
                    else
                    {
                        pageButtonImages[i].color = active
                            ? (Color)new Color32(52, 118, 108, 255)
                            : (hasItems ? (Color)new Color32(55, 68, 84, 255) : (Color)new Color32(36, 40, 48, 255));
                    }
                }

                if (pageButtonTexts[i] != null)
                {
                    string txt = hasItems && !active ? (i + 1) + "*" : (i + 1).ToString();
                    ScriptFontSwap.Apply(pageButtonTexts[i], txt);
                    Color baseColor = active
                        ? MachineryStyle.TAB_TEXT_ACTIVE
                        : (hasItems ? MachineryStyle.TAB_TEXT_HOVER : MachineryStyle.BUTTON_TEXT_DISABLED);

                    var hoverTint = pageButtons[i] != null ? pageButtons[i].GetComponent<PixelButtonHoverTint>() : null;
                    if (hoverTint != null)
                    {
                        hoverTint.normalColor = baseColor;
                        hoverTint.hoverColor = MachineryStyle.TAB_TEXT_HOVER;
                        if (!hoverTint.isHovered)
                            pageButtonTexts[i].color = baseColor;
                    }
                    else
                    {
                        pageButtonTexts[i].color = baseColor;
                    }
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
            // Temporarily allow larger bounds so items from previous 28-wide or 15-row builds decode cleanly before migrating.
            EnsureGridSize(Pages[0], Math.Max(GridWidth, 28), 24);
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

            // Clamp page 0 back to vanilla 24x10 dimensions, then migrate any out-of-bounds items onto extra pages.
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
            if (EmporiumEntry.Instance != null)
            {
                if (EmporiumEntry.Instance.invWindow != null)
                    EmporiumEntry.Instance.invWindow.Validate();
                EmporiumEntry.Instance.Validate(true);
                PositionBar(EmporiumEntry.Instance);
            }
            RefreshBarUI();
        }
    }

    internal sealed class PixelButtonHoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal TextMeshProUGUI label;
        internal Color normalColor;
        internal Color hoverColor;
        internal bool isHovered;

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            if (label != null)
                label.color = hoverColor;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            if (label != null)
                label.color = normalColor;
        }

        private void OnDisable()
        {
            isHovered = false;
            if (label != null)
                label.color = normalColor;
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
            PagedWarehouseMod.PositionBar(__instance);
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
            PagedWarehouseMod.PositionBar(__instance);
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
