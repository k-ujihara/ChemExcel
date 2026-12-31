# ChemExcel: Excel のワークシートで化学情報処理

[English](README.md) | 日本語

Excel の数式で分子を扱えます。セルに SMILES、InChI、MOL ブロックのどれかを入れておけば、logP、フィンガープリント、InChIKey を求めたり、部分構造を検索したり、構造を描いたりできます。

![スクリーンショット](image/Worksheet.png?raw=true)

## インストール

アドインは 3 種類あります。迷ったら **RDKit-Excel** を選んでください。

| お使いの環境 | インストールするもの |
| ---- | ---- |
| Windows 版の Excel で、管理者としてインストールできる | [RDKit-Excel か CDK-Excel、または両方](#rdkit-excel-と-cdk-excel) |
| Microsoft 365 の Windows 版 Excel で、管理者権限がない | [RDKit-Web](#rdkit-web) |
| Mac 版の Excel | [RDKit-Web](#rdkit-web) |
| Excel on the web | [RDKit-Web](#rdkit-web) |

RDKit-Excel と CDK-Excel は Windows 版の Excel 専用です。どのアドインも、Java や Python は不要です。

### RDKit-Excel と CDK-Excel

1. **[ダウンロードのページ](https://github.com/k-ujihara/ChemExcel/releases/latest)** を開きます。
2. **Assets** の一覧で、使いたいほうの `.msi` ファイルをクリックします。
   - `RDKit-Excel-….msi`: RDKit の関数と、構造から名称への変換
   - `CDK-Excel-….msi`: CDK の関数と、名称から構造への変換
3. Excel を閉じて、ダウンロードしたファイルをダブルクリックします。インストーラーには署名がないので、Windows の警告が出たら **詳細情報**、**実行** の順に選びます。
4. Excel を起動して、セルに数式を入力します。
   - RDKit-Excel: `=RDKit_MolLogP("c1ccccc1C")` の結果が約 1.995 になる
   - CDK-Excel: `=CDK_XLogP("c1ccccc1C")` の結果が 2.459 になる

**更新**するときは、新しいバージョンを同じ手順でインストールします。**削除**するときは、Windows の設定の **インストールされているアプリ** を使います。Windows は 64 ビット版が必要です。Excel は 64 ビット版でも 32 ビット版でもかまいません。Visual Studio 2010 Tools for Office Runtime が必要だと表示されたら、[マニュアル](Manual.ja.md#インストール)を見てください。

### RDKit-Web

**[RDKit-Web のページ](https://k-ujihara.github.io/ChemExcel/ja.html)** を開き、Windows 版 Excel、Mac 版 Excel、Excel on the web のうち、お使いのものの手順に従います。起動するときにインターネット接続が必要です。

## できること

- **物性の計算**: 分子量、logP、TPSA をはじめとする多数の記述子
- **分子の比較**: フィンガープリントと類似度
- **検索と変換**: SMARTS による部分構造検索、水素の付加と除去、反応
- **表記の変換**: SMILES、InChI、InChIKey、MOL ブロックへの変換と、名称と構造の相互変換
- **構造の標準化**: 塩の除去、中和、互変異性体の統一、骨格の抽出
- シートへの構造の**描画**と、SD ファイルの**取り込み**

すべてのアドインがこの全部に対応しているわけではありません。違いは下の表のとおりです。

| 数式 | 結果 |
| ---- | ---- |
| `=CDK_XLogP("c1ccccc1C")` | 2.459 |
| `=OPSIN_ParseToSmiles("toluene")` | `CC1=CC=CC=C1` |
| `=RDKit_Smiles("c1c(C)cccc1")` | `Cc1ccccc1` |
| `=Openclatura_IUPACName("CC(=O)Nc1ccccc1")` | `N-phenylacetamide` |
| `=RDKIT.STRUCTURE("c1ccccc1C")` | 構造(セルの中の画像) |

## 3 種類のアドインの比較

ChemExcel はこのリポジトリの名前で、次の 3 つのアドインが入っています。

| | CDK-Excel | RDKit-Excel | [RDKit-Web](RDKit-Web/README.ja.md) |
| ---- | ---- | ---- | ---- |
| **ツールキット** | [CDK](https://cdk.github.io/) と [OPSIN](https://github.com/dan2097/opsin) | [RDKit](https://www.rdkit.org/) と [openclatura](https://github.com/lamalab-org/openclatura) | [RDKit.js](https://github.com/rdkit/rdkit-js) |
| **数式** | `CDK_…`、`OPSIN_…` | `RDKit_…`、`Openclatura_…` | `RDKIT.…` |
| **関数の数** | 約 100 | 約 300 | 75 |
| **これだけの機能** | 名称から構造への変換、CDK の記述子 | 構造から名称への変換、構造アラート、力場、`fr_` と VSA の記述子 | セルの値としての構造 |
| **構造の表示** | セルの上に重ねた画像 | セルの上に重ねた画像 | セルの値そのもの |
| **SD ファイルの取り込み、3D、標準化** | あり | あり | なし |
| **反応** | あり | あり | あり |

選び方の目安:

- RDKit の機能を使いたいときや、openclatura を使って構造を名称に変換したいとき: **RDKit-Excel**
- CDK (Chemistry Development Kit) の機能を使いたいときや、OPSIN を使って名称を構造に変換したいとき: **CDK-Excel**
- RDKit をインストールせずに手軽に試したいとき: **RDKit-Web**。画像の表示には Excel のプレビュー機能を使っています。

CDK-Excel と RDKit-Excel は一緒にインストールできます。上のスクリーンショットは、両方を 1 枚のシートで使っているところです。3 つとも、計算はすべて手元のコンピューターで行います。CDK-Excel と RDKit-Excel の過去の版と変更点は[リリースのページ](https://github.com/k-ujihara/ChemExcel/releases)にあります。

## ドキュメント

| | |
| ---- | ---- |
| [RDKit for Excel](https://k-ujihara.github.io/ChemExcel/ja.html) | Web アドインのインストール |
| [RDKit-Web/README.ja.md](RDKit-Web/README.ja.md) | Web アドインの関数、開発、公開 |
| [Manual.ja.md](Manual.ja.md) | CDK-Excel と RDKit-Excel のインストールと使い方 |
| [CDK-Functions.md](CDK-Functions.md)、[RDKit-Functions.md](RDKit-Functions.md) | すべての関数と結果の例(英語) |
| [Building.ja.md](Building.ja.md) | デスクトップ版アドインとインストーラーのビルド |
| [Architecture.ja.md](Architecture.ja.md) | デスクトップ版アドインの仕組みと、その理由 |
| [RDKit-Web/Architecture.ja.md](RDKit-Web/Architecture.ja.md) | Web アドインの仕組みと、その理由 |
| [TODO.md](TODO.md) | まだ実装していないこと(英語) |

## ライセンス

ChemExcel は MIT ライセンスです。[LICENSE](LICENSE) を見てください。ただし、インストーラーを再配布する場合は、それだけでは済みません。インストーラーにはツールキットとその実行環境が入っていて、それぞれに別のライセンスがあるからです。Chemistry Development Kit は LGPL、OPSIN は MIT、Gson は Apache 2.0、RDKit は BSD 3-clause、openclatura は MIT で、Java と Python の実行環境にもそれぞれのライセンスがあります。部品のライセンスは、アドインごとの `THIRD-PARTY.txt` にまとめてあり、インストーラーもワーカーの隣に同じものを置きます。[CDK-Excel](CDK-Worker/licenses/THIRD-PARTY.txt)、[RDKit-Excel](RDKit-Worker/licenses/THIRD-PARTY.txt)、[RDKit-Web](RDKit-Web/licenses/THIRD-PARTY.txt) の 3 つです。

Copyright (c) 2018-2026 Kazuya Ujihara
