# MaxStation

[GitHub 仓库](https://github.com/Serein-YuFeng/DSP-MaxStation)

戴森球计划（Dyson Sphere Program）小 mod：一键把物流运输站里**所有已配置物品**的“货物上限”拉满，不用再一个个拖滑条；也可以只针对**某一种物品**，在当前星球 / 星系 / 全星区范围内批量设置上限。

## 功能

打开行星物流塔 / 星际物流塔的窗口，或打开总控面板并选中一个物流站后：

- **Ctrl + F7**：把所有已放置物品的槽位上限设为当前科技允许的最大值。
- **Ctrl + 鼠标左键点击任意槽位的上限滑条**：同上，鼠标操作版。
- **Alt + 鼠标左键点击某个槽位的上限滑条**：只把该槽位拉满。

总控面板右侧的槽位列表同样支持以上三种操作。

### 按物品批量设置（1.0.7+）

想要只调整某一种物品时：

1. **Shift + 鼠标左键点击**任意槽位的上限滑条（普通物流站窗口、总控面板右侧槽位列表均可），选中该槽位里的物品，作为“样本槽位”。此时三个范围按钮的文字会变黄，顶部提示会显示选中的物品和目标。
2. 点「当前星球拉满 / 当前星系拉满 / 全星区拉满」之一，范围内所有**已配置该物品**的槽位会按样本规则设置，其他物品和空槽位保持不变。
3. 再次 **Shift + 点击**同一物品的槽位即可取消筛选；关闭总控面板时也会自动清除。

样本规则：

- **样本槽位已满**（上限达到该槽位允许的最大值，或上限为 0）→ 各站按**自己的上限**拉满。各站上限不同时（例如装了大量扩容 mod、不同科技等级），每个站都会取自己的最大值。
- **样本槽位未满**（是某个具体数值）→ 范围内同物品槽位统一设为该数值；若某站上限更低，由游戏按该站上限钳制。

未选中物品时点范围按钮仍是原来的全量操作。

### 范围按钮

总控面板底部提供三个范围按钮：

- **当前星球拉满**：拉满当前所在星球上的所有物流站，以及当前星系内气态巨行星上的轨道采集器。
- **当前星系拉满**：拉满当前所在星系内所有星球上的物流站和轨道采集器。
- **全星区拉满**：拉满所有已创建工厂星球上的物流站和轨道采集器。

未选中物品时，范围操作会遍历目标范围内的物流站，忽略当前物品/状态/搜索筛选。选中物品后，只处理范围内已配置该物品的槽位。轨道采集器也纳入范围：按「当前星球拉满」时只额外包含当前星系内气态巨行星上的轨道采集器，不会拉满其他星球的物流站。

单站操作的上限取自游戏自己给滑条设置的最大值（建筑基础仓储 + 科技升级）。范围操作会把请求值交给游戏和其他扩容 mod 自行 clamp，因此不会把 SpaciousStations 等 mod 提高后的上限（例如 200000）压回原版。

## 安装

需要 BepInEx 5.4.x。推荐用 **r2modman** 安装，其次是 **Gale**；两者都会自动处理依赖。

### 使用 r2modman 安装（推荐）

1. 打开 r2modman，选择 **Dyson Sphere Program**。
2. 选择或创建一个 profile，在在线列表里搜索 **MaxStation**（作者 YuFeng），点击安装。
3. 如果管理器提示缺少 BepInEx，按提示安装 BepInEx 5.4.x。
4. 通过 r2modman 启动游戏。

### 使用 Gale 安装

1. 打开 Gale，选择 **Dyson Sphere Program**。
2. 创建或选择一个 profile，搜索 **MaxStation**（作者 YuFeng）并安装；也可以在 Gale 里使用「导入 → 本地模组」选择 `MaxStation-<version>.zip`。
3. 确保已安装 BepInEx 5.4.x，然后启动游戏。

### 从 GitHub Release 安装

1. 下载 `MaxStation-<version>.zip`。
2. 解压到游戏根目录（`Dyson Sphere Program\`），或者解压到 Gale / r2modman 对应 profile 的根目录。
3. 确保已安装 BepInEx 5.4.x，然后启动游戏。

zip 内的结构是：

```
BepInEx/plugins/MaxStation/MaxStation.dll
```

### 手动安装（仅 DLL）

先安装 BepInEx 5.4.x，再把 `MaxStation.dll` 放到：

```
Dyson Sphere Program/BepInEx/plugins/MaxStation/MaxStation.dll
```

如果你用 **r2modman** 或 **Gale**，请放到对应 profile 的 `BepInEx/plugins/MaxStation/`，而不是 Steam 游戏根目录。不同管理器的 profile 目录结构可能不同，以实际 profile 为准。

## 配置

首次启动游戏后生成：

```
BepInEx/config/com.maxstation.dsp.cfg
```

可以改 `MaxAllHotkey`，格式是 BepInEx 的 `KeyboardShortcut`，例如 `LeftControl + F7`、`LeftAlt + K`。

## 构建

需要：

- Windows
- .NET Framework 4.x（Windows 自带 `csc.exe` 即可）
- 游戏本体，用于引用 `Assembly-CSharp.dll`、`UnityEngine.*.dll`

设置游戏目录后编译：

```powershell
$env:DSP_DIR = "C:\Program Files (x86)\Steam\steamapps\common\Dyson Sphere Program"
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

也可以显式传参：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Dyson Sphere Program"
```

安装到游戏目录：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Install
```

安装到 Gale / r2modman profile：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Install -ProfileDir "<profile 目录>"
```

如果装了 .NET SDK / Visual Studio，也可以：

```powershell
dotnet build -p:DspDir="C:\Program Files (x86)\Steam\steamapps\common\Dyson Sphere Program"
```

## 兼容性与限制

- 适用游戏版本：**0.10.35**（Unity 2022.3.62f3c1，Assembly-CSharp 未混淆）。
- 同时支持**物流运输站窗口**、**总控面板（Control Panel）**右侧的槽位列表、总控面板底部的三个范围按钮，以及 Shift + 点击选定单种物品的按物品范围设置。
- 范围按钮覆盖已创建工厂星球上的物流站和轨道采集器；「当前星球拉满」的采集器仅限当前星系。
- 不新增物品/配方/建筑，不需要 DSPModSave；`StationStore.max` 是原版存档字段，改完会随原版存档保存。
- 与 `StationAssistant`（双击改数值）功能不冲突：它改的是双击输入，本 mod 改的是 Ctrl/Alt/Shift + 点击和快捷键。
- 如果装着 `SpaciousStations` 之类扩展槽位的 mod，本 mod 直接遍历 `StationComponent.storage`，所以超出原版 UI 数组的槽位也会被处理；容量上限也由游戏和该 mod 共同钳制。

## 实现要点

- Harmony patch `Slider.OnPointerDown`，判断点中的是不是物流塔槽位的 `maxSlider`，再处理 Ctrl/Alt/Shift；这样点在滑条手柄上也能触发。
- 通过 `AccessTools.Field` 拿 `UIStationWindow.storageUIs` 和 `UIControlPanelStationInspector.storageUIs`（两者都是私有字段）。
- 总控面板的槽位 UI 是 `UIControlPanelStationStorage`，通过其 `masterInspector.transport` 调用同一套 `SetStationStorage`。
- 范围按钮遍历 `GameData.factories` 和 `PlanetFactory.transport.stationPool`，按 `planet.astroId` / `planet.star.astroId` 过滤；「当前星球拉满」对同星系的轨道采集器放行。按钮克隆自总控面板的 `filterPanel.mainTypeButtons`。
- Shift + 点击会记录样本槽位的物品 ID、当前上限，并用滑条的最大值判断样本是否已满；选中后范围按钮文字变黄，点范围按钮时只处理同物品槽位：样本已满传大值交给各站 clamp，未满则传样本数值。再 Shift + 点击同物品或关闭总控面板会清空选择。
- 范围操作后会按 `StationStore.max` 的实际值刷新总控面板槽位 UI，避免按物品设置时把未处理的槽位也显示成满值。
- 调用 `PlanetTransport.SetStationStorage(stationId, storageIdx, itemId, max, localLogic, remoteLogic, player)` 写入上限，游戏内部会 clamp 到真实上限；范围操作传入足够大的请求值，让 SpaciousStations 等 mod 的 clamp 生效。
- 用 `Slider.SetValueWithoutNotify` 刷新 UI，避免递归触发 `onValueChanged`。


## License

[MIT](LICENSE)
