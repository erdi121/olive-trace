using OliveTrace.Core;

namespace OliveTrace.Tests;

public sealed class BlendTests
{
    [Fact]
    public void Oil_taken_out_has_the_same_mix_as_the_tank()
    {
        var tank = Blend.Empty.Add("B1", 600).Add("B2", 400);

        var (taken, left) = tank.Take(100);

        Assert.Equal(60m, taken.LitresOf("B1"));
        Assert.Equal(40m, taken.LitresOf("B2"));
        Assert.Equal(540m, left.LitresOf("B1"));
        Assert.Equal(360m, left.LitresOf("B2"));
    }

    [Fact]
    public void Taking_everything_leaves_an_empty_tank()
    {
        var (taken, left) = Blend.Empty.Add("B1", 12.5m).Take(12.5m);

        Assert.Equal(12.5m, taken.Total);
        Assert.True(left.IsEmpty);
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(0.25)]
    [InlineData(1)]
    [InlineData(99.999)]
    public void Thirds_add_up_to_the_millilitre(double litres)
    {
        var tank = Blend.Empty.Add("B1", 100).Add("B2", 100).Add("B3", 100);

        var (taken, left) = tank.Take((decimal)litres);

        Assert.Equal((decimal)litres, taken.Total);
        Assert.Equal(300 - (decimal)litres, left.Total);
    }

    [Fact]
    public void A_thousand_random_movements_never_create_or_lose_a_millilitre()
    {
        var random = new Random(20261130);
        var tank = Blend.Empty;
        decimal filled = 0, taken = 0;
        for (var i = 0; i < 1_000; i++)
        {
            if (tank.Total < 50 || random.Next(3) == 0)
            {
                var litres = Math.Round((decimal)random.NextDouble() * 900, 3) + 0.001m;
                tank = tank.Add($"B{random.Next(40):00}", litres);
                filled += litres;
            }
            else
            {
                var litres = Math.Round((decimal)random.NextDouble() * tank.Total, 3);
                if (litres > 0)
                {
                    (var part, tank) = tank.Take(litres);
                    Assert.Equal(litres, part.Total);
                    taken += litres;
                }
            }

            Assert.True(tank.LitresByBatch.Values.All(litres => litres > 0));
            Assert.Equal(filled - taken, tank.Total);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100.001)]
    public void Impossible_amounts_are_refused(double litres) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Blend.Empty.Add("B1", 100).Take((decimal)litres));
}
