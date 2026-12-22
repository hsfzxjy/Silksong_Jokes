# Silksong Jokes｜丝之歌整活合集

给《空洞骑士：丝之歌》加一些没什么必要、但值得试一回的玩法。第一项：**把掠劫者堡垒的炮车搬出堡垒。**

作者：[hsfzxjy](https://github.com/hsfzxjy)

## 01 · 掠劫者堡垒炮车

按 **F10** 在大黄蜂附近放一台原版炮车。跳到炮口会被吸进去；在炮管里用游戏的左右移动键或摇杆瞄准，再按攻击键发射。炮车可以推，也可以打着走。有合适水面时，炮车会放在水面上，不会沉底。

| 默认键 | 功能 |
| --- | --- |
| **F9** | 打开 Jokes 设置，可改绑快捷键、关闭手动瞄准或调瞄准速度。设置不会自动暂停游戏。 |
| **F10** | 放置炮车；炮车空闲时再按一次移除。 |
| **F11** | 固定或解除固定炮车位置，不影响炮管转动。 |

炮车只留在当前场景，不写入存档。Mod 从你安装的游戏里加载原版炮车，不随包分发游戏素材。测试目标为 Windows Steam《丝之歌》1.1.33404（悲恸之海）。

## 钓鱼体验

在 F9 → Fishing 中设置最大咬钩等待时间（0 表示原版，默认 5 秒），不改变抛竿、收线和无鱼水域的行为。

## 02 · 随机钓怪

在 **F9 → Fishing monsters** 打开 **Reel in random monsters**（默认关闭）。触发时，原版鱼被替换为随机敌人；出水、拉线和飞行时仅显示敌人的原贴图，着地后才激活原版 AI 和碰撞。只替换普通鱼，避免消耗一次性宝物或任务物品。触发钓怪后不再回退成鱼；没有合适落脚点时扩大搜索范围、改抽小型敌人，必要时保持纯视觉状态直至有安全地面。

普通怪候选池有 186 种；可另行关闭 **Include selected bosses**，开启后可调整 Boss 比例（0–100%），每次钓怪可随机产生 1–10 只敌人，数量上限可设置。为避免场景过载，最多同时存在 30 只钓出的敌人。

## 手动安装

1. 按 [BepInEx 5 手动安装教程](https://github.com/silksong-modding/BepInExPack-Silksong#installation-manual) 装好加载器，再安装 [AssetHelper 1.3.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/) 及该版本标明的依赖。已有兼容的 BepInEx 5 时，不要再装一份加载器。
2. 从 [GitHub Releases](https://github.com/hsfzxjy/Silksong_Jokes/releases) 下载并解压 `Silksong_Jokes-版本.zip`，把 `plugins/Jokes.dll` 放进游戏目录的 `BepInEx/plugins/`。升级时替换旧 DLL，别同时保留两份。
3. 进入存档，按 **F9** 看设置或 **F10** 放炮车。无需安装钓鱼图鉴。

## 构建与发版

在 Windows 上用 PowerShell 运行 `./build.ps1`（需要 Python 3）；脚本校验下载的编译依赖、运行测试，再把 ZIP 写入 `dist/`。构建不需要安装游戏或提供 Steam 凭据。

更新 `VERSION` 并提交后，打同版本的 `vX.Y.Z` 标签并推送。GitHub Actions 会构建、测试并上传安装包到 Releases。也可以在 Actions 手动运行：不填标签只构建，填写已存在的标签可补跑该版本。
