# 项目 `w` — Unity 6 技术架构与工程规范

> **Unity 版本**：`6000.6.6f1`（arm64）  
> **渲染管线**：URP 17.6（PC High Quality Tier + Linear + HDR + ACES Tonemapping）  
> **目标平台**：Steam PC（Windows x64 / macOS / SteamOS）

---

## 1. 架构分层与程序集规划（Assembly Definitions）

为确保确定性模拟、战斗中途存档、战局回放与未来 Steam 联机同步，代码严格按单向依赖拆分为 4 层：

```text
Assets/_Project/
├── Art/                  # 模型、材质、贴图、Shader、VFX、地形素材
├── Audio/                # 枪炮音效、环境氛围、AudioMixer（暴露 MusicVol / SFXVol）
├── Data/                 # ScriptableObject 与外置 JSON 配置（单位/武器/弹道/战斗群/战役）
├── Prefabs/              # 步兵班组、载具、掩体、可破坏建筑、弹道特效预制体
├── Scenes/               # Boot / MainMenu / Skirmish / Campaign 场景
├── Scripts/
│   ├── Core/             # W.Core.asmdef — 公共常量、色板、事件总线、确定性数学辅助
│   ├── Simulation/       # W.Simulation.asmdef — 纯战术模拟（指令/班组/压制/掩体/弹道/后勤/LOS）
│   ├── Presentation/     # W.Presentation.asmdef — 相机、NavMesh、单位表现、VFX/Audio 驱动
│   ├── UI/               # W.UI.asmdef — UI Toolkit 战术 HUD、小地图、战斗群编组界面
│   ├── Platform/         # W.Platform.asmdef — Steamworks 封装、存档、本地化、Workshop Mod 加载
│   └── Editor/           # W.Editor.asmdef — 掩体烘焙、地图校验、数值导出工具
├── Tests/
│   ├── EditMode/         # W.Tests.EditMode.asmdef — 穿深/压制/补给/掩体纯逻辑单元测试
│   └── PlayMode/         # W.Tests.PlayMode.asmdef — 寻路/相机/战斗闭环集成测试
└── UI/                   # UXML / USS / PanelSettings / CJK 字体资产
```

### 依赖规则
- `W.Simulation` **禁止**直接依赖 `W.Presentation`、`W.UI` 或场景物体；优先纯 C# + `Unity.Mathematics` / `Unity.Collections` / `Unity.Jobs` / `Unity.Burst`。
- `W.Presentation` 与 `W.UI` 只读 `W.Simulation` 快照/事件，并通过指令接口提交玩家操作。
- `W.Platform` 隔离第三方 SDK（如 `Steamworks.NET` 或 `Facepunch.Steamworks`），保证无 Steam 客户端环境下也能正常跑编辑器与单元测试。

---

## 2. 已安装与规划的核心 UPM 包

| 包 ID | 用途 |
|---|---|
| `com.unity.render-pipelines.universal` | URP 渲染管线（Render Graph + SRP Batcher + GPU Instancing） |
| `com.unity.inputsystem` | 现代输入系统（框选、编队热键、战术镜头） |
| `com.unity.cinemachine` | RTS 战术镜头与过场平滑切换 |
| `com.unity.ai.navigation` | NavMeshSurface + 动态 `NavMeshObstacle`（掩体/建筑摧毁实时重挖） |
| `com.unity.burst` + `com.unity.collections` | 多线程批处理视线（LOS）、掩体采样与弹道查询 |
| `com.unity.localization` | 多语言本地化（首发简中 + 英文，支持 CJK 动态字库） |
| `com.unity.test-framework` | EditMode / PlayMode 自动化回归测试 |
| `com.unity.pipeline` | Unity CLI 自动化编译、测试、场景与运行态验收 |
| *(后续 M4 接入)* `Steamworks.NET` / `Facepunch.Steamworks` | Steam 成就、Steam Cloud、Steam Workshop、Steam Networking Sockets |

---

## 3. 工程纪律与 Steam 发布检查点

1. **脚本规范**：每个 `MonoBehaviour` 独占同名 `.cs` 文件（避免 Player 构建后场景脚本丢失）；禁止在运行时使用 `OnGUI` 绘制 HUD/菜单。
2. **Shader 规范**：URP 工程统一使用 `Universal Render Pipeline/Lit` 或自定义 Shader Graph；严禁引用 Built-in 的 `Standard` / `Unlit/Color`。
3. **版本控制**：`.gitignore` 排除 `Library/`、`Temp/`、`obj/`、`Build/`、`Logs/`、`UserSettings/`、`steam_appid.txt`；所有新建资产与其 `.meta` 同步提交。
4. **验证底线**：每次改动完成后检查 Console 零报错、运行受影响的 EditMode/PlayMode 测试，并保留可回滚的 Git 基线提交。
