# V0.5 S3 回执（前任模型与性别池 / P6）

## 数据模型与存档
- 新增 `SunshineSex { Male, Female }`、`SunshineAvatar`（男 `Assets/Shicheng/Characters/Player.vrm`，女 `Assets/Shicheng/Characters/Plaxer.vrm`）、`NamePoolEntry(Name, Sex)` 与 `SunshineProfile`；未改动玩家当前受控第一人称 XR Rig，与 `_Shared/Scripts/Graveyard.cs` 只读契约完全兼容。
- `SunshineNames.csv` 与 `BuiltInEntries` 为全部 45 名显式配置 `sex` 列（23M + 22F，禁止按拼写猜测；旧单列名字池按 V0.5 升级并保留旧重载兼容）。#4 `Sora` 固定 `Female`（老死葬于花丘主墓，不入地下室死亡模型）；#1–#3 固定抽取 `2 Male + 1 Female`（前 4 任合计 2M+2F）；#5 起剩余 42 名（21M+21F）按种子随机配对翻转，呈 ~1:1 均衡抽取。
- 名字生成时即绑定 `Name + Sex + Model`：`IdentityRecord`、`RobotSlot`、`WallName` 均携带 `Sex/Model`，`IdentitySnapshot` 新增 `hasCurrentSex/currentSex/currentModel` 与 `predecessorRecords`，跨死亡、重生、存档与读档在墓碑、名字墙、地下室死亡模型及 `TryGetProfile` 档案查询间一致复用。

## 变更文件与验证（完成项：avatars / P6）
- 身份与数据：`Story/Identity/SunshineIdentity.cs`, `SunshineRegistry.cs`, `FinaleRoster.cs`, `Story/Resources/SunshineNames.csv`
- 地下室模型与工具：`Finale/Runtime/Chaser.cs`, `ChaserDirector.cs`, `CopyRegistry.cs`, `FinaleDebugOverlay.cs`, `Finale/Editor/FinaleMenus.cs`
- 测试与回执：`Story/Tests/EditMode/S3AvatarTests.cs`, `Docs/V05/receipts/V05_RECEIPT_S3.md`（Roslyn 离线编译全部 8 个程序集 0 错误；Mono 运行 `S3AvatarTests` 4 项及 `P1Identity/FinaleRoster/Save` 共 19 项单测全绿；`static_qa.py` OK）。

## 需要作者在 Unity 手动处理
1. 在 Project 选中 `Assets/Shicheng/Characters/Plaxer.vrm`，在 Inspector 勾选 `Migrate To Vrm1`（与 `Player.vrm` 一致）并点击 Apply 完成导入。
2. 执行 `FarmSide > Tools > Build > Finale > Build Chaser Prefab`（自动生成 `Chaser.prefab` 与女性 `Chaser_Female.prefab`），再执行 `Build Finale Scene`（或在 `Shicheng_Finale.unity` 的 `FinaleController > ChaserDirector.chaserFemalePrefab` 手动指定 `Chaser_Female.prefab`），最后在 Test Runner 复核 EditMode 测试。

## 风险
- `Plaxer.vrm` 当前尚未在 Unity 生成 `.meta`；在完成导入并执行构建菜单前，`ChaserDirector` 遇到女性槽位会打印一次警告并安全回退至 `chaserPrefab`，不会空引用崩溃。
- 书房保险柜合同照片（`Assets/Yunfan/Editor/StudyBuilder.cs`）属 `Assets/Yunfan` 禁改范围且当前为灰盒纯色块；后续若接真实头像可直接读取 `SunshineRegistry.Predecessors` / `TryGetProfile`。
