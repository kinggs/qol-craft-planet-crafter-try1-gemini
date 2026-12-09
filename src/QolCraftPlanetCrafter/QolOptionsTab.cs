using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QolCraftPlanetCrafter
{
    internal sealed class QolOptionsTabController : MonoBehaviour
    {
        private TMP_Text _statusText;
        private readonly List<Action> _refreshActions = new List<Action>();

        public void Initialize(TMP_Text statusText)
        {
            _statusText = statusText;
        }

        public void RegisterRefreshAction(Action refresh)
        {
            if (refresh != null)
            {
                _refreshActions.Add(refresh);
            }
        }

        private void OnEnable()
        {
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (_statusText != null)
            {
                SessionStatusSnapshot snapshot = CoopSession.GetStatusSnapshot();
                _statusText.text = SessionStatusFormatter.FormatHeaderBlock(snapshot);
            }

            for (int i = 0; i < _refreshActions.Count; i++)
            {
                _refreshActions[i]();
            }
        }
    }

    [HarmonyPatch(typeof(OptionsPanel))]
    internal static class OptionsPanelQolTabPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch("Start")]
        private static void PrefixStart(OptionsPanel __instance)
        {
            if (__instance == null || Plugin.Settings == null)
            {
                return;
            }

            if (__instance.GetComponentInChildren<QolOptionsTabController>(includeInactive: true) != null)
            {
                return;
            }

            try
            {
                InjectQolTab(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[OptionsTab] Could not inject native QoL-Craft Options tab: {ex.Message}");
            }
        }

        private static void InjectQolTab(OptionsPanel panel)
        {
            if (panel.tabsButtons == null || panel.tabsContent == null
                || panel.tabsButtons.Count == 0 || panel.tabsContent.Count == 0)
            {
                return;
            }

            GameObject templateToggleRow = FindRealToggleRowTemplate(panel.tabsContent);
            GameObject templateSliderRow = FindRealSliderRowTemplate(panel.tabsContent);

            int newTabIndex = panel.tabsContent.Count;

            // 1. Clone a vanilla tab button so fonts, sprites, hover states, and layout match natively.
            GameObject templateButton = panel.tabsButtons[panel.tabsButtons.Count - 1];
            GameObject qolButtonGo = UnityEngine.Object.Instantiate(templateButton, templateButton.transform.parent);
            qolButtonGo.name = "TabButton_QolCraft";
            StripLocalizationComponents(qolButtonGo);

            TMP_Text buttonLabel = qolButtonGo.GetComponentInChildren<TMP_Text>(includeInactive: true);
            TMP_FontAsset nativeFont = buttonLabel != null ? buttonLabel.font : null;
            Color nativeTextColor = buttonLabel != null ? buttonLabel.color : Color.white;
            if (buttonLabel != null)
            {
                buttonLabel.text = "QoL-Craft";
            }

            Button qolButton = qolButtonGo.GetComponentInChildren<Button>(includeInactive: true);
            if (qolButton != null)
            {
                qolButton.onClick = new Button.ButtonClickedEvent();
                qolButton.onClick.AddListener(() => panel.OnClickTab(newTabIndex));
            }

            // 2. Clone a scrollable vanilla tab content container if available, otherwise wrap in a ScrollRect.
            GameObject templateContent = FindPreferredContentTemplate(panel.tabsContent);
            GameObject qolContentGo = UnityEngine.Object.Instantiate(templateContent, templateContent.transform.parent);
            qolContentGo.name = "TabContent_QolCraft";
            qolContentGo.SetActive(false);

            Transform listParent = EnsureScrollableListParent(qolContentGo);
            ClearChildren(listParent);
            EnsureVerticalLayout(listParent.gameObject);

            QolOptionsTabController controller = qolContentGo.AddComponent<QolOptionsTabController>();

            // 3. Top STATUS block (build stamp, game version, live co-op sync/match state, hotkey & lock hint).
            TMP_Text statusText = CreateStatusHeader(listParent, nativeFont, nativeTextColor);
            controller.Initialize(statusText);

            // 4. Live config controls cloned from real vanilla Toggle / Slider rows (never TMP_Dropdown!).
            ModConfig cfg = Plugin.Settings;
            int minReach = Mathf.RoundToInt(QuickDepositPolicy.MinAllowedReachMeters);
            int maxReach = Mathf.RoundToInt(QuickDepositPolicy.MaxAllowedReachMeters);

            if (templateToggleRow != null)
            {
                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Quick Deposit & Restock Enabled",
                    () => cfg.Enabled.Value,
                    v =>
                    {
                        cfg.Enabled.Value = v;
                        cfg.Save();
                        controller.RefreshAll();
                    });

                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Auto-Restock Consumables",
                    () => cfg.RestockEnabled.Value,
                    v =>
                    {
                        cfg.RestockEnabled.Value = v;
                        cfg.Save();
                    });

                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Pull From Producers (Water / Auto-Crafter)",
                    () => cfg.PullFromProducers.Value,
                    v =>
                    {
                        cfg.PullFromProducers.Value = v;
                        cfg.Save();
                    });
            }

            if (templateSliderRow != null)
            {
                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Personal Reach",
                    "m",
                    minReach,
                    maxReach,
                    () => Mathf.RoundToInt(cfg.PersonalReachMeters.Value),
                    v =>
                    {
                        cfg.PersonalReachMeters.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Target Water Stock",
                    string.Empty,
                    0,
                    10,
                    () => cfg.TargetWaterStock.Value,
                    v =>
                    {
                        cfg.TargetWaterStock.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Target Oxygen Stock",
                    string.Empty,
                    0,
                    10,
                    () => cfg.TargetOxygenStock.Value,
                    v =>
                    {
                        cfg.TargetOxygenStock.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Target Food Stock (Best Quality First)",
                    string.Empty,
                    0,
                    10,
                    () => cfg.TargetFoodStock.Value,
                    v =>
                    {
                        cfg.TargetFoodStock.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Target Purify Stock",
                    string.Empty,
                    0,
                    10,
                    () => cfg.TargetPurifyStock.Value,
                    v =>
                    {
                        cfg.TargetPurifyStock.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Host Max Reach",
                    "m",
                    minReach,
                    maxReach,
                    () => Mathf.RoundToInt(cfg.HostMaxReachMeters.Value),
                    v =>
                    {
                        cfg.HostMaxReachMeters.Value = v;
                        cfg.Save();
                        controller.RefreshAll();
                    });
            }

            if (templateToggleRow != null)
            {
                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Require Line of Sight (Host)",
                    () => cfg.RequireLineOfSight.Value,
                    v =>
                    {
                        cfg.RequireLineOfSight.Value = v;
                        cfg.Save();
                        controller.RefreshAll();
                    });

                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Show HUD Feedback Toasts",
                    () => cfg.ShowToastFeedback.Value,
                    v =>
                    {
                        cfg.ShowToastFeedback.Value = v;
                        cfg.Save();
                    });

                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Debug Diagnostics Logging",
                    () => cfg.DebugLogging.Value,
                    v =>
                    {
                        cfg.DebugLogging.Value = v;
                        cfg.Save();
                    });
            }

            panel.tabsButtons.Add(qolButtonGo);
            panel.tabsContent.Add(qolContentGo);
            controller.RefreshAll();

            Plugin.Log.LogInfo(
                $"[OptionsTab] Native QoL-Craft Options tab injected (tabIndex={newTabIndex}, "
                + $"contentTemplate={templateContent?.name ?? "none"}, toggleTemplate={templateToggleRow?.name ?? "none"}, "
                + $"sliderTemplate={templateSliderRow?.name ?? "none"}).");
        }

        private static GameObject FindPreferredContentTemplate(List<GameObject> tabsContent)
        {
            for (int i = 0; i < tabsContent.Count; i++)
            {
                GameObject tab = tabsContent[i];
                if (tab != null && tab.GetComponentInChildren<ScrollRect>(includeInactive: true) != null)
                {
                    return tab;
                }
            }

            return tabsContent[0];
        }

        private static Transform EnsureScrollableListParent(GameObject tabContent)
        {
            ScrollRect existingScroll = tabContent.GetComponentInChildren<ScrollRect>(includeInactive: true);
            if (existingScroll != null && existingScroll.content != null)
            {
                existingScroll.scrollSensitivity = 35f;
                return existingScroll.content;
            }

            VerticalLayoutGroup existingVlg = tabContent.GetComponentInChildren<VerticalLayoutGroup>(includeInactive: true);
            Transform hostTransform = existingVlg != null ? existingVlg.transform : tabContent.transform;
            if (existingVlg != null)
            {
                UnityEngine.Object.DestroyImmediate(existingVlg);
            }

            ClearChildren(hostTransform);

            var viewportGo = new GameObject("QolScrollViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewportGo.transform.SetParent(hostTransform, worldPositionStays: false);
            RectTransform viewportRect = viewportGo.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewportGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            var contentGo = new GameObject("QolScrollContent", typeof(RectTransform), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, worldPositionStays: false);
            RectTransform contentRect = contentGo.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.offsetMin = Vector2.zero;
            contentRect.offsetMax = Vector2.zero;

            ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = hostTransform.gameObject.GetComponent<ScrollRect>();
            if (scroll == null)
            {
                scroll = hostTransform.gameObject.AddComponent<ScrollRect>();
            }

            scroll.viewport = viewportRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;

            return contentGo.transform;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static void EnsureVerticalLayout(GameObject container)
        {
            VerticalLayoutGroup vlg = container.GetComponent<VerticalLayoutGroup>();
            if (vlg == null)
            {
                vlg = container.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 8f;
                vlg.padding = new RectOffset(16, 16, 10, 12);
                vlg.childAlignment = TextAnchor.UpperLeft;
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
            }
        }

        private static TMP_Text CreateStatusHeader(Transform parent, TMP_FontAsset font, Color color)
        {
            var headerGo = new GameObject("QolStatusHeader", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            headerGo.transform.SetParent(parent, worldPositionStays: false);

            Image bg = headerGo.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.35f);

            LayoutElement layout = headerGo.GetComponent<LayoutElement>();
            layout.minHeight = 90f;
            layout.preferredHeight = 96f;

            var textGo = new GameObject("StatusText", typeof(RectTransform));
            textGo.transform.SetParent(headerGo.transform, worldPositionStays: false);

            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 6f);
            textRect.offsetMax = new Vector2(-14f, -6f);

            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }

            tmp.color = color;
            tmp.fontSize = 18f;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static GameObject FindRealToggleRowTemplate(List<GameObject> tabsContent)
        {
            // IMPORTANT: TMP_Dropdown embeds a hidden Toggle inside its Template/Item prefab!
            // Always reject any Toggle inside a Dropdown/TMP_Dropdown, and prefer rows driven
            // by a GameOptionsUtility.Toggle* option component.
            GameObject fallback = null;

            for (int i = 0; i < tabsContent.Count; i++)
            {
                GameObject tab = tabsContent[i];
                if (tab == null)
                {
                    continue;
                }

                Toggle[] toggles = tab.GetComponentsInChildren<Toggle>(includeInactive: true);
                for (int j = 0; j < toggles.Length; j++)
                {
                    Toggle toggle = toggles[j];
                    if (toggle == null)
                    {
                        continue;
                    }

                    if (toggle.GetComponentInParent<TMP_Dropdown>() != null
                        || toggle.GetComponentInParent<Dropdown>() != null)
                    {
                        continue;
                    }

                    GameObject row = ResolveOptionRowRoot(toggle.transform, tab.transform);
                    if (row == null)
                    {
                        continue;
                    }

                    if (row.GetComponentInChildren<TMP_Dropdown>(includeInactive: true) != null
                        || row.GetComponentInChildren<Dropdown>(includeInactive: true) != null)
                    {
                        continue;
                    }

                    if (HasGameOptionsBehaviour(toggle.gameObject, "Toggle"))
                    {
                        return row;
                    }

                    if (fallback == null)
                    {
                        fallback = row;
                    }
                }
            }

            return fallback;
        }

        private static GameObject FindRealSliderRowTemplate(List<GameObject> tabsContent)
        {
            GameObject fallback = null;

            for (int i = 0; i < tabsContent.Count; i++)
            {
                GameObject tab = tabsContent[i];
                if (tab == null)
                {
                    continue;
                }

                Slider[] sliders = tab.GetComponentsInChildren<Slider>(includeInactive: true);
                for (int j = 0; j < sliders.Length; j++)
                {
                    Slider slider = sliders[j];
                    if (slider == null)
                    {
                        continue;
                    }

                    GameObject row = ResolveOptionRowRoot(slider.transform, tab.transform);
                    if (row == null)
                    {
                        continue;
                    }

                    if (HasGameOptionsBehaviour(slider.gameObject, "Slider"))
                    {
                        return row;
                    }

                    if (fallback == null)
                    {
                        fallback = row;
                    }
                }
            }

            return fallback;
        }

        private static GameObject ResolveOptionRowRoot(Transform controlTransform, Transform tabRoot)
        {
            Transform candidate = controlTransform;
            while (candidate.parent != null && candidate.parent != tabRoot)
            {
                if (candidate.parent.GetComponent<VerticalLayoutGroup>() != null)
                {
                    return candidate.gameObject;
                }

                candidate = candidate.parent;
            }

            return controlTransform.parent != null ? controlTransform.parent.gameObject : controlTransform.gameObject;
        }

        private static bool HasGameOptionsBehaviour(GameObject go, string typePrefix)
        {
            MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null)
                {
                    continue;
                }

                Type type = b.GetType();
                if ((type.Namespace ?? string.Empty).StartsWith("GameOptionsUtility", StringComparison.Ordinal)
                    && type.Name.StartsWith(typePrefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddToggleRow(
            Transform parent,
            GameObject templateRow,
            QolOptionsTabController controller,
            string labelText,
            Func<bool> getter,
            Action<bool> setter)
        {
            GameObject row = UnityEngine.Object.Instantiate(templateRow, parent, worldPositionStays: false);
            row.name = "QolRow_" + labelText.Replace(" ", string.Empty);
            StripVanillaOptionBehaviours(row);
            StripLocalizationComponents(row);

            TMP_Text[] texts = row.GetComponentsInChildren<TMP_Text>(includeInactive: true);
            if (texts.Length > 0 && texts[0] != null)
            {
                texts[0].text = labelText;
            }

            Toggle toggle = row.GetComponentInChildren<Toggle>(includeInactive: true);
            if (toggle == null)
            {
                return;
            }

            toggle.onValueChanged = new Toggle.ToggleEvent();
            toggle.SetIsOnWithoutNotify(getter());
            toggle.onValueChanged.AddListener(value => setter(value));

            controller.RegisterRefreshAction(() => toggle.SetIsOnWithoutNotify(getter()));
        }

        private static void AddIntSliderRow(
            Transform parent,
            GameObject templateRow,
            QolOptionsTabController controller,
            string labelTitle,
            string suffix,
            int minValue,
            int maxValue,
            Func<int> getter,
            Action<int> setter)
        {
            GameObject row = UnityEngine.Object.Instantiate(templateRow, parent, worldPositionStays: false);
            row.name = "QolRow_" + labelTitle.Replace(" ", string.Empty);
            StripVanillaOptionBehaviours(row);
            StripLocalizationComponents(row);

            Slider slider = row.GetComponentInChildren<Slider>(includeInactive: true);
            if (slider == null)
            {
                return;
            }

            // Planet Crafter slider rows contain a left title TMP_Text and a right value TMP_Text.
            TMP_Text titleLabel = null;
            TMP_Text valueLabel = null;
            TMP_Text[] texts = row.GetComponentsInChildren<TMP_Text>(includeInactive: true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null)
                {
                    continue;
                }

                if (titleLabel == null)
                {
                    titleLabel = texts[i];
                }
                else if (valueLabel == null)
                {
                    valueLabel = texts[i];
                    break;
                }
            }

            void UpdateLabels(int value)
            {
                if (valueLabel != null)
                {
                    if (titleLabel != null)
                    {
                        titleLabel.text = labelTitle;
                    }

                    valueLabel.text = string.Format(CultureInfo.InvariantCulture, "{0}{1}", value, suffix);
                }
                else if (titleLabel != null)
                {
                    titleLabel.text = string.Format(CultureInfo.InvariantCulture, "{0}: {1}{2}", labelTitle, value, suffix);
                }
            }

            slider.onValueChanged = new Slider.SliderEvent();
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.wholeNumbers = true;

            int initial = Mathf.Clamp(getter(), minValue, maxValue);
            slider.SetValueWithoutNotify(initial);
            UpdateLabels(initial);

            slider.onValueChanged.AddListener(rawValue =>
            {
                int intValue = Mathf.RoundToInt(rawValue);
                UpdateLabels(intValue);
                setter(intValue);
            });

            controller.RegisterRefreshAction(() =>
            {
                int current = Mathf.Clamp(getter(), minValue, maxValue);
                slider.SetValueWithoutNotify(current);
                UpdateLabels(current);
            });
        }

        private static void StripLocalizationComponents(GameObject root)
        {
            Localizable[] localizables = root.GetComponentsInChildren<Localizable>(includeInactive: true);
            for (int i = 0; i < localizables.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(localizables[i]);
            }
        }

        private static void StripVanillaOptionBehaviours(GameObject root)
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null)
                {
                    continue;
                }

                Type type = behaviour.GetType();
                string ns = type.Namespace ?? string.Empty;
                // Strip GameOptionsUtility binders and any vanilla slider-value text helpers so
                // vanilla listeners cannot overwrite our labels or mutate vanilla settings.
                if (ns.StartsWith("GameOptionsUtility", StringComparison.Ordinal)
                    || behaviour is UiSliderFloat
                    || type.Name.IndexOf("SliderText", StringComparison.OrdinalIgnoreCase) >= 0
                    || type.Name.IndexOf("ValueText", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }
            }
        }
    }
}
