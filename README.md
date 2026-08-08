# 局域网端口转发

基于 WPF 和 `.NET Framework 4.8` 的 Windows 局域网端口转发工具。它在本机全部 IPv4 网卡监听端口，再将 TCP 或 UDP 流量双向转发到指定局域网设备。

## 构建与运行

使用 Visual Studio 或执行：

```powershell
dotnet restore .\LanPortForwarder.sln --ignore-failed-sources
dotnet publish .\LanPortForwarder\LanPortForwarder.csproj -c Release
```

发布文件位于 `LanPortForwarder\bin\Release\net48\publish`。目标设备需要安装 `.NET Framework 4.8`。

## 使用方式

1. 点击“新增规则”，填写本地监听端口和局域网目标地址、端口。
2. 选中 TCP 或 UDP。相同协议不能重复使用本地端口，TCP 与 UDP 可以使用同一端口。
3. 勾选启用后，规则会立即启动，并在应用下次手动启动时自动恢复。
4. 关闭主窗口只会隐藏到系统托盘；从托盘菜单选择“退出”才会停止所有转发。

规则保存在 `%LocalAppData%\LanPortForwarder\rules.json`。应用不会自动修改 Windows 防火墙；若局域网客户端无法访问，请手动允许对应的入站端口。

## 验证

执行以下命令运行内置验证器：

```powershell
.\LanPortForwarder.Tests\bin\Debug\net48\LanPortForwarder.Tests.exe
```

它覆盖规则校验、配置保存，以及本机 TCP/UDP 双向转发。
