# EquipmentMan · 设备面板

Windows 11 桌面小工具：把已配对蓝牙设备（耳机、音响）的电量钉在任务栏上，点一下就能连接或断开。

## 当前状态

方案已定，进入 M0 技术验证。代码尚未开始。

## 形态

```
任务栏条（最多 4 个设备槽，默认停靠在应用图标区左侧）
   └─ 点击 → 弹出面板：设备列表、电量、连接 / 断开
托盘图标
   └─ 兜底入口 + 右键菜单
设置窗口
   └─ 已配对设备勾选、拖拽排序、低电量提醒、开机自启
```

## 技术选型

| 项 | 选择 | 原因 |
|---|---|---|
| 运行时 | .NET 10 (LTS) | 现代 C#，长期支持 |
| UI | WinForms | 任务栏嵌入需要普通 HWND + 自绘，WinUI 3 做不到 |
| 系统 | Windows 11 x64 | 首版只做 Win11 |
| 分发 | 绿色版自包含单文件 | 零依赖，双击即用 |
| 2.4G | 罗技 HID++（只读） | 只取电量和连接状态 |

## 关键实现路线

- **电量**：`DEVPKEY_Bluetooth_Battery`（`{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`），即 Windows 设置页显示的值；仅对已连接设备有效，未连接时节点上的陈旧值必须用 `IsConnected` 过滤掉。
- **连接 / 断开**：WinRT 没有公开的 Connect/Disconnect，走 `BluetoothSetServiceState`（`bthprops.cpl`），对 A2DP `110B`、AVRCP `110E`、HFP `111E` 开关服务；连接前需先关闭该设备全部服务，否则重复 Enable 不会触发连接。
- **任务栏嵌入**：`SetParent(Shell_TrayWnd)` + `WS_CHILD`，坐标用 `GetWindowRect` 手算，监听 `TaskbarCreated` 处理 explorer 重启。

## 参考与许可

- [BrimDeck](https://github.com/MoFeng2223/BrimDeck)（Apache-2.0）：设备电量读取与罗技 HID++ 实现
- [LiteMonitor](https://github.com/Diorser/LiteMonitor)：任务栏嵌入的工程做法（无许可证，仅参考思路）

本项目采用 Apache-2.0。
