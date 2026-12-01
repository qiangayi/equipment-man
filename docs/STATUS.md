# 项目状态

> 定时任务每次只推进一个最小步骤，读这里确认进度。

## 当前里程碑：M0 技术验证

| # | 验证项 | 状态 | 结论 |
|---|---|---|---|
| 1 | 已配对设备枚举 + 电量读取 | ✅ 通过 | 6 个端点 / 73 个设备节点，FreeClip 读到 80% |
| 2 | 未连接设备的陈旧电量 | ✅ 已复现 | 小米音箱显示 100% 但 `IsConnected=否`，必须过滤 |
| 3 | 非提权能否 `SetServiceState` | ✅ 通过 | 普通用户下开关服务全部返回 0，**不需要提权** |
| 4 | 连接：全关 → 开 110B/110E/111E | ✅ 通过 | FreeClip 3 秒内重连，电量恢复（80%→70%） |
| 5 | 断开：关全部服务，且不自动回连 | ✅ 通过 | 关闭 6 个服务后 3 秒内断开，观察期内未自动回连 |
| 6 | 第二台设备（音箱）连接 | ⚠️ 部分 | SRS-XB10 服务开关全成功但未连上，疑似设备关机/不在范围 |
| 7 | Win11 任务栏嵌入 Demo | ✅ 通过 | 两种锚点都能显示；**关键：必须在 `CreateParams` 里带 `WS_EX_LAYERED`**，事后补设无效 |

## 探针用法

```powershell
dotnet run --project src/EquipmentMan.Probe -c Debug -- scan
dotnet run --project src/EquipmentMan.Probe -c Debug -- services  54:D9:C6:C6:08:C4
dotnet run --project src/EquipmentMan.Probe -c Debug -- connect   54:D9:C6:C6:08:C4
dotnet run --project src/EquipmentMan.Probe -c Debug -- disconnect 54:D9:C6:C6:08:C4
```

测试设备：

| 设备 | 地址 | 类型 |
|---|---|---|
| HUAWEI FreeClip | `54:D9:C6:C6:08:C4` | TWS 耳机（当前连接） |
| SRS-XB10 | `F8:DF:15:22:52:62` | 经典音箱 |
| Xiaomi Speaker-0332 | `50:4F:3B:99:77:79` | 经典音箱 |

## 已知约束

- 电量只对**已连接**设备有效，离线一律显示 `—`。
- ~~提权~~：M0 实测**不需要管理员权限**，绿色版双击即用，无需助手进程。
- 设备关机时 `SetServiceState` 仍返回 0（服务已启用），只是物理上连不上——UI 需要超时判定，不能只看返回值。
- 任务栏槽位最多 4 个，锚定应用图标区左侧。
- **任务栏嵌入必须用分层窗口**：`WS_EX_LAYERED` 要在 `CreateParams` 里声明，建好句柄后再 `SetWindowLong` 补设无效——窗口会"逻辑上在最上层、`WindowFromPoint` 也能命中，但屏幕上什么都不显示"。这一条踩了将近一小时。
- 屏幕截图要注意 DPI 虚拟化：PowerShell 默认非 DPI 感知，`GetWindowRect` 拿到的是逻辑坐标，直接 `CopyFromScreen` 会截错区域。

## 红线

- 不删测试、不吞异常。
- 需要产品决策的问题不自己拍板，记进 `docs/DECISIONS.md` 后结束本轮。
- 空闲时段以外的自动任务不得操作蓝牙（会打断用户音频）。
