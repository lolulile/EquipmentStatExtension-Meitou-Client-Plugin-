# Equipment Stat Extension

v0.0.42 · Kenshi / Meitou Client 0.57.0 · API 11 · Windows x64

Adds equipment modifiers for 27 skills and attributes, plus special effects such as weather protection and healing rate. Existing ESE equipment mods generally work unchanged.

装備に27種類の能力補正や環境耐性、回復速度などの特殊効果を設定できます。既存のESE対応装備MODは基本的にそのまま使えます。

[FCS guide](For_Mod_Authors/FCS_Guide_EN.md) / [FCS編集ガイド](For_Mod_Authors/FCS_Guide_JA.md)

The 64-field definition is for editors only. Never replace the main Kenshi fcs.def.
同梱の定義は編集者用です。Kenshi本体のfcs.defを上書きしないでください。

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

## Installation / 導入

Copy the entire `artifacts/Lolu_ESE_Meitou` folder into the Kenshi `mods` directory used by Meitou Client and enable `Lolu_ESE_Meitou.mod`. Avoid enabling a second copy from Workshop.

ビルド後に `artifacts/Lolu_ESE_Meitou` をフォルダごとMeitou Clientで使用するKenshiの `mods` にコピーし、`Lolu_ESE_Meitou.mod` を有効にしてください。Workshop版との二重導入は避けてください。

The repository contains source and mod assets. Build the plugin DLL locally. RE_Kenshi is not required.

このリポジトリにはソースとMOD用ファイルを収録しています。DLLはビルドして生成します。RE_Kenshiは不要です。
