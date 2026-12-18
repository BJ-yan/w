# 项目标准目录规范与 AAA 美术资产接入流程

## 一、标准 `Assets/` 目录结构

根目录严格只保留两个顶级目录：**`_Project/`**（本项目全部自研内容）与 **`ThirdParty/`**（全部第三方资源包，彻底隔离）。

```text
Assets/
├── _Project/                      # 本项目自研资产（场景 / 代码 / 美术 / 预制体 / 配置严格分离）
│   ├── Scenes/                    # 仅存放 .unity 场景
│   │   ├── BattlefieldSandbox.unity
│   │   └── UnitTestArena.unity
│   ├── Scripts/                   # C# 代码（按架构分层，每层独立 .asmdef）
│   │   ├── Core/                  # 公共常量、数学与调色板
│   │   ├── Simulation/            # 纯确定性战术仿真（零 Unity 表现层耦合）
│   │   ├── Presentation/          # 单位视图、镜头、VFX、音频、场景控制
│   │   ├── UI/                    # UI Toolkit 控制器
│   │   ├── Platform/              # Steamworks 等平台层预留
│   │   └── Editor/                # 编辑器构建与自动化管线
│   ├── Tests/                     # 自动化单元测试
│   │   ├── EditMode/
│   │   └── PlayMode/
│   ├── Art/                       # 美术原始与材质资源（按资产类别分离）
│   │   ├── Animations/            # Animator Controller 与动画剪辑
│   │   ├── Materials/             # URP PBR 材质
│   │   ├── Models/                # 正式 3D FBX / Mesh（Characters / Vehicles / Weapons / Environment）
│   │   ├── Shaders/               # 自定义 Shader
│   │   └── Textures/              # 2K/4K PBR 贴图（Albedo / Normal / Mask / AO / VFX）
│   ├── Audio/                     # 音效与音乐
│   ├── Prefabs/                   # 预制体（按实体职责分离）
│   │   ├── Characters/            # 1938 步兵角色预制体
│   │   ├── Vehicles/              # 坦克与载具预制体
│   │   ├── Weapons/               # 重机枪、迫击炮、反坦克炮预制体
│   │   └── Props/                 # 弹药箱与战场小道具预制体
│   ├── Data/                      # ScriptableObject 数据配置
│   │   └── BattlefieldVisualLibrary.asset
│   ├── UI/                        # UXML / USS / Theme / PanelSettings
│   ├── Settings/                  # 工程级系统配置
│   │   ├── Rendering/             # URP Asset、PC/Mobile Renderer、VolumeProfile
│   │   └── Input/                 # InputSystem_Actions.inputactions
│   └── Docs/                      # 规范与美术替换文档
└── ThirdParty/                    # 第三方外部包（仅限占位/动画/通用道具，不污染主工程）
    ├── Animations/
    ├── Characters/
    ├── Environment/
    ├── Props/
    └── VehiclesAndWeapons/
```

---

## 二、CoH3 级 1938 角色与载具三阶段制作标准

严禁再使用“现代角色底模改色 + 代码拼装头盔”冒充 1938 史料士兵。正式商业资产严格走三阶段验收：

1. **阶段 1 — 史料考据参考板**：以 1938 年台儿庄战役真实历史照片、博物馆实物为准，明确服装版型、颜色、头盔弧线、单兵装具与武器尺寸。
2. **阶段 2 — 2D 角色设定原图（A-Pose 三视图）**：先产出对齐《英雄连3》写实微做旧画风、东亚面孔的角色概念与三视图，**美术总监/制作人审核原图通过后再进入 3D**。
3. **阶段 3 — 高精 3D PBR 模型与绑骨 FBX 导入**：
   - 模型放入：`Assets/_Project/Art/Models/Characters/`（步兵）、`Vehicles/`（载具）、`Weapons/`（武器）；
   - 步兵规范：Humanoid 骨骼（1.72–1.76m 真实人体比例，脚底严丝合缝贴合 `Y = 0`），15k–35k 三角面，URP Lit PBR（BaseMap / Normal / MetallicSmoothness / AO）；
   - 预制体绑定：在 `Assets/_Project/Data/BattlefieldVisualLibrary.asset` 中替换对应槽位即可生效，无需修改任何仿真或战斗逻辑代码。
