# Diva.Zengin

全銀協規定形式（全銀フォーマット）のファイルを読み書きする .NET ライブラリです。
全銀フォーマット（Shift_JIS の固定長）と CSV 形式の両方に対応しています。

| パッケージ | 内容 | 対象 |
|:---|:---|:---|
| `Diva.Zengin` | 全銀ファイルの読み込み・書き込み | .NET 8 以降 |
| `Diva.Zengin.Helpers` | 全角文字を全銀フォーマットで使える半角文字に変換 | .NET Standard 2.0 |

## 対応フォーマット

| フォーマット | 種別コード | レコード長 | 型 |
|:---|:---|:---|:---|
| [総合振込](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E7%B7%8F%E5%90%88%E6%8C%AF%E8%BE%BC.cs) | 21 | 120バイト | `総合振込` |
| [振込入金通知（フォーマットA）](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E6%8C%AF%E8%BE%BC%E5%85%A5%E9%87%91%E9%80%9A%E7%9F%A5A.cs) | 01 | 200バイト | `振込入金通知A` |
| [入出金取引明細（普通預金・当座預金・貯蓄預金の場合）](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E5%85%A5%E5%87%BA%E9%87%91%E5%8F%96%E5%BC%95%E6%98%8E%E7%B4%B01.cs) | 03 | 200バイト | `入出金取引明細1` |

## インストール

パッケージは GitHub Packages で公開しています。GitHub Packages の NuGet レジストリは、公開パッケージでも認証が必要です。

1. GitHub で `read:packages` の権限を持つ Personal access token (classic) を作成します。
2. パッケージの取得元を追加します（`USERNAME` は GitHub のユーザー名、`TOKEN` は 1. のトークン）。

   ```bash
   dotnet nuget add source https://nuget.pkg.github.com/diva-osaka/index.json --name diva-osaka --username USERNAME --password TOKEN --store-password-in-clear-text
   ```

3. パッケージを追加します。

   ```bash
   dotnet add package Diva.Zengin
   ```

## 使い方

ファイルは、ヘッダー・データ・トレーラ・エンドの4種類のレコードでできています。
ライブラリでは、これらをまとめた型（`入出金取引明細1` など）を「シーケンス」と呼びます。

| レコード | プロパティ | 内容 |
|:---|:---|:---|
| ヘッダー | `Header` | 口座や依頼の情報 |
| データ | `DataList` | 明細1件ごとの情報（複数） |
| トレーラ | `Trailer` | 件数・合計金額 |
| エンド | `End` | ファイルの終わり |

![全銀ファイルの構成と、読み込み結果の対応](docs/images/file-structure.svg)

以下の例で使う名前空間です。

```cs
using Diva.Zengin;
using Diva.Zengin.Configuration;
using Diva.Zengin.Records;
```

### 読み込み

```cs
var config = new ZenginConfiguration
{
    FileFormat = FileFormat.Zengin // CSV 形式の場合は FileFormat.Csv
};
var reader = new ZenginReader<入出金取引明細1>("入出金取引明細.txt", config);
// Stream からも読み込めます: new ZenginReader<入出金取引明細1>(stream, config)

var 明細 = await reader.ReadAsync();
if (明細 == null)
    return; // 空のファイル

Console.WriteLine(明細.Header.勘定日開始);
Console.WriteLine(明細.Header.勘定日終了);
foreach (var data in 明細.DataList)
{
    Console.WriteLine(data.勘定日);
    Console.WriteLine(data.取引金額);
}
Console.WriteLine(明細.Trailer.データレコード件数);
Console.WriteLine(明細.End.レコード総件数);
```

`config` を省略すると、全銀フォーマット（`FileFormat.Zengin`）として読み込みます。
複数口座を含むファイルは、`List<入出金取引明細1>` で読み込んでください（[複数口座](#複数口座)）。

### 書き込み

数字項目は右詰め・残り前「0」、文字項目は左詰め・残りスペースに自動で整形されます。

```cs
var 明細 = new 入出金取引明細1();
明細.Header
    .Set種別コード区分(3)
    .Set作成日(new DateOnly(2025, 1, 6))
    .Set勘定日開始(new DateOnly(2025, 1, 1))
    .Set勘定日終了(new DateOnly(2025, 1, 5))
    .Set銀行コード(9999)
    .Set支店コード(999)
    .Set預金種目(1)
    .Set口座番号(1234567)
    .Set口座名("ｶ)ﾃｽﾄ");
// プロパティに直接設定することもできます: 明細.Header.銀行コード = 9999;

明細.DataList.Add(new 入出金取引明細Data1()
    .Set勘定日(new DateOnly(2025, 1, 1))
    .Set預入払出日(new DateOnly(2025, 1, 1))
    .Set入払区分(1) // 1: 入金, 2: 出金
    .Set取引金額(1000));

明細.SetTrailerValues(); // 件数・合計金額を DataList から設定
明細.SetEndValues();     // レコード総件数・口座数を設定

var writer = new ZenginWriter<入出金取引明細1>("入出金取引明細.txt");
await writer.WriteAsync(明細);
```

* 日付（`DateOnly`）は和暦の YYMMDD で書き込みます。`DateOnly?` 以外の日付項目は必ず設定してください（未設定の場合は西暦1年となり、例外になります）。
* 書き込み先のファイルは、書き込み開始時に作り直されます。読み込み元とは別のファイルを指定してください。

### 複数口座

全銀ファイルは「(ヘッダー → データ → トレーラ) の繰り返し → エンド」の構成です。
口座ごと（依頼ごと）にヘッダー～トレーラの組が繰り返され、エンド・レコードはファイル末尾に1件だけです。

```cs
// 読み込み: ヘッダー～トレーラの組ごとに1つのシーケンスになる（End は全シーケンスに同じ内容が入る）
var 明細List = await new ZenginReader<List<入出金取引明細1>>("入出金取引明細.txt").ReadAsync();

// 書き込み: エンド・レコードは、最後のシーケンスの End をファイル末尾に1件だけ書き込む
入出金取引明細1.SetEndValues(明細List); // レコード総件数・口座数をファイル全体で設定
await new ZenginWriter<List<入出金取引明細1>>("入出金取引明細_出力.txt").WriteAsync(明細List);
```

複数の組を含むファイルを単一型（`ZenginReader<入出金取引明細1>`）で読み込むと、取りこぼしを防ぐため `InvalidOperationException` になります。
配列（`入出金取引明細1[]`）でも読み書きできます。

### 半角文字への変換（Diva.Zengin.Helpers）

文字項目には半角カナ・英大文字・数字と一部の記号しか使えません。
`ToHalfWidth()` で、全角文字やひらがなを使える半角文字に変換できます。
英小文字は大文字に、小さいカナ（ャ・ッなど）は大きいカナ（ﾔ・ﾂ）になり、使えない文字は半角スペースになります。

```bash
dotnet add package Diva.Zengin.Helpers
```

```cs
using Diva.Zengin.Helpers;

var name = "カブシキガイシャ　ﾃｽﾄ".ToHalfWidth(); // "ｶﾌﾞｼｷｶﾞｲｼﾔ ﾃｽﾄ"
```

## 主な型

![主な型の関係](docs/images/class-diagram.svg)

* `ZenginReader<T>` / `ZenginWriter<T>` の `T` には、シーケンス型（`総合振込` など）、その `List`、配列を指定します。
* レコードクラスのプロパティには、項目の位置（`[Index]`）と変換クラス・桁数（`[TypeConverter]`）を属性で指定しています。
* `SetXxx()`（値の設定）と `GetXxx()`（全銀フォーマットの桁数で文字列を取得）は、ソースジェネレーターが生成します。

## 入力チェック

データの破損や取りこぼしを防ぐため、次の場合は例外になります。

![読み込み・書き込みの処理の流れ](docs/images/flow.svg)

### 書き込み時

* 数字項目（N）が、負数・小数・桁あふれの場合
* 文字項目（C）が、桁数（Shift_JIS のバイト数）を超える場合

例外の型は、呼び出し方によって異なります。

| 呼び出し | 例外 |
|:---|:---|
| `ZenginWriter.WriteAsync()` | `CsvHelper.TypeConversion.TypeConverterException`（例外に項目の情報が含まれ、原因の `ArgumentOutOfRangeException` は `InnerException` に入ります） |
| `GetXxx()` | `ArgumentOutOfRangeException` |

負の残高は、全銀の仕様どおり貸越区分で符号を表し、残高には絶対値を設定してください。

### 読み込み時

次の形式は読み込めます。

* 改行（CR+LF / LF / CR）ありの形式と、改行なしの固定長の両方
* 改行なしの固定長で、ファイル末尾だけに改行がある形式
* 末尾の EOF(0x1A)
* 末尾の空白が削られた行（空白で補って読み込みます）
* レコードが1件もない空のファイル（List/Array は空のコレクション、単一型は `null` を返します）

次の場合は `FormatException` になります。

* エンド・レコードやトレーラ・レコードがない、レコードの順序が不正
* レコード長が不正
* 行末が数字項目の途中にあり、その項目に値が残っている（行が途中で切れている）
* 途中で切れた2バイト文字や、項目をまたぐ2バイト文字など、Shift_JIS として不正なバイト列がある
* EOF の後に、改行・空白以外のデータがある

### 文字列版のセッター（`SetXxx(string)`）

* 数値は、3桁区切りのカンマ（例: `"1,000"`）を受け付けます。カンマの位置が不正な場合（例: `"12,34"`）や、数値でない文字列は `FormatException` になります。
* nullable の項目に空白を渡すと `null` を設定します。

## 2.0.0 での動作変更（1.x からの移行）

2.0.0 では、データの破損や取りこぼしを防ぐため、次の動作を変更しました。

| 項目 | 1.x | 2.0.0 |
|:---|:---|:---|
| 数字項目（N）の負数 | 符号を削除して書き込む | 例外（※） |
| 数字項目（N）の桁あふれ | 上位桁を切り捨てて書き込む | 例外（※） |
| 文字項目（C）の桁あふれ | そのまま書き込む（レコード長が崩れる） | 例外（※） |
| 複数シーケンスの書き込み | シーケンスごとにエンド・レコードを書き込む | ファイル末尾に1件だけ書き込む |
| 複数口座のファイルの読み込み | ヘッダーが上書きされ、データが混ざる | ヘッダー～トレーラの組ごとに1シーケンス |
| 複数の組を単一型で読み込み | 最初の組だけを返す | `InvalidOperationException` |
| エンド・レコードやトレーラがないファイル | 例外にならず欠けた結果を返す | `FormatException` |
| EOF(0x1A) があるファイル | `FormatException` | 末尾の EOF は無視し、EOF 以降にデータがあれば `FormatException` |
| `SetXxx(string)` に空白（nullable の項目） | 値を変更しない | `null` を設定する |
| `SetXxx(string)` に数値でない文字列 | 黙って無視する（nullable の項目） | `FormatException` |
| `SetXxx(string)` の3桁区切り | decimal の項目のみ受け付ける（カンマの位置は検証しない） | int・decimal とも受け付け、位置が不正なら `FormatException` |
| `入出金取引明細1.SetEndValues()` | 口座数を設定しない | 口座数 = 1 を設定する |
| 和暦の日付 | 現在の年までを採用する | 翌年までを採用する |

※ 例外の型は「[入力チェック](#書き込み時)」を参照してください。

1.x を引き続き使う場合は、タグ [`v1.3.0`](https://github.com/diva-osaka/Diva.Zengin/tree/v1.3.0) を参照してください。
