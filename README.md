# Equipment Stat Extension

v0.0.45 · Kenshi / Meitou Client 0.57.0 · API 11 · Windows x64

Adds equipment modifiers for 27 skills and attributes, plus special effects such as weather protection and healing rate. Existing ESE equipment mods generally work unchanged.

装備に27種類の能力補正や環境耐性、回復速度などの特殊効果を設定できます。既存のESE対応装備MODは基本的にそのまま使えます。

[FCS guide](For_Mod_Authors/FCS_Guide_EN.md) / [FCS編集ガイド](For_Mod_Authors/FCS_Guide_JA.md)

The 64-field definition is for editors only. Never replace the main Kenshi fcs.def.
同梱の定義は編集者用です。Kenshi本体のfcs.defを上書きしないでください。

## Settings / 設定

Settings → Mods → Lolu_ESE_Meitou. Both switches default to On. Turn off Show (ESE) labels to hide the marker in item, HUD and skill tooltips. Reopen the tooltip after changing the setting. Turn off Use ESE text colors to follow the client’s own tooltip colors in Faithful and Meitou. The default Meitou plate already uses the same green and red for modifier values.

設定 → Mods → Lolu_ESE_Meitou で「(ESE)を表示する」「ESE独自の文字色を使用する」を設定します。初期値は両方ONです。上段をOFFにすると装備説明、HUD、ステータス詳細の補正行から (ESE) 表記が消えます。設定後は説明を開き直してください。下段をOFFにすると、装備説明とHUDの補正行に本体の標準色を使用します。Faithful は元のKenshiに近い表示、Meitou はクライアント独自の表示です。Meitouの標準プレートでは補正値の緑・赤は従来色と同じです。補正計算は変わりません。標準のリセットが使えます。プロファイル内の meitou.user.json の modSettings に、初期値と異なる設定だけを保存します。セーブへの追加はありません。

## Build / ビルド

Install the .NET 11 SDK. Set `$client` to the directory containing the five assemblies listed below. Alternatively, put the five files in a local `lib` directory at the repository root and omit the `-p:MeitouDir` argument.

.NET 11 SDKを使用します。下記5ファイルがあるフォルダを `$client` に指定し、リポジトリ直下で実行します。ルートに `lib` を作成して5ファイルを置いた場合は `-p:MeitouDir` を省略できます。

- 0Harmony.dll
- MeitouClient.dll
- Meitou.Core.dll
- Meitou.Data.dll
- Meitou.Simulation.dll

```powershell
$client = 'D:\Games\MeitouClient'
dotnet build ./src/Lolu_ESE_Meitou.csproj -c Release "-p:MeitouDir=$client"
```

## Automated tests / 自動試験

Use the full Meitou Client 0.57.0 win-x64 directory and .NET SDK 11.0.101. The script builds the plugin, then runs the tests. Test settings stay under tests/Settings/obj.

Meitou Client 0.57.0 win-x64 のフォルダ一式と .NET SDK 11.0.101 を使用します。プラグインをビルドしてから自動試験を行います。試験用の設定は tests/Settings/obj 内に保存します。

```powershell
.\Build-Test.ps1 -MeitouDir $client
```

## Installation / 導入

Copy the entire `artifacts/Lolu_ESE_Meitou` folder into the Kenshi `mods` directory used by Meitou Client and enable `Lolu_ESE_Meitou.mod`. Avoid enabling a second copy from Workshop.

ビルド後に `artifacts/Lolu_ESE_Meitou` をフォルダごとMeitou Clientで使用するKenshiの `mods` にコピーし、`Lolu_ESE_Meitou.mod` を有効にしてください。Workshop版との二重導入は避けてください。

The repository contains source and mod assets. Build the plugin DLL locally. RE_Kenshi is not required.

このリポジトリにはソースとMOD用ファイルを収録しています。DLLはビルドして生成します。RE_Kenshiは不要です。
