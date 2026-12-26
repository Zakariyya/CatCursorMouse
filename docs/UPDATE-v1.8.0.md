# 桌面猫咪 v1.8.0 发布说明

> 本文记录 v1.8.0 的发布流程。v1.8.2 起自动检查、下载和空闲安装固定开启，界面移除了三个开关及「检查更新」「稍后更新」按钮。签名工具继续沿用，发版时指定对应的版本号。

## 如何启用

客户端从 [Zakariyya/CatCursorMouse 的最新正式发行版](https://github.com/Zakariyya/CatCursorMouse/releases/latest) 检查更新，不携带凭证。私有期间，匿名检查返回 404，后台静默跳过。公开仓库会公开源代码及提交历史，请先确认历史内容适合公开，且相关素材允许分发。无需为此次本地构建调整仓库权限。

仅公开仓库还不够。要让 v1.8.0 收到更新，需在相同仓库发布版本号更高的正式 Release，例如 v1.8.1。选择设为最新正式版，标签使用 v主版本.次版本.修订号，正文会显示在客户端。先保存草稿，上传以下四个单独的附件，再正式发布。

- CatCursor-v1.8.1-System.exe
- CatCursor-v1.8.1-Standalone.exe
- update.json
- update.json.sig

文件名区分大小写。不要重新格式化清单、改名或发布同版本不同内容。只推送源码、打标签或上传 ZIP 不会触发更新。若更改仓库名称、签名密钥或更新协议，先用原地址和原密钥发布兼容过渡版。

## 签名

v1.8.0 已生成密钥。公钥在 tools/slim180/UpdateKey.cs，后续版本需原样沿用。私钥由 Windows DPAPI 以当前用户范围加密，保存在 %LOCALAPPDATA%\CatCursorSigning\release-v1.dpapi。不要提交、上传或公开私钥文件。重装系统、更换账号、丢失用户配置可能导致无法解密，单独复制该文件不能保证恢复。应在迁移前妥善备份并验证原签名环境。init-key.ps1 仅用于首次初始化，不要在发版时重建。此签名用于客户端验真，不是 Windows Authenticode 代码签名。

按[构建说明](../tools/slim180/README.md)构建并自检两个版本，确保版本号与程序集、文件名一致，放到 versions。下面以现有 v1.8.0 为例，后续请替换为实际新版本号。使用 PowerShell 7，在项目根目录执行。

```powershell
pwsh -NoProfile -File tools/slim180/test-update.ps1
pwsh -NoProfile -File tools/slim180/sign.ps1 -Version v1.8.0
pwsh -NoProfile -File tools/slim180/verify-release.ps1 -Version v1.8.0
```

签名脚本输出 versions/CatCursor-v1.8.0-Release，保留已有目录，不重复覆盖。已经签好的版本只需运行验证命令。验证脚本从两个客户端读取内置公钥，分别验证清单、哈希、大小、版本号和仓库地址。脚本不会发布到 GitHub。

## 运行和回退

- 后台检查总超时 8 秒，下载上限 5 分钟。仅允许 GitHub 指定 HTTPS 主机。按三段数字比较版本。
- 客户端用 RSA-3072 / SHA-256 验证清单，检查 EXE 长度、SHA-256 和程序集版本，再在同一目录将临时文件改为正式文件名。目录不可写时可手动选择本地文件夹。同名文件不覆盖。
- 安装前恢复光标并释放单实例锁，旧进程在后台等待新版。35 秒内新版须报告动画引擎成功绘制至少 5 帧，并继续运行 700 毫秒。启动失败时重开旧版，标记此次失败的版本，避免循环。这个检测不涵盖后续使用过程中发生的崩溃。
- 更新成功后，如已开启开机启动，启动路径会切换到新版。旧 EXE 保留，具备更新功能的旧版再次启动时会先验证并转交给本机已成功安装的更新版本。需要明确启动旧版时，可带 --rollback 参数跳过转交，并在界面关闭自动安装。
- 更新偏好和签名记录在 HKCU\Software\CatCursorDesktop\Updates。原有猫咪配置继续保存在 Preferences。稍后更新会暂缓本次运行的自动安装。
- 自检使用隔离目录、临时密钥和模拟响应，不需要修改真实启动项或发布测试 Release。首次公开发版时，还应在测试机上验证实际 GitHub 下载及启动交接。
