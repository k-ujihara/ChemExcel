# CDK-Excel と RDKit-Excel のビルド

[English](Building.md) | 日本語

Web アドインのビルドと公開は別になっています。[RDKit-Web/README.ja.md](RDKit-Web/README.ja.md) を参照してください。

## ビルドの方法

`CDK-Excel.slnx` または `RDKit-Excel.slnx` を **Visual Studio 2026** で開いてビルドします。どちらのソリューションも、アドイン、ワークシート関数、テスト、インストーラーをビルドします。`.msi` は `CDK-Setup\bin\x64\Release` または `RDKit-Setup\bin\x64\Release` にできます。

それぞれ最初のビルドには数分かかり、インターネット接続が必要です。ツールキットと実行環境をダウンロードして、`CDK-Worker\dist` または `RDKit-Worker\dist` に置くためです。2 回目以降はそれを使い回し、ワーカーのソースが変わったときだけ作り直します。コンピューターには何もインストールせず、リポジトリの外には何も書き込みません。ワーカーだけをビルドするには、その `setup.ps1` を実行します。

### ダウンロードするものと、インストーラーに入るもの

バージョンはすべて固定していて、書いてある場所は 3 つです。JDK、Maven、Python、pip は、ダウンロードの検証に使う SHA-256 とともに `setup.ps1` にあります。Java のライブラリは `CDK-Worker\pom.xml`、Python のパッケージは `RDKit-Worker\requirements.txt` にあります。変えるときは、そこを書き換えてビルドし直します。

インストーラーはこれらをすべて配布するので、ライセンスも一緒に入れます。置き場所は、それぞれのワーカーの `licenses\THIRD-PARTY.txt` です。版を変えたときは、このファイルも更新してください。ビルド時にこのファイルを確認し、載っていない Java のライブラリ、Python のパッケージ、Python 本体のバージョンがあると、ビルドを止めます。ただし、Pillow の中の FreeType のように、Python のパッケージに組み込まれたライブラリまでは確認しません。バージョンを上げるときは、それらも見直してください。

| | バージョン | インストーラーに入るか |
| ---- | ---- | ---- |
| [Eclipse Temurin JDK](https://adoptium.net/) | 21.0.13.1+2 (LTS)、x64 | 入らない。`jlink` で切り出した実行環境(50 MB)だけが入る |
| Apache Maven | 3.9.16 | 入らない。jar のビルドに使うだけ |
| [Chemistry Development Kit](https://cdk.github.io/) | 2.14.1 | 入る |
| [OPSIN](https://github.com/dan2097/opsin) | 2.10.0 | 入る |
| Gson | 2.15.0 | 入る |
| [Python](https://www.python.org/)(embeddable 版) | 3.13.14、amd64 | 入る。以下のパッケージを含めて 160 MB |
| [RDKit](https://www.rdkit.org/) | 2026.09.3(`rdkit==2026.9.3` で固定) | 入る |
| NumPy | 2.5.5 | 入る |
| Pillow | 13.0.0 | 入る |
| [openclatura](https://github.com/lamalab-org/openclatura) | 0.4.6 | 入る |

Java 側には、JDK 全体ではなく、CDK と OPSIN が実際に使う 13 個のモジュールだけに `jlink` で絞った実行環境を入れています。約 180 MB が 50 MB になります。jar 自体は Java 17 向けにコンパイルしているので、ビルドに使った JDK より新しい実行環境でも動かせます。

Python 側は embeddable 版で、`PYTHONPATH` やコンピューターにすでにある Python を無視するように `._pth` を書き換えています。パッケージは専用の `Lib\site-packages` に入り、ほかのものが紛れ込むことはありません。

テストは、ビルドしたばかりのワーカーと実際にやり取りします。そのため、コードだけでなく、ツールキットとプロトコルも確かめられます。**テスト** → **すべてのテストを実行** から、または次のコマンドで実行します。

```
dotnet test CDK-ExcelTests\CDK-ExcelTests.csproj -c Release
dotnet test RDKit-ExcelTests\RDKit-ExcelTests.csproj -c Release
```

これは 64 ビットで実行されます。32 ビット版の Excel と同じ条件で実行するには、`-- RunConfiguration.TargetPlatform=x86` を付けます。

アドインのプロジェクトだけは、通常のコマンドラインではビルドできません。VSTO プロジェクトなので Visual Studio に付属する Office のターゲットが必要で、それがない環境ではインポートに失敗します。ソリューションは Visual Studio からビルドしてください。

ビルドに必要なもの:

- Visual Studio 2026。**Office/SharePoint 開発** ワークロード(アドインが VSTO プロジェクトのため)と、.NET Framework 4.8 のターゲットパックも必要です。
- Visual Studio の拡張機能 [HeatWave](https://docs.firegiant.com/wix/tutorial/sprint1/install-heatwave/)(無料の Community Edition で構いません)。これがないと、インストーラーのプロジェクト `CDK-Setup` と `RDKit-Setup` を Visual Studio で開けません。WiX の更新を勧められても、WiX 5 のままにしてください。それより新しい版には有償のライセンスが必要です。
- PowerShell。実行環境のダウンロードに使います。ダウンロードしたものは、すべて記録済みのハッシュと照合します。

Office のマニフェストには、ビルド時にそのコンピューターで作った証明書で署名します。この証明書はバージョン管理に含めていません。ほかの人にインストールしてもらうアドインでは、正式なコード署名証明書に置き換えてください。ビルドの前に、プロジェクトの `ManifestKeyFile` のパスに `.pfx` を置きます。

## 構成

```
CDK-Worker/        Chemistry Development Kit と OPSIN。絞り込んだ Java 21 実行環境で動く
RDKit-Worker/      RDKit と openclatura。組み込みの Python 3.13 で動く
CDK-Excel/         CDK_ と OPSIN_ のワークシート関数。Excel-DNA アドイン
RDKit-Excel/       RDKit_ と Openclatura_ のワークシート関数
CDK-ExcelAddIn/    CDK-Excel のリボン、描画、SD ファイルの取り込み。Office アドイン
RDKit-ExcelAddIn/  RDKit-Excel 用の同じもの
CDK-ExcelTests/    CDK-Excel のテスト。同梱するワーカーに対して実行する
RDKit-ExcelTests/  RDKit-Excel 用の同じもの
CDK-Setup/         CDK-Excel-<version>.msi
RDKit-Setup/       RDKit-Excel-<version>.msi
RDKit-Web/         Web アドイン。ほかの 2 つとコードは共有していない
Shared/            2 つのアプリケーションに共通のもの
tools/             実行環境のダウンロードと、それを行うビルド手順
```

ワーカープロセス、それと Excel をつなぐパイプ、そしてこの作りにした理由は、図とともに [Architecture.ja.md](Architecture.ja.md) にあります。

すべての関数の説明と、1 つの分子に対する結果の例は、[CDK-Functions.md](CDK-Functions.md) と [RDKit-Functions.md](RDKit-Functions.md)(どちらも英語)にあります。ツールキットにはあるのにアドインではまだ使えない機能は、[TODO.md](TODO.md)(英語)にあります。

ChemExcel という名前が使われているのは `Shared` の中です。名前空間は `ChemExcel.AddIn`、`ChemExcel.Worker`、`ChemExcel.ExcelDna` で、Java ワーカーのパッケージは `chemexcel.worker` です。利用者がインストールするものやセルに入力するものに、この名前は出てきません。2 つのアプリケーションの名前は、どこでも CDK-Excel と RDKit-Excel です。

ツールキットはそれぞれ別のプロセスで動き、アドインは標準入出力を通して JSON でやり取りします。本物の Java 版 CDK と本物の Python 版 RDKit を Excel から使えるのは、このためです。ツールキットが異常終了してもブックは巻き込まれず、次の数式がツールキットを起動し直します。ワーカーは最初に必要になったときに起動し、起動元の Excel より長く残ることはありません。Excel が異常終了した場合も同じです。

ワーカーは自分が提供する関数を宣言します。ビルドはその一覧を `functions.json` に書き出してアドインに埋め込み、アドインはそのとおりに関数を登録します。そのため、ワークシート関数を追加するときに変えるのはワーカーだけです。
