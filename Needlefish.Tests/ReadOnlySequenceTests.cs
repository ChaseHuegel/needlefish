using Lexer.Tests;
using NUnit.Framework;
using System;
using System.Buffers;
using System.IO;

namespace Needlefish.Tests;

internal class ReadOnlySequenceTests
{
    [Test]
    public void SingleSegmentAndEmptyInput()
    {
        byte[] bytes = new Submessage { OptionalInt = 42 }.Serialize();
        var decoded = Submessage.Deserialize(new ReadOnlySequence<byte>(bytes));

        Assert.That(decoded.OptionalInt, Is.EqualTo(42));
        Assert.That(decoded.Unpack(ReadOnlySequence<byte>.Empty), Is.Zero);
        Assert.That(decoded.OptionalInt, Is.EqualTo(42));
    }

    [Test]
    public void RoundTripsAcrossEverySplit()
    {
        var original = new TestMessage
        {
            Body = "hello",
            Bytes = new byte[] { 1, 2, 3 },
            Submessage = new Submessage { OptionalInt = 42 },
        };
        byte[] bytes = original.Serialize();

        for (int split = 1; split < bytes.Length; split++)
        {
            var decoded = new TestMessage();
            Assert.That(decoded.Unpack(Split(bytes, split)), Is.EqualTo(bytes.Length));
            Assert.That(decoded.Body, Is.EqualTo(original.Body));
            Assert.That(decoded.Bytes, Is.EqualTo(original.Bytes));
            Assert.That(decoded.Submessage.OptionalInt, Is.EqualTo(42));
        }
    }

    [Test]
    public void RangeBoundsDecodingAndReportsOnlyConsumedBytes()
    {
        byte[] bytes = new Submessage { OptionalInt = 42 }.Serialize();
        byte[] framed = new byte[bytes.Length + 2];
        bytes.CopyTo(framed, 1);
        var sequence = Split(framed, 2);

        var decoded = Submessage.Deserialize(sequence, 1, bytes.Length);
        Assert.That(decoded.OptionalInt, Is.EqualTo(42));
        Assert.That(decoded.Unpack(sequence, 1, bytes.Length + 1), Is.EqualTo(bytes.Length));
        Assert.Throws<InvalidDataException>(() => decoded.Unpack(sequence, 1, bytes.Length - 1));
        Assert.Throws<InvalidDataException>(() => decoded.Unpack(sequence, 1, framed.Length));
    }

    private static ReadOnlySequence<byte> Split(byte[] bytes, int split)
    {
        var first = new Segment(bytes.AsMemory(0, split));
        var last = new Segment(bytes.AsMemory(split), first);
        return new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory, Segment? previous = null)
        {
            Memory = memory;
            if (previous != null)
            {
                RunningIndex = previous.RunningIndex + previous.Memory.Length;
                previous.Next = this;
            }
        }
    }
}
