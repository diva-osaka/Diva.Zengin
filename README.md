# Diva.Zengin
## 対応レコード

* [振込入金通知（フォーマットA）](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E6%8C%AF%E8%BE%BC%E5%85%A5%E9%87%91%E9%80%9A%E7%9F%A5A.cs)
* [入出金取引明細（普通預金・当座預金・貯蓄預金の場合）](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E5%85%A5%E5%87%BA%E9%87%91%E5%8F%96%E5%BC%95%E6%98%8E%E7%B4%B01.cs)
* [総合振込](https://github.com/diva-osaka/Diva.Zengin/blob/master/Diva.Zengin/Records/%E7%B7%8F%E5%90%88%E6%8C%AF%E8%BE%BC.cs)

## Sample

```cs
// 読み込み
var path = "入出金取引明細.txt";
var config = new ZenginConfiguration
{
    FileFormat = FileFormat.Zengin // or FileFormat.Csv
};
var reader = new ZenginReader<入出金取引明細1>(path, config);
// var reader = new ZenginReader<List<入出金取引明細1>>(stream, config); // List/Array, Stream available

var 明細 = await reader.ReadAsync();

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

```cs
// 書き込み
var path = "入出金取引明細.txt";
var config = new ZenginConfiguration
{
    FileFormat = FileFormat.Zengin // or FileFormat.Csv
};
var writer = new ZenginWriter<入出金取引明細1>(path, config);
// var writer = new ZenginWriter<List<入出金取引明細1>>(stream, config); // List/Array, Stream available

var 明細 = new 入出金取引明細1();
明細.Header
    .Set勘定日開始(new DateOnly(2025, 1, 1))
    .Set銀行コード(9999)
    .Set支店コード(999)
    .Set口座番号(1234567);
    // .SetXXX ...
// Non-fluent approach:
// 明細.Header.勘定日開始 = new DateOnly(2025, 1, 1);
// 明細.Header.銀行コード = 9999;
// 明細.Header.支店コード = 999;
// 明細.Header.口座番号 = 1234567;

var data = new 入出金取引明細Data1();
data
    .Set入払区分(1)
    .Set勘定日(new DateOnly(2025, 1, 1))
    .Set取引金額(1000);
    // .SetXXX ...
明細.DataList.Add(data);
明細.SetTrailerValues(); // or 明細.Trailer.データレコード件数 = 1; ...
明細.SetEndValues(); // or 明細.End.レコード総件数 = 1; ...

await writer.WriteAsync(明細);
```

## 複数口座（複数のヘッダー～トレーラ）

全銀ファイルは「(ヘッダー → データ → トレーラ) の繰り返し → エンド」の構成です。
口座ごと（依頼ごと）にヘッダー～トレーラの組が繰り返され、エンド・レコードはファイル末尾に1件だけです。

```cs
// 読み込み: 組ごとに1つのシーケンスになる（End は全シーケンスに同じ内容が入る）
var reader = new ZenginReader<List<入出金取引明細1>>("入出金取引明細.txt");
var 明細List = await reader.ReadAsync();
// 単一型（ZenginReader<入出金取引明細1>）で複数の組を含むファイルを読むと InvalidOperationException

// 書き込み: エンド・レコードは最後のシーケンスの End を1件だけ書き込む
入出金取引明細1.SetEndValues(明細List); // レコード総件数・口座数をファイル全体で設定
// 書き込み先は読み込み元とは別のファイルにする（書き込み開始時にファイルが作り直されるため）
await new ZenginWriter<List<入出金取引明細1>>("入出金取引明細_出力.txt").WriteAsync(明細List);
```

## 入力チェック

* 書き込み時、数字項目（N）が負数・小数・桁あふれの場合、文字項目（C）が桁数（Shift_JIS のバイト数）を超える場合は例外になります。
  * `ZenginWriter.WriteAsync()` では `CsvHelper.TypeConversion.TypeConverterException` になり、原因の `ArgumentOutOfRangeException` は `InnerException` に入ります（例外に項目の情報が含まれます）。
  * `GetXxx()` では `ArgumentOutOfRangeException` をそのまま投げます。
* 読み込み時、改行（CR+LF / LF / CR）あり・改行なしの固定長の両方に対応し、末尾の EOF(0x1A) は無視します。
  改行なしの固定長で、ファイル末尾だけに改行がある場合も固定長として読み込みます。
  EOF の後に改行・空白以外のデータがある場合は `FormatException` になります。
* 末尾の空白が削られた行は空白で補って読み込みます。ただし、行末が数字項目の途中にあり、その項目に値が残っている場合は欠損とみなして `FormatException` になります。
* 読み込み時、途中で切れた2バイト文字や項目をまたぐ2バイト文字など、Shift_JIS として不正なバイト列は代替文字にせず `FormatException` になります。
* `SetXxx(string)` の数値は、3桁区切りのカンマ（例: `"1,000"`）を受け付けます。カンマの位置が不正な場合（例: `"12,34"`）は `FormatException` になります。
* 読み込み時、エンド・レコードがない、トレーラがない、レコード長が不正などの場合は `FormatException` になります。
  ただし、レコードが1件もない空のファイルは、例外にせず空の結果（List/Array は空のコレクション、単一型は `null`）を返します。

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

※ `WriteAsync()` は `CsvHelper.TypeConversion.TypeConverterException`（`InnerException` が `ArgumentOutOfRangeException`）、`GetXxx()` は `ArgumentOutOfRangeException` を投げます。

負の残高は、全銀の仕様どおり貸越区分で符号を表し、残高には絶対値を設定してください。
