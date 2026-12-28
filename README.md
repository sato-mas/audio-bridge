# AudioBridge

**English** · [日本語](README.ja.md)

[![Release](https://img.shields.io/github/v/release/sato-mas/audio-bridge)](https://github.com/sato-mas/audio-bridge/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/sato-mas/audio-bridge/total)](https://github.com/sato-mas/audio-bridge/releases)
[![Build](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
[![License: MIT](https://img.shields.io/badge/License-MIT-27864B)](LICENSE)

Listen to audio from one Windows 11 PC on another over your LAN. Playback continues on the sending PC.

**[Download the latest AudioBridge.exe](https://github.com/sato-mas/audio-bridge/releases/latest/download/AudioBridge.exe)**

[What's new in v1.4.0](docs/releases/v1.4.0.md) · [Quick start](#quick-start)

## Two PCs, one headset

![PC A sends audio over the LAN to PC B. Headphones connected to PC B play both PCs.](docs/images/dual-pc.png)

On a Dell monitor with Picture-by-Picture (PBP), you can see both PCs side by side. Picture-in-Picture (PIP) puts one in a smaller window. [Mouse Without Borders](https://learn.microsoft.com/en-us/windows/powertoys/mouse-without-borders) lets you share a keyboard and mouse. To share audio, plug your headphones into **PC B**, set it to **Receiver**, and run **Sender** on **PC A**. Both PCs play through the headphones even as you move the pointer between desktops.

AudioBridge also works with separate monitors and keyboards.

- **Gaming and voice chat.** Send game audio to the PC running Discord. Keep your headset mic on the chat PC. AudioBridge only forwards playback.
- **Long-running tasks.** Hear a build or video export finish on a second PC while working on your main PC.
- **Shared speakers.** Play a laptop's audio through the USB DAC or speakers connected to a desktop without swapping cables.

## Screenshots

| Sender · Light | Receiver · Dark |
|:---:|:---:|
| ![Sender with destination 192.168.1.20 and a masked security key](docs/images/sender-light.png) | ![Receiver configured for UDP port 5000 with a masked security key](docs/images/receiver-dark.png) |

Enter the receiver’s **Local IP** (right) in the sender’s **Destination** field (left). Both modes follow your Windows color settings.

## Features

- One executable for both PCs. No virtual audio driver required.
- WASAPI loopback capture and uncompressed 48 kHz, 16-bit stereo audio.
- Adjustable receive buffer and automatic clock drift correction.
- System tray controls, optional startup at sign-in, and a PowerShell CLI.

## Quick start

**Update both PCs together.** This build requires AES-256-GCM and cannot communicate with v1.2.0 or earlier. Existing settings are retained. On a normal launch with no usable key, Settings opens before streaming starts.

1. Download **AudioBridge.exe** from [Releases](https://github.com/sato-mas/audio-bridge/releases) and copy it to both PCs. The source archives do not include the executable.
2. On the listening PC, open AudioBridge and select **Receiver**. Leave **Port** at `5000` and **Buffer** at `20` ms. Note the **Local IP** for your LAN adapter. Click **Generate** beside **Security Key**, copy the key, and select **OK**.
3. On the other PC, select **Sender**. Enter the receiver's address in **Destination**, use the same port, paste the shared key into **Security Key**, and select **OK**. Play audio through the selected device.

> **Use a trusted LAN.** Both PCs need the same secret. Share it privately and check clipboard history and sync settings. Allow UDP replies for the handshake. Allow inbound UDP on the receiver only from the sender’s address. Notifications and calls on the selected output are included. Avoid sending and receiving on the same device on one PC to prevent feedback.

See the optional [Windows Firewall guide](docs/firewall.md#english) to review or restrict inbound rules on each PC.

## Security Key

Generate a key on just one PC. The eye reveals the value, Copy copies it, and Generate replaces the field after confirmation if it already contains a key. Apply or OK saves the field. Cancel discards unapplied edits. Only a Base64 encoding of 32 bytes (44 characters) is accepted. Anyone who knows the key can participate. To rotate it, generate a new key and replace it on both PCs.

GUI and CLI use the same Windows user profile. Run the first two commands on one PC and the third on the other. Paste the key at the masked prompt. Never put the key in command-line arguments. Type `YES` when prompted to replace an existing key. Restart running streams after CLI changes.

```powershell
.\AudioBridge.exe key generate | Out-Host
.\AudioBridge.exe key copy | Out-Host
.\AudioBridge.exe key set | Out-Host
.\AudioBridge.exe key status | Out-Host
```

`send` and `receive` (including `--tray`) require a saved key. **Waiting for receiver** means the sender is waiting for an authenticated reply. **Authentication failed** on the receiver can indicate a different key. Check the key, UDP port and firewall on both PCs. `check` uses a temporary key on localhost.

## Sharing notification

In both tray and CLI mode, the sender shows **Audio sharing active** and the destination for five seconds on the first authenticated connection, including after sign-in. It appears again when you unlock Windows while connected, or when the sender connects after sleep, a destination or port change, or a key change. Silence and brief network interruptions do not trigger another popup.

The popup is silent and leaves keyboard focus where it is. Closing it only dismisses the notice. To stop sharing, exit the sender.

## Settings

Right-click the blue waveform in the system tray and select **Settings...**. **Apply** saves changes and restarts the stream. **OK** also closes the dialog. **Cancel** discards unapplied changes.

Only one tray instance runs per user in each Windows session. Launching the EXE again or running another command with `--tray` opens the existing **Settings** window. New command-line settings are ignored. Commands without `--tray` can still run independently.

Hover over the tray icon or right-click it to check the stream. **Waiting for audio** appears until the first audio packet is sent or received. **Sending** means the sender has successfully passed a packet to the local UDP socket. It does not confirm delivery to the receiver. **Receiving** means a valid audio packet has arrived. Both modes show **No recent packets** after two seconds without another packet. This can also happen when the sender has no audio to capture.

Both tray and CLI modes reopen UDP and the audio device after Windows resumes or a local IP address changes. Buffered audio is discarded. During streaming, AudioBridge retries socket and WASAPI errors every 1.5 seconds. If packets simply stop arriving, the receiver keeps listening and resumes automatically. If the receiver's IP changes, update any fixed destination IP on the sender.

| Control | What it does |
| --- | --- |
| Mode | Choose Sender to capture playback or Receiver to play incoming audio. |
| Local IP | Lists IPv4 addresses by adapter. Use the copy icon beside the address you need. Reopen Settings to refresh. |
| Destination | Receiver’s IPv4 address or hostname. Sender only. |
| Port | UDP port 1–65535. Use the same value on both PCs. |
| Device | Select a playback device or follow the Windows default with **Default Device**. |
| Buffer (ms) | Receiver only, 5–500 ms. Try 10 ms on Ethernet or 20 ms on Wi-Fi. Increase to 40 ms if audio drops out. |
| Start with Windows | Start in the tray at sign-in for the current user. Off by default. |

Settings are saved in `%LOCALAPPDATA%\AudioBridge\settings.json`. Startup uses the `AudioBridge` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Reapply the option after moving the EXE. AudioBridge runs in your user session. Use Windows Volume Mixer to adjust receiver volume independently.

## PowerShell

Run these commands from the directory containing the EXE. Replace the example address with the receiver’s IPv4 address. Use `| Out-Host` to keep PowerShell waiting for the GUI executable.

```powershell
# Receiver
.\AudioBridge.exe receive --port 5000 --buffer-ms 20 --stats | Out-Host

# Sender
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --stats | Out-Host

# List devices or start in the tray
.\AudioBridge.exe devices | Out-Host
.\AudioBridge.exe receive --port 5000 --tray
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --tray
```

- Add `--device "ID"` to pin either mode to a device. CLI arguments override saved settings for that run. Save in Settings to persist changes.
- Use either `--stats` for per-second statistics or `--tray` for background operation. The tray tooltip shows the endpoint and reconnect status.
- When prompted, press **Q** or **q** without Enter. Use **Exit** to stop one tray instance.
- `.\AudioBridge.exe quit | Out-Host` requests shutdown of **all** instances for your user in this Windows session. Unapplied changes are lost.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| TX peak stays at zero | Play audio on the selected sender device. |
| TX is active but RX packets stay at zero | Verify the destination, UDP port and inbound firewall rule for the active network profile. |
| RX peak rises but nothing is audible | Check the receiver’s output device and AudioBridge in Volume Mixer. |
| Sound breaks up | Increase the receive buffer and check for network interruptions. |

Run `.\AudioBridge.exe check | Out-Host` to play a short tone and send captured audio over localhost. TX and RX peaks should rise in the first second. The test does not feed received audio back to the speakers. Use `probe` to open capture and silent playback briefly, or `test` for synthetic PCM and UDP tests.

## Audio and transport

Each 5 ms audio datagram carries a 12-byte authenticated AB2 header, 960 encrypted PCM bytes and a 16-byte GCM tag (988 bytes total). A 68-byte HMAC-SHA256 handshake exchanges fresh random values for session key derivation. The header includes a session identifier and increasing sequence number and serves as the GCM nonce. The receiver rejects duplicate or older sequence numbers within a session. The sender periodically checks for replies, including during silence.

The receiver fills short gaps with silence and drops duplicate or late packets. It adjusts consumption by up to ±500 ppm using 16-tap windowed sinc interpolation, adding about 0.17 ms of filter delay. Large interruptions can still cause skips or rebuffering.

The startup threshold is the larger of the configured buffer and one WASAPI request (capped at 10 ms) plus 5 ms. With 10 ms requests, settings of 5 or 10 ms start at 15 ms and target 16 ms. A 20 ms setting targets 20 ms. In `--stats`, `buffer` is the queue remaining after a read, not end-to-end latency. Positive `correction` means faster consumption. Network jitter also affects this value.

## Privacy policy

In **Sender** mode, AudioBridge captures everything playing through the selected output device, including calls and notifications. It sends that audio to the destination you specify. If you enable **Start with Windows** in Sender mode, streaming resumes automatically at sign-in. A hostname may trigger a system DNS lookup.

**Receiver** listens on the configured UDP port. Audio is encrypted and authenticated. Addresses, timing and traffic volume remain visible. Use a trusted network and restrict inbound traffic to the sender. AudioBridge buffers audio in memory, saves no recordings and sends no analytics or crash reports to the developer.

AudioBridge saves the mode, destination, port, buffer size, device ID and a Windows DPAPI-protected copy of the key (current user) in `%LOCALAPPDATA%\AudioBridge\settings.json` until you change or delete them. Settings lists local IPv4 addresses. Selecting a copy icon places that address on the Windows clipboard.

## Uninstall

On each PC, open PowerShell in the folder containing AudioBridge.exe and run

    .\AudioBridge.exe uninstall

Choose **Yes** to close all AudioBridge instances for your user in this Windows session, disable startup and delete your saved settings. Unsaved changes are lost. AudioBridge removes the settings folder only if empty. If shutdown takes longer than 10 seconds, the startup entry and settings are preserved.

Close the completion dialog and delete AudioBridge.exe. If you no longer need the AudioBridge rules, [review and remove them](docs/firewall.md#4-remove-rules-after-uninstall).

If the command is unavailable, clear **Start with Windows**, select **OK**, choose **Exit** in the tray and delete the EXE and %LOCALAPPDATA%\AudioBridge\settings.json.

## Build and release

Use PowerShell on Windows 11 with the 64-bit .NET Framework 4.x C# compiler. Close all AudioBridge instances before running tests and keep them closed until the tests finish.

```powershell
.\build.ps1
.\tests\run.ps1
```

The build reads [VERSION](VERSION) and produces `dist/AudioBridge.exe`. The test suite also checks settings, tray operation and shutdown. Test outputs go to `artifacts/`. Source code is in [src](src/), tests in [tests](tests/), and the embedded icon in [assets](assets/). Regenerate the icon with `tools/make-icon.ps1`.

[GitHub Actions](.github/workflows/release.yml) builds and tests UDP, PCM and clock correction on pushes and pull requests to `main`. Run the GUI and audio device tests locally. To publish a new release, update and commit `VERSION` in `vMAJOR.MINOR.PATCH` format, then run the following for a new tag. Pushing the tag publishes the tested executable with the tag’s version.

```powershell
$tag = (Get-Content VERSION -Raw).Trim()
git tag $tag
git push origin main
git push origin $tag
```

## License

[MIT License](LICENSE)

Copyright (c) 2026 sato-mas

Run `.\AudioBridge.exe --license | Out-Host` to read the embedded license.
