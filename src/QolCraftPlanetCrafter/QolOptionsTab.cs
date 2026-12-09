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
                Plugin.Log.LogWarning($"[OptionsTab] Could not inject native QoL Options tab: {ex.Message}");
            }
        }

        private static void InjectQolTab(OptionsPanel panel)
        {
            if (panel.tabsButtons == null || panel.tabsContent == null
                || panel.tabsButtons.Count == 0 || panel.tabsContent.Count == 0)
            {
                return;
            }

            GameObject templateToggleRow = FindControlRowTemplate<Toggle>(panel.tabsContent);
            GameObject templateSliderRow = FindControlRowTemplate<Slider>(panel.tabsContent);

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
                buttonLabel.text = "QoL";
            }

            Button qolButton = qolButtonGo.GetComponentInChildren<Button>(includeInactive: true);
            if (qolButton != null)
            {
                qolButton.onClick = new Button.ButtonClickedEvent();
                qolButton.onClick.AddListener(() => panel.OnClickTab(newTabIndex));
            }

            // 2. Clone a vanilla tab content container to inherit exact panel geometry.
            GameObject templateContent = panel.tabsContent[0];
            GameObject qolContentGo = UnityEngine.Object.Instantiate(templateContent, templateContent.transform.parent);
            qolContentGo.name = "TabContent_QolCraft";
            qolContentGo.SetActive(false);

            Transform listParent = ResolveListParent(qolContentGo);
            ClearChildren(listParent);
            EnsureVerticalLayout(listParent.gameObject);

            QolOptionsTabController controller = qolContentGo.AddComponent<QolOptionsTabController>();

            // 3. Top STATUS block (build stamp, game version, live co-op sync/match state, hotkey & private tag).
            TMP_Text statusText = CreateStatusHeader(listParent, nativeFont, nativeTextColor);
            controller.Initialize(statusText);

            // 4. Live config controls cloned from vanilla Toggle / Slider rows.
            ModConfig cfg = Plugin.Settings;

            if (templateToggleRow != null)
            {
                AddToggleRow(
                    listParent,
                    templateToggleRow,
                    controller,
                    "Quick Deposit Enabled",
                    () => cfg.Enabled.Value,
                    v =>
                    {
                        cfg.Enabled.Value = v;
                        cfg.Save();
                        controller.RefreshAll();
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
                    1,
                    50,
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
                    "Keep Per Consumable Kind",
                    string.Empty,
                    0,
                    10,
                    () => cfg.KeepPerConsumableKind.Value,
                    v =>
                    {
                        cfg.KeepPerConsumableKind.Value = v;
                        cfg.Save();
                    });

                AddIntSliderRow(
                    listParent,
                    templateSliderRow,
                    controller,
                    "Host Max Reach",
                    "m",
                    1,
                    50,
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
                $"[OptionsTab] Native QoL Options tab injected (tabIndex={newTabIndex}, hasToggleTemplate={templateToggleRow != null}, hasSliderTemplate={templateSliderRow != null}).");
        }

        private static Transform ResolveListParent(GameObject tabContent)
        {
            ScrollRect scroll = tabContent.GetComponentInChildren<ScrollRect>(includeInactive: true);
            if (scroll != null && scroll.content != null)
            {
                return scroll.content;
            }

            VerticalLayoutGroup vlg = tabContent.GetComponentInChildren<VerticalLayoutGroup>(includeInactive: true);
            if (vlg != null)
            {
                return vlg.transform;
            }

            return tabContent.transform;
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
                vlg.spacing = 10f;
                vlg.padding = new RectOffset(16, 16, 12, 12);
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
            layout.minHeight = 96f;
            layout.preferredHeight = 104f;

            var textGo = new GameObject("StatusText", typeof(RectTransform));
            textGo.transform.SetParent(headerGo.transform, worldPositionStays: false);

            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 8f);
            textRect.offsetMax = new Vector2(-14f, -8f);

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

        private static GameObject FindControlRowTemplate<TControl>(List<GameObject> tabsContent) where TControl : Component
        {
            for (int i = 0; i < tabsContent.Count; i++)
            {
                GameObject tab = tabsContent[i];
                if (tab == null)
                {
                    continue;
                }

                TControl control = tab.GetComponentInChildren<TControl>(includeInactive: true);
                if (control == null)
                {
                    continue;
                }

                // Walk up until we find the direct child of a LayoutGroup (the option row container).
                Transform candidate = control.transform;
                while (candidate.parent != null && candidate.parent != tab.transform)
                {
                    if (candidate.parent.GetComponent<LayoutGroup>() != null)
                    {
                        return candidate.gameObject;
                    }

                    candidate = candidate.parent;
                }

                return control.transform.parent != null ? control.transform.parent.gameObject : control.gameObject;
            }

            return null;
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

            TMP_Text label = FindPrimaryLabel(row);
            if (label != null)
            {
                label.text = labelText;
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
            string labelPrefix,
            string suffix,
            int minValue,
            int maxValue,
            Func<int> getter,
            Action<int> setter)
        {
            GameObject row = UnityEngine.Object.Instantiate(templateRow, parent, worldPositionStays: false);
            row.name = "QolRow_" + labelPrefix.Replace(" ", string.Empty);
            StripVanillaOptionBehaviours(row);
            StripLocalizationComponents(row);

            TMP_Text label = FindPrimaryLabel(row);
            Slider slider = row.GetComponentInChildren<Slider>(includeInactive: true);
            if (slider == null)
            {
                return;
            }

            void UpdateLabel(int value)
            {
                if (label != null)
                {
                    label.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: {1}{2}",
                        labelPrefix,
                        value,
                        suffix);
                }
            }

            slider.onValueChanged = new Slider.SliderEvent();
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.wholeNumbers = true;

            int initial = Mathf.Clamp(getter(), minValue, maxValue);
            slider.SetValueWithoutNotify(initial);
            UpdateLabel(initial);

            slider.onValueChanged.AddListener(rawValue =>
            {
                int intValue = Mathf.RoundToInt(rawValue);
                UpdateLabel(intValue);
                setter(intValue);
            });

            controller.RegisterRefreshAction(() =>
            {
                int current = Mathf.Clamp(getter(), minValue, maxValue);
                slider.SetValueWithoutNotify(current);
                UpdateLabel(current);
            });
        }

        private static TMP_Text FindPrimaryLabel(GameObject row)
        {
            TMP_Text[] texts = row.GetComponentsInChildren<TMP_Text>(includeInactive: true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    return texts[i];
                }
            }

            return null;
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

                string ns = behaviour.GetType().Namespace ?? string.Empty;
                if (ns.StartsWith("GameOptionsUtility", StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }
            }
        }
    }
}
