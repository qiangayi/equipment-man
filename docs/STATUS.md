# 项目状态

> 定时任务每次只推进一个最小步骤，读这里确认进度。

## 当前里程碑：M0 技术验证

| # | 验证项 | 状态 | 结论 |
|---|---|---|---|
| 1 | 已配对设备枚举 + 电量读取 | ✅ 通过 | 6 个端点 / 73 个设备节点，FreeClip 读到 80% |
| 2 | 未连接设备的陈旧电量 | ✅ 已复现 | 小米音箱显示 100% 但 `IsConnected=否`，必须过滤 |
| 3 | 非提权能否 `SetServiceState` | ⬜ 待测 | 需空闲时段（会切换音频） |
| 4 | 连接：全关 → 开 110B/110E/111E | ⬜ 待测 | 同上 |
| 5 | 断开：关全部服务，且不自动回连 | ⬜ 待测 | 同上 |
| 6 | Win11 任务栏嵌入 Demo | ⬜ 待测 | M0 后半段 |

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
- 提权：`SetServiceState` 会装卸驱动，可能返回 `5`（拒绝访问），M0 第 3 项就是判定它。
- 任务栏槽位最多 4 个，锚定应用图标区左侧。

## 红线

- 不删测试、不吞异常。
- 需要产品决策的问题不自己拍板，记进 `docs/DECISIONS.md` 后结束本轮。
- 空闲时段以外的自动任务不得操作蓝牙（会打断用户音频）。
