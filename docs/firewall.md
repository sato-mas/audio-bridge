# AudioBridge · Windows Firewall

[English](#english) · [日本語](#日本語) · [AudioBridge-Firewall.ps1](../tools/AudioBridge-Firewall.ps1)

## English

Use this optional script to review or restrict inbound Windows Firewall rules on a trusted LAN. AudioBridge itself runs without administrator rights. Keep the same **Security Key** on both PCs. The firewall limits who can reach the receiver, while the key authenticates the connection.

| PC | Example address | Recommended inbound rules |
| --- | --- | --- |
| Sender | `192.168.1.10` | No dedicated inbound allow rule. Allow UDP replies to the sender’s outgoing traffic. |
| Receiver | `192.168.1.20` | Private profile, receiver’s `AudioBridge.exe`, UDP port `5000`, only from `192.168.1.10`. |

Set the sender’s **Destination** to the **receiver’s** address. For `-SenderIP` on the receiver, use the **sender’s** address. Replace the examples with the LAN addresses shown under **Local IP**. Choose the adapter that connects the two PCs.

### 1. Review before making changes

Save the [PowerShell script](../tools/AudioBridge-Firewall.ps1) on each PC and open PowerShell in its folder. Use Windows PowerShell 5.1 or PowerShell 7 on Windows. Help works without elevation.

```powershell
.\AudioBridge-Firewall.ps1 -Help
```

For all other commands, run PowerShell **as administrator** under the Windows account that runs AudioBridge. On each PC, run the script without arguments for a read-only audit.

```powershell
.\AudioBridge-Firewall.ps1
```

Check the active adapter’s profile, IPv4 address, saved role and port. Review rules marked `Managed = True`, especially `Program`, `Profile`, `Port` and `From`. Applying either role disables matching enabled local inbound allow rules **across all AudioBridge.exe paths**, including custom rules and legacy port-only rules named `AudioBridge UDP <port>`. If you need to keep any of them active, configure the rules manually.

### 2. Apply only the role for this PC

Save the correct mode and port in AudioBridge first. If saved settings exist, the role and port must match. Omitting `-Port` uses the saved port or `5000`. The script does not change your network profile.

**On the sender**, disable matching inbound allows.

```powershell
.\AudioBridge-Firewall.ps1 -Role Sender -Apply
```

**On the receiver**, make sure the trusted LAN adapter uses the Private profile. Supply the sender’s private IPv4 address (`10.x.x.x`, `172.16.x.x`–`172.31.x.x` or `192.168.x.x`). The script uses the running AudioBridge executable or looks beside the script. If needed, append `-ExePath 'C:\Apps\AudioBridge.exe'` with the actual path.

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10 -Port 5000 -Apply
```

To allow multiple senders, pass their addresses as a comma-separated list **instead**. Pass the full list each time. Applying a new list replaces the previous one. AudioBridge does not mix multiple incoming streams. Use one sender at a time.

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Port 5000 -Apply
```

Keep the **Restore file** path printed on each PC. Run the audit again and check the enabled rules against the table. Other rules or organization policies may still apply. Play audio and confirm **Receiving** on the receiver.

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

信頼できる LAN で、Windows ファイアウォールの受信許可規則を確認・制限するための任意のスクリプトです。AudioBridge 本体は管理者権限なしで動作します。ファイアウォールで接続元を絞り、両方の PC に設定した同じ **Security Key** で通信相手を認証します。

| PC | IP アドレスの例 | 推奨する受信設定 |
| --- | --- | --- |
| Sender（送信側） | `192.168.1.10` | 専用の受信許可は不要。送信した UDP 通信への応答が戻れるようにします。 |
| Receiver（受信側） | `192.168.1.20` | Private のみ。受信側の `AudioBridge.exe`、UDP ポート `5000`、送信元 `192.168.1.10` に限定します。 |

送信側の **Destination** には **受信側** の IP アドレスを、受信側で指定する `-SenderIP` には **送信側** の IP アドレスを使います。例の値は、各 PC の **Local IP** に表示される LAN アダプターのアドレスに置き換えてください。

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

先に AudioBridge でモードとポートを保存します。保存済みの設定と指定が異なる場合は適用できません。`-Port` を省略すると保存値、未設定なら `5000` を使います。スクリプトはネットワークプロファイルを変更しません。

**送信側** では、対象の受信許可規則を無効化します。

```powershell
.\AudioBridge-Firewall.ps1 -Role Sender -Apply
```

**受信側** では、信頼できる LAN のアダプターが Private になっていることを確認し、送信側のプライベート IPv4 アドレス（`10.x.x.x`、`172.16.x.x`～`172.31.x.x`、`192.168.x.x`）を指定します。実行中の AudioBridge がなければ、スクリプトと同じフォルダーの EXE を探します。別の場所にある場合は、実際のパスに合わせて `-ExePath 'C:\Apps\AudioBridge.exe'` を末尾に追加してください。

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10 -Port 5000 -Apply
```

複数の送信元を許可する場合は、上のコマンドの代わりに IP アドレスをカンマで区切って指定します。**毎回、許可する IP アドレスをすべて指定してください。** 適用すると以前の一覧が置き換わります。許可した各 PC から受信できますが、複数の音声を同時にミックスする機能はないため、送信は 1 台ずつ行ってください。

```powershell
.\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Port 5000 -Apply
```

各 PC に表示される **Restore file** のパスを控えてください。引数なしで再度実行し、有効な規則を上の表と照合します。ほかの許可規則や組織のポリシーが適用されている場合もあります。音声を再生し、受信側が **Receiving** になることを確認します。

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
