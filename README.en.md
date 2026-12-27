# CatCursorMouse 🐾 A desktop cat for Windows

> **Nonprofit project · For personal study and research only**
>
> **[Try the original Cat cursor on its official site](https://cat-cursor-xi.vercel.app/#play)　|　[Follow the creator @bitan_builds on X / Twitter](https://x.com/bitan_builds)**
>
> This independent, unofficial Windows project takes Cat cursor as its reference and uses animation, controller logic, yarn code and sounds extracted directly from its published JavaScript. Redistribution permission has not been confirmed. Please support the creator by visiting the site and exploring the [frame-by-frame animation sheet](https://cat-cursor-xi.vercel.app/#sheet).

[中文](README.md) · **English**　|　[Technical guide](docs/TECHNICAL.en.md)　|　[Animation walkthrough in Chinese](docs/动画拆解-v1.0.0.md)

Watch the cat walk along window edges and fish out a yarn ball. Lost your pointer? Shake the mouse back and forth in a small area and the cat will run over to catch it. You can also have the cat follow your pointer.

## Getting started

1. Choose one **v1.9.6** executable under Assets on [GitHub Releases](https://github.com/Zakariyya/CatCursorMouse/releases/latest). Both require Windows 10 version 1809 or later, x64 and .NET Framework 4.8.
   - **System** uses your installed Microsoft Edge WebView2 Runtime.
   - **Standalone** bundles the rendering engine for machines without WebView2.
2. Run the file and left-click the cat in the system tray. Free roam (自由活动) starts enabled on first use and keeps the pointer visible. Turn it off for pointer following. Settings are saved locally.
3. In Interactive actions (互动动作), hover for about five seconds to see the trigger. Pale yellow buttons allow previews. White ones explain the conditions. Right-click the tray icon to quit and restore the cursor.

## Explore 50 actions and scenarios

| Category | What to try |
| --- | --- |
| Everyday · 12 | Preview the shadow pounce. Watch the front paws lift, the head dip and the paws strike. The cat can also nap and stretch on waking. |
| Pointer · 12 | Shake in place for roughly half a second. Clicking, dragging and scrolling briefly suppress the gesture. Approach after repeatedly tossing the cat and it may run, glance back and slow to a walk. |
| Yarn · 9 | Throw the ball off screen and the cat may retrieve it. The cat can also bat it out. With a 120-second timeout the ball is half opaque after one minute. Contact resets the timer. The default is 300 seconds. |
| Desktop · 11 | Leave a small gap between two windows for a jump. The cat tumbles when its footing disappears and flees if a normal window pops up over it. |
| Notifications · 6 | Enable 新消息提醒 in free roam. The cat can tap, nap, pounce, sniff or peek back before leaving. This feature starts off. |

Gentle, Active and Aloof affect attention range and curiosity. A valid ball throw adds one bond point and tossing the cat subtracts one. The score ranges from −20 to 20. Reset bond (重置亲近度) clears only this score.

### Sound

The master switch (动作音效) covers all modes. Automatic play sounds (自动玩耍音效) apply only to idle play in follow mode. Occasional meows (偶尔喵叫) in free roam start disabled. In **v1.9.6**, enabling them lets the cat sometimes meow while escaping the pointer or just after stopping. Detecting media playback or sound from another app silences all cat sounds without changing system volume.

### Screen processing and updates

Edge detection runs locally without saving screenshots. Notification detection samples only the visible taskbar on the active screen for flashing or a new orange background. It never opens the overflow area, reads chats or clicks icons. Occlusion, themes and unrelated animations can cause missed or false alerts.

Check 系统设置 → 软件更新 for status. The app checks GitHub anonymously at startup and every 12 hours and installs verified updates when idle. Private repositories may return 404. The installed version keeps working. Upgrade v1.7.x or earlier manually once.

## Learning resources and credits

The [technical guide](docs/TECHNICAL.en.md) covers builds, tests and jump timing. After downloading the source, open the [motion lab](tools/motion-lab-v1.0.0.html) in a browser with its location relative to the web folder unchanged.

[Animation and controller provenance](tools/SOURCE-v1.4.0.md) · [Yarn and sound provenance](tools/SOURCE-v1.5.0.md). Original and third-party material belongs to its respective owners. Permission to redistribute material from the original site has not been confirmed. This project grants no rights to redistribute or commercially exploit third-party material. Please support the original creator.
