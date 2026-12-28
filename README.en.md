<h1 align="center">CatCursorMouse 🐾 A cat on your Windows desktop</h1>

<p align="center">
  <strong>Nonprofit project · For personal study and research only</strong><br>
  <a href="https://x.com/bitan_builds"><strong>Creator @bitan_builds on X</strong></a> ·
  <a href="https://www.catcursor.space/"><strong>Official Cat cursor site</strong></a> ·
  <a href="https://cat-cursor-xi.vercel.app/#play">Play online</a>
</p>

<p align="center">
  <strong>🧡 Buy the original and support Bitan</strong>　<a href="https://buy.polar.sh/polar_cl_8Tc4x6YEuyjWrdbliFYnAOBD3V1zatmMcJNg80ZAyIY">Windows</a> · <a href="https://buy.polar.sh/polar_cl_uMZ3SCiCNKdRoL65U8yq0AYoYWL8Io92jzKmR0xoACQ">Mac</a> · <a href="https://buy.polar.sh/polar_cl_VE9vSWZfsE6JVRNEUPypdBsEC0xpbIwNy57f92e3qks">Linux</a>
</p>

<p align="center">
  <a href="https://cat-cursor-xi.vercel.app/#play"><img src="web/orange-play.png" width="270" alt="An orange tabby crouches over a ball of yarn"></a>
</p>

<p align="center">
  <a href="README.md">中文</a> · <strong>English</strong>　|　
  <a href="#play">Getting started</a> · <a href="docs/动画拆解-v1.0.0.md">Animation walkthrough (Chinese)</a> · <a href="docs/TECHNICAL.en.md">Technical guide</a>
</p>

> This unofficial Windows learning project is based on **Bitan’s Cat cursor**. Animation, controller logic, yarn code and sounds were extracted directly from the original site's public JavaScript. Redistribution permission has not been confirmed. If you like the cat, please support Bitan on the [official site](https://www.catcursor.space/).

## 🧶 You knocked the ball off the screen. Why are you looking at me?

There’s a ball of yarn on the desktop. The cat runs up, takes one swipe and sends it right off the screen.

Sometimes it stares at the spot where the ball disappeared. Then it looks back at you, lowers its head and starts washing its face.

**For a second, it really does look like a cat pretending nothing happened.**

Try throwing the ball off the screen yourself. If the cat decides to fetch it, watch both front paws reach out of view. Then it backs up, one step at a time, dragging the yarn back onto your desktop.

## 🐈 A few little things to watch for

**Move the pointer slowly above the cat.** The eyes follow first, then the chin lifts. Bring the pointer down to its paws and watch its head dip. If you lose the pointer, shake the mouse back and forth in place and the cat will run over to catch it.

**Leave a small gap between two windows.** The cat sometimes walks along the top edge. When it jumps across, the front paws land first. The back feet tuck in, the body rebounds and the next step follows.

**Give that glowing taskbar icon a moment.** Turn on 自由活动 → 新消息提醒. The cat may prick up its ears, run over and tap twice. Sometimes it wanders off. Sometimes it curls up for a nap right there. Each icon has its own one-minute cooldown. New flashes take priority. The cat visits visible targets in turn and waits five minutes before revisiting a steadily lit icon.

<a id="play"></a>

## 🐾 Getting started

1. On the [Windows learning project’s release page](https://github.com/Zakariyya/CatCursorMouse/releases/latest), choose one EXE under **Assets**. Choose **System** if WebView2 is installed or **Standalone** for a bundled engine. Both need x64 Windows 10 version 1809 or later and .NET Framework 4.8.
2. Run the file and left-click the cat in the system tray. In 外观与模式, choose **free roam** (自由活动) or a pointer-following style (紧贴跟随, 散步跟随 or 自然跟随). Settings are saved automatically.
3. Open 互动动作 and try **抓影子**. Both front paws lift, the cat glances down and then it pounces. Hover over the button for **five seconds** to learn what triggers it.

There are **50 previews** across everyday actions (12), pointer interactions (12), yarn games (9), desktop exploration (11) and notifications (6). You can try them without waiting for a real message or opening a window.

<details>
<summary><strong>🔕 Need a little quiet?</strong></summary>

- 声音与玩耍 → 所有猫咪音效 controls all cat sounds. Detecting media or sound from another app also silences the cat.
- 跟随模式 · 空闲后自行玩耍 lets the cat play or wander when the mouse is idle. Move the pointer and it comes back. The idle-play sound switch covers just that time.
- Occasional meows (偶尔喵叫) and notifications (新消息提醒) start disabled.
- Launching the same version again opens the existing panel, even across System and Standalone. Starting a newer build (v1.10.4 or later) closes the older running copy first. Opening an older build keeps the newer one running.
- Right-click the tray cat and choose 退出 to quit and restore the cursor.

</details>

<details>
<summary><strong>🧵 Why did the yarn brighten again? And a couple more details</strong></summary>

- Set a 120-second timeout and a distant ball will be half opaque after one minute. It brightens as the cat approaches and fades as it walks away. Only contact restarts the timer. The default is 300 seconds.
- Gentle, Active and Aloof influence curiosity. A valid ball throw adds one bond point. Tossing the cat subtracts one. The local score ranges from −20 to 20. 重置亲近度 clears only that score. A higher bond makes spontaneous purring spins more frequent in free roam.
- When a normal window pops up over the cat, it has a 10% chance of fleeing in a random direction. If a ledge disappears, it stops and picks another route.

</details>

<details>
<summary><strong>Screen processing and software updates</strong></summary>

Edge detection runs locally without saving screenshots. Notifications use visible taskbar pixels on the active screen. The app never reads chats, opens the overflow area or clicks icons. Occlusion, themes and unrelated animations can cause missed or false alerts.

The app checks GitHub releases anonymously at startup and every 12 hours. It verifies the update signature and installs when idle. Check 系统设置 → 软件更新 for status. Upgrade v1.7.x or earlier manually once.

</details>

## 🎞️ What makes the motion feel so smooth?

Start with Bitan’s [animation sheet](https://cat-cursor-xi.vercel.app/#sheet). Then preview 跨窗跳跃 on the desktop and watch just the front paws as they land. Play it again, this time following the back feet. That tiny delay between landings is a great place to start.

[Animation walkthrough in Chinese](docs/动画拆解-v1.0.0.md) · [Local motion lab](tools/motion-lab-v1.0.0.html) · [Builds and tests](docs/TECHNICAL.en.md)

Download the repository and open the lab in a browser, keeping its location relative to the web folder unchanged.

---

[Animation and controller provenance](tools/SOURCE-v1.4.0.md) · [Yarn and audio provenance](tools/SOURCE-v1.5.0.md). Original and third-party material belongs to its respective owners. This project grants no rights to redistribute or commercially exploit third-party material.
