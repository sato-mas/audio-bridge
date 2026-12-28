# AudioBridge

[English](README.md) · **日本語**

[![Release](https://img.shields.io/github/v/release/sato-mas/audio-bridge)](https://github.com/sato-mas/audio-bridge/releases/latest)
[![累計ダウンロード数](https://img.shields.io/github/downloads/sato-mas/audio-bridge/total)](https://github.com/sato-mas/audio-bridge/releases)
[![Build](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/sato-mas/audio-bridge/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
[![License: MIT](https://img.shields.io/badge/License-MIT-27864B)](LICENSE)

Windows 11 の PC で再生中の音を、同じ LAN 上の別の PC で聴けます。送信側のスピーカーでも再生は続きます。

**[最新版の AudioBridge.exe をダウンロード](https://github.com/sato-mas/audio-bridge/releases/latest/download/AudioBridge.exe)**

[v1.4.0 の変更点](docs/releases/v1.4.0.md#日本語) · [はじめに](#はじめに)

## 2 台の PC の音を 1 つのヘッドホンで聴く

![PC A の音を LAN 経由で PC B に送り、PC B に接続したヘッドホンで両方の音を聴く構成](docs/images/dual-pc.png)

Dell の対応モニターでは、PBP（Picture-by-Picture）で 2 台の画面を左右に並べたり、PIP（Picture-in-Picture）で片方を小窓に表示したりできます。[Mouse Without Borders](https://learn.microsoft.com/ja-jp/windows/powertoys/mouse-without-borders) を併用すれば、マウスとキーボードも共有できます。

音も一緒に聴くには、ヘッドホンを接続した **PC B を Receiver** に、もう一方の **PC A を Sender** にします。マウスをどちらの画面に移動しても、両方の音が聞こえます。

モニターやキーボードが別々の環境でも使えます。

- **ゲームとボイスチャット**　ゲーム音を Discord が動いている PC に送ります。AudioBridge が転送するのは再生音だけなので、マイクは通話側に接続します。
- **長時間の処理の見守り**　メイン PC で作業しながら、サブ PC のビルドや動画の書き出しの完了音を聞けます。
- **スピーカーの共有**　ケーブルを差し替えずに、ノート PC の音をデスクトップ PC の USB DAC やスピーカーから再生できます。

## 設定画面

| 送信側 · ライト | 受信側 · ダーク |
|:---:|:---:|
| ![送信側の設定画面。宛先は 192.168.1.20、共有キーは非表示](docs/images/sender-light.png) | ![受信側の設定画面。UDP ポートは 5000、共有キーは非表示](docs/images/receiver-dark.png) |

上の例では、右の **Local IP** を左の **Destination** に入力します。どちらのモードでも Windows の配色に追従します。

## 特徴

- 仮想ドライバー不要。両方の PC で同じ EXE を使います。
- WASAPI で再生音を取得し、48 kHz・16 bit のステレオ音声を非圧縮で転送します。
- 受信バッファの調整とクロック差の自動補正に対応します。
- タスクトレイ常駐、ログイン時の自動起動、PowerShell からの操作に対応します。

## はじめに

**両方の PC を同時に更新してください。** このビルドは AES-256-GCM を必須とし、v1.2.0 以前とは通信できません。従来の設定は引き継ぎ、キーが未設定または復号できない場合は通常起動時に設定画面が開きます。

1. [GitHub Releases](https://github.com/sato-mas/audio-bridge/releases) から AudioBridge.exe をダウンロードし、両方の PC に置きます。ソースコードのアーカイブに EXE は含まれません。
2. 受信側で起動し、Receiver とポートを設定します。Local IP に表示された IPv4 アドレスを控えます。Security Key の Generate でキーを生成し、コピーして OK を押します。
3. 送信側で Sender を選び、Destination に受信側の IPv4 アドレスを入力します。同じポートを指定し、Security Key 欄に相手と同じキーを貼り付けて OK を押します。

**信頼できる LAN 内で使用してください。** キーを安全な方法で共有し、クリップボード履歴や同期先にも注意してください。認証には受信側からの UDP 応答が必要です。受信側のファイアウォールでは必要な送信元と UDP ポートだけを許可してください。送信元の通知音や通話音も転送されます。同じ PC の同じデバイスで送受信すると音がループするので避けてください。

各 PC の受信許可規則を確認・制限する場合は、[Windows ファイアウォールの設定手順](docs/firewall.md#日本語)を参照してください。スクリプトの使用は任意です。

## Security Key

キーを生成するのは片方の PC だけです。目のアイコンで表示を切り替え、コピーアイコンで値を取得します。Generate は入力済みの場合に確認を表示し、新しいキーで入力欄を置き換えます。手動入力でも生成でも、Apply または OK で保存し、Cancel で未適用の変更を破棄します。キーは 32 バイトを Base64 にした 44 文字です。キーを知る人は通信に参加できるため、漏えいしたら両方の PC で交換してください。

GUI と CLI は同じ Windows ユーザーのキーを使います。片方で上の 2 行、もう片方で 3 行目を実行します。キーは入力を隠すプロンプトに貼り付け、コマンドの引数には書かないでください。既存キーの上書き確認には `YES` と入力します。CLI で変更したら実行中の送受信を再起動してください。

    .\AudioBridge.exe key generate | Out-Host
    .\AudioBridge.exe key copy | Out-Host
    .\AudioBridge.exe key set | Out-Host
    .\AudioBridge.exe key status | Out-Host

`send` と `receive` は `--tray` を含め登録済みキーが必要です。`check` は一時キーを使用します。

## 音声共有の通知

トレイ常駐・CLI ともに、送信側で起動後初めて認証に成功すると、画面右下に **Audio sharing active** と送信先が 5 秒間表示されます。Windows サインイン時の自動起動も対象です。接続中に Windows のロックを解除したときや、スリープ復帰、送信先・ポート・キーの変更後に接続したときも表示されます。無音からの再生再開や一時的な通信断では再表示されません。

通知音は鳴らず、キーボードのフォーカスも移りません。通知を閉じても音声共有は続きます。共有を止めるには送信側の AudioBridge を終了してください。

## 設定画面で使う

AudioBridge.exe を常用する場所に置いてダブルクリックします。初回は Receiver が選択され、Apply または OK を押すまで通信は始まりません。次回からは保存した設定で常駐します。変更するにはトレイの青いアイコンを右クリックして Settings... を開きます。

- 受信側は Receiver を選びます。Local IP の各行にあるアイコンで IPv4 アドレスだけをコピーできます。アドレスは画面を開くたびに取得します。
- 送信側は Sender を選び、Destination に受信側の IPv4 を指定します。Port は両PCで同じ値を指定してください。
- Device は再生デバイスです。Default Device は既定の再生先に追従します。
- Buffer (ms) は受信側で設定します。ラベルまたは入力欄にマウスを置くと推奨値を表示します。有線LANは10ms、Wi-Fiは20msが目安です。
- Apply は保存して送受信を再開し、OK はさらに画面を閉じます。Cancel は未適用の変更を破棄します。設定は %LOCALAPPDATA%\AudioBridge\settings.json に保存します。
- Start with Windows は初期状態でオフです。有効にすると現在のユーザーのログイン時に起動します（HKCU\Software\Microsoft\Windows\CurrentVersion\Run の AudioBridge）。解除はチェックを外して OK。EXE を移動する場合は移動先で再設定してください。
- コマンドライン指定は起動時に優先され、設定画面で保存するまで保存済み設定を変更しません。

## タスクトレイ常駐

    .\AudioBridge.exe receive --port 5000 --buffer-ms 20 --tray
    .\AudioBridge.exe send --host 192.168.1.20 --port 5000 --tray

どちらかを各PCで実行してください。起動後は端末を閉じても常駐します。タスクバーの隠れているアイコンも確認してください。青い波形アイコンにマウスを合わせると送信先または受信ポートが表示されます。停止するにはアイコンを右クリックして「Exit」を選びます。再接続中はツールチップに「Reconnecting」と表示されます。

トレイに常駐できるのは同じ Windows セッションのユーザーごとに 1 つです。EXE を再度開くか、別のコマンドに `--tray` を付けて起動すると、常駐中の設定画面が開きます。新しく指定した引数は適用されません。`--tray` を付けない CLI コマンドは引き続き個別に実行できます。

トレイアイコンのツールチップと右クリックメニューに送受信の状態が表示されます。

| 表示 | 意味 |
| --- | --- |
| Waiting for receiver | 送信側が認証済みの応答を待っています。 |
| Authentication failed | 認証に失敗しました。両 PC のキーが一致するか確認してください。 |
| Waiting for audio | 最初の音声パケットの送信または受信を待っています。 |
| Sending | 直近 2 秒以内に音声パケットの UDP 送信に成功しました。受信側への到達は確認できません。 |
| Receiving | 直近 2 秒以内に有効な音声パケットを受信しました。 |
| No recent packets | 最後の送信または受信から 2 秒以上経過しました。送信側で音声が再生されていない場合にも表示されることがあります。 |

トレイ常駐と CLI のどちらでも、スリープ復帰時や自分の PC の IP アドレス変更時に、古い音声を破棄して UDP と音声デバイスを開き直します。動作中にソケットや WASAPI でエラーが発生した場合は約 1.5 秒ごとに再試行します。パケットが途絶えただけの場合は受信を待ち、届き次第、自動で再生を再開します。送信先を IP アドレスで指定していて受信側の IP が変わった場合は、送信側の Destination を更新してください。

--stats と --tray は併用できません。統計を見る場合は常駐を終了して --tray を --stats に変更してください。ログイン中のみ動作し、自動起動は Settings... から設定します。

設定画面は Windows のアプリモードとアクセントカラーに追従します。文字の読みやすさに合わせてアクセントカラーの明度を調整します。

## PowerShell での操作

通常起動と --tray はコンソールを開きません。CLI で出力と終了コードを待つ場合は PowerShell で次のように実行してください。

    .\AudioBridge.exe devices | Out-Host
    $LASTEXITCODE
    .\AudioBridge.exe receive --port 5000 --stats | Out-Host

### 送受信と終了方法

    .\AudioBridge.exe receive --port 5000 --stats | Out-Host
    .\AudioBridge.exe send --host 192.168.1.20 --port 5000 | Out-Host

Press Q to quit. が表示されたら Q または q を押します。Enter は不要です。PowerShell がプロンプトに戻っている場合、またはトレイ常駐時は以下を実行してください。

    .\AudioBridge.exe quit | Out-Host

同じ Windows セッションで同じユーザーが起動したすべての AudioBridgeに終了を要求します。送信・受信・トレイ常駐のすべてが対象です。未適用の設定は保存されません。個別の常駐を停止するにはトレイの Exit を使用します。

## 設定と診断

- devices で有効な再生先を表示します。送受信とも末尾に --device "一覧のID" を追加すると固定できます。省略時は既定のマルチメディア再生先に追従します。WASAPI の COM エラー時は再試行します。
- probe は既定デバイスでループバック取得と無音再生を順番に約200msずつ開始します。音質・実音の確認には別途2台必要です。
- test は合成データをローカル UDP で照合します。
- 音切れが多ければ --buffer-ms 40 を試してください。範囲は5～500msで、値は受信開始時の蓄積量です。実際の遅延にはデバイスや通信の時間も加わります。
- 再ビルドは PowerShell で .\build.ps1 を実行します。

## 無音の切り分け

    .\AudioBridge.exe check | Out-Host

既定の再生先に短いテスト音を出し、同じPCのループバック音声を localhost のみに送ります。受信した音は再出力しません。最初の1秒で TX と RX の peak が上がるか確認してください。2秒目は通常ほぼ無音です。

send / receive は通常、起動情報とエラーのみを表示します。毎秒のパケット数と音声のピーク値を確認するには --stats を付けます。

    .\AudioBridge.exe send --host 192.168.1.20 --port 5000 --stats | Out-Host
    .\AudioBridge.exe receive --port 5000 --buffer-ms 20 --stats | Out-Host

check は常に統計を表示します。連続再生中は毎秒約200パケットです。TX は取得音声、RX は再生に渡す音声の値です。TX が正常で RX packets=0 なら宛先 IPv4、ポート、受信ファイアウォールを確認してください。RX peak が上がっている場合は受信側の出力先と音量ミキサーを確認してください。

## 音量ミキサー

受信時は再生セッションに AudioBridge の名前と波形アイコンを設定します。アイコンは実行ファイルに埋め込まれているため、配布時は AudioBridge.exe だけをコピーしてください。デザイン変更時は tools/make-icon.ps1 で ICO を再生成してから build.ps1 を実行します。

## 通信仕様と制限

48 kHz / 16 bit 符号付きリトルエンディアン / 2ch。5ms ごとに PCM 960 バイト。認証対象の AB2 ヘッダー 12 バイト、暗号化した PCM 960 バイト、認証タグ 16 バイトの計 988 バイトです。接続時に双方が生成した乱数を HMAC-SHA256 で認証してセッション鍵を導出し、連番を含むヘッダーを GCM の nonce に使います。無音時も定期的に 68 バイトの制御パケットを交換します。音声部分は1.536 Mbps。短い欠落は無音で補い、遅着と重複を破棄します。過剰蓄積時は古い音を捨て、枯渇時は再蓄積します。受信側でクロック差を自動補正します。Windows Service は含みません。

## クロック差の自動補正

受信側で常時有効です。送信側の設定は不要です。受信キュー量を平滑化し、16タップの窓付きsinc補間で左右同じ速度で読み出します。補間の固定遅延は8フレーム（約0.17ms）。補正範囲は±500ppm（±0.05%）です。通信断、大きなジッターやパケット欠落による音切れは防げません。

短いバッファでは、WASAPIの1回の要求量（最大10msとして計算）に5msを足した量を再生開始の下限とし、補正の目標にはさらに1msの余裕を持たせます。10ms要求なら、設定5msと10msは両方とも最低15msで開始、目標16msです。20ms設定なら目標は20msのままです。実際の開始量はパケット到着や読み出しの単位でも変わります。

receive --stats の buffer は読み出し後のキュー残量で、総遅延ではありません。correction は消費速度の補正量です。正なら速く、負なら遅く読みます。ネットワークの揺れも反映するため、機器のクロック差そのものではありません。枯渇、セッション変更、過剰蓄積による強制破棄時は補正をリセットします。

test では1時間相当の制御シミュレーションと各30秒分のPCM波形検証を行います。

## プライバシーポリシー

**Sender** は、選択した再生デバイスから流れる音を、通話音や通知音も含めて取得し、指定した宛先に送信します。Sender で **Start with Windows** を有効にすると、ログイン時に送信が自動で再開します。宛先にホスト名を指定すると、Windows が DNS に問い合わせる場合があります。

**Receiver** は指定した UDP ポートで音声を受信します。音声は暗号化・認証されますが、通信先や通信量は見えます。信頼できるネットワークで使い、受信を送信元の PC に限定してください。AudioBridge は音声をメモリ内で一時的に処理し、録音ファイルを保存しません。利用統計やクラッシュレポートを開発者に送信する機能もありません。

モード、宛先、ポート、バッファ設定、デバイス ID、Windows DPAPI でユーザー単位に保護したキーは、変更または削除するまで `%LOCALAPPDATA%\AudioBridge\settings.json` に保存されます。設定画面にはこの PC の IPv4 アドレスが表示され、コピーアイコンを押すと選択したアドレスが Windows のクリップボードに入ります。

## アンインストール

各 PC で AudioBridge.exe のあるフォルダーから PowerShell で実行します。

    .\AudioBridge.exe uninstall

確認画面で **Yes** を選ぶと、現在のユーザーの同じ Windows セッション内で動いている AudioBridge をすべて終了し、自動起動登録と設定ファイルを削除します。設定フォルダーは空の場合だけ削除します。未保存の変更は失われます。10 秒以内に終了を確認できない場合は登録と設定を残します。

完了画面を閉じてから AudioBridge.exe を削除してください。AudioBridge 専用のファイアウォール規則が不要になったら、[対象を確認して削除してください](docs/firewall.md#4-アンインストール後に規則を削除する)。

コマンドが使えない場合は **Start with Windows** をオフにして **OK** を押し、トレイの **Exit** で終了してから EXE と %LOCALAPPDATA%\AudioBridge\settings.json を削除します。

## ビルドとテスト

Windows 11 と .NET Framework 4.x の 64 ビット版 C# コンパイラを使用します。PowerShell でリポジトリのルートから実行してください。

~~~powershell
.\build.ps1
.\tests\run.ps1
~~~

- ビルド先は dist/AudioBridge.exe です。ローカルでは VERSION のバージョンを使用します。
- テストは AudioBridge を終了してから実行してください。ローカル UDP、設定保存、トレイ常駐、終了操作を検証します。実行中は他の AudioBridge を起動しないでください。
- src/ に C# ソース、assets/ にアイコン、tools/ にアイコン生成スクリプト、tests/ にテストがあります。テスト用の画像と実行ファイルは artifacts/ に出力します。

## GitHub Releases

main への push とプルリクエストでは Windows 上でビルドし、UDP・PCM・クロック補正をテストします。オーディオデバイスや GUI を使うテストは公開前に手元で実行してください。

リリース時は VERSION を vMAJOR.MINOR.PATCH 形式で更新してコミットし、次のコマンドを実行します。新しいタグを push すると公開が始まります。

~~~powershell
$tag = (Get-Content VERSION -Raw).Trim()
git tag $tag
git push origin main
git push origin $tag
~~~

GitHub Actions はタグから EXE のバージョンを設定し、テストに合格した AudioBridge.exe をリリースに添付します。GitHub が生成するソースコードのアーカイブには EXE は含まれません。

## ライセンス

[MIT License](LICENSE)

Copyright (c) 2026 sato-mas

実行ファイルに含まれるライセンス全文は PowerShell で確認できます。

    .\AudioBridge.exe --license | Out-Host
