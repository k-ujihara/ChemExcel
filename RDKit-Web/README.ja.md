# RDKit-Web: インストールせずに Excel で RDKit を使う

[English](README.md) | 日本語

Excel に組み込まれたブラウザーで [RDKit.js](https://github.com/rdkit/rdkit-js) を動かす Office Web アドインです。分子のデータがコンピューターの外に出ることはありません。サーバーはファイルを配るだけです。仕組みは [Architecture.ja.md](Architecture.ja.md) で説明しています。

| 数式 | 結果 |
| ---- | ---- |
| `=RDKIT.STRUCTURE(A1)` | 構造。セルの値そのものである画像 |
| `=RDKIT.STRUCTURE(A1, 400, 300, "c1ccccc1")` | 400×300 ピクセルで、ベンゼン環を強調表示 |
| `=RDKIT.MOLLOGP(A1)` | Crippen の logP |
| `=RDKIT.COUNTSUBSTRUCTMATCHES(A1, "[OH]")` | ヒドロキシ基の数 |
| `=RDKIT.TANIMOTOSIMILARITY(RDKIT.MORGANFINGERPRINT(A1), RDKIT.MORGANFINGERPRINT(A2))` | 2 つの分子の類似度 |

`A1` には SMILES か MOL ブロックを入れます。`RDKIT.STRUCTURE` で作った構造でもかまいません。その画像は、代替テキストとして SMILES を持っています。

画像は `LocalImage` というセル値です。これは**プレビュー** API で、Microsoft は本番環境では使わないようにとしています。カスタム関数からこれを返すことについては、文書に記載がありません。Excel for Windows のビルド 20625 と、Excel on the web で動きます。

## 使える関数

RDKit.js が答えられるものだけを用意し、答えられないものは入れていません。`RDKIT.X` は、RDKit-Excel の `RDKit_X` と同じ答えを返します。

| | 関数 |
| ---- | ---- |
| 描画 | `STRUCTURE` |
| 書き出し | `SMILES` `CXSMILES` `SMARTS` `INCHI` `INCHIKEY` `MOLBLOCK` |
| 水素 | `ADDHS` `REMOVEHS` |
| 部分構造と反応 | `HASSUBSTRUCTMATCH` `COUNTSUBSTRUCTMATCHES` `RUNREACTIONSMILES` |
| 物性 | `MOLWT` `EXACTMOLWT` `MOLLOGP` `MOLMR` `TPSA` `LABUTEASA` `FRACTIONCSP3` |
| 形状の指標 | `CHI0N`-`CHI4N` `CHI0V`-`CHI4V` `KAPPA1`-`KAPPA3` `PHI` `HALLKIERALPHA` |
| 個数 | `NUMATOMS` `NUMBONDS` `NUMHEAVYATOMS` `NUMHETEROATOMS` `NUMHBA` `NUMHBD` `NUMLIPINSKIHBA` `NUMLIPINSKIHBD` `NUMROTATABLEBONDS` `NUMAMIDEBONDS` `NUMRINGS` とほかの種類の環、`NUMSPIROATOMS` `NUMBRIDGEHEADATOMS` `NUMATOMSTEREOCENTERS` `NUMUNSPECIFIEDATOMSTEREOCENTERS` |
| フィンガープリント | `MORGANFINGERPRINT` `RDKFINGERPRINT` `PATTERNFINGERPRINT` `MACCSKEYSFINGERPRINT` `HASHEDATOMPAIRFINGERPRINT` `HASHEDTOPOLOGICALTORSIONFINGERPRINT` |
| 類似度 | `TANIMOTO` `DICE` `COSINE` `SOKAL` `RUSSEL` `ALLBIT` `KULCZYNSKI` `MCCONNAUGHEY` `ASYMMETRIC` `BRAUNBLANQUET` `ONBIT` `ROGOTGOLDBERG` `TVERSKY`(それぞれ後ろに `SIMILARITY` を付ける) |

**RDKit-Excel にしかないもの:** InChI の読み込み、3D 座標と、立体構造を読んだり最適化したりするものすべて、標準化、部分電荷、VSA 記述子、`fr_` の官能基数、構造アラート、Murcko 骨格、質量からの組成、そのほかの記述子。

## 試してみる

PowerShell 7 が必要です。また、`RDKit-Worker\setup.ps1` を一度実行しておいてください。その Python でファイルを配信します。

```
.\setup.ps1             # RDKit.js を取得し、localhost 用の証明書を作る
.\dev.ps1 -Register     # 証明書を信頼し、Excel に manifest.xml を知らせる
.\dev.ps1               # アドインを配信する。動かしたまま Excel を起動する
.\dev.ps1 -Unregister   # -Register を元に戻す
```

登録しただけでは、Excel でアドインを選べるようになるだけです。最初に一度、**ホーム** > **アドイン** から追加してください。開発者向けアドインの中に **RDKit for Excel (prototype)** という名前で出ています。追加するまで、数式は `#NAME?` になります。

ホームタブの **RDKit (web)** を押すと、作業ウィンドウが開きます。その 2 つのボタンで、問題がカスタム関数にあるのか `LocalImage` にあるのかを切り分けられます。1 つは、その上の欄に入力した分子の構造を、数式を使わずに選択中のセルに書き込み、もう 1 つはセルの中身を表示します。

## ほかの人に配る

```
.\publish.ps1 -BaseUrl https://k-ujihara.github.io/ChemExcel
```

これで、そのアドレスにそのままアップロードする `publish\site` と、そこを見るように Excel に指示する `publish\manifest.xml` ができます。アップロードは行いません。サインインを求めずに HTTPS でファイルを配信できるところなら、どこにでも置けます。トップページにはアドインのインストール方法が書いてあります。英語は `index.html`、日本語は `ja.html` で、変えるときは両方を直してください。

1. `publish\site` の中身をアップロードします。GitHub Pages の場合は `gh-pages` などのブランチに置き、**Settings** > **Pages** で選びます。
2. そのアドレスの `taskpane.html` がブラウザーで開けることを確認します。
3. 次のどれかの方法で配ります。
   - 組織の全員に配る場合は、管理者が Microsoft 365 管理センターの **統合アプリ** で `publish\manifest.xml` を追加します。
   - Windows を使う数人に配る場合は、そのアドレスの `RDKit-for-Excel.zip` へのリンクを送ります。中には `manifest.xml`、`register.cmd`、`unregister.cmd` が入っています。受け取った人は展開して `register.cmd` を実行し、Excel を起動し直して、**ホーム** > **アドイン** から **RDKit for Excel** を追加します。管理者権限は不要で、変更されるのはその人の設定だけです。ただし、これは Excel が開発中のアドインのために用意している方法です。
   - または、`manifest.xml` を[共有フォルダー](https://learn.microsoft.com/en-us/office/dev/add-ins/testing/create-a-network-shared-folder-catalog-for-task-pane-and-content-add-ins)に置き、各自が Excel の信頼できるカタログに追加します。

### Excel on the web

アドインは Excel on the web でも動き、`RDKIT.STRUCTURE` の画像も表示されます。`register.cmd` は Windows 版の Excel 用なので、ここでは効きません。代わりに、各自がマニフェストをアップロードします。

1. `RDKit-for-Excel.zip` から `manifest.xml` を取り出します。
2. Excel on the web でブックを開き、**ホーム** > **アドイン** > **その他の設定** を選びます。
3. **マイ アドインのアップロード** を選び、`manifest.xml` を指定して **アップロード** を押します。
4. `=RDKIT.MOLLOGP("c1ccccc1C")` と入力します。答えは約 1.995 です。`=RDKIT.STRUCTURE("c1ccccc1C")` では、トルエンの画像が表示されます。

この手順は、個人の Microsoft アカウントで確認しました。組織のアカウントでは、まだ確認していません。管理者による配布は組織向けです。

メニューの日本語の表示は、少し違うかもしれません。アドインはブラウザーに記憶されるので、別のブラウザーを使うときや、ブラウザーのキャッシュを消した後は、もう一度アップロードします。Microsoft の説明は [Manually sideload an add-in to Office on the web](https://learn.microsoft.com/en-us/office/dev/add-ins/testing/sideload-office-add-ins-for-testing)(英語)にあります。

### 変更したとき

そのアドレスのファイルを新しくすれば、全員に自動で届きます。`manifest.xml` が変わるときは、`-Version` を上げて公開し、配り直してください。

公開版と開発中のものは、Excel からは別々のアドインに見えますが、関数名は同じです。一度に使うのは片方だけにしてください。`.\dev.ps1 -Unregister` で開発中のほうを外せます。

## Excel で確かめること

- [x] `=RDKIT.STRUCTURE("c1ccccc1C")` で画像が表示される
- [x] `B1` がその画像のとき、`=RDKIT.TPSA(B1)` で値が得られる
- [x] `=RDKIT.STRUCTURE("c1ccccc1CO",,,"[OH]")` でヒドロキシ基が強調表示される
- [x] ブックを保存して閉じ、開き直しても画像が残っている
- [x] Excel on the web でも、数式と画像が使える
- [ ] サーバーを止めても画像が残っている
- [ ] セルの並べ替え、フィルター、サイズ変更に画像が追従する

## テスト

`dev.ps1` を動かした状態で <https://localhost:3443/checks/index.html> を開きます。Excel を使わずに、Excel が呼び出すのと同じ形でブラウザーから関数を実行し、`checks\expected.json` と比べます。このファイルは、同じ問いに対する RDKit-Excel の答えです。`checks\expect.py` で作り、どちらかの RDKit のバージョンを変えたときは作り直します。

関数を追加するには、Excel が読む `functions.json` に項目を、`src\functions.js` に 1 行を、`src\worker.js` に処理を書きます。最初の 2 つが食い違っているときや、RDKit-Excel と比べていない関数があるときは、テストが失敗します。

## ライセンス

RDKit.js は、RDKit を InChI、CoordGen、RingDecomposerLib、better-enums、FreeType、Boost、zlib、フォントの Telex と Roboto、Emscripten のライブラリとともにコンパイルしたものです。パッケージにはそれらのライセンスが入っていないので、`licenses\THIRD-PARTY.txt` にまとめています。`publish.ps1` がそれをサイトに置き、作業ウィンドウからリンクしています。Portions of this software are copyright © 2024 The FreeType Project (www.freetype.org). All rights reserved.

`setup.ps1` で RDKit.js のバージョンを変えるときは、このファイルを見直してください。1 行目に新しいバージョンが書かれるまで、`publish.ps1` は止まります。RDKit.js に何が入っているかは、RDKit のリリースの `Code/MinimalLib/docker` と、バージョンが書かれている `External` の `CMakeLists.txt` で分かります。
