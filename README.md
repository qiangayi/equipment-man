# EquipmentMan · 设备面板

Windows 11 的任务栏小工具：把已配对蓝牙设备的电量钉在任务栏上，点一下就能连接或断开。

## 现在能做什么

- **任务栏电量条**：最多 4 个设备并排，显示电量百分比与状态色（绿 / 黄 / 红），离线显示 `—`
- **设备面板**：点任务栏条或托盘图标打开，列出全部已配对设备（含离线），一键连接 / 断开
- **环境**：最多 4 套环境（工作 / 家里 / …），每套记住一组任务栏设备，弹窗顶部一键切换
- **设置**：环境管理（新建 / 重命名 / 删除）、按环境勾选设备与排序、告警阈值、开机自启、低电量提醒开关
- **低电量提醒**：跌破 20% / 10% 时弹一次托盘气泡，回升后重新武装
- **绿色版**：自包含单文件，双击即用，配置和日志都在程序目录

## 运行

需要 Windows 11 x64。

```powershell
# 开发
dotnet run --project src/EquipmentMan.App

# 发布单文件（输出 publish/win-x64/EquipmentMan.exe，约 55 MB）
powershell -File scripts/publish.ps1
```

开发时可用启动参数直接打开界面，省得每次去点：

```powershell
EquipmentMan.exe --panel          # 启动即打开设备面板
EquipmentMan.exe --settings       # 启动即打开设置
EquipmentMan.exe --exit-after=5   # 5 秒后自动退出（验证退出路径 / CI 冒烟）
EquipmentMan.exe --demo-busy      # 把设备标成"连接中"，看闪烁动画
```

## 文件位置

| 文件 | 位置 |
|---|---|
| 配置 | 程序目录 `settings.json`；目录不可写时回退 `%LOCALAPPDATA%\EquipmentMan\settings.json` |
| 日志 | 程序目录 `logs\app-yyyyMMdd.log`，保留 7 天 |

## 实现要点

- **电量**：`DEVPKEY_Bluetooth_Battery`（`{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`），即 Windows 设置页显示的同一份数据。Windows 会把最后一次读数留在设备节点上，所以必须用 `System.Devices.Aep.IsConnected` 过滤，离线一律显示 `—`。
- **连接 / 断开**：WinRT 没有公开接口，走 `BluetoothSetServiceState`（`bthprops.cpl`），对 A2DP `110B` / AVRCP `110E` / HFP `111E` 开关服务。连接前必须先关闭该设备全部服务，否则重复 Enable 不会触发连接。实测普通权限即可，不需要管理员。
- **任务栏嵌入**：`SetParent(Shell_TrayWnd)` + `WS_CHILD`，并且 **`WS_EX_LAYERED` 必须在 `CreateParams` 里声明**——Windows 11 的任务栏是 XAML 合成层，事后补设分层样式不会报错，但窗口在屏幕上完全不显示。

## 工程结构

```
src/EquipmentMan.Core      模型、配置、日志（不依赖 Windows）
src/EquipmentMan.Windows   蓝牙枚举 / 电量 / 连接断开 / P-Invoke
src/EquipmentMan.App       WinForms：任务栏条、面板、设置、托盘
src/EquipmentMan.Probe     控制台探针（设备、服务、连接断开的原始验证）
src/EquipmentMan.TaskbarDemo  任务栏嵌入的最小 Demo
```

## 稳定性

- Explorer 重启或任务栏重建后，任务栏条会自动重建并重新挂载，托盘图标也会重新注册
- 开机自启的注册表项如果因程序位置变化失效，启动时会按配置校正

## 已知限制

- 只支持 Windows 11 x64，Win10 不做
- 只处理经典蓝牙音频设备；BLE 设备电量走 Windows 缓存，读不到时显示 `—`
- 双耳耳机只显示总电量，左右耳/充电盒需要厂商协议，暂不支持
- 罗技 2.4G（HID++）已实测读电量（G903 48%）
- 左右耳/充电盒独立电量：标准协议不支持，需要厂商私有协议；BLE 设备若暴露多个电池服务会自动分部件显示
- 设备不可达时点「连接」要等 20~27 秒才返回（底层 `SetServiceState` 阻塞），期间按钮显示 `…`

## 参考与许可

- [BrimDeck](https://github.com/MoFeng2223/BrimDeck)（Apache-2.0）：设备电量读取与罗技 HID++ 实现
- [LiteMonitor](https://github.com/Diorser/LiteMonitor)：任务栏嵌入的工程做法（无许可证，仅参考思路，未复制代码）

本项目采用 Apache-2.0。
