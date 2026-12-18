using System;
using System.Collections.Generic;
using Diva.Zengin.Converters;
using Diva.Zengin.Records;
using Xunit;

namespace Diva.Zengin.Tests;

/// <summary>
/// 生成されたセッター・ゲッター、和暦変換、エンド・レコードの件数設定のテスト。
/// </summary>
public class RecordHelperTest
{
    [Fact]
    public void SetNullableFromString_Blank_SetsNull()
    {
        var header = new 総合振込Header().Set口座番号(123).Set口座番号("");
        Assert.Null(header.口座番号);

        header.Set口座番号("  ");
        Assert.Null(header.口座番号);
    }

    [Fact]
    public void SetFromString_Valid_SetsValue()
    {
        var header = new 総合振込Header()
            .Set口座番号("0001234")
            .Set振込依頼人コード("1,000");

        Assert.Equal(1234, header.口座番号);
        Assert.Equal(1000m, header.振込依頼人コード);
    }

    [Fact]
    public void SetFromString_Invalid_Throws()
    {
        // 解析できない文字列を黙って無視しない
        Assert.Throws<FormatException>(() => new 総合振込Header().Set口座番号("abc"));
        Assert.Throws<FormatException>(() => new 総合振込Header().Set取組日("12.5"));
    }

    [Fact]
    public void Getter_Valid_ReturnsFixedLengthString()
    {
        var header = new 総合振込Header().Set口座番号(1234).Set振込依頼人名("ﾃｽﾄ");

        Assert.Equal("0001234", header.Get口座番号());
        Assert.Equal("ﾃｽﾄ".PadRight(40), header.Get振込依頼人名());
    }

    [Fact]
    public void Getter_Overflow_ThrowsArgumentOutOfRange()
    {
        // 以前は NullReferenceException になっていた
        var header = new 総合振込Header().Set口座番号(12345678).Set振込依頼人名(new string('A', 41));

        Assert.Throws<ArgumentOutOfRangeException>(() => header.Get口座番号());
        Assert.Throws<ArgumentOutOfRangeException>(() => header.Get振込依頼人名());
    }

    [Fact]
    public void Convert和暦日付_NextYear_IsAccepted()
    {
        // 年末作成のファイルに翌年の日付が含まれるケース
        var jst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"));
        var nextYear = jst.Year + 1;
        var eraYear = nextYear - 2018; // 令和

        var result = 和暦To西暦Converter.Convert和暦日付ToDateOnly($"{eraYear:00}0104");

        Assert.Equal(new DateOnly(nextYear, 1, 4), result);
    }

    [Fact]
    public void 入出金取引明細_SetEndValues_SingleAccount()
    {
        var sequence = new 入出金取引明細1();
        sequence.DataList.Add(new 入出金取引明細Data1());
        sequence.DataList.Add(new 入出金取引明細Data1());

        sequence.SetEndValues();

        Assert.Equal(5m, sequence.End.レコード総件数); // H + D×2 + T + E
        Assert.Equal(1, sequence.End.口座数);
    }

    [Fact]
    public void 入出金取引明細_SetEndValues_MultipleAccounts()
    {
        var a = new 入出金取引明細1();
        a.DataList.Add(new 入出金取引明細Data1());
        var b = new 入出金取引明細1();
        b.DataList.Add(new 入出金取引明細Data1());
        b.DataList.Add(new 入出金取引明細Data1());

        入出金取引明細1.SetEndValues(new List<入出金取引明細1> { a, b });

        // (H + D + T) + (H + D×2 + T) + E
        Assert.All(new[] { a, b }, x =>
        {
            Assert.Equal(8m, x.End.レコード総件数);
            Assert.Equal(2, x.End.口座数);
        });
    }
}
