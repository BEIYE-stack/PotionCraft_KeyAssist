# Potion Craft Key Assist

《药剂工艺：炼金模拟器》(Potion Craft) 的 BepInEx 5 插件，用键盘按键代替鼠标来回拖动，实现：

- 自动来回**搅拌**（勺子，让试剂瓶沿路径移动）
- 自动**鼓风加热**（鼓风机，上下按压）
- 自动**研磨**（研杵，在研钵里绕圈）
- 自动**加入基底**（水/酒/油，把瓢抬到最高满速倾倒）
- 键盘**抓取五种盐**（虚空/月光/太阳/生命/贤者），按住期间照常移动鼠标控制添加速率
- **游戏内图形化改键界面**：按 `Home` 打开，点击按键按钮后按下新键即可修改；自动检测并拒绝与游戏/其它 Mod 冲突的按键

## 安装

1. 先安装 [BepInEx 5.4.22 x64](https://github.com/BepInEx/BepInEx/releases)（如果尚未安装）。
2. 下载 [Release](https://github.com/BEIYE-stack/PotionCraft_KeyAssist/releases) 中的 `PotionCraft_KeyAssist.zip`，解压出 `PotionCraft_KeyAssist.dll`。
3. 把 `PotionCraft_KeyAssist.dll` 放进游戏的 `BepInEx\plugins` 目录，例如：
   `...\steamapps\common\Potion Craft\BepInEx\plugins\PotionCraft_KeyAssist.dll`
4. 启动游戏即可生效。

## 默认按键

| 功能 | 默认按键 | 按住时行为 |
| --- | --- | --- |
| 搅拌 | `Q` | 勺子自动左右来回摆动，松开即停并放开勺子 |
| 研磨 | `E` | 研杵自动在研钵中绕圈，按住 0.5 秒升到满速，叶片与粉末合计约 2 秒磨满，松开即停并放开研杵 |
| 鼓风加热 | `X` | 鼓风机持续上下完整按压（来回鼓风），松开即停并放开鼓风机 |
| 加基底 | `Z` | 瓢自动抬到最高，并强制以最大倾倒量满速添加（水/酒/油），松开即停并放开瓢 |
| 抓取虚空之盐 | `1` | 从背包拿出虚空之盐并保持抓住，移动鼠标到坩埚上方控制添加速率 |
| 抓取月光之盐 | `2` | 同上（月光之盐） |
| 抓取太阳之盐 | `3` | 同上（太阳之盐） |
| 抓取生命之盐 | `4` | 同上（生命之盐） |
| 抓取贤者之盐 | `5` | 同上（贤者之盐） |
| 打开/关闭按键设置界面 | `Home` | 在正常游戏画面（未打开游戏菜单）按下，打开后游戏自身按键输入暂停 |

> 以上按键都是「按住执行，松开停止」。

## 改键

**推荐用游戏内界面**：在游戏中（未打开游戏菜单时）按 `Home` 打开设置面板，点击对应功能右侧的按键按钮，然后按下你想绑定的新按键，立即保存并生效，无需重启。

- **冲突保护**：界面会读取游戏自身的按键绑定（`Commands`）以及 `BepInEx\config` 下其它 Mod 的 `*Key*` / `*Hot*` 配置；选到被占用的键会红字提示并拒绝绑定，也与本 Mod 自己的其它功能查重。打开设置面板期间，游戏自身的按键命令处理被暂停，避免改键时误触发游戏操作。
- **已放行的按键**：数字 `1`~`9` 和 `Q` 虽然出现在游戏命令/TweakWizard 配置里，但允许绑定。说明：游戏中 `1`~`9` 仅用于对话选项选择（`Choose answer 1~9`），`Shift+1~9` 才是调试时间倍速；`Q` 是 Ukersn's TweakWizard 的“药水边缘吸附”键（`PotionEdgeSnappingKey`）。绑定这些键后，对应场景（对话/边缘吸附）下可能同时触发。
- **手动改配置**：也可编辑 `BepInEx\config\local.potioncraft.keyassist.cfg`，把 `MenuKey` / `StirKey` / `GrindKey` / `BellowsKey` / `LadleKey` / `SaltVoidKey` / `SaltMoonKey` / `SaltSunKey` / `SaltLifeKey` / `SaltPhilosophersKey` 改成输入系统里的按键名（如 `F3`、`F6`、`F10`、`F11`、`J`、`K`、`O`、`LeftCtrl` 等），重启游戏生效。
- 游戏默认占用 `F2`（编辑器暂停）、`F4`（控制台）、`F5`（快速保存）、`F7/F8/F9`（快速读档）、`F12`（截图）、`R/L/T/C/M/U/B/G/H`、`W/A/S/D`、数字键、小键盘 1-9、`Space`、`Esc`、`Enter` 等；其它 Mod 还占用了 `F1/F2`（AutoGarden）、`Q`（TweakWizard）、`Space`（SortBookmark）。默认键为 `Q`、`E`、`X`、`Z`、`1`~`5`、`Home`，其中 `Q` 与数字 `1`~`5` 属于上面说明的已放行按键。

## 使用前提与注意事项

- **搅拌**：勺子在坩埚里（已放好原料、勺子处于锅内状态），且不在教程锁定中。
- **研磨**：研杵在研钵中，且研钵里已有原料。
- **鼓风**：鼓风机已解锁（非教程锁定）。
- **加基底**：瓢已解锁（非教程锁定），且已在炼金台选用要添加的基底（水/酒/油）。
- **盐**：背包里至少有一份对应的盐；按住对应键后盐会被拿出并抓住，之后**正常移动鼠标**即可，鼠标离坩埚越近/在有效区域内添加越快；松开按键会把剩余的盐放回背包。
- 按键时**不要按住鼠标左键**；开始自动操作后也不要再按鼠标左键（会打断自动操作）。
- 仅在键鼠操作模式下生效；打开菜单/界面时会自动停止并松开。
- 自动操作期间，光标位置由插件接管（真实鼠标移动不影响操作）。
- 盐模式例外：插件不接管光标，鼠标位置完全由你控制。

## 可调参数（cfg 文件）

```ini
[Hotkeys]
MenuKey = Home
StirKey = Q
GrindKey = E
BellowsKey = X
LadleKey = Z
SaltVoidKey = Digit1
SaltMoonKey = Digit2
SaltSunKey = Digit3
SaltLifeKey = Digit4
SaltPhilosophersKey = Digit5

[Stir]
Amplitude = 0.85      ; 左右摆动幅度（世界单位，上限受勺子 maxSpoonXMovementDistance=1.1 限制）
Frequency = 1.5       ; 往返频率（次/秒）

[Grind]
RadiusX = 0.30        ; 绕圈水平半径
RadiusY = 0.20        ; 绕圈垂直半径
StartFrequency = 1.5  ; 刚按住时的绕圈频率（圈/秒）
MaxFrequency = 7.0    ; 加速后的绕圈频率（圈/秒）
RampSeconds = 0.5     ; 从慢速升到满速的时间（秒）
LeafStartInterval = 0.12 ; 刚开始时每次研磨叶片阶段的间隔（秒）
LeafMinInterval = 0.04   ; 加速后每次研磨叶片阶段的最小间隔（秒）
PileDuration = 1.5       ; 叶片磨完后把粉末磨满所需时间（秒），进度按二次曲线加速

[Bellows]
Frequency = 1.5       ; 按压往返频率（次/秒）

[Debug]
LogGeometry = true    ; 启动自动操作时在 BepInEx 日志输出几何参数
```

- 搅拌觉得移动太慢/太快：调 `[Stir] Frequency`（越大越快），幅度太大容易甩出有效区域就减小 `Amplitude`。
- 研磨想整体更快：调小 `[Grind] PileDuration`、`LeafStartInterval`、`LeafMinInterval`；想更“渐进”：调大 `RampSeconds`。旧的 `Frequency` 配置项已不再使用。
- 加热觉得太慢：调 `[Bellows] Frequency`（越大按压越快，注意别超过手感上限）。

> 升级提示：BepInEx 会保留旧配置文件里的数值。如果之前运行过 1.0.2 或更早版本，想使用 1.0.3 新的研磨默认参数，请删除 `BepInEx\config\local.potioncraft.keyassist.cfg`（按键会回到默认）或手动修改 `[Grind]` 下的数值。

## 日志与排障

- 日志文件：`BepInEx\LogOutput.log`。
- 启动时应有 `Potion Craft Key Assist loaded. Stir=..., Grind=..., Bellows=..., Ladle=..., SaltVoid=..., SaltMoon=..., SaltSun=..., SaltLife=..., SaltPhilosophers=..., Menu=...`。
- 改键界面：日志会输出 `Key Assist UI opened` / `Rebound <功能> to <按键>` / `Key Assist UI closed`。若按住 `Home` 没反应，请确认此时没有打开游戏菜单（暂停/配方书/天赋等）。
- 若按下按键没反应，日志里会有一条中文原因（例如“搅拌未启动：勺子不在坩埚内 / 教程锁定 / 未使用键鼠控制。”）。
- 若按了键只动一下就停：通常是因为被鼠标左键打断，松开鼠标再按一次。
- 若游戏更新后失效：游戏脚本程序集签名变化，需要重新编译源码。

## 从源码构建

环境要求：.NET SDK（6.0 及以上）+ 已安装的 Potion Craft 游戏文件（需已安装 BepInEx 5）。
构建时通过 `-p:PotionCraftDir`（或同名环境变量 `POTIONCRAFT_DIR`）指定游戏安装目录：

```powershell
dotnet build .\PotionCraft_KeyAssist.csproj -c Release -p:PotionCraftDir="C:\Program Files (x86)\Steam\steamapps\common\Potion Craft"
```

把引号中的路径替换为你的实际游戏安装目录即可。编译产物位于 `bin\PotionCraft_KeyAssist.dll`。

## 版本

- `1.0.3`：加基底时强制最大倾倒量，满速添加；研磨提速（0.5 秒升到满速，叶片与粉末合计约 2 秒磨满）。
- `1.0.2`：修复改键界面“恢复默认”仍恢复到 1.0.0 旧按键（`F6/F10/...`）的问题，现在会恢复到当前默认键位。
- `1.0.1`：默认按键改为作者常用键位（搅拌 `Q`、研磨 `E`、鼓风 `X`、加基底 `Z`、五种盐 `1`~`5`，改键界面 `Home`）。
- `1.0.0`：首个公开版本。

## 特别感谢

- [BepInEx](https://github.com/BepInEx/BepInEx) 与 [Harmony](https://github.com/pardeike/Harmony)
- [xiaoye97](https://github.com/xiaoye97) 的 PotionCraft 系列 Mod 参考

## 开源协议

本项目采用 [MIT License](LICENSE) 开源。
