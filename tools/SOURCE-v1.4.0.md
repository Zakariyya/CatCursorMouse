# CatCursorMouse v1.4.0 来源与复核

本机从 [网页应用脚本](https://cat-cursor-xi.vercel.app/app.js) 提取动画与控制器部分，离线运行。网页版本会变化。本次原始文件 SHA-256 为 BC3184BBF91A544BDBC100ECF6AD12DDBE94932D9F0BE573CEA7CCE19EF3510F。提取模块为 web/core-v1.4.0.js，SHA-256 为 2C2D57AB591891F6A0328D32DE7F229B0814EFBB0C155DA6FDFA8CC1CC41C836。来源为第三方网页，未确认再分发许可，保留作本地使用与备份。未包含网页音频、网页外壳或账号数据。

## 文件与执行
- 在项目目录通过 node tools/import140.cjs 原始脚本路径 可从相同版本重新生成网页核心。校验不一致时中止。web/desktop.cjs 对加载内容再次校验。
- WebEngine.cs 以标准输入输出和 JS 子进程通信，异步接收预乘 BGRA 图像。web/desktop.cjs 处理屏幕坐标转换、原版动作控制器的事件投递、两种非自然模式的定位、落爪修正与 Canvas 输出。页面使用浏览器 Canvas，桌面由 @napi-rs/canvas 0.1.100 的 Windows x64 版本实现，保留其 MIT 许可。
- 参考轨迹由 Chrome 离线运行相同源脚本的控制器生成。固定 120 Hz，缩放 1，向下匀速 120、900、2400 像素/秒，400 毫秒后停止。只有位置变化才送移动事件。tools/chrome-v1.4.0.json 每行依次代表输入速度、毫秒、猫身纵向速度、剩余距离、状态、控制器内部速度。
- 在项目根目录执行 node tools/test140.cjs。比较速度取整值及状态，检查 16 种动作、非空绘制及 288 组点击坐标。重新生成浏览器基准可使用 node tools/baseline140.cjs，需可用的 Chrome 和 Playwright。单元测试不代表物理屏幕延迟或每个像素完全一致。
