# CatCursorMouse v1.6.2 · 技术说明

## 桌面绘制

CatCursor.cs 处理输入、系统托盘和透明窗口，Dashboard.cs 提供设置页。偏好写入当前用户注册表 HKCU\Software\CatCursorDesktop\Preferences。Windows 原生光标恢复由 CursorGuard.cs 协助处理。桌面猫咪和毛球分层绘制。

web/desktop.cjs 接入动画控制器与骨架，web/play.cjs 处理找球、拖拽及自动活动滤波。ShellSpots.cs 根据窗口边界和遮挡判断可用上沿。自动活动受全屏及媒体检测约束，窗口高度差过大、间距过大或头顶空间不足时可改为散步。

## 跳跃时序

web/stroll.cjs 在离地前 85 毫秒开始水平加速，后爪固定在起跳位置。空中采用重力轨迹，胸部、骨盆、头部与四肢分别插值。越过最高点后前身下倾。以前爪触地为零点，前 68 毫秒减速并固定前爪投影，约 110 毫秒后爪落在前爪后方约 6 个模型单位处，随后回弹，200 毫秒后过渡到迈步。实际呈现时间有一个刷新周期左右的采样误差。

## 开发和验证

在 Windows x64 安装 Node.js 22.14.0 和 .NET Framework 4.8，在项目根目录执行以下命令。开发前先退出正在运行的同名程序。build.bat 会覆盖根目录的 CatCursor.exe。

```powershell
npm install --prefix web --no-save --no-package-lock @napi-rs/canvas@0.1.100
node tools/test150.cjs
node tools/test152.cjs
node tools/test153.cjs
node tools/test-icons153.cjs
node tools/test162.cjs
.\build.bat
```

[单文件构建](../tools/slim162/README.md) 包含运行库、源脚本校验和自检方式。System 需要匹配哈希的原版 app.js，未随仓库提供。Standalone 直接使用项目中的音频和本机 Node 运行库，构建时仍需给脚本的 Source 与 Sdk 参数传入非空占位路径。提交帧率不代表屏幕实际显示帧率。

## 来源与记录

- [原站](https://cat-cursor-xi.vercel.app/#play) · [原作者账号](https://x.com/bitan_builds)
- [动画与控制器来源](../tools/SOURCE-v1.4.0.md) · [毛球与声音来源](../tools/SOURCE-v1.5.0.md)
- [以往版本记录](CHANGELOG.md) 中的测试和打包命令对应当时版本，当前请使用上面的命令。

