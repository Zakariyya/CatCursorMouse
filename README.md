<h1 align="center">CatCursorMouse 🐾 在 Windows 桌面养只猫</h1>

<p align="center">
  <strong>非盈利项目 · 仅供个人学习与研究</strong><br>
  <a href="https://x.com/bitan_builds"><strong>原作者 @bitan_builds · X</strong></a>　·　
  <a href="https://www.catcursor.space/"><strong>Cat cursor 正版官网</strong></a>　·　
  <a href="https://cat-cursor-xi.vercel.app/#play">在线逗猫</a>
</p>

<p align="center">
  <strong>🧡 购买正版，支持原作者</strong>　<a href="https://buy.polar.sh/polar_cl_8Tc4x6YEuyjWrdbliFYnAOBD3V1zatmMcJNg80ZAyIY">Windows</a> · <a href="https://buy.polar.sh/polar_cl_uMZ3SCiCNKdRoL65U8yq0AYoYWL8Io92jzKmR0xoACQ">Mac</a> · <a href="https://buy.polar.sh/polar_cl_VE9vSWZfsE6JVRNEUPypdBsEC0xpbIwNy57f92e3qks">Linux</a>
</p>

<p align="center">
  <a href="https://cat-cursor-xi.vercel.app/#play"><img src="web/orange-play.png" width="270" alt="橘猫压低身子，盯着爪边的毛线球"></a>
</p>

<p align="center">
  <strong>中文</strong> · <a href="README.en.md">English</a>　｜　
  <a href="#play">上手指南</a>　·　<a href="docs/动画拆解-v1.0.0.md">动画拆解</a>　·　<a href="docs/TECHNICAL.md">技术文档</a>
</p>

> 这是参考 **Bitan 的 Cat cursor** 制作的非官方 Windows 学习项目。动画、控制器、毛球模块和音效直接提取自原站公开脚本，再分发许可尚未确认。喜欢这只猫，请优先去[原作者官网](https://www.catcursor.space/)支持正版。

## 🧶 球是它自己拍飞的，怎么还回头看我？

桌面上有颗毛线球。小猫跑过去，伸爪一拍，球直接飞出了屏幕。

有时候它会盯着球消失的地方看一会儿，再回头看看你。然后低下头，开始洗脸。

**就这几秒，特别像一只想装作什么都没发生的猫。**

想看它捡球，可以自己把球甩出屏幕。它要是愿意去捡，你会看到两只前爪先伸到屏幕外，再一步一步倒退着，把球拖回来。

## 🐈 留意一下它的小动作

**把鼠标慢慢挪到它头顶。** 眼睛先跟过去，接着下巴才抬起来。再把光标移到爪边，看看它怎么低头。要是真找不到光标，在原地快速来回晃几下，它会跑过来一口咬住。

**把两个窗口并排放，留一条缝。** 它有时会沿着窗口上边走。跳到另一个窗口时，前爪先落地，后脚再收回来，身子轻轻弹一下，接着往前走。

**微信图标亮了，先别急着点。** 打开「自由活动 → 新消息提醒」，它可能竖起耳朵，跑到任务栏上拍两下。有时拍完就走，有时干脆趴在那儿睡了。每个图标独立间隔一分钟。新闪动优先，多个图标依次互动，持续亮着的图标五分钟后才会再次提醒。

<a id="play"></a>

## 🐾 第一次见面

1. 打开 [Windows 学习版下载页](https://github.com/Zakariyya/CatCursorMouse/releases/latest)，在 **Assets** 里选一个 EXE。电脑有 WebView2 就选 **System** 轻量版，没有就选 **Standalone** 独立版。两版都需要 Windows 10 1809 或更新版本、x64 和 .NET Framework 4.8。
2. 双击运行，左键点任务栏右下角的猫脸。想让它自己逛就选**自由活动**，想让它陪着鼠标走，就在「外观与模式」里选紧贴、散步或自然跟随。设置会自动保存。
3. 打开「互动动作」，先点一下**抓影子**。看它突然抬起两只前爪，低头瞄一眼，再用力扑下去。想知道它平时什么时候会这么做，把鼠标停在按钮上 **5 秒**。

这一版有 **50 项**可点击试演。日常表演 12 项、光标互动 12 项、毛球游戏 9 项、桌面探索 11 项、消息互动 6 项。试演不用等真实消息，也不会替你点开窗口。

<details>
<summary><strong>🔕 工作时想安静一点？</strong></summary>

- 「声音与玩耍 → 所有猫咪音效」控制全部声音。检测到其他应用在播放媒体或发声时，猫咪也会安静下来。
- 「跟随模式 · 空闲后自行玩耍」让猫咪在鼠标停下后去玩球或散步，移动鼠标它就回来。对应的音效开关只管这段时间。
- 自由活动的「偶尔喵叫」默认关闭。新消息提醒也默认关闭。
- 重复启动同一版本会打开已有主界面，System 和 Standalone 也按同一版本处理。从 v1.10.4 起，启动新版会先让正在运行的旧版正常退出。再打开旧版时，已运行的新版会保留。
- 想让小猫下班，右键托盘猫脸选「退出」，系统光标会恢复。

</details>

<details>
<summary><strong>🧵 毛球怎么又变清楚了？还有哪些小细节？</strong></summary>

- 假如渐隐时间设成 120 秒，小猫离得远时，一分钟后球就只剩一半不透明度。走近会变清晰，走远又会淡下去。靠近不会续时，碰到才会。默认时长为 300 秒。
- 温和、活泼、高冷会影响小猫对周围动静的兴趣。有效抛球让亲近度加一，甩猫减一，范围为 −20 到 20。「重置亲近度」只清零本机分数。自由活动时，亲近度越高，小猫越常主动呼噜转圈。
- 普通窗口突然盖住小猫时，它有 10% 的机会朝随机方向跑开。脚下的窗沿消失，它会停下来换条路。

</details>

<details>
<summary><strong>屏幕识别与软件更新</strong></summary>

窗口和横线识别在本机处理，不保存截图。消息提醒只看活动屏上可见的任务栏像素，不读取聊天、不展开折叠区、不点击图标。遮挡、主题和无关动画都可能影响判断。

启动时及每隔 12 小时会匿名检查 GitHub 正式版，验证更新签名后在空闲时更新。可以到「系统设置 → 软件更新」查看状态。v1.7.x 及更早版本需要先手动升级一次。

</details>

## 🎞️ 想学它为什么动得这么顺？

推荐先看原作者的[逐帧动作展示](https://cat-cursor-xi.vercel.app/#sheet)。再回到桌面，试演「跨窗跳跃」，只盯着前爪落地的那一瞬间。再看一遍，这次留意后脚。两次落地之间那一点时间差，就是很好的练习起点。

[跟着拆一遍动作](docs/动画拆解-v1.0.0.md) · [本地动画练习页](tools/motion-lab-v1.0.0.html) · [构建与测试](docs/TECHNICAL.md)

下载仓库后，用浏览器打开练习页，保留它和 web 目录的相对位置。

---

[动画与控制器来源](tools/SOURCE-v1.4.0.md) · [毛球与音效来源](tools/SOURCE-v1.5.0.md)。原作与第三方内容的权利属于各自权利人。本项目不授予第三方内容的再分发或商用许可。
