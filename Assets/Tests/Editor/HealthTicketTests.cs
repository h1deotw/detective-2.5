// EditMode-тесты выбора бумажки здоровья по доле HP (пороги 75% и 50%).
using NUnit.Framework;

public class HealthTicketTests
{
    [Test]
    public void FullAndHighHealth_ReturnsGreen()
    {
        Assert.AreEqual(HealthTicketKind.Green, HealthTicketState.Evaluate(100f, 100f));
        Assert.AreEqual(HealthTicketKind.Green, HealthTicketState.Evaluate(80f, 100f));
    }

    [Test]
    public void ExactlySeventyFivePercent_ReturnsGreen()
    {
        Assert.AreEqual(HealthTicketKind.Green, HealthTicketState.Evaluate(75f, 100f));
        Assert.AreEqual(HealthTicketKind.Green, HealthTicketState.Evaluate(150f, 200f));
    }

    [Test]
    public void BetweenFiftyAndSeventyFive_ReturnsYellow()
    {
        Assert.AreEqual(HealthTicketKind.Yellow, HealthTicketState.Evaluate(74.9f, 100f));
        Assert.AreEqual(HealthTicketKind.Yellow, HealthTicketState.Evaluate(60f, 100f));
    }

    [Test]
    public void ExactlyFiftyPercent_ReturnsYellow()
    {
        Assert.AreEqual(HealthTicketKind.Yellow, HealthTicketState.Evaluate(50f, 100f));
    }

    [Test]
    public void BelowFiftyPercent_ReturnsRed()
    {
        Assert.AreEqual(HealthTicketKind.Red, HealthTicketState.Evaluate(49.9f, 100f));
        Assert.AreEqual(HealthTicketKind.Red, HealthTicketState.Evaluate(10f, 100f));
        Assert.AreEqual(HealthTicketKind.Red, HealthTicketState.Evaluate(0f, 100f));
    }

    [Test]
    public void InvalidMaximum_ReturnsRed()
    {
        Assert.AreEqual(HealthTicketKind.Red, HealthTicketState.Evaluate(10f, 0f));
        Assert.AreEqual(HealthTicketKind.Red, HealthTicketState.Evaluate(10f, -5f));
    }
}
