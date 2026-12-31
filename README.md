# Codex Meter

**简体中文** · [English](README.en.md) · [English v1.1.0](https://github.com/CatJuic/CodexMeter/releases/download/v1.1.0/CodexMeter-v1.1.0-win-x64-en.zip)

在 Windows 任务栏看 **本周还剩多少额度**，点一下就能看 **哪些置顶会话用掉了多少 Token**。也可以切换成桌面悬浮窗。

[**下载 Windows x64 版**](https://raw.githubusercontent.com/CatJuic/CodexMeter/f9d8eff374af7eda689b6dc7ed2cad723092686a/v1.2.0/CodexMeter-v1.2.0-win-x64.zip)　·　[图文教程](docs/guide.md)　·　[更新日志](CHANGELOG.md)　·　[所有版本](https://github.com/CatJuic/CodexMeter/releases)　·　[使用许可](LICENSE)

<p>
  <img src="docs/taskbar.png" width="116" alt="任务栏中显示周剩余 76% 和累计 1.65 亿">
  &nbsp;&nbsp;
  <img src="docs/compact.png" width="240" alt="收起的桌面悬浮窗，左边拖动，右边展开">
</p>

**v1.2.0 中文版**　支持彩色和磨砂玻璃两种外观，可以分别调节透明度和磨砂强度。文字与图标保持清晰，整块面板按背景亮度统一字色。 可按累计 Token 用量排序，设置周额度提醒阈值。英文版继续提供 v1.1.0。

## 第一次使用

1. 在 Windows 11 x64 上打开并登录 Codex 桌面版，置顶想跟踪的会话。
2. 下载上方的 `CodexMeter-v1.2.0-win-x64.zip`，完整解压到自己有写入权限的固定文件夹。
3. 双击 `CodexMeter.exe`。默认只在主任务栏空位显示两行用量。单击看明细，右键打开设置。任务栏太挤时，请在时钟旁的 **∧** 里找监控图标。

无需填写 API Key。本版未做代码签名，请从本仓库的[校验文件](https://raw.githubusercontent.com/CatJuic/CodexMeter/f9d8eff374af7eda689b6dc7ed2cad723092686a/v1.2.0/SHA256SUMS.txt)核对 SHA-256。下载包附中文离线教程。

## 看懂面板

![磨砂玻璃面板](docs/overview.png)

*中间是 Codex Meter。两侧是可单独下载的系统监控和子代理监测。图中均为演示数据。*

| 位置 | 显示内容 |
| --- | --- |
| 额度卡片 | 账号返回的剩余比例、重置时间和可用的短周期额度。点击打开官方用量页。 |
| 今日 | 当前置顶会话从本机当天零点起的增量。 |
| 置顶 | 当前置顶会话的完整累计值。 |
| 累计 | 当前置顶加上已记录的历史置顶。取消置顶时保留最后读数，重新置顶按会话 ID 去重。 |

本地用量约每 5 秒更新，额度约每分钟查询一次。Token 含缓存输入，按会话分别统计。同一项目的多个会话会分行显示。这个数字不能直接换算成订阅额度或费用。

## 常用设置

- 右键任务栏读数，在「任务栏位置」中选择「开始左侧」或「托盘左侧」。默认靠近托盘，选择会自动保存。
- 右键任务栏读数，打开「开机自启动」。下次登录 Windows 后仅显示任务栏读数。默认关闭。
- 关闭「任务栏常驻用量」可使用桌面悬浮窗。拖动左侧圆圈和百分比移动，悬停右侧展开，点击桌面空白处收起。
- 可选十二种彩色主题或磨砂玻璃、减少动态效果、调整收起延迟。右键系统托盘图标，选择「退出监控」可完全退出。

[查看完整教程、数据说明、更新与卸载方法 →](docs/guide.md)

## 兼容性与隐私

验证环境为 Windows 11 x64、.NET Framework 4.8 系列与 Windows 安装包版 Codex。程序以只读方式查询本机 Codex 数据库和会话日志，调用桌面版附带的 Codex 程序查询账号额度。额度查询需要联网。监控程序没有自己的遥测或上传服务器。

设置、会话 ID 和计数保存在程序目录。请勿公开上传运行后的整个文件夹。不同账号共用同一本地数据和程序目录时，历史记录可能混在一起。Codex 本地格式或 Windows 任务栏变更可能影响兼容性。

## 从源码构建

在上述 Windows 环境解压源码，在仓库根目录运行以下命令。使用系统自带的 .NET Framework x64 编译器，无需 NuGet。

```bat
build.cmd
build.cmd test
build.cmd en test
```

程序输出到 `build\CodexMeter.exe`。第二条命令还会运行独立测试，第三条命令从 `src` 编译并测试 v1.1.0 英文版，输出至 `build\en`。测试会在 `build\` 生成示例截图。测试使用虚构数据和临时快捷方式，不读取你的会话或写入实际启动目录。

- [数据读取与历史记录](src-zh/Meter.cs) · [界面与动画](src-zh/Motion.cs) · [任务栏](src-zh/TaskStrip.cs) · [托盘](src-zh/Tray.cs) · [登录启动](src-zh/LoginShortcut.cs)
- [报告问题](https://github.com/CatJuic/CodexMeter/issues)时请提供 Windows 版本、Codex 版本、显示缩放比例及复现步骤。请遮住会话名、账号信息和路径。

## 同系列工具

[系统监控](https://github.com/CatJuic/PulseMonitor) · [Codex 子代理监测](https://github.com/CatJuic/CodexAgentWatch)

## 使用许可

**源码公开，免费使用，禁止转卖或包装收费。** 个人和公司都可以免费用于工作，包括商业项目。允许按[许可协议](LICENSE)免费修改和分享。未经书面许可，禁止出售原版或修改版、捆绑收费、包装为付费服务。此许可含转售限制，不属于 OSI 定义的开源许可。

Codex Meter 是 CatJuic 发布的独立第三方工具，与 OpenAI 无隶属关系。

## 支持作者

如果这个工具帮你省了时间，欢迎[用微信赞赏作者](https://github.com/CatJuic/CodexMeter/blob/main/SUPPORT.md)，也可以点个 Star。赞赏完全自愿，所有功能都可以免费使用。
