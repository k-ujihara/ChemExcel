# RDKit-Web の仕組み

[English](Architecture.md) | 日本語

RDKit-Web は、何もインストールせずに RDKit をワークシート関数として使えるようにします。実体は Excel が読み込む Web ページで、RDKit は WebAssembly にコンパイルしたものです。このページでは、その構成と理由を説明します。関数の内容は [README.ja.md](README.ja.md) にあります。CDK-Excel と RDKit-Excel は作りが違い、[Architecture.ja.md](../Architecture.ja.md) で説明しています。

## 全体の形

```mermaid
flowchart LR
    server["Web サーバー<br/>ファイルを配るだけ"]

    subgraph excel["Excel"]
        direction TB
        sheet["ワークシート<br/>=RDKIT.MOLLOGP A1"]
        subgraph page["taskpane.html(Excel に組み込まれたブラウザー)"]
            direction TB
            functions["functions.js<br/>ワークシート関数"]
            pane["taskpane.js<br/>作業ウィンドウ"]
            subgraph thread["Web Worker"]
                direction TB
                worker["worker.js<br/>similarity.js"]
                rdkit["RDKit.js<br/>WebAssembly"]
                worker --> rdkit
            end
        end
        sheet <--> functions
        pane --> functions
        functions <-->|"メッセージ"| worker
    end

    server -.->|"HTTPS"| page

    style excel fill:#e8f0fe,stroke:#4169aa
    style page fill:#eef7e8,stroke:#6b9a4b
    style thread fill:#fdf0e3,stroke:#c78a3b
```

サーバーはファイルを配るだけです。数式も分子も答えも、サーバーには送りません。計算はすべて、Excel が動いているコンピューターで、ページの中で行います。HTTPS でファイルを配れるサーバーなら何でもよく、GitHub Pages も使えます。ただし、公開版のアドインは RDKit.js を jsDelivr から読み込みます。jsDelivr は npm パッケージを公開しているサーバーです。バージョンは固定で、ハッシュはブラウザーが確かめます。

ほかの場所から読み込むファイルは、ページと Excel をつなぐライブラリの `office.js` だけで、Microsoft が配信しています。`LocalImage` がプレビュー API なので、ベータ版を読み込んでいます。

### すべてを 1 つのページで

マニフェストで*共有ランタイム*を指定しています。ワークシート関数と作業ウィンドウは、別々のページではなく、同じ `taskpane.html` の中で動きます。そのため、ワーカーも RDKit も 1 つを共有し、作業ウィンドウのボタンはセルと同じ関数を呼び出します。ランタイムは長く残る設定にしてあり、作業ウィンドウを閉じても関数が止まらないようにしています。

### Web Worker を使う理由

RDKit.js は、答えが出るまで自分のスレッドを占有します。ページの中で直接動かすと、長い列の計算中に作業ウィンドウが固まります。専用のスレッドで動かせば固まりません。

ワーカーは 1 つで、問い合わせを 1 つずつ処理します。シートが多くのセルを一度に求めても、答えは順に返ります。

## 1 回の呼び出しの流れ

```mermaid
sequenceDiagram
    participant S as ワークシート
    participant F as functions.js
    participant W as worker.js
    participant R as RDKit.js

    S->>F: RDKIT.MOLLOGP(A1)
    F->>F: 引数を確かめ、既定値を補う
    F->>W: id、関数、引数
    W->>R: 分子を読み取り、計算する
    R-->>W: 答え
    W->>R: 分子を解放する
    W-->>F: id、ok、値
    F-->>S: 値、またはエラー
```

```
--> {id: 7, fn: "MolLogP", args: ["c1ccccc1C"]}
<-- {id: 7, ok: true, value: 1.99502}
<-- {id: 7, ok: false, error: "..."}
```

役割は 2 つに分けています。`functions.js` が扱うのは Excel のことで、省略された引数がどう届くかや、セルにどのエラーを出すかを決めます。`worker.js` が扱うのは RDKit.js のことで、確認済みの引数を受け取ります。

| 起きたこと | セルの表示 |
|---|---|
| 答えが出た | 値 |
| 使えない引数や、読み取れない分子 | `#VALUE!` と、その理由 |
| この分子には答えがない | `#N/A` |

分子は WebAssembly のメモリーに置かれ、JavaScript のガベージコレクターはそこを管理しません。そのため、分子、検索パターン、反応は、答えを取り出したらすぐに解放します。途中で失敗したときも同じです。

## セルの値としての構造

`RDKIT.STRUCTURE` は、シートの上に画像を重ねるのではなく、`LocalImage` というセル値として画像を返します。

```mermaid
flowchart LR
    smiles["SMILES または<br/>MOL ブロック"] --> canvas["RDKit.js が<br/>OffscreenCanvas に描く"]
    canvas --> png["PNG"]
    png --> cell["LocalImage<br/>画像と SMILES"]
    cell --> next["別の関数が<br/>SMILES を読む"]

    style smiles fill:#e8f0fe,stroke:#4169aa
    style cell fill:#eef7e8,stroke:#6b9a4b
```

画像には、代替テキストとして SMILES を付けています。構造を別の数式の入力にできるのはこのためです。`functions.js` は、画像を受け取ると代替テキストを取り出し、SMILES が入力されたときと同じように処理します。

## 覚えておくもの

RDKit.js の記述子は、全部をまとめて計算するか、まったく計算しないかのどちらかです。シートでは同じ分子の記述子をいくつも求めることが多いので、ワーカーは、最近使った 5,000 分子について全部の記述子を覚えておきます。同じ分子の 2 つ目の記述子は、計算せずに取り出せます。

ほかには何も覚えません。CDK-Excel と RDKit-Excel にはすべての答えを覚えるキャッシュがありますが、RDKit-Web にはありません。フィンガープリントや画像は、セルが再計算されるたびに作り直します。

## 関数が Excel に登録されるまで

```mermaid
flowchart TB
    manifest["manifest.xml<br/><i>すべての場所</i>"]
    json["functions.json<br/><i>名前、説明、<br/>引数</i>"]
    script["functions.js<br/><i>名前と関数を<br/>結び付ける</i>"]
    excel["Excel<br/>RDKIT.MOLLOGP"]
    worker["worker.js<br/><i>実際の処理</i>"]

    manifest --> json --> excel
    manifest --> script --> excel
    script --> worker

    style manifest fill:#fdf0e3,stroke:#c78a3b
    style json fill:#eef7e8,stroke:#6b9a4b
    style excel fill:#e8f0fe,stroke:#4169aa
```

利用者の Excel に渡すのはマニフェストだけです。中にはアドレスが書かれていて、Excel は残りをそこから取得します。アドレスはバージョンごとに違うので、新しいバージョンを公開しても、利用者が入れ直すまで Excel は前のバージョンを使い続けます。

デスクトップ版と違い、`functions.json` はワーカーから生成するのではなく、手で書いています。`functions.js` との食い違いを防いでいるのはテストだけで、どちらか一方にしかない関数があると失敗します。

## RDKit-Excel と答えをそろえる

一方は RDKit.js、もう一方は Python 版の RDKit で動きますが、`RDKIT.X` は `RDKit_X` と同じ答えを返すように作っています。RDKit.js の動作が違うところは、`worker.js` で補っています。

- MOL ブロックを読むときに水素を取り除きます。RDKit.js はそのままでは水素を残します。
- 水素を取り除くとき、重水素は残します。
- `NUMATOMS` は暗黙の水素を数えません。
- 類似度は RDKit.js にないので、`similarity.js` に JavaScript で書いています。

両者をそろえているのは、共通のコードではなくテストです。

```mermaid
flowchart LR
    expect["checks/expect.py"] -->|"問い合わせる"| desktop["RDKit-Worker<br/>Python 版の RDKit"]
    expect -->|"書き出す"| expected["checks/expected.json"]
    expected --> checks["checks/index.html<br/>比較する"]
    web["functions.js<br/>worker.js"] --> checks

    style expected fill:#eef7e8,stroke:#6b9a4b
```

`checks/index.html` が Excel の代わりをするので、比較は普通のブラウザーでできます。セルに画像が表示されるかどうかなど、Excel でしか分からないことは手で確かめます。その一覧は [README.ja.md](README.ja.md) にあります。

## 問題が起きたとき

1 回の呼び出しで起きたエラーは、普通の答えと同じように扱います。セルにエラーが表示され、ワーカーはそのまま動き続けます。ワーカー自体が壊れたときは、待っている呼び出しをすべて理由とともに失敗させ、次の呼び出しが新しいワーカーを起動します。RDKit.js も読み込み直します。

最初に確認するのは作業ウィンドウです。RDKit.js を読み込めていれば RDKit と Excel のバージョンが、読み込めていなければエラーが表示されます。

## 接続がないとき

ページと RDKit.js を読み込んだ後は、サーバーは必要ありません。必要なのは読み込むときです。アドインには、ファイルをオフライン用に保存しておく仕組みがありません。そのため、接続なしで起動できるかどうかは、ブラウザーのキャッシュに何が残っているかで決まります。

| 接続が切れた時期 | |
|---|---|
| RDKit.js を読み込んだ後 | 関数も画像も動く |
| 起動の前で、キャッシュが期限内 | 動く |
| 起動の前で、キャッシュが期限切れ | ページを読み込めず、どの関数も動かない |

ファイルをキャッシュしておける期限は、GitHub Pages が 10 分、jsDelivr が 1 年です。接続のない状態で Excel を起動したときは、RDKIT の関数は使えないと考えてください。

これは Excel ではなく、Microsoft Edge でページを開いて確かめた結果です。Excel では、独自の動作が加わる可能性があります。

## 開発と公開

使うファイルは同じです。違うのは、置き場所と、そこを指すマニフェストです。

| | 開発 | 公開 |
|---|---|---|
| 用意するもの | `setup.ps1` | `publish.ps1` |
| 配信 | `serve.py`、`https://localhost:3443` | HTTPS のサーバーなら何でも |
| RDKit.js | `lib` から | jsDelivr から |
| 証明書 | そのコンピューターで作り、`dev.ps1 -Register` で信頼する | サーバーのもの |
| マニフェスト | `manifest.xml` | アドレスと ID を変えた写し |
| 変更が Excel に届くとき | ページを読み込み直したとき | 別のバージョンを入れたときだけ。バージョンごとにフォルダーを分けている |

ID を変えているのは、Excel に別々のアドインとして扱わせるためです。RDKit.js はリポジトリに入れていません。`setup.ps1` が決まったバージョンをダウンロードし、ハッシュを確かめます。

## デスクトップ版との比較

| | RDKit-Web | CDK-Excel と RDKit-Excel |
|---|---|---|
| ツールキットが動く場所 | Web Worker(WebAssembly) | 専用のプロセス |
| やり取りの方法 | スレッド間のメッセージ | パイプで JSON |
| インストールするもの | マニフェスト | ツールキットと実行環境 |
| 関数の一覧 | 手で書き、テストで確かめる | ワーカーから生成する |
| 覚えておくもの | 5,000 分子の記述子 | すべての答え、128 MB まで |
| 構造 | セルの値 | セルの上に重ねた画像 |
| 接続がないとき | 読み込んだ後なら動く。起動にはサーバーが必要 | 動く |

## どこに何があるか

| 知りたいこと | 読むファイル |
|---|---|
| 引数、エラー、ワーカーの起動 | `src/functions.js` |
| RDKit.js に何を求めているか | `src/worker.js` |
| 類似度 | `src/similarity.js` |
| 作業ウィンドウ | `taskpane.html`、`src/taskpane.js` |
| Excel に伝えること | `manifest.xml`、`functions.json` |
| RDKit-Excel との比較 | `checks/expect.py`、`checks/checks.js` |
| アップロードするものと配るもの | `publish.ps1`、`.github/workflows/web-addin.yml`、`handout/` |
