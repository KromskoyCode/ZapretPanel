# ZapretPanel

[Русский](README.md) | **English**

[![Release v2.1.0-beta.17](https://img.shields.io/badge/release-v2.1.0--beta.17-orange)](https://github.com/KromskoyCode/ZapretPanel/releases/tag/v2.1.0-beta.17)
[![Downloads](https://badgen.net/github/assets-dl/KromskoyCode/ZapretPanel/total)](https://github.com/KromskoyCode/ZapretPanel/releases)
[![Stars](https://badgen.net/github/stars/KromskoyCode/ZapretPanel)](https://github.com/KromskoyCode/ZapretPanel/stargazers)
[![CI](https://github.com/KromskoyCode/ZapretPanel/actions/workflows/ci.yml/badge.svg)](https://github.com/KromskoyCode/ZapretPanel/actions/workflows/ci.yml)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-0078D6)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)

**Find a Zapret profile for Discord and YouTube.** Check four services in one click and switch between Zapret and Happ from the same window.

**[Download ZapretPanel 2.1 Beta 17 for Windows x64](https://github.com/KromskoyCode/ZapretPanel/releases/download/v2.1.0-beta.17/ZapretPanel-v2.1.0-beta.17-Windows-x64.zip)** · [Verify SHA-256](https://github.com/KromskoyCode/ZapretPanel/releases/download/v2.1.0-beta.17/SHA256SUMS.txt)

Windows 10 and 11 x64 · .NET Framework 4.8 · Unsigned beta build

SHA-256 · `f34529f1fe1516bb015f12c10a7cd4fd9691c5db839ea984095cce4dad71b462`

[![17-second tour of profile selection, service checks, Smart Link and speed testing](docs/screenshots/tour.en.gif)](#screenshots)

*Beta 10 · 17 seconds · Sample data · Russian interface*

**Contents:** [Getting started](#getting-started) · [Why ZapretPanel](#why-zapretpanel) · [What's new](#whats-new) · [Screenshots](#screenshots) · [FAQ](#faq) · [Contributing](#contributing) · [Credits](#credits)

## Getting started

1. Extract the whole ZIP into a new folder and run **ZapretPanel.exe**.
2. Choose **Auto** on the dashboard and click **Zapret**. If you already know the right profile, choose **Manual** instead.
3. Click **Check** to see which services respond.

Auto selection is available when Happ is off. Checks are sent directly, without the system proxy.

> [!IMPORTANT]
> The build is not digitally signed, so Windows SmartScreen may show a warning. Download the archive only from the [Releases](https://github.com/KromskoyCode/ZapretPanel/releases) page and verify its SHA-256 against `SHA256SUMS.txt`.

## Why ZapretPanel

| Usual workflow | With ZapretPanel |
| --- | --- |
| Trying BAT profiles one by one | **Auto selection** checks up to five profiles and, with SmartMix and AutoGen enabled, up to three pairs |
| It is unclear whether the current profile works | **Check** shows whether Discord, YouTube, ChatGPT and Telegram are reachable |
| Zapret and Happ are switched separately | Both modes and switching between them live in one window and in the tray |
| Test results get lost | 48-hour comparison history, favourites, custom profile names and ranking |

## What's new

**Beta 17 · Game Filter and startup repair**

Choose UDP, TCP or both in **Настройки → Ядро**. The filter is off by default. When enabled, the dashboard shows the selected protocols next to the engine name. After moving the panel, open **Настройки → Автозапуск** to repair the Windows startup entry.

**Beta 16 · SmartMix and AutoGen**

If Discord and YouTube work on different profiles, SmartMix can use one profile as a base and take the YouTube rule from the other. AutoGen tries other compatible pairs even without previous results. Your original profiles stay unchanged.

- The last successful pair on this network with the same YouTube WS setting gets the first try. Each run checks up to five profiles and three pairs, including that first attempt.
- The home screen and success notification show which profile each service uses. Open **История пар** on the home screen to see [48 hours of results](docs/screenshots/pairs-beta16.png) and the next pair to try. The screenshot uses sample data. HTTPS checks do not test voice calls or video playback.

This feature is off by default. Stop Zapret, select **Настроить** on the home screen, choose **zapret2**, enable **SmartMix and AutoGen** and click **Применить**. Return home, select **Автоподбор** and start Zapret.

**Beta 15 · Speed test.** The panel warms up four HTTPS connections and measures their combined throughput. Block sizes adapt to the connection speed. The speed test screen explains why results are approximate.

**Beta 13 · Game mode.** Under **Игры → Игровой режим**, choose a profile or automatic selection. Click **Играть** to prepare the connection and launch your game. Automatic profile switching, background checks and notifications pause for 1, 2 or 4 hours. Zapret keeps running when the timer ends.

Right-click the tray icon to check Discord and YouTube, compare profiles or end game mode. Open **···** to control Zapret and Happ.

[Release notes](https://github.com/KromskoyCode/ZapretPanel/releases/tag/v2.1.0-beta.17) · [Search animation](docs/screenshots/game-search.gif) · [Game library guide in Russian](docs/guide.md#игры)

**Network status and speed test.** Open **Состояние сети → Обзор** and click **Проверить скорость** to measure download, upload and latency. If HOSTKEY (Moscow) is unavailable, the panel retries with Cloudflare. Each contacted server sees your IP address. Results are estimates. Network congestion, VPN settings and the route to the server can cause results to differ between services. The panel transfers up to 192 MiB of test data, or up to 256 MiB with a retry. The last 10 results stay on your computer. [How the test works (Russian)](docs/guide.md#проверка-скорости).

The **Подробно** tab shows latency and traffic charts. The manual and automatic profile buttons now follow your accent colour in both themes.

**Smart Link** can suggest a different profile or switch automatically if Discord or YouTube stops responding. A single failed check will not interrupt your session.

Choose **Автоподбор** (automatic selection), start **Zapret**, then open **Умная связь** (Smart Link). This feature is off by default. Switching temporarily interrupts Zapret. [How recovery works (Russian)](docs/guide.md#умная-связь).

<img src="docs/screenshots/smart-link.png" width="378" alt="Smart Link recovery modes">

In Beta 7–12, run the panel without administrator privileges. Under **Настройки → Обновления**, enable automatic installation and beta releases, click **Проверить**, then restart the panel after installation. For older versions, download the full ZIP.

## Screenshots

Open a screenshot at full size to see the details. All readings are examples.

| Game library | Card editor |
| --- | --- |
| ![Game library](docs/screenshots/game.png) | ![Card editor](docs/screenshots/game-editor.png) |

| Service checks | Light theme |
| --- | --- |
| ![Service checks](docs/screenshots/preview.png) | ![Light theme](docs/screenshots/light.png) |

| Network overview and speed test | Latency and traffic |
| --- | --- |
| ![Speed test](docs/screenshots/speed.png) | ![Latency and traffic](docs/screenshots/monitor.png) |

| Automatic startup | Appearance |
| --- | --- |
| ![Automatic startup](docs/screenshots/startup.png) | ![Appearance](docs/screenshots/preferences.png) |

More screens: [Profile history](docs/screenshots/profiles.png) · [AI DNS](docs/screenshots/ai.png) · [Diagnostics](docs/screenshots/health.png) · [Profile comparison](docs/screenshots/ranking.png) · [Auto selection](docs/screenshots/auto.png)

[Download the offline demo from Beta 5](https://github.com/KromskoyCode/ZapretPanel/releases/download/v2.1.0-beta.5/ZapretPanel-v2.1.0-beta.5-demo.html). Open the HTML file in a browser to try profile search and theme switching without changing system settings.

## FAQ

<details>
<summary>Windows SmartScreen or antivirus warns about the file. Is that expected?</summary>

The build is not signed with a digital certificate, so SmartScreen warns about an unknown publisher. Download the ZIP only from the [Releases](https://github.com/KromskoyCode/ZapretPanel/releases) page and verify its SHA-256 against `SHA256SUMS.txt`. If you do not trust the prebuilt archive, build the panel from source using the [guide](docs/guide.md) (in Russian).
</details>

<details>
<summary>Do I need Happ?</summary>

No. You can choose a profile and click the Zapret card. Happ is supported as an additional mode if you use it.
</details>

<details>
<summary>Why is there no digital signature?</summary>

This is a beta build assembled locally. Auto-update verifies the archive SHA-256 against GitHub, the EXE version and the component list, but it does not replace checking the download source and checksum yourself.
</details>

<details>
<summary>Why do websites load even when the panel reports packet loss?</summary>

The rating uses the last ten pings to 1.1.1.1. Some networks block ping replies even when websites work. Select **Проверить** (Check) to test the services directly.
</details>

<details>
<summary>Where are the sources and how do I build the panel?</summary>

Sources are in `ZapretPanel-src`. Build and test commands are described in the [guide](docs/guide.md) (in Russian), and pull request expectations are in [CONTRIBUTING.md](CONTRIBUTING.md).
</details>

## Contributing

Ideas, bug reports and pull requests are welcome.

- [CONTRIBUTING.md](CONTRIBUTING.md) — how to build the project and what to check before submitting changes (in Russian).
- [ROADMAP.md](ROADMAP.md) — upcoming plans and ideas (in Russian).
- [SECURITY.md](SECURITY.md) — how to report a vulnerability privately (in Russian).
- [docs/guide.md](docs/guide.md) — how to choose a profile and configure the panel (in Russian).
- [CHANGELOG.md](CHANGELOG.md) — all changes (in Russian).

## Credits

Thanks to the authors of the projects ZapretPanel is based on.

- [Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) and [1.10.4](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/1.10.4) — base package, profiles and lists.
- bol-van — [zapret2](https://github.com/bol-van/zapret2) and [zapret](https://github.com/bol-van/zapret) cores.
- [Flowseal/TgWsProxy](https://github.com/Flowseal/tg-ws-proxy/releases/tag/v1.12.0) — Telegram proxy.
- [slow-ball/zapret-macos](https://github.com/slow-ball/zapret-macos) — the idea of choosing DNS for AI services.
