namespace PasswordVault.Tests;

public class PasswordGeneratorTests
{
    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    [InlineData(64)]
    public void Generate_ReturnsRequestedLength(int length)
    {
        var p = PasswordGenerator.Generate(new GeneratorOptions(length));
        Assert.Equal(length, p.Length);
    }

    [Fact]
    public void Generate_ContainsEverySelectedCharacterType()
    {
        for (int i = 0; i < 200; i++)
        {
            var p = PasswordGenerator.Generate(new GeneratorOptions(8));
            Assert.Contains(p, char.IsUpper);
            Assert.Contains(p, char.IsLower);
            Assert.Contains(p, char.IsDigit);
            Assert.Contains(p, c => !char.IsLetterOrDigit(c));
        }
    }

    [Fact]
    public void Generate_RespectsDisabledSets()
    {
        var p = PasswordGenerator.Generate(new GeneratorOptions(40, Upper: false, Symbols: false));
        Assert.All(p, c => Assert.True(char.IsLower(c) || char.IsDigit(c)));
    }

    [Fact]
    public void Generate_AvoidsLookAlikes()
    {
        for (int i = 0; i < 100; i++)
        {
            var p = PasswordGenerator.Generate(new GeneratorOptions(64, AvoidLookAlikes: true));
            Assert.DoesNotContain(p, c => "0O1lI|".Contains(c));
        }
    }

    [Fact]
    public void Generate_NoSetsSelected_ReturnsEmpty()
    {
        var o = new GeneratorOptions(20, false, false, false, false);
        Assert.Equal("", PasswordGenerator.Generate(o));
    }

    [Fact]
    public void Generate_ProducesDifferentPasswords()
    {
        var set = Enumerable.Range(0, 50).Select(_ => PasswordGenerator.Generate(new GeneratorOptions(20))).ToHashSet();
        Assert.Equal(50, set.Count);
    }

    [Fact]
    public void EntropyBits_GrowsWithLengthAndPool()
    {
        var all = new GeneratorOptions();
        var digitsOnly = new GeneratorOptions(Upper: false, Lower: false, Symbols: false);
        Assert.True(PasswordGenerator.EntropyBits(all, 20) > PasswordGenerator.EntropyBits(all, 10));
        Assert.True(PasswordGenerator.EntropyBits(all, 20) > PasswordGenerator.EntropyBits(digitsOnly, 20));
        Assert.Equal(0, PasswordGenerator.EntropyBits(new GeneratorOptions(20, false, false, false, false), 20));
    }

    [Fact]
    public void EstimateBits_RatesWeakBelowStrong()
    {
        Assert.True(PasswordGenerator.EstimateBits("abc") < PasswordGenerator.EstimateBits("Xk9$mQ2#vLp7&wZr"));
        Assert.Equal(0, PasswordGenerator.EstimateBits(""));
    }
}
