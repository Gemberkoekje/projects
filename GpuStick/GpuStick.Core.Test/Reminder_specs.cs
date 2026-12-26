namespace GpuStick.Core.Test;

public sealed class Reminder_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    private static readonly Reminder Game = new() { Program = "Game", Since = Noon };

    [TestCase(50, true)]
    [TestCase(49, false)]
    public void asks_about_a_program_that_uses_half_the_gpu(double percent, bool needed)
        => Reminder.None.Next([Program("Game", percent)], [], Noon).IsNeeded.Should().Be(needed);

    [Test]
    public void asks_about_the_busiest_one_and_says_since_when()
        => Reminder.None.Next([Program("Game", 90), Program("Render", 60)], [], Noon).Should().Be(Game);

    [Test]
    public void never_asks_about_a_program_that_was_not_me()
        => Reminder.None.Next([Program("Render", 90)], ["Render"], Noon).Should().Be(Reminder.None);

    [Test]
    public void still_asks_about_a_game_behind_a_program_that_was_not_me()
        => Reminder.None.Next([Program("Render", 90), Program("Game", 55)], ["Render"], Noon).Should().Be(Game);

    [Test]
    public void stays_the_same_while_the_program_goes_up_and_down()
        => Game.Next([Program("Render", 60), Program("Game", 25)], [], Noon.AddMinutes(9)).Should().Be(Game);

    [Test]
    public void goes_away_when_the_program_calms_down()
        => Game.Next([Program("Game", 24)], [], Noon.AddMinutes(9)).Should().Be(Reminder.None);

    [Test]
    public void goes_away_when_the_program_closes() => Game.Next([], [], Noon.AddMinutes(9)).Should().Be(Reminder.None);

    [Test]
    public void goes_away_after_not_me() => Game.Next([Program("Game", 90)], ["Game"], Noon.AddMinutes(9)).Should().Be(Reminder.None);

    private static ProgramUsage Program(string name, double percent) => new() { Name = name, UsagePercent = percent, Memory = 0 };
}
