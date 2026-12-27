using JoinRpg.Common.KogdaIgraClient;

namespace JoinRpg.Integrations.KogdaIgra.Test;

public class ConvertSinceTest
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(7)]
    public void EnsureCorrectConversion(int offsetHours)
    {
        var time = new DateTimeOffset(2025, 10, 28, 19, 58, 33, TimeSpan.FromHours(3))
            .ToOffset(TimeSpan.FromHours(offsetHours));

        KogdaIgraApiClient.ConvertToKogdaIgraTimeStamp(time).ShouldBe(1761670713);
    }

    [Fact]
    public void DateBeforeEpochIsSentAsZero()
        => KogdaIgraApiClient.ConvertToKogdaIgraTimeStamp(DateTimeOffset.MinValue).ShouldBe(0);
}
