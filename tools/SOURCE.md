# CatCursorMouse v1.3.0 动作来源

参考页面 [Cat cursor / Sprite sheet](https://cat-cursor-xi.vercel.app/#sheet) 的 [app.js](https://cat-cursor-xi.vercel.app/app.js)。此次读取的脚本 SHA-256 为 3305BF0F2995F1D3FEE572DC7F1DFE07731255032FF63A42FE1A642073837DCF。
素材包 sprites/motion-v1.bin SHA-256 为 DE4386A760385FDE59B90885650E0F573F456AEF42C238598BFD44229CF301FD。

## 生成内容
- extract.cjs 从脚本中加载 CatPose、CatRig、CatClips。浏览器画布离线渲染，不使用屏幕截图。源脚本未随包分发。
- 走、跑、待机、左爪、右爪、双爪、坐、趴下、睡觉、醒来、伸展、加载，分别用 CatClips.clips 的 pose 和 CatRig.solve 采样 121 个时间点，每点 69 个数。C# 运行时插值，额外计算步态、转向、姿势过渡与脚尖约束。眩晕与呼噜转圈保留本地动作。
- 两种毛色各有 48 个滚动朝向，每方向 48 帧正翻和 12 帧自定义过渡。过渡用网页的姿势插值函数从站姿插入收身姿势。喵叫有 32 个朝向，每方向 42 帧。合计 8448 帧，由网页 CatRig.draw 在透明画布上按角度生成。采样密度高于页面的展示帧数。
- pack.cjs 将骨骼数据按 float32 小端保存，再逐帧写入压缩长度与 deflate 压缩的预乘 BGRA 像素。MotionBank.cs 读取。运行时无需 Chrome、Node 或网络。

## 本地复现
在新建的空工作目录中，使用 Node.js、playwright、sharp 和本机 Chrome。将原始脚本按字节保存为 current.js，然后依次运行 node 指向 tools/extract.cjs 和 tools/pack.cjs。脚本读取当前工作目录，在其中写入 motions.json、atlas 和 motion-v1.bin。依赖可通过 NODE_PATH 指定。上游脚本变化会触发摘要校验，请先核对新版本的数据结构。新包替换前先核对边缘检查和帧数。未核实网页素材的再分发许可。
