using System;
using Diva.Zengin.Converters;
using JetBrains.Annotations;
using Xunit;

namespace Diva.Zengin.Tests.Converters;

[TestSubject(typeof(NumberConverter))]
public class NumberConverterTest
{
    private enum TestEnum
    {
        One = 1,
        Two = 2,
        Three = 3
    }

    [Fact]
    public void ConvertFromString_NullOrEmptyString_ReturnsDefault()
    {
        Assert.Null(NumberConverter.ConvertFromString<int?>(null));
        Assert.Null(NumberConverter.ConvertFromString<int?>(string.Empty));
        Assert.Null(NumberConverter.ConvertFromString<int?>("   "));
    }

    [Fact]
    public void ConvertFromString_ValidInteger_ReturnsCorrectValue()
    {
        Assert.Equal(123, NumberConverter.ConvertFromString<int>("123"));
        Assert.Equal(123, NumberConverter.ConvertFromString<int?>("123"));
    }

    [Fact]
    public void ConvertFromString_ValidDecimal_ReturnsCorrectValue()
    {
        Assert.Equal(12345m, NumberConverter.ConvertFromString<decimal>("12345"));
        Assert.Equal(12345m, NumberConverter.ConvertFromString<decimal?>("12345"));
    }

    [Fact]
    public void ConvertFromString_EnumByNumber_ReturnsCorrectEnum()
    {
        Assert.Equal(TestEnum.Two, NumberConverter.ConvertFromString<TestEnum>("2"));
        Assert.Equal(TestEnum.Three, NumberConverter.ConvertFromString<TestEnum>("003"));
    }

    [Fact]
    public void ConvertToString_NullValue_ReturnsSpaces()
    {
        Assert.Equal("   ", NumberConverter.ConvertToString(null, 3));
        Assert.Equal("     ", NumberConverter.ConvertToString(null, 5));
    }

    [Fact]
    public void ConvertToString_EnumValue_ReturnsNumberWithPadding()
    {
        Assert.Equal("01", NumberConverter.ConvertToString(TestEnum.One, 2));
        Assert.Equal("002", NumberConverter.ConvertToString(TestEnum.Two, 3));
    }

    [Fact]
    public void ConvertToString_DecimalValue_ReturnsFormattedString()
    {
        Assert.Equal("123", NumberConverter.ConvertToString(123m, 3));
        Assert.Equal("0123", NumberConverter.ConvertToString(123m, 4));
    }

    [Fact]
    public void ConvertToString_IntegerValue_ReturnsFormattedString()
    {
        Assert.Equal("123", NumberConverter.ConvertToString(123, 3));
        Assert.Equal("0456", NumberConverter.ConvertToString(456, 4));
    }
    
    [Fact]
    public void ConvertToString_ZeroAndMaxValue_ReturnsFormattedString()
    {
        Assert.Equal("000", NumberConverter.ConvertToString(0, 3));
        Assert.Equal("999", NumberConverter.ConvertToString(999, 3));
        Assert.Equal("9999999999", NumberConverter.ConvertToString(9999999999m, 10));
        Assert.Equal("0000000123", NumberConverter.ConvertToString(123L, 10));
    }

    [Fact]
    public void ConvertToString_NegativeValue_Throws()
    {
        // 符号を黙って落とすと金額が変わってしまうため例外とする
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(-123, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(-1m, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(int.MinValue, 10));
    }

    [Fact]
    public void ConvertToString_FractionalValue_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(1.5m, 3));
    }

    [Theory]
    [InlineData(1234, 3)]
    [InlineData(123456, 4)]
    public void ConvertToString_IntegerOverflow_Throws(int value, int count)
    {
        // 上位桁を黙って切り捨てると別の値になるため例外とする
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(value, count));
    }

    [Fact]
    public void ConvertToString_DecimalOverflow_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString(12345678901m, 10));
    }

    [Fact]
    public void ConvertToString_EnumOverflow_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberConverter.ConvertToString((TestEnum)10, 1));
    }
}