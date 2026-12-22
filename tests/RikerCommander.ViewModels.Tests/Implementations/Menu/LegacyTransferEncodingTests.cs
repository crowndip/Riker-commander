using System.Text;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Implementations.Menu;

public sealed class LegacyTransferEncodingTests
{
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes(
        "RikerCommander / Total Commander compatibility\nBinary: \0\u0001\u00ff");

    [Fact]
    public void MimeRoundTripPreservesBytesAndFileName()
    {
        var encoded = LegacyTransferEncoding.EncodeMime(Payload, "sample file.bin");

        Assert.Equal(Payload, LegacyTransferEncoding.DecodeMime(encoded));
        Assert.Equal("sample file.bin", LegacyTransferEncoding.GetMimeFileName(encoded));
        Assert.Contains("Content-Transfer-Encoding: base64", encoded);
    }

    [Fact]
    public void UuencodeRoundTripPreservesBytesAndFileName()
    {
        var encoded = LegacyTransferEncoding.EncodeUu(Payload, "sample file.bin");

        Assert.Equal(Payload, LegacyTransferEncoding.DecodeUu(encoded));
        Assert.Equal("sample file.bin", LegacyTransferEncoding.GetEmbeddedFileName(encoded));
        Assert.StartsWith("begin 644 sample file.bin", encoded);
        Assert.EndsWith($"`{System.Environment.NewLine}end{System.Environment.NewLine}", encoded);
    }

    [Fact]
    public void XxencodeRoundTripPreservesBytesAndFileName()
    {
        var encoded = LegacyTransferEncoding.EncodeXx(Payload, "sample file.bin");

        Assert.Equal(Payload, LegacyTransferEncoding.DecodeXx(encoded));
        Assert.Equal("sample file.bin", LegacyTransferEncoding.GetEmbeddedFileName(encoded));
        Assert.StartsWith("begin 644 sample file.bin", encoded);
        Assert.EndsWith($"+{System.Environment.NewLine}end{System.Environment.NewLine}", encoded);
    }

    [Fact]
    public void EmptyPayloadRoundTripsAcrossAllFormats()
    {
        Assert.Empty(LegacyTransferEncoding.DecodeMime(
            LegacyTransferEncoding.EncodeMime(System.Array.Empty<byte>(), "empty.bin")));
        Assert.Empty(LegacyTransferEncoding.DecodeUu(
            LegacyTransferEncoding.EncodeUu(System.Array.Empty<byte>(), "empty.bin")));
        Assert.Empty(LegacyTransferEncoding.DecodeXx(
            LegacyTransferEncoding.EncodeXx(System.Array.Empty<byte>(), "empty.bin")));
    }

    [Theory]
    [InlineData("MIME")]
    [InlineData("UUE")]
    [InlineData("XXE")]
    public void StreamEncodersMatchByteArrayEncodersAcrossChunkBoundaries(string format)
    {
        var payload = Enumerable.Range(0, 4097).Select(value => (byte)(value * 37)).ToArray();
        using var input = new MemoryStream(payload);
        using var output = new StringWriter();

        switch (format)
        {
            case "MIME":
                LegacyTransferEncoding.EncodeMime(input, output, "sample.bin");
                Assert.Equal(LegacyTransferEncoding.EncodeMime(payload, "sample.bin"), output.ToString());
                break;
            case "UUE":
                LegacyTransferEncoding.EncodeUu(input, output, "sample.bin");
                Assert.Equal(LegacyTransferEncoding.EncodeUu(payload, "sample.bin"), output.ToString());
                break;
            default:
                LegacyTransferEncoding.EncodeXx(input, output, "sample.bin");
                Assert.Equal(LegacyTransferEncoding.EncodeXx(payload, "sample.bin"), output.ToString());
                break;
        }
    }

    [Theory]
    [InlineData("MIME")]
    [InlineData("UUE")]
    [InlineData("XXE")]
    public void StreamDecodersPreserveLargePayloads(string format)
    {
        var payload = Enumerable.Range(0, 256 * 1024 + 17).Select(value => (byte)(value * 29)).ToArray();
        var encoded = format switch
        {
            "MIME" => LegacyTransferEncoding.EncodeMime(payload, "large.bin"),
            "UUE" => LegacyTransferEncoding.EncodeUu(payload, "large.bin"),
            _ => LegacyTransferEncoding.EncodeXx(payload, "large.bin")
        };
        using var input = new StringReader(encoded);
        using var output = new MemoryStream();

        switch (format)
        {
            case "MIME":
                LegacyTransferEncoding.DecodeMime(input, output);
                break;
            case "UUE":
                LegacyTransferEncoding.DecodeUu(input, output);
                break;
            default:
                LegacyTransferEncoding.DecodeXx(input, output);
                break;
        }

        Assert.Equal(payload, output.ToArray());
    }

    [Fact]
    public void BinHexKnownVectorRestoresDataForkAndMetadata()
    {
        const string encoded = "(This file must be converted with BinHex 4.0)\n\n" +
                               ":#R0KEA\"XC5jLD@i!9%9B9(4dH(3!N!82!*!%qia$B@ePE'pd)%*TENKPH!S1-`!!:";

        var decoded = LegacyTransferEncoding.DecodeBinHex(encoded);

        Assert.Equal("sample.bin", decoded.FileName);
        Assert.Equal("TEXT", decoded.Type);
        Assert.Equal("ttxt", decoded.Creator);
        Assert.Equal((ushort)0, decoded.FinderFlags);
        Assert.Equal(Encoding.ASCII.GetBytes("Camelot BinHex\n"), decoded.DataFork);
        Assert.Empty(decoded.ResourceFork);
    }

    [Fact]
    public void BinHexRejectsCorruptedCrc()
    {
        const string corrupted = ":#R0KEA\"XC5jLD@i!9%9B9(4dH(3!N!82!*!%qia$B@ePE'pd)%*TENKPH!S1-a!!:";

        Assert.Throws<InvalidDataException>(() => LegacyTransferEncoding.DecodeBinHex(corrupted));
    }
}
