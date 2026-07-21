# Operation PPS1000 FSM 重构 + M1/M2/M3 交付 — Excel 生成源数据

> 用途：请根据本文档生成 Excel 项目管理表。
> 项目：基板减薄运动控制系统 Operation 主流程
> 架构策略：**PPS1000 DeviceFsmBase + FutureCent 同步 tick（Continue/Next/Goto）全量重构**；CarChain 作 fallback 至 7/17
> 排期：2026-07-09 ~ 2026-07-28，单休（周日休息：7/12、7/19）
> 三个里程碑：**M1=7/18 空跑**，**M2=7/23 Handler**，**M3=7/28 AutoDress**
> 状态说明：
> - 软件完成状态：代码/FSM 改造是否完成
> - 机台完成状态：上机联调/验收是否完成
> - 综合任务状态：以机台验收为准

---

## Sheet1：里程碑总览

| 里程碑 | 截止日期 | 交付标准 | 架构目标 | 软件准备度 | 机台验收度 | 综合状态 |
|--------|----------|----------|----------|------------|------------|----------|
| M1 第一版空跑 | 2026-07-18 | PPS1000 FSM 驱动整链空跑；4 轮×6 角度 OMM 全 FSM；无 AutoDress；PPS1000 风格步骤日志 | P0~P3 完成；OperationDevice.StartAuto 默认路径 | 中 | 未开始 | 进行中 |
| M2 上下料 | 2026-07-23 | Handler Load/UnLoad 迁入 Loading/Unload FSM；ConfigOperation 标定可用 | Loading/Unload FSM 补 Handler 状态 | 低 | 未开始 | 未开始 |
| M3 自动修刀 | 2026-07-28 | OperationDressFsm + AutoDress 条件 Goto；含 Dress 全链试跑报告 | MainFsm 插入 Dress 段；7/18 后删除 CarChain fallback | 低 | 未开始 | 未开始 |
| Phase-清理 | 2026-07-28 后 | 删除 CarChain 路径；OperationViewModel 瘦身（Progress+命令+Manual IO） | VM <800 行 | — | — | 未开始 |

---

## Sheet2：任务明细（主表）

| 任务ID | 阶段 | 里程碑 | 任务序号 | 任务描述 | 项目进展描述 | 软件完成状态 | 机台完成状态 | 综合任务状态 | 关键文件/模块 | 机台待办/验收标准 | 任务负责人 | 开始日期 | 预计完成日期 | 是否休息日 | 风险 | 降级策略 | 备注 |
|--------|------|--------|----------|----------|--------------|--------------|--------------|--------------|---------------|-------------------|------------|----------|--------------|------------|------|----------|------|
| p0-infra-dll | P0 | M1 | 1 | FutureCent FSM 引擎 + OperationDevice 基础设施 | ① 仓内兼容层 StringSeqEventStateMachine/DeviceFsmBase；② OperationDeviceBase AutoTaskLoop；③ OperationDevice + OperationPrm DI 注入；④ Sync 层骨架 Motion/Cylinder/Probe | 部分完成 | 未开始 | 进行中 | Application.Run/Operation/Pps1000/** | 7/10 单轴 Move+Wait 手摇验证 | 待填 | 2026-07-09 08:30 | 2026-07-10 20:00 | 否 | DLL net472 兼容 | 继续用仓内 stub，后续替换 FutureCent DLL | P0 阻塞项 |
| p0-sync-layer | P0 | M1 | 2 | 同步硬件适配层骨架 | OperationSyncMotion Begin+Poll；OperationSyncCylinder；OperationSyncProbe；禁止 FSM 内 await | 部分完成 | 未开始 | 进行中 | Sync/OperationSync*.cs | 7/10 气缸双感应 Continue 单测 | 待填 | 2026-07-10 08:30 | 2026-07-10 20:00 | 否 | 异步 API 翻译慢 | 关键段 GetAwaiter().GetResult() 过渡 |  |
| p1-loading-main | P1 | M1 | 3 | OperationLoadingFsm + OperationMainFsm 骨架 | Loading 6 状态 sync；MainFsm 主链 18 顶层状态；子 FSM 委托 RunActiveSubFsm | 部分完成 | 未开始 | 进行中 | WorkFlow/OperationLoadingFsm.cs；OperationMainFsm.cs | 7/11 Loading 片段试运行 | 待填 | 2026-07-11 08:30 | 2026-07-11 20:00 | 否 | Handler 挤占 M1 | Handler 严格放 M2 |  |
| p1-process-origin | P1 | M1 | 4 | OperationProcessFsm — Origin + Rapid + Safety | 从 OperationViewModel OriginPart~SafetyPart 同步翻译；Continue 等 DI50/轴停 | 未开始 | 未开始 | 未开始 | WorkFlow/OperationProcessFsm.cs；OperationViewModel.cs OriginPart | 7/13 前半段机台联调 | 待填 | 2026-07-13 08:30 | 2026-07-13 20:00 | 否 | 水路联锁 | Demo 模式先验证 | 7/12 周日休 |
| p1-grind-sparkout | P1 | M1 | 5 | OperationProcessFsm — 三轮 Grind + SparkOut + Escape | Grind1/2/3 + SparkOut1/2/3 + TableZero 同步版 + Escape | 未开始 | 未开始 | 未开始 | OperationProcessFsm.cs；OperationViewModel GrindPart~EscapePart | 7/14~7/15 研磨段空跑；降 FeedSpeed 防撞 | 待填 | 2026-07-14 08:30 | 2026-07-15 20:00 | 否 | 撞机/过载 | 加大 SafetyGap |  |
| p2-measure-24 | P2 | M1 | 6 | OperationMeasureFsm 单轮 24 状态 | 与 CreateOMMSubSteps 逐步对齐：开门→测高位→6×(转台/开阀/关阀)→数据处理→回等待→关门 | 部分完成 | 未开始 | 进行中 | WorkFlow/OperationMeasureFsm.cs | 7/16 1st Measure 上机；探针非 Random | 待填 | 2026-07-16 08:30 | 2026-07-16 20:00 | 否 | 96 状态 bug 多 | 7/16 先 1 轮全角度 | **7/18 瓶颈** |
| p2-measure-4round | P2 | M1 | 7 | 4 轮 Measure 集成 MainFsm | MainFsm 1st/2nd/3rd/4thMeasure；MeasureContext.Round 1~4；CurrentMeasureRound 绑定 | 部分完成 | 未开始 | 进行中 | OperationMainFsm.cs；OperationMeasureContext.cs | 7/17 2nd/3rd/4th Measure 验证 | 待填 | 2026-07-17 08:30 | 2026-07-17 20:00 | 否 | 集成失败 | 先接 1st+4th Measure |  |
| p3-unload-main | P3 | M1 | 8 | OperationUnloadFsm + MainFsm 收尾集成 | Unload：VacuumStop→UnLoadInit→WaitSignal(DI03)；MainFsm UnLoading 子 FSM 委托 | 部分完成 | 未开始 | 进行中 | WorkFlow/OperationUnloadFsm.cs；OperationMainFsm.cs | UnLoading 段步骤切换正常 | 待填 | 2026-07-17 08:30 | 2026-07-17 20:00 | 否 | 破真空时序 | M1 可 Demo 跳过 DI |  |
| p3-vm-dualpath | P3 | M1 | 9 | OperationViewModel 双路径 + StartAuto | UsePps1000OperationFsm flag；Idle→StartAuto；Auto→StopAuto；CurrentSubStepName 绑 StepSequenceChanged | 已完成 | 未开始 | 进行中 | OperationViewModel.cs；SoftwareConfig.cs | 7/17 flag=true 试运行；7/18 默认 true | 待填 | 2026-07-17 08:30 | 2026-07-17 20:00 | 否 | 双轨维护 | 7/18 后删 CarChain |  |
| p3-m1-delivery | P3 | M1 | 10 | **M1 整链 FSM 空跑交付** | 整链 Auto 一键；日志「状态切换：旧→新」；4×6 OMM；Origin→Escape；UnLoading；输出试跑记录 | 未开始 | 未开始 | 未开始 | Operation 全链 FSM | **7/18 手动放片整链首跑 + M1 试跑记录** | 待填 | 2026-07-18 08:30 | 2026-07-18 20:00 | 否 | OMM 未通 | fallback CarChain 至 7/17 中午 | **M1 截止** |
| m1-env-done | 前置 | M1 | 11 | 已落地环境项（FSM 内复用） | Demo 配置、安全门 DI、探针 IProbeService、ConfigOperation、OperationConfig、基线 Recipe、UnLoadInit 骨架 | 已完成 | 未开始 | 进行中 | SoftwareConfig；ControlCardLeiSai；RecipeService；ConfigOperationViewModel | 确认 Demo=false；基线 Recipe 存在 | 待填 | 2026-07-09 08:30 | 2026-07-09 20:00 | 否 | — | 无 | 不重复开发 |
| m2-handler-load | M2 | M2 | 12 | Handler 迁入 Loading FSM | LoadInit 上料位+VacuumHandler_Sol；DI32/DI70/DI71；EnsureHandlerTransferSafe | 未开始 | 未开始 | 未开始 | OperationLoadingFsm.cs；OperationConfig | 7/20~7/22 上下料位标定 | 待填 | 2026-07-20 08:30 | 2026-07-22 20:00 | 否 | 电气未就绪 | 仅转台到料位 |  |
| m2-handler-unload | M2 | M2 | 13 | Handler 迁入 Unload FSM | UnLoadInit 下料位；VacuumHandler 缩回；WaitSignal 完善 | 未开始 | 未开始 | 未开始 | OperationUnloadFsm.cs | 7/22 Handler DI/真空验证 | 待填 | 2026-07-20 08:30 | 2026-07-22 20:00 | 否 | 时序不对 | 保留手动放片 fallback |  |
| m2-config-op | M2 | M2 | 14 | ConfigOperation 上下料位联调 | Set/Move Loading/Unloading；Save 持久化 | 已完成 | 未开始 | 未开始 | ConfigOperationViewModel.cs | 7/20 机台标定并 Save | 待填 | 2026-07-20 08:30 | 2026-07-20 20:00 | 否 | 位未标定 | Handler 位为 0 时跳过 |  |
| m2-delivery | M2 | M2 | 15 | **M2 Handler 整线 FSM 交付** | 完整 FSM 含 Handler 上料→加工→下料 | 未开始 | 未开始 | 未开始 | Loading/Unload FSM 全量 | **7/23 Handler 整线验收** | 待填 | 2026-07-23 08:30 | 2026-07-23 20:00 | 否 | M2 仅 4 工作日 | 7/18 六下午提前联调 | **M2 截止** |
| m3-dress-fsm | M3 | M3 | 16 | OperationDressFsm 七子步 | 从 DressPart 同步翻译；MainFsm 插入 1st/2nd/3rdDress；SparkOut 后 AutoDress Goto | 未开始 | 未开始 | 未开始 | WorkFlow/OperationDressFsm.cs（待建） | 7/24 修刀位标定 | 待填 | 2026-07-24 08:30 | 2026-07-26 20:00 | 否 | 接触位不准 | 只开 AutoDress2ndGrindUse |  |
| m3-autodress-goto | M3 | M3 | 17 | AutoDress 条件 Goto + 全链试跑 | if (Prm.AutoDress2ndGrindUse) Goto("2ndDress") else Goto("2ndMeasure")；Recipe 参数固化 | 未开始 | 未开始 | 未开始 | OperationMainFsm.cs；RecipeParameter | 7/27~7/28 含 Dress 全链 | 待填 | 2026-07-24 08:30 | 2026-07-28 20:00 | 否 | AutoDress 不稳定 | 只保留 2nd AutoDress |  |
| m3-delivery | M3 | M3 | 18 | **M3 含 Dress 全链交付** | Handler+Measure+Grind+条件 Dress+UnLoading；输出 M3 试跑报告 | 未开始 | 未开始 | 未开始 | Operation 全链 FSM | **7/28 M3 试跑报告** | 待填 | 2026-07-28 08:30 | 2026-07-28 20:00 | 否 | Dress 进刀不连续 | 加大 SafetyGap | **M3 截止** |
| phase-cleanup | 收尾 | 收尾 | 19 | 删除 CarChain + VM 瘦身 | BuildCarChain 标记删除；VM 仅 Progress+Start/Stop+Manual IO；目标 <800 行 | 未开始 | 未开始 | 未开始 | OperationViewModel.cs | 回归 Manual/Auto 切换 | 待填 | 2026-07-29 08:30 | 2026-08-05 20:00 | 否 | 面板 IO 回归 | 保留 VM 事件桩 | M3 通过后 |

---

## Sheet3：日排产 / 并行建议

| 日期 | 星期 | 是否工作日 | 里程碑/阶段 | 软件侧 | 机台侧 |
|------|------|------------|-------------|--------|--------|
| 2026-07-09 | 周四 | 是 | P0 | FSM 引擎 stub + OperationDevice 空壳；Demo/安全门/Recipe 验证 | Demo 切换；基线 Recipe |
| 2026-07-10 | 周五 | 是 | P0 | Sync 层 Motion/Cylinder/Inverter 骨架 | 手摇验证轴 IO |
| 2026-07-11 | 周六 | 是 | P1 | OperationLoadingFsm + MainFsm 骨架；UsePps1000OperationFsm flag | Loading 片段试运行 |
| 2026-07-12 | 周日 | 否 | 休息 | — | 单休 |
| 2026-07-13 | 周一 | 是 | P1 | ProcessFsm：Origin + Rapid + Safety | 前半段机台联调 |
| 2026-07-14 | 周二 | 是 | P1 | Grind1 + SparkOut1 + TableZero | 单段 Grind 空跑 |
| 2026-07-15 | 周三 | 是 | P1 | Grind2/3 + SparkOut2/3 + Escape 补齐 | 研磨段联调 |
| 2026-07-16 | 周四 | 是 | P2 | MeasureFsm **单轮 24 状态**全部实现 + 探针采样 | 1st Measure 上机 |
| 2026-07-17 | 周五 | 是 | P2+P3 | 4 轮 Measure 集成；UnloadFsm；**VM 切 StartAuto** | 2nd/3rd/4th Measure 验证 |
| 2026-07-18 | 周六 | 是 | **M1 交付** | 关闭 CarChain fallback；support | **整链 FSM 空跑 + 试跑记录** |
| 2026-07-19 | 周日 | 否 | 休息 | — | 单休 |
| 2026-07-20 | 周一 | 是 | M2 | Handler 状态迁入 Loading FSM | 上下料位标定 |
| 2026-07-21 | 周二 | 是 | M2 | Handler 迁入 Unload FSM | Handler DI/真空验证 |
| 2026-07-22 | 周三 | 是 | M2 | Loading/Unload FSM 收尾 | Handler 联调继续 |
| 2026-07-23 | 周四 | 是 | **M2 交付** | Handler FSM 整线 support | **Handler 整线验收** |
| 2026-07-24 | 周五 | 是 | M3 | OperationDressFsm 七子步 | 修刀位标定 |
| 2026-07-25 | 周六 | 是 | M3 | AutoDress Goto 逻辑 | AutoDress 上机（先 2nd） |
| 2026-07-26 | 周日 | 是 | M3 | Dress + MainFsm 集成 | Dress 联调 |
| 2026-07-27 | 周一 | 是 | M3 | 全链参数固化 | 含 AutoDress 试跑 |
| 2026-07-28 | 周二 | 是 | **M3 交付** | M3 试跑报告 | **M3 截止验收** |

---

## Sheet4：风险矩阵

| 风险编号 | 风险描述 | 影响阶段 | 影响里程碑 | 触发条件 | 降级策略 | 责任人 |
|----------|----------|----------|------------|----------|----------|--------|
| R1 | 全量 sync 翻译 async 超时 | P1~P2 | M1 | 7/16 单轮 OMM 未通 | OMM 先 1 轮全角度，2~4 轮复制数据；7/17 前保留 CarChain fallback | 待填 |
| R2 | net472/481 + FutureCent DLL 兼容 | P0 | M1 | P0 编译阻塞 | 仓内 StringSeqEventStateMachine stub；或 Shell 升 4.8.1 | 待填 |
| R3 | 96 个 OMM 状态 bug 多 | P2 | M1 | 7/17 集成失败 | 按轮次增量：7/16 只接 1st+4th Measure | 待填 |
| R4 | FSM 与 CarChain 双轨维护 | P3 | M1~M2 | 人力分散 | 7/18 后删除 CarChain 路径 | 待填 |
| R5 | Handler 挤占 M1 | M2 | M1 | Handler 提前开发 | Handler 严格放 7/20~23 | 待填 |
| R6 | 7/14 Grind 撞机/过载 | P1 | M1 | OutputTorque 超限 | 降 FeedSpeed、加大 SafetyGap | 待填 |
| R7 | Measure 6 角度转台标定未就绪 | P2 | M1 | 角度位为 0 | Demo 模式先跑通链；标定后补全 TurnTable | 待填 |
| R8 | Dress 接触位不准 | M3 | M3 | Manual 修刀异常 | 只开 AutoDress2ndGrindUse | 待填 |
| R9 | M2 仅 4 个工作日 | M2 | M2 | Handler 联调超时 | 7/18 六下午提前启动 Handler 联调 | 待填 |

---

## Sheet5：架构演进与软件清单

### 目标架构组件（PPS1000 FSM）

| 组件 | 类型 | 状态 | 路径 | 说明 |
|------|------|------|------|------|
| OperationViewModel | UI 层 | 已有，改造中 | Application.Run/ViewModels/OperationViewModel.cs | Start/Stop 绑 OperationDevice；CurrentSubStepName 绑 FSM |
| OperationDevice | Device 层 | 已建 | Application.Run/Operation/Pps1000/Device/OperationDevice.cs | 注入 ControlCard/Cylinder/Inverter/Probe/Config/Recipe |
| OperationDeviceBase | Device 基类 | 已建 | Application.Run/Operation/Pps1000/Device/OperationDeviceBase.cs | AutoTaskLoop + StartAuto/StopAuto |
| OperationMainFsm | 主 FSM | 骨架完成 | Application.Run/Operation/Pps1000/WorkFlow/OperationMainFsm.cs | Loading→4×Measure→Process→UnLoading |
| OperationLoadingFsm | 子 FSM | 骨架完成 | WorkFlow/OperationLoadingFsm.cs | LoadInit 同步版 |
| OperationMeasureFsm | 子 FSM | 骨架完成 | WorkFlow/OperationMeasureFsm.cs | 24 状态/轮 × 4 轮 |
| OperationProcessFsm | 子 FSM | 骨架待填 | WorkFlow/OperationProcessFsm.cs | Origin~Escape 按段注入 |
| OperationUnloadFsm | 子 FSM | 骨架完成 | WorkFlow/OperationUnloadFsm.cs | VacuumStop/UnLoadInit/WaitSignal |
| OperationDressFsm | 子 FSM | 待建 | WorkFlow/OperationDressFsm.cs | M3 七子步 |
| OperationSyncMotion | 同步适配 | 已建 | Sync/OperationSyncMotion.cs | BeginMoveAbsolute + PollMoveComplete |
| OperationSyncCylinder | 同步适配 | 已建 | Sync/OperationSyncCylinder.cs | Extend/Retract + PollComplete |
| OperationSyncProbe | 同步适配 | 已建 | Sync/OperationSyncProbe.cs | 四通道最大值 |
| StringSeqEventStateMachine | FSM 引擎 | 仓内 stub | Fsm/StringSeqEventStateMachine.cs | 可替换 FutureCent DLL |
| StepChain / CarChain | Fallback | 已有 | OperationViewModel.BuildCarChain | 7/17 前 fallback；7/18 后删除 |

### 已完成软件项（直接复用，FSM 内翻译逻辑）

| 改动项 | 状态 | 文件 |
|--------|------|------|
| Demo 模式迁入 SystemConfig | 已完成 | Application.Share/Config/SoftwareConfig.cs |
| UsePps1000OperationFsm Feature Flag | 已完成 | SoftwareConfig.cs（默认 false，7/18 改 true） |
| 安全门 DI 修复 | 已完成 | Hardware.ControlCard.LeiSai/ControlCardLeiSai.cs |
| 探针 IProbeService 接入 | 已完成 | OperationViewModel + OperationSyncProbe |
| ConfigOperation 上下料位 | 已完成 | ConfigOperationViewModel.cs |
| 基线 Recipe 自动创建 | 已完成 | Application.Recipe/RecipeService.cs |
| OperationConfig | 已完成 | Application.Share/Config/OperationConfig.cs |
| RunModule DI 注册 OperationDevice | 已完成 | Application.Run/RunModule.cs |

### Feature Flag

| 配置项 | 默认值 | 作用 |
|--------|--------|------|
| SoftwareConfig.UsePps1000OperationFsm | false（7/18 起 true） | true→OperationDevice.StartAuto；false→CarChain |
| SoftwareConfig.IsHandwareDemoPlatForm | false | Demo 空跑跳过 IO 联锁 |

### M1 主链 FSM 状态顺序（无 Dress）

初始化 → 开始 → Loading → 1stMeasure → Origin → Rapid → Safety → 1stGrind → 1stSparkOut → 2ndMeasure → 2ndGrind → 2ndSparkOut → 3rdMeasure → 3rdGrind → 3rdSparkOut → Escape → 4thMeasure → UnLoading → 结束

### OperationMeasureFsm 单轮 24 状态（与 CreateOMMSubSteps 对齐）

1. 测高气缸开门  
2. 测高轴到开阀测量位  
3–20. 6 角度 ×（转台到角度 / 探头开阀 / 探头关阀）  
21. 测高数据处理  
22. 测高轴回等待位  
23. 测高气缸关门  
24. 轮次结束  

---

## Sheet6：Phase 与里程碑映射

| Phase | 名称 | 日历 | 对齐里程碑 | 核心交付 |
|-------|------|------|------------|----------|
| P0 | 基础设施 | 7/9–7/10 | M1 | FSM 引擎 + OperationDevice + Sync 骨架 |
| P1 | 主链非 OMM | 7/11, 7/13–7/15 | M1 | LoadingFsm + ProcessFsm Origin~Escape |
| P2 | OMM 完整 | 7/16–7/17 | M1 | MeasureFsm 96 状态 + 4 轮集成 |
| P3 | M1 交付 | 7/17–7/18 | **M1** | UnloadFsm + VM StartAuto + 整链空跑 |
| M2 | Handler | 7/20–7/23 | **M2** | Loading/Unload Handler 状态 |
| M3 | AutoDress | 7/24–7/28 | **M3** | DressFsm + Goto + 全链报告 |
| 清理 | VM 瘦身 | 7/28 后 | 收尾 | 删 CarChain；VM <800 行 |

---

## 给 Excel 生成 AI 的格式要求

1. 生成 **6 个工作表**：里程碑总览、任务明细、日排产、风险矩阵、架构与软件清单、Phase 映射
2. **任务明细**为主表，按开始日期排序
3. 状态列使用下拉：**未开始 / 进行中 / 已完成 / 已取消**
4. **软件完成状态、机台完成状态、综合任务状态**分开列
5. 日期列格式：**YYYY-MM-DD**
6. 负责人列保留空白
7. 里程碑截止日高亮：**2026-07-18、2026-07-23、2026-07-28**
8. 休息日（**2026-07-12、2026-07-19**）在日排产表中标灰
9. 增加列：**实际完成日期、阻塞问题** 供现场填写
10. P3 行（p3-unload-main / p3-vm-dualpath / p3-m1-delivery）在任务明细中单独成组便于跟踪

---

## 给其他 AI 的一句话指令（可直接粘贴）

> 请把上面 Markdown 转成 Excel（.xlsx），包含 6 个 Sheet：里程碑总览、任务明细、日排产、风险矩阵、架构与软件清单、Phase 映射。任务明细按开始日期排序；软件/机台/综合状态分开；负责人留空；三个里程碑截止日（7/18、7/23、7/28）高亮；两个周日休息日（7/12、7/19）标灰；并增加「实际完成日期」「阻塞问题」两列。
