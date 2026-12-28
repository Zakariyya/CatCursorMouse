# CatCursorMouse v1.10.5 · Technical guide

> **Nonprofit project · For personal study and research only**
>
> **[Try the original Cat cursor on its official site](https://cat-cursor-xi.vercel.app/#play)　|　[Follow the creator @bitan_builds on X / Twitter](https://x.com/bitan_builds)**
>
> This independent, unofficial Windows project takes Cat cursor as its reference and uses animation, controller logic, yarn code and sounds extracted directly from its published JavaScript. Redistribution permission has not been confirmed. Please support the creator by visiting the site and exploring the [frame-by-frame animation sheet](https://cat-cursor-xi.vercel.app/#sheet).

[English home](../README.en.md) · [中文技术文档](TECHNICAL.md) · [Update protocol in Chinese](UPDATE-v1.8.0.md)

## Single instance

Launching the same version again opens the existing panel, even across System and Standalone. Starting a newer build (v1.10.4 or later) closes the older running copy first. Opening an older build keeps the newer one running. The launch mutex serializes contenders. The singleton owner is identified by its UI thread and assembly version. WM_QUIT requests normal cleanup before ownership changes. If ownership cannot be verified, the launcher signals the panel without terminating any process.

## Desktop rendering

CatCursor.cs owns input, the tray icon and transparent windows. Cat and yarn render in separate layers. CursorGuard.cs helps restore the Windows pointer. Dashboard.cs saves preferences under `HKCU\Software\CatCursorDesktop\Preferences`. Left-click opens the dashboard and the context menu offers Exit. During a dashboard drag, position events and a timer advance Animate on the main loop's clock and frame deadline. The timer stops on release.

web/desktop.cjs connects the animation controller and skeleton. web/play.cjs handles yarn, dragging and idle activity. ShellSpots.cs checks window edges and occlusion. Large gaps, height changes and insufficient headroom can turn a jump into a walk. Full-screen and media detection restrict idle autoplay. Free roam can continue.

## Free roam and input

Roam defaults to enabled unless a saved 0 or 1 overrides it. For play=3, web/roam.cjs schedules actions. Ordinary selection gives sleep an 18% chance. The cat settles, rests for 45–120 seconds and stretches for 2.8 seconds. Direct interactions can interrupt sleep.

The system pointer stays visible. Transparent pixels pass clicks through and mouse capture keeps a drag active. Pointer search looks for five alternating strokes in 820 ms. It compares endpoints, return offsets, drift, speed and rhythm. Clicks, drags, scrolling and roughly 220 ms after input are excluded from summoning. Throws and avoidance still use these samples. Release velocity uses the last 140 ms. Collisions reverse the normal component and exponential drag applies to both axes.

## Avoidance, personality and sound

Each cycle requires 5–10 valid cat throws within 45 seconds. The counter resets and the cat stays wary for 22–42 seconds. Approach speed over 100 and 52 ms can trigger a run at 380 px/s. Each throw also adds one to a score that decays exponentially with a 14-second time constant. Divide by 5.5 and clamp to [0,1] to scale sprint odds from 14% to 86%. One roll lasts through the escape even if the pointer accelerates.

The cat turns and crouches, accelerates and advances its gait by distance. Faster strides stretch the spine and lower the head and tail. Remaining distance governs braking. It glances back before another burst or a walk. With occasional meows enabled and the cooldown clear, one draw selects a running meow (18%), a meow after stopping (12%) or silence (70%). Random meows are separated by at least eight seconds. Popup escapes skip this draw. Sound.cs and Play.cs suppress all cat audio when other sound or media playback is detected. The autoplay sound switch covers idle play in follow mode only.

Valid ball throws add one bond point and throwing the cat subtracts one. The local score is clamped to [−20,20] and affects attention range, toy seeking and sprint odds. Resetting bond clears only that score.

When free roam selects a small gesture, the spin chance rises linearly from 3.3% at −20 through 18.3% at 0 to 33.3% at +20. Spins have an 18-second cooldown after completion, turn either way and finish with a slow blink.

## Yarn

Chasing and retrieval integrate a smooth velocity curve. Short trips reduce acceleration time and peak speed. Strides track displacement. The yarn layer captures the left button in free roam. Throws use recent samples, screen coordinates and exponential deceleration before returning control to the ball simulation. Diagonal exits use the first edge crossed.

The cat pursues 58% of user throws off screen. It catches the ball with its front paws outside the edge and backs up with room for its body at corners. Each batting action has a 12% chance of trying to send the ball off screen, without immediate retrieval. Opacity is T + (1 − T) × P. T is the fraction of time remaining and P rises smoothly from 0 to 1 as distance falls from 148 to 52 model units. Only contact resets the timer. Expiry removes the ball regardless of proximity. The eyes track vertical movement before the head tilts. WebView2 scales alpha. Skia scales premultiplied color and alpha together.

## Windows and footing

Window edges refresh every 350 ms. About every 2.1 seconds the active display is scanned for long runs of brightness differences between adjacent rows with clear space above. Texture can cause false positives. Faint or moving lines may be missed. Window edges remain available if sampling fails.

A new frontmost normal window or a stationary window brought forward can produce a popup event. Dragged, maximized and full-screen windows are excluded. Torso overlap gives a 10% chance of escape along a random clear heading among 32 samples without incrementing the throw counter. Very brief popups can fall between polls.

Curiosity compares the longest visible top edge per positive window handle. Startup windows and synthetic lines are ignored as new arrivals. A new usable edge or an endpoint shift of at least a quarter of screen width or height nominates the longest candidate. Gentle, Active and Aloof accept with probabilities of 55%, 85% and 30%. Success starts a 24-second cooldown. Each frame rechecks the target and higher-priority events can interrupt.

While walking on a detected line the render message carries support height in its high bits. A local eight-row check runs about every 350 ms. Window supports match by handle and software lines by position within three pixels. Missing support pauses movement for 480 ms. Persistent loss cancels the route without a fall. Releasing a pointer bite after 240 ms without shaking still triggers the original spinFall.

## Taskbar notifications

When enabled, ShellSpots.cs samples visible taskbar colors about every 160 ms. A flash or new amber area can prompt a visit. The first visit uses a double tap. Later visits avoid consecutive repeats among five actions. Each icon has its own one-minute cooldown. New flashes take priority. The cat visits visible targets in turn and waits five minutes before revisiting a steadily lit icon. Targets are matched by screen position within 12 pixels. Flash requests expire after a minute. A solid highlight waits 800 ms to give a flash priority. The cat moves aside for the pointer. Occlusion, hidden icons or unrelated animations can cause misses or false positives.

## Jump timing

In web/stroll.cjs horizontal acceleration starts 85 ms before takeoff with rear paws planted. The flight follows gravity with separate interpolation for chest, pelvis, head and limbs. The chest tilts down after the apex. From front paw contact, brake for 68 ms with the paw projection fixed. Rear paws land after about 110 ms roughly six model units behind the front paws. Rebound leads into a step at 200 ms. Sampling can shift visible timing by about one refresh.

## Development and verification

Use x64 Windows, .NET Framework 4.8, 64-bit PowerShell 7 and Node.js 22.14.0. Exit any running instance. Run from the repository root. Standalone requires nonempty placeholder values for Source and Sdk.

```powershell
npm install --prefix web --no-save --no-package-lock @napi-rs/canvas@0.1.100
if ($LASTEXITCODE) { throw 'npm install failed' }
foreach ($id in '140','150','152','-icons153','162','-search170','172','173','175','181','190','191','192','193','194','195','196','1100','1102','1103','1105') {
    node "tools/test$id.cjs"
    if ($LASTEXITCODE) { throw "test$id failed" }
}
$work = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
pwsh -NoProfile -File tools/slim1105/build.ps1 -Work $work -Source unused -Sdk unused -Flavor Standalone
```

[Packaging notes](../tools/slim1105/README.md) list dependencies. System needs the hash-matched original app.js and WebView2 SDK or a verified v1.6.2 System engine cache. These inputs are absent from this repository. Run the EXE with `--verify-package` for offline checks without installing system hooks. Exit code 0 indicates success. Submitted frames do not measure displayed FPS. Test real notifications, playback and monitor changes separately.

## Updates and sources

Automatic checks, downloads and idle installs ignore legacy toggles. Opening the update page without a pending update or changing the Standalone preference triggers a check. The client anonymously checks GitHub at startup and every 12 hours. The release includes both executables, update.json and update.json.sig. The client verifies the manifest signature and file hashes. Private repositories may return 404.

[Controller provenance](../tools/SOURCE-v1.4.0.md) · [Yarn and audio provenance](../tools/SOURCE-v1.5.0.md) · [Historical notes](CHANGELOG.md). The import scripts extract sections of the original site's published JavaScript. Redistribution permission has not been confirmed. Use the commands above for this version.
