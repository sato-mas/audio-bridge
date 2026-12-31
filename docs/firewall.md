# AudioBridge · Windows Firewall

[English](#english) · [日本語](#日本語) · [AudioBridge-Firewall.ps1](../tools/AudioBridge-Firewall.ps1)

## English

Use this optional script to review or restrict inbound Windows Firewall rules on a trusted LAN. AudioBridge itself runs without administrator rights. Keep the same **Security Key** on all participating PCs. The firewall limits who can reach the receiver, while the key authenticates the connection.

| PC | Example address | Recommended inbound rules |
| --- | --- | --- |
| Sender | `192.168.1.10` | No dedicated inbound allow rule. Allow UDP replies to the sender’s outgoing traffic. |
| Receiver | `192.168.1.20` | Private profile, receiver’s `AudioBridge.exe`, UDP port `5000`, only from `192.168.1.10`. |

Set the sender’s **Destination** to the **receiver’s** address. For `-SenderIP` on the receiver, use the **sender’s** address. Replace the examples with the LAN addresses shown under **Local IP**. Choose the adapter that connects the two PCs.

### Receiver discovery

Save the receiver's **Port** settings with **Apply** or **OK** before checking the rules. Discovery uses the same UDP ports as audio. If the existing rule already covers this executable, sender IP and listening port, keep it. There is no separate discovery port. AudioBridge does not edit firewall rules.

The sender broadcasts on Private IPv4 networks to UDP `5000`–`5002` and the current **Port**. If the receiver listens only on custom ports, enter one of them on the sender and click the magnifying glass. Only the ports actually used by the receiver need inbound rules. If manual entry works but discovery does not, check whether the LAN forwards broadcasts before changing any rules.

### 1. Review before making changes

Save the [PowerShell script](../tools/AudioBridge-Firewall.ps1) on each PC and open PowerShell in its folder. Use Windows PowerShell 5.1 or PowerShell 7 on Windows. Help works without elevation.

```powershell
.\AudioBridge-Firewall.ps1 -Help
```

For all other commands, run PowerShell **as administrator** under the Windows account that runs AudioBridge. On each PC, run the script without arguments for a read-only audit.

```powershell
.\AudioBridge-Firewall.ps1
```

Check the active adapter’s profile, IPv4 address, saved role and ports. Review rules marked `Managed = True`, especially `Program`, `Profile`, `Port` and `From`. Applying either role disables matching enabled local inbound allow rules **across all AudioBridge.exe paths**, including custom rules and legacy port-only rules named `AudioBridge UDP <port>`. If you need to keep any of them active, configure the rules manually.

### 2. Apply only the role for this PC

Save the mode and ports in AudioBridge first. Omitting `-Port` uses all active saved ports, or `5000` if no settings exist. An explicit list must include every active saved port and the role must match. The script does not change your network profile.

**On the sender**, disable matching inbound allows.

```powershell
.\AudioBridge-Firewall.ps1 -Role Sender -Apply
```

**On the receiver**, make sure the trusted LAN adapter uses the Private profile. Supply the sender’s private IPv4 address (`10.x.x.x`, `172.16.x.x`–`172.31.x.x` or `192.168.x.x`). The script uses the running AudioBridge executable or looks beside the script. If needed, append `-ExePath 'C:\Apps\AudioBridge.exe'` with the actual path.

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10 -Port 5000 -Apply
```

#### Simultaneous playback with one receiver

To receive audio from multiple senders at the same time, assign a different UDP port to each sender.

Set **Destination** on every sender to the same receiver IP address. For two senders, use only the first two rows and omit the third address and port from the commands below.

| Sender IP | Destination | Port |
| --- | --- | --- |
| `192.168.1.10` | `192.168.1.20` | `5000` |
| `192.168.1.11` | `192.168.1.20` | `5001` |
| `192.168.1.12` | `192.168.1.20` | `5002` |

These are AudioBridge settings. **The firewall rule allows every listed sender to reach every listed port.** To enforce individual IP-to-port assignments, use separate manual rules instead. Each application replaces the previous rule, so include every intended sender IP each time.

**Saved settings.** In Receiver settings, use **+** to add the ports and select **Apply**. In an administrator PowerShell window on the receiver, run the following command. Omitting `-Port` reads the saved list (`5000,5001,5002` in this example).

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Apply
```

**Explicit ports.** If the ports are set only on the command line, use the following rule **instead**. The script reads saved settings, not the running process's arguments. Include all required ports, including any active saved receiver ports.

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Port 5000,5001,5002 -Apply
```

**Optional CLI receiver.** If the tray receiver already listens on these ports, skip this step. Otherwise, after saving the shared key, open a **non-elevated** PowerShell window in the EXE folder. One process listens on all three ports and prints statistics for each.

```powershell
.\AudioBridge.exe receive --port 5000,5001,5002 --stats | Out-Host
```

#### Verify the rules and playback

Keep the **Restore file** path printed on each PC. Run the audit again and check the enabled rules against your intended ports and addresses. Other rules or organization policies may still apply. Play audio and check **Receiving** for each port in the tray menu or check that the CLI packet counts increase for each stream.

If **Waiting for receiver** persists, check both keys, destination, port, network profile and UDP replies. After an address change, update **Destination** if the receiver moved, or reapply the receiver rule if the sender moved. Reapply the rule after moving the receiver executable or changing its port. Avoid opening the port on Public networks.

### 3. Undo a role change

On the same PC, substitute the exact JSON path printed during that change. **Restore runs immediately** without `-Apply`. It re-enables previously disabled rules and removes the rule created by that operation. The JSON records changes, not a complete firewall backup.

```powershell
.\AudioBridge-Firewall.ps1 -Restore 'C:\path\to\AudioBridge-Firewall-example.json'
```

### 4. Remove rules after uninstall

AudioBridge’s `uninstall` leaves firewall rules in place. Preview the matching local inbound allows, including disabled rules, on each PC. The EXE and settings can already be gone.

```powershell
.\AudioBridge-Firewall.ps1 -Remove
```

**Permanent deletion.** Only proceed if every listed rule is obsolete. The next command deletes matching rules without another prompt. Restore JSON files cannot bring them back.

```powershell
.\AudioBridge-Firewall.ps1 -Remove -Apply
```

## 日本語

信頼できる LAN で、Windows ファイアウォールの受信許可規則を確認・制限するための任意のスクリプトです。AudioBridge 本体は管理者権限なしで動作します。ファイアウォールで接続元を絞り、すべての PC に設定した同じ **Security Key** で通信相手を認証します。

| PC | IP アドレスの例 | 推奨する受信設定 |
| --- | --- | --- |
| Sender（送信側） | `192.168.1.10` | 専用の受信許可は不要。送信した UDP 通信への応答が戻れるようにします。 |
| Receiver（受信側） | `192.168.1.20` | Private のみ。受信側の `AudioBridge.exe`、UDP ポート `5000`、送信元 `192.168.1.10` に限定します。 |

送信側の **Destination** には **受信側** の IP アドレスを、受信側で指定する `-SenderIP` には **送信側** の IP アドレスを使います。例の値は、各 PC の **Local IP** に表示される LAN アダプターのアドレスに置き換えてください。

### Receiver の検索

受信側で **Port** を設定し、**Apply** または **OK** で保存してから規則を確認します。検索と音声受信には同じ UDP ポートを使います。既存の規則で現在の実行ファイル、送信元 IP、受信ポートを許可していれば、変更は不要です。検索専用のポートはありません。AudioBridge 本体はファイアウォール規則を変更しません。

Sender はプライベート設定の IPv4 ネットワークで、UDP `5000`～`5002` と **Port** 欄の番号に検索要求をブロードキャストします。独自ポートだけで受信する場合は、そのうち 1 つを Sender に入力して虫眼鏡を押します。受信許可が必要なのは実際に使う受信ポートだけです。手動入力で接続できる場合は、規則を変更する前に LAN 内でブロードキャストが届くか確認してください。

### 1. 変更前に確認する

各 PC に [PowerShell スクリプト](../tools/AudioBridge-Firewall.ps1) を保存し、そのフォルダーで Windows PowerShell 5.1 または Windows 版 PowerShell 7 を開きます。ヘルプは一般ユーザーでも表示できます。

```powershell
.\AudioBridge-Firewall.ps1 -Help
```

以降は AudioBridge と同じ Windows ユーザーで PowerShell を **管理者として実行** してください。まず両方の PC で引数を付けずに実行します。設定は変更されません。

```powershell
.\AudioBridge-Firewall.ps1
```

使用中のアダプターのプロファイルと IPv4 アドレス、保存済みのモードとポートを確認します。`Managed = True` の規則では、特に `Program`、`Profile`、`Port`、`From` を確認してください。どちらのモードでも、適用時に **すべての配置先の AudioBridge.exe** に対する有効なローカル受信許可規則を無効化します。手動で作成した対象規則や、旧形式の `AudioBridge UDP <ポート番号>` というポート単位の規則も含みます。残したい規則がある場合は手動で設定してください。

### 2. その PC の役割に合わせて適用する

先に AudioBridge でモードとポートを保存します。`-Port` を省略すると保存済みの有効な全ポート、未設定なら `5000` を使います。明示する場合は保存済みの有効な全ポートを含め、モードも一致させてください。スクリプトはネットワークプロファイルを変更しません。

**送信側** では、対象の受信許可規則を無効化します。

```powershell
.\AudioBridge-Firewall.ps1 -Role Sender -Apply
```

**受信側** では、信頼できる LAN のアダプターが Private になっていることを確認し、送信側のプライベート IPv4 アドレス（`10.x.x.x`、`172.16.x.x`～`172.31.x.x`、`192.168.x.x`）を指定します。実行中の AudioBridge がなければ、スクリプトと同じフォルダーの EXE を探します。別の場所にある場合は、実際のパスに合わせて `-ExePath 'C:\Apps\AudioBridge.exe'` を末尾に追加してください。

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10 -Port 5000 -Apply
```

#### 1 つの Receiver で複数台の音声を同時に再生する

同時に音声を受信するには、Sender ごとに異なる UDP ポートを割り当ててください。

各 Sender の **Destination** には同じ受信 PC の IP アドレスを指定します。送信側が 2 台なら表の上 2 行を使い、以下のコマンドから 3 台目の IP アドレスとポートを省いてください。

| 送信元 IP | Destination | Port |
| --- | --- | --- |
| `192.168.1.10` | `192.168.1.20` | `5000` |
| `192.168.1.11` | `192.168.1.20` | `5001` |
| `192.168.1.12` | `192.168.1.20` | `5002` |

この表は AudioBridge 側の設定例です。**ファイアウォール規則では、指定したすべての送信元から指定したすべてのポートへの通信を許可します。** IP ごとにポートを限定する場合は、手動で規則を分けてください。適用すると以前の規則が置き換わるため、毎回、許可する送信元 IP をすべて指定します。

**設定画面でポートを保存した場合**　Receiver の **＋** でポートを追加して **Apply** を押します。受信 PC の管理者 PowerShell で次を実行します。`-Port` を省略すると保存済みのポート（この例では `5000,5001,5002`）を使います。

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Apply
```

**ポートを明示する場合**　CLI だけでポートを指定する場合は、上のコマンドの代わりに次を実行します。スクリプトは保存済み設定を参照し、起動中のプロセスの引数は読み取りません。保存済みの有効な受信ポートも含めて、必要なポートをすべて指定してください。

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Port 5000,5001,5002 -Apply
```

**CLI で受信する場合（任意）**　トレイ常駐の Receiver がすでに対象ポートで待ち受けている場合は、この操作は不要です。共有キーを保存してから、EXE のフォルダーで **一般ユーザー権限** の PowerShell を開きます。次のコマンドで 1 プロセスが 3 ポートで待ち受け、ポート別の統計を表示します。

```powershell
.\AudioBridge.exe receive --port 5000,5001,5002 --stats | Out-Host
```

#### 規則と再生の確認

各 PC に表示される **Restore file** のパスを控えてください。引数なしで再度実行し、有効な規則のポートと送信元が指定どおりか確認します。ほかの許可規則や組織のポリシーが適用されている場合もあります。音声を再生し、トレイメニューで各ポートが **Receiving** になるか、CLI で各ポートの受信パケット数が増えるか確認します。

**Waiting for receiver** が続く場合は、両端のキー、宛先、ポート、ネットワークプロファイル、UDP 応答の許可を確認します。受信側の IP が変わったら **Destination** を更新し、送信側の IP が変わったら受信規則を再適用します。受信側の EXE を移動した場合やポートを変更した場合も再適用してください。Public ネットワークへのポート開放は避けてください。

### 3. 適用前の状態に戻す

変更した PC で、適用時に表示された JSON ファイルのパスを指定します。**復元は `-Apply` なしで直ちに実行されます。** その操作で無効化した規則を再び有効にし、新しく作成した規則を取り除きます。JSON に記録されるのはその操作の変更内容だけです。

```powershell
.\AudioBridge-Firewall.ps1 -Restore 'C:\path\to\AudioBridge-Firewall-example.json'
```

### 4. アンインストール後に規則を削除する

AudioBridge の `uninstall` ではファイアウォール規則が残ります。各 PC で、無効な規則を含む対象のローカル受信許可規則を確認します。EXE と設定ファイルを削除した後でも実行できます。

```powershell
.\AudioBridge-Firewall.ps1 -Remove
```

**削除は取り消せません。** 一覧のすべての規則が不要な場合に限り、次のコマンドを実行してください。追加の確認なしで対象規則を削除します。過去の JSON ファイルからも復元できません。

```powershell
.\AudioBridge-Firewall.ps1 -Remove -Apply
```
