using NUnit.Framework;

public class SpeedUpLimitTests
{
    private const float Seconds = 30f;

    private static WaveSession RunningWave() => new WaveSession("island", 1, 120f);

    [Test]
    public void SpeedUp_OncePerBuilding()
    {
        WaveSession wave = RunningWave();

        Assert.That(wave.TrySpeedUp("bar", Seconds, 3), Is.True);
        Assert.That(wave.TrySpeedUp("bar", Seconds, 3), Is.False);
        Assert.That(wave.SpeedUpCount, Is.EqualTo(1));
    }

    [Test]
    public void SpeedUp_StopsAtTheWaveLimit()
    {
        WaveSession wave = RunningWave();

        Assert.That(wave.TrySpeedUp("bar", Seconds, 2), Is.True);
        Assert.That(wave.TrySpeedUp("hotel", Seconds, 2), Is.True);
        Assert.That(wave.TrySpeedUp("pool", Seconds, 2), Is.False);
        Assert.That(wave.WasSpedUp("pool"), Is.False, "a refused speed up is not used up");
    }

    [Test]
    public void FinishedSpeedUps_StillCountTowardsTheLimit()
    {
        WaveSession wave = RunningWave();
        wave.TrySpeedUp("bar", Seconds, 1);

        wave.Advance(Seconds + 1f);

        Assert.That(wave.IsBoosted("bar"), Is.False);
        Assert.That(wave.TrySpeedUp("hotel", Seconds, 1), Is.False);
    }

    [Test]
    public void RestoredSpeedUps_CountTowardsTheLimit()
    {
        WaveSession wave = RunningWave();
        wave.RestoreSpeedUp("bar", 0f);
        wave.RestoreSpeedUp("hotel", 12f);

        Assert.That(wave.SpeedUpCount, Is.EqualTo(2));
        Assert.That(wave.TrySpeedUp("pool", Seconds, 2), Is.False);
    }

    [Test]
    public void SpeedUp_NotBeforeTheGuestsLanded()
    {
        var wave = new WaveSession("island", 1, 120f, WavePhase.Arriving, 0f);

        Assert.That(wave.TrySpeedUp("bar", Seconds, 3), Is.False);
    }
}
