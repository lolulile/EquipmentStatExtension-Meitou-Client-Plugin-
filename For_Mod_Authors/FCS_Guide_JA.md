# ESE 装備MOD制作ガイド

RE_Kenshi版 0.0.147 ／ Meitou版 0.0.42（Meitou 0.57.0）

プレイするだけなら定義の手動導入は不要です。編集する人は、実際にFCSを起動するKenshiフォルダで作業します。Steam版で編集してMeitouでテストする場合も、作成する装備MODは1つです。

## 1. FCSに項目を表示する

**同梱の For_Mod_Authors/fcs.def は追加定義です。Kenshi直下の fcs.def に上書きしないでください。**

- すでにRE版で項目が表示されている場合は、その環境を共用します。古い定義は FCS_Fields.csv と照合し、不足項目を確認します。同じ定義を2か所に置かないでください。
- FCS Extendedを使う場合はFCSを閉じ、編集環境のローカル mods 内のESEフォルダに fcs.def を1つ置きます。例は mods/Lolu_ESE_Meitou/fcs.def です。Workshopのダウンロード先や別のKenshi環境には自動反映されません。
- 標準FCSの場合は元の定義をバックアップします。テキストエディタで共通の6種類のセクションとその項目を統合し、CROSSBOW の damage に armour penetration を1回だけ追加します。既存の他MODの定義と文字コードを維持します。旧 ESE Crossbow Damage に同じキーがあれば重複を避けて移動します。整合性チェック後は再確認してください。


## 2. 装備を編集する

1. FCSを開き、自作MODを編集対象（ACTIVE）にします。元装備が別MODにある場合はそれも読み込みます。
2. 装備を開き、項目が見えなければ右上の […] から Add Missing Fields（版により Add Missing Field）を選びます。
3. 例としてバックパックに ese strength mult = 1.2 と ese strength bonus = -2 を設定します。ほかの補正がなければ筋力20は22になります。倍率は積、固定値は和で、倍率の後に固定値を適用します。
4. 保存して開き直し、値が残っていることを確認します。定義のない環境で Cleanup の Remove deprecated fields を実行すると独自項目が消えるおそれがあります。
5. 自作MODを実行環境で有効にし、対応するESEを読み込んで装備・解除を比較します。一般プレイヤーには対応するランタイムを案内してください。

## 3. 値の早見表

共通63項目は ARMOUR、WEAPON、CROSSBOW、CONTAINER、ITEM、LIMB_REPLACEMENT が対象です。ITEMはベルト装備など実際に装着できるものに使います。キー一覧と初期値は FCS_Fields.csv を参照してください。

- 27能力の bonus は0、mult は1が補正なしです。旧 strength add と dexterity add は読み取り互換用です。新規作成時は bonus を使用します。
- 空腹・回復・屋内戦闘速度は1が補正なしです。空腹は負倍率で回復します。屋内戦闘速度はクロスボウの装填を速めません。
- 暗闇ペナルティ軽減とクリティカル率は0が補正なし、0.25で25%です。
- 4種類の環境耐性は -1 で元の値、0 でその耐性を除去、0.3 で30%に置換します。
- CROSSBOWだけの64番目のキーは damage 内の armour penetration です。0が補正なし、0.2でハープーン耐性を20%減らします。負値も使えます。
