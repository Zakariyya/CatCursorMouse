# v1.5.0 来源和验证

网页 https://cat-cursor-xi.vercel.app/#play 的脚本 https://cat-cursor-xi.vercel.app/app.js 与 v1.4.0 使用的脚本校验值相同，详见 SOURCE-v1.4.0.md。供本机使用及备份，第三方资源再分发许可未确认。

- 在项目根目录执行 node tools/import150.cjs 原始脚本路径，需 FFmpeg。先验证 SHA-256，再提取 CA 毛线球模块和 JV 音效表。web/yarn-core.cjs 为球体物理、投影、反弹、旋转、线尾和绘制函数。web/play.cjs 接入网页抓取和拍爪事件，屏幕边缘找球与自主追逐是桌面逻辑。node tools/hero150.cjs 生成设置页的两张预览图。
- tools/sounds150.json 记录网页 43 个声音名称。sounds 中是猫咪用到的 14 段，保留原始音效内容，解码成 24 kHz 单声道有符号 16 位小端 PCM。其他动物的声音不随猫咪播放。
- meow1–4 为大声喵叫，mew1–2 为轻声喵叫，按网页事件响度选择。pat 与 pats 对应单爪和双爪，rub 与 drop 对应伸展与放下，fall 对应眩晕倒地，roll、purr、sleep 对应滚动、转圈呼噜与睡眠。循环起点、时长、淡入淡出及睡眠 14 秒上限沿用网页参数。网页没有为步行、跑步单独设置音效。
- node tools/test140.cjs 检查原控制器轨迹、动作、交互和点击位置。node tools/test150.cjs 检查亚像素渲染、自动追球、手动拖放和音效事件。
- web/desktop.cjs 采用按事件时间批量输入、绘制线程移交像素缓冲区。WebEngine.cs 接收猫咪和可选毛线球帧，按序更新两个透明窗口。Play.cs 负责显示时序、玩耍计时与媒体避让。Sound.cs 使用进程内混音与 waveOut。Dashboard.cs 提供设置页。
