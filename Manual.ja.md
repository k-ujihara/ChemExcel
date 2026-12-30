# CDK-Excel と RDKit-Excel の使い方

[English](Manual.md) | 日本語

2 つのデスクトップ版アドインのインストール方法と使い方です。すべての関数は [CDK-Functions.md](CDK-Functions.md) と [RDKit-Functions.md](RDKit-Functions.md)(どちらも英語)にあります。Web アドインには[専用のページ](RDKit-Web/README.ja.md)があります。

- [インストール](#インストール)
- [はじめに](#はじめに)
- [うまく動かないとき](#うまく動かないとき)
- [分子の形をそろえる](#分子の形をそろえる)
- [部分構造](#部分構造)
- [部分電荷](#部分電荷)
- [分子量の内訳](#分子量の内訳)
- [測定した質量から組成を求める](#測定した質量から組成を求める)
- [化合物群の骨格](#化合物群の骨格)
- [追う価値の低い化合物](#追う価値の低い化合物)
- [三次元構造](#三次元構造)
- [反応](#反応)
- [構造の描画](#構造の描画)
- [マクロから使う](#マクロから使う)
- [SD ファイルの読み込み](#sd-ファイルの読み込み)

## インストール

CDK-Excel か RDKit-Excel のインストーラー、または両方を実行して、Excel を起動します。バージョンは `CDK-Excel-1.0.1.msi` のようにファイル名に入っていて、インストーラーのウィンドウのタイトルにも表示されます。コンピューター全体へのインストールになるので、管理者権限が必要です。2 つのインストーラーは[リリースのページ](https://github.com/k-ujihara/ChemExcel/releases/latest)からダウンロードできます。自分でビルドする方法は [Building.ja.md](Building.ja.md) にあります。

必要なのは、64 ビット版の Windows、Excel(64 ビット版または 32 ビット版)、そして [Microsoft Visual Studio 2010 Tools for Office Runtime](https://learn.microsoft.com/en-us/visualstudio/vsto/visual-studio-tools-for-office-runtime-installation-scenarios) です。Windows のビット数と Office Runtime の有無はインストーラーが確認し、足りなければメッセージを出して中止します。Office Runtime は先に Microsoft から入手してインストールし、その後でインストーラーをもう一度実行してください。どちらの Excel でも、使うインストーラーは同じです。

アンインストールせずに無効にするには、**ファイル** → **オプション** → **アドイン** → **管理: COM アドイン** → **設定…** でチェックを外します。削除するには、Windows の設定の **インストールされているアプリ** を使います。ワークシート関数とツールキットも一緒に削除されます。

## はじめに

`CDK_`、`OPSIN_`、`RDKit_`、`Openclatura_` のどれかで始まる数式をセルに入力します。

| 数式 | 結果 | |
| ---- | ---- | ---- |
| `=CDK_XLogP("c1ccccc1C")` | 2.459 | トルエンの XLogP |
| `=CDK_ECFP4("c1ccccc1C")` | 0000…0000 | トルエンの ECFP4 |
| `=CDK_InChI("c1ccccc1C")` | `InChI=1S/C7H8/c1-7-5-3-2-4-6-7/h2-6H,1H3` | トルエンの InChI |
| `=CDK_Tanimoto(CDK_ECFP4("c1ccccc1"), CDK_ECFP4("c1(Cl)ccc(C)cc1"))` | 0.067 | ベンゼンと 4-クロロトルエンの類似度 |
| `=OPSIN_ParseToSmiles("toluene")` | `CC1=CC=CC=C1` | 名称から構造への変換 |
| `=OPSIN_ParseToInChIKey("benzene")` | UHOVQNZJYSORNB-UHFFFAOYSA-N | ベンゼンの InChIKey |
| `=RDKit_MACCSKeysFingerprint("c1ccccc1C")` | 0000…1010 | トルエンの MACCS フィンガープリント |
| `=RDKit_Smiles("c1c(C)cccc1")` | `Cc1ccccc1` | トルエンの正規化 SMILES |
| `=RDKit_Smiles("c1ccccc1", , TRUE)` | `C1=CC=CC=C1` | ベンゼンのケクレ形 SMILES |
| `=RDKit_MolBlock("c1ccccc1C")` | `RDKit … M  END` | トルエンの MOL ブロック |
| `=Openclatura_IUPACName("CC(=O)Nc1ccccc1")` | `N-phenylacetamide` | 構造から IUPAC 名への変換 |

分子を受け取る数式には、SMILES、InChI、CML、MOL ブロックのどれでも渡せます。そのため、ある数式の結果を別の数式の入力にできます。CDK-Excel と RDKit-Excel は、互いの結果も読めます。

RDKit-Excel の `Openclatura_IUPACName` は、まれに誤った名称を返します。使う前に確かめてください。確かめ方と、名称を付けられない構造は [RDKit-Functions.md](RDKit-Functions.md#names-openclatura)(英語)にあります。

分子ではないものを渡すと `#VALUE!` になります。その分子については答えられない場合、たとえば座標のない構造に形状の記述子を求めた場合は `#N/A` になります。

セルに入るのは 32,767 文字までで、Excel はそれより長い答えを何も知らせずに途中で切ってしまいます。そのため、長すぎる答えの代わりに `#TOO LONG: 40,123 characters; a cell holds 32,767` のような警告を表示します。そのセルをアドインの関数に渡すと、同じ警告がそのまま返るので、最後のセルでも理由がわかります。警告は文字列で、Excel のエラー値ではないので、`ISERROR` では見つからず、範囲を渡した `AVERAGE` や `SUM` では除外されます。見つけるには `=LEFT(A1,9)="#TOO LONG"` を使います。

複数の値を持つ記述子は、1 つのセルに JSON 配列で返します。

```
=CDK_KappaShapeIndices("c1ccccc1C")  →  [5.14285714285714,2.34375,1.5]
=CDK_WienerNumbers("c1ccccc1C")      →  [42,5]
```

値を隣のセルに展開するには、`CDK_Spill` か `RDKit_Spill` に渡します。

```
=CDK_Spill(CDK_WienerNumbers("c1ccccc1C"))     →  42  5          2 つのセル
=CDK_Spill(CDK_WHIM(B2), TRUE)                 →  行ではなく列に展開
```

2 番目の引数を指定すると、単純なリストが縦に並びます。WHIM の 114 個の値にはこちらが向いています。横に並べると、とても読めません。

リストのリストは表になり、内側のリストが 1 行になります。範囲は長方形でなければならないので、短い行は空白で埋めます。ゼロで埋めないのは、本物の数値と一緒に数えられたり平均されたりするからです。

```
=CDK_Spill("[[1,2],[3,4,5,6]]")      1 | 2 |   |
                                     3 | 4 | 5 | 6
```

スピルには Excel 365 が必要です。古い Excel の場合や、配列から値を 1 つだけ取り出す場合は、文字列を分割します。

```
=INDEX(TEXTSPLIT(SUBSTITUTE(SUBSTITUTE(A1,"[",""),"]",""),","),1,2)
```

ツールキットが求められなかった値は、配列の中で `null` になります。BCUT の値が 1 つだけ欲しいときは、リストから切り出さなくても `CDK_BCUTWithIndex` で直接求められます。

どの関数も名前で呼び出せます。関数名をセルから取るときに使います。`=CDK("XLogP", "c1ccccc1C")` と `=CDK_XLogP("c1ccccc1C")` は同じ意味で、`=RDKit(A1, B1)` は A1 に書かれた関数を呼び出します。

## うまく動かないとき

`=CDK_Diagnostics()` と `=RDKit_Diagnostics()` は、読み込まれている関数の数、応答しているツールキットのバージョン、問題があればその内容を返します。リボンの **Status** でも同じことが分かり、アドインの記録が残るファイルの場所も表示されます。場所は `%LOCALAPPDATA%\CDK-Excel\log.txt` または `%LOCALAPPDATA%\RDKit-Excel\log.txt` です。1 MB になると、前の `log.old.txt` を置き換える形で名前を変え、新しいファイルに書き始めます。設定は `%APPDATA%\CDK-Excel\settings.json` と、RDKit 側の同様のファイルにあります。削除すると、そのアドインは既定の設定に戻ります。

10 秒たっても答えが出ない関数は打ち切られ、セルに `#ERROR: RDKit_EmbedMolecule was stopped after 10 seconds.` のように表示されます。ほかのセルは通常どおり計算されます。時間を変えるには、リボンの **Preferences** を押して **Seconds allowed per function** を変更します。0 にすると無制限になります。変更はすぐに有効になり、シートに時間切れのセルがあれば、計算し直すかどうかを確認します。上限は CDK-Excel と RDKit-Excel で別々です。上限を変えるか Excel を閉じるまで、打ち切ったことは記憶されます。そのため、シートを再計算しても待たされませんが、計算のやり直しもしません。

## 分子の形をそろえる

同じ物質でも、塩か酸か、電荷があるか中性か、どの互変異性体かによって、2 つのセルの構造が違って描かれていることがあります。構造をキーにして 2 つの表を突き合わせると、そうした組はすべて漏れてしまいます。次の関数は、分子を先に決まった形にそろえます。

| 数式 | 結果 |
| ---- | ---- |
| `=RDKit_LargestFragment("[Na+].CC(=O)[O-]")` | `CC(=O)[O-]` |
| `=RDKit_Uncharge("CC[NH3+]")` | `CCN` |
| `=RDKit_ChargeParent("[Na+].CC(=O)[O-]")` | `CC(=O)O` |
| `=RDKit_CanonicalTautomer("CC(=O)CC(=O)C")` | `CC(=O)CC(C)=O` |
| `=RDKit_IsotopeParent("[13CH4]")` | `C` |
| `=RDKit_StereoParent("C[C@H](F)Cl")` | `CC(F)Cl` |
| `=RDKit_SuperParent("[Na+].CC(=O)[O-]")` | `CC(=O)O` |

ほかに `RDKit_Cleanup`、`RDKit_Normalize`、`RDKit_Reionize`、`RDKit_DisconnectMetals`、`RDKit_FragmentParent`、`RDKit_TautomerParent` もあります。**SuperParent** はこれらをまとめて行うもので、突き合わせのキーにはたいていこれが適しています。どの関数も渡されたのと同じ表記で返すので、SMILES の列は SMILES の列のままです。

CDK にも同様の関数が 8 つあります。`CDK_LargestFragment`、`CDK_Uncharge`、`CDK_IsotopeParent`、`CDK_StereoParent`、`CDK_CanonicalTautomer`、`CDK_ChargeParent`、`CDK_TautomerParent`、`CDK_SuperParent` です。これらも、渡されたのと同じ表記で返します。

RDKit の関数のうち 2 つは、CDK に対応するものがありません。作り忘れではなく、特殊な描き方の官能基を書き換える機能が CDK にないため、`CDK_Normalize` と `CDK_Cleanup` は用意していません。また、CDK の互変異性体の生成は InChI を経由します。InChI は混合物を受け付けず、電荷を持つ分子では結果が意味をなさなくなるので、`CDK_CanonicalTautomer` はどちらも答えずに拒否します。メッセージには代わりに使う関数が示されます。たいていは、先に中和を行う `CDK_SuperParent` です。

両方のツールキットが答えられる場合、結果はほぼ一致します。`CDK_Uncharge` は意図的に合わせてあります。酢酸イオンだけなら酢酸になり、酢酸ナトリウムはそのまま残ります。ナトリウムには外せる水素がなく、酢酸イオンだけを中和すると、釣り合う相手のない電荷が残るからです。食い違いやすいのは正規の互変異性体で、どれを選ぶかはツールキットごとに違います。

## 部分構造

- `=RDKit_HasSubstructMatch("CC(C)CCCC(C)C1CCC2C1(CCC3C2CC=C4C3(CCC(C4)O)C)C", "C1CCCCC1")` → TRUE
- `=RDKit_HasSubstructMatch("CC(C)CCCC(C)C1CCC2C1(CCC3C2CC=C4C3(CCC(C4)O)C)C", "c1ccccc1")` → FALSE

CDK でも同じ 2 つのことを調べられます。SMARTS の解釈はツールキットによって違うので、結果が食い違うときは両方で確かめられます。

- `=CDK_HasSubstructMatch("CC(C)Cc1ccc(cc1)C(C)C(=O)O", "c1ccccc1")` → TRUE
- `=CDK_CountSubstructMatches("CC(C)Cc1ccc(cc1)C(C)C(=O)O", "[CH3]")` → 3

対称性による重複は、指定しない限り 1 回と数えます。ベンゼン環は、回転と鏡映で自分自身に 12 通りに重なります。

- `=CDK_CountSubstructMatches("c1ccccc1", "c1ccccc1")` → 1
- `=CDK_CountSubstructMatches("c1ccccc1", "c1ccccc1", FALSE)` → 12

## 部分電荷

Gasteiger-Marsili 電荷を、列でよく使う 4 つの数値にまとめたものです。

```
=CDK_MaxPartialCharge("CC(=O)O")      →   0.25572     カルボニル炭素
=CDK_MinPartialCharge("CC(=O)O")      →  -0.33174     カルボニル酸素
=CDK_MaxAbsPartialCharge("CC(=O)O")   →   0.33174     符号を無視
=CDK_MinAbsPartialCharge("CC(=O)O")   →   0.02158
```

RDKit-Excel にも同じ名前の関数が 4 つあります。**両者の数値は比較できません。** CDK は水素にも電荷を割り当てますが、RDKit は割り当てません。それ以外にも実装の違いがあります。

| 酢酸 | CDK | RDKit |
|---|---|---|
| `MaxPartialCharge` | +0.25572 | +0.29968 |
| `MinPartialCharge` | -0.33174 | -0.48143 |

どちらもそれ自体では一貫しているので、化合物群の順位付けにはどちらも使えます。ただし、2 つの列を並べて比べないでください。

CDK 側では水素を明示的に付ける必要があります。電荷は結合に沿って移動するので、隣の原子に付いた数でしかない水素には行き場がないからです。暗黙の水素のままでは、ベンゼンは 6 個の炭素がどれもちょうどゼロになります。

この方法が対応しているのは有機化合物の元素です。ナトリウム塩は、測定値と紛らわしいゼロを返すのではなく、元素名を示して拒否します。

## 分子量の内訳

`CDK_WeightOfElement` は、分子量を元素ごとに分けます。

```
=CDK_WeightOfElement(A1, "C")   →  156.13962      イブプロフェン、C13H18O2
=CDK_WeightOfElement(A1, "H")   →   18.14292
=CDK_WeightOfElement(A1, "O")   →   31.99880
=CDK_WeightOfElement(A1, "N")   →    0           含まれない
```

合計は `CDK_MolecularWeight` とぴったり一致します。水素を 1.008 で計算するという安直な方法ではこうならず、水素が 18 個もあると目に見えるずれになります。

## 測定した質量から組成を求める

質量分析で得られるのは 1 つの数値です。次の関数は、その数値になりうる組成を近い順に返します。

```
=CDK_FormulaFromMass(206.1307, "5ppm")            →  C13H18O2
=CDK_FormulasFromMass(206.1307, "0.005")          →  ["C13H18O2","C6H18N6S", …]
=CDK_FormulasFromMass(206.1307, 0.01, "C20H30O5") →  ["C13H18O2"]
=CDK_MassOfFormula("C13H18O2")                    →  206.1307
```

許容誤差はダルトン単位で指定するか、装置の精度と同じように `"5ppm"` と書きます。既定値は 0.005 です。

3 番目の引数では、使ってよい元素と、必要ならその上限の数を指定します。既定の `"CHNOPS"` では、どの元素も質量が許す限りいくつでも使えます。`"C20H30O5"` のように上限を付けると、候補の一覧が 1 つの答えに絞られます。一覧を短くするには、許容誤差を狭めるより元素を絞るほうが効果的です。

一覧は JSON なので、`CDK_Spill` で隣のセルに展開できます。

```
=CDK_Spill(CDK_FormulasFromMass(206.1307, "0.005"), TRUE)   →  9 行
```

2 つのアドインは、同じ答えを同じ順に返します。CDK には組成を列挙する機能がありますが、RDKit にはないので、RDKit 側ではアドインが列挙しています。ただし、計算に使う質量と原子価は RDKit の周期表から取っていて、アドインに写した表は使っていません。

### 計算上の候補より少なくなる理由

原子を数えるだけの検索では、`C13H18O2` と並んで `C5H145` も候補になります。どちらも質量は 206.13 です。しかし、5 個の炭素に 145 個の水素は付きません。そこで、返す前にすべての候補を、原子が作れる結合の数、つまり環と二重結合の数(不飽和度)で確かめています。負の値は、残りの部分が支えられる数より水素が多いことを意味し、半整数は不対電子があることを意味します。どちらも、試料として手元にあるはずのないものです。CHNOPS で ±0.005 の場合、60 個の候補が 9 個に減ります。

そのため、78.9183 の臭素原子 1 個には答えが返りません。不対電子を 1 つ持つ単独の原子はラジカルで、化合物ではないからです。79.9262 の HBr は見つかります。

## 化合物群の骨格

Murcko 骨格は、分子から外側に付いているものをすべて取り除き、環とそれをつなぐ鎖だけを残したものです。骨格の列を作ると、化合物群をグループに分けられます。

```
=CDK_MurckoScaffold("CC(C)Cc1ccc(cc1)C(C)C(=O)O")   →  C1=CC=CC=C1
=CDK_MurckoScaffold("CC(=O)Nc1ccc(O)cc1")           →  C1=CC=CC=C1    同じ骨格
=RDKit_MurckoScaffold("CC(C)Cc1ccc(cc1)C(C)C(=O)O") →  c1ccccc1
```

`CDK_GenericScaffold` と `RDKit_GenericScaffold` は、さらに大まかな分け方をします。すべての原子を炭素に、すべての結合を単結合にするので、残るのは形だけです。ピリジンとベンゼンは同じ文字列になります。このほうが傾向が見えやすいこともあります。

環のない分子には骨格がなく、結果は空白ではなく `#N/A` になります。失敗ではなく、該当するものがないという意味です。

どちらかを選ぶ前に、ツールキットの違いを 2 つ知っておいてください。

- RDKit は芳香環を `c1ccccc1` と書き、立体化学を残します。CDK はケクレ形の `C1=CC=CC=C1` で書き、立体化学を落とします。どちらもそれ自体では一貫しているのでグループ分けのキーに使えますが、2 つの列を直接比べないでください。
- CDK の骨格では、環から外に出る二重結合がなくなります。多くの分子では影響ありませんが、環がその結合を必要としていた場合は、原子価の満たされない原子が角括弧付きで残ります。カフェインは `[N]1C=NC2=C1[CH][N][CH][N]2` になります。キーとしては使えますが、描ける構造ではありません。RDKit は二重結合を残し、`O=c1[nH]c(=O)c2[nH]cnc2[nH]1` を返します。

GenericScaffold のほうは、違いの元になるものが単純化で消えるため、ツールキット間で一致することが多くなります。

## 追う価値の低い化合物

ヒットしても追いかけないほうがよいとされる部分構造の、公開されている一覧です。どのアッセイでも反応が出る色素やレドックスサイクラー、タンパク質に結合せずに反応してしまう基、スクリーニング用のライブラリに入れたくないものなどがあります。

```
=RDKit_HasStructuralAlert("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1")           →  TRUE
=RDKit_StructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1")             →  ["catechol_A(92)"]
=RDKit_StructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1", "BRENK")    →  ["catechol","Michael_acceptor_1"]
=RDKit_HasStructuralAlert("CC(C)Cc1ccc(cc1)C(C)C(=O)O")               →  FALSE
=RDKit_CountStructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1", "ALL") →  11
```

既定は PAINS です。ほかに `PAINS_A`、`PAINS_B`、`PAINS_C`、`BRENK`、`NIH`、`ZINC`、`CHEMBL`、9 つの `CHEMBL_` のセットと、全部をまとめた `ALL` があります。大文字と小文字は区別しません。存在しない名前を指定すると `#VALUE!` になり、使える名前の一覧が示されます。

一致したからといって、それで結論が出るわけではなく、よく調べるべきだという意味です。市販されている化合物にも一致するものは多く、上のカテコールの例のように、セットによって結果も違います。`RDKit_StructuralAlerts` が、一致したかどうかではなく名前を返すのはそのためです。「カテコール」と「ハロゲン化アルキル」では、検討する内容が違います。

## 三次元構造

CDK の記述子のうち 5 つは座標を必要とします。SMILES には座標がないので、作らない限り `#N/A` になります。`CDK_Generate3D` は座標を作り、ほかの関数に渡せる MOL ブロックを返します。

```
=CDK_WHIM("CC(C)Cc1ccc(cc1)C(C)C(=O)O")                   →  #N/A
=CDK_WHIM(CDK_Generate3D("CC(C)Cc1ccc(cc1)C(C)C(=O)O"))   →  [1.02411248488565,1.59591930821695,…]
```

残りは `CDK_CPSA`、`CDK_GravitationalIndex`、`CDK_MomentOfInertia`、`CDK_LengthOverBreadth` です。普通の大きさの分子でも、座標を作るには零コンマ数秒かかります。記述子が黙って作るのではなく、別の関数にしているのはそのためです。列全体で使うときは、MOL ブロックを専用のセルに置いて記述子から参照すれば、作るのは 1 回で済みます。

RDKit も同じで、`CDK_Generate3D` の代わりに `RDKit_EmbedMolecule` を使います。

```
=RDKit_EmbedMolecule("CC(C)Cc1ccc(cc1)C(C)C(=O)O")   B1 に入れる MOL ブロック
=RDKit_MMFFOptimize(B1)         →  最適化した構造(B2 に入れる)
=RDKit_WHIM(B2)                 →  [9.691,1.563,1.421,…]     114 個の値
=RDKit_WHIM(B2, 2)              →  1.563                     2 番目だけ
=RDKit_RadiusOfGyration(B2)     →  3.19
```

ディスタンスジオメトリーで得られるのは出発点にすぎないので、何かを測る前に最適化してください。`RDKit_MMFFOptimize` は MMFF を、`RDKit_UFFOptimize` は UFF を使います。有機分子には MMFF のほうが適していて、UFF はより多くの元素に対応しています。MMFF が受け付けない分子には、たいてい UFF が使えます。どちらもステップ数を指定できます。収束しなかったときは、途中の構造を返さずにそのことを知らせます。`RDKit_EmbedMolecule` の 3 番目の引数を `TRUE` にすると、最適化まで一度に行うので、セルを 1 つ減らせます。

大きな分子では、最初の試行が失敗することがよくあります。その場合、`RDKit_EmbedMolecule` はランダムな初期座標でやり直すので、時間はおよそ 2 倍になります。数百原子で数秒から十数秒、それより大きいとはるかに長くかかります。既定の上限の 10 秒を超えると打ち切られるので、必要ならリボンの **Preferences** で延ばしてください。それでも失敗すると、セルに `#ERROR: No 3D coordinates could be generated for this molecule.` と表示し、そのセルを渡した関数も同じ文を返します。`#TOO LONG` と同じく文字列なので、`ISERROR` では見つかりません。見つけるには `=LEFT(A1,7)="#ERROR:"` を使います。

MMFF は 2 種類あり、3 番目の引数で選べます。

```
=RDKit_MMFFOptimize(B1)                   →  MMFF94(既定)
=RDKit_MMFFOptimize(B1, 500, "MMFF94s")   →  MMFF94s
=RDKit_EmbedMolecule(A1, , TRUE, "MMFF94s")  1 つのセルで最適化まで行う
```

MMFF94s は "static" 版で、非局在化した三配位の窒素を平面に保つパラメーターになっています。通常の MMFF94 では、この窒素がピラミッド形になることがあります。そうした窒素のない分子では、両者は完全に一致します。アミドやアニリンでは原子の位置が 0.2 から 0.5 Å ずれるので、構造から測る値にも影響します。

| | MMFF94 と MMFF94s の差 |
|---|---|
| イブプロフェン | 同一 |
| アセトアニリド | 0.42 Å |
| アニリン | 0.35 Å |
| N,N-ジメチルアニリン | 0.33 Å |

既定は MMFF94 のままなので、この引数ができる前に作ったシートの数値は変わりません。

RDKit は CDK よりはるかに多くの数値を返し、`RDKit_GETAWAY` だけで 273 個あります。そこで、複数の値を返す 5 つの関数では、1 から数える番号を指定して値を 1 つだけ取り出せます。単独の値を返すのは、`RDKit_PMI1` から `RDKit_PMI3`、`RDKit_NPR1`、`RDKit_NPR2`、`RDKit_RadiusOfGyration`、`RDKit_Asphericity`、`RDKit_Eccentricity`、`RDKit_SpherocityIndex`、`RDKit_InertialShapeFactor`、`RDKit_PBF` です。

## 反応

- `=RDKit_RunReactionSmiles("[C:1]>>[C:1]C", "Cc1ccccc1")` → `CCc1ccccc1`
- `=RDKit_RunReactionSmiles("[c:1][Cl:2].[C:3]B>>[c:1][C:3]", "c1ccccc1Cl.BCCCC")` → `CCCCc1ccccc1`

CDK では、分子に SMIRKS を適用できます。一致した箇所をすべて書き換え、1 つの生成物として返します。

- `=CDK_ApplySmirks("BrCCBr", "[Br:1]>>[Cl:1]")` → `ClCCCl`
- `=CDK_ApplySmirks("Cc1ccccc1", "[C;H3:1]>>[C;H2:1]C")` → `C(C1=CC=CC=C1)C`
- `=CDK_ApplySmirks("CC", "[Br:1]>>[Cl:1]")` → #N/A

`CDK_SmirksProducts` は、一致した箇所を 1 つずつ書き換え、それぞれの生成物を一覧で返します。一覧は JSON なので、`CDK_Spill` で隣のセルに展開できます。

- `=CDK_SmirksProducts("BrCC(C)Br", "[Br:1]>>[Cl:1]")` → `["ClCC(C)Br","BrCC(C)Cl"]`

対称で等価な箇所も別々に書き換えるので、同じ構造が重複して並ぶことがあります。

水素の数は SMIRKS に書いたとおりになり、自動では調整されません。結合が増減する原子には、変化後の水素の数を書いてください。トルエンに `[C:1]>>[C:1]C` を適用すると、隣接原子が 2 つになった炭素に水素が 3 つ残り、`[CH3](C1=CC=CC=C1)C` のようになります。`[C;H3:1]>>[C;H2:1]C` と書けばエチルベンゼンになります。

省略できる第 3 引数に `"RDKIT"` を指定すると、SMIRKS を RDKit と同じように解釈し、水素の数も計算し直します。どちらの関数でも使えます。

- `=CDK_ApplySmirks("Cc1ccccc1", "[C:1]>>[C:1]C", "RDKIT")` → `C(C1=CC=CC=C1)C`

ほかに `"DAYLIGHT"` も指定できます。CDK のオプション名をカンマ区切りで並べることもでき、たとえば `"RECOMPUTE_HYDROGENS"` なら水素の再計算だけを行います。

## 構造の描画

セルを選び、アドインのリボンタブで **Draw** を押します。**Redraw** は、シートのすべての画像を、今のセルの内容で描き直します。セルや設定を変えた後に押してください。**Hide** は画像を隠し、**Show** は再び表示します。どちらも画像を削除することはありません。

**Preferences** では、画像の形式と色、関数 1 つにかけられる時間を選びます。ツールキットを選ぶ設定はなくなりました。CDK-Excel は CDK で、RDKit-Excel は RDKit で描きます。アドインを 2 つに分けたのはそのためです。

## マクロから使う

リボンでできることは、すべて VBA からもできます。数式で列を埋めた後、続けて構造を描くブックも作れます。

```vba
With Application.COMAddIns("CDK-ExcelAddIn").Object
    Range("A1:A100").Select
    .DrawStructures
    .ImportSdf "C:\data\library.sdf"
End With
```

メソッドは `DrawStructures`、`RedrawStructures`、`ShowStructures`、`HideStructures`、`ImportSdf` です。呼び出す前に確認しておくとよいプロパティが 2 つあり、`FunctionsLoaded` と `ToolkitIsRunning` です。もう一方のアドインには `RDKit-ExcelAddIn` を使います。この名前は、`.msi` でインストールした場合も、自分でビルドした場合も同じです。

## SD ファイルの読み込み

**Import SD file** を押して、ファイルを選びます。新しいシートに 1 レコード 1 行で読み込まれ、タイトルの列、MOL ブロックの列、CXSMILES の列、データ項目ごとの列ができます。レコードは 1 件ずつ読むので、大きなファイルも取り込め、時間のかかる取り込みは途中で止められます。

CXSMILES は、ファイルにある構造をそのまま表したものです。ファイルに描かれている水素は CXSMILES にも残り、サニタイズもしないので、電荷、結合、通常と異なる価数は変わりません。そのため、同じ分子に対する `RDKit_Smiles` や `CDK_SMILES` の答えとは異なることがあります。どの不斉中心がラセミかなど、通常の SMILES で表せない情報は、`C[C@H](N)C(=O)O |&1:1|` のように縦棒の間に付きます。座標は含めません。CXSMILES を書けない場合、セルは空になります。

MOL ブロック、CXSMILES、データ項目が長すぎてセルに入らない場合は、関数の答えと同じ `#TOO LONG` の警告に置き換わります。そのレコードの残りの項目は通常どおり読み込まれます。
