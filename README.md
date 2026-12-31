# AudioBridge

**English** · [日本語](README.ja.md)

[![Release](https://img.shields.io/github/v/release/sato-mas/audio-bridge)](https://github.com/sato-mas/audio-bridge/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/sato-mas/audio-bridge/total)](https://github.com/sato-mas/audio-bridge/releases)
[![Build](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
[![License: MIT](https://img.shields.io/badge/License-MIT-27864B)](LICENSE)

Listen to up to three Windows 11 PCs over your LAN alongside the receiving PC’s own audio. All four PCs can share one headset or pair of speakers. Playback continues on each sender.

**[Download the latest release](https://github.com/sato-mas/audio-bridge/releases/latest)**

Choose `AudioBridge-x64.zip` for Intel or AMD PCs and `AudioBridge-arm64.zip` for Windows on Arm. Each ZIP contains only `AudioBridge.exe`.

[What's new in v1.9.0](docs/releases/v1.9.0.md) · [Quick start](#quick-start)

## Two PCs, one headset

![PC A sends audio over the LAN to PC B. Headphones connected to PC B play both PCs.](docs/images/dual-pc.png)

On a Dell monitor with Picture-by-Picture (PBP), you can see both PCs side by side. Picture-in-Picture (PIP) puts one in a smaller window. [Mouse Without Borders](https://learn.microsoft.com/en-us/windows/powertoys/mouse-without-borders) lets you share a keyboard and mouse.

To share audio, plug your headphones into **PC B**, set it to **Receiver**, and run **Sender** on **PC A**. Both PCs play through the headphones even as you move the pointer between desktops.

AudioBridge also works with separate monitors and keyboards.

- **Gaming and voice chat.** Send game audio to the PC running Discord. Keep your headset mic on the chat PC. AudioBridge only forwards playback.
- **Long-running tasks.** Hear a build or video export finish on a second PC while working on your main PC.
- **Shared speakers.** Play a laptop's audio through the USB DAC or speakers connected to a desktop without swapping cables.

## Screenshots

| Sender · Light | Receiver · Dark |
|:---:|:---:|
| ![Sender with destination 192.168.1.20 and a masked security key](docs/images/sender-light.png) | ![Receiver listening on UDP ports 5000, 5001 and 5002 with Auto enabled and the security key masked](docs/images/receiver-dark.png) |

The sender (left) uses the receiver’s **Local IP** (`192.168.1.20`, right) as its **Destination** and sends to port `5000` on row ①. Both modes follow your Windows color settings.

## Features

- Use a shared Security Key to find receivers on your LAN and choose their IP addresses and listening ports.
- Both the x64 and ARM64 builds support sending and receiving in a single executable. No virtual audio driver is required.
- AudioBridge uses WASAPI (Windows Audio Session API) loopback capture to stream uncompressed 48 kHz, 16-bit stereo audio.
- AudioBridge adjusts buffering and clock drift independently for each receiver port. Control each stream’s volume in Windows Volume Mixer.
- System tray controls, optional startup at sign-in, and a PowerShell CLI.

## Quick start

Set up the **Receiver** on the PC connected to your headphones or speakers first. Then set up the **Sender** on the PC whose audio you want to share. Connect both PCs to the same trusted LAN and extract `AudioBridge.exe` from the [latest ZIP](https://github.com/sato-mas/audio-bridge/releases/latest) for each PC’s architecture.

### 1. Set up the receiver on the listening PC

1. Open `AudioBridge.exe`. On first launch, **Mode** defaults to **Receiver**.
2. Click the circular arrow (Generate) at the right of **Security Key**. Use the adjacent copy icon to copy the key and transfer it privately to the sending PC. Check your clipboard history and sync settings.
3. Leave **Port** at `5000` and **Buffer (ms)** on **Auto**. Under **Device**, choose your headphones or speakers. Leave **Default Device** selected to follow the Windows default output.
4. Select **OK**. The receiver stays in the system tray and listens for audio. If Windows asks for network access, allow it only on your trusted private network.

### 2. Set up the sender on the source PC

1. Open `AudioBridge.exe` and paste the receiver’s key into **Security Key**. Generating a new key on this PC would give the two PCs different keys.
2. Switch **Mode** to **Sender** to search automatically for receivers with the same key. Open the **Destination** list, select the receiver’s IP address and choose port `5000` under **Port**. If several PCs appear, match the address to **Local IP** on the receiver.
3. Under **Device**, choose the playback device your apps are using and select **OK**. Calls and notifications played through this device are shared too.
4. Play audio on the sender and check that you can hear it through the receiver’s headphones or speakers. Playback continues on the sender.

### If the receiver does not appear

- **Search again.** Check that the receiver is running and both keys match. Discovery uses networks marked **Private** on the sender. If you changed the key or port after switching to Sender, click the magnifying glass beside **Destination**.
- **Connect manually.** Open **Settings...** on the receiver. Under **Local IP**, find the IPv4 address of the adapter on the shared LAN. Enter that address in **Destination** on the sender, enter the receiver’s **Port** and select **OK**.
- **If a manual connection also fails**, check that Windows Firewall on the receiver allows the current `AudioBridge.exe` to receive UDP from the sender’s IP address on the selected port. The script in the [firewall guide](docs/firewall.md#english) is optional. Discovery needs no extra port.

### Add more senders

![Three senders use UDP ports 5000, 5001 and 5002. PC 4 adjusts each stream independently in Windows Volume Mixer and plays all four PCs through one headset.](docs/images/multi-pc.png)

On the receiver, select **+** on row ① to add a port, then select **Apply**. Give each sender the same **Destination** and **Security Key** but a different **Port**.

| Sender | Destination | Port | Receiver’s Volume Mixer |
| --- | --- | --- | --- |
| PC 1 | `192.168.1.20` | `5000` | AudioBridge 1 (UDP 5000) |
| PC 2 | `192.168.1.20` | `5001` | AudioBridge 2 (UDP 5001) |
| PC 3 | `192.168.1.20` | `5002` | AudioBridge 3 (UDP 5002) |

All ports share one output device and buffer setting. With **Auto** enabled, each port adapts its buffer target to its own connection.

When adding a sender or port, check that the receiver’s [firewall rule](docs/firewall.md#english) covers the new sender IP and UDP port. Avoid sending and receiving on the same device on one PC to prevent feedback.

### Updating an existing installation

Choose **Exit** from the tray on each PC and replace `AudioBridge.exe` in its current folder. Your saved settings and key are preserved. If the key is missing or cannot be decrypted, Settings opens at startup. All PCs need a version that supports AES-256-GCM. For receivers that do not support discovery, enter the IP address and port manually.

## Settings

On first launch, **Receiver** is selected. Audio streaming starts when you select **Apply** or **OK**. Sender discovery can run before you save. Later launches use your saved settings. To reopen Settings, right-click the blue waveform in the system tray and select **Settings...** or launch `AudioBridge.exe` again.

| Control | What it does |
| --- | --- |
| Security Key | Paste the shared key or generate one on a single PC. See [Security Key](#security-key). |
| Mode | Choose Sender to capture playback or Receiver to play incoming audio. |
| Destination | In Sender mode, choose a receiver’s IPv4 address from the list or enter an IPv4 address or hostname. Automatic searches preserve your entries. |
| Port | Choose a UDP port from 1 to 65535. In Receiver mode, use **+** on the first row to add a port (up to three) or **−** on the last row to remove it. Match each sender to a different receiver port. |
| Device | Select a playback device or follow the Windows default with **Default Device**. |
| Buffer (ms) | Turn off Auto on the receiver to set a fixed buffer of 5–500 ms (initial manual value 20 ms). Start with 10 ms when both PCs use Ethernet. If either PC uses Wi-Fi, try 40–60 ms. Adjust for dropouts and latency. Hover over the label or field for recommendations. |
| Auto | On by default for new receivers and after a settings reset. Auto starts at 20 ms and adjusts between 10 and 80 ms. Clear Auto to restore the saved manual value. |
| Local IP | Lists IPv4 addresses by adapter. Use the copy icon beside the address you need. Reopen Settings to refresh. |
| Version number ↗ | Click the version number at the bottom of Settings to open the [latest GitHub release](https://github.com/sato-mas/audio-bridge/releases/latest) in your default browser. This leaves your settings unchanged and does not save pending edits. |
| Start with Windows | Start in the tray at sign-in for the current user. Off by default. |

**Receiver discovery.** With a valid key, opening Settings in Sender mode or switching from Receiver to Sender refreshes the choices without opening the list. Clicking the magnifying glass opens the list if receivers are found.

Search uses networks marked Private in Windows. It checks UDP ports `5000`–`5002` and the current **Port**. If the receiver uses only custom ports, enter one of them before clicking the magnifying glass. Results include ports already in use.

**Apply** saves changes and restarts the stream. **OK** also closes the window. **Cancel** discards unapplied changes. The window follows your Windows app theme and accent color, adjusting brightness for readability.

Settings are saved in `%LOCALAPPDATA%\AudioBridge\settings.json`. Startup uses the `AudioBridge` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. To disable startup, clear **Start with Windows** and select **OK**. Reapply the option after moving the EXE.

If the settings file is damaged, launch AudioBridge without arguments and choose **Reset Settings** to delete the saved settings and key. AudioBridge keeps no automatic backup. **Start with Windows** stays unchanged. Close the prompt with × or Esc to exit without changing the file. If only the key is unreadable, you can enter it again and keep your other settings.

## Sharing notification

In both tray and CLI mode, the sender shows **Audio sharing active** and the destination in the lower-right corner for five seconds on the first authenticated connection, including after sign-in. It appears again when you unlock Windows while connected, or when the sender connects after sleep, a destination or port change, or a key change. Silence and brief network interruptions do not trigger another popup.

The popup is silent and leaves keyboard focus where it is. Closing it only dismisses the notice. To stop sharing, exit the sender.

## Security Key

Generate a key on just one PC. The eye reveals the value, Copy copies it, and Generate replaces the field after confirmation if it already contains a key. Apply or OK saves the field. Cancel discards unapplied edits. Only a Base64 encoding of 32 bytes (44 characters) is accepted. Anyone who knows the key can participate. To rotate it, generate a new key and replace it on every PC.

For command-line instructions, see [Manage the Security Key](#manage-the-security-key) under PowerShell.

## System tray

AudioBridge runs in your Windows user session. Check the hidden icons if necessary. Hover over the blue waveform to see the destination or listening port. With multiple ports, `2/3 Receiving` means two of three configured ports are receiving audio. Left-click the icon to view stream statistics. Right-click it to open the menu and choose **Exit** to stop the tray instance.

Only one tray instance runs per user in each Windows session. Launching the EXE again opens **Settings** for the running instance.

| Status | Meaning |
| --- | --- |
| Waiting for receiver | The sender is waiting for an authenticated reply. |
| Authentication failed | Check that the Security Key matches on the affected sender and receiver. |
| Waiting for audio | Waiting for the first audio packet to be sent or received. |
| Sending | The local UDP socket accepted audio within the last two seconds. This does not confirm delivery. |
| Receiving | A valid audio packet arrived within the last two seconds. |
| No recent packets | No audio packets have been sent or received for at least two seconds. The source may be silent. |
| Reconnecting | AudioBridge is reopening the audio device or UDP socket. |
| Stopped | No stream is active. |

AudioBridge reopens UDP and the audio device after Windows resumes or a local IP address changes. Buffered audio is discarded. During streaming, AudioBridge retries socket and WASAPI errors every 1.5 seconds. If packets simply stop arriving, the receiver keeps listening and resumes automatically. If the receiver's IP changes, update any fixed destination IP on the sender.

## Stream statistics

Left-click the tray icon to view stream statistics. With multiple ports, each left-click advances to the next port. To go directly to a port, right-click the icon and select its status in the menu. The panel refreshes once a second. Click outside it, press Esc, or select × to close it. Only the **Copy diagnostics** icon at the bottom right copies the report. The panel closes shortly after a successful copy. Reports can include private IPv4 addresses and UDP ports. Review them before sharing.

With multiple ports, the report covers the selected port. Check **Listening port** to identify it. **GC collections** counts activity across the process, so do not add these counts across ports.

Packet totals, missing packets, socket errors, underruns, inserted silence and GC counts restart with each authenticated session, matching **Session age**. Audio data includes encrypted audio datagrams, excluding control traffic and IP/UDP headers. The sender reports local activity only. The receiver counts gaps in authenticated audio sequence numbers. **Reconnections** counts subsequent sessions since startup or the last settings change. A brief pause alone does not start a new session.

- **Max send gap** measures the longest interval between successful audio UDP sends on the sender. **Max receive gap** measures the longest interval between accepted audio packets on the receiver. Both cover the last 10 seconds and reset on a new session or a pause over 250 ms. Neither measures one-way latency. **Arrival jitter** measures variation in arrival intervals. Packet batching and local scheduling can affect all three values.
- **Control packets sent / received** count control traffic since startup or the last settings application, separately from audio packets. Received counts include control packets that failed authentication.
- On the receiver, **Last underrun** shows how long ago the last confirmed underrun began. In Auto mode, **Last buffer change** shows the time since the target last changed. **Underruns since buffer change** excludes the underrun that triggered an increase. A dash means the event has not occurred in this session.
- **Copy diagnostics** includes control packet authentication failures on both PCs and audio packet authentication failures on the receiver. With Auto enabled, the receiver also reports the minimum and maximum targets (including the initial 20 ms) and how many times the target increased or decreased. These counters reset when a new session starts.
- On both PCs, **Copy diagnostics** shows whether the capture or playback thread registered with Windows Multimedia Class Scheduler Service (**MMCSS**). If registration fails, streaming continues at normal priority. Both reports show the longest interval between audio loop starts (Max loop interval) over the last 10 seconds. The sender also reports the longest WASAPI capture interval (Max capture gap) and UDP send call after encryption (Max UDP send time). The receiver reports the longest UDP receive call after data becomes available (Max UDP receive time), excluding packet arrival wait and decryption. Capture gaps over 250 ms restart the capture window. GC collections shows process-wide counts by generation for this session. The peaks may occur at different times.
- **Configured buffer** shows the manual value or the current automatic target, such as **Auto (25 ms)**. **Queued audio** and **Queue min / max** show the mean and range of audio remaining after each playback read over the last completed one-second interval. **Clock correction** is the average over the same reads. These values do not measure end-to-end latency.
- **Underruns** counts continuous periods when playback runs short. **Inserted silence** totals silence added during these periods, including refill time. Initial buffering and silence used to replace missing packets are excluded. The receiver waits for audio packets to resume before counting a shortage. A receive gap of 250 ms or longer discards the pending shortage and its silence without clearing earlier events.

## PowerShell

Run `.\AudioBridge.exe --help | Out-Host` to see the commands, defaults and examples in English.

Run these commands from the directory containing the EXE. Replace the example address with the receiver’s IPv4 address. Use `| Out-Host` to keep PowerShell waiting for the GUI executable. Normal launch and `--tray` open no console. Check `$LASTEXITCODE` after the command finishes.

### Manage the Security Key

Settings and PowerShell share the key saved for the current Windows user. Use `key status` to check an existing setup. For a new setup, generate and copy the key on one PC, then run `key set` on each remaining PC.

```powershell
# Generate and copy on one PC
.\AudioBridge.exe key generate | Out-Host
.\AudioBridge.exe key copy | Out-Host

# Paste and save on each remaining PC
.\AudioBridge.exe key set | Out-Host

# Check the saved key status on each PC
.\AudioBridge.exe key status | Out-Host
```

Paste the key at the masked prompt. Never put the key in command-line arguments. Type `YES` when prompted to replace an existing key. Restart running streams after changing the key.

### Send, receive and quit

`receive` uses Auto when you omit `--buffer-ms`, regardless of the saved settings. This also applies to `--tray`. You can specify `--buffer-ms auto` explicitly. Use `--buffer-ms 20` for a fixed 20 ms buffer. With Auto, `--stats` reports the target as `auto=25ms`, for example.

```powershell
.\AudioBridge.exe receive --port 5000 --stats | Out-Host
```

To receive from three senders, run this command instead.

```powershell
.\AudioBridge.exe receive --port 5000,5001,5002 --stats | Out-Host
```

`send` and `receive` (including `--tray`) require a saved key. `check` uses a temporary key on localhost.

`receive --port` accepts up to three distinct, comma-separated ports. `send --port` accepts one. With multiple ports, `--stats` identifies each stream with a prefix such as `[RX 1 UDP 5000]`.

```powershell
# Receiver (fixed 20 ms)
.\AudioBridge.exe receive --port 5000 --buffer-ms 20 --stats | Out-Host

# Sender
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --stats | Out-Host

# List devices or start in the tray
.\AudioBridge.exe devices | Out-Host
.\AudioBridge.exe receive --port 5000 --tray
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --tray
```

- Use `devices` to list active playback devices. Add `--device "ID"` to pin either mode to a device. CLI arguments override saved settings for that run. Save in Settings to persist changes.
- By default, `send` and `receive` show startup information and errors. Choose `--stats` for per-second statistics or `--tray` for background operation. You cannot combine them.
- After starting AudioBridge with `--tray`, you can close the terminal. If a tray instance is already running, another command with `--tray` opens its **Settings** window and ignores the new arguments. Commands without `--tray` can still run independently.
- Saving settings after launching with `send --tray` preserves the Receiver ports and buffer settings. With `receive --tray`, it preserves the Sender destination and port.
- When prompted, press **Q** or **q** without Enter. Use **Exit** to stop one tray instance.
- `.\AudioBridge.exe quit | Out-Host` requests shutdown of **all** instances for your user in this Windows session. Unapplied changes are lost.

## Troubleshooting

**Optional AI-assisted diagnosis**

1. Save [diagnostics.md](docs/diagnostics.md) and drag the file into the message box in ChatGPT, Gemini or another assistant. Leave the file unchanged.
2. While the problem occurs, use **Copy diagnostics** on the affected sender and receiver. On the receiver, select the **Listening port** that matches the sender’s **Destination port**. Paste both reports into the same message.
3. Review the message and send it. No question or separator is required. In a new chat, you can specify your preferred language or describe the symptom in that language. If the assistant has no language preference to follow, the instructions default to English.

Reports may include private IP addresses from VPNs and virtual adapters, as well as UDP ports. If needed, replace each address consistently with a label such as PC-A. Keep the Security Key and settings file private. AudioBridge never uploads reports automatically.

| Symptom | What to check |
| --- | --- |
| Receiver missing from the list | Check that the receiver is running, the keys match, the sender uses a Private network and the clocks are within two minutes. Try the IP and port manually if broadcasts cannot reach the receiver. |
| TX peak stays at zero | Play audio on the selected sender device. |
| TX is active but RX packets stay at zero | Verify the destination, shared key, UDP port and inbound firewall rule for the active network profile. |
| Only some senders are audible | Check that each sender uses a different destination port and that the receiver’s firewall allows the affected sender’s IP and UDP port. |
| RX peak rises but nothing is audible | Check the receiver’s output device and AudioBridge in Volume Mixer. |
| Sound breaks up | Increase the receive buffer and check for network interruptions. |

`--stats` shows packet counts and peak levels. TX measures captured audio and RX measures audio passed to playback. Continuous playback produces about 200 packets per second per port.

Run `.\AudioBridge.exe check | Out-Host` to play a short tone through the default device and send captured audio over localhost. The test always shows statistics and never plays received audio back. TX and RX peaks should rise in the first second. The second is usually quiet.

`probe` opens loopback capture and silent playback on the default device for about 200 ms each. `test` checks local UDP and synthetic PCM, including one-hour clock simulations and 30-second PCM runs. Check actual sound quality with two PCs.

## Volume Mixer

On the receiver, open **Settings → System → Sound → Volume mixer**. A single port appears as **AudioBridge**. With multiple ports, look for entries such as **AudioBridge 1 (UDP 5000)**. In the taskbar volume mixer, match the numbered icons to the rows in AudioBridge Settings to adjust each sender independently.

When you remove a port and save in Receiver mode, AudioBridge restarts automatically to clear obsolete sliders from Windows Volume Mixer. Audio from the remaining ports pauses briefly. **Apply** reopens Settings after the restart. **OK** returns to the system tray. Adding a port or editing its number does not restart the app.

## Audio and transport

AudioBridge runs in the signed-in user session and does not install a Windows service. It sends uncompressed 48 kHz, 16-bit signed little-endian stereo PCM (1.536 Mbps before headers). Each 5 ms audio datagram carries a 12-byte authenticated AB2 header, 960 encrypted PCM bytes and a 16-byte GCM tag (988 bytes total). A 68-byte HMAC-SHA256 handshake exchanges fresh random values for session key derivation. The header includes a session identifier and increasing sequence number and serves as the GCM nonce. The receiver rejects duplicate or older sequence numbers within a session. The sender periodically checks for replies, including during silence.

The receiver inserts silence for short gaps, discards duplicate or late packets, drops old audio if the queue grows too large and refills the buffer if it runs dry.

### Automatic receive buffer

Auto starts each receive session at 20 ms and adjusts the target between 10 and 80 ms. AudioBridge saves the Auto setting and your manual value. The adjusted target does not carry over to the next session.

- **Increasing the target.** Two underruns within 30 seconds raise the target by 10 ms. Underruns in the next 10 seconds do not count toward another increase.
- **Lowering the target.** Every 120 seconds of uninterrupted playback without underruns or missing packets lowers the target by 5 ms. After the first increase, each reduction requires 300 seconds of stable playback for the rest of that session.
- **Pauses.** A receive gap of 250 ms or more clears the underrun history used for increases and restarts the stability timer. The target stays the same if the session continues.

The Auto value in diagnostics is a target. The startup threshold and speed correction target have minimums described below. When the target drops, the receiver gradually drains excess audio by adjusting playback speed. Changing the target alone never discards audio. The sender and wire format are unchanged.

### Automatic clock drift correction

The receiver automatically smooths queue measurements and adjusts both channels together using 16-tap windowed sinc interpolation. No sender configuration is needed. Correction is limited to ±500 ppm (±0.05%) with a fixed filter delay of eight frames (about 0.17 ms). Large interruptions, jitter or packet loss can still cause dropouts.

The startup threshold is the larger of the configured buffer and one WASAPI request (capped at 10 ms) plus 5 ms. With 10 ms requests, settings of 5 or 10 ms start at 15 ms and target 16 ms. A 20 ms setting targets 20 ms. Actual startup levels depend on packet arrival and read sizes.

In `receive --stats`, `buffer` is the queue remaining after a read. End-to-end latency also includes network and device delays. Positive `correction` means faster consumption and negative values mean slower consumption. Network jitter affects this value. Correction resets on starvation, a session change or a forced drop of excess audio.

## Privacy policy

In **Sender** mode, AudioBridge captures everything playing through the selected output device, including calls and notifications. It sends that audio to the destination you specify. If you enable **Start with Windows** in Sender mode, streaming resumes automatically at sign-in. A hostname may trigger a system DNS lookup.

**Receiver discovery** requires a valid Security Key. It runs when you open Settings in Sender mode, switch from Receiver to Sender, or click the magnifying glass. There is no periodic search. The sender broadcasts an authenticated request on private networks. A receiver that verifies the request with the same key replies with its encrypted list of listening ports. Neither the key nor the computer name is sent. Searching does not start audio sharing.

**Receiver** listens on the configured UDP ports. Audio is encrypted and authenticated. Addresses, timing and traffic volume remain visible. Use a trusted network and restrict inbound traffic to the intended senders. AudioBridge buffers audio in memory, saves no recordings and sends no analytics or crash reports to the developer.

AudioBridge saves the mode, destination, ports, buffer size, device ID and a Windows DPAPI-protected copy of the key (current user) in `%LOCALAPPDATA%\AudioBridge\settings.json` until you change or delete them. Settings lists local IPv4 addresses. Selecting a copy icon places that address on the Windows clipboard.

Update checks are manual. Your default browser contacts GitHub only when you select the version link. AudioBridge does not check for updates or download them automatically.

**Copy diagnostics** writes only to the clipboard. It includes private IPv4 addresses (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16), prefix length, UDP port, network type and profile, device selection mode, audio peak and time since the last audio packet. A receiver waiting for audio or reporting no recent packets can include all active IPv4 adapters, including VPN and virtual adapters. IP addresses outside the listed ranges are masked. Reports exclude hostnames, SSIDs, MAC addresses, device IDs, computer and user names, and the Security Key. AudioBridge never uploads reports. Redact addresses as needed before posting to a public issue or an external AI service. This masking does not apply to CLI output or screenshots.

## Uninstall

On each PC, open PowerShell in the folder containing AudioBridge.exe and run

    .\AudioBridge.exe uninstall

Choose **Yes** to close all AudioBridge instances for your user in this Windows session, disable startup and delete your saved settings. Unsaved changes are lost. AudioBridge removes the settings folder only if empty. If shutdown takes longer than 10 seconds, the startup entry and settings are preserved.

Close the completion dialog and delete AudioBridge.exe. If you no longer need the AudioBridge rules, [review and remove them](docs/firewall.md#4-remove-rules-after-uninstall).

If the command is unavailable, clear **Start with Windows**, select **OK**, choose **Exit** in the tray and delete the EXE and %LOCALAPPDATA%\AudioBridge\settings.json.

## Build and test

Build on Windows 11 with PowerShell 7 (pwsh) and .NET Framework 4.8.1. The build uses the Roslyn compiler included with PowerShell 7. Run these commands from the repository root.

```powershell
.\build.ps1
.\tests\run.ps1
```

- The build reads [VERSION](VERSION) and produces `dist/x64/AudioBridge.exe` and `dist/arm64/AudioBridge.exe`. Both release ZIPs and `SHA256SUMS.txt` (SHA-256 of each ZIP) are written to `dist/`. The local test suite extracts and tests the package for the host OS architecture.
- Close all AudioBridge instances before testing and keep them closed until the suite finishes. The tests cover local UDP, settings, tray operation and shutdown.
- Source code is in [src](src/), tests in [tests](tests/), and the embedded icon in [assets](assets/). Regenerate the icon with `tools/make-icon.ps1`. Test outputs go to `artifacts/`.

Use `.\AudioBridge.exe --version | Out-Host` to identify a build. Development builds use `v1.6.0-dev.1`, `v1.6.0-dev.2` and so on. Release candidates use `-rc.N`. Increment the suffix in `VERSION` for each new test milestone. Only stable tags publish releases.

- Optional: run `.\tests\test-resources.ps1` to repeat 400 UI operations in a separate test process. The test uses loopback and an in-memory clipboard. Measurements are saved under `artifacts/stress/`.

## GitHub Releases

[GitHub Actions](.github/workflows/release.yml) runs on pushes and pull requests to `main` and on version tag pushes. It tests the firewall script with mocks in Windows PowerShell 5.1 and PowerShell 7 without changing firewall rules. It then builds both packages and tests UDP, PCM and clock correction on x64 and ARM64 Windows runners. Run the GUI and audio device tests locally.

Update [VERSION](VERSION) in `vMAJOR.MINOR.PATCH` format and prepare bilingual notes in `docs/releases/vMAJOR.MINOR.PATCH.md` with `## What's new` and `## 日本語` sections. Commit the changes, then run the following commands.

```powershell
$tag = (Get-Content VERSION -Raw).Trim()
git tag $tag
git push origin main
git push origin $tag
```

Pushing the tag starts publication. GitHub Actions checks that the tag matches `VERSION` and publishes both tested ZIPs and `SHA256SUMS.txt` with the bilingual notes. GitHub’s source archives do not include the EXE.

## License

[MIT License](LICENSE)

Copyright (c) 2026 sato-mas

Run `.\AudioBridge.exe --license | Out-Host` to read the embedded license.
