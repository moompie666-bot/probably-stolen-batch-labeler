using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Karlweng.BatchLabeler
{
    public sealed class BatchLabelerMod : IMod
    {
        internal static bool Enabled;
        private static BatchPanel panel;

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            Debug.Log("[BatchLabeler] Enabled.");
        }

        public void OnDisable()
        {
            Enabled = false;
            if (panel != null)
                panel.gameObject.SetActive(false);
            panel = null;
        }

        internal static void Detach(GameObject host)
        {
            if (panel != null && panel.transform.parent == host.transform)
            {
                panel.gameObject.SetActive(false);
                panel = null;
            }
        }

        internal static void Attach(GameObject host, GameItem item, LabelerUIManager regular,
            LabelerBlueUIManager blue)
        {
            if (!Enabled || host == null)
                return;

            try
            {
                if (panel != null && panel.transform.parent == host.transform && panel.Item == item)
                    return; // The vanilla Repeat action reopens the same panel.
                if (panel != null)
                    panel.gameObject.SetActive(false);
                if (item == null || item.parentInventory == null)
                    return;

                var root = new GameObject("Karlweng.BatchLabeler", typeof(RectTransform));
                root.transform.SetParent(host.transform, false);
                panel = root.AddComponent<BatchPanel>();
                panel.Initialize(item, regular, blue);
            }
            catch (Exception error)
            {
                if (panel != null)
                    UnityEngine.Object.Destroy(panel.gameObject);
                Debug.LogError("[BatchLabeler] Could not add the batch button: " + error);
            }
        }
    }

    [HarmonyPatch(typeof(LabelerUIManager), "OpenUI", typeof(GameItem))]
    internal static class RegularPanelPatch
    {
        private static void Postfix(LabelerUIManager __instance, GameItem gameItem)
        {
            BatchLabelerMod.Attach(__instance.panel, gameItem, __instance, null);
        }
    }

    [HarmonyPatch(typeof(LabelerBlueUIManager), "OpenUI", typeof(GameItem))]
    internal static class BluePanelPatch
    {
        private static void Postfix(LabelerBlueUIManager __instance, GameItem gameItem)
        {
            BatchLabelerMod.Attach(__instance.panel, gameItem, null, __instance);
        }
    }

    [HarmonyPatch(typeof(LabelerBlueUIManager), "OpenUI", typeof(string), typeof(Action<string>),
        typeof(Action), typeof(int))]
    internal static class BlueTextDialogPatch
    {
        private static void Postfix(LabelerBlueUIManager __instance)
        {
            BatchLabelerMod.Detach(__instance.panel);
        }
    }

    internal sealed class BatchPanel : MonoBehaviour
    {
        private sealed class Label
        {
            internal string Category;
            internal ItemCondition Condition;
            internal int Option;
            internal string Display;
        }

        private sealed class Edit
        {
            internal GameItem Target;
            internal Action Apply;
        }

        internal GameItem Item { get; private set; }
        private GameInventory inventory;
        private LabelerUIManager regular;
        private LabelerBlueUIManager blue;
        private readonly Dictionary<string, string> initial =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private bool chinese;

        internal void Initialize(GameItem item, LabelerUIManager regularPanel, LabelerBlueUIManager bluePanel)
        {
            Item = item;
            inventory = item.parentInventory;
            regular = regularPanel;
            blue = bluePanel;
            chinese = LocHelper.GetCurrentLocaleCode().StartsWith("zh", StringComparison.OrdinalIgnoreCase);

            if (regular != null)
            {
                foreach (var feature in item.itemFeatures)
                {
                    if (LabelerHelper.IsEditableLabelFeature(feature))
                        initial[feature.category] = feature.GetCurrentItemCondition().identifier;
                }
            }

            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-12f, 10f);
            rect.sizeDelta = new Vector2(164f, 28f);
            var layout = gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var background = gameObject.AddComponent<Image>();
            background.color = new Color32(39, 67, 64, 255);
            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.76f, 0.76f, 0.76f, 1f);
            button.colors = colors;
            button.onClick.AddListener(Preview);

            var captionObject = new GameObject("Caption", typeof(RectTransform));
            captionObject.transform.SetParent(transform, false);
            var caption = captionObject.AddComponent<TextMeshProUGUI>();
            var template = GenericConfirmationUIManager.Instance;
            if (template != null && template.confirmButtonTMP != null)
            {
                caption.font = template.confirmButtonTMP.font;
                caption.fontSharedMaterial = template.confirmButtonTMP.fontSharedMaterial;
            }
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = Vector2.zero;
            caption.rectTransform.offsetMax = Vector2.zero;
            caption.fontSize = 14f;
            caption.alignment = TextAlignmentOptions.Center;
            caption.raycastTarget = false;
            ScriptFontSwap.Apply(caption, T("批量应用到同款", "Apply to matching items"));
        }

        private void OnDisable()
        {
            // A later panel opening always starts with a fresh sample and baseline.
            Destroy(gameObject);
            Item = null;
        }

        private string T(string zh, string en)
        {
            return chinese ? zh : en;
        }

        private bool Eligible(GameItem target)
        {
            return target != null && Item != null && target != Item &&
                target.parentInventory == inventory && Item.parentInventory == inventory &&
                !string.IsNullOrEmpty(Item.identifier) &&
                string.Equals(target.identifier, Item.identifier, StringComparison.Ordinal) &&
                GeneralHelper.IsItemEffectivelyOwned(Item) && GeneralHelper.IsItemEffectivelyOwned(target);
        }

        private List<Label> ReadLabels()
        {
            var selected = new List<Label>();
            var changed = new List<Label>();
            foreach (Transform row in regular.verticalLayoutGroup.transform)
            {
                var element = row.GetComponent<LabelerElement>();
                if (element == null || !row.gameObject.activeInHierarchy || element.dropdown == null)
                    continue;
                var category = element.GetCategory();
                int option = element.dropdown.value;
                var condition = ItemConditionList.conditionLookup[category][option];
                var label = new Label
                {
                    Category = category,
                    Condition = condition,
                    Option = option,
                    Display = element.featureName.text + " · " + element.dropdown.options[option].text
                };
                selected.Add(label);
                if (!initial.TryGetValue(category, out var original) || original != condition.identifier)
                    changed.Add(label);
            }
            return changed.Count > 0 ? changed : selected;
        }

        private void Preview()
        {
            try
            {
                var confirm = GenericConfirmationUIManager.Instance;
                if (!BatchLabelerMod.Enabled || Item == null || confirm == null || confirm.panel.activeSelf)
                    return;

                var labels = regular != null ? ReadLabels() : null;
                var name = blue != null ? blue.inputField.text : null;
                var edits = new List<Edit>();
                var targets = new HashSet<GameItem>();
                foreach (var other in inventory.childItems)
                {
                    if (!Eligible(other) || targets.Contains(other))
                        continue;

                    if (labels == null)
                    {
                        if (string.Equals(GeneralHelper.GetCustomName(other) ?? "", name ?? "", StringComparison.Ordinal))
                            continue;
                        edits.Add(new Edit { Target = other, Apply = () => ApplyName(other, name) });
                        targets.Add(other);
                        continue;
                    }

                    foreach (var feature in other.itemFeatures)
                    {
                        if (!LabelerHelper.IsEditableLabelFeature(feature))
                            continue;
                        var label = labels.Find(entry => entry.Category == feature.category);
                        if (label == null || (!feature.IsExposed() && feature.fakeCondition == label.Condition))
                            continue;
                        edits.Add(new Edit { Target = other, Apply = () => ApplyLabel(feature, label) });
                        targets.Add(other);
                    }
                }

                if (targets.Count == 0)
                {
                    StoreUIManager.Instance.Notify(T("这一格区没有需要改标的同款物品。", "No matching items need this label in this grid."));
                    return;
                }

                var details = new List<string>();
                if (labels == null)
                    details.Add(string.IsNullOrEmpty(name) ? T("清除自定义名称", "Clear custom names")
                        : T("名称 · ", "Name · ") + name.Replace("<", "＜").Replace(">", "＞"));
                else
                    foreach (var label in labels)
                        details.Add(label.Display);

                var scope = chinese
                    ? "应用到同一格区内的 " + targets.Count + " 件同款物品？"
                    : "Apply to " + targets.Count + " matching item slots in this grid?";
                confirm.OpenPanel(scope + "\n" + string.Join("\n", details),
                    T("批量应用", "Apply"), T("取消", "Cancel"), () => Commit(edits));
            }
            catch (Exception error)
            {
                Debug.LogError("[BatchLabeler] Could not preview labels: " + error);
            }
        }

        private static void ApplyName(GameItem target, string name)
        {
            if (string.IsNullOrEmpty(name))
                GeneralHelper.RemoveCustomName(target);
            else
                GeneralHelper.SetCustomName(target, name);

            if (target.contentWindow != null && target.contentWindow.IsVisible())
                target.contentWindow.SetTitle(target.GetDisplayName(preferCustomName: true));
        }

        private static void ApplyLabel(ItemFeature feature, Label label)
        {
            feature.fakeCondition = label.Condition;
            feature.SetExposed(false);
            WaterFeatureHelper.OnWaterLabelUpdated(feature, label.Option);
        }

        private void Commit(List<Edit> edits)
        {
            if (!BatchLabelerMod.Enabled || this == null || !isActiveAndEnabled || Item == null)
                return;

            var updated = new HashSet<GameItem>();
            try
            {
                foreach (var edit in edits)
                {
                    if (!Eligible(edit.Target))
                        continue;
                    edit.Apply();
                    updated.Add(edit.Target);
                }
                if (updated.Count == 0)
                    return;

                if (regular != null)
                {
                    EmporiumAudioPlayer.Instance?.audioLabeler.Play();
                    AchievementTracker.Instance?.CheckLowerLevelsSpecial();
                }
                OverlayHandler.current?.UpdateInventoryStateUI();
                StoreUIManager.Instance?.Notify(chinese ? "已更新 " + updated.Count + " 件同款物品。"
                    : "Updated " + updated.Count + " matching item slots.");
                Debug.Log("[BatchLabeler] Updated " + updated.Count + " matching item slots.");
            }
            catch (Exception error)
            {
                Debug.LogError("[BatchLabeler] Batch stopped after " + updated.Count + " completed item slots: " + error);
                StoreUIManager.Instance?.Notify(T("批量改标中断，请检查已更新的物品。", "Batch stopped. Check the items already updated."));
            }
        }
    }
}
