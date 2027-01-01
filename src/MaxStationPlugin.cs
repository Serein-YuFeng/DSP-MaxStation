using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MaxStation
{
    internal enum MaxScope
    {
        Planet = 0,
        System = 1,
        Galaxy = 2
    }

    [BepInPlugin(Guid, Name, Version)]
    public class MaxStationPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.maxstation.dsp";
        public const string Name = "MaxStation";
        public const string Version = "1.0.7";

        internal static ConfigEntry<KeyboardShortcut> MaxAllKey;
        internal static ManualLogSource Log;

        private static readonly FieldInfo StorageUIsField =
            AccessTools.Field(typeof(UIStationWindow), "storageUIs");

        private static readonly FieldInfo ControlPanelStorageUIsField =
            AccessTools.Field(typeof(UIControlPanelStationInspector), "storageUIs");

        private static readonly FieldInfo UiButtonOnClickField =
            typeof(UIButton).GetField(
                "onClick",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private const int RequestedMax = 1000000000;

        private static readonly string[] ScopeButtonLabels =
        {
            "当前星球拉满",
            "当前星系拉满",
            "全星区拉满"
        };

        // 紧凑范围按钮：放在右下角「信息 / 设置 / 运输 / 配对」标签栏左侧的空位里，
        // 与标签文字同一中线，不遮挡物流站列表和右侧统计区。
        // 以下坐标单位为 Canvas 单位（按游戏内截图实测，1 单位 = 1 屏幕像素）。
        private const float ScopeButtonWidth = 100f;
        private const float ScopeButtonHeight = 26f;
        private const float ScopeButtonGap = 4f;
        private const int ScopeButtonFontSize = 15;
        // 按钮组右边缘相对窗口中心的水平偏移：「信息」标签下划线起点在中心右侧约 468。
        private const float ScopeButtonRightEdge = 460f;
        // 按钮组底边距窗口底边的距离：垂直居中对齐标签行（标签文字中心距底边约 41）。
        private const float ScopeButtonBottomOffset = 28f;

        private static GameObject ScopeButtonRoot;

        internal static bool Applying;

        // Shift+点击槽位选中的“样板”：物品与目标数量都取自该槽位当前的上限设定。
        // 选中后点三个范围按钮之一，范围内同物品槽位会统一设成这个数量。
        internal static int SelectedItemId;
        internal static int SelectedItemMax;
        internal static bool SelectedItemFillToCap;
        internal static string SelectedItemName = string.Empty;

        private static bool LastControlPanelActive;

        private void Awake()
        {
            Log = Logger;
            MaxAllKey = Config.Bind(
                "General",
                "MaxAllHotkey",
                new KeyboardShortcut(KeyCode.F7, KeyCode.LeftControl),
                "Open a logistics station and press this to set every occupied slot's limit to max.");

            Harmony harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(SliderPointerPatch));

            Logger.LogInfo(Name + " " + Version + " loaded. Max-all hotkey: " + MaxAllKey.Value);
        }

        private void Update()
        {
            UIControlPanelWindow panel = GetControlPanelWindow();
            bool panelActive = panel != null && panel.active;
            if (panelActive)
            {
                EnsureScopeButtons(panel);
            }
            else if (LastControlPanelActive)
            {
                // 关闭总控面板时收回物品筛选，避免下次误操作。
                ClearSelectedItem();
            }

            LastControlPanelActive = panelActive;

            if (!MaxAllKey.Value.IsDown())
            {
                return;
            }

            UIControlPanelStationInspector inspector = GetControlPanelStationInspector();
            if (inspector != null)
            {
                MaxAll(inspector);
                return;
            }

            UIStationWindow window = GetStationWindow();
            if (window != null && window.active)
            {
                MaxAll(window);
            }
        }

        internal static UIStationWindow GetStationWindow()
        {
            if (UIRoot.instance == null || UIRoot.instance.uiGame == null)
            {
                return null;
            }

            return UIRoot.instance.uiGame.stationWindow;
        }

        internal static UIControlPanelWindow GetControlPanelWindow()
        {
            if (UIRoot.instance == null || UIRoot.instance.uiGame == null)
            {
                return null;
            }

            return UIRoot.instance.uiGame.controlPanelWindow;
        }

        internal static UIControlPanelStationInspector GetControlPanelStationInspector()
        {
            UIControlPanelWindow panel = GetControlPanelWindow();
            if (panel == null || !panel.active)
            {
                return null;
            }

            UIControlPanelStationInspector inspector = panel.stationInspector;
            if (inspector == null || !inspector.active || inspector.station == null)
            {
                return null;
            }

            return inspector;
        }

        internal static void MaxAll(UIStationWindow window)
        {
            if (Applying || window == null || window.transport == null || StorageUIsField == null)
            {
                return;
            }

            UIStationStorage[] uis = StorageUIsField.GetValue(window) as UIStationStorage[];
            if (uis == null || uis.Length == 0)
            {
                return;
            }

            StationComponent station = null;
            int cap = 0;
            for (int i = 0; i < uis.Length; i++)
            {
                if (IsValid(uis[i]))
                {
                    station = uis[i].station;
                    cap = GetCap(uis[i]);
                    break;
                }
            }

            if (station == null || cap <= 0)
            {
                return;
            }

            Applying = true;
            try
            {
                for (int index = 0; index < station.storage.Length; index++)
                {
                    StationStore store = station.storage[index];
                    if (store.itemId <= 0 || store.max >= cap)
                    {
                        continue;
                    }

                    window.transport.SetStationStorage(
                        station.id,
                        index,
                        store.itemId,
                        cap,
                        store.localLogic,
                        store.remoteLogic,
                        GameMain.mainPlayer);
                }

                for (int i = 0; i < uis.Length; i++)
                {
                    UIStationStorage ui = uis[i];
                    if (!IsValid(ui) || ui.station != station)
                    {
                        continue;
                    }

                    if (ui.maxValueText != null)
                    {
                        ui.maxValueText.text = cap.ToString();
                    }

                    if (ui.maxSlider != null)
                    {
                        ui.maxSlider.SetValueWithoutNotify(cap / 100f);
                    }
                }
            }
            finally
            {
                Applying = false;
            }
        }

        internal static void MaxAll(UIControlPanelStationInspector inspector)
        {
            if (Applying || inspector == null || inspector.transport == null || ControlPanelStorageUIsField == null)
            {
                return;
            }

            UIControlPanelStationStorage[] uis =
                ControlPanelStorageUIsField.GetValue(inspector) as UIControlPanelStationStorage[];
            if (uis == null || uis.Length == 0)
            {
                return;
            }

            StationComponent station = null;
            int cap = 0;
            for (int i = 0; i < uis.Length; i++)
            {
                if (IsValid(uis[i]))
                {
                    station = uis[i].station;
                    cap = GetCap(uis[i]);
                    break;
                }
            }

            if (station == null || cap <= 0)
            {
                return;
            }

            Applying = true;
            try
            {
                for (int index = 0; index < station.storage.Length; index++)
                {
                    StationStore store = station.storage[index];
                    if (store.itemId <= 0 || store.max >= cap)
                    {
                        continue;
                    }

                    inspector.transport.SetStationStorage(
                        station.id,
                        index,
                        store.itemId,
                        cap,
                        store.localLogic,
                        store.remoteLogic,
                        GameMain.mainPlayer);
                }

                for (int i = 0; i < uis.Length; i++)
                {
                    UIControlPanelStationStorage ui = uis[i];
                    if (!IsValid(ui) || ui.station != station)
                    {
                        continue;
                    }

                    SetUiValue(ui.maxValueText, ui.maxSlider, cap);
                }
            }
            finally
            {
                Applying = false;
            }
        }

        internal static void MaxOne(UIStationStorage ui)
        {
            if (Applying || !IsValid(ui) || ui.stationWindow == null || ui.stationWindow.transport == null)
            {
                return;
            }

            StationComponent station = ui.station;
            StationStore store = station.storage[ui.index];
            if (store.itemId <= 0)
            {
                return;
            }

            int cap = GetCap(ui);
            if (cap <= 0 || store.max >= cap)
            {
                return;
            }

            Applying = true;
            try
            {
                ui.stationWindow.transport.SetStationStorage(
                    station.id,
                    ui.index,
                    store.itemId,
                    cap,
                    store.localLogic,
                    store.remoteLogic,
                    GameMain.mainPlayer);

                if (ui.maxValueText != null)
                {
                    ui.maxValueText.text = cap.ToString();
                }

                if (ui.maxSlider != null)
                {
                    ui.maxSlider.SetValueWithoutNotify(cap / 100f);
                }
            }
            finally
            {
                Applying = false;
            }
        }

        internal static void MaxOne(UIControlPanelStationStorage ui)
        {
            if (Applying || !IsValid(ui) || ui.masterInspector == null || ui.masterInspector.transport == null)
            {
                return;
            }

            StationComponent station = ui.station;
            StationStore store = station.storage[ui.index];
            if (store.itemId <= 0)
            {
                return;
            }

            int cap = GetCap(ui);
            if (cap <= 0 || store.max >= cap)
            {
                return;
            }

            Applying = true;
            try
            {
                ui.masterInspector.transport.SetStationStorage(
                    station.id,
                    ui.index,
                    store.itemId,
                    cap,
                    store.localLogic,
                    store.remoteLogic,
                    GameMain.mainPlayer);

                SetUiValue(ui.maxValueText, ui.maxSlider, cap);
            }
            finally
            {
                Applying = false;
            }
        }

        internal static void SelectItemForScope(UIStationStorage ui)
        {
            if (!IsValid(ui))
            {
                return;
            }

            StationStore store = ui.station.storage[ui.index];
            SelectItemForScope(store.itemId, store.max, GetCap(ui));
        }

        internal static void SelectItemForScope(UIControlPanelStationStorage ui)
        {
            if (!IsValid(ui))
            {
                return;
            }

            StationStore store = ui.station.storage[ui.index];
            SelectItemForScope(store.itemId, store.max, GetCap(ui));
        }

        private static void SelectItemForScope(int itemId, int targetMax, int sampleCap)
        {
            if (itemId <= 0)
            {
                ShowTip("MaxStation: 这个槽位还没有配置物品");
                return;
            }

            if (SelectedItemId == itemId)
            {
                ClearSelectedItem();
                ShowTip("MaxStation: 已取消物品筛选");
                return;
            }

            // 样板槽位已经顶到上限（或上限尚未设定为 0）时，按各站自己的上限拉满；
            // 否则把样板槽位的数字当作统一目标数量。
            bool fillToCap = targetMax <= 0 || (sampleCap > 0 && targetMax >= sampleCap);
            SelectedItemId = itemId;
            SelectedItemMax = targetMax;
            SelectedItemFillToCap = fillToCap;
            SelectedItemName = GetItemName(itemId);
            UpdateScopeButtonHighlight();
            ShowTip("MaxStation: 已选 " + SelectedItemName + "，目标 " + (fillToCap ? "各站上限拉满" : targetMax.ToString())
                + "；点范围按钮只设置该物品（再 Shift+点击该物品可取消）");
        }

        internal static void ClearSelectedItem()
        {
            if (SelectedItemId == 0)
            {
                return;
            }

            SelectedItemId = 0;
            SelectedItemMax = 0;
            SelectedItemFillToCap = false;
            SelectedItemName = string.Empty;
            UpdateScopeButtonHighlight();
        }

        private static string GetItemName(int itemId)
        {
            string name = null;
            if (LDB.items != null)
            {
                ItemProto item = LDB.items.Select(itemId);
                if (item != null)
                {
                    name = item.name;
                }
            }

            if (string.IsNullOrEmpty(name))
            {
                return "物品#" + itemId;
            }

            return name;
        }

        private static void UpdateScopeButtonHighlight()
        {
            if (ScopeButtonRoot == null)
            {
                return;
            }

            ScopeLabelKeeper[] keepers = ScopeButtonRoot.GetComponentsInChildren<ScopeLabelKeeper>(true);
            for (int i = 0; i < keepers.Length; i++)
            {
                ScopeLabelKeeper keeper = keepers[i];
                if (keeper == null)
                {
                    continue;
                }

                if (SelectedItemId > 0)
                {
                    keeper.SetColor(new Color(1f, 0.82f, 0.2f, 1f));
                }
                else
                {
                    keeper.ResetColor();
                }
            }
        }

        internal static void EnsureScopeButtons(UIControlPanelWindow window)
        {
            if (ScopeButtonRoot != null || window == null || window.filterPanel == null)
            {
                return;
            }

            UIButton template = null;
            UIButton[] templates = window.filterPanel.mainTypeButtons;
            if (templates != null)
            {
                for (int i = 0; i < templates.Length; i++)
                {
                    if (templates[i] != null)
                    {
                        template = templates[i];
                        break;
                    }
                }
            }

            if (template == null)
            {
                return;
            }

            GameObject root = new GameObject("MaxStationScopeButtons", typeof(RectTransform));
            root.layer = window.gameObject.layer;
            root.transform.SetParent(window.transform, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();
            float buttonsWidth = ScopeButtonLabels.Length * ScopeButtonWidth
                + (ScopeButtonLabels.Length - 1) * ScopeButtonGap;
            rootRect.anchorMin = new Vector2(0.5f, 0f);
            rootRect.anchorMax = new Vector2(0.5f, 0f);
            rootRect.pivot = new Vector2(1f, 0f);
            rootRect.anchoredPosition = new Vector2(ScopeButtonRightEdge, ScopeButtonBottomOffset);
            rootRect.sizeDelta = new Vector2(buttonsWidth, ScopeButtonHeight);
            root.transform.SetAsLastSibling();

            for (int i = 0; i < ScopeButtonLabels.Length; i++)
            {
                UIButton button = UnityEngine.Object.Instantiate(template, root.transform, false) as UIButton;
                if (button == null)
                {
                    continue;
                }

                button.name = "MaxStationScope" + i;
                button.transform.SetParent(root.transform, false);

                RectTransform rect = button.transform as RectTransform;
                if (rect != null)
                {
                    rect.anchorMin = new Vector2(0f, 0f);
                    rect.anchorMax = new Vector2(0f, 0f);
                    rect.pivot = new Vector2(0f, 0.5f);
                    rect.sizeDelta = new Vector2(ScopeButtonWidth, ScopeButtonHeight);
                    rect.anchoredPosition = new Vector2(i * (ScopeButtonWidth + ScopeButtonGap), ScopeButtonHeight * 0.5f);
                }

                button.gameObject.SetActive(true);
                ApplyScopeButtonLabel(button, ScopeButtonLabels[i]);

                ClearScopeButtonHandler(button);
                button.data = i;
                button.onClick += OnScopeButtonClick;
            }

            ScopeButtonRoot = root;
            UpdateScopeButtonHighlight();
            Log.LogInfo("Scope buttons created.");
        }

        private static void ApplyScopeButtonLabel(UIButton button, string value)
        {
            if (button == null)
            {
                return;
            }

            MonoBehaviour[] behaviours = button.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour != null && behaviour.GetType().Name == "Localizer")
                {
                    behaviour.enabled = false;
                }
            }

            Text[] labels = button.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                Text label = labels[i];
                if (label == null)
                {
                    continue;
                }

                label.text = value;
                label.fontSize = ScopeButtonFontSize;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }

            ScopeLabelKeeper keeper = button.gameObject.GetComponent<ScopeLabelKeeper>();
            if (keeper == null)
            {
                keeper = button.gameObject.AddComponent<ScopeLabelKeeper>();
            }

            keeper.targets = labels;
            keeper.value = value;
        }

        private static void ClearScopeButtonHandler(UIButton button)
        {
            if (button == null)
            {
                return;
            }

            if (UiButtonOnClickField != null)
            {
                UiButtonOnClickField.SetValue(button, null);
            }

            if (button.button != null)
            {
                button.button.onClick.RemoveAllListeners();
            }
        }

        private static void OnScopeButtonClick(int scope)
        {
            if (SelectedItemId > 0 && (SelectedItemMax > 0 || SelectedItemFillToCap))
            {
                MaxInScope(
                    (MaxScope)scope,
                    SelectedItemId,
                    SelectedItemFillToCap ? RequestedMax : SelectedItemMax,
                    SelectedItemFillToCap);
                return;
            }

            MaxAllInScope((MaxScope)scope);
        }

        internal static void MaxAllInScope(MaxScope scope)
        {
            MaxInScope(scope, 0, RequestedMax, false);
        }

        internal static void MaxInScope(MaxScope scope, int filterItemId, int targetMax, bool fillToCap)
        {
            if (Applying)
            {
                return;
            }

            int desired = fillToCap ? RequestedMax : targetMax;

            GameData data = GameMain.data;
            if (data == null)
            {
                return;
            }

            PlanetData localPlanet = data.localPlanet;
            StarData localStar = data.localStar;

            if (scope == MaxScope.Planet && localPlanet == null)
            {
                ShowTip("MaxStation: 当前不在星球上");
                return;
            }

            if (scope == MaxScope.System && localStar == null)
            {
                ShowTip("MaxStation: 当前不在星系中");
                return;
            }

            int stationCount = 0;
            int slotCount = 0;

            Applying = true;
            try
            {
                PlanetFactory[] factories = data.factories;
                if (factories == null)
                {
                    return;
                }

                for (int f = 0; f < factories.Length; f++)
                {
                    PlanetFactory factory = factories[f];
                    if (factory == null)
                    {
                        continue;
                    }

                    PlanetData planet = factory.planet;
                    if (planet == null)
                    {
                        continue;
                    }

                    bool onLocalPlanet = localPlanet != null && planet.astroId == localPlanet.astroId;
                    bool inLocalStar = localStar != null
                        && planet.star != null
                        && planet.star.astroId == localStar.astroId;

                    if (scope == MaxScope.Planet && !onLocalPlanet && !inLocalStar)
                    {
                        continue;
                    }

                    if (scope == MaxScope.System && !inLocalStar)
                    {
                        continue;
                    }

                    PlanetTransport transport = factory.transport;
                    if (transport == null || transport.stationPool == null)
                    {
                        continue;
                    }

                    StationComponent[] pool = transport.stationPool;
                    for (int i = 1; i < pool.Length; i++)
                    {
                        StationComponent station = pool[i];
                        if (station == null || station.id != i)
                        {
                            continue;
                        }

                        // 当前星球范围：只取本星球的物流站，但同星系的轨道采集器也一并处理。
                        if (scope == MaxScope.Planet)
                        {
                            if (station.isCollector)
                            {
                                if (!inLocalStar)
                                {
                                    continue;
                                }
                            }
                            else if (!onLocalPlanet)
                            {
                                continue;
                            }
                        }

                        if (station.storage == null)
                        {
                            continue;
                        }

                        bool changed = false;
                        for (int s = 0; s < station.storage.Length; s++)
                        {
                            StationStore store = station.storage[s];
                            if (store.itemId <= 0)
                            {
                                continue;
                            }

                            if (filterItemId > 0)
                            {
                                if (store.itemId != filterItemId)
                                {
                                    continue;
                                }

                                if (!fillToCap && store.max == desired)
                                {
                                    continue;
                                }
                            }

                            int before = store.max;
                            transport.SetStationStorage(
                                station.id,
                                s,
                                store.itemId,
                                filterItemId > 0 ? desired : RequestedMax,
                                store.localLogic,
                                store.remoteLogic,
                                GameMain.mainPlayer);

                            // 目标数量可能被游戏按该站上限 clamp；没有真正变化就不计数。
                            if (filterItemId > 0 && station.storage[s].max == before)
                            {
                                continue;
                            }

                            slotCount++;
                            changed = true;
                        }

                        if (changed)
                        {
                            stationCount++;
                        }
                    }
                }
            }
            finally
            {
                Applying = false;
            }

            RefreshControlPanelScopeUI();

            if (filterItemId > 0)
            {
                string itemName = SelectedItemName;
                if (string.IsNullOrEmpty(itemName))
                {
                    itemName = GetItemName(filterItemId);
                }

                if (stationCount > 0)
                {
                    ShowTip("MaxStation: " + itemName + " × " + stationCount
                        + " 个物流站 / " + slotCount + " 个槽位已"
                        + (fillToCap ? "按各站上限拉满" : "设为 " + targetMax));
                }
                else
                {
                    ShowTip("MaxStation: 范围内没有需要设置的 " + itemName + " 槽位");
                }

                Log.LogInfo(
                    "Item " + filterItemId + " scope " + scope + ": " + stationCount
                    + " stations, " + slotCount + " slots -> "
                    + (fillToCap ? "per-station cap" : targetMax.ToString()));
                return;
            }

            if (stationCount > 0)
            {
                ShowTip("MaxStation: " + stationCount + " 个物流站 / " + slotCount + " 个槽位已拉满");
            }
            else
            {
                ShowTip("MaxStation: 范围内没有需要处理的物流站");
            }

            Log.LogInfo(
                "Scope " + scope + ": " + stationCount + " stations, " + slotCount + " slots");
        }

        private static void RefreshControlPanelScopeUI()
        {
            UIControlPanelStationInspector inspector = GetControlPanelStationInspector();
            if (inspector == null || ControlPanelStorageUIsField == null)
            {
                return;
            }

            UIControlPanelStationStorage[] uis =
                ControlPanelStorageUIsField.GetValue(inspector) as UIControlPanelStationStorage[];
            if (uis == null)
            {
                return;
            }

            for (int i = 0; i < uis.Length; i++)
            {
                UIControlPanelStationStorage ui = uis[i];
                if (!IsValid(ui))
                {
                    continue;
                }

                // 按实际存储值刷新，兼容“只设置某一种物品”时其他槽位未被改动的显示。
                StationStore store = ui.station.storage[ui.index];
                SetUiValue(ui.maxValueText, ui.maxSlider, store.max);
            }
        }

        private static void ShowTip(string message)
        {
            UIRealtimeTip.Popup(message, false, 0);
        }

        internal static bool IsValid(UIStationStorage ui)
        {
            return ui != null
                && ui.station != null
                && ui.station.storage != null
                && ui.index >= 0
                && ui.index < ui.station.storage.Length;
        }

        internal static UIStationStorage FindStorageBySlider(UIStationWindow window, Slider slider)
        {
            if (StorageUIsField == null || window == null || slider == null)
            {
                return null;
            }

            UIStationStorage[] uis = StorageUIsField.GetValue(window) as UIStationStorage[];
            if (uis == null)
            {
                return null;
            }

            for (int i = 0; i < uis.Length; i++)
            {
                if (uis[i] != null && uis[i].maxSlider == slider)
                {
                    return uis[i];
                }
            }

            return null;
        }

        internal static int GetCap(UIStationStorage ui)
        {
            if (ui.maxSlider == null)
            {
                return 0;
            }

            return (int)(ui.maxSlider.maxValue * 100f + 0.5f);
        }

        internal static bool IsValid(UIControlPanelStationStorage ui)
        {
            return ui != null
                && ui.station != null
                && ui.station.storage != null
                && ui.index >= 0
                && ui.index < ui.station.storage.Length;
        }

        internal static UIControlPanelStationStorage FindStorageBySlider(
            UIControlPanelStationInspector inspector,
            Slider slider)
        {
            if (ControlPanelStorageUIsField == null || inspector == null || slider == null)
            {
                return null;
            }

            UIControlPanelStationStorage[] uis =
                ControlPanelStorageUIsField.GetValue(inspector) as UIControlPanelStationStorage[];
            if (uis == null)
            {
                return null;
            }

            for (int i = 0; i < uis.Length; i++)
            {
                if (uis[i] != null && uis[i].maxSlider == slider)
                {
                    return uis[i];
                }
            }

            return null;
        }

        internal static int GetCap(UIControlPanelStationStorage ui)
        {
            if (ui == null || ui.maxSlider == null)
            {
                return 0;
            }

            return (int)(ui.maxSlider.maxValue * 100f + 0.5f);
        }

        internal static void SetUiValue(Text text, Slider slider, int cap)
        {
            if (text != null)
            {
                text.text = cap.ToString();
            }

            if (slider != null)
            {
                slider.SetValueWithoutNotify(cap / 100f);
            }
        }
    }

    internal sealed class ScopeLabelKeeper : MonoBehaviour
    {
        internal Text[] targets;
        internal string value;
        private Color[] originalColors;

        internal void SetColor(Color color)
        {
            if (targets == null)
            {
                return;
            }

            if (originalColors == null)
            {
                originalColors = new Color[targets.Length];
                for (int i = 0; i < targets.Length; i++)
                {
                    originalColors[i] = targets[i] != null ? targets[i].color : Color.white;
                }
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null)
                {
                    targets[i].color = color;
                }
            }
        }

        internal void ResetColor()
        {
            if (targets == null || originalColors == null)
            {
                return;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null)
                {
                    targets[i].color = originalColors[i];
                }
            }
        }

        private void LateUpdate()
        {
            if (targets == null || value == null)
            {
                return;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                Text target = targets[i];
                if (target != null && target.text != value)
                {
                    target.text = value;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Slider), "OnPointerDown")]
    internal static class SliderPointerPatch
    {
        private static bool Prefix(Slider __instance, PointerEventData eventData)
        {
            if (MaxStationPlugin.Applying || __instance == null || eventData == null)
            {
                return true;
            }

            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return true;
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!ctrl && !alt && !shift)
            {
                return true;
            }

            UIStationWindow window = MaxStationPlugin.GetStationWindow();
            if (window != null && window.active)
            {
                UIStationStorage target = MaxStationPlugin.FindStorageBySlider(window, __instance);
                if (target != null)
                {
                    MaxStationPlugin.Log.LogInfo(
                        "Station slider click: " + (ctrl ? "max all" : (alt ? "max one" : "select item")));

                    if (ctrl)
                    {
                        MaxStationPlugin.MaxAll(window);
                    }
                    else if (alt)
                    {
                        MaxStationPlugin.MaxOne(target);
                    }
                    else
                    {
                        MaxStationPlugin.SelectItemForScope(target);
                    }

                    return false;
                }
            }

            UIControlPanelStationInspector inspector = MaxStationPlugin.GetControlPanelStationInspector();
            if (inspector != null)
            {
                UIControlPanelStationStorage target = MaxStationPlugin.FindStorageBySlider(inspector, __instance);
                if (target != null)
                {
                    MaxStationPlugin.Log.LogInfo(
                        "Control panel slider click: " + (ctrl ? "max all" : (alt ? "max one" : "select item")));

                    if (ctrl)
                    {
                        MaxStationPlugin.MaxAll(inspector);
                    }
                    else if (alt)
                    {
                        MaxStationPlugin.MaxOne(target);
                    }
                    else
                    {
                        MaxStationPlugin.SelectItemForScope(target);
                    }

                    return false;
                }
            }

            return true;
        }
    }
}
