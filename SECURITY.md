# AudioBridge Security Policy

[English](#english) · [日本語](#日本語)

## English

### Reporting a vulnerability

**Keep vulnerability details private.** Do not post them in public issues, pull requests, or discussions.

1. Sign in to GitHub and use the [private vulnerability report form](https://github.com/sato-mas/audio-bridge/security/advisories/new). You can also select **Report a vulnerability** on the [Security page](https://github.com/sato-mas/audio-bridge/security).
2. If you cannot access the form, [open an issue](https://github.com/sato-mas/audio-bridge/issues/new) asking only for a private contact method. For example, “How can I contact the maintainer privately about a security concern?” Wait for a private channel before sharing any details.

In your private report, include the AudioBridge version on each PC, the Windows version, the affected component, what you observed, and the potential impact. If possible, include steps to reproduce the behavior on a test setup you control.

Never include a real **Security Key**, a settings file, or recordings of private audio. Redact usernames, addresses, and other identifying information from logs and screenshots.

### Versions and precautions

Use the [latest release](https://github.com/sato-mas/audio-bridge/releases/latest) on both PCs. Versions through v1.2.0 send audio in plaintext. Starting with v1.3.0, both PCs must use the same shared key and encrypted audio. Update both PCs together.

Anyone with the shared key can participate in the connection. If you suspect the key has been exposed, exit AudioBridge on both PCs. Generate a new key on one trusted PC, transfer it privately to the other, and save it on both before resuming. Review the [receiver's firewall rules](docs/firewall.md#english).

## 日本語

### 脆弱性の報告方法

**脆弱性の詳細は非公開でお知らせください。** 公開 Issue、プルリクエスト、ディスカッションには詳細を記載しないでください。

1. GitHub にログインし、[脆弱性の非公開報告フォーム](https://github.com/sato-mas/audio-bridge/security/advisories/new)からご報告ください。[セキュリティページ](https://github.com/sato-mas/audio-bridge/security)の **Report a vulnerability** からも開けます。
2. フォームを開けない場合は、[Issue を作成](https://github.com/sato-mas/audio-bridge/issues/new)し、「セキュリティに関する相談を非公開で送るには、どこに連絡すればよいですか？」など、連絡方法だけを尋ねてください。詳細は非公開の連絡先が確認できてからお送りください。

非公開の報告には、両方の PC の AudioBridge と Windows のバージョン、該当する機能、確認した現象、想定される影響を記載してください。可能であれば、ご自身で管理するテスト環境での再現手順も添えてください。

実際の **Security Key**、設定ファイル、私的な音声の録音は送らないでください。ログやスクリーンショットからは、ユーザー名、IP アドレスなどの識別情報を取り除いてください。

### バージョンと利用上の注意

両方の PC で[最新版](https://github.com/sato-mas/audio-bridge/releases/latest)を使用してください。v1.2.0 以前は音声を平文で送信します。v1.3.0 以降は、同じ共有キーを使った暗号化通信が必須です。両方の PC を同時に更新してください。

共有キーを知っている人は通信に参加できます。漏えいが疑われる場合は、両方の PC で AudioBridge を終了してください。信頼できる PC の片方だけで新しいキーを生成し、安全な方法でもう片方に渡します。両端で新しいキーを保存してから共有を再開し、[受信側のファイアウォール規則](docs/firewall.md#日本語)も確認してください。
