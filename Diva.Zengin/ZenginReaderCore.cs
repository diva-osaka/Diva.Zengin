using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using Diva.Zengin.Configuration;
using Diva.Zengin.Converters;
using Diva.Zengin.Records;
using 総合振込Data = Diva.Zengin.Records.総合振込Data;
using 総合振込WriteData1 = Diva.Zengin.Records.総合振込WriteData1;
using 総合振込WriteData2 = Diva.Zengin.Records.総合振込WriteData2;

namespace Diva.Zengin;

internal class ZenginReaderCore<TSequence, THeader, TData, TTrailer, TEnd>
    where TSequence : ISequence<THeader, TData, TTrailer, TEnd>, new()
    where THeader : class, IRecord, IIndexToLengthMap, new()
    where TData : class, IRecord, IIndexToLengthMap, new()
    where TTrailer : class, IRecord, IIndexToLengthMap, new()
    where TEnd : class, IRecord, IIndexToLengthMap, new()
{
    private const byte Eof = 0x1A;
    private const byte Cr = 0x0D;
    private const byte Lf = 0x0A;
    private const byte Space = 0x20;

    /// <summary>
    /// 総合振込データ・レコードの識別表示の位置（0始まりのバイト位置）
    /// </summary>
    private const int 総合振込識別表示Position = 112;

    private readonly string? _path;
    private readonly Stream? _stream;

    public ZenginReaderCore(string path)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
    }

    public ZenginReaderCore(Stream stream)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public async Task<List<TSequence>> ReadAsync(ZenginConfiguration config)
    {
        var encoding = ShiftJis.Encoding;

        // 内部で作成したストリームのみを閉じる
        Stream? streamToClose = null;
        Stream streamToUse;

        if (_stream != null)
        {
            streamToUse = _stream; // 外部から提供されたストリームを使用
        }
        else if (_path != null)
        {
            streamToUse = File.OpenRead(_path); // 内部でストリームを作成
            streamToClose = streamToUse; // このストリームは閉じる必要がある
        }
        else
        {
            throw new InvalidOperationException("Both path and stream cannot be null.");
        }

        try
        {
            if (config.FileFormat == FileFormat.Zengin)
            {
                // 全銀フォーマットはバイト単位の固定長なので、バイト列のまま切り出してから CSV に変換する
                using var buffer = new MemoryStream();
                await streamToUse.CopyToAsync(buffer).ConfigureAwait(false);

                var csv = ConvertZenginToCsv(buffer.ToArray());
                using var csvReader = new StringReader(csv);
                return await ReadFromStreamReaderAsync(csvReader).ConfigureAwait(false);
            }
            else
            {
                using var reader = new StreamReader(streamToUse, encoding, leaveOpen: streamToClose == null);
                return await ReadFromStreamReaderAsync(reader).ConfigureAwait(false);
            }
        }
        finally
        {
            if (streamToClose != null)
                await streamToClose.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// ファイル構成「(ヘッダー → データ* → トレーラ)+ → エンド」に従ってシーケンスを組み立てる。
    /// ヘッダーからトレーラまでの1組を1つのシーケンスとし、エンド・レコードは直前の全シーケンスに設定する。
    /// </summary>
    private static async Task<List<TSequence>> ReadFromStreamReaderAsync(TextReader reader)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = false
        };

        using var csv = new CsvReader(reader, config);
        RegisterClassMaps(csv);

        var sequences = new List<TSequence>();
        var pending = new List<TSequence>(); // エンド・レコード待ちのシーケンス
        TSequence? current = default; // トレーラ待ちのシーケンス
        var recordNumber = 0;

        while (await csv.ReadAsync().ConfigureAwait(false))
        {
            recordNumber++;
            var dataType = ParseDataType(csv.GetField(0), recordNumber);

            switch (dataType)
            {
                case データ区分.Header:
                    if (current != null)
                        throw new FormatException(
                            $"Record {recordNumber}: header record appeared before the trailer record of the previous group.");
                    current = new TSequence { Header = csv.GetRecord<THeader>() };
                    break;

                case データ区分.Data:
                    if (current == null)
                        throw new FormatException($"Record {recordNumber}: data record appeared outside of a header/trailer group.");
                    current.DataList.Add(csv.GetRecord<TData>());
                    break;

                case データ区分.Trailer:
                    if (current == null)
                        throw new FormatException($"Record {recordNumber}: trailer record appeared without a header record.");
                    current.Trailer = csv.GetRecord<TTrailer>();
                    pending.Add(current);
                    current = default;
                    break;

                case データ区分.End:
                    if (current != null)
                        throw new FormatException($"Record {recordNumber}: end record appeared before the trailer record.");
                    if (pending.Count == 0)
                        throw new FormatException($"Record {recordNumber}: end record appeared without a header/trailer group.");
                    foreach (var sequence in pending)
                        sequence.End = csv.GetRecord<TEnd>();
                    sequences.AddRange(pending);
                    pending.Clear();
                    break;

                default:
                    throw new FormatException($"Record {recordNumber}: unknown data type: {dataType}");
            }
        }

        if (current != null || pending.Count > 0)
            throw new FormatException("The end record is missing. The file may be truncated.");

        return sequences;
    }

    private static データ区分 ParseDataType(string? field, int recordNumber)
    {
        if (!int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out var dataTypeValue))
            throw new FormatException($"Record {recordNumber}: the first field '{field}' is not a numeric data type identifier.");

        if (!Enum.IsDefined(typeof(データ区分), dataTypeValue))
            throw new FormatException($"Record {recordNumber}: unknown data type: {dataTypeValue}");

        return (データ区分)dataTypeValue;
    }

    private static void RegisterClassMaps(CsvReader csv)
    {
        if (typeof(TSequence) == typeof(総合振込))
        {
            csv.Context.RegisterClassMap<総合振込DataReadMap>();
        }
    }

    /// <summary>
    /// 全銀テキスト形式（Shift_JIS 固定長）を CSV 形式の文字列に変換します。
    /// 改行（CR/LF/CRLF）区切り・改行なし固定長の両方に対応し、EOF(0x1A) 以降は無視します。
    /// </summary>
    internal static string ConvertZenginToCsv(byte[] bytes)
    {
        var sb = new StringBuilder();
        var recordNumber = 0;
        foreach (var record in SplitRecords(bytes))
        {
            recordNumber++;
            sb.Append(ConvertRecordToCsv(record, recordNumber)).Append("\r\n");
        }

        return sb.ToString();
    }

    private static readonly int RecordLength = THeader.GetIndexToLengthMap().Values.Sum();

    private static IEnumerable<byte[]> SplitRecords(byte[] bytes)
    {
        // EOF(0x1A) 以降は無視する。Shift_JIS の2バイト目に 0x1A は現れない。
        // ただし EOF の後に改行・空白以外のデータが残る場合は、取りこぼしを防ぐため例外とする。
        var length = Array.IndexOf(bytes, Eof);
        if (length < 0)
        {
            length = bytes.Length;
        }
        else if (bytes.Skip(length).Any(b => b is not (Eof or Cr or Lf or Space)))
        {
            throw new FormatException("Data was found after the EOF (0x1A) marker.");
        }

        var recordLength = RecordLength;

        // 改行なし固定長で、ファイル末尾だけに改行が付いている場合（エディタが最終改行を追加した場合など）も
        // 固定長として読み込む。末尾の改行を除いた本文に改行がない場合は固定長とみなす。
        var contentLength = length;
        while (contentLength > 0 && bytes[contentLength - 1] is Cr or Lf)
            contentLength--;

        var hasInnerNewLine = Array.IndexOf(bytes, Lf, 0, contentLength) >= 0 ||
                              Array.IndexOf(bytes, Cr, 0, contentLength) >= 0;
        if (hasInnerNewLine)
        {
            var start = 0;
            while (start < length)
            {
                var end = start;
                while (end < length && bytes[end] != Cr && bytes[end] != Lf)
                    end++;

                var line = bytes[start..end];
                if (!IsBlank(line))
                    yield return line;

                // CRLF / LF / CR を1つの改行として読み飛ばす
                if (end < length && bytes[end] == Cr && end + 1 < length && bytes[end + 1] == Lf)
                    end++;
                start = end + 1;
            }
        }
        else
        {
            // 改行なし固定長（末尾の改行は除く）
            length = contentLength;
            var position = 0;
            while (position + recordLength <= length)
            {
                yield return bytes[position..(position + recordLength)];
                position += recordLength;
            }

            if (!IsBlank(bytes[position..length]))
                throw new FormatException(
                    $"The file length is not a multiple of the record length ({recordLength} bytes).");
        }
    }

    private static bool IsBlank(byte[] bytes) => bytes.All(b => b == Space);

    private static string ConvertRecordToCsv(byte[] record, int recordNumber)
    {
        var dataType = ParseDataType(((char)record[0]).ToString(), recordNumber);
        var recordLength = RecordLength;

        var (indexToLengthMap, recordType) = dataType switch
        {
            データ区分.Header => (THeader.GetIndexToLengthMap(), typeof(THeader)),
            データ区分.Data when typeof(TData) == typeof(総合振込Data) =>
                record.Length > 総合振込識別表示Position && record[総合振込識別表示Position] == (byte)'Y'
                    ? (総合振込WriteData1.GetIndexToLengthMap(), typeof(総合振込WriteData1))
                    : (総合振込WriteData2.GetIndexToLengthMap(), typeof(総合振込WriteData2)),
            データ区分.Data => (TData.GetIndexToLengthMap(), typeof(TData)),
            データ区分.Trailer => (TTrailer.GetIndexToLengthMap(), typeof(TTrailer)),
            データ区分.End => (TEnd.GetIndexToLengthMap(), typeof(TEnd)),
            _ => throw new FormatException($"Record {recordNumber}: unknown data type: {dataType}")
        };

        if (record.Length > recordLength)
            throw new FormatException(
                $"Record {recordNumber}: record length is {record.Length} bytes, expected {recordLength} bytes.");

        if (record.Length < recordLength)
        {
            // 末尾の空白が削られている場合は空白で補う。
            // ただし必須の数字項目（空白にならない項目）が欠けている場合はレコードの欠損とみなす。
            if (record.Length < PropertyAnalyzer.GetMinimumRecordLength(recordType, indexToLengthMap))
                throw new FormatException(
                    $"Record {recordNumber}: record length is {record.Length} bytes, expected {recordLength} bytes.");

            // 数字項目は右詰め・残り前「0」なので、末尾の空白削除で途中が欠けることはない。
            // 行末が数字項目の途中にあり、その項目に値が残っている場合は欠損とみなす（空白で補うと別の値になる）。
            var numericIndexes = PropertyAnalyzer.GetNumericIndexes(recordType).Numeric;
            var fieldStart = 0;
            foreach (var (index, length) in indexToLengthMap)
            {
                var fieldEnd = fieldStart + length;
                if (fieldStart < record.Length && record.Length < fieldEnd)
                {
                    if (numericIndexes.Contains(index) && !IsBlank(record[fieldStart..]))
                        throw new FormatException(
                            $"Record {recordNumber}: record length is {record.Length} bytes, expected {recordLength} bytes. The record ends in the middle of a numeric field.");
                    break;
                }

                fieldStart = fieldEnd;
            }

            var padded = new byte[recordLength];
            Array.Fill(padded, Space);
            record.CopyTo(padded, 0);
            record = padded;
        }

        var fields = new List<string>(indexToLengthMap.Count);
        var startPos = 0;
        foreach (var length in indexToLengthMap.Values) // SortedDictionary なのでインデックス順
        {
            try
            {
                // 不正なバイト列（途中で切れた2バイト文字、項目をまたぐ2バイト文字など）は代替文字にせず例外とする
                fields.Add(ShiftJis.StrictEncoding.GetString(record, startPos, length));
            }
            catch (DecoderFallbackException ex)
            {
                throw new FormatException(
                    $"Record {recordNumber}: invalid Shift_JIS byte sequence at bytes {startPos + 1}-{startPos + length}.",
                    ex);
            }

            startPos += length;
        }

        return string.Join(",", fields.Select(EscapeCsvField));

        static string EscapeCsvField(string field)
        {
            if (field.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            {
                return $"\"{field.Replace("\"", "\"\"")}\"";
            }

            return field;
        }
    }
}
