# CatCursorMouse v1.10.0 单文件构建

在原目录的 versions 中保留两份 x64 Windows EXE。两份包都依赖系统 .NET Framework 4.8 和 Windows 10 1809 以上的系统 API，运行时不下载素材。

- System 版使用本机 Microsoft Edge WebView2 Runtime 的 Canvas 和音频解码，通过三块共享内存传输预乘 BGRA 像素。适用于已安装当前 WebView2 Runtime 的 Windows。本次测试使用 159.0.4402.78。WebView2 会建立本地用户数据目录。若运行环境缺失或过旧，网页引擎无法工作。
- Standalone 版内置 Node.js 22.14.0、Skia 和 ICU，沿用 v1.5.4 正常运行的渲染路径。无需另装 Node.js 或 WebView2。
- 两份构建共享原有偏好和单实例锁。测试其他版本时先从托盘退出旧版。首次运行时会将资源释放到当前用户 LocalAppData 下的 CatCursorDesktop/Runtime 版本目录。单文件大小不含运行时缓存。
- 原 24.2 MiB 的预渲染备份帧不参与正常网页绘制。兼容模式改为读取压缩曲线，用本地骨架绘制，包括翻滚和喵叫。此路径不能保证逐像素一致。网页引擎故障时毛线球和相关音效受限。保留了原项目资源以便还原。
- 对指定 EXE 传入 --verify-package 启动离线自检，退出码 0 为通过。检查加载兼容曲线、走路、点击事件、滚动、球体窗口、跨窗跳跃、横线识别、鼠标穿透切换、追咬、眩晕、拖甩、窗口移动期间持续绘制和 14 段音效加载，不安装系统钩子。测试时只测程序提交帧率，屏幕合成结果受显示器和系统负载影响。
- 原网页脚本的第三方素材再分发许可未确认。构建仅供本机使用和测试。

## 复现构建

使用 64 位 PowerShell 7，项目原有 web/node_modules 和 Node.js 22.14.0。将 Microsoft.Web.WebView2 1.0.2903.40 官方 NuGet 包解压至独立 SDK 目录。包 SHA-256 为 EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74。System 版使用原先保存的同一份 app.js 导入猫咪音效，校验值见 tools/SOURCE-v1.4.0.md。本机也可以将 Source 指向校验通过的 v1.6.2 System 缓存 engine.html，并将 Sdk 指向其所在目录，复用音效和 WebView2 依赖。构建前请为 Work 指定全新的临时目录。以下命令在项目根目录执行，结果位于 Work 下对应的 System 或 Standalone 子目录，不会覆盖版本库和正式入口。

    ./tools/slim1100/build.ps1 -Work $scratch -Source $originalAppJs -Sdk $unpackedSdk -Flavor System
    ./tools/slim1100/build.ps1 -Work $scratch -Source $originalAppJs -Sdk $unpackedSdk -Flavor Standalone


## v1.10.0 更新签名

沿用 v1.8.0 的签名密钥和脚本。将两款自检通过的 EXE 放入 versions 后执行以下命令。

    pwsh -File tools/slim180/sign.ps1 -Version v1.10.0
    pwsh -File tools/slim180/verify-release.ps1 -Version v1.10.0
