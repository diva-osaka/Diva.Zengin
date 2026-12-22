using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Diva.Zengin.Configuration;
using Diva.Zengin.Records;
using Xunit;

namespace Diva.Zengin.Tests;

/// <summary>
/// 全銀ファイルの構成「(ヘッダー → データ* → トレーラ)+ → エンド」と、
/// 固定長レコードの切り出し（改行の有無・EOF・Shift_JIS バイト数）のテスト。
/// </summary>
public class ZenginFileStructureTest
{
    private static readonly Encoding Sjis = GetSjis();

    private static Encoding GetSjis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding("shift_jis");
    }

    private static readonly DateOnly Date = new(2025, 1, 6);

    private static 振込入金通知A Create振込入金通知(int 口座番号, params decimal[] 金額)
    {
        var sequence = new 振込入金通知A();
        sequence.Header
            .Set種別コード(1)
            .Set作成日(Date).Set勘定日開始(Date).Set勘定日終了(Date)
            .Set銀行コード(1).Set支店コード(1).Set預金種目(1)
            .Set口座番号(口座番号)
            .Set口座名("ｶ)ﾃｽﾄ");
        foreach (var x in 金額)
        {
            sequence.DataList.Add(new 振込入金通知DataA()
                .Set勘定日(Date).Set起算日(Date)
                .Set金額(x)
                .Set振込依頼人名("ﾌﾘｺﾐ ﾀﾛｳ"));
        }

        sequence.SetTrailerValues();
        sequence.SetEndValues();
        return sequence;
    }

    private static async Task<byte[]> WriteAsync<T>(T value, FileFormat format = FileFormat.Zengin)
    {
        using var stream = new MemoryStream();
        await new ZenginWriter<T>(stream, new ZenginConfiguration { FileFormat = format }).WriteAsync(value);
        return stream.ToArray();
    }

    private static async Task<T?> ReadAsync<T>(byte[] bytes, FileFormat format = FileFormat.Zengin) =>
        await new ZenginReader<T>(new MemoryStream(bytes), new ZenginConfiguration { FileFormat = format })
            .ReadAsync();

    private static List<string> Lines(byte[] bytes) =>
        Sjis.GetString(bytes).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).ToList();

    private static byte[] Join(IEnumerable<string> lines, string newLine = "\r\n") =>
        Sjis.GetBytes(string.Join(newLine, lines) + newLine);

    /// <summary>
    /// 1口座分のファイル（ヘッダー, データ×件数, トレーラ, エンド）の行
    /// </summary>
    private static async Task<List<string>> SingleAccountLinesAsync(int 口座番号, params decimal[] 金額) =>
        Lines(await WriteAsync(Create振込入金通知(口座番号, 金額)));

    // ---------------------------------------------------------------
    // 複数口座（複数のヘッダー～トレーラの組）
    // ---------------------------------------------------------------

    [Fact]
    public async Task Read_MultipleGroupsWithSingleEnd_SplitsIntoSequences()
    {
        var a = await SingleAccountLinesAsync(1111111, 100, 200);
        var b = await SingleAccountLinesAsync(2222222, 300);
        // H D D T H D T E
        var file = Join(a.Take(4).Concat(b.Take(3)).Append(a[^1]));

        var result = await ReadAsync<List<振込入金通知A>>(file);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Equal(1111111, result[0].Header.口座番号);
        Assert.Equal([100m, 200m], result[0].DataList.Select(x => x.金額));
        Assert.Equal(300m, result[0].Trailer.振込合計金額);
        Assert.Equal(2222222, result[1].Header.口座番号);
        Assert.Equal([300m], result[1].DataList.Select(x => x.金額));
        Assert.Equal(300m, result[1].Trailer.振込合計金額);
        Assert.All(result, x => Assert.Equal(データ区分.End, x.End.データ区分));
    }

    [Fact]
    public async Task Read_GroupsEachWithEnd_SplitsIntoSequences()
    {
        // 従来の書き込み結果（H D T E H D T E）も読めること
        var a = await SingleAccountLinesAsync(1111111, 100);
        var b = await SingleAccountLinesAsync(2222222, 200);
        var result = await ReadAsync<振込入金通知A[]>(Join(a.Concat(b)));

        Assert.NotNull(result);
        Assert.Equal([1111111, 2222222], result.Select(x => x.Header.口座番号));
    }

    [Fact]
    public async Task Read_SingleTypeWithMultipleGroups_Throws()
    {
        // 単一型で読むと2口座目以降を取りこぼすため例外とする
        var a = await SingleAccountLinesAsync(1111111, 100);
        var b = await SingleAccountLinesAsync(2222222, 200);
        var file = Join(a.Take(3).Concat(b));

        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync<振込入金通知A>(file));
    }

    [Fact]
    public async Task Read_入出金取引明細_MultipleAccounts()
    {
        static 入出金取引明細1 Create(decimal 口座番号)
        {
            var sequence = new 入出金取引明細1();
            sequence.Header
                .Set種別コード区分(3)
                .Set作成日(Date).Set勘定日開始(Date).Set勘定日終了(Date)
                .Set口座番号(口座番号);
            sequence.DataList.Add(new 入出金取引明細Data1()
                .Set勘定日(Date).Set預入払出日(Date).Set入払区分(1).Set取引金額(口座番号));
            sequence.SetTrailerValues();
            return sequence;
        }

        var list = new List<入出金取引明細1> { Create(1), Create(2), Create(3) };
        入出金取引明細1.SetEndValues(list);

        var bytes = await WriteAsync(list);
        var lines = Lines(bytes);

        // エンド・レコードはファイル末尾に1件だけ
        Assert.Equal(10, lines.Count);
        Assert.Single(lines, x => x[0] == '9');
        Assert.Equal('9', lines[^1][0]);

        var result = await ReadAsync<List<入出金取引明細1>>(bytes);
        Assert.NotNull(result);
        Assert.Equal([1m, 2m, 3m], result.Select(x => x.Header.口座番号));
        Assert.Equal([1m, 2m, 3m], result.Select(x => x.DataList.Single().取引金額));
        Assert.All(result, x => Assert.Equal(3, x.End.口座数));
        Assert.All(result, x => Assert.Equal(10m, x.End.レコード総件数));
    }

    [Theory]
    [InlineData(FileFormat.Zengin)]
    [InlineData(FileFormat.Csv)]
    public async Task WriteRead_MultipleSequences_RoundTrip(FileFormat format)
    {
        var list = new List<総合振込>();
        for (var i = 1; i <= 2; i++)
        {
            var sequence = new 総合振込();
            sequence.Header.Set種別コード(21).Set振込依頼人コード(i).Set取組日(106);
            sequence.DataList.Add(new 総合振込Data().Set受取人名("ｳｹﾄﾘ").Set振込金額(1000 * i).Set識別表示(true)
                .SetEDI情報("EDI"));
            sequence.DataList.Add(new 総合振込Data().Set受取人名("ｳｹﾄﾘ2").Set振込金額(10 * i).Set顧客コード1(5));
            sequence.SetTrailerValues();
            sequence.SetEndValues();
            list.Add(sequence);
        }

        var result = await ReadAsync<List<総合振込>>(await WriteAsync(list, format), format);

        Assert.NotNull(result);
        Assert.Equal([1m, 2m], result.Select(x => x.Header.振込依頼人コード));
        Assert.Equal([1010m, 2020m], result.Select(x => x.Trailer.合計金額));
        Assert.Equal("EDI", result[1].DataList[0].EDI情報);
        Assert.Equal(5m, result[1].DataList[1].顧客コード1);
    }

    // ---------------------------------------------------------------
    // ファイル構成の異常
    // ---------------------------------------------------------------

    [Fact]
    public async Task Read_MissingEnd_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        var file = Join(lines.Take(lines.Count - 1));

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(file));
        Assert.Contains("end record", ex.Message);
    }

    [Fact]
    public async Task Read_MissingTrailer_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        var file = Join(new[] { lines[0], lines[1], lines[3] });

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(file));
    }

    [Fact]
    public async Task Read_DataBeforeHeader_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        var file = Join(new[] { lines[1], lines[0], lines[2], lines[3] });

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(file));
    }

    // ---------------------------------------------------------------
    // レコードの切り出し
    // ---------------------------------------------------------------

    [Fact]
    public async Task Read_EofMarker_IsIgnored()
    {
        var bytes = await WriteAsync(Create振込入金通知(1, 100));
        var withEof = bytes.Append((byte)0x1A).ToArray();

        var result = await ReadAsync<振込入金通知A>(withEof);

        Assert.NotNull(result);
        Assert.Equal(100m, result.DataList.Single().金額);
    }

    [Fact]
    public async Task Read_WithoutNewLines_ReadsFixedLengthRecords()
    {
        var lines = await SingleAccountLinesAsync(1, 100, 200);
        var file = Sjis.GetBytes(string.Concat(lines)).Append((byte)0x1A).ToArray();

        var result = await ReadAsync<振込入金通知A>(file);

        Assert.NotNull(result);
        Assert.Equal([100m, 200m], result.DataList.Select(x => x.金額));
    }

    [Fact]
    public async Task Read_WithoutNewLines_LengthNotMultipleOfRecordLength_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        var file = Sjis.GetBytes(string.Concat(lines) + "9");

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(file));
    }

    private static async Task<byte[]> 総合振込FixedLengthBodyAsync()
    {
        // 総合振込（各120バイト）のヘッダー・データ×2・トレーラ・エンドを改行なしで連結
        var sequence = new 総合振込();
        sequence.Header.Set種別コード(21).Set取組日(106).Set振込依頼人名("ｲﾗｲﾆﾝ");
        sequence.DataList.Add(new 総合振込Data().Set受取人名("ｳｹﾄﾘ1").Set振込金額(1000));
        sequence.DataList.Add(new 総合振込Data().Set受取人名("ｳｹﾄﾘ2").Set振込金額(2000).Set識別表示(true)
            .SetEDI情報("EDI"));
        sequence.SetTrailerValues();
        sequence.SetEndValues();
        return Sjis.GetBytes(string.Concat(Lines(await WriteAsync(sequence))));
    }

    private static void Assert総合振込(総合振込? result)
    {
        Assert.NotNull(result);
        Assert.Equal("ｲﾗｲﾆﾝ", result.Header.振込依頼人名);
        Assert.Equal(["ｳｹﾄﾘ1", "ｳｹﾄﾘ2"], result.DataList.Select(x => x.受取人名));
        Assert.Equal([1000m, 2000m], result.DataList.Select(x => x.振込金額));
        Assert.Equal("EDI", result.DataList[1].EDI情報);
        Assert.Equal(3000m, result.Trailer.合計金額);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\r\n\r\n")]
    [InlineData("\r\n\u001a")]
    public async Task Read_FixedLengthWithTrailingNewLineOnly_ReadsSameAsWithoutNewLine(string trailer)
    {
        // エディタなどが最終改行を追加しても、改行なし固定長として同じ明細を読み込めること
        var file = (await 総合振込FixedLengthBodyAsync()).Concat(Encoding.ASCII.GetBytes(trailer)).ToArray();

        Assert総合振込(await ReadAsync<総合振込>(file));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n")]
    public async Task Read_FixedLengthMissingOneByte_Throws(string trailer)
    {
        var body = await 総合振込FixedLengthBodyAsync();
        var file = body[..^1].Concat(Encoding.ASCII.GetBytes(trailer)).ToArray();

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<総合振込>(file));
    }

    [Fact]
    public async Task Read_FixedLengthWithTrailingNewLine_DataAfterEof_Throws()
    {
        var body = await 総合振込FixedLengthBodyAsync();
        var file = body.Concat(Encoding.ASCII.GetBytes("\r\n\u001a")).Concat(body).ToArray();

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<List<総合振込>>(file));
    }

    [Fact]
    public async Task Read_LastLineTrimmedWithTrailingNewLine_IsAccepted()
    {
        // 改行区切りのファイルで、最終行（エンド）の末尾の空白が削られ、最終改行がある場合も読み込めること
        // 振込入金通知のエンド・レコードはダミーのみなので、"9" だけの行でもよい
        var lines = await SingleAccountLinesAsync(1, 100);
        var file = Join(lines.Take(3).Append("9"));

        var result = await ReadAsync<振込入金通知A>(file);

        Assert.NotNull(result);
        Assert.Equal(100m, result.DataList.Single().金額);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    public async Task Read_OtherNewLines(string newLine)
    {
        var lines = await SingleAccountLinesAsync(1, 100);

        var result = await ReadAsync<振込入金通知A>(Join(lines, newLine));

        Assert.NotNull(result);
        Assert.Equal(100m, result.DataList.Single().金額);
    }

    [Fact]
    public async Task Read_BlankLines_AreIgnored()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        lines.Insert(2, "");
        lines.Add("   ");

        var result = await ReadAsync<振込入金通知A>(Join(lines));

        Assert.NotNull(result);
        Assert.Single(result.DataList);
    }

    [Fact]
    public async Task Read_TrailingSpacesTrimmed_IsAccepted()
    {
        // 末尾のダミー（空白）が削られている行は許容する
        var lines = (await SingleAccountLinesAsync(1, 100)).Select(x => x.TrimEnd()).ToList();

        var result = await ReadAsync<振込入金通知A>(Join(lines));

        Assert.NotNull(result);
        Assert.Equal(100m, result.DataList.Single().金額);
    }

    [Fact]
    public async Task Read_TooShortRecord_Throws()
    {
        // 必須の数字項目（うち他店券金額: 30～39バイト目）まで欠けている行はエラー
        var lines = await SingleAccountLinesAsync(1, 100);
        lines[1] = lines[1][..35];

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(Join(lines)));
        Assert.Contains("Record 2", ex.Message);
    }

    [Fact]
    public async Task Read_TooLongRecord_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        lines[1] += "X";

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(Join(lines)));
        Assert.Contains("Record 2", ex.Message);
    }

    [Fact]
    public async Task Read_UnknownDataType_Throws()
    {
        var lines = await SingleAccountLinesAsync(1, 100);
        lines[1] = "X" + lines[1][1..];

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(Join(lines)));
    }

    [Fact]
    public async Task WriteRead_DoubleByteCharacters_CountedInBytes()
    {
        // 全角文字は Shift_JIS で2バイト。レコード長はバイト数で200になること。
        var sequence = Create振込入金通知(1, 100);
        sequence.Header.Set口座名("テスト");
        sequence.DataList[0].Set振込依頼人名("全角");

        var bytes = await WriteAsync(sequence);

        Assert.Equal(4 * 202, bytes.Length); // 200バイト + CRLF
        var result = await ReadAsync<振込入金通知A>(bytes);
        Assert.NotNull(result);
        Assert.Equal("テスト", result.Header.口座名);
        Assert.Equal("全角", result.DataList[0].振込依頼人名);
        Assert.Equal(100m, result.DataList[0].金額);
    }

    private static async Task<List<byte[]>> LineBytesAsync(振込入金通知A sequence)
    {
        var bytes = await WriteAsync(sequence);
        return Enumerable.Range(0, bytes.Length / 202).Select(i => bytes[(i * 202)..(i * 202 + 200)]).ToList();
    }

    private static byte[] JoinBytes(IEnumerable<byte[]> lines) =>
        lines.SelectMany(x => x.Concat(new byte[] { 0x0D, 0x0A })).ToArray();

    [Fact]
    public async Task Read_RecordEndsInMiddleOfDoubleByteCharacter_Throws()
    {
        // 振込依頼人名（50～97バイト目）の "テ" の1バイト目で行が切れている
        var sequence = Create振込入金通知(1, 100);
        sequence.DataList[0].Set振込依頼人名("テ");
        var lines = await LineBytesAsync(sequence);
        lines[1] = lines[1][..50];

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(JoinBytes(lines)));
        Assert.Contains("Shift_JIS", ex.Message);
    }

    [Fact]
    public async Task Read_DoubleByteCharacterAcrossFields_Throws()
    {
        // 振込依頼人名（50～97バイト目）と仕向銀行名（98バイト目～）をまたぐ2バイト文字
        var lines = await LineBytesAsync(Create振込入金通知(1, 100));
        var te = Sjis.GetBytes("テ");
        lines[1][96] = te[0];
        lines[1][97] = te[1];

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<振込入金通知A>(JoinBytes(lines)));
        Assert.Contains("Shift_JIS", ex.Message);
    }

    [Fact]
    public async Task Read_TrimmedLineWithDoubleByteCharacter_IsAccepted()
    {
        // 2バイト文字の後ろの空白だけが削られた行は読み込める
        var sequence = Create振込入金通知(1, 100);
        sequence.DataList[0].Set振込依頼人名("テ");
        var lines = await LineBytesAsync(sequence);
        lines[1] = lines[1][..51];

        var result = await ReadAsync<振込入金通知A>(JoinBytes(lines));

        Assert.NotNull(result);
        Assert.Equal("テ", result.DataList[0].振込依頼人名);
    }

    // ---------------------------------------------------------------
    // 書き込み時の桁あふれ
    // ---------------------------------------------------------------

    private static bool HasInner<TException>(Exception? ex) where TException : Exception
    {
        for (; ex != null; ex = ex.InnerException)
        {
            if (ex is TException)
                return true;
        }

        return false;
    }

    [Theory]
    [InlineData(FileFormat.Zengin)]
    [InlineData(FileFormat.Csv)]
    public async Task Write_AmountOverflow_Throws(FileFormat format)
    {
        // 振込金額 N(10) に11桁
        var sequence = new 総合振込();
        sequence.DataList.Add(new 総合振込Data().Set受取人名("X").Set振込金額(12345678901m));

        // WriteAsync() は項目情報付きの TypeConverterException を投げ、原因は InnerException に入る
        var ex = await Assert.ThrowsAsync<CsvHelper.TypeConversion.TypeConverterException>(
            () => WriteAsync(sequence, format));
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
    }

    [Fact]
    public async Task Write_NegativeAmount_Throws()
    {
        var sequence = Create振込入金通知(1, -100);

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => WriteAsync(sequence));
        Assert.True(HasInner<ArgumentOutOfRangeException>(ex), ex.ToString());
    }

    [Fact]
    public async Task Write_TooLongString_Throws()
    {
        // 振込依頼人名 C(40) に41文字
        var sequence = new 総合振込();
        sequence.Header.Set振込依頼人名(new string('A', 41));

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => WriteAsync(sequence));
        Assert.True(HasInner<ArgumentOutOfRangeException>(ex), ex.ToString());
    }

    [Fact]
    public async Task Read_DataAfterEof_Throws()
    {
        // ファイルを EOF でつなぐと、EOF 以降の口座を黙って取りこぼすため例外とする
        var a = await WriteAsync(Create振込入金通知(1111111, 100));
        var b = await WriteAsync(Create振込入金通知(2222222, 200));
        var file = a.Append((byte)0x1A).Concat(b).ToArray();

        await Assert.ThrowsAsync<FormatException>(() => ReadAsync<List<振込入金通知A>>(file));
    }

    [Fact]
    public async Task Read_EofFollowedByNewLinesAndSpaces_IsAccepted()
    {
        var bytes = await WriteAsync(Create振込入金通知(1, 100));
        var file = bytes.Concat(new byte[] { 0x1A, 0x0D, 0x0A, 0x20, 0x1A }).ToArray();

        var result = await ReadAsync<振込入金通知A>(file);

        Assert.NotNull(result);
    }

    private static async Task<List<string>> 総合振込LinesAsync()
    {
        var sequence = new 総合振込();
        sequence.Header.Set種別コード(21).Set取組日(106).Set預金種目(1).Set口座番号(1234567);
        sequence.DataList.Add(new 総合振込Data().Set受取人名("ｳｹﾄﾘ").Set振込金額(1000).Set顧客コード1(1234567890m));
        sequence.SetTrailerValues();
        sequence.SetEndValues();
        return Lines(await WriteAsync(sequence));
    }

    [Theory]
    [InlineData(0, 99)] // ヘッダーの口座番号（任意 N(7): 97～103バイト目）の途中まで
    [InlineData(1, 96)] // データの顧客コード1（任意 N(10): 92～101バイト目）の途中まで
    public async Task Read_RecordEndsInMiddleOfNumericField_Throws(int lineIndex, int length)
    {
        // 空白で補うと 1234567 → 123、1234567890 → 12345 のように別の値になるため例外とする
        var lines = await 総合振込LinesAsync();
        lines[lineIndex] = lines[lineIndex][..length];

        var ex = await Assert.ThrowsAsync<FormatException>(() => ReadAsync<総合振込>(Join(lines)));
        Assert.Contains("numeric field", ex.Message);
    }

    [Fact]
    public async Task Read_RecordEndsAtFieldBoundaryOrInBlankNumericField_IsAccepted()
    {
        var lines = await 総合振込LinesAsync();
        lines[0] = lines[0][..103]; // ヘッダー: 口座番号の末尾まで（ダミーを削除）
        lines[1] = lines[1][..101]; // データ: 顧客コード1の末尾まで

        var result = await ReadAsync<総合振込>(Join(lines));

        Assert.NotNull(result);
        Assert.Equal(1234567, result.Header.口座番号);
        Assert.Equal(1234567890m, result.DataList.Single().顧客コード1);
        Assert.Null(result.DataList.Single().顧客コード2);
    }

    [Fact]
    public async Task Write_AllRecordsHaveFixedLength()
    {
        var sequence = new 総合振込();
        sequence.Header.Set振込依頼人名(new string('A', 40)).Set取組日(1231);
        sequence.DataList.Add(new 総合振込Data().Set受取人名(new string('ｱ', 30)).Set振込金額(9999999999m));
        sequence.SetTrailerValues();
        sequence.SetEndValues();

        var lines = Lines(await WriteAsync(sequence));

        Assert.All(lines, x => Assert.Equal(120, Sjis.GetByteCount(x)));
    }
}
