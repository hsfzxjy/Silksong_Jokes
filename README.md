# Silksong Jokes｜丝之歌整活合集

为《空洞骑士：丝之歌》原本的玩法添一点意外：把掠劫者堡垒的炮车搬到别处，钓鱼时拉上一群怪物甚至 Boss，或者让大黄蜂同时身患数种异常状态，再去找神医做手术。

各项功能可独立配置。进入存档后按 **F9** 打开 Jokes 设置。

作者：[hsfzxjy](https://github.com/hsfzxjy)

测试环境：Windows Steam《空洞骑士：丝之歌》1.1.33404（悲恸之海）。本 Mod 从已安装的游戏中加载原版素材，不随安装包分发游戏资源，无需安装钓鱼图鉴 Mod。

## 功能

### 掠劫者堡垒炮车

按 **F10** 在大黄蜂附近放置一台原版炮车。跳到炮口进入炮管，用游戏的左右移动键或摇杆控制瞄准，再按攻击键发射。

- 可以推着或攻击炮车使其移动；有合适水面时，炮车浮在水面上，不会沉底。
- 按 **F11** 固定或解除固定炮车的位置，固定时仍能改变炮管倾角。
- 可在 F9 → Fort cannon 中关闭手动瞄准、调整瞄准速度及更改快捷键。

炮车仅存在于当前场景，不写入存档。炮车空闲时再按 F10 可移除。

### 钓鱼体验

在 F9 → Fishing 中设置 **Maximum bite wait**，将有效抛竿后等待咬钩的时间限制在 0–60 秒，默认 5 秒，0 为原版行为。不改变抛竿、收线难度或无鱼水域的行为。

### 随机钓怪

在 F9 → Fishing monsters 中开启 **Reel in random monsters**（默认关闭）。普通鱼可以被随机敌人替换，包括 Boss；出水及飞行时使用相应怪物的原版图像，落地后激活其 AI 与碰撞，避免在水中死亡。

- **Chance per successful catch**：设置成功钓鱼时触发钓怪的概率，0–100%，默认 100%。
- **Include Boss encounters**：允许钓上 Boss，默认开启；可调整 Boss 与普通怪物的比例（默认 8% : 92%）。
- **Monsters per catch**：每次随机钓上 1 至设定上限只怪物，上限可设为 1–10。双 Boss 组合占两个名额。
- **Current region only**：只从当前原版地图区域的怪物与 Boss 中抽取，默认关闭。

候选池包含 188 种普通敌人及 46 种 Boss 遭遇；完整 Boss 池需要 Architect 及其依赖。实际可用数量会出现在设置中。详见 [Boss 支持状态](docs/fishing-boss-support.md)。

只替换普通鱼，不消耗一次性宝物或任务品。触发钓怪后不会再回退为鱼；若无法安全落地，会尝试寻找附近落脚点或改抽小型敌人。

### Debuff 与神医手术

F9 → Debuff 下有四个独立、可叠加的开关，默认关闭：

- **Blue blood (plasmification)**：切换为原版生质化蓝血状态，保留其生命、伤害及恢复机制。
- **Keep salt on land and walls**：地面行动与扒墙不再消除盐化；束缚、死亡及重生仍按原版规则处理。
- **Cursed mode**：临时装备原版诅咒纹章，关闭时恢复原有纹章，不覆盖剧情产生的纹章变化。
- **Frozen (no frost damage)**：持续呈现原版冰冻效果与生命面具抖动，但不受冰冻伤害，其他伤害不受影响。

**Add 8 blue masks (once)** 可一次性获得 8 格额外蓝血，随后自动取消勾选。再获得外部蓝血时，按原版阈值进入生质化状态。

雅纳碧（神医）手术成功后，四项开关自动关闭，蓝血、诅咒、盐化及冰冻一并清除，同时保留手术授予的巫妪纹章。

**Reset Yarnaby's quest and items** 可重复体验神医剧情。确认后重置相关任务、钢棘的背包及图鉴记录、第三幕罪途尸体旁的钢棘拾取状态，以及相关 NPC 的专题对话。重新接取神医的愿望，再前往罪途获取钢棘。

重置前请离开诊所及商人房间，并备份存档。重置不影响其他任务，不会移除已获得的巫妪纹章升级；相关变化将在下一次正常存档时保存。

## 安装

从 [GitHub Releases](https://github.com/hsfzxjy/Silksong_Jokes/releases) 下载对应版本的 `Silksong_Jokes-版本.zip`，不要下载 GitHub 自动生成的 Source code 压缩包。该 ZIP 同时支持 Gale 导入与手动安装。

### 方式一：Gale 安装（推荐）

1. 从 [Gale 官方发布页](https://github.com/Kesomannen/gale/releases) 下载并安装 Gale。
2. 在 Gale 选择 **Hollow Knight: Silksong**，新建或选择一个 Profile（档案）。
3. 在菜单中选择 **Import → ...local mod**（导入本地 Mod），选中下载的 `Silksong_Jokes-版本.zip`，**不要事先解压**。
4. 等待安装完成。安装包的 `manifest.json` 声明了 AssetHelper 和 Architect 的依赖，Gale 会从 Thunderstore 解析并安装缺少的依赖。若提示缺失依赖，先在同一 Profile 安装下方手动安装部分列出的相应依赖。
5. 在 Mod 列表确认 Jokes 与全部依赖均已启用，点击 **Launch modded** 启动游戏；不要选 Launch vanilla。进入存档后按 F9 查看设置。

升级时退出游戏，对同一 Profile 重新导入新版 ZIP 即可。不需要手动将 DLL 复制到游戏目录，也不要同时使用手动安装的另一份 Jokes。

### 方式二：手动安装

#### 1. 安装 Mod 加载器

从 Thunderstore 下载 [BepInExPack Silksong 5.4.2304](https://thunderstore.io/c/hollow-knight-silksong/p/BepInEx/BepInExPack_Silksong/v/5.4.2304/) 并按照 [丝之歌 BepInEx 手动安装教程](https://github.com/silksong-modding/BepInExPack-Silksong#installation-manual) 安装。

通过 Steam 游戏属性中的「已安装文件 → 浏览」可打开游戏根目录。按教程将加载器文件放入该目录，启动游戏一次并退出，确认已生成 `BepInEx/plugins/`。已有兼容加载器时无需重复安装。

#### 2. 安装依赖

从以下 Thunderstore 页面选择 **Manual Download** 下载压缩包并解压。以下版本与本项目验证过的依赖组合一致。

基础功能必需：

- [MonoDetour 0.7.9](https://thunderstore.io/c/hollow-knight-silksong/p/MonoDetour/MonoDetour/v/0.7.9/)
- [MonoDetour BepInEx 5 0.7.9](https://thunderstore.io/c/hollow-knight-silksong/p/MonoDetour/MonoDetour_BepInEx_5/v/0.7.9/)
- [I18N 1.0.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/I18N/v/1.0.2/)
- [AssetHelper 1.3.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/v/1.3.2/)

使用完整的随机钓鱼 Boss 池还需安装：

- [SilksongPrepatcher 1.3.0](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/SilksongPrepatcher/v/1.3.0/)
- [DataManager 1.2.1](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/DataManager/v/1.2.1/)
- [WavLib 1.1.1](https://thunderstore.io/c/hollow-knight-silksong/p/SFGrenade/WavLib/v/1.1.1/)
- [UnityHelper 1.0.1](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/UnityHelper/v/1.0.1/)
- [ModMenu 0.4.3](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/ModMenu/v/0.4.3/)
- [Modlist 0.3.1](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/Modlist/v/0.3.1/)
- [FsmMaster 0.3.6](https://thunderstore.io/c/hollow-knight-silksong/p/ConstructiveCynicism/FsmMaster/v/0.3.6/)
- [FsmUtil 0.3.16](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/FsmUtil/v/0.3.16/)
- [Architect 3.52.11](https://thunderstore.io/c/hollow-knight-silksong/p/cometcake575/Architect/v/3.52.11/)

各依赖压缩包的布局可能不同：

- 包内 `core/` 的文件放入游戏目录的 `BepInEx/core/`（例如 MonoDetour 核心库）。
- 包内 `patchers/` 的文件放入 `BepInEx/patchers/`（例如 MonoDetour BepInEx 5、SilksongPrepatcher 的补丁）。
- 包内 `plugins/` 的内容放入 `BepInEx/plugins/`，建议按 Mod 分子目录，保留库及语言文件的相对结构。
- 如果包直接包含插件 DLL 或插件目录（例如 Architect/Architect.dll），将其连同相关文件放在 `BepInEx/plugins/` 下。
- 不需要复制 `manifest.json`、`icon.png` 和 README 等包描述文件。不要将所有 DLL 都混放在 plugins 中，也不要重复安装旧版依赖；Architect 依赖的旧版 AssetHelper、MonoDetour 或 I18N 使用上方较新的兼容版本即可。

#### 3. 安装 Jokes

解压本项目的 ZIP，将 `plugins/Jokes.dll` 放入游戏目录的 `BepInEx/plugins/Jokes/`（或直接放入 `BepInEx/plugins/`）。旧版升级时删除或替换旧 DLL，只保留一份。

启动游戏，进入存档后按 F9。如果未出现设置界面，检查 `BepInEx/LogOutput.log` 中是否有加载或依赖错误，并确认使用的是适配《丝之歌》的 BepInEx 5。

## 默认快捷键

- **F9**：打开或关闭 Jokes 设置（不会自动暂停游戏）。
- **F10**：放置或移除炮车。
- **F11**：固定或解除固定炮车位置。

可在 Jokes 设置中重新绑定快捷键。

## 构建与发版

在 Windows 上用 PowerShell 运行 `./build.ps1`（需要 Python 3）；脚本校验下载的编译依赖、运行测试，再把 ZIP 写入 `dist/`。构建不需要安装游戏或提供 Steam 凭据。

更新 `VERSION` 并提交后，打同版本的 `vX.Y.Z` 标签并推送。GitHub Actions 会构建、测试并上传安装包到 Releases。也可以在 Actions 手动运行：不填标签只构建，填写已存在的标签可补跑该版本。
