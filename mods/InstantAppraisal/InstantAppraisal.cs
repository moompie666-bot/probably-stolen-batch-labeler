using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Moompie.InstantAppraisal
{
    public sealed class InstantAppraisalMod : IMod
    {
        internal static bool Enabled;
        internal static bool TooltipRevealActive = true;

        private static GameObject hudRoot;
        private static Image hudToggleImage;
        private static TextMeshProUGUI hudToggleLabel;
        private static GameObject negoButtonRoot;
        private static GameObject inspectButtonRoot;

        private static Sprite frameSprite;
        private static Sprite btnGreenSprite;
        private static Sprite btnBlueSprite;
        private static Sprite btnDisabledSprite;

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            TooltipRevealActive = true;
            Debug.Log("[InstantAppraisal] Enabled.");
            TryEnsureAllButtons();
        }

        public void OnDisable()
        {
            Enabled = false;
            DestroySafe(hudRoot);
            hudRoot = null;
            hudToggleImage = null;
            hudToggleLabel = null;
            DestroySafe(negoButtonRoot);
            negoButtonRoot = null;
            DestroySafe(inspectButtonRoot);
            inspectButtonRoot = null;
        }

        private static void DestroySafe(GameObject go)
        {
            if (go != null)
                UnityEngine.Object.Destroy(go);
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

        private static void EnsurePixelSprites()
        {
            if (frameSprite == null)
                frameSprite = MachineryStyle.BevelFrame;
            if (btnGreenSprite == null)
                btnGreenSprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_up_green");
            if (btnBlueSprite == null)
                btnBlueSprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_up_blue");
            if (btnDisabledSprite == null)
                btnDisabledSprite = RenderHandler.TryLoadFromAtlas("Window/elements_inner", "button_disabled");
        }

        private static void ApplyFont(TextMeshProUGUI tmp)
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

        internal static void TryEnsureAllButtons()
        {
            if (!Enabled)
                return;

            try
            {
                EnsureHudOverlay();
                if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.uiObject != null)
                    EnsureNegoButton(NegociationUIManager.Instance.uiObject);
                if (InspectionUIManager.Instance != null && InspectionUIManager.Instance.panel != null)
                    EnsureInspectButton(InspectionUIManager.Instance.panel);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[InstantAppraisal] UI attach deferred: " + ex.Message);
            }
        }

        internal static void EnsureHudOverlay()
        {
            if (!Enabled || hudRoot != null)
                return;

            Transform parent = null;
            if (RenderHandler.current != null && RenderHandler.current.windowUICanvas != null)
                parent = RenderHandler.current.windowUICanvas.transform;
            else if (StoreUIManager.Instance != null && StoreUIManager.Instance.primaryCanvas != null)
                parent = StoreUIManager.Instance.primaryCanvas.transform;

            if (parent == null)
                return;

            EnsurePixelSprites();

            hudRoot = new GameObject("Moompie.InstantAppraisal.HUD", typeof(RectTransform));
            hudRoot.transform.SetParent(parent, false);
            var rootRect = (RectTransform)hudRoot.transform;
            rootRect.anchorMin = new Vector2(1f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(1f, 1f);
            rootRect.anchoredPosition = new Vector2(-10f, -38f);
            rootRect.sizeDelta = new Vector2(150f, 22f);

            var bg = hudRoot.AddComponent<Image>();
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

            hudRoot.AddComponent<AppraisalHotkeyDriver>();

            CreatePixelHudButton(
                hudRoot.transform,
                "RevealAllBtn",
                new Vector2(4f, 0f),
                new Vector2(70f, 16f),
                btnGreenSprite,
                T("一键鉴定", "Appraise"),
                9f,
                delegate { RevealAllItems(true); });

            var toggleBtn = CreatePixelHudButton(
                hudRoot.transform,
                "ToggleTooltipBtn",
                new Vector2(76f, 0f),
                new Vector2(70f, 16f),
                TooltipRevealActive ? btnBlueSprite : btnDisabledSprite,
                GetToggleCaption(),
                9f,
                ToggleTooltipReveal);

            hudToggleImage = toggleBtn.GetComponent<Image>();
            hudToggleLabel = toggleBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        internal static void EnsureNegoButton(GameObject uiObject)
        {
            if (!Enabled || uiObject == null)
                return;

            if (negoButtonRoot != null && negoButtonRoot.transform.parent == uiObject.transform)
                return;

            DestroySafe(negoButtonRoot);
            negoButtonRoot = CreateNativePanelButton(
                uiObject.transform,
                "Moompie.InstantAppraisal.NegoBtn",
                true,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(16f, 14f),
                new Vector2(150f, 28f),
                T("一键鉴定真实品质", "Reveal True Quality"),
                13f,
                delegate { RevealAllItems(true); });
        }

        internal static void EnsureInspectButton(GameObject panel)
        {
            if (!Enabled || panel == null)
                return;

            if (inspectButtonRoot != null && inspectButtonRoot.transform.parent == panel.transform)
            {
                UpdateInspectButtonLabel();
                return;
            }

            DestroySafe(inspectButtonRoot);
            inspectButtonRoot = CreateNativePanelButton(
                panel.transform,
                "Moompie.InstantAppraisal.InspectBtn",
                false,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-18f, -14f),
                new Vector2(160f, 30f),
                T("一键鉴定 / 填估值", "Instant Appraise"),
                13f,
                delegate { RevealAllItems(true); });

            UpdateInspectButtonLabel();
        }

        internal static void UpdateInspectButtonLabel()
        {
            if (inspectButtonRoot == null)
                return;
            var tmp = inspectButtonRoot.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp == null)
                return;

            bool isAppraisalItem = InspectionUIManager.Instance != null
                && InspectionUIManager.Instance.currentInspectingItem != null
                && InspectionUIManager.Instance.currentInspectingItem.IsTag("APPRAISAL_ITEM");

            string text = isAppraisalItem
                ? T("一键填入真实估值", "Fill True Appraisal")
                : T("一键鉴定真实品质", "Instant Appraise");
            ScriptFontSwap.Apply(tmp, text);
        }

        private static string GetToggleCaption()
        {
            return TooltipRevealActive
                ? T("透视:开", "Peek:ON")
                : T("透视:关", "Peek:OFF");
        }

        internal static void ToggleTooltipReveal()
        {
            if (!Enabled)
                return;

            TooltipRevealActive = !TooltipRevealActive;
            RefreshHudToggleVisuals();
            if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioButton1 != null)
                EmporiumAudioPlayer.Instance.audioButton1.Play();

            if (StoreUIManager.Instance != null)
            {
                StoreUIManager.Instance.Notify(
                    TooltipRevealActive
                        ? T("真实品质透视已开启 (F8 切换)。", "True quality peek enabled (F8 to toggle).")
                        : T("真实品质透视已关闭 (F8 切换)。", "True quality peek disabled (F8 to toggle)."));
            }
        }

        private static void RefreshHudToggleVisuals()
        {
            EnsurePixelSprites();
            if (hudToggleImage != null)
            {
                Sprite target = TooltipRevealActive ? btnBlueSprite : btnDisabledSprite;
                if (target != null)
                {
                    hudToggleImage.sprite = target;
                    hudToggleImage.type = Image.Type.Sliced;
                    hudToggleImage.pixelsPerUnitMultiplier = 1f;
                    hudToggleImage.color = Color.white;
                }
            }
            if (hudToggleLabel != null)
            {
                ScriptFontSwap.Apply(hudToggleLabel, GetToggleCaption());
                Color c = TooltipRevealActive ? MachineryStyle.TAB_TEXT_ACTIVE : MachineryStyle.BUTTON_TEXT_DISABLED;
                var hover = hudToggleImage != null ? hudToggleImage.GetComponent<HudHoverTint>() : null;
                if (hover != null)
                {
                    hover.normalColor = c;
                    if (!hover.isHovered)
                        hudToggleLabel.color = c;
                }
                else
                {
                    hudToggleLabel.color = c;
                }
            }
        }

        private static GameObject CreatePixelHudButton(
            Transform parent,
            string name,
            Vector2 anchoredPos,
            Vector2 size,
            Sprite pixelSprite,
            string label,
            float fontSize,
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var bg = go.AddComponent<Image>();
            if (pixelSprite != null)
            {
                bg.sprite = pixelSprite;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = MachineryStyle.PANEL;
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.06f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.04f;
            btn.colors = colors;
            btn.onClick.AddListener(delegate { onClick(); });

            var textGo = new GameObject("Caption", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            ApplyFont(tmp);
            tmp.rectTransform.anchorMin = Vector2.zero;
            tmp.rectTransform.anchorMax = Vector2.one;
            tmp.rectTransform.offsetMin = new Vector2(2f, 0f);
            tmp.rectTransform.offsetMax = new Vector2(-2f, 0f);
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = MachineryStyle.TAB_TEXT_ACTIVE;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            ScriptFontSwap.Apply(tmp, label);

            var hover = go.AddComponent<HudHoverTint>();
            hover.label = tmp;
            hover.normalColor = MachineryStyle.TAB_TEXT_ACTIVE;
            hover.hoverColor = MachineryStyle.TAB_TEXT_HOVER;

            return go;
        }

        private static GameObject CreateNativePanelButton(
            Transform parent,
            string name,
            bool preferPaperPrefab,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            string label,
            float fontSize,
            Action onClick)
        {
            GameObject go = null;
            if (preferPaperPrefab && CustomUIManager.Instance != null)
            {
                var prefab = CustomUIManager.Instance.GetPrefab(CustomUIManager.ElementKind.Button, false);
                if (prefab != null)
                    go = UnityEngine.Object.Instantiate(prefab, parent, false);
            }

            if (go == null)
                go = CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, parent);

            if (go != null)
            {
                go.name = name;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var img = go.AddComponent<Image>();
                if (MachineryStyle.ButtonNormal != null)
                {
                    img.sprite = MachineryStyle.ButtonNormal;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 0.5f;
                    img.color = Color.white;
                }
                else
                {
                    img.color = MachineryStyle.LABEL_PLATE;
                }
                var b = go.AddComponent<Button>();
                b.targetGraphic = img;
                if (MachineryStyle.ButtonHover != null && MachineryStyle.ButtonPressed != null)
                {
                    b.transition = Selectable.Transition.SpriteSwap;
                    var ss = b.spriteState;
                    ss.highlightedSprite = MachineryStyle.ButtonHover;
                    ss.pressedSprite = MachineryStyle.ButtonPressed;
                    b.spriteState = ss;
                }
                var textGo = new GameObject("label", typeof(RectTransform));
                textGo.transform.SetParent(go.transform, false);
                var labelTmp = textGo.AddComponent<TextMeshProUGUI>();
                labelTmp.rectTransform.anchorMin = Vector2.zero;
                labelTmp.rectTransform.anchorMax = Vector2.one;
                labelTmp.rectTransform.offsetMin = new Vector2(4f, 0f);
                labelTmp.rectTransform.offsetMax = new Vector2(-4f, 0f);
                labelTmp.color = MachineryStyle.BUTTON_TEXT;
                labelTmp.alignment = TextAlignmentOptions.Center;
                labelTmp.raycastTarget = false;
            }

            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            var btn = go.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(delegate { onClick(); });
            }

            var tmp = go.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                ApplyFont(tmp);
                tmp.fontSize = fontSize;
                tmp.enableWordWrapping = false;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
                ScriptFontSwap.Apply(tmp, label);
            }

            return go;
        }

        internal static void RevealAllItems(bool showNotification)
        {
            if (!Enabled)
                return;

            TooltipRevealActive = true;
            RefreshHudToggleVisuals();

            int revealedItems = 0;
            int revealedFeatures = 0;
            var visited = new HashSet<GameItem>();

            Action<GameItem> processItem = delegate(GameItem item)
            {
                if (item == null || !visited.Add(item))
                    return;

                bool itemChanged = false;
                bool owned = GeneralHelper.IsItemOwned(item);

                if (item.itemFeatures != null)
                {
                    for (int i = 0; i < item.itemFeatures.Count; i++)
                    {
                        var f = item.itemFeatures[i];
                        if (f == null || f.isDisabled)
                            continue;

                        if (!f.IsFeatureDiscovered())
                        {
                            f.SetFeatureDiscovered(true);
                            revealedFeatures++;
                            itemChanged = true;
                        }

                        // Only auto-expose unowned (customer) items so player's fake labels on owned stock remain intact.
                        if (!owned && !f.IsExposed() &&
                            (f.featureType == ItemFeature.FeatureType.Normale ||
                             f.featureType == ItemFeature.FeatureType.Event ||
                             f.featureType == ItemFeature.FeatureType.Special))
                        {
                            f.SetExposed(true);
                            revealedFeatures++;
                            itemChanged = true;
                        }
                    }
                }

                if (item.IsTag("INGOT_PURITY_TAG") && item.FindItemFeatureByID("INGOT_PURITY_INCONCLUSIVE") != null)
                {
                    item.RemoveItemFeatureByID("INGOT_PURITY_INCONCLUSIVE");
                    itemChanged = true;
                }

                if (itemChanged)
                    revealedItems++;
            };

            if (EmporiumEntry.Instance != null)
            {
                var all = EmporiumEntry.Instance.GetAllItems();
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                        processItem(all[i]);
                }
            }

            if (PlayerStore.HasInstance && PlayerStore.Instance.currentNegociatedItem != null)
                processItem(PlayerStore.Instance.currentNegociatedItem);
            if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.currentNegociatedItem != null)
                processItem(NegociationUIManager.Instance.currentNegociatedItem);
            if (InspectionUIManager.Instance != null && InspectionUIManager.Instance.currentInspectingItem != null)
                processItem(InspectionUIManager.Instance.currentInspectingItem);

            string appraisalNote = null;
            var inspect = InspectionUIManager.Instance;
            if (inspect != null && inspect.panel != null && inspect.panel.activeSelf && inspect.currentInspectingItem != null)
            {
                var cur = inspect.currentInspectingItem;
                if (cur.IsTag("APPRAISAL_ITEM"))
                {
                    int correctValue = AppraisalHelper.GetCorrectBaseValue(cur);
                    if (correctValue > 0)
                    {
                        cur.ModifyTag("APPRAISAL_DEFAULT_VALUE", delegate(TagState state) { state.SetInt(correctValue); }, false);
                        if (inspect.apprisalServiceInputField != null)
                            inspect.apprisalServiceInputField.text = correctValue.ToString();
                        appraisalNote = T("真实估值已填入: " + correctValue, "True appraisal filled: " + correctValue);
                    }
                }
                else
                {
                    string defectSummary = DescribeInspectionVerdict(cur);
                    if (!string.IsNullOrEmpty(defectSummary))
                        appraisalNote = defectSummary;
                }
            }

            if (NegociationUIManager.Instance != null)
                NegociationUIManager.Instance.RefreshUI();
            if (NotebookUIManager.Instance != null)
                NotebookUIManager.Instance.UpdateUI();
            if (OverlayHandler.current != null)
                OverlayHandler.current.UpdateInventoryStateUI();
            if (EmporiumAudioPlayer.Instance != null)
                EmporiumAudioPlayer.Instance.PlayBeatVictory();

            if (showNotification && StoreUIManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(appraisalNote))
                    StoreUIManager.Instance.Notify(appraisalNote);
                else if (revealedItems > 0)
                    StoreUIManager.Instance.Notify(T(
                        "已一键鉴定 " + revealedItems + " 件物品 (" + revealedFeatures + " 项真实品质)。",
                        "Revealed true quality on " + revealedItems + " item(s)."));
                else
                    StoreUIManager.Instance.Notify(T(
                        "所有物品真实品质已揭示，悬停即可查看。",
                        "All items revealed. Hover any item to see true quality."));
            }
        }

        internal static string DescribeInspectionVerdict(GameItem item)
        {
            if (item == null)
                return null;

            string category = null;
            string genuineId = null;
            if (item.IsTag("CIGARETTE_TAG"))
            {
                category = ItemFeatureList.CATEGORY_GENUINE_CIGARETTE;
                genuineId = "genuineCigarette";
            }
            else if (item.IsTag("FOOD_STAMP_TAG"))
            {
                category = ItemFeatureList.CATEGORY_GENUINE_STAMP;
                genuineId = "genuineStamp";
            }
            else if (item.IsTag("INS_INJECTOR_TAG"))
            {
                category = ItemFeatureList.CATEGORY_GENUINE_INJECTOR;
                genuineId = "genuineInjector";
            }
            else if (item.IsTag("BERRY_TAG"))
            {
                int q = item.GetTagReadonly("BERRY_CONDITION_INT").GetInt();
                return T("浆果真实品质值: " + q, "Berry Quality: " + q);
            }

            if (category == null)
                return null;

            var feat = item.FindItemFeatureByCategory(category);
            if (feat == null || feat.realCondition == null)
                return null;

            bool isGenuine = string.Equals(feat.realCondition.identifier, genuineId, StringComparison.Ordinal);
            return isGenuine
                ? T("鉴定结果: 正品 (" + feat.realCondition.display + ")", "Result: Genuine (" + feat.realCondition.display + ")")
                : T("鉴定结果: 赝品/异常 (" + feat.realCondition.display + ")", "Result: Counterfeit/Issue (" + feat.realCondition.display + ")");
        }

        internal static void AppendTrueQualityTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!Enabled || !TooltipRevealActive || builder == null || item == null)
                return;

            var lines = new List<KeyValuePair<string, RenderHandler.ColorPalette>>();

            if (item.IsTag("APPRAISAL_ITEM"))
            {
                bool devAlreadyShows = PlayerStore.HasInstance && PlayerStore.Instance.devMode;
                if (!devAlreadyShows)
                {
                    int correctValue = AppraisalHelper.GetCorrectBaseValue(item);
                    if (correctValue > 0)
                    {
                        lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(
                            T("真实估值: " + correctValue + " 信用点", "True Value: " + correctValue + " cr"),
                            RenderHandler.ColorPalette.Yellow));
                    }
                }
            }

            if (item.IsTag("INGOT_PURITY_TAG"))
            {
                var feat = item.FindItemFeatureByID("INGOT_PURITY_TAG");
                if (feat == null || !feat.IsFeatureDiscovered())
                {
                    string purityKey = IngotPurityHelper.GetPurity(item);
                    IngotPurityHelper.IngotPurity purityInfo;
                    if (!string.IsNullOrEmpty(purityKey) && IngotPurityHelper.ingotPurities.TryGetValue(purityKey, out purityInfo))
                    {
                        lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(
                            T("真实纯度: ", "True Purity: ") + purityInfo.PurityDisplay + " (" + (purityInfo.ValueMod >= 0 ? "+" : "") + purityInfo.ValueMod + "%)",
                            purityInfo.ValueMod >= 0 ? RenderHandler.ColorPalette.LightGreen : RenderHandler.ColorPalette.LightRed));
                    }
                }
            }

            if (item.IsTag("DURABILITY_TAG"))
            {
                var feat = item.FindItemFeatureByID("DURABILITY_TAG");
                if (feat == null || !feat.IsFeatureDiscovered())
                {
                    string durStr = DurabilityHelper.GetRealDisplayString(item);
                    if (!string.IsNullOrEmpty(durStr))
                    {
                        lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(
                            T("真实耐久: ", "True Durability: ") + durStr,
                            RenderHandler.ColorPalette.LightCyan));
                    }
                }
            }

            if (item.IsTag("WINE_SCORE_INT") && !(PlayerStore.HasInstance && PlayerStore.Instance.devMode))
            {
                int score = item.GetTagReadonly("WINE_SCORE_INT").GetInt();
                lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(
                    T("酒品评分: ", "Wine Score: ") + score,
                    RenderHandler.ColorPalette.LightCyan));
            }

            if (item.IsTag("BERRY_TAG") && !(PlayerStore.HasInstance && PlayerStore.Instance.devMode))
            {
                int bq = item.GetTagReadonly("BERRY_CONDITION_INT").GetInt();
                lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(
                    T("浆果品质: ", "Berry Quality: ") + bq,
                    RenderHandler.ColorPalette.LightCyan));
            }

            if (item.itemFeatures != null)
            {
                for (int i = 0; i < item.itemFeatures.Count; i++)
                {
                    var f = item.itemFeatures[i];
                    if (f == null || f.isDisabled)
                        continue;

                    if (f.identifier == "INGOT_PURITY_TAG" && !f.IsFeatureDiscovered())
                        continue;

                    string realDisp = f.GetBaseRealDisplay();
                    string fakeDisp = f.GetBaseFakeDisplay();
                    int realMod = f.GetActualValueModifier();
                    int fakeMod = f.GetFakeValueModifier();
                    bool mismatch = !string.Equals(realDisp, fakeDisp, StringComparison.Ordinal) || realMod != fakeMod;
                    bool isQualityTrait =
                        f.category == ItemFeatureList.CATEGORY_EQUIPMENT_CONDITION ||
                        f.category == ItemFeatureList.CATEGORY_INGOT_PURITY ||
                        f.category == ItemFeatureList.CATEGORY_WATER_PURITY ||
                        f.category == ItemFeatureList.CATEGORY_CHEMICAL_PURITY ||
                        f.category == ItemFeatureList.CATEGORY_WINE_QUALITY ||
                        f.category == ItemFeatureList.CATEGORY_GENUINE_CIGARETTE ||
                        f.category == ItemFeatureList.CATEGORY_GENUINE_STAMP ||
                        f.category == ItemFeatureList.CATEGORY_GENUINE_INJECTOR ||
                        f.category == ItemFeatureList.CATEGORY_FRESHNESS ||
                        f.category == ItemFeatureList.CATEGORY_REPLICA ||
                        f.category == ItemFeatureList.CATEGORY_RUSTED ||
                        f.category == ItemFeatureList.CATEGORY_DENTED ||
                        f.category == ItemFeatureList.CATEGORY_EXPIRED ||
                        f.category == ItemFeatureList.CATEGORY_OPEN_BOX ||
                        f.category == ItemFeatureList.CATEGORY_MODULE_STUCK;

                    if (!mismatch && f.IsExposed() && f.IsFeatureDiscovered() && !isQualityTrait)
                        continue;
                    if (!mismatch && !isQualityTrait && f.IsFeatureDiscovered())
                        continue;

                    if (string.IsNullOrEmpty(realDisp))
                        continue;

                    string modStr = " (" + (realMod >= 0 ? "+" : "") + realMod + "%)";
                    string prefix = mismatch ? T("[真实/伪装] ", "[True/Fake] ") : "· ";
                    string suffix = mismatch && !string.IsNullOrEmpty(fakeDisp)
                        ? T(" [表象: ", " [Shown: ") + fakeDisp + "]"
                        : "";

                    RenderHandler.ColorPalette color = RenderHandler.ColorPalette.LightCyan;
                    if (realMod < fakeMod || (mismatch && realMod < 0))
                        color = RenderHandler.ColorPalette.LightRed;
                    else if (realMod > fakeMod || realMod > 0)
                        color = RenderHandler.ColorPalette.LightGreen;

                    lines.Add(new KeyValuePair<string, RenderHandler.ColorPalette>(prefix + realDisp + modStr + suffix, color));
                }
            }

            if (lines.Count == 0)
                return;

            builder.AddLine(T("── 真实品质 ──", "── True Quality ──"), true, RenderHandler.ColorPalette.Yellow, true);
            for (int i = 0; i < lines.Count; i++)
                builder.AddLine(lines[i].Key, true, lines[i].Value);
        }
    }

    internal sealed class HudHoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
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

    internal sealed class AppraisalHotkeyDriver : MonoBehaviour
    {
        private void Update()
        {
            if (!InstantAppraisalMod.Enabled)
                return;
            if (StoreUIManager.IsAnyTyping())
                return;

            if (Input.GetKeyDown(KeyCode.F7))
                InstantAppraisalMod.RevealAllItems(true);
            else if (Input.GetKeyDown(KeyCode.F8))
                InstantAppraisalMod.ToggleTooltipReveal();
        }
    }

    [HarmonyPatch(typeof(GameItemElement), "GetTooltipBasic")]
    internal static class GameItemTooltipPatch
    {
        private static void Postfix(GameItemElement __instance, RichTextBuilder __result)
        {
            InstantAppraisalMod.AppendTrueQualityTooltip(__result, __instance);
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "Start")]
    internal static class StoreUIStartPatch
    {
        private static void Postfix()
        {
            InstantAppraisalMod.TryEnsureAllButtons();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "Start")]
    internal static class EmporiumStartPatch
    {
        private static void Postfix()
        {
            InstantAppraisalMod.TryEnsureAllButtons();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "OpenUI")]
    internal static class NegoOpenPatch
    {
        private static void Postfix(NegociationUIManager __instance)
        {
            if (__instance != null && __instance.uiObject != null)
                InstantAppraisalMod.EnsureNegoButton(__instance.uiObject);
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "OnInspectItem", new Type[] { typeof(GameItem) })]
    internal static class InspectOpenPatch
    {
        private static void Postfix(InspectionUIManager __instance)
        {
            if (__instance != null && __instance.panel != null)
                InstantAppraisalMod.EnsureInspectButton(__instance.panel);
        }
    }
}
