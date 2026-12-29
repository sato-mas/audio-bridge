# AudioBridge

[English](README.md) · **日本語**

[![Release](https://img.shields.io/github/v/release/sato-mas/audio-bridge)](https://github.com/sato-mas/audio-bridge/releases/latest)
[![累計ダウンロード数](https://img.shields.io/github/downloads/sato-mas/audio-bridge/total)](https://github.com/sato-mas/audio-bridge/releases)
[![Build](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
[![License: MIT](https://img.shields.io/badge/License-MIT-27864B)](LICENSE)

Windows 11 の PC で再生中の音を、同じ LAN 上の別の PC で聴けます。送信側のスピーカーでも再生は続きます。

**[最新版をダウンロード](https://github.com/sato-mas/audio-bridge/releases/latest)**

Intel・AMD 搭載 PC は `AudioBridge-x64.zip`、Windows on Arm は `AudioBridge-arm64.zip` を選びます。どちらも展開すると `AudioBridge.exe` が 1 つ入っています。

[v1.6.0 の変更点](docs/releases/v1.6.0.md#日本語) · [はじめに](#はじめに)

## 2 台の PC の音を 1 つのヘッドホンで聴く

![PC A の音を LAN 経由で PC B に送り、PC B に接続したヘッドホンで両方の音を聴く構成](docs/images/dual-pc.png)

Dell の対応モニターでは、PBP（Picture-by-Picture）で 2 台の画面を左右に並べたり、PIP（Picture-in-Picture）で片方を小窓に表示したりできます。[Mouse Without Borders](https://learn.microsoft.com/ja-jp/windows/powertoys/mouse-without-borders) を併用すれば、マウスとキーボードも共有できます。

音も一緒に聴くには、ヘッドホンを接続した **PC B を Receiver** に、もう一方の **PC A を Sender** にします。マウスをどちらの画面に移動しても、両方の音が聞こえます。

モニターやキーボードが別々の環境でも使えます。

- **ゲームとボイスチャット**　ゲーム音を Discord が動いている PC に送ります。AudioBridge が転送するのは再生音だけなので、マイクは通話側に接続します。
- **長時間の処理の見守り**　メイン PC で作業しながら、サブ PC のビルドや動画の書き出しの完了音を聞けます。
- **スピーカーの共有**　ケーブルを差し替えずに、ノート PC の音をデスクトップ PC の USB DAC やスピーカーから再生できます。

## スクリーンショット

| 送信側 · ライト | 受信側 · ダーク |
|:---:|:---:|
| ![送信側の設定画面。宛先は 192.168.1.20、共有キーは非表示](docs/images/sender-light.png) | ![受信側の設定画面。Auto はオン、UDP ポートは 5000、共有キーは非表示](docs/images/receiver-dark.png) |

上の例では、右の **Local IP** を左の **Destination** に入力します。どちらのモードでも Windows の配色に追従します。

## 特徴

- x64 版と ARM64 版のどちらも、1 つの EXE で送信と受信に対応します。仮想オーディオドライバーは不要です。
- WASAPI（Windows Audio Session API）で再生音を取得し、48 kHz・16 bit のステレオ音声を非圧縮で転送します。
- 受信バッファの調整とクロック差の自動補正に対応します。
- タスクトレイ常駐、ログイン時の自動起動、PowerShell からの操作に対応します。

## はじめに

**v1.2.0 以前からの更新時は、両方の PC を更新してください。** このビルドは AES-256-GCM を必須とし、v1.2.0 以前とは通信できません。従来の設定は引き継ぎ、キーが未設定または復号できない場合は通常起動時に設定画面が開きます。

1. [GitHub Releases](https://github.com/sato-mas/audio-bridge/releases) から各 PC に合った ZIP をダウンロードし、**AudioBridge.exe** を展開します。更新時は AudioBridge を終了し、同じ場所の EXE を上書きしてください。ソースコードのアーカイブに EXE は含まれません。
2. 音を聴く PC で **Receiver** を選び、**Port** は `5000` のままにします。初回は **Buffer (ms)** の横にある **Auto** がオンなので、そのまま使えます。**Local IP** で使用する LAN の IPv4 アドレスを控えます。**Security Key** の横にある **Generate** を押し、キーをコピーして **OK** を押します。
3. もう一方の PC で **Sender** を選び、**Destination** に受信側の IPv4 アドレスを入力します。同じポートを指定し、**Security Key** にコピーしたキーを貼り付けて **OK** を押します。選択したデバイスで音声を再生してください。

> **信頼できる LAN 内で使用してください。** キーを安全な方法で共有し、クリップボード履歴や同期先にも注意してください。認証には受信側からの UDP 応答が必要です。受信側のファイアウォールでは必要な送信元と UDP ポートだけを許可してください。送信元の通知音や通話音も転送されます。同じ PC の同じデバイスで送受信すると音がループするので避けてください。

各 PC の受信許可規則を確認・制限する場合は、[Windows ファイアウォールの設定手順](docs/firewall.md#日本語)を参照してください。スクリプトの使用は任意です。

## 設定画面

`AudioBridge.exe` を常用する場所に置いてダブルクリックします。初回は Receiver が選択され、Apply または OK を押すまで通信は始まりません。次回からは保存した設定で常駐します。変更するにはトレイの青い波形アイコンを右クリックして **Settings...** を開きます。

| 項目 | 説明 |
| --- | --- |
| Mode | 再生音を送る PC では Sender、受信した音声を再生する PC では Receiver を選びます。 |
| Local IP | アダプターごとに IPv4 アドレスを表示します。各行のアイコンでアドレスだけをコピーできます。設定画面を開き直すと更新されます。 |
| Destination | 受信側の IPv4 アドレスまたはホスト名を入力します。送信側のみで使います。 |
| Port | UDP ポートを 1～65535 の範囲で指定します。両方の PC で同じ値にします。 |
| Device | 再生デバイスを選びます。**Default Device** は Windows の既定の再生先に追従します。 |
| Buffer (ms) | 受信側で Auto をオフにすると、固定値を指定できます（5～500 ms、手動設定の初期値は 20 ms）。両方が有線 LAN なら 10 ms、どちらかが Wi-Fi なら 40～60 ms を目安に、音切れや遅延に応じて調整します。ラベルまたは入力欄にマウスを置くと推奨値を表示します。 |
| Auto | 受信側の初回起動時と設定の初期化後はオンです。20 ms から開始し、10～80 ms で自動調整します。オフにすると保存済みの手動設定値に戻ります。v1.5.0 以前から更新した場合は、従来の固定値を維持します。 |
| Security Key | 共有キーを貼り付けるか、片方の PC で生成します。詳しくは [Security Key](#security-key) を参照してください。 |
| Start with Windows | 現在のユーザーのサインイン時にトレイに常駐します。初期状態はオフです。 |

**Apply** は変更を保存して送受信を再開し、**OK** はさらに画面を閉じます。**Cancel** は未適用の変更を破棄します。設定画面は Windows のアプリモードとアクセントカラーに追従します。文字の読みやすさに合わせてアクセントカラーの明度を調整します。

設定は `%LOCALAPPDATA%\AudioBridge\settings.json` に保存します。自動起動には `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` の `AudioBridge` を使用します。解除するには **Start with Windows** をオフにして **OK** を押します。EXE を移動したときは移動先で再設定してください。

設定ファイルが破損した場合は、引数なしで起動し、**Reset Settings** を選ぶと保存済みの設定とキーが削除されます。自動バックアップはありません。**Start with Windows** の登録は維持されます。初期化を見送る場合は、確認画面を × または Esc で閉じると、ファイルを変更せずに終了します。キーだけが読み取れない場合は、ほかの設定を維持したままキーを再入力できます。

## 音声共有の通知

トレイ常駐・CLI ともに、送信側で起動後初めて認証に成功すると、画面右下に **Audio sharing active** と送信先が 5 秒間表示されます。Windows サインイン時の自動起動も対象です。接続中に Windows のロックを解除したときや、スリープ復帰、送信先・ポート・キーの変更後に接続したときも表示されます。無音からの再生再開や一時的な通信断では再表示されません。

通知音は鳴らず、キーボードのフォーカスも移りません。通知を閉じても音声共有は続きます。共有を止めるには送信側の AudioBridge を終了してください。

## Security Key

キーを生成するのは片方の PC だけです。目のアイコンで表示を切り替え、コピーアイコンで値を取得します。Generate は入力済みの場合に確認を表示し、新しいキーで入力欄を置き換えます。手動入力でも生成でも、Apply または OK で保存し、Cancel で未適用の変更を破棄します。キーは 32 バイトを Base64 にした 44 文字です。キーを知る人は通信に参加できるため、漏えいしたら両方の PC で交換してください。

コマンドで設定する場合は、PowerShell の「[Security Key の管理](#security-key-の管理)」を参照してください。

## タスクトレイ常駐

AudioBridge は Windows のユーザーセッションで動作します。アイコンが見当たらない場合はタスクバーの隠れているアイコンを確認してください。青い波形アイコンにマウスを合わせると送信先または受信ポートが表示されます。左クリックで通信品質のパネル、右クリックでメニューが開きます。メニューの **Exit** で常駐を終了できます。

同じ Windows セッションでトレイに常駐できる AudioBridge は、ユーザーごとに 1 つです。EXE を再度開くと、常駐中の AudioBridge の設定画面が開きます。

| 表示 | 意味 |
| --- | --- |
| Waiting for receiver | 送信側が認証済みの応答を待っています。 |
| Authentication failed | 認証に失敗しました。両 PC のキーが一致するか確認してください。 |
| Waiting for audio | 最初の音声パケットの送信または受信を待っています。 |
| Sending | 直近 2 秒以内に音声パケットの UDP 送信に成功しました。受信側への到達は確認できません。 |
| Receiving | 直近 2 秒以内に有効な音声パケットを受信しました。 |
| No recent packets | 最後の送信または受信から 2 秒以上経過しました。送信側で音声が再生されていない場合にも表示されることがあります。 |
| Reconnecting | 音声デバイスまたは UDP ソケットを開き直しています。 |
| Stopped | 送受信が停止しています。 |

スリープ復帰時や自分の PC の IP アドレス変更時に、古い音声を破棄して UDP と音声デバイスを開き直します。動作中にソケットや WASAPI でエラーが発生した場合は約 1.5 秒ごとに再試行します。パケットが途絶えただけの場合は受信を待ち、届き次第、自動で再生を再開します。送信先を IP アドレスで指定していて受信側の IP が変わった場合は、送信側の Destination を更新してください。

## 通信品質の確認

トレイアイコンを左クリックすると、通信品質のパネルが開きます。右クリックメニューの先頭にある状態表示からも開けます。統計は 1 秒ごとに更新されます。パネルの外側をクリックするか、Esc または × で閉じます。診断情報をコピーするには右下の **Copy diagnostics** アイコンを押します。コピーが成功すると少し待ってから自動で閉じます。通信相手のアドレス、デバイス ID、PC 名、ユーザー名、Security Key はコピーされません。

送受信数、欠損数、ソケットエラー、音声不足の回数、無音挿入時間、GC 回数は **Session age** と同じく、新しい認証済みセッションの開始時にリセットします。Audio data は暗号化した音声パケットの通信量で、制御通信と IP・UDP ヘッダーを除きます。送信側で分かるのは自 PC での送信状況までです。受信側では認証済み音声の連番の抜けを数えます。**Reconnections** は起動または設定適用からの再接続回数です。短い音声の中断だけでは新しいセッションになりません。

- **Max send gap** は送信側で音声パケットのUDP送信に成功した最大間隔、**Max receive gap** は受信側が音声パケットを受け付けた最大間隔です。どちらも直近10秒間を対象とし、セッション変更時や250msを超える中断で計測を区切ります。片道の通信遅延は測定していません。**Arrival jitter** は受信間隔のばらつきです。いずれもパケットのまとめ送信やPCの処理タイミングの影響を受けます。
- 受信側の **Last underrun** は、最後に確認された音声不足が始まってからの経過時間です。Auto 有効時は、最後の目標値変更からの経過時間（**Last buffer change**）と、その後の不足回数（**Underruns since buffer change**）も確認できます。拡大のきっかけになった不足は変更後の回数に含めません。現在のセッションでまだ発生していない項目は「—」で表示します。
- **Copy diagnostics** には両方のPCで制御パケットの認証失敗件数、受信側では音声パケットの認証失敗件数も記録されます。Auto 有効時は、受信側の目標値の最小・最大（初期値 20 ms を含む）と、増やした回数・減らした回数も確認できます。これらの統計は新しいセッションの開始時にリセットされます。
- 両方のPCで **Copy diagnostics** を使うと、音声取得または再生スレッドの **MMCSS** 登録状態を確認できます。登録に失敗した場合は通常の優先度で処理を続けます。両側で直近10秒の処理ループの最大開始間隔（Max loop interval）を表示します。送信側では音声取得間隔（Max capture gap）と暗号化後のUDP送信時間（Max UDP send time）、受信側ではデータ到着を確認してからUDP受信関数が戻るまでの時間（Max UDP receive time）の最大値も表示します。受信時間にはパケットの到着待ちや復号時間を含みません。音声取得間隔は250msを超える中断で区切ります。GC collections は現在のセッション中にプロセス全体で発生した世代別のガベージコレクション回数です。各最大値が同じ時刻に発生したとは限りません。
- **Configured buffer** は手動設定値または現在の自動調整の目標値（例 **Auto (25 ms)**）です。再生用に音声を取り出すたびに残量を測り、約1秒ごとに平均を **Queued audio**、最小値と最大値を **Queue min / max** に表示します。**Clock correction** も同じ期間の平均です。これらは送信から再生までの総遅延を示す値ではありません。
- **Underruns** は再生用の音声が不足した回数です。連続した不足を1回と数え、再び音声がたまるまでに補った無音の累計時間を **Inserted silence** に表示します。初回の再生待ちと欠損パケットの無音補完は除外します。受信再開まで音声不足の集計を保留し、受信間隔が250ms以上の場合は保留中の回数と無音時間を除外します。それまでに確定した値は維持します。

## PowerShell

EXE のあるフォルダーで実行し、例のアドレスを受信側の IPv4 アドレスに置き換えます。通常起動と `--tray` ではコンソールが開きません。PowerShell で終了を待つには `| Out-Host` を付け、終了後に `$LASTEXITCODE` を確認します。

### Security Key の管理

設定画面と PowerShell は同じ Windows ユーザーのキーを使います。設定済みの場合は `key status` で登録状態を確認できます。新しく設定する場合は、片方の PC で生成してコピーし、もう片方の PC で `key set` を実行します。

```powershell
# 片方の PC で生成してコピー
.\AudioBridge.exe key generate | Out-Host
.\AudioBridge.exe key copy | Out-Host

# もう片方の PC で貼り付けて保存
.\AudioBridge.exe key set | Out-Host

# どちらの PC でも登録状態を確認可能
.\AudioBridge.exe key status | Out-Host
```

キーは入力内容が隠れるプロンプトに貼り付け、コマンドの引数には書かないでください。既存キーの上書き確認には `YES` と入力します。キーを変更したら、実行中の送受信を再起動してください。

### 送受信と終了

v1.6.0 から、`receive` で `--buffer-ms` を省略すると、設定画面の保存値にかかわらず Auto になります。`--tray` を付けた場合も同じです。`--buffer-ms auto` と明示することもできます。従来の 20 ms 固定で使うには `--buffer-ms 20` を指定してください。Auto のときは `--stats` に現在の目標値が `auto=25ms` のように表示されます。

```powershell
.\AudioBridge.exe receive --port 5000 --stats | Out-Host
```

`send` と `receive` は `--tray` を含め、保存済みのキーが必要です。`check` は localhost で一時キーを使います。

```powershell
# 受信側（20 ms 固定）
.\AudioBridge.exe receive --port 5000 --buffer-ms 20 --stats | Out-Host

# 送信側
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --stats | Out-Host

# デバイスの一覧表示とトレイ常駐の起動例
.\AudioBridge.exe devices | Out-Host
.\AudioBridge.exe receive --port 5000 --tray
.\AudioBridge.exe send --host 192.168.1.20 --port 5000 --tray
```

- `devices` で有効な再生デバイスを一覧表示します。送受信ともに `--device "ID"` でデバイスを固定できます。起動時はコマンドラインの指定を優先し、設定画面で保存するまで既存の設定は変更しません。
- `send` と `receive` は通常、起動情報とエラーを表示します。毎秒の統計を見るには `--stats`、トレイに常駐するには `--tray` を指定します。両者は併用できません。
- `--tray` で起動した後は、端末を閉じても常駐します。常駐中に `--tray` を付けて再度実行すると、設定画面が開きます。新しく指定した引数は適用されません。`--tray` を付けない CLI コマンドは個別に実行できます。
- 終了の案内が表示されたら **Q** または **q** を押します。Enter は不要です。個別の常駐を停止するにはトレイの **Exit** を選びます。
- `.\AudioBridge.exe quit | Out-Host` は同じ Windows セッションで現在のユーザーが起動した **すべての** AudioBridge に終了を要求します。未適用の変更は失われます。

## トラブルシューティング

| 症状 | 確認すること |
| --- | --- |
| TX peak が 0 のまま | 送信側で選択したデバイスから音声を再生します。 |
| TX は動いているが RX packets が 0 | 宛先、共有キー、UDP ポート、現在のネットワークプロファイルの受信許可規則を確認します。 |
| RX peak は上がるが音が出ない | 受信側の出力デバイスと音量ミキサーの AudioBridge を確認します。 |
| 音が途切れる | 受信バッファを増やし、通信が途切れていないか確認します。 |

`--stats` でパケット数とピーク値を確認できます。TX は取得した音声、RX は再生に渡す音声の値です。連続再生中は毎秒約 200 パケットです。

`.\AudioBridge.exe check | Out-Host` は既定の再生先に短いテスト音を出し、取得した音声を localhost 内だけで送受信します。常に統計を表示し、受信した音は再出力しません。最初の 1 秒で TX と RX の peak が上がることを確認してください。2 秒目は通常ほぼ無音です。

`probe` は既定のデバイスでループバック取得と無音再生を順に約 200 ms ずつ実行します。`test` はローカル UDP と合成 PCM を検証し、1 時間相当のクロック補正シミュレーションと各 30 秒分の PCM 波形検証を行います。実際の音質は 2 台の PC で確認してください。

## 音量ミキサー

受信側の Windows 音量ミキサーで、AudioBridge の名前と青い波形アイコンを探すと、受信音量を個別に調整できます。

## 音声と通信仕様

48 kHz / 16 bit 符号付きリトルエンディアン / 2ch。5ms ごとに PCM 960 バイト。認証対象の AB2 ヘッダー 12 バイト、暗号化した PCM 960 バイト、認証タグ 16 バイトの計 988 バイトです。接続時に双方が生成した乱数を HMAC-SHA256 で認証してセッション鍵を導出し、連番を含むヘッダーを GCM の nonce に使います。無音時も定期的に 68 バイトの制御パケットを交換します。音声部分は1.536 Mbps。AudioBridge はサインイン中のユーザーセッションで動作し、Windows サービスはインストールしません。

受信側は短い欠落を無音で補い、遅着や重複したパケットを破棄します。音声がたまりすぎると古い音を捨て、不足すると再びバッファに音声をためます。

### 受信バッファの自動調整

Auto は受信セッションごとに 20 ms から始まり、目標値を 10～80 ms の範囲で調整します。保存されるのは Auto のオン・オフと手動設定値で、調整後の目標値は次のセッションに引き継ぎません。

- **増やすとき**　30 秒以内に 2 回音声が不足すると、目標値を 10 ms 増やします。その後 10 秒間に発生した不足は、次の拡大判定に含めません。
- **減らすとき**　音声不足やパケット欠損がなく再生が 120 秒間続くごとに、目標値を 5 ms 下げます。一度でも目標値が上がると、そのセッションでは以後、縮小に必要な安定時間が毎回 300 秒になります。
- **受信が途切れたとき**　250 ms 以上の中断で、拡大判定用の不足履歴と安定時間をリセットします。同じセッションなら目標値は維持します。

診断に表示される Auto の値は目標値です。実際の再生開始に必要な音声量と速度補正の目標には、次節で説明する下限があります。目標値を下げたときは再生速度を調整して徐々に音声を消費し、変更だけを理由に音声を破棄しません。送信側の動作と通信形式は変わりません。

### クロック差の自動補正

受信側で常時有効です。送信側の設定は不要です。受信キュー量を平滑化し、16タップの窓付きsinc補間で左右同じ速度で読み出します。補間の固定遅延は8フレーム（約0.17ms）。補正範囲は±500ppm（±0.05%）です。通信断、大きなジッターやパケット欠落による音切れは防げません。

短いバッファでは、WASAPIの1回の要求量（最大10msとして計算）に5msを足した量を再生開始の下限とし、補正の目標にはさらに1msの余裕を持たせます。10ms要求なら、設定5msと10msは両方とも最低15msで開始、目標16msです。20ms設定なら目標は20msのままです。実際の開始量はパケット到着や読み出しの単位でも変わります。

`receive --stats` の `buffer` は読み出し後のキュー残量で、総遅延には通信やデバイスの遅延も含まれます。`correction` は消費速度の補正量です。正なら速く、負なら遅く読みます。ネットワークの揺れも反映するため、機器のクロック差そのものではありません。枯渇、セッション変更、過剰蓄積による強制破棄時は補正をリセットします。

## プライバシーポリシー

**Sender** は、選択した再生デバイスから流れる音を、通話音や通知音も含めて取得し、指定した宛先に送信します。Sender で **Start with Windows** を有効にすると、ログイン時に送信が自動で再開します。宛先にホスト名を指定すると、Windows が DNS に問い合わせる場合があります。

**Receiver** は指定した UDP ポートで音声を受信します。音声は暗号化・認証されますが、通信先、通信のタイミング、通信量は見えます。信頼できるネットワークで使い、受信を送信元の PC に限定してください。AudioBridge は音声をメモリ内で一時的に処理し、録音ファイルを保存しません。利用統計やクラッシュレポートを開発者に送信する機能もありません。

モード、宛先、ポート、バッファ設定、デバイス ID、Windows DPAPI でユーザー単位に保護したキーは、変更または削除するまで `%LOCALAPPDATA%\AudioBridge\settings.json` に保存されます。設定画面にはこの PC の IPv4 アドレスが表示され、コピーアイコンを押すと選択したアドレスが Windows のクリップボードに入ります。

## アンインストール

各 PC で AudioBridge.exe のあるフォルダーから PowerShell で実行します。

    .\AudioBridge.exe uninstall

確認画面で **Yes** を選ぶと、現在のユーザーの同じ Windows セッション内で動いている AudioBridge をすべて終了し、自動起動登録と設定ファイルを削除します。設定フォルダーは空の場合だけ削除します。未保存の変更は失われます。10 秒以内に終了を確認できない場合は登録と設定を残します。

完了画面を閉じてから AudioBridge.exe を削除してください。AudioBridge 専用のファイアウォール規則が不要になったら、[対象を確認して削除してください](docs/firewall.md#4-アンインストール後に規則を削除する)。

コマンドが使えない場合は **Start with Windows** をオフにして **OK** を押し、トレイの **Exit** で終了してから EXE と %LOCALAPPDATA%\AudioBridge\settings.json を削除します。

## ビルドとテスト

Windows 11、.NET Framework 4.8.1、PowerShell 7（pwsh）を使用します。PowerShell 7 付属の Roslyn でビルドします。リポジトリのルートから実行してください。

```powershell
.\build.ps1
.\tests\run.ps1
```

- [VERSION](VERSION) の版番号で `dist/x64/AudioBridge.exe` と `dist/arm64/AudioBridge.exe` を作成します。両 ZIP と各 ZIP の SHA-256 を記載した `SHA256SUMS.txt` も `dist/` に出力します。ローカルテストでは OS に合った ZIP を展開して検証します。
- テストは AudioBridge を終了してから実行してください。ローカル UDP、設定保存、トレイ常駐、終了操作を検証します。実行中は他の AudioBridge を起動しないでください。
- [src](src/) に C# ソース、[tests](tests/) にテスト、[assets](assets/) にアイコンがあります。アイコンの再生成には `tools/make-icon.ps1` を使います。テストの出力先は `artifacts/` です。

版番号は `.\AudioBridge.exe --version | Out-Host` で確認できます。開発版は `v1.6.0-dev.1`、`v1.6.0-dev.2` のように検証段階ごとに `VERSION` の末尾を更新します。リリース候補は `-rc.N` を付けます。公開対象は正式版タグだけです。

## GitHub Releases

[GitHub Actions](.github/workflows/release.yml) は `main` への push とプルリクエストで両 ZIP をビルドし、x64 と ARM64 の各 Windows 環境で UDP・PCM・クロック補正をテストします。オーディオデバイスや GUI を使うテストは公開前に手元で実行してください。

[VERSION](VERSION) を `vMAJOR.MINOR.PATCH` 形式で更新し、`docs/releases/vMAJOR.MINOR.PATCH.md` に `## What's new` と `## 日本語` の両セクションを用意します。変更をコミットしてから次のコマンドを実行します。

```powershell
$tag = (Get-Content VERSION -Raw).Trim()
git tag $tag
git push origin main
git push origin $tag
```

タグを push すると公開処理が始まります。GitHub Actions はタグと `VERSION` の一致を確認し、テストに合格した両 ZIP と `SHA256SUMS.txt` を日英のリリースノートとともに公開します。GitHub が生成するソースコードのアーカイブには EXE は含まれません。

## ライセンス

[MIT License](LICENSE)

Copyright (c) 2026 sato-mas

EXE に埋め込まれたライセンス全文は `.\AudioBridge.exe --license | Out-Host` で確認できます。
